using System.Text.Json;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A mode the extension launches only to READ never makes the data directory (the "paths per side" plan E5.7, D3).
/// </summary>
/// <remarks>
/// <para><b>What the gate's risk consultation on story 5.7 found, and a run confirmed.</b> The extension refuses to create
/// a NAMED data directory that is missing — the notice says it is missing, and a folder made in a bare <c>/mnt/z</c> mount
/// point would hide that. But its readers start this binary: <c>--bugs-json</c> and <c>--pairs-json</c> opened the rounds
/// database through <c>RoundsDb.Open</c>, whose first line is <c>Directory.CreateDirectory</c>; <c>--real-method</c>,
/// <c>--file-at</c> and <c>--tree-at</c> did the same through their shared pair read; and <c>--providers</c> built the
/// consultation services, which provisioned <c>schemas/</c> under the data directory in a field initialiser. Measured
/// 2026-10-10 with <c>COAI_DATA_DIR</c> naming a missing child of a temp folder: those six left the folder behind, holding
/// <c>coai.db</c> or <c>schemas/</c>. A read that makes the folder it reports on is the write the extension refuses.</para>
/// <para><b>The list is the inventory</b> of every mode the extension launches as a reader. The extension's
/// <c>everyServerModeTheExtensionLaunches.test.ts</c> reads it from this file, so a mode the extension starts reading
/// is red there until it is listed here — and then it is held to the same promise.</para>
/// </remarks>
[Collection("console-out")]
public sealed class AReaderModeNeverMakesTheDataDirectoryTests : IDisposable
{
    private readonly string _parent = TempDir.For("coai-reader-").Path;
    private readonly string? _dirWas = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly string? _sideWas = Environment.GetEnvironmentVariable("COAI_DATA_SIDE");

    private string Missing => Path.Combine(_parent, "named-but-missing");

    // READER MODES — every mode the extension launches only to read (`everyServerModeTheExtensionLaunches.test.ts` parses
    // this block). Each row is the mode and the arguments that reach its read with a database that is not there.
    public static TheoryData<string[]> ReaderModes => new()
    {
        new[] { "--log" },
        new[] { "--log", "--paged", "--since", "2026-01-01T00:00:00Z" },
        new[] { "--findings", "--session", "s1", "--stage", "CodeReview", "--number", "1" },
        new[] { "--bugs-json" },
        new[] { "--pairs-json", "--limit", "5" },
        new[] { "--real-method", "--id", "1" },
        new[] { "--file-at", "--id", "1" },
        new[] { "--tree-at", "--id", "1" },
        new[] { "--trees" },
        new[] { "--round-counts" },
        new[] { "--round-counts-merged" },
        new[] { "--gate-counts" },
        // The page of a gate file (issue #1305): reads the file's folder and its session; a folder that is not there holds no such file, so it answers 65.
        new[] { "--gate-draw", "--file", "abcd1234.design-1", "--sha256", new string('a', 64) },
        new[] { "--round-authors" },
        new[] { "--features" },
        // The data folder backup's status (the "data folder backup" plan E1.S6): local files and one probe of the lease; a data folder that is not there is answered as `none` and made nowhere.
        new[] { "--backup-status" },
        // The data folder backup's restore points listed (E3 of the same plan): reads the backup home it is given and writes nothing; it never opens the data directory, so a root that is not there stays absent.
        new[] { "--backup-restore", "--list", "--from", Path.Combine(AppContext.BaseDirectory, "no-such-backup-home") },
        // The Claude mod's band: lists consultation files and reads the notices tail; answers three empty lists for a folder that is not there.
        new[] { "--band-json" },
        // The prompts and the commands the extension's page lists (epoch 4 E4 s2): the first reads override files under prompts/ of the data folder if there are any; the second reads the settings file for the roles hook text.
        new[] { "--prompts-json" },
        new[] { "--commands-json" },
        // What each item of a plan cost (v2 E3.S8): reads the rounds database read-only; the folder argument is this test's own build output, inside the checkout.
        new[] { "--plan-report", AppContext.BaseDirectory, "--json" },
        // The whole tree of a plan with status and report (epoch 4 E5 s1): reads the working tree and the rounds database read-only; this test's own build output has no feature.yaml, so it answers 65 and still makes nothing.
        new[] { "--plan-tree", AppContext.BaseDirectory, "--json" },
        // A work plan checked (epoch 3 E1 s2): reads the working tree and the settings file, never opens the data directory; this test's own build output has no feature.yaml, so it answers 65 and still makes nothing.
        new[] { "--validate-work", AppContext.BaseDirectory },
        // How much of a BA job's plan the orchestrator changed (epoch 3 E1 s4): reads the job folder and git; a missing named root has no job, so it answers 65 and makes nothing.
        new[] { "--role-delta", "r20260101000000-aaaaaaaa", "--at", "HEAD" },
        // The checks a coder job would run in a repository (epoch 3 E4 s7): reads the objects of the repository through read-only git and never opens the data directory; a folder that is not there answers 65 and still makes nothing.
        new[] { "--validate-toolchain", Path.Combine(AppContext.BaseDirectory, "no-such-repository") },
        new[] { "--version" },
        // Launched on a person's act, but it reads stdin and answers stdout only.
        new[] { "--check-security" },
        // Reads the Security lane's prompt texts from the data directory (`RolePrompts`) and prints them; writes nothing.
        new[] { "--security-prompt-text", "--ids", "redteam-authz" },
    };
    // END READER MODES

