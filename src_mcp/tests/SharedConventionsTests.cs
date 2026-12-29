using CoaiMcp.Conventions;
using CoaiMcp.Core.Catalog;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// coai's own copy of the shared conventions, with no pin (plan "conventions without pins", tests 1, 2 and 4): a failed
/// refresh keeps the rules, a changed source is never served the old source's rules, a repository with no rules of its own
/// is still reviewed against them in the form each reviewer can use, and a source that carries a secret is refused before
/// any git process starts.
/// </summary>
public sealed class SharedConventionsTests : IDisposable
{
    private const string Marker = "RULE-MARKER-5c1 every public method logs its refusal";

    private readonly string _data = TempDir.For("coai-shared-conv-").Path;
    private readonly FakeGit _git = new();
    private DateTime _now = new(2026, 12, 29, 10, 0, 0, DateTimeKind.Utc);
    private ConventionsSource _source = new ConventionsSource.Url("https://example.invalid/rules-a");

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private ConventionsCopy Copy(ILogger? log = null) =>
        new(_data, () => _source, _git, () => _now, log ?? Serilog.Core.Logger.None);

    // ---------- 1: offline keeps the rules; a switched source never gets the old source's copy ----------

    [Fact]
    public async Task AFailedRefresh_KeepsThePreviousCopy_AndASwitchedSourceIsNotServedTheOldOne()
    {
        var ct = TestContext.Current.CancellationToken;
        var copy = Copy();
        (await copy.RefreshAsync(ct)).Should().Be(RefreshResult.Published);
        var first = (ConventionsView.Ready)await copy.ReadAsync(ct);
        var bytes = await File.ReadAllBytesAsync(first.Path, ct);
        File.ReadAllText(first.Path).Should().Contain(Marker).And.NotContain("instructions for working on the rules repository");

        // Two hours later the network is gone: the round's refresh is due, fails, and the same rules are still served.
        _now = _now.AddHours(2);
        _git.Fail = true;
        var offline = await copy.ForRoundAsync(ct);

        var kept = offline.Should().BeOfType<ConventionsView.Ready>().Subject;
        kept.Path.Should().Be(first.Path);
        kept.Revision.Should().Be(first.Revision);
        (await File.ReadAllBytesAsync(kept.Path, ct)).Should().Equal(bytes, "a failed refresh leaves the previous copy untouched");
        kept.AgeNote.Should().Contain("2 h").And.Contain("the last refresh failed");
        ConventionsAnswer.Json(offline).Should().Contain("\"path\"").And.Contain("\"revision\":\"" + first.Revision + "\"");

        // The setting now names another source, whose first refresh fails: the old source's rules must not stand in.
        _source = new ConventionsSource.Url("https://example.invalid/rules-b");
        var switched = await copy.ForRoundAsync(ct);

        switched.Should().BeOfType<ConventionsView.None>().Which.Reason.Should().Contain("no usable copy yet");
        ConventionsAnswer.Json(switched).Should().Contain("\"none\":true").And.NotContain(first.Path);
        File.Exists(first.Path).Should().BeTrue("a switch never deletes another source's copy");
    }

    // ---------- 2: a repository with only shared conventions is reviewed, in the form each reviewer can use ----------

