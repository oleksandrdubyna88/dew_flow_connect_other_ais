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

    private string Health(string name) =>
        Path.Combine(Directory.CreateDirectory(Path.Combine(_data, "consultations", "health")).FullName, name);

    private static string Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    // ---------- the check ----------

    private async Task<(int Code, JsonElement Said, string Err)> CheckAsync(PanelSettings settings, params string[] args)
    {
        var (code, stdout, stderr) = await ConsultantCheckMode.AnswerAsync(
            settings, ["--check-consultant", .. args], new ProcessLauncher(), _temp, _ => { }, Noticing.None, TestContext.Current.CancellationToken);

        return (code, stdout.Length > 0 ? JsonDocument.Parse(stdout).RootElement.Clone() : default, stderr);
    }

    // ---------- the beat ----------

    private void Aged(string name, int days)
    {
        File.WriteAllText(Health(name), "{}");
        File.SetLastWriteTimeUtc(Health(name), DateTime.UtcNow.AddDays(-days));
    }
}
