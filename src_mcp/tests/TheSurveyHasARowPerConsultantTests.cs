using System.Text.Json;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E1.S5 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D13): <c>--consultants</c> has one row per consultant — a caller's first row keeps its
/// place and shape, so an older page still finds it — <c>--check-consultant</c> checks one consultant under its own key, and the consultation beat
/// removes the health of a further consultant that is no longer configured after seven days.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheSurveyHasARowPerConsultantTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-survey-many-").Path;
    private readonly string _temp = TempDir.For("coai-survey-many-temp-").Path;

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("FAKECLI_MODE", null);
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", null);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", null);
        foreach (var dir in (string[])[_data, _temp])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private sealed class Versions : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, "fakecli 9.9.9", string.Empty, TimedOut: false));
    }

    private static ConsultantChoice Codex(string name, string exe = "codex-on-this-machine") => new(name, Runtime: "codex", ExecutablePath: exe);

    private PanelSettings Settings(params ConsultantChoice[] consultants) => new()
    {
        Providers = [],
        DataDir = _data,
        ConsultEnabled = true,
        ReviewerTimeout = TimeSpan.FromSeconds(60),
        Consultants = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = consultants,
        },
    };

    private async Task<IReadOnlyList<JsonElement>> RowsAsync(PanelSettings settings)
    {
        var answer = await new ConsultantsSurvey(new ConsultantParts(settings, new Versions(), _ => { }, Noticing.None))
            .AnswerAsync(HostKind.Windows, DateTime.UtcNow, TestContext.Current.CancellationToken);
        var json = JsonSerializer.Serialize(answer, ConsultantsJsonContext.Default.ConsultantsAnswer);

        return [.. JsonDocument.Parse(json).RootElement.GetProperty("consultants").EnumerateArray().Select(row => row.Clone())];
    }

    private string Health(string name) =>
        Path.Combine(Directory.CreateDirectory(Path.Combine(_data, "consultations", "health")).FullName, name);

    private static string Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    [Fact]
    public async Task OneConsultantPerCaller_IsTheFourRowsOfToday_EachNamingItsConsultant()
    {
        var rows = await RowsAsync(Settings(Codex("codex-1")));

        rows.Select(row => Text(row, "callerKind")).Should().Equal("claude", "codex", "gemini", "other");
        Text(rows[0], "consultant").Should().Be("codex-1");
        Text(rows[0], "vendor").Should().Be("codex-1");
    }

    [Fact]
    public async Task ThreeConsultantsForOneCaller_GiveThreeRows_TheFirstKeepingItsPlace_AndTheFurtherOnesAfterTheFour()
    {
        var rows = await RowsAsync(Settings(Codex("codex-1"), Codex("codex-2"), Codex("codex-3")));

        rows.Select(row => Text(row, "callerKind")).Should().Equal("claude", "codex", "gemini", "other", "claude", "claude");
        rows.Select(row => Text(row, "consultant")).Take(1).Concat(rows.Skip(4).Select(row => Text(row, "consultant"))).Should().Equal("codex-1", "codex-2", "codex-3");
        rows.Skip(4).Should().OnlyContain(row => row.GetProperty("available").GetBoolean() && row.GetProperty("cli").GetProperty("probed").GetBoolean());
        rows.First(row => Text(row, "callerKind") == "claude").GetProperty("vendor").GetString().Should().Be("codex-1", "an older page finds the first row by its kind");
    }

    [Fact]
    public async Task AFurtherConsultantsHealth_ComesFromItsOwnKey_NotFromTheFirstOnes()
    {
        File.WriteAllText(Health("also-claude-codex-2.failure.json"),
            """{"utc":"2026-12-10T08:00:00.0000000Z","callerKind":"claude","vendor":"codex-2","model":"","kind":"quota","cure":"wait"}""");

        var rows = await RowsAsync(Settings(Codex("codex-1"), Codex("codex-2")));

        rows[4].GetProperty("lastFailure").GetProperty("vendor").GetString().Should().Be("codex-2");
        rows[4].GetProperty("failureCurrent").GetBoolean().Should().BeTrue();
        (rows[0].TryGetProperty("lastFailure", out var first) ? first.ValueKind : JsonValueKind.Null).Should().Be(JsonValueKind.Null, "the first consultant has no failure of its own");
    }

    [Fact]
    public async Task AFurtherConsultantThatCannotBeAsked_IsARowWithItsOwnReason_AndTheOthersAreProbed()
    {
        var rows = await RowsAsync(Settings(Codex("codex-1"), new ConsultantChoice("nobody", Runtime: "no-such-runtime")));

        rows[0].GetProperty("available").GetBoolean().Should().BeTrue();
        rows[4].GetProperty("available").GetBoolean().Should().BeFalse();
        Text(rows[4], "reason").Should().Contain("no-such-runtime");
        Text(rows[4], "consultant").Should().Be("nobody");
    }

    // ---------- the check ----------

    private async Task<(int Code, JsonElement Said, string Err)> CheckAsync(PanelSettings settings, params string[] args)
    {
        var (code, stdout, stderr) = await ConsultantCheckMode.AnswerAsync(
            settings, ["--check-consultant", .. args], new ProcessLauncher(), _temp, _ => { }, Noticing.None, TestContext.Current.CancellationToken);

        return (code, stdout.Length > 0 ? JsonDocument.Parse(stdout).RootElement.Clone() : default, stderr);
    }

    private static void FakeAnswers()
    {
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", """{"type":"thread.started","thread_id":"0198f2c1-check"}""" + "\n");
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", "marker: {{cwd-file:CHECK.md}}\ncanary: CANNOT");
    }

    [Fact]
    public async Task TheCheckOfAFurtherConsultant_RunsUnderItsOwnKey_AndTheFirstOnesStateIsUntouched()
    {
        FakeAnswers();
        var settings = Settings(Codex("codex-1", FakeCliExe), Codex("codex-2", FakeCliExe));

        var (code, said, err) = await CheckAsync(settings, "--caller", "claude", "--consultant", "codex-2");

        code.Should().Be(0, err);
        File.Exists(Health("also-claude-codex-2.check.json")).Should().BeTrue("the check of a further consultant is kept under its own key");
        File.Exists(Health("claude.check.json")).Should().BeFalse();
        said.GetProperty("vendor").GetString().Should().Be("codex-2");
    }

    [Fact]
    public async Task TheCheckWithNoConsultant_ChecksTheFirstUnderTheKindsOwnKey_AsToday()
    {
        FakeAnswers();
        var settings = Settings(Codex("codex-1", FakeCliExe), Codex("codex-2", FakeCliExe));

        var (code, said, err) = await CheckAsync(settings, "--caller", "claude");

        code.Should().Be(0, err);
        File.Exists(Health("claude.check.json")).Should().BeTrue();
        File.Exists(Health("also-claude-codex-2.check.json")).Should().BeFalse();
        said.GetProperty("vendor").GetString().Should().Be("codex-1");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task TheCheckOfAnEmptyConsultantName_IsAUsageError_LikeAnUnknownName_AndNeverTheFirstConsultant(string name)
    {
        FakeAnswers();
        var settings = Settings(Codex("codex-1", FakeCliExe), Codex("codex-2", FakeCliExe));

        var (code, said, err) = await CheckAsync(settings, "--caller", "claude", "--consultant", name);

        code.Should().Be(65, "a name that was given and is empty names nobody — the first is chosen only when the flag is left out");
        said.ValueKind.Should().Be(JsonValueKind.Undefined, "nothing was checked");
        err.Should().Contain("codex-1").And.Contain("codex-2");
        Directory.Exists(Path.Combine(_data, "consultations", "health")).Should().BeFalse("nothing was launched or written");
    }

    [Fact]
    public async Task TheCheckOfAConsultantNobodyConfigured_IsAUsageError_NamingTheOnesThatAre_AndNeverSixtyFour()
    {
        var settings = Settings(Codex("codex-1", FakeCliExe), Codex("codex-2", FakeCliExe));

        var (code, _, err) = await CheckAsync(settings, "--caller", "claude", "--consultant", "nobody");

        code.Should().Be(65);
        err.Should().Contain("nobody").And.Contain("codex-1").And.Contain("codex-2");
        Directory.Exists(Path.Combine(_data, "consultations", "health")).Should().BeFalse("nothing was launched or written");
    }

    // ---------- the beat ----------

    private void Aged(string name, int days)
    {
        File.WriteAllText(Health(name), "{}");
        File.SetLastWriteTimeUtc(Health(name), DateTime.UtcNow.AddDays(-days));
    }

    [Fact]
    public void TheBeat_RemovesNothing_WhenTheSettingCouldNotBeRead_BecauseNobodyIsKnownToBeConfigured()
    {
        Aged("also-claude-codex-2.answer.json", 30);
        var service = new ConsultationService(
            Settings(Codex("codex-1")) with { ConsultantsUnreadable = true }, new Versions(), null!, null!, null!, null!, Serilog.Core.Logger.None, _ => null, Noticing.None, VaultKeys.None("none"));

        service.Sweep(_ => true);

        File.Exists(Health("also-claude-codex-2.answer.json")).Should().BeTrue();
    }

    [Fact]
    public void TheBeat_RemovesAnUnconfiguredFurtherConsultantsFilesAfterSevenDays_AndNothingElse()
    {
        var configured = ConsultHealthKeys.Configured(Settings(Codex("codex-1"), Codex("codex-2")).Consultants);
        Aged("also-claude-gone.answer.json", 8);
        Aged("also-claude-gone.failure.json", 8);
        Aged("also-claude-gone.check.json", 8);
        Aged("also-claude-gone.check.lock", 8);
        Aged("also-codex-recent.answer.json", 6);
        Aged("also-claude-codex-2.answer.json", 30);
        Aged("claude.answer.json", 30);
        Aged("model-codex-1.check.json", 30);
        Aged("consultants.json", 30);

        var removed = ConsultationRetention.SweepFurtherHealth(_data, DateTime.UtcNow, configured, _ => { });

        removed.Should().Be(4);
        Directory.EnumerateFiles(Path.Combine(_data, "consultations", "health")).Select(Path.GetFileName)
            .Should().BeEquivalentTo("also-codex-recent.answer.json", "also-claude-codex-2.answer.json", "claude.answer.json", "model-codex-1.check.json", "consultants.json");
    }
}