    [Fact]
    public void ARepositoryWithOnlySharedConventions_KeepsItsConventionsReviewers_PointerForAFileReader_TextForAnApiRow()
    {
        var shared = SharedCopy();
        RosterBuilder.RolesWithRulesInMind([RoleCatalog.ConventionsRole], RosterBuilder.HasWrittenRules(RuleBundle.None, shared))
            .Should().Equal([RoleCatalog.ConventionsRole], "shared conventions are rules to judge against");
        RosterBuilder.RolesWithRulesInMind([RoleCatalog.ConventionsRole], RosterBuilder.HasWrittenRules(RuleBundle.None, SharedConventions.Off))
            .Should().BeEmpty("with no rules at all the pass would invent a standard");

        var empty = TempDir.For("coai-shared-conv-plan-").Path;
        using var scratch = RoundScratch.At(Path.Combine(_data, "round"), _ => { });
        var work = Service().Roster.BuildWork(
            [RoleCatalog.ConventionsRole], empty, RulesText.Section(RuleBundle.None, shared.Usable) + "## The plan\n\nplan text", round: 1,
            stage: Stage.PlanReview, readsCheckout: false, codexTiers: CodexTiers.None, scratch: scratch, shared: shared).Reviewers;

        var claude = work.Single(w => w.Invocation.Provider == "claude").Invocation;
        var pointed = PointedPath(claude.Request.StdIn);
        File.ReadAllText(pointed).Should().Contain(Marker, "the pointer names a file that holds the round's rules");
        pointed.Should().StartWith(scratch.Directory, "the reviewer reads the round's frozen snapshot, not the copy a refresh may replace");
        var roots = claude.Request.Arguments.Select((a, i) => (a, i)).Where(x => x.a == "--add-dir").Select(x => claude.Request.Arguments[x.i + 1]);
        roots.Should().Contain(Path.GetDirectoryName(pointed), "a plan reviewer standing in an empty folder may read only its roots");
        claude.Request.StdIn.Should().NotContain(Marker, "a reviewer that reads files is sent the pointer, not the 20 KB");

        var api = Body(work.Single(w => w.Invocation.Provider == "qwen-2").Invocation);
        api.Should().Contain($"## Shared conventions from https://example.invalid/rules-a (revision {shared.Revision})")
            .And.Contain(Marker).And.Contain("a shared rule that does not fit is not a finding");
        api.Should().NotContain(Path.GetDirectoryName(pointed)!, "a row that cannot read this machine's files is not sent a path");

        scratch.Dispose();
        Directory.Exists(Path.GetDirectoryName(pointed)).Should().BeFalse("the read-only frozen copy goes with the round's scratch");
    }

    // ---------- 4: a secret-bearing source is refused before git runs ----------

    [Theory]
    [InlineData("https://someone:tok3n-5ecret@example.com/rules")]
    [InlineData("https://tok3n-5ecret@example.com/rules")]
    [InlineData("ssh://git:tok3n-5ecret@example.com/rules")]
    [InlineData("https://example.com/rules?access_token=tok3n-5ecret")]
    public async Task ASourceCarryingASecret_IsRefused_BeforeAnyGitProcess_AndIsWrittenNowhere(string value)
    {
        var said = new List<string>();
        var log = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(new Said(said)).CreateLogger();
        _source = ConventionsSource.Parse(value);

        var copy = Copy(log);
        var refreshed = await copy.RefreshAsync(TestContext.Current.CancellationToken);
        var read = await copy.ForRoundAsync(TestContext.Current.CancellationToken);

        refreshed.Should().Be(RefreshResult.Refused);
        _git.Requests.Should().BeEmpty("no git process may start for a value that may hold a secret");
        read.Should().BeOfType<ConventionsView.None>().Which.Reason.Should().NotContain("tok3n");
        said.Should().NotBeEmpty().And.OnlyContain(line => !line.Contains("tok3n"));
        Directory.EnumerateFiles(_data, "*", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("tok3n")).Should().BeEmpty();
    }

    [Theory]
    [InlineData("ssh://git@example.com/owner/rules")]
    [InlineData("git@example.com:owner/rules.git")]
    public void ABareSshUserName_IsNotASecret(string value) =>
        ConventionsSource.Parse(value).Should().BeOfType<ConventionsSource.Url>();

    // ---------- helpers ----------

    private SharedConventions SharedCopy()
    {
        var files = ConventionsBundle.Ordered([new SharedFile("RULES.md", "# Rules\n\n" + Marker), new SharedFile("testing/a.md", "# Tests\n")]);
        var revision = ConventionsBundle.RevisionOf(files);
        return new SharedConventions("https://example.invalid/rules-a", revision, "abc123", ConventionsBundle.Render("https://example.invalid/rules-a", revision, files), string.Empty);
    }

