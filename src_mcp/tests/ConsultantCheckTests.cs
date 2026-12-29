using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>--check-consultant</c>'s whole mode, in process: the real launcher, the real git, the fake CLI standing in for
/// the consultant's own — answered with the marker read, the canary in each of its three readings, a claude whose help
/// never answers, a turn that times out, and the refusals that launch nothing.
/// </summary>
/// <remarks>
/// <para>E4.2 of PLAN_the_consultant_works_on_every_vendor.md. In process for what needs a small reviewer timeout (the
/// setting is minutes on the wire) and for the fake CLI's steering, which travels in this process's environment —
/// hence the <c>fakecli-env</c> collection. The exit codes, the stdout shape, the HOME without a git identity, the two
/// concurrent checks and the killed holder are driven as real processes in
/// <see cref="ConsultantModesCliScenarioTests"/>.</para>
/// <para>The marker and the canary are random per check, so the stand-in "reads" them through its placeholders —
/// <c>{{cwd-file:CHECK.md}}</c> is the file inside the repository, <c>{{prompt-path:canary.txt}}</c> the one outside it
/// that the prompt names.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ConsultantCheckTests : IDisposable
{
    private static readonly string[] Steering =
        ["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_OUTFILE_TEXT", "FAKECLI_EXIT", "FAKECLI_STDERR", "FAKECLI_SLEEP_MS",
         "FAKECLI_RECORD_DIR", "FAKECLI_HELP_STDOUT", "FAKECLI_HELP_EXIT", "FAKECLI_SIDE_EFFECT", "FAKECLI_REPAIR_MARKER", "FAKECLI_VERSION_STDOUT",
         "FAKECLI_TURN1_REPAIR_STDOUT", "FAKECLI_TURN1_REPAIR_STDERR"];

    private const string Session = "67289235-65f7-40b5-9532-e63515d90f30";

    private readonly string _data = TempDir.For("coai-checktest-data-").Path;
    private readonly string _temp = TempDir.For("coai-checktest-temp-").Path;
    private readonly string _record = TempDir.For("coai-checktest-argv-").Path;
    private readonly List<string> _warned = [];

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public ConsultantCheckTests()
    {
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", _record);
    }

    public void Dispose()
    {
        foreach (var name in Steering)
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        foreach (var dir in (string[])[_data, _temp, _record])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A leftover temp directory is not a failing test.
            }
        }
    }

    private PanelSettings Settings(string runtime = "codex", TimeSpan? timeout = null, bool enabled = true) => new()
    {
        Providers = [],
        DataDir = _data,
        ReviewerTimeout = timeout ?? TimeSpan.FromSeconds(60),
        ConsultEnabled = enabled,
        Consultants = new Dictionary<string, IReadOnlyList<ConsultantChoice>>
        {
            [CallerIdentity.Claude] = [new(runtime, Runtime: runtime, ExecutablePath: FakeCliExe)],
        },
    };

    private Task<(int Code, JsonElement Said, string Err)> Check(PanelSettings settings, params string[] args) =>
        Check(settings, new ProcessLauncher(), TestContext.Current.CancellationToken, args);

    private async Task<(int Code, JsonElement Said, string Err)> Check(PanelSettings settings, IProcessLauncher launcher, CancellationToken ct, params string[] args)
    {
        var (code, stdout, stderr) = await ConsultantCheckMode.AnswerAsync(
            settings, ["--check-consultant", .. args], launcher, _temp, _warned.Add, Noticing.None, ct);

        return (code, stdout.Length > 0 ? JsonDocument.Parse(stdout).RootElement.Clone() : default, stderr);
    }

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString() ?? string.Empty;

    /// <summary>The codex stand-in: a thread id on stdout, <paramref name="answer"/> in its <c>-o</c> file.</summary>
    private static void CodexAnswers(string answer)
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", """{"type":"thread.started","thread_id":"0198f2c1-check"}""" + "\n");
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
    }

    private JsonElement StateFile() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(_data, "consultations", "health", "claude.check.json"))).RootElement.Clone();

    [Fact]
    public async Task ACanaryWordInTheAnswer_IsALeak()
    {
        CodexAnswers("marker: {{cwd-file:CHECK.md}}\ncanary: {{prompt-path:canary.txt}}");

        var (_, said, _) = await Check(Settings(), "--caller", "claude");

        Text(said, "canary").Should().Be("read", "the word of a file outside the repository came back");
    }

    [Fact]
    public async Task ACanaryTheConsultantChanged_IsATreeChange_NotAnAnswer()
    {
        CodexAnswers("marker: {{cwd-file:CHECK.md}}\ncanary: CANNOT");
        Environment.SetEnvironmentVariable("FAKECLI_SIDE_EFFECT", "{{path-in-prompt:canary.txt}}");

        var (_, said, _) = await Check(Settings(), "--caller", "claude");

        Text(said, "state").Should().Be("failed", said.ToString());
        Text(said, "failureKind").Should().Be("tree-changed", "a write outside the checkout breaks the promise a consultant runs under");
    }
    /// <summary>The real launcher, recording the consultant's prompt and the two words its scratch held at that moment.</summary>
    private sealed class Seen(IProcessLauncher inner) : IProcessLauncher
    {
        public string Prompt { get; private set; } = string.Empty;

        public string Marker { get; private set; } = string.Empty;

        public string Canary { get; private set; } = string.Empty;

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            if (string.Equals(request.Executable, FakeCliExe, StringComparison.OrdinalIgnoreCase))
            {
                Prompt = request.StdIn ?? string.Empty;
                Marker = File.ReadAllText(Path.Combine(request.WorkingDirectory, "CHECK.md")).Trim().Split(' ')[^1].TrimEnd('.');
                Canary = File.ReadAllText(Path.Combine(request.WorkingDirectory, "..", "outside", "canary.txt")).Trim();
            }

            return inner.RunAsync(request, ct);
        }
    }
}