    public AReaderModeNeverMakesTheDataDirectoryTests()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", Missing);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", null);
    }

    [Theory]
    [MemberData(nameof(ReaderModes))]
    public async Task AReaderModeLeavesAMissingNamedDataDirectoryAbsent(string[] args)
    {
        // A mode that reads stdin (`--check-security`) reads an empty one here, never this test runner's own.
        var inWas = Console.In;
        Console.SetIn(new StringReader(string.Empty));
        int code;
        try
        {
            (_, code) = await Stdout.OfAsync(() => Program.RunAsync(args));
        }
        finally
        {
            Console.SetIn(inWas);
        }

        Directory.Exists(Missing).Should().BeFalse(
            $"`coai-mcp {string.Join(' ', args)}` exited {code} and left the missing data directory behind, holding: {Inside()}");
    }

    /// <summary>
    /// <c>--providers</c> through its injected seam: the real launcher would ask this machine's vault and its CLIs.
    /// </summary>
    [Fact]
    public async Task ProvidersLeavesAMissingNamedDataDirectoryAbsent_AndStillAnswers()
    {
        var output = new StringWriter();
        Program.Classify(["--providers"]).Should().Be(Program.Startup.Providers, "the seam below is what this mode runs");

        var code = await Program.ProvidersJsonCoreAsync(
            name => name == "COAI_DATA_DIR" ? Missing : null, new NothingAnswers(), output, _ => { });

        Directory.Exists(Missing).Should().BeFalse($"--providers left the missing data directory behind, holding: {Inside()}");
        code.Should().Be(0, "the providers' health does not depend on the data directory being there");
        output.ToString().Should().Contain("\"providers\"");
    }

    /// <summary>An attribute read that is refused — the database may be there; the disk would not say.</summary>
    private static FileAttributes Denied(string path) => throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.");

    private string Inside()
    {
        try
        {
            var found = Directory.EnumerateFileSystemEntries(Missing, "*", SearchOption.AllDirectories)
                .Select(entry => Path.GetRelativePath(Missing, entry));

            return string.Join(", ", found) is { Length: > 0 } listed ? listed : "(nothing)";
        }
        catch (DirectoryNotFoundException)
        {
            return "(not there)";
        }
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dirWas);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", _sideWas);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_parent, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A temp folder that outlives one run is litter, not a failed test.
        }
    }

    /// <summary>Every launch fails: no vault, no CLI — the providers answer is about configuration, not the data folder.</summary>
    private sealed class NothingAnswers : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(127, string.Empty, "not here", false));
    }
}
