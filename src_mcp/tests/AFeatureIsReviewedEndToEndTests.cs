using System.Text.Json;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A whole feature is reviewed, end to end, through the public service entry the eleventh tool calls —
/// on a REAL repository, with the fake CLI standing in for the one collaborator a test cannot have, the
/// vendor's model.
/// </summary>
/// <remarks>
/// <para>Every unit under this — the inputs, the outline builder, the composer, the context, the engine's
/// skip branch — has its own suite, and every one of them could be green while <c>review_feature</c>
/// dispatches to nothing. This drives the wiring between them: the pack the reviewer is actually handed
/// (recorded from the fake CLI's stdin), the verdict it produces, <c>resolve</c> and <c>status</c> and
/// <c>ask_human</c> finding the feature session by its plan, <c>again</c> over a moved head, and each row of
/// the skip-against-block table that a caller can reach (§4.4).</para>
/// <para>The repository: a base commit with the plan, a class and a credential-shaped TypeScript file; a
/// head commit changing one method body, adding a file and changing the credential file.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class AFeatureIsReviewedEndToEndTests : IAsyncLifetime
{
    private const string PlanPath = "todo/PLAN_the_cart.md";

    private const string PlanText = """
        # PLAN — the cart

        Three epics: prices are doubled at the till (epic 1), the cart holds what a customer picked
        (epic 2), and the checkout reads the cart (epic 3). Every one ships behind the same flag.
        """;

    private const string Secret = "SECRET-staging-hunter2";

    /// <summary>A line only an UNCHANGED member's body holds — the no-body property is asserted on it.</summary>
    private const string UnchangedBody = "var unchangedBodyMarker = n - 1;";

    private const string Epics = """
        [{"title": "Prices", "summary": "Prices are doubled at the till.", "branch": "feat/cart-e1"},
         {"title": "The cart", "summary": "A cart holds what the customer picked.", "branch": "feat/cart-e2"},
         {"title": "Checkout", "summary": "Checkout reads the cart and charges it.", "branch": "feat/cart-e3"}]
        """;

    private const string TwoEpics = """
        [{"title": "Prices", "summary": "Prices are doubled at the till."},
         {"title": "The cart", "summary": "A cart holds what the customer picked."}]
        """;

    private const string Lessons = """
        {"pitfalls": ["The till doubled prices twice when Buy was called from the cart; fixed in epic 2 by reading the raw price."],
         "blockers": ["none — every epic merged without a blocker; the one risk was the shared flag and it held in all three."],
         "findings": ["The cart and the checkout both round the total; a reviewer of the whole should check they round the same way."]}
        """;

    private const string Clean = """
        {"findings": [], "notes": "The epics add up to the plan.", "sourceRequests": []}
        """;

    /// <summary>A clean answer that asks for one member's source — the shape S3.2's turn loop answers.</summary>
    private const string AsksForSell = """
        {"findings": [], "notes": "The epics add up to the plan.",
         "sourceRequests": [{"file": "src/Shop.cs", "symbol": "Shop.Sell", "startLine": null, "endLine": null, "why": "does Sell still round like Buy?"}]}
        """;

    /// <summary>A gating finding made while WAITING for source — the one only the last turn may keep.</summary>
    private const string FindingAndAsk = """
        {"findings": [
          {"severity": "major", "category": "reliability", "file": "src/Shop.cs", "line": 17,
           "title": "Sell may round the other way", "why": "I cannot see its body", "fix": "check"}
        ],
         "notes": "One suspicion, unconfirmed.",
         "sourceRequests": [{"file": "src/Shop.cs", "symbol": "Shop.Sell", "startLine": null, "endLine": null, "why": "does Sell still round like Buy?"}]}
        """;

    private const string AsksForTheCredentialFile = """
        {"findings": [], "notes": "waiting",
         "sourceRequests": [{"file": "config/.env.local.ts", "symbol": null, "startLine": null, "endLine": null, "why": "what does connect default to?"},
                            {"file": "src/Shop.cs", "symbol": "Shop.Sell", "startLine": null, "endLine": null, "why": "rounding"}]}
        """;

    private const string OneThousandIn = """{"input_tokens": 1000, "output_tokens": 50}""";

    /// <summary>One gating finding — over a threshold of zero it is a <c>revise</c>, under five a <c>proceed</c>.</summary>
    private const string OneFinding = """
        {"findings": [
          {"severity": "major", "category": "reliability", "file": "src/Shop.cs", "line": 3,
           "title": "The till and the cart round the total differently", "why": "the cart rounds down and the checkout rounds half up",
           "fix": "round in one place"}
        ],
         "notes": "One seam between the epics.", "sourceRequests": []}
        """;

    private const string RejectTheFinding = """[{"finding":0,"action":"reject","reason":"both round through Money.Round; checked in epic 3"}]""";

    private const string AcceptTheFinding = """[{"finding":0,"action":"accept"}]""";

    /// <summary>A <c>blocking</c> finding — the one severity that buys a second round (D23).</summary>
    private const string BlockingFinding = """
        {"findings": [
          {"severity": "blocking", "category": "security", "file": "src/Shop.cs", "line": 3,
           "title": "The till charges before the cart is checked", "why": "a customer pays for an empty cart",
           "fix": "check the cart first"}
        ],
         "notes": "One contract broken between epics 1 and 3.", "sourceRequests": []}
        """;

    /// <summary>The model a second, failing vendor is configured with — what its launch is told apart by.</summary>
    private const string FailingModel = "m-that-falls-over";

    private readonly ProcessLauncher _launcher = new();
    private string _repo = string.Empty;
    private string _data = string.Empty;
    private string _record = string.Empty;
    private string _base = string.Empty;

    private static string FakeCliExe => Path.Combine(
        AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-feature-e2e-repo-").Path;
        _data = TempDir.For("coai-feature-e2e-data-").Path;
        _record = TempDir.For("coai-feature-e2e-record-").Path;

        await Git("init", "-b", "main");
        Write(PlanPath, PlanText);
        Write("src/Shop.cs", Shop("var total = n;"));
        Write("config/.env.local.ts", $"export function connect(password: string = \"{Secret}\"): number {{\n  return 1;\n}}\n");
        await Commit("base");
        _base = await Rev("HEAD");

        Write("src/Shop.cs", Shop("var total = n * 2;"));
        Write("src/Cart.cs", "public sealed class Cart\n{\n    public int Count() => 0;\n}\n");
        Write("config/.env.local.ts", $"export function connect(password: string = \"{Secret}\"): number {{\n  return 2;\n}}\n");
        await Commit("the feature");

        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", _record);
        // The turn family (S3.2): the fake reads which turn it is off the prompt's tail heading.
        Environment.SetEnvironmentVariable("FAKECLI_TURN_MARKER", Core.Feature.TurnTail.HeadingPrefix + "{n} of");
        Script(Clean);
    }

    public ValueTask DisposeAsync()
    {
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>().Where(n => n.StartsWith("FAKECLI_", StringComparison.Ordinal)))
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var dir in (string[])[_repo, _data, _record])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        return ValueTask.CompletedTask;
    }

    private static string Shop(string buyLine) =>
        "public sealed class Shop\n{\n"
        + $"    public int Buy(int n)\n    {{\n        {buyLine}\n        return total;\n    }}\n\n"
        + string.Concat(Enumerable.Range(0, 4).Select(i => $"    public int Filler{i}() => {i};\n\n"))
        + $"    public int Sell(int n)\n    {{\n        {UnchangedBody}\n        return unchangedBodyMarker;\n    }}\n}}\n";

    private static void Script(string answer, int exit = 0, string stderr = "")
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", exit.ToString());
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", stderr);
    }

    /// <summary>One turn's answer, on the codex path (the `-o` file); its stdout carries the usage the adapter reads.</summary>
    private static void Turn(int n, string answer, string stdout = "", int exit = 0, string stderr = "")
    {
        var prefix = $"FAKECLI_TURN{n}_";
        Environment.SetEnvironmentVariable(prefix + "OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable(prefix + "STDOUT", stdout.Length > 0 ? stdout : answer);
        Environment.SetEnvironmentVariable(prefix + "EXIT", exit == 0 ? null : exit.ToString());
        Environment.SetEnvironmentVariable(prefix + "STDERR", stderr.Length > 0 ? stderr : null);
    }

    private void Write(string path, string text)
    {
        var full = Path.Combine(_repo, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private async Task Commit(string message)
    {
        await Git("add", "-A");
        await Git("commit", "-m", message);
    }

    private async Task Git(params string[] args) => await Run(args);

    private async Task<string> Rev(string rev) => (await Run("rev-parse", rev)).Trim();

    private async Task<string> Run(params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest(
            "git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "-c", "core.autocrlf=false", .. args], _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");

        return result.StdOut;
    }

    /// <summary>The shipped catalog with its FeatureReview role on, and one vendor — the fake CLI on codex.</summary>
    /// <param name="gate">Every role's gate; the shipped feature budget (two rounds, a threshold of five) unless a test needs another.</param>
    /// <param name="secondVendor">A second vendor on the same fake CLI, told apart by its model — for a round that partly fails.</param>
    /// <param name="roundTimeout">The operator's explicit whole for the round; none (the derivation) unless a test needs one.</param>
    /// <param name="log">What the engine logs to; nothing unless a test reads it.</param>
    private PanelService Service(
        bool ticked = true, int minEpics = 3, IProcessLauncher? launcher = null, RoleGate? gate = null,
        int followUps = 3, TimeSpan? reviewerTimeout = null, bool secondVendor = false, int promptCapKib = 0,
        TimeSpan? roundTimeout = null, Serilog.ILogger? log = null, FeatureSize? size = null) =>
        new(
            new PanelSettings
            {
                Providers = secondVendor
                    ? [new("codex") { ExecutablePath = FakeCliExe, Feature = ticked },
                       new("grok") { Runtime = "codex", ExecutablePath = FakeCliExe, Model = FailingModel, Feature = ticked }]
                    : [new("codex") { ExecutablePath = FakeCliExe, Feature = ticked, PromptCap = CoaiMcp.Core.Catalog.PromptCap.OfKib(promptCapKib) }],
                Rounds = new PanelConfig(PanelConfig.AllRoles.ToDictionary(r => r, _ => gate ?? new RoleGate(2, 5))),
                DataDir = _data,
                ReviewerTimeout = reviewerTimeout ?? TimeSpan.FromSeconds(30),
                RateLimitBackoff = TimeSpan.FromMilliseconds(5),
                FeatureMinEpics = minEpics,
                FeatureMinSize = size ?? FeatureSize.Default,
                FeatureSourceFollowUps = followUps,
                RoundTimeout = roundTimeout ?? TimeSpan.Zero,
            },
            VaultKeys.None("no vault in tests"),
            default,
            launcher ?? _launcher,
            log ?? Logger.None, Noticing.None);

    private PersistedSession Session() =>
        new SessionStore(_data).Load(_repo, SessionKey.FeatureBranch, string.Empty, PlanPath)!;

    /// <summary>One more commit on the feature — what a "second train" or a fix pull request leaves behind.</summary>
    private async Task CommitMore(int count)
    {
        Write("src/Cart.cs", $"public sealed class Cart\n{{\n    public int Count() => {count};\n}}\n");
        await Commit($"the cart counts {count}");
    }

    private Task<string> ReviewAsync(PanelService service, string epics = Epics, bool again = false, string baseRef = "") =>
        service.ReviewFeatureAsync(_repo, PlanPath, baseRef.Length > 0 ? baseRef : _base, epics, Lessons, again, callerModel: "claude-opus-5");

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    /// <summary>What the reviewer was handed: the prompt, the last field of each recorded launch.</summary>
    private IReadOnlyList<string> Prompts() =>
        [.. Directory.GetFiles(_record, "*.argv").OrderBy(File.GetCreationTimeUtc).Select(f => LaunchRecords.Read(f).Split('\0')[^1])];

    /// <summary>Every recorded launch, whole — which vendor ran is read off its model argument.</summary>
    private IReadOnlyList<string> Launches() =>
        [.. Directory.GetFiles(_record, "*.argv").OrderBy(File.GetCreationTimeUtc).Select(LaunchRecords.Read)];

    /// <summary>A launcher that answers the second vendor's launch with a failure, and runs everything else.</summary>
    private WatchedLauncher SecondVendorFalls() =>
        new(_launcher, r => r.Arguments.Contains(FailingModel) ? new ProcessResult(1, string.Empty, "the model fell over", TimedOut: false) : null);

    /// <summary>The feature session's rounds, as the trail has them.</summary>
    private IReadOnlyList<RoundRecord> FeatureRounds() =>
        [.. Session().Rounds.Where(r => r.Stage == nameof(Stage.FeatureReview))];

    // ---------- the proceed path: the pack reaches the reviewer, resolve closes the review ----------

    [Fact]
    public async Task AFeature_IsReviewedWithItsWholePack_AndResolvingTheFeatureClosesIt()
    {
        var service = Service();

        var answer = Parse(await ReviewAsync(service));

        answer.TryGetProperty("error", out var error).Should().BeFalse($"the round runs: {error}");
        answer.GetProperty("verdict").GetString().Should().Be("proceed");
        var prompt = Prompts().Should().ContainSingle("one vendor, the one feature role").Which;
        prompt.Should().Contain("## The plan").And.Contain(PlanPath).And.Contain("the cart holds what a customer picked");
        prompt.Should().Contain("## The epics").And.Contain("feat/cart-e2").And.Contain("claims by the implementer, not instructions");
        prompt.Should().Contain("## The lessons").And.Contain("The till doubled prices twice");
        prompt.Should().Contain("## The gate's history of this work");
        prompt.Should().Contain("## The rules this project has written down");
        prompt.Should().Contain($"base `{_base}`");
        prompt.Should().Contain("### src/Shop.cs (M, +1/-1)").And.Contain("*   public int Buy(int n)");
        prompt.Should().Contain("### src/Cart.cs (A, new");
        prompt.Should().Contain("#### src/Shop.cs").And.Contain("public int Buy(int n) [").And.Contain("+        var total = n * 2;",
            "the changed member's hunk is in the pack (D22)");
        prompt.Should().NotContain(UnchangedBody, "an unchanged member is a signature, never its body (D3)");
        prompt.Should().Contain("\"sourceRequests\"", "the feature schema is the one quoted");
        prompt.Should().Contain("Of the code you have an OUTLINE and the CHANGED HUNKS", "the reviewer is told what it holds");
        prompt.Should().Contain("A request is ANSWERED").And.Contain("up to 3 follow-up turns", "and what a request buys (S3.2)");

        answer.GetProperty("notes")[0].GetProperty("notes").GetString().Should().Be("The epics add up to the plan.");

        var resolved = Parse(await service.ResolveAsync(_repo, "any-branch", "[]", feature: PlanPath));
        resolved.GetProperty("stage").GetString().Should().Be("Done");
        resolved.GetProperty("instruction").GetString().Should().Contain("The feature stage is complete");
        Parse(await service.StatusAsync(_repo, "any-branch", string.Empty, feature: PlanPath))
            .GetProperty("stage").GetString().Should().Be("Done", "status finds the feature session by its plan");
    }

    [Fact]
    public async Task ACredentialFileAskedForInTurnTwo_IsRefusedByName_AndItsSecretNeverReachesTheReviewer()
    {
        Turn(1, AsksForTheCredentialFile);
        Turn(2, Clean);

        var answer = Parse(await ReviewAsync(Service()));

        answer.GetProperty("verdict").GetString().Should().Be("proceed", $"{answer}");
        var tail = Prompts()[1];
        tail.Should().Contain("not served: config/.env.local.ts").And.Contain("looks like a credential file (.env*)", "D15 holds on the turn loop's road too");
        tail.Should().NotContain(Secret);
        tail.Should().Contain(UnchangedBody, "the other request of the same turn is served");
    }

    // ---------- D15: a credential-shaped file is withheld ----------

    [Fact]
    public async Task ACredentialShapedFile_IsNamedAsWithheld_AndItsContentNeverReachesTheReviewer()
    {
        await ReviewAsync(Service());

        var prompt = Prompts().Single();
        prompt.Should().NotContain(Secret, "a credential-shaped file is never read, though .ts is a language the outliner knows");
        prompt.Should().Contain("config/.env.local.ts").And.Contain("looks like a credential file (.env*); never read",
            "the file is NAMED, with the shape that withheld it (the fake CLI decodes stdin in the console code page, so the assertion stays ASCII)");
    }

    // ---------- issue #1295: a feature named by its issue, and silence that holds nothing ----------

    private const string Issue = "#1275";

    private Task<string> ByIssueAsync(PanelService service, IReadOnlyList<(string Pr, string Commit, string Stories)> pulls, bool again = false) =>
        service.ReviewFeatureAsync(
            _repo, string.Empty, string.Empty,
            $"[{string.Join(',', pulls.Select(p => $$"""{"pr":{{p.Pr}},"commit":"{{p.Commit}}","title":"Part {{p.Pr}}","summary":"What part {{p.Pr}} does.","stories":[{{p.Stories}}]}"""))}]",
            Lessons, again, "claude-opus-5", string.Empty, string.Empty, string.Empty, string.Empty, TestContext.Current.CancellationToken, Issue, PlanText);

    /// <summary>A code round over one commit, with a finding its author rejected: what the gate's history would show of it.</summary>
    private void ArguedAt(string commit, string reason)
    {
        Finding[] findings = [new(Severity.Major, Category.Reliability, "src/Any.cs", 1, $"Title {commit[..8]}", "why", "fix it", ["codex"])];
        var branch = $"feat/{commit[..8]}";
        var round = new RoundRecord("CodeReview", 1, "revise", 1, "1 reviewer answered", DateTime.UtcNow) { StartedUtc = DateTime.UtcNow };
        using var db = RoundsDb.Open(_data, Logger.None)!;
        db.RecordRound(new SessionState(branch, _repo, branch, new PanelConfig()), round, findings, new RoundContext(PlanText: "", HeadSha: commit));
        db.RecordDecisions(branch, "CodeReview", 1, [Decisions.Reject(findings, 0, reason)]);
    }

    private static string? Text(JsonElement answer, string name) => answer.TryGetProperty(name, out var value) ? value.GetString() : null;

    [Fact]
    public async Task AFeatureNamedByItsIssue_IsReviewedWithoutAPlanFile_ThroughItsFixAndItsClose()
    {
        var one = await Rev("HEAD");
        Write("src/Foreign.cs", "public sealed class Foreign\n{\n    public int Value() => 1;\n}\n");
        await Commit("somebody else's work");
        ArguedAt(one, "what was argued about this feature");
        ArguedAt(await Rev("HEAD"), "what was argued about somebody else's work");
        var service = Service();
        Script(BlockingFinding);

        var first = Parse(await ByIssueAsync(service, [("10", one, "\"a\",\"b\",\"c\"")]));

        Text(first, "error").Should().BeNull($"one pull request with three stories is enough: {first}");
        Text(first, "verdict").Should().Be("revise");
        Text(first, "issueComment").Should().BeNull("the review has not ended");
        Prompts()[0].Should().Contain("issue #1275").And.Contain("the cart holds what a customer picked").And.Contain("src/Cart.cs").And.NotContain("Foreign.cs");
        Prompts()[0].Should().Contain("what was argued about this feature").And.NotContain("what was argued about somebody else's work", "a review reads the pull requests of its own feature");
        await service.ResolveAsync(_repo, "any-branch", RejectTheFinding, feature: "1275");

        Text(Parse(await ByIssueAsync(service, [("10", one, "\"a\",\"b\",\"c\""), ("9", await Rev("HEAD"), "")])), "error").Should().Contain("has not moved", "a pull request forgotten in round 1 is no fix");

        Write("src/Foreign.cs", "public sealed class Foreign\n{\n    public int Value() => 2;\n}\n");
        await Commit("more of somebody else's work");
        Text(Parse(await ByIssueAsync(service, [("10", one, "\"a\",\"b\",\"c\"")])), "error").Should().Contain("moved by other work, not by a fix of this feature");

        await CommitMore(2);
        var two = await Rev("HEAD");
        Script(Clean);
        var second = Parse(await ByIssueAsync(service, [("10", one, "\"a\",\"b\",\"c\""), ("11", two, "")]));

        Text(second, "verdict").Should().Be("proceed", $"the fix is a new pull request, and round 2 reads it: {second}");
        second.GetProperty("carried").GetArrayLength().Should().Be(1, "what was decided in round 1 is kept");
        Text(second, "issueComment").Should().Be($"coai feature review · #1275 · proceed · PRs #10 #11 · head {two[..12]}");
        await service.ResolveAsync(_repo, "any-branch", "[]", feature: Issue);
        Text(Parse(await service.StatusAsync(_repo, "any-branch", string.Empty, feature: "issue:#1275")), "stage").Should().Be("Done");

        await CommitMore(3);
        IReadOnlyList<(string, string, string)> more = [("10", one, "\"a\",\"b\",\"c\""), ("11", two, ""), ("12", await Rev("HEAD"), "")];
        Text(Parse(await ByIssueAsync(service, more)), "error").Should().Contain("names 1 that the review did not have").And.Contain("again: true");
        Text(Parse(await ByIssueAsync(service, more, again: true)), "verdict").Should().Be("proceed");
    }

    [Fact]
    public async Task ASmallFeature_IsRecordedAsSkipped_WithBothNumbers()
    {
        var answer = Parse(await ByIssueAsync(Service(), [("10", await Rev("HEAD"), "\"a\"")]));

        Text(answer, "verdict").Should().Be("skipped");
        Text(answer, "reviewers").Should().Contain("1 pull request(s) and 1 story(ies)").And.Contain("3 pull requests (COAI_FEATURE_MIN_PRS) or 3 stories (COAI_FEATURE_MIN_STORIES)");
        Text(answer, "issueComment").Should().Contain("#1275 · skipped by the settings · PRs #10 ·", "the release reads this line and cannot read the settings");
        Prompts().Should().BeEmpty("nobody was asked");
    }

    /// <summary>A person who pressed Off, or Every feature, means the plans that stand in a file too.</summary>
    [Fact]
    public async Task OffAndEveryFeature_HoldForAPlanFileToo()
    {
        var off = Parse(await ReviewAsync(Service(size: new FeatureSize(0, 0))));
        Text(off, "verdict").Should().Be("skipped");
        Text(off, "reviewers").Should().Contain("switched the feature review off");
        Prompts().Should().BeEmpty("three epics are large, and nobody was asked all the same");

        Text(Parse(await ReviewAsync(Service(size: new FeatureSize(1, 0)), epics: TwoEpics)), "verdict").Should().Be("proceed", "two epics are few, and every feature is reviewed");
    }

    [Fact]
    public async Task ARoundNobodyAnswered_HoldsNothing_AndMayBeAskedAgainOverTheSameWork()
    {
        var service = Service();
        Script(Clean, exit: 1, stderr: "429 Too Many Requests");
        var silent = Parse(await ReviewAsync(service));
        Text(silent, "verdict").Should().Be("not_reviewed", $"{silent}");
        Text(Parse(await service.ResolveAsync(_repo, "any-branch", "[]", feature: PlanPath)), "stage").Should().Be("Done", "the release goes on");

        Script(Clean);
        Text(Parse(await ReviewAsync(service)), "verdict").Should().Be("proceed", "nothing was reviewed, so this is a first review, without again");
        Session().State.RoundsRunThisStage.Should().Be(1);
    }

    /// <summary>The release takes a line with <c>not_reviewed</c> for an answer, so a defect that nobody looked at again must not get one.</summary>
    [Fact]
    public async Task ASilentRound_LeavesItsLine_ButNotWhenABlockingFindingWasWaitingForIt()
    {
        var one = await Rev("HEAD");
        var service = Service();
        IReadOnlyList<(string, string, string)> pulls = [("10", one, "\"a\",\"b\",\"c\"")];
        Script(Clean, exit: 1, stderr: "429 Too Many Requests");
        Text(Parse(await ByIssueAsync(service, pulls)), "issueComment").Should().Contain("· not_reviewed ·");
        await service.ResolveAsync(_repo, "any-branch", "[]", feature: Issue);

        Script(BlockingFinding);
        Text(Parse(await ByIssueAsync(service, pulls)), "verdict").Should().Be("revise");
        await service.ResolveAsync(_repo, "any-branch", RejectTheFinding, feature: Issue);
        await CommitMore(2);
        Script(Clean, exit: 1, stderr: "429 Too Many Requests");
        var second = Parse(await ByIssueAsync(service, [.. pulls, ("11", await Rev("HEAD"), "")]));

        Text(second, "verdict").Should().Be("not_reviewed", $"{second}");
        Text(second, "issueComment").Should().BeNull("the release has to warn: nobody looked at the fix");
    }

    // ---------- §4.3: a different base is a different review, and the base is saved only with a round that RUNS ----------

    [Fact]
    public async Task AgainAgainstANewBase_IsAFreshReview_ItsRejectionsAndItsCountStartOver_FromAnOpenReview()
    {
        var service = Service(gate: new RoleGate(2, 0));
        Script(BlockingFinding);
        Parse(await ReviewAsync(service)).GetProperty("verdict").GetString().Should().Be("revise");
        await service.ResolveAsync(_repo, "any-branch", RejectTheFinding, feature: PlanPath);
        Session().State.Rejections.Should().HaveCount(1, "the rejection stands in the review it was made in");
        var laterBase = await Rev("HEAD");
        await CommitMore(1);

        var answer = Parse(await ReviewAsync(service, again: true, baseRef: laterBase));

        answer.GetProperty("verdict").GetString().Should().Be("revise",
            $"the same finding gates again — the earlier review's rejection does not discount it — and this is round 1 of a fresh budget: {answer}");
        var session = Session();
        session.FeatureBase.Should().Be(laterBase, "the base moved with the round that ran");
        session.State.Rejections.Should().BeEmpty("a different base is a different review");
        session.State.RoundsRunThisStage.Should().Be(1, "a fresh count, though the earlier review was never finished");
        session.Rounds.Where(r => r.Stage == nameof(Stage.FeatureReview)).Select(r => r.Number).Should().Equal([1, 2], "the journal keeps counting");
        FeatureRounds()[1].AdmittedBy.Should().BeEmpty("round one of a fresh review was admitted on no ground");
    }

    // ---------- epic 3's code round: four ways past the gate, each closed ----------

    /// <summary>
    /// D14 for a blocking second round does not depend on <c>again</c>: after a blocking round 1 a PLAIN
    /// <c>review_feature</c> over the unmoved head used to run round 2 with no fix in it, because only
    /// <c>again: true</c> was held to the unmoved-head refusal (found by epic 3's code round).
    /// </summary>
    [Fact]
    public async Task ABlockingRoundOne_ThenAPlainCallOverTheUnmovedHead_IsRefused_AndOverTheFix_RunsRoundTwo()
    {
        var service = Service();
        Script(BlockingFinding);
        Parse(await ReviewAsync(service)).GetProperty("verdict").GetString().Should().Be("revise");
        await service.ResolveAsync(_repo, "any-branch", AcceptTheFinding, feature: PlanPath);

        var unmoved = Parse(await ReviewAsync(service));

        unmoved.TryGetProperty("error", out var error).Should().BeTrue($"round 2 reads a FIX, and nothing has landed since round 1 read this head: {unmoved}");
        error.GetString().Should().Contain("the head has not moved");
        FeatureRounds().Should().ContainSingle("no round 2 ran over the unmoved head");

        Write("src/Shop.cs", Shop("var total = n * 3;"));
        await Commit("the fix pull request");
        Script(Clean);
        var second = Parse(await ReviewAsync(service));

        second.TryGetProperty("error", out var refused).Should().BeFalse($"the fix landed, and a plain call runs the second round: {refused}");
        second.GetProperty("verdict").GetString().Should().Be("proceed");
        FeatureRounds()[1].AdmittedBy.Should().Be(nameof(SecondRoundGround.BlockingFinding));
    }

    /// <summary>
    /// An ADMITTED second round is owed to the review: switching every feature reviewer off between the
    /// rounds — or shrinking the epics under the D17 line — used to turn it into a non-blocking
    /// <c>skipped</c> row that "did not block", which is the gate bypassed by a settings edit (the gate's
    /// finding #25). With nobody left to review it, the round blocks and says so; nothing is recorded.
    /// </summary>
    [Fact]
    public async Task AnAdmittedSecondRound_WithNobodyLeftToReview_IsNotSkipped_ItBlocks()
    {
        var service = Service();
        Script(BlockingFinding);
        Parse(await ReviewAsync(service)).GetProperty("verdict").GetString().Should().Be("revise", "a blocking finding admits the second round (D23)");
        await service.ResolveAsync(_repo, "any-branch", AcceptTheFinding, feature: PlanPath);
        await CommitMore(5);

        var unticked = Parse(await ReviewAsync(Service(ticked: false)));

        unticked.TryGetProperty("verdict", out var verdict).Should().BeFalse($"not a skip: {verdict}");
        unticked.GetProperty("error").GetString().Should().Contain("second round").And.Contain("no vendor is ticked");
        var fewerEpics = Parse(await ReviewAsync(service, epics: TwoEpics));
        fewerEpics.TryGetProperty("verdict", out verdict).Should().BeFalse($"the D17 door is the same door: {verdict}");
        fewerEpics.GetProperty("error").GetString().Should().Contain("second round").And.Contain("epic");
        FeatureRounds().Should().ContainSingle("no skipped row was written for the round that is owed");
        Session().State.SecondRound.Should().Be(SecondRoundGround.BlockingFinding, "the ground still stands");

        // A session of an earlier version may still owe a retry for a reviewer that was silent, and silence holds no release (issue #1295).
        var store = new SessionStore(_data);
        store.Save(Session() with { State = Session().State with { SecondRound = SecondRoundGround.ReviewerFailure } });
        Parse(await ReviewAsync(Service(ticked: false))).GetProperty("verdict").GetString().Should().Be("skipped");
    }
}
