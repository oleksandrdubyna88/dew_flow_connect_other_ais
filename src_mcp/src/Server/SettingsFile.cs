using System.Text.Json;
using CoaiMcp.ServiceDefaults;

namespace CoaiMcp.Server;

/// <summary>
/// The settings the extension writes into the data directory, read at startup.
/// </summary>
/// <remarks>
/// <para><b>Why a file at all.</b> Settings used to travel only inside the `mcpServers` env block,
/// which meant every change to a threshold or a language demanded that a person copy the block
/// again and re-paste it into their client. That is a chore invented by an implementation detail:
/// the extension and the server already share a directory — sessions and escalations live there —
/// so the settings can too, and the pasted block goes back to being what it should be, a path to
/// a binary, pasted once.</para>
/// <para><b>Environment still wins.</b> A variable in the client's config is more specific than a
/// file that any window may rewrite, and it is what a scripted or containerised run has. So the
/// file is the base and the environment overrides it, key by key — never the other way round.</para>
/// <para>A missing file is the normal case (nobody has opened the panel yet). A malformed one is
/// ignored with the defaults left standing: a review run against half-written settings is worse
/// than one run against the shipped ones.</para>
/// </remarks>
public static class SettingsFile
{
    public const string Name = "settings.json";

    /// <summary>
    /// Reads the file as an env-shaped lookup, so the caller's precedence stays one line.
    /// </summary>
    /// <remarks>
    /// <para><b>It adopts first, and that is why the adoption lives here rather than in startup.</b>
    /// <c>--providers</c> can be the first thing that ever runs against an installation partitioned
    /// before the settings file knew about sides: it would read an absent side file, report defaults
    /// for a machine whose configuration exists, and a normal start afterwards would adopt and answer
    /// differently about that same machine. Whatever reads the settings adopts first, so there is one
    /// road. (The plan round found the seam; the consultation named the check.)</para>
    /// <para><b><paramref name="said"/> has no default, and that is the enforcement.</b> The first
    /// build called <see cref="AdoptRootSettings"/> here and dropped what it returned on the floor,
    /// while this comment claimed the startup path logged it — nothing anywhere called it. Six
    /// reviewers across three vendors found the same thing, and they were describing the defect this
    /// whole family of work exists for: a sentence that is composed and shown to nobody. A migration
    /// that moves a person's configuration, or REFUSES to, is exactly what they need told. Making the
    /// sink required means the compiler asks every future caller where its sentences go, which a
    /// ratchet test could only ask after the fact.</para>
    /// <para>A caller whose stdout carries a protocol — <c>--providers</c> prints JSON, the stdio
    /// host speaks JSON-RPC — passes a sink that writes to stderr or to the log, never to stdout
    /// (<c>logging-serilog.md</c>).</para>
    /// </remarks>
    public static Func<string, string?> Layer(string dataDir, Func<string, string?> environment, Action<string> said) =>
        Layer(dataDir, environment, said, File.ReadAllText);

    /// <summary>The same layer with the file read through <paramref name="readText"/> — the seam a test feeds a denial through.</summary>
    internal static Func<string, string?> Layer(string dataDir, Func<string, string?> environment, Action<string> said, Func<string, string> readText)
    {
        Adopt(environment, said);

        return Over(environment, Read(Path.Combine(dataDir, Name), readText));
    }

    /// <summary>
    /// The layer of a settings RELOAD: <see cref="Layer(string, Func{string, string?}, Action{string})"/>, except that a file its
    /// writer still holds is answered <see cref="SettingsLayer.Busy"/> instead of as empty settings.
    /// </summary>
    /// <remarks>
    /// The adoption still comes first and the file is read ONCE, so the values the caller builds on are the values this read
    /// returned — the file cannot turn busy between a probe and a second read.
    /// </remarks>
    internal static SettingsLayer TryLayer(string dataDir, Func<string, string?> environment, Action<string> said, Func<string, string> readText)
    {
        var adopted = Adopt(environment, said);

        return TryRead(Path.Combine(dataDir, Name), readText) switch
        {
            SettingsRead.Busy => new SettingsLayer.Busy(),
            var read => new SettingsLayer.Layered(Over(environment, ValuesOf(read)), UnreadBecause(read, adopted), StateOf(read), ValuesOf(read).GetValueOrDefault(SettingsFileFacts.WrittenByKey) ?? string.Empty),
        };
    }

