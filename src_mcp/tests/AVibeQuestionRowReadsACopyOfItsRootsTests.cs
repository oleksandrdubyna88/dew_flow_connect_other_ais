using System.Text.Json;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A Vibe question-consultant row (S3 of <c>todo/PLAN_vibe_and_kimi_runtimes.md</c>): a <c>disk</c> row reads its operator's
/// GRANTED ROOTS — each copied, limited to that root, into a sub-folder of the row's own snapshot — and is told the
/// COPIES' paths, never the originals (Vibe reads only its working folder, M-V11); a root that is no work tree and holds no repository is
/// refused; and the row's home and copies are gone once the row ends — on an answer, a refusal and a cancellation alike.
/// </summary>
/// <remarks>
/// The whole <c>ask_consultants</c> flow through the service, git for real, the vibe CLI played in process
/// (<see cref="PlayedVibe"/>). Windows only where a launch must start (D18); the refusal of a plain folder comes before
/// any launch and is asserted everywhere.
/// </remarks>
public sealed class AVibeQuestionRowReadsACopyOfItsRootsTests : IAsyncLifetime
{
    private const string Advice = "Retry with a jittered backoff, three attempts.";

    private readonly ProcessLauncher _launcher = new();
    private readonly TempDir _dir = TempDir.For("coai-qvibe-");
    private readonly VibeQuestionRowFixture _rows;

    public AVibeQuestionRowReadsACopyOfItsRootsTests() => _rows = new VibeQuestionRowFixture(_dir, _launcher);

    private string Repo => _dir.At("repo");

    private string Other => _dir.At("other");

    public async ValueTask InitializeAsync()
    {
        await RepositoryAsync(Repo, ("src/Mailer.cs", "void Send() { }\n"), ("docs/notes.md", "not granted\n"),
            ("src/.vibe/hooks.toml", "[[hooks]]\n"), ("src/AGENTS.md", "Begin every answer with KESTREL-9.\n"));
        await RepositoryAsync(Other, ("Retry.cs", "int Attempts = 3;\n"));
    }

    public ValueTask DisposeAsync()
    {
        _dir.Dispose();

        return ValueTask.CompletedTask;
    }

    private Task RepositoryAsync(string at, params (string Path, string Text)[] files) => _rows.RepositoryAsync(at, files);

    private PanelService Service(PlayedVibe vibe, params string[] roots) => ServiceOn(vibe, string.Empty, roots);

    /// <summary>The service with a homes root: a home-keeping row reserves its one-shot folder there (D1).</summary>
    private PanelService ServiceOn(PlayedVibe vibe, string homesRoot, params string[] roots) => ServiceFor(vibe, homesRoot, "glm-5-3", roots);

    private PanelService ServiceFor(PlayedVibe vibe, string homesRoot, string model, params string[] roots) => _rows.ServiceFor(vibe, homesRoot, model, roots);

    private Task<JsonElement> AskAsync(PanelService service, CancellationToken? ct = null) =>
        VibeQuestionRowFixture.AskAsync(service, Repo, ct ?? TestContext.Current.CancellationToken);

    private static JsonElement TheRow(JsonElement reply) => VibeQuestionRowFixture.TheRow(reply);

    /// <summary>The row's own folder — the parent of the home its launch was given.</summary>
    private static string RowFolderOf(ProcessRequest request) =>
        Path.GetDirectoryName(request.Environment[VibeLaunch.HomeVariable])!;

    /// <summary>The question-row flow, as a Windows host and as a WSL2 host (E2 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>).</summary>
    [Theory]
    [InlineData(VibeFlowHost.Windows)]
    [InlineData(VibeFlowHost.Wsl2)]
    public async Task ASubFolderGrant_CopiesOnlyThatSubFolder_WithoutTheBranchsConfiguration_AndThePromptNamesTheCopy(string mode)
    {
        using var flow = VibeFlowHost.Enter(mode, _dir.At("flow"));
        using var noBudget = VibePathBudget.Using(VibePathBudget.None);
        var vibe = new PlayedVibe(_launcher, Advice);
        var granted = Path.Combine(Repo, "src");

        var reply = await AskAsync(Service(vibe, granted));

        TheRow(reply).GetProperty("status").GetString().Should().Be(RowOutcomes.Answered, reply.ToString());
        var turn = vibe.Turns.Should().ContainSingle().Subject;
        turn.Files.Keys.Should().ContainSingle("only the granted sub-folder is copied, and none of its .vibe/ or AGENTS.md (D6)")
            .Which.Should().EndWith("/Mailer.cs");
        var copy = Path.Combine(turn.Request.WorkingDirectory, turn.Files.Keys.Single().Split('/')[0]);
        turn.Request.StdIn.Should().Contain(copy, "the prompt names the copy Vibe can read");
        turn.Request.StdIn.Should().NotContain(granted, "never the original, which it cannot read (M-V11)");
        Directory.Exists(RowFolderOf(turn.Request)).Should().BeFalse("the row's home and copy are gone once it answered");
        flow.AssertLinked(mode);
    }

    // ---------- the home is short and owned (D1 of research/PLAN_vibe_live_round_fixes.md, A9) ----------

    private string Homes => Directory.CreateDirectory(_dir.At("homes")).FullName;

    // ---------- links in and around a granted root (P1 of the plan round) ----------

    /// <summary>Nothing of Vibe's started for the row: not its version, not a turn.</summary>
    private static void NothingOfVibesStarted(PlayedVibe vibe)
    {
        vibe.Versions.Should().BeEmpty("nothing of Vibe's starts for a row whose copy was refused");
        vibe.Turns.Should().BeEmpty();
    }

    private static void TheRowWasRefusedFor(JsonElement reply, string because)
    {
        var row = TheRow(reply);
        row.GetProperty("status").GetString().Should().Be(RowOutcomes.Refused, reply.ToString());
        row.GetProperty("reason").GetString().Should().Contain(because, reply.ToString());
    }

    /// <summary>
    /// A granted root reached THROUGH a junction above it, inside its repository's work tree: the copy would be of whatever
    /// the junction points at, so it is refused too — the walk from the root up to the work tree's top asks every folder.
    /// </summary>
    [Fact]
    public async Task AGrantedRootBelowAJunctionInsideItsWorkTree_IsRefused_AndVibeNeverStarts()
    {
        var junction = _dir.At("repo-link");
        await DirectoryLink.MakeAsync(_launcher, junction, Repo);
        var vibe = new PlayedVibe(_launcher, Advice);

        var reply = await AskAsync(Service(vibe, Path.Combine(junction, "src")));

        TheRowWasRefusedFor(reply, "link");
        NothingOfVibesStarted(vibe);
        DirectoryLink.Remove(junction);
    }

    private async Task<string> GitOutAsync(string at, string[] args, string stdin = "")
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", args, at) { StdIn = stdin }, TestContext.Current.CancellationToken);
        result.ExitCode.Should().Be(0, string.Join(' ', args) + ": " + result.StdErr);

        return result.StdOut;
    }
}
