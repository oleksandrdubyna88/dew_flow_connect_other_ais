using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CoaiServer;

/// <summary>What became of a save of one vendor's model list.</summary>
public abstract record ModelSave
{
    private ModelSave()
    {
    }

    public sealed record Saved(IReadOnlyList<string> Before, VendorCatalog Now) : ModelSave;

    /// <summary>The file is not the one the person saw. Nothing was written.</summary>
    public sealed record Stale(VendorCatalog Now) : ModelSave;

    /// <summary>The file is absent, unreadable or refused: somebody is in the middle of editing it, and a save would erase that.</summary>
    public sealed record FileInvalid(string Why) : ModelSave;

    public sealed record NoSuchVendor : ModelSave;

    public sealed record Refused(string Why) : ModelSave;

    /// <summary>The disk said no. The old file is whole.</summary>
    public sealed record NotWritten(string Why) : ModelSave;
}

/// <summary>Changing the model list of one vendor from outside the machine (issue #1292).</summary>
/// <remarks>
/// <para>The file is also edited by hand, so a save edits the JSON that is there instead of writing back what this server understood of
/// it: a field this version does not know, and every other vendor, come out as they went in.</para>
/// <para>What it promises: an edit that was FINISHED before the save's own read is never lost. An editor that writes between that read and
/// the rename, a moment later, is not seen: no lock that an editor does not know of could close that, and <c>deploy/README.md</c> says so.</para>
/// </remarks>
public sealed partial class VendorCatalogHost
{
    private static readonly JsonWriterOptions Readable = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private string _unwritable = string.Empty;

    /// <summary>Why a save cannot work on this machine, or empty. Known from the start, and corrected by each save.</summary>
    public string Unwritable
    {
        get
        {
            lock (_gate)
            {
                return _unwritable;
            }
        }
    }

    public ModelSave SaveModels(string vendorId, IReadOnlyList<string> models, string revision)
    {
        lock (_gate)
        {
            var (catalog, bytes) = Refreshed();

            return Blocked(catalog, vendorId, models, revision) ?? Write(catalog, bytes, catalog.Find(vendorId)!, models);
        }
    }

    private static ModelSave? Blocked(VendorCatalog catalog, string vendorId, IReadOnlyList<string> models, string revision) =>
        Unreadable(catalog) is { Length: > 0 } why ? new ModelSave.FileInvalid(why)
        : catalog.Revision != revision ? new ModelSave.Stale(catalog)
        : catalog.Find(vendorId) is not { } vendor ? new ModelSave.NoSuchVendor()
        : ModelNames.Refusal(vendor, models) is { Length: > 0 } refusal ? new ModelSave.Refused(refusal)
        : null;

    private static string Unreadable(VendorCatalog catalog) =>
        catalog.Error.Length > 0 ? catalog.Error
        : catalog.Revision.Length == 0 ? "there is no vendors.json yet"
        : string.Empty;

    private ModelSave Write(VendorCatalog catalog, byte[] bytes, VendorConfig vendor, IReadOnlyList<string> models)
    {
        if (Edited(bytes, vendor.Id, models) is not { } edited)
        {
            return new ModelSave.FileInvalid("vendors.json names a field twice");
        }

        _unwritable = Replace(edited);
        if (_unwritable.Length > 0)
        {
            return new ModelSave.NotWritten(_unwritable);
        }

        // The next answer must already be the new list, whoever asks first: not the watcher's word for it, our own.
        _token = Identity(edited);
        _current = Parse(edited, catalog);

        return new ModelSave.Saved(vendor.Models, _current);
    }

    /// <summary>The file with one vendor's <c>models</c> replaced, or null when its JSON cannot be edited without a guess.</summary>
    private static byte[]? Edited(byte[] bytes, string vendorId, IReadOnlyList<string> models)
    {
        try
        {
            // As the reader of this file does: a hand may have written "Models".
            var root = JsonNode.Parse(WithoutBom(bytes), new JsonNodeOptions { PropertyNameCaseInsensitive = true })!.AsArray();
            var vendor = root.OfType<JsonObject>().First(v => string.Equals((string?)v["id"], vendorId, StringComparison.OrdinalIgnoreCase));
            vendor["models"] = new JsonArray([.. models.Select(m => (JsonNode)JsonValue.Create(m))]);
            using var into = new MemoryStream();
            using (var writer = new Utf8JsonWriter(into, Readable))
            {
                root.WriteTo(writer);
            }

            into.WriteByte((byte)'\n');

            return into.ToArray();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Empty when the file is the new one; otherwise why it is still the old one, whole.</summary>
    private string Replace(byte[] content)
    {
        var temporary = $"{_path}.{Path.GetRandomFileName()}.tmp";
        try
        {
            File.WriteAllBytes(temporary, content);
            KeepMode(temporary);
            File.Move(temporary, _path, overwrite: true);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            TryDelete(temporary);

            return $"vendors.json cannot be replaced here: {e.Message}";
        }
    }

    private void KeepMode(string temporary)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporary, File.GetUnixFileMode(_path));
        }
    }

    /// <summary>Whether a file can be made beside <c>vendors.json</c> at all; a mount of that single file shows only at the first save.</summary>
    private string ProbeFolder()
    {
        var probe = $"{_path}.{Path.GetRandomFileName()}.tmp";
        try
        {
            File.WriteAllBytes(probe, []);

            return string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"the folder of vendors.json cannot be written: {e.Message}";
        }
        finally
        {
            TryDelete(probe);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A leftover of a few bytes beside the file; the reason that matters is already on its way to the caller.
        }
    }
}
