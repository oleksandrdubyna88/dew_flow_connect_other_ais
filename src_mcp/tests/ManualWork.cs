using System.Text.Json;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using CoaiMcp.Server.ManualTests;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>A repository with a branch, its session, and the gate of the manual tests over them: real git and real files, no reviewer.</summary>
internal sealed class ManualWork : IDisposable
{
    public const string Issue = "https://example.org/made/up/issues/7";
    private readonly TempDir _root = TempDir.For("coai-manual-");
    private readonly ProcessLauncher _launcher = new();
    private int _round;

    public ManualWork(string? data = null)
    {
        Data = data ?? _root.At("data");
        Repo = _root.At("wt-some-folder");
        Directory.CreateDirectory(Data);
        Directory.CreateDirectory(Repo);
        Git("init", "-q", "-b", "feature");
        Git("remote", "add", "origin", "git@example.org:someone/shop.git");
        Commit("one");
        Store = new SessionStore(Data);
        Gate = new ManualGate(
            Data, Store, _launcher, new WorktreeManager(_launcher, _root.At("worktrees"), _ => { }), TimeProvider.System, _ => true,
            record => new ManualProjection(Data, Serilog.Core.Logger.None).Write(record));
    }

    public string Data { get; }

    public string Repo { get; }

    public SessionStore Store { get; }

    public ManualGate Gate { get; }

    public ManualPlace Place => new(Repo, "feature", string.Empty);

    public void Dispose() => _root.Dispose();

    public string Git(params string[] args)
    {
        var run = _launcher.RunAsync(new ProcessRequest("git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args], Repo)).GetAwaiter().GetResult();
        run.ExitCode.Should().Be(0, run.StdErr);

        return run.StdOut.Trim();
    }

    public void Commit(string text)
    {
        File.WriteAllText(Path.Combine(Repo, "app.txt"), text);
        Git("add", ".");
        Git("commit", "-q", "-m", text);
    }

    public static PersonCheck Check(string id, string when = PersonCheck.Before, string title = "Look at the total") => new(
        id, when, title, "the checkout", "the shop window", ["Open it", "Look"], "the total is there", "no total", new WhyHuman("looks", "a person sees it"),
        when == PersonCheck.After ? "the store shows it only to a released version" : null);

    /// <summary>A tests round of the present commit that was resolved.</summary>
    public void Reviewed(params PersonCheck[] checks) => Reviewed(new PersonChecks(checks, [], string.Empty));

    public void Reviewed(PersonChecks checks)
    {
        var state = new SessionState("abcd1234", Repo, "feature", new PanelConfig()) with { Stage = Stage.Done, PlanProceeded = true };
        Store.Save(new PersistedSession(state, []) { Manual = new TestsRoundChecks(checks, ++_round, Git("rev-parse", "HEAD"), Settled: true) });
    }

    public Task<(ShowManualTestsAnswer? Answer, string Refusal)> Show(params ManualAskTest[] tests) => Show(null, string.Empty, string.Empty, tests);

    public Task<(ShowManualTestsAnswer? Answer, string Refusal)> Show(ManualRelease? release, string replace, string again, params ManualAskTest[] tests) => Gate.ShowAsync(
        Place, new ManualShow(new ManualAsk("ru", "Сумма", "Суммы не было", Issue, null, new ManualAskBuild("окно магазина", "версия 1.2.3"), tests), release, replace, again),
        new GateAsker("shop agent", null), CancellationToken.None);

    public ChoiceAnswer Send(string fileId, params ManualSentAnswer[] answers)
    {
        var sent = new ManualSent(answers);
        var round = ManualFiles.Read(Data, ManualFiles.Parse(fileId)!.Value.Record)!.Rounds.Single(one => one.Meta.FileId == fileId);

        return ManualSending.Record(Data, fileId, round.Meta.Sha256, sent, JsonSerializer.SerializeToUtf8Bytes(sent, ServerJsonContext.Default.ManualSent), TimeProvider.System);
    }

    public async Task<ManualTestResultAnswer> Result() => (await Gate.ResultAsync(Place, DateTimeOffset.MinValue, CancellationToken.None)).Answer!;
}
