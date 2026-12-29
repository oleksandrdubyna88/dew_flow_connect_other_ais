using System.Text.Json;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Runners.Context;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E3.S3 of <c>research/PLAN_a_round_records_who_wrote_the_code_and_how_much_E3.md</c>: from ONE <c>tool_use</c> block, is it a write, and
/// which checkout received it? Nothing but the path is read; <c>Bash</c> and <c>PowerShell</c> are never a write.
/// </summary>
/// <remarks>
/// <para>The trees are built in a <c>TempDir</c> with <c>.git</c> folders and files — no git process. A file full of negative
/// assertions needs one positive (testing.md), so the shell and non-string tests sit beside tests that DO find a write, and
/// every refusal fixture also carries a <c>file_path</c> that WOULD resolve if the tool counted.</para>
/// <para>The fixture cases with writes (c06, c12–c20) are read through E3.S4's materialiser, not here: S3's trees stay synthetic.</para>
/// </remarks>
public sealed class AWriteIsKnownOnlyByItsPathTests
{
    private const string Sentinel = "COAI-WRITE-CONTENT-SENTINEL";

    private static JsonElement Input(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }

    private static string Quoted(string path) => JsonSerializer.Serialize(path);

    private static WriteTarget Resolve(string path) => new CheckoutRoots().Resolve(path);

    private static string Key(string path) => RepositoryIdentity.Normalised(path);

    // ---- a path the file system must never be asked about (security fix, 2026-10-18) -------------------------------

    /// <summary>A fake file system that records every path it is asked about and says "no" to each.</summary>
    private sealed class Probes
    {
        public List<string> Touched { get; } = [];

        public bool Network { get; init; }

        public CheckoutProbes Seam => new(Touch, Touch, _ => Network);

        private bool Touch(string path)
        {
            Touched.Add(path);

            return false;
        }
    }

    /// <summary>UNC and device forms this platform reads as fully qualified; on Windows each one, handed to the file system, contacts a host.</summary>
    private static IReadOnlyList<string> RemotePaths() => OperatingSystem.IsWindows()
        ? [@"\\host\share\repo\a.cs", "//host/share/repo/a.cs", @"\\?\UNC\host\share\repo\a.cs", @"\\.\pipe\repo\a.cs", @"\\?\D:\repo\a.cs"]
        : ["//host/share/repo/a.cs"];

    [Fact]
    public void A_unc_or_device_path_is_unresolved_and_never_reaches_the_file_system()
    {
        foreach (var path in RemotePaths())
        {
            var probes = new Probes();

            var target = new CheckoutRoots(probes.Seam).Resolve(path);

            target.Should().Be(new WriteTarget(WriteTargetKind.Unresolved, string.Empty), path);
            probes.Touched.Should().BeEmpty($"{path} must never be handed to the file system: on Windows that contacts the host and offers the user's credentials");
        }
    }
}
