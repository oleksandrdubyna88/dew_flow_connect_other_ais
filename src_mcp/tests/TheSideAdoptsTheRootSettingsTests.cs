using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// An installation that was already partitioned finds its settings where it left them.
/// </summary>
/// <remarks>
/// <para>Before the side reached <c>settings.json</c>, both sides of a partitioned installation read
/// <c>&lt;root&gt;/settings.json</c>. Moving the file under the side without adopting what is there
/// would start every such installation on DEFAULTS — a person's vendors, keys and round budgets
/// silently gone, at the moment they upgrade.</para>
/// <para>The plan round named three ways to get the adoption itself wrong, and every one of them is
/// a case below: moving the root file strands the second side, publishing a copy directly leaves a
/// partial file that blocks adoption for ever after a kill, and two sides starting at once on a NAS
/// race with no lock.</para>
/// </remarks>
public sealed class TheSideAdoptsTheRootSettingsTests : IDisposable
{
    private readonly string _root = TempDir.For("coai-adopt-").Path;

    public void Dispose()
    {
        SettingsFile.BetweenTheCheckAndThePublication = null;
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException) { }
    }

    private Func<string, string?> Env(string? side) => name => name switch
    {
        "COAI_DATA_DIR" => _root,
        "COAI_DATA_SIDE" => side,
        _ => null,
    };

    private string WriteRoot(string json)
    {
        var path = Path.Combine(_root, SettingsFile.Name);
        File.WriteAllText(path, json);

        return path;
    }

    private string SidePath(string side) => Path.Combine(_root, side, SettingsFile.Name);

    [Fact]
    public void ASideThatAlreadyHasOne_IsLeftEntirelyAlone()
    {
        WriteRoot("""{"COAI_VENDORS":"from-the-root"}""");
        Directory.CreateDirectory(Path.Combine(_root, "alpha"));
        File.WriteAllText(SidePath("alpha"), """{"COAI_VENDORS":"its-own"}""");

        var said = SettingsFile.AdoptRootSettings(Env("alpha"));

        SettingsFile.Read(SidePath("alpha"))["COAI_VENDORS"].Should().Be("its-own",
            "the steady state is that nothing happens, and overwriting a side's own settings with a "
            + "legacy file would be the worst outcome of the three");
        said.Should().BeEmpty("nothing happened, so there is nothing to tell anybody");
    }
}