    private PanelService Service() =>
        new(new PanelSettings
        {
            DataDir = _data,
            Providers =
            [
                new ProviderSettings("claude") { Enabled = true, Runtime = "claude" },
                .. PanelSettings.ParseVendors(
                    "[{\"id\":\"qwen-2\",\"runtime\":\"api\",\"model\":\"qwen3.8-max\",\"baseUrl\":\"https://api.example/v1\",\"dialect\":\"dashscope\",\"key\":\"qwen\",\"plan\":true}]"),
            ],
        },
            new VaultKeys(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["qwen"] = "sk-shared-conv-0123456789abcdefghijklmnop" }, string.Empty),
            default, new RecordingLauncher(stdOut: string.Empty), Serilog.Core.Logger.None, Noticing.None);

    /// <summary>The path in the pointer line: between "read `" and the next backtick.</summary>
    private static string PointedPath(string prompt)
    {
        var at = prompt.IndexOf("read `", StringComparison.Ordinal);
        at.Should().BeGreaterThanOrEqualTo(0, "a file-reading reviewer is pointed at the shared conventions");
        var start = at + "read `".Length;
        return prompt[start..prompt.IndexOf('`', start)];
    }

    /// <summary>What a launch hands its child: stdin and a prompt file's text.</summary>
    private static string Body(ReviewerInvocation invocation)
    {
        var args = invocation.Request.Arguments.ToList();
        var at = args.IndexOf("--prompt-file");
        var file = at >= 0 && at + 1 < args.Count && File.Exists(args[at + 1]) ? File.ReadAllText(args[at + 1]) : string.Empty;
        return invocation.Request.StdIn + file;
    }

    private sealed class Said(List<string> said) : Serilog.Core.ILogEventSink
    {
        public void Emit(Serilog.Events.LogEvent logEvent)
        {
            lock (said)
            {
                said.Add(logEvent.RenderMessage());
            }
        }
    }

    /// <summary>
    /// git, as far as the copy uses it: a clone that writes a small rules repository or fails like an unreachable host,
    /// <c>rev-parse</c> and <c>ls-files -z</c> over what the clone wrote.
    /// </summary>
    private sealed class FakeGit : IProcessLauncher
    {
        public bool Fail { get; set; }

        public List<ProcessRequest> Requests { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            lock (Requests)
            {
                Requests.Add(request);
            }

            var args = request.Arguments;
            if (request.Executable != "git")
            {
                return Done(string.Empty);
            }

            if (args[0] == "clone")
            {
                return Fail ? Task.FromResult(new ProcessResult(128, string.Empty, "fatal: unable to access the host\n", TimedOut: false)) : Clone(args[^1]);
            }

            var tree = args[1];
            return args[2] == "rev-parse"
                ? Done("0123456789abcdef0123456789abcdef01234567\n")
                : Done(string.Join('\0', Directory.EnumerateFiles(tree, "*.md", SearchOption.AllDirectories)
                    .Select(p => Path.GetRelativePath(tree, p).Replace('\\', '/'))) + "\0");
        }

        private static Task<ProcessResult> Clone(string target)
        {
            Write(target, "RULES.md", "# Rules\n\n" + Marker + "\n");
            Write(target, "testing/README.md", "# Testing\n");
            Write(target, "AGENTS.md", "instructions for working on the rules repository\n");
            Write(target, "tools/x.md", "instructions for working on the rules repository\n");
            return Done(string.Empty);
        }

        private static void Write(string root, string relative, string text)
        {
            var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        private static Task<ProcessResult> Done(string stdout) => Task.FromResult(new ProcessResult(0, stdout, string.Empty, TimedOut: false));
    }
}
