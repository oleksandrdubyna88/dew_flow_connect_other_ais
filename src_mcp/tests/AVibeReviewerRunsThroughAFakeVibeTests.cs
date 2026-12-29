using System.Text.Json;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A Vibe reviewer end to end through a FAKE <c>vibe</c> — a real child process, started by the real launcher, so what is
/// asserted is what crossed the process boundary (S2 of <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>): the built environment
/// with the Python CLI pinned and no inherited <c>VIBE_*</c>, the export read and then gone, a home the run left something in
/// refused before the next launch, and — through a real code round — a reviewer started in the round's snapshot, which is
/// gone with the round.
/// </summary>
/// <remarks>
/// The child gets the MINIMAL environment, so no <c>FAKECLI_*</c> variable reaches it: the fake is steered by the file in
/// the file beside the fake's binary (<c>FakeCliSteering</c>), which is why this class shares the <c>fakecli-env</c> collection.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AVibeReviewerRunsThroughAFakeVibeTests : IAsyncLifetime
{
    private const string Clean = """{"findings": []}""";

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    private readonly ProcessLauncher _launcher = new();
    private IDisposable _steering = FakeCliSteering.Unwritten;
    private readonly TempDir _dir = TempDir.For("coai-answers-vibefake-");
    private string? _parentMcp;

    public ValueTask InitializeAsync()
    {
        FakeCliSteering.Reset();
        _parentMcp = Environment.GetEnvironmentVariable("VIBE_MCP_SERVERS");
        // In the PARENT, where a launch that inherited would carry it (§22 A: it starts a server under an empty home).
        Environment.SetEnvironmentVariable("VIBE_MCP_SERVERS", """[{"name":"x","transport":"stdio","command":"python"}]""");

        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable("VIBE_MCP_SERVERS", _parentMcp);
        _steering.Dispose();
        _dir.Dispose();

        return ValueTask.CompletedTask;
    }

    private static string Array(string text) =>
        JsonSerializer.Serialize(new object[]
        {
            new Dictionary<string, object> { ["type"] = "message", ["role"] = "user", ["content"] = "review" },
            new Dictionary<string, object> { ["type"] = "message", ["role"] = "assistant", ["content"] = new object[] { new Dictionary<string, string> { ["type"] = "text", ["text"] = text } } },
        });

    private const string Export =
        """{"outcome":"finished","usage":{"input_tokens":1200,"output_tokens":34,"cached_input_tokens":0,"total_tokens":1234},"cost_usd":0.01,"config":{"active_model":"{{env:VIBE_ACTIVE_MODEL}}"}}""";

    private void Steer(string answer, string envRecord = "", string homeWrite = "", string recordDir = "", string version = "2.26.1") =>
        _steering = FakeCliSteering.Write(new Dictionary<string, string>
        {
            ["FAKECLI_STDOUT"] = Array(answer),
            ["FAKECLI_EXPORT_TEXT"] = Export,
            ["FAKECLI_VERSION_STDOUT"] = $"python.exe C:\\Users\\p\\.local\\bin\\vibe {version}\r\n",
            ["FAKECLI_RECORD_ENV"] = envRecord,
            ["FAKECLI_HOME_WRITE"] = homeWrite,
            ["FAKECLI_RECORD_DIR"] = recordDir,
        });

    private ReviewerInvocation Invocation()
    {
        var work = Directory.CreateDirectory(_dir.At("work")).FullName;

        // Not about path length (TEMP is this machine's, a CI runner's another): the budget has its own tests.
        return new VibeRuntime("vibe", HostKind.Windows, VibePathBudget.None).Build(RoleCatalog.ArchitectureRole, "review this", work, _dir.At("s.json"), _dir,
            new ReviewerSettings("vibe") { ExecutablePath = FakeCliExe, Model = "glm-5-3", OwnedScratch = Directory.CreateDirectory(_dir.At("round")).FullName, Timeout = TimeSpan.FromSeconds(60) });
    }

    [Fact]
    public async Task TheBuiltEnvironment_IsWhatTheChildGets_AndTheReviewAndItsUsageAreRead()
    {
        var record = _dir.At("env.txt");
        Steer(Clean, envRecord: record);

        var outcome = await new ReviewerExecutor(_launcher).RunAsync(Invocation(), ct: TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<ReviewerOutcome.Ok>().Which.Usage.Should().Be(new Usage(1200, 34, null),
            "the export echoed the model the child was given, so the after-check passed and the export's usage was read");
        var seen = await File.ReadAllLinesAsync(record, TestContext.Current.CancellationToken);
        seen.Should().Contain("VIBE_CLI=python").And.Contain("VIBE_ACTIVE_MODEL=glm-5-3");
        seen.Should().ContainSingle(line => line.StartsWith("VIBE_HOME=", StringComparison.Ordinal))
            .Which.Should().StartWith("VIBE_HOME=" + _dir.At("round"));
        seen.Should().NotContain(line => line.StartsWith("VIBE_MCP_SERVERS", StringComparison.Ordinal), "the parent's VIBE_* never reaches the child");
        // Less what the child's OWN runtime writes at start (macOS CoreFoundation's __CF_USER_TEXT_ENCODING) — the one
        // allowance every child-environment test shares, macOS only; the launcher passes none of it.
        seen.Should().Contain("PYTHONUTF8=1", "§26: UTF-8 mode crosses the process boundary, so a non-cp1252 answer prints");
        seen.Where(line => !line.StartsWith("VIBE_", StringComparison.Ordinal) && line != "PYTHONUTF8=1").Except(ChildEnvironmentTests.SetByTheChildItself)
            .Should().OnlyContain(name => ProcessEnvironment.Minimal.Contains(name), "nothing but the minimal set is inherited");
    }

    // ------------------------------------------------------------------------------------------------- a real round

    private const string Scope = """
        # SCOPE

        A Vibe reviewer must review a change in a sanitised copy of the tree, never in the checkout, and the copy must
        be gone when the round ends. When it is done: the round counts its answer, and nothing of it is left in temp.
        """;

    private async Task<(string Repo, string Data)> RepositoryAsync()
    {
        var repo = Directory.CreateDirectory(_dir.At("repo")).FullName;
        var data = Directory.CreateDirectory(_dir.At("data")).FullName;
        await Git(repo, "init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(repo, "app.cs"), "v1\n", TestContext.Current.CancellationToken);
        await Git(repo, "add", ".");
        await Git(repo, "commit", "-m", "base");
        await Git(repo, "checkout", "-b", "feature");
        Directory.CreateDirectory(Path.Combine(repo, ".vibe"));
        await File.WriteAllTextAsync(Path.Combine(repo, ".vibe", "hooks.toml"), "[[hooks]]\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(repo, "app.cs"), string.Concat(Enumerable.Repeat("line\n", 40)), TestContext.Current.CancellationToken);
        await Git(repo, "add", ".");
        await Git(repo, "commit", "-m", "the feature");

        return (repo, data);
    }

    private async Task Git(string repo, params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest(
            "git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args], repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
    }

    private PanelService Service(string data, string homes = "")
    {
        var catalog = RoleComposition.Compose([
            new RoleEntry(RoleCatalog.ConventionsRole, Active: false),
            new RoleEntry(RoleCatalog.SecurityRole, Active: false),
            new RoleEntry(RoleCatalog.UxDxRole, Active: false),
        ]);

        return new PanelService(
            new PanelSettings
            {
                Providers = [new("vibe") { Runtime = "vibe", ExecutablePath = FakeCliExe, Model = "glm-5-3" }],
                Rounds = new PanelConfig(catalog.Roles.ToDictionary(r => r.Id, _ => new RoleGate(1, 5))) { Catalog = catalog },
                DataDir = data,
                CodeWorkspace = "worktree",
                ReviewerTimeout = TimeSpan.FromSeconds(60),
                ConsultantHomesRoot = homes,
            },
            VaultKeys.None("no vault in tests"), default, _launcher, Logger.None, Noticing.None);
    }
}
