using System.Collections.Concurrent;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1201: with the full project, a code round and a tests round give every reviewer that reads files a copy of the committed
/// files without the ones that configure an AI CLI, and never the reviewed branch's own tree. A miss lets the branch under review
/// configure its reviewer, or sends a reviewer to look for code it was not given.
/// </summary>
/// <remarks>The gates' reviewers are <see cref="TheGatesReviewersSeeTheCodeTests"/>.</remarks>
[Collection("fakecli-env")]
public sealed class EveryReviewerThatReadsFilesStartsInTheCopyTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";
    private const string Scope =
        "The sidebar gets two new sections, one for the design gates and one for the architecture gates of every open session; both must be there after a restart. The old list of active gates goes away. No other section of the sidebar changes, and no setting is added.";

    /// <summary>One committed file for every place a shipped reviewer CLI takes project settings or instructions from, and the environment files.</summary>
    private static readonly string[] Settings =
    [
        "AGENTS.md", "CLAUDE.md", "GEMINI.md", ".mcp.json", ".env", "api/.env.local", ".claude/settings.json", ".codex/config.toml", ".gemini/settings.json",
        ".agents/hooks.json", ".agent/hooks.json", "_agents/hooks.json", "_agent/hooks.json", ".vibe/hooks.toml", ".kimi-code/config.toml",
    ];

    private readonly Looking _looking = new();

    /// <summary>One reviewer at the moment it started: its CLI, what it was told, the files of the folder it was given for the code, and for agy the text of the file list.</summary>
    private sealed record Seen(string Cli, string Prompt, IReadOnlyList<string> Files, string ListedForIt);

    /// <summary>The real launcher, which writes down what each reviewer was given; with <see cref="NoCopy"/> git does not list the tree the copy is made from.</summary>
    private sealed class Looking : IProcessLauncher
    {
        private readonly ProcessLauncher _inner = new();

        public ConcurrentQueue<Seen> Reviewers { get; } = new();

        public bool NoCopy { get; set; }

        public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            if (NoCopy && request.Arguments.Contains("ls-files") && request.Arguments.Contains("--stage"))
            {
                return new ProcessResult(128, string.Empty, "fatal: the index is broken", TimedOut: false);
            }

            if (request.Executable != FakeCliExe || request.StdIn is not { Length: > 0 } prompt)
            {
                return await _inner.RunAsync(request, ct);
            }

            var seen = Look(request, prompt);
            Reviewers.Enqueue(seen);

            return await _inner.RunAsync(request, ct) is var answered && Envelopes.TryGetValue(seen.Cli, out var envelope) ? answered with { StdOut = envelope } : answered;
        }

        /// <summary>A clean answer as the CLI itself wraps it; codex writes its own to a file, which the stand-in does.</summary>
        private static readonly IReadOnlyDictionary<string, string> Envelopes = new Dictionary<string, string>
        {
            ["claude"] = """{"result": "{\"findings\": []}"}""",
            ["antigravity"] = """{"event": "result", "result": {"response": "{\"findings\": []}"}}""",
        };

        /// <summary>agy starts in coai's own folder and is given the code by <c>--add-dir</c>; every other CLI is given its working folder.</summary>
        private static Seen Look(ProcessRequest request, string prompt)
        {
            var given = request.Arguments.Zip(request.Arguments.Skip(1)).Where(pair => pair.First == "--add-dir").Select(pair => pair.Second).ToList();
            var agy = request.Arguments.Contains(AntigravityReadOnly.AgentArguments[1]);

            return new Seen(agy ? "antigravity" : request.Arguments.Contains("exec") ? "codex" : "claude", prompt, FilesIn(agy ? given.FirstOrDefault("") : request.WorkingDirectory),
                agy && given.Count > 1 ? string.Join('|', Directory.GetFiles(given[1], "*", SearchOption.AllDirectories).Select(File.ReadAllText)) : string.Empty);
        }
    }

    private static IReadOnlyList<string> FilesIn(string folder) => folder.Length == 0
        ? []
        : [.. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))];

    private PanelService Service(params string[] runtimes) => new(
        Defaults() with
        {
            CodeWorkspace = "worktree",
            Providers = [.. runtimes.Select(id => new ProviderSettings(id) { Enabled = true, Runtime = id, ExecutablePath = FakeCliExe, Model = "m" })],
        },
        VaultKeys.None("no vault in tests"), default, _looking, Logger.None, Noticing.None);

    /// <summary>A branch that changes a source file and every settings file, with a proceeded plan.</summary>
    private async Task ReadyForTheCodeRound(PanelService service)
    {
        foreach (var path in (string[])[.. Settings, "src/sidebar.ts"])
        {
            var full = Path.Combine(_repo, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, $"the text of {path}\n", TestContext.Current.CancellationToken);
        }

        await Git("add", "--force", ".");
        await Git("commit", "-m", "the change");
        await PlanRound(service, Branch, Scope);
        await service.ResolveAsync(_repo, Branch, "[]");
        _looking.Reviewers.Clear();
    }

    private Task<string> CodeRound(PanelService service) => service.ReviewCodeAsync(_repo, Branch, "main", Scope);

    private Task<string> TestsRound(PanelService service) => service.ReviewTestsAsync(_repo, Branch, "main",
        """[{"name": "the sections survive a restart", "suite": "critical"}]""",
        "Both sections are in the sidebar for every open session, also after a restart of the editor. The old list of active gates is gone. Nothing else in the sidebar moved, and there is no new setting to explain to a person.",
        """[{"check": "open two sessions and read the sidebar", "by": "claude"}]""", string.Empty, string.Empty, TestContext.Current.CancellationToken);

    [Fact]
    public async Task In_a_code_round_and_a_tests_round_each_CLI_is_given_the_code_without_the_branchs_settings()
    {
        var service = Service("codex", "claude", "antigravity");
        await ReadyForTheCodeRound(service);
        var commit = (await _launcher.RunAsync(new ProcessRequest("git", ["rev-parse", "HEAD"], _repo), TestContext.Current.CancellationToken)).StdOut.Trim()[..12];

        HadTheCode(await CodeRound(service), commit);
        await service.ResolveAsync(_repo, Branch, "[]");
        HadTheCode(await TestsRound(service), commit);
    }

    private void HadTheCode(string round, string commit)
    {
        _looking.Reviewers.Select(reviewer => reviewer.Cli).Distinct().Should().BeEquivalentTo(["codex", "claude", "antigravity"], round);
        while (_looking.Reviewers.TryDequeue(out var reviewer))
        {
            reviewer.Files.Should().Contain("src/sidebar.ts", reviewer.Cli).And.NotContain(".git").And.NotIntersectWith(Settings);
            reviewer.Prompt.Should().Contain($"committed files at commit {commit}", reviewer.Cli)
                .And.Contain("the text of CLAUDE.md", "the project's rules reach the prompt though their file is not in the copy")
                .And.Contain("_agents/hooks.json", "a change to a file that is not in the copy is in the diff");
            if (reviewer.Cli == "antigravity")
            {
                reviewer.ListedForIt.Split('\n', StringSplitOptions.TrimEntries).Should().Contain("src/sidebar.ts", "agy can list no folder, so it is given the names").And.NotIntersectWith(Settings);
            }
        }
    }

    [Fact]
    public async Task When_the_copy_cannot_be_made_every_reviewer_runs_without_the_code_and_the_round_says_why()
    {
        var service = Service("codex", "claude", "antigravity");
        await ReadyForTheCodeRound(service);
        _looking.NoCopy = true;

        WereWithoutTheCode(await CodeRound(service));
        await service.ResolveAsync(_repo, Branch, "[]");
        WereWithoutTheCode(await TestsRound(service));
    }

    private void WereWithoutTheCode(string round)
    {
        Parse(round).GetProperty("reviewers").GetString().Should().Contain("no reviewer saw the project's code around the change").And.Contain("the index is broken").And.NotContain("failed:");
        _looking.Reviewers.Select(reviewer => reviewer.Cli).Distinct().Should().BeEquivalentTo(["codex", "claude", "antigravity"], round);
        while (_looking.Reviewers.TryDequeue(out var reviewer))
        {
            reviewer.Files.Should().BeEmpty(reviewer.Cli);
            reviewer.Prompt.Should().Contain("the index is broken").And.Contain("NOT seen the code around the change").And.NotContain("READ-ONLY copy").And.NotContain(Path.Combine(_data, "worktrees"));
        }
    }

    /// <summary>Vibe and Kimi, which a round without a copy used to leave out: where the roster starts them, with a copy and without one.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Vibe_and_Kimi_start_in_the_copy_or_in_an_empty_folder_and_are_never_left_out(bool noCopy)
    {
        var service = Service("vibe", "kimi");
        await ReadyForTheCodeRound(service);
        _looking.NoCopy = noCopy;
        using var scratch = await service.Roster.ScratchAsync(_looking, Stage.CodeReview, _repo, readsCheckout: true, "0123456789abcdef", TestContext.Current.CancellationToken);

        var work = service.Roster.BuildWork([RoleCatalog.ArchitectureRole], _repo, "ctx", round: 1, stage: Stage.CodeReview,
            readsCheckout: true, codexTiers: CodexTiers.None, scratch: scratch);

        work.Excluded.Should().BeEmpty();
        work.Reviewers.Select(reviewer => reviewer.Invocation.Provider).Should().BeEquivalentTo(["vibe", "kimi"]);
        foreach (var request in work.Reviewers.Select(reviewer => reviewer.Invocation.Request))
        {
            FilesIn(request.WorkingDirectory).Contains("src/sidebar.ts").Should().Be(!noCopy);
            FilesIn(request.WorkingDirectory).Should().NotIntersectWith(Settings);
            request.StdIn.Should().Contain(noCopy ? "the index is broken" : "committed files at commit 0123456789ab");
        }
    }
}