    /// <summary>The layer a START builds on: always a lookup, and why the file gave nothing — "" when it was read or is missing.</summary>
    /// <remarks>
    /// <see cref="TryLayer"/>, except that a file held open by its writer is not a reason to build nothing: a start has no last good service to
    /// keep, so it builds on the environment alone and says why.
    /// </remarks>
    internal static SettingsLayer.Layered StartLayer(string dataDir, Func<string, string?> environment, Action<string> said, Func<string, string> readText) =>
        TryLayer(dataDir, environment, said, readText) switch
        {
            SettingsLayer.Layered layered => layered,
            _ => new SettingsLayer.Layered(environment, BusyWhy),
        };

    internal const string BusyWhy = "it is held open by its writer";

    /// <summary>What one read found, in the words <see cref="SettingsFileFacts"/> reports (issue #1153).</summary>
    private static string StateOf(SettingsRead read) => read switch
    {
        SettingsRead.Values => SettingsFileFacts.Read,
        SettingsRead.Missing => SettingsFileFacts.Missing,
        _ => SettingsFileFacts.Unreadable,
    };

    /// <summary>
    /// Why a read gave nothing although the settings exist — empty for a read that succeeded and for settings that are nowhere.
    /// </summary>
    /// <remarks>
    /// A file that is there and unusable says why. A side file that is NOT there after an adoption that SAID something is the other case: the
    /// adoption succeeds by publishing the side file (then the read sees it), so a sentence beside a missing file is an adoption that failed — the
    /// root file the operator's settings are in could not be read or published. Those settings are unread, and a default taken from them must
    /// not release a hold (PR #1011, CodeRabbit).
    /// </remarks>
    private static string UnreadBecause(SettingsRead read, IReadOnlyList<string> adopted) => read switch
    {
        SettingsRead.Unusable unusable => unusable.Why,
        SettingsRead.Missing when adopted.Count > 0 => NotAdopted,
        _ => string.Empty,
    };

    internal const string NotAdopted = "this side has no settings file of its own, and the one it would adopt could not be adopted";

    private static IReadOnlyList<string> Adopt(Func<string, string?> environment, Action<string> said)
    {
        var sentences = AdoptRootSettings(environment);
        foreach (var sentence in sentences)
        {
            said(sentence);
        }

        return sentences;
    }

    private static Func<string, string?> Over(Func<string, string?> environment, Dictionary<string, string> fromFile) =>
        name => environment(name) is { Length: > 0 } fromEnv ? fromEnv : fromFile.GetValueOrDefault(name);

    private static Dictionary<string, string> ValuesOf(SettingsRead read) =>
        read is SettingsRead.Values values ? values.Settings : [];

    internal static Dictionary<string, string> Read(string path) => Read(path, File.ReadAllText);

    internal static Dictionary<string, string> Read(string path, Func<string, string> readText) =>
        ValuesOf(TryRead(path, readText));

    /// <summary>
    /// One read of the file, told apart: its values, nothing there, or somebody holding it right now.
    /// </summary>
    /// <remarks>
    /// <para><see cref="SettingsRead.Busy"/> is the sharing or lock violation ONLY — Windows HResult <c>0x80070020</c>
    /// (ERROR_SHARING_VIOLATION) or <c>0x80070021</c> (ERROR_LOCK_VIOLATION). <c>HeldFile.Take</c> reads every other
    /// <see cref="IOException"/> as a holder too, which is right for a lock that is TAKEN; for a READ that rule would also
    /// call a failing disk "somebody is writing", so this one is the narrower statement the plan decided (C14).
    /// A permission denial is NEVER busy.</para>
    /// <para>A file that is there and gave no values — malformed, empty, not a JSON object, denied, or an I/O failure that is not a sharing
    /// violation — answers <see cref="SettingsRead.Unusable"/> with the reason. <see cref="SettingsRead.Values"/> now always means a
    /// parsed object. <see cref="Read(string)"/> still answers an empty dictionary for every one of them, as it always did, so the one-shot modes
    /// read as before. A torn write heals by itself: the host stamp includes the length.</para>
    /// </remarks>
    internal static SettingsRead TryRead(string path, Func<string, string> readText)
    {
        try
        {
            return Parse(readText(path)) is { } values
                ? new SettingsRead.Values(values)
                : new SettingsRead.Unusable("it is not a JSON object");
        }
        catch (Exception e) when (IsMissing(e))
        {
            return new SettingsRead.Missing();
        }
        catch (IOException e) when (IsSharingViolation(e))
        {
            return new SettingsRead.Busy();
        }
        catch (JsonException)
        {
            return new SettingsRead.Unusable("it is not JSON this server can read");
        }
        catch (UnauthorizedAccessException)
        {
            return new SettingsRead.Unusable("access to it was denied");
        }
        catch (IOException)
        {
            return new SettingsRead.Unusable("it could not be opened");
        }
    }

