using System.Diagnostics;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>--consultants</c> and <c>--check-consultant</c> run as the PROCESSES the panel runs: the exit codes, the one
/// document on stdout, the file written for the other side, a HOME with no git identity, two checks at once, and a
/// check killed mid-turn.
/// </summary>
/// <remarks>
/// <para>Epic 4 of PLAN_the_consultant_works_on_every_vendor.md. The panel reaches these two modes through a spawn and
/// nothing else, so only a real process can show what it reads: 0 / 65 / 74 and never 64, exactly one JSON document,
/// and — for the lock — what two PROCESSES do, which two objects in one process cannot prove
/// (<c>EngineLease</c>'s own cross-process test is the precedent).</para>
/// <para>Every child gets its own data directory, its own temp directory (so its scratch is observable) and the fake
/// CLI's steering in ITS environment — never this process's, which the in-process suites mutate — with every inherited
/// <c>FAKECLI_*</c>, <c>COAI_CREDS_KEY</c> and consultant setting removed first.</para>
/// </remarks>
public sealed class ConsultantModesCliScenarioTests : IDisposable
{
    /// <summary>A check runs a consultant turn through the fake CLI, so a run gets three minutes, not the default one.</summary>
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(3);

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private readonly string _data = TempDir.For("coai-modes-data-").Path;
    private readonly string _temp = TempDir.For("coai-modes-temp-").Path;
    private readonly string _record = TempDir.For("coai-modes-argv-").Path;

    public void Dispose()
    {
        foreach (var dir in (string[])[_data, _temp, _record])
        {
            try
            {
                Runners.Files.GitScratch.DeleteEvenIfReadOnly(dir);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A leftover temp directory is not a failing test.
            }
        }
    }

    /// <summary>
    /// The caller map every child reads: three definitions on the fake CLI — codex-, claude- and antigravity-shaped —
    /// and one legacy reference to a reviewer row nobody has, which resolves to nothing.
    /// </summary>
    /// <remarks>
    /// All four kinds are pinned: the shipped map resolves every kind to a REAL CLI by runtime name, and a test that
    /// left one to it would probe whatever claude or codex this machine has installed.
    /// </remarks>
    private static string Consultants() =>
        JsonSerializer.Serialize(new Dictionary<string, Dictionary<string, string>>
        {
            ["claude"] = Definition("codex"),
            ["codex"] = Definition("claude"),
            ["gemini"] = Definition("antigravity"),
            ["other"] = new() { ["vendor"] = "nobody" },
        });

    private static Dictionary<string, string> Definition(string runtime) =>
        new() { ["vendor"] = runtime, ["runtime"] = runtime, ["executablePath"] = FakeCliExe };

    /// <summary>The shared runner's start info, with this suite's environment shaped on top of it.</summary>
    /// <remarks>
    /// The inherited <c>COAI_*</c> sweep also removes the <c>COAI_DATA_DIR</c> the shared builder set; it is
    /// set again straight after, so the order stays what it always was: sweep, then this suite's values,
    /// then the test's steering — which may override any of them, the data directory included.
    /// </remarks>
    private ProcessStartInfo Info(IReadOnlyDictionary<string, string> steering, params string[] args)
    {
        var info = OneShotProcess.StartInfo(_data, args);
        foreach (var name in info.Environment.Keys.Where(Inherited).ToList())
        {
            info.Environment.Remove(name);
        }

        info.Environment["COAI_DATA_DIR"] = _data;
        info.Environment["COAI_CONSULTANTS"] = Consultants();
        info.Environment["COAI_CONS_ENABLED"] = "true";
        info.Environment["COAI_REVIEWER_TIMEOUT_MINUTES"] = "2";
        info.Environment["FAKECLI_MODE"] = "vendor";
        info.Environment["FAKECLI_RECORD_DIR"] = _record;
        info.Environment["FAKECLI_STDOUT"] = """{"type":"thread.started","thread_id":"0198f2c1-check"}""" + "\n";
        info.Environment["FAKECLI_OUTFILE_TEXT"] = "marker: {{cwd-file:CHECK.md}}\ncanary: CANNOT";
        // The scratch lands HERE, where the test can see whether it was deleted.
        foreach (var name in (string[])["TEMP", "TMP", "TMPDIR"])
        {
            info.Environment[name] = _temp;
        }

        foreach (var (name, value) in steering)
        {
            info.Environment[name] = value;
        }

        return info;
    }

    private static bool Inherited(string name) =>
        name.StartsWith("FAKECLI_", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("COAI_", StringComparison.OrdinalIgnoreCase);

    private (int Code, string Out, string Err) Run(IReadOnlyDictionary<string, string> steering, params string[] args) =>
        OneShotProcess.Run(Info(steering, args), Deadline);

    private (int Code, string Out, string Err) Run(params string[] args) => Run(new Dictionary<string, string>(), args);

    private static JsonElement Row(string answer, string kind) =>
        JsonDocument.Parse(answer).RootElement.GetProperty("consultants").EnumerateArray()
            .Single(row => row.GetProperty("callerKind").GetString() == kind).Clone();

    private string StatePath => Path.Combine(_data, "consultations", "health", "claude.check.json");

    /// <summary>
    /// The stdio server writes the same answer once in the background after it starts — for the other side, which
    /// cannot run this side's binary — and says nothing on stdout, which carries the protocol.
    /// </summary>
    [Fact]
    public async Task TheServer_WritesTheConsultantsInTheBackground_AndNothingReachesTheProtocol()
    {
        var info = Info(new Dictionary<string, string> { ["FAKECLI_STDOUT"] = "fakecli 9.9.9" });
        info.RedirectStandardInput = true;
        var written = Path.Combine(_data, "consultations", "health", "consultants.json");
        using var server = Process.Start(info)!;
        var stdout = server.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        _ = server.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        try
        {
            await Until(() => File.Exists(written), "the server never wrote consultants.json");
            Row(File.ReadAllText(written), "claude").GetProperty("cli").GetProperty("version").GetString().Should().Be("fakecli 9.9.9");
        }
        finally
        {
            // Closing stdin is how a client ends its server.
            server.StandardInput.Close();
            if (!server.WaitForExit(30_000))
            {
                server.Kill(entireProcessTree: true);
            }
        }

        (await stdout).Should().BeEmpty("not one byte reaches the protocol stream without a request");
    }

    private JsonElement ReadState() =>
        JsonDocument.Parse(File.ReadAllText(StatePath)).RootElement.Clone();

    private static async Task Until(Func<bool> condition, string because)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException(because);
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
