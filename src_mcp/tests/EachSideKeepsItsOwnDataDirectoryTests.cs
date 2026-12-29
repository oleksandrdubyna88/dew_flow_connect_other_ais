using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A chosen data directory is partitioned per SIDE, so two of them can share one location.
/// </summary>
/// <remarks>
/// <para><b>What this is for (issue #115).</b> The data directory should be movable somewhere that
/// survives a Windows reinstall — a NAS. The operator's case is that Windows writes to its directory
/// and WSL to its own, and both are then pointed at the same shared place. The decision was
/// deliberately NOT to merge them: each side keeps its own database, side by side.</para>
///
/// <para><b>The default does not move.</b> With no <c>COAI_DATA_DIR</c> the path is what it has
/// always been. The per-side layout is a property of a directory somebody chose to share.</para>
///
/// <para><b>There is no flat-layout fallback, and that is the whole correctness of this.</b> The
/// plan's first draft said an override whose directory already holds <c>coai.db</c> keeps using that
/// directory, so an existing overrider would not find an empty one. Three reviewers independently
/// pointed out what that does in the operator's own scenario: Windows moves its directory to the NAS
/// root, so the database sits there; WSL is pointed at the same root, sees it, adopts the flat
/// layout — and both sides write one SQLite file, which is exactly what this partition exists to
/// prevent. An override always resolves to <c>&lt;dir&gt;/&lt;side&gt;</c>; a database in the root is
/// reported, never adopted.</para>
/// </remarks>
public sealed class EachSideKeepsItsOwnDataDirectoryTests : IDisposable
{
    private readonly string _root = TempDir.For("coai-side-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temp directory that outlives one run is litter, not a failed test.
        }
    }

    /// <summary>An environment of exactly these variables, and nothing else.</summary>
    private static Func<string, string?> Env(params (string Name, string Value)[] vars) =>
        name => vars.FirstOrDefault(v => v.Name == name) is { Name: not null } hit ? hit.Value : null;

    /// <summary>Settings built from an environment of exactly these variables.</summary>
    private static PanelSettings From(params (string Name, string Value)[] vars) =>
        PanelSettings.FromEnvironment(Env(vars));

    /// <summary>
    /// The scenario the plan round found: a database already in the shared root is NOT adopted.
    /// </summary>
    [Fact]
    public void ADatabaseInTheSharedRoot_IsNeverAdoptedByEitherSide()
    {
        File.WriteAllText(Path.Combine(_root, "coai.db"), "not really a database, but it is there");

        var windows = From(("COAI_DATA_DIR", _root), ("COAI_DATA_SIDE", "windows-desktop01"));
        var wsl = From(("COAI_DATA_DIR", _root), ("COAI_DATA_SIDE", "linux-desktop01"));

        windows.DataDir.Should().NotBe(Path.GetFullPath(_root),
            "adopting the flat layout is how both sides end up writing one file");
        windows.DataDir.Should().NotBe(wsl.DataDir);
    }
}