    private static bool IsMissing(Exception e) => e is FileNotFoundException or DirectoryNotFoundException;

    private static bool IsSharingViolation(IOException e) => e.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021);

    /// <summary>The values of a JSON object, or null when the text is JSON whose root is not an object.</summary>
    private static Dictionary<string, string>? Parse(string text)
    {
        using var document = JsonDocument.Parse(text);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            var value = TextOf(property.Value);
            if (value is { Length: > 0 })
            {
                values[property.Name] = value;
            }
        }

        return values;
    }

    /// <summary>
    /// Everything reaches the server as a string, exactly as an environment variable would — one parser for both sources, so neither can drift from the other.
    /// A null is a value of a kind that has no text (<c>null</c>), which the caller drops.
    /// </summary>
    private static string? TextOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.ToString(),
        JsonValueKind.Array or JsonValueKind.Object => value.GetRawText(),
        _ => null,
    };

    /// <summary>
    /// Where the data directory is — the same rule the rest of the product uses, ASKED rather than
    /// repeated.
    /// </summary>
    /// <remarks>
    /// <para>It used to be its own rule: <c>environment("COAI_DATA_DIR") is { Length: &gt; 0 } dir ?
    /// dir : DefaultDataDir</c>, with no side and no trim. So <c>coai.db</c> and <c>sessions/</c>
    /// went to <c>&lt;root&gt;/&lt;side&gt;/</c> while <c>settings.json</c> and <c>logs/</c> stayed
    /// in <c>&lt;root&gt;/</c>, and two installations that share one NAS — the whole reason
    /// <c>COAI_DATA_SIDE</c> exists — overwrote each other's configuration in silence. A whitespace
    /// <c>COAI_DATA_DIR</c> was a configured directory to this and an unset one to the other, so the
    /// two halves disagreed about that too.</para>
    /// <para><b>Seven callers read this</b>: two one-shot modes, the LOG ROOT (through
    /// <c>CoaiLogPath.RootFor</c>), the <c>--providers</c> layer, the settings layer the server runs
    /// on, and the file its change watcher stats. One correction reaches all of them, and the log
    /// root partitions as a consequence rather than by a rule of its own.</para>
    /// <para>A pass-through, so it answers the same <see cref="ResolvedDataDir"/> the resolver
    /// mints; a caller that wants the string unwraps it with <c>.Path</c>.</para>
    /// </remarks>
    public static ResolvedDataDir DataDirFrom(Func<string, string?> environment) =>
        PanelSettings.DataDirectoryFor(environment);

    /// <summary>
    /// A side that has no settings file of its own takes the one both sides used to share.
    /// </summary>
    /// <remarks>
    /// <para><b>Why it exists.</b> Before the side reached <c>settings.json</c>, every partitioned
    /// installation read <c>&lt;root&gt;/settings.json</c>. Moving that file under the side without
    /// adopting what is in it would start those installations on DEFAULTS — a person's vendors, keys
    /// and round budgets gone at the moment they upgrade, and nothing saying so.</para>
    /// <para><b>Why it is HERE and not in startup.</b> <c>--providers</c> runs before any normal
    /// start, reads the settings layer, and would otherwise report defaults for an installation
    /// whose configuration exists. Every reader reaches this, so the adoption sits with the read.
    /// (The plan round, and the consultation named the check for it.)</para>
    /// <para><b>The protocol, and each step answers a way of getting it wrong that a reviewer
    /// named.</b> The root file is NEVER removed, or the second side to start finds nothing and
    /// reverts to defaults. The copy is written to a temporary sibling and published by rename, or
    /// a kill mid-write leaves a partial file that blocks adoption for ever. The rename does NOT
    /// overwrite, so two sides racing end with the winner's file and a loser that says so rather
    /// than last-writer-wins. And a root file that does not PARSE is named and left alone, because
    /// publishing an unreadable file to a second location is copying a defect into a second
    /// place.</para>
    /// <para>A genuinely new side adopts it too, and that is deliberate: it is what that side would
    /// have read yesterday, so adopting preserves behaviour where starting on defaults would be the
    /// surprise.</para>
    /// <para><b>Why it takes no lock, asked by four reviewers across two vendors.</b> The lock is the
    /// EXTENSION's — <c>settings.lock</c>, taken in <c>extension.ts</c> around a WRITE of this same
    /// file — and the server has never had a client for it. It does not need one here: the rename
    /// below is <c>overwrite: false</c>, so this operation is create-if-absent and ATOMIC. An
    /// advisory lock file would be weaker, not stronger — it can be stale, broken or ignored, while a
    /// rename that refuses cannot lose a write. A window writing the same path at the same moment
    /// wins and this side reads what it wrote; a partial root file being written by an old extension
    /// fails to parse, is named, and nothing is copied.</para>
    /// <para><b>Why a READ does a write at all</b>, which is the other thing reviewers keep asking.
    /// Because the alternative was measured and is worse: <c>--providers</c> can be the first thing
    /// that runs, and adoption in the startup path would have it report defaults for a machine whose
    /// configuration exists. On a filesystem that will not take the write — read-only, a mount gone,
    /// no permission — nothing here throws: every failure is caught and returned as a sentence, so a
    /// read stays a read and the caller still gets its settings.</para>
    /// </remarks>
    /// <returns>What a person should be told, or empty when nothing happened.</returns>
    public static IReadOnlyList<string> AdoptRootSettings(Func<string, string?> environment)
    {
        var dataDir = PanelSettings.DataDirectoryFor(environment).Path;
        var root = PanelSettings.DataRootFor(environment);
        if (string.Equals(dataDir, root, StringComparison.Ordinal))
        {
            // No side asked for: there is one settings file and this must not invent a second.
            return [];
        }

        var destination = PathFor(dataDir);
        var legacy = PathFor(root);
        if (File.Exists(destination) || !File.Exists(legacy))
        {
            return [];
        }

        string text;
        try
        {
            text = File.ReadAllText(legacy);
            using var parsed = JsonDocument.Parse(text);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                return [Unreadable(legacy, "it is not a JSON object")];
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return [Unreadable(legacy, e.Message)];
        }

        return Publish(text, destination, legacy);
    }

    /// <summary>
    /// A test's only way into the instant between "the destination is not there" and the rename.
    /// </summary>
    /// <remarks>
    /// <para>It exists because the race test did not test the race. It created the destination
    /// BEFORE calling the adoption, so the existence check returned early and
    /// <c>File.Move(overwrite: false)</c> — the whole guarantee — was never reached: the test would
    /// have passed with the guard deleted, which is the same way a test stops meaning anything as
    /// the one caught on the role-deletion nonce. A race is only a race from INSIDE, so the other
    /// side of it has to be able to finish here.</para>
    /// <para>It carries the destination so a test acts only on its own directory: xUnit runs classes
    /// in parallel and a hook that fires blind would reach into another one's adoption.</para>
    /// </remarks>
    internal static Action<string>? BetweenTheCheckAndThePublication;

    private static IReadOnlyList<string> Publish(string text, string destination, string legacy)
    {
        // Random rather than the pid alone. The pid is predictable and this directory can be a share,
        // so a name anyone could precompute is a name anyone could pre-create — and the pid is not
        // even unique across two machines mounting one NAS, which is the case this feature is for.
        var beside = $"{destination}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.WriteAllText(beside, text);
            BetweenTheCheckAndThePublication?.Invoke(destination);

            // `overwrite: false` is what makes a concurrent winner safe: the loser throws here, says
            // so, and the file that is already published stands.
            File.Move(beside, destination, overwrite: false);

            return [
                $"This side had no settings of its own, so it adopted {legacy} — the file both sides "
                + $"read before they were partitioned. It is now {destination}, and the original is "
                + "left where it is for any other side that has not started yet."];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Another side published first, or the directory will not take the file. Either way this
            // side reads what is there rather than replacing it.
            return File.Exists(destination)
                ? []
                : [$"{legacy} could not be adopted into {destination}: {e.Message}. This side is "
                   + "starting on defaults, and the original file is untouched."];
        }
        finally
        {
            try
            {
                File.Delete(beside);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A temporary file that outlives its run is swept by the next adoption, which writes
                // its own name. Failing the start over it would be the worse trade.
            }
        }
    }

    private static string Unreadable(string legacy, string why) =>
        $"{legacy} exists and could not be read ({why}), so this side did not adopt it and is "
        + "starting on defaults. Nothing was changed. Repair that file, or open the panel and save "
        + $"the settings once to write a fresh {Name} for this side — either ends this message.";

    /// <summary>The settings file itself — what a change watcher has to stat.</summary>
    public static string PathFor(string dataDir) => Path.Combine(dataDir, Name);
}
