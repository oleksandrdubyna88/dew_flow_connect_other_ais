using System.Text.Json;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 4 E4 s2 t3 — a saved override is seen in the REAL invocation of every prompt the server calls editable. For each editable id the test saves an override file under the data folder, starts the real invocation of that
/// prompt with a fake CLI standing in for the model (a review round, a document review, a feature review, cons, consask, a role job), and finds the override text in the prompt the fake CLI received; with the override removed it finds the
/// shipped text instead. <c>--prompts-json</c> shows, for the same id, the same effective text.
/// </summary>
/// <remarks>
/// <para><b>One list.</b> The ids come from <see cref="RolePrompts.EditableIds"/> — the list the resolver owns — and <see cref="Rows"/> says which real invocation each is proven by. An editable id with no row fails the suite and
/// names the id (<see cref="EveryEditableIdHasARow_AndEveryRowIsAnEditableId"/>): a prompt that is not proven this way stays read-only.</para>
/// <para><b>What is real here.</b> The reviewer rounds are the service's own (<see cref="PanelService"/> over a real git repository, the fake CLI recording each launch); cons is the consultation flow; consask is
/// <see cref="QuestionConsultService"/> with the scripted launcher the question tests use; the scout, the judge and the three coders are real role jobs of the role-job rigs. No model is called and nothing is paid.</para>
/// <para>The marker is plain text with no <c>{{placeholder}}</c>, so what the invocation sent is what the override said, byte for byte; the shipped probe is one line of the shipped text.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ASavedOverrideReachesTheRealInvocationTests
{
    /// <summary>Which real invocation proves each editable id.</summary>
    private enum Route
    {
        PlanRound,
        CodeRound,
        DocumentRound,
        FeatureRound,
        TestsRound,
        DesignGateRound,
        ArchitectureGateRound,
        Cons,
        Consask,
        Scout,
        Judge,
        CoderClaude,
        CoderCodex,
        CoderAgy,
    }

    private static readonly IReadOnlyDictionary<string, Route> Rows = new Dictionary<string, Route>(StringComparer.Ordinal)
    {
        ["plan-critique"] = Route.PlanRound,
        ["conventions"] = Route.CodeRound,
        ["architecture"] = Route.CodeRound,
        ["security-reliability"] = Route.CodeRound,
        ["uxdx-performance"] = Route.CodeRound,
        ["document-review"] = Route.DocumentRound,
        ["document-summary"] = Route.DocumentRound,
        ["feature-review"] = Route.FeatureRound,
        ["tests-review"] = Route.TestsRound,
        ["design-variants"] = Route.DesignGateRound,
        ["architecture-variants"] = Route.ArchitectureGateRound,
        ["consult"] = Route.Cons,
        ["question-opinion"] = Route.Consask,
        ["question-disk"] = Route.Consask,
        ["question-web"] = Route.Consask,
        ["scout"] = Route.Scout,
        ["judge"] = Route.Judge,
        ["coder"] = Route.CoderClaude,
        ["coder.codex"] = Route.CoderCodex,
        ["coder-agy"] = Route.CoderAgy,
    };

    public static TheoryData<string> Ids() => [.. RolePrompts.EditableIds];

    /// <summary>What an invocation sent: the text of each launch the fake CLI received, and what <c>--prompts-json</c> showed as the effective text of the id while the override was saved (or not).</summary>
    private sealed record Proof(IReadOnlyList<string> Prompts, string Shown);

    private static string Marker(string id) => $"SAVED OVERRIDE OF {id.ToUpperInvariant()} 4f2c: say only this.";

    /// <summary>One line of the shipped text that holds no placeholder and is long enough to be its own: what the shipped prompt is found by.</summary>
    private static string Probe(string id)
    {
        var shipped = PromptSources.All().Single(source => source.Id == id).Shipped();
        var line = shipped.Split('\n').Select(l => l.Trim()).Where(l => l.Length >= 30 && !l.Contains("{{", StringComparison.Ordinal)).OrderByDescending(l => l.Length).FirstOrDefault();

        return line is null ? string.Empty : line.Length <= 400 ? line : line[..400];
    }

    /// <summary>Whether a launch holds the text: as written, or as JSON text writes it — agy takes its prompt inside a stream-json message, so its quotes and line breaks are escaped on the way.</summary>
    private static bool Holds(string prompt, string text) =>
        prompt.Contains(text, StringComparison.Ordinal) || prompt.Contains(JsonEncodedText.Encode(text).ToString(), StringComparison.Ordinal);

    private static string Shown(string dataDir, string id)
    {
        using var document = JsonDocument.Parse(PromptsJsonMode.Answer(dataDir));

        return document.RootElement.GetProperty("prompts").EnumerateArray().Single(row => row.GetProperty("id").GetString() == id).GetProperty("effective").GetString()!;
    }

    private static void Save(string dataDir, string id, string? saved)
    {
        if (saved is not null)
        {
            new RolePrompts(dataDir).Override(id, saved);
        }
    }

    // ---------- d1 and d3: the real invocation ----------

    [Theory]
    [MemberData(nameof(Ids))]
    public async Task AnOverride_IsInThePromptTheFakeCliReceived_AndWithoutItTheShippedTextIs_AndPromptsJsonShowsTheSameText(string id)
    {
        Rows.TryGetValue(id, out var route).Should().BeTrue($"the editable id '{id}' has no row of a real invocation in this test: add one, or make it read-only");
        var marker = Marker(id);
        var probe = Probe(id);

        var saved = await InvokeAsync(route, id, marker);
        var carrying = saved.Prompts.Where(prompt => Holds(prompt, marker)).ToList();

        carrying.Should().NotBeEmpty($"the real invocation of '{id}' read the saved override: no launch of the fake CLI carried it");
        carrying.Should().OnlyContain(prompt => !Holds(prompt, probe), $"the override replaced the shipped text of '{id}' in the prompt that carries it");
        saved.Shown.Should().Be(marker, $"--prompts-json shows, for '{id}', the effective text the invocation sent");

        var shipped = await InvokeAsync(route, id, null);

        shipped.Prompts.Should().Contain(prompt => Holds(prompt, probe), $"with no override the invocation of '{id}' sends the shipped text");
        shipped.Prompts.Should().NotContain(prompt => Holds(prompt, marker), "an override that was removed is not sent");
        shipped.Shown.Should().Contain(probe);
    }

    private static Task<Proof> InvokeAsync(Route route, string id, string? saved) => route switch
    {
        Route.PlanRound or Route.CodeRound or Route.DocumentRound or Route.FeatureRound or Route.TestsRound or Route.DesignGateRound or Route.ArchitectureGateRound => ReviewerRoundAsync(route, id, saved),
        Route.Cons => ConsultBed.RunAsync(id, saved),
        Route.Consask => ConsaskAsync(id, saved),
        Route.Scout or Route.Judge => ReadOnlyRoleAsync(route, id, saved),
        Route.CoderClaude => CoderAsync(id, saved),
        Route.CoderCodex => CodexCoderAsync(id, saved),
        Route.CoderAgy => AgyCoderAsync(id, saved),
        _ => throw new NotSupportedException($"no real invocation is written for the route {route} of '{id}'"),
    };

    // ---------- the reviewer rounds ----------

    private static async Task<Proof> ReviewerRoundAsync(Route route, string id, string? saved)
    {
        await using var bed = await ReviewerBed.CreateAsync();
        Save(bed.Data, id, saved);
        var shown = Shown(bed.Data, id);
        var service = bed.Service();
        string answer;
        switch (route)
        {
            case Route.PlanRound:
                await service.OpenAsync(bed.Repo, "feature");
                answer = await service.ReviewPlanAsync(bed.Repo, "feature", Declared.Plan("the plan"));
                break;
            case Route.CodeRound:
                await service.OpenAsync(bed.Repo, "feature");
                await service.ReviewPlanAsync(bed.Repo, "feature", Declared.Plan("the plan"));
                await service.ResolveAsync(bed.Repo, "feature", "[]");
                answer = await service.ReviewCodeAsync(bed.Repo, "feature", "main", CodeRoundHarness.Scope);
                break;
            case Route.TestsRound:
                await service.OpenAsync(bed.Repo, "feature");
                await service.ReviewPlanAsync(bed.Repo, "feature", Declared.Plan("the plan"));
                await service.ResolveAsync(bed.Repo, "feature", "[]");
                await service.ReviewCodeAsync(bed.Repo, "feature", "main", CodeRoundHarness.Scope);
                await service.ResolveAsync(bed.Repo, "feature", "[]");
                answer = await service.ReviewTestsAsync(
                    bed.Repo, "feature", "main", """[{"name": "Buy doubles the price", "suite": "critical"}]""", CodeRoundHarness.Scope, "[]", string.Empty, string.Empty);
                break;
            case Route.DesignGateRound or Route.ArchitectureGateRound:
                var gate = route == Route.DesignGateRound ? Core.GateVariants.GateKind.Design : Core.GateVariants.GateKind.Architecture;
                await service.OpenAsync(bed.Repo, "feature");
                await service.ReviewPlanAsync(bed.Repo, "feature", gate == Core.GateVariants.GateKind.Design
                    ? "the plan\n\nUI change: yes — the sidebar gets two new sections.\nArchitecture change: no — nothing new between the parts."
                    : "the plan\n\nUI change: no — nothing a person sees changes.\nArchitecture change: yes — a new store in the data folder.");
                await service.ResolveAsync(bed.Repo, "feature", "[]");
                answer = await service.ReviewVariantsAsync(bed.Repo, "feature", gate == Core.GateVariants.GateKind.Design ? "design" : "architecture", string.Empty, GateVariantsSamples.File(gate));
                break;
            case Route.DocumentRound:
                await service.OpenAsync(bed.Repo, "feature");
                answer = await service.ReviewDocumentAsync(bed.Repo, "feature", ReviewerBed.Purpose, documentPath: bed.Document);
                break;
            default:
                answer = await service.ReviewFeatureAsync(bed.Repo, ReviewerBed.PlanPath, "main", ReviewerBed.Epics, ReviewerBed.Lessons, again: false, callerModel: "claude-opus-5");
                break;
        }

        JsonDocument.Parse(answer).RootElement.TryGetProperty("error", out var error).Should().BeFalse($"the round ran: {error}");

        return new Proof(bed.Sent(), shown);
    }

    /// <summary>A real repository (a base with a rule file, a plan and a class, and a feature branch with a change), a data folder, a fake CLI that records every launch, and a service over them.</summary>
    private sealed class ReviewerBed : IAsyncDisposable
    {
        internal const string PlanPath = "todo/PLAN_the_cart.md";

        internal const string Purpose = """
            # What this document is for

            It is the requirements for a payments integration, written for the two engineers who will build it and the manager who signs it off. After reading it they must be able to start without asking anybody a question. It deliberately does not cover the contract with the provider or the pricing, both of which are settled elsewhere.
            """;

        internal const string Epics = """
            [{"title": "Prices", "summary": "Prices are doubled at the till.", "branch": "feat/cart-e1"},
             {"title": "The cart", "summary": "A cart holds what the customer picked.", "branch": "feat/cart-e2"},
             {"title": "Checkout", "summary": "Checkout reads the cart and charges it.", "branch": "feat/cart-e3"}]
            """;

        internal const string Lessons = """
            {"pitfalls": ["The till doubled prices twice when Buy was called from the cart; fixed in epic 2 by reading the raw price."],
             "blockers": ["none — every epic merged without a blocker; the one risk was the shared flag and it held in all three."],
             "findings": ["The cart and the checkout both round the total; a reviewer of the whole should check they round the same way."]}
            """;

        private const string Clean = """{"findings": [], "notes": "Nothing to add.", "sourceRequests": []}""";

        private readonly ProcessLauncher _launcher = new();
        private readonly TempDir _repo = TempDir.For("coai-override-repo-");
        private readonly TempDir _data = TempDir.For("coai-override-data-");
        private readonly TempDir _records = TempDir.For("coai-override-record-");

        private ReviewerBed()
        {
        }

        internal string Repo => _repo.Path;

        internal string Data => _data.Path;

        private string RecordDir => _records.Path;

        internal string Document => Path.Combine(Repo, "docs", "spec.md");

        internal static async Task<ReviewerBed> CreateAsync()
        {
            var bed = new ReviewerBed();
            await bed.GitAsync("init", "-b", "main");
            bed.Write("AGENTS.md", "# Rules\n\nEvery change is small and says why.\n");
            bed.Write(PlanPath, "# PLAN — the cart\n\nThree epics: prices at the till, the cart, the checkout.\n");
            bed.Write("src/Shop.cs", "public sealed class Shop\n{\n    public int Buy(int n)\n    {\n        var total = n;\n        return total;\n    }\n}\n");
            bed.Write("app.cs", "v1\n");
            await bed.GitAsync("add", "-A");
            await bed.GitAsync("commit", "-m", "base");
            await bed.GitAsync("checkout", "-b", "feature");
            bed.Write("src/Shop.cs", "public sealed class Shop\n{\n    public int Buy(int n)\n    {\n        var total = n * 2;\n        return total;\n    }\n}\n");
            bed.Write("app.cs", "v2\n");
            await bed.GitAsync("add", "-A");
            await bed.GitAsync("commit", "-m", "the change");
            bed.Write("docs/spec.md", "# Payments integration\n\nPayments must be fast. The team will migrate the existing records before launch.\n");

            Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
            Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", bed.RecordDir);
            Environment.SetEnvironmentVariable("FAKECLI_STDOUT", Clean);
            Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", Clean);
            Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");

            return bed;
        }

        internal PanelService Service() => new(
            new PanelSettings
            {
                Providers = [new("codex") { ExecutablePath = CodeRoundHarness.FakeCliExe, Feature = true }],
                Rounds = new PanelConfig(PanelConfig.AllRoles.ToDictionary(role => role, _ => new RoleGate(2, 5))),
                DataDir = Data,
                ReviewerTimeout = TimeSpan.FromSeconds(30),
                RateLimitBackoff = TimeSpan.FromMilliseconds(5),
                FeatureMinEpics = 3,
                FeatureSourceFollowUps = 3,
            },
            VaultKeys.None("no vault in tests"),
            default,
            _launcher,
            Logger.None, Noticing.None);

        /// <summary>Every launch the fake CLI recorded, whole.</summary>
        internal IReadOnlyList<string> Sent() => [.. Directory.GetFiles(RecordDir, "*.argv").Select(LaunchRecords.Read)];

        private void Write(string path, string text)
        {
            var full = Path.Combine(Repo, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }

        private async Task GitAsync(params string[] args)
        {
            var result = await _launcher.RunAsync(new ProcessRequest(
                "git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "-c", "core.autocrlf=false", .. args], Repo));
            result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
        }

        public ValueTask DisposeAsync()
        {
            foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>().Where(n => n.StartsWith("FAKECLI_", StringComparison.Ordinal)))
            {
                Environment.SetEnvironmentVariable(name, null);
            }

            Environment.SetEnvironmentVariable("COAI_CALLER_SESSION", null);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            // The suite's one owned-folder helper removes them: read-only git objects included, and what a held handle keeps is
            // left to TempDirsAreSwept, which runs once per assembly — never a catch of our own that drops the failure.
            _repo.Dispose();
            _data.Dispose();
            _records.Dispose();

            return ValueTask.CompletedTask;
        }
    }

    // ---------- cons ----------

    /// <summary>The consultation flow of the consult scenarios, with the consultant's own launch seen: its stdin is the prompt the fake CLI received.</summary>
    private sealed class ConsultBed : ConsultScenarioBase
    {
        internal static async Task<Proof> RunAsync(string id, string? saved)
        {
            var bed = new ConsultBed();
            await bed.InitializeAsync();
            try
            {
                Save(bed._data, id, saved);
                var shown = Shown(bed._data, id);
                var sent = new List<string>();
                var launcher = new TurnLauncher(bed._launcher)
                {
                    Consultant = (request, ct) =>
                    {
                        sent.Add(request.StdIn ?? string.Empty);

                        return bed._launcher.RunAsync(request, ct);
                    },
                };

                var reply = await bed.Consult(bed.Service(launcher: launcher), "The parser returns 3 where 4 is expected.");

                reply.TryGetProperty("error", out var error).Should().BeFalse($"the consultation ran: {error}");

                return new Proof(sent, shown);
            }
            finally
            {
                await bed.DisposeAsync();
            }
        }
    }

    // ---------- consask ----------

    private static async Task<Proof> ConsaskAsync(string id, string? saved)
    {
        var launcherOfGit = new ProcessLauncher();
        var data = TempDir.For("coai-override-qdata-").Path;
        await using var repo = await TempGitRepo.InitAsync(launcherOfGit, "coai-override-qrepo-");
        try
        {
            await repo.WriteAsync("Parser.cs", "int Count() => 3;\n");
            await repo.CommitAsync("base");
            Save(data, id, saved);
            var shown = Shown(data, id);
            var scripted = new ScriptedLauncher(launcherOfGit, launch => Task.FromResult<ScriptedAnswer?>(
                launch.Request.Executable == "claude" ? ScriptedAnswer.Claude("A ladder: 5, 30, 60, 120 seconds.")
                : launch.Request.Executable == "codex" ? ScriptedAnswer.Codex("A breaker that opens after three failures.")
                : null));
            var settings = new PanelSettings
            {
                Rounds = new PanelConfig(),
                DataDir = data,
                Providers = [],
                QuestionConsult = new QuestionConsultSettings
                {
                    Enabled = true,
                    Rows =
                    [
                        new QuestionRow("sonnet", "claude", "claude", "sonnet", string.Empty, string.Empty, string.Empty, "question-opinion", Enabled: true),
                        new QuestionRow("astra-disk", "codex", "codex", "gpt-6-astra", string.Empty, string.Empty, string.Empty, "question-disk", Enabled: true),
                        new QuestionRow("astra-web", "codex", "codex", "gpt-6-astra", string.Empty, string.Empty, string.Empty, "question-web", Enabled: true),
                    ],
                    Roots = [repo.Path],
                    QuestionsPerSession = 10,
                    RowBudget = TimeSpan.FromSeconds(30),
                },
            };
            var service = new QuestionConsultService(
                settings, scripted, new ReviewerExecutor(scripted), new ContextAssembler(scripted), new RolePrompts(data),
                new UsageLedger(data), VaultKeys.None("no vault in tests"), Logger.None, _ => null, Noticing.None);

            var reply = JsonDocument.Parse(await service.AskAsync(
                repo.Path, "Which retry shape fits a flaky vendor?", "I tried a fixed wait; the options are a ladder or a breaker.", string.Empty, string.Empty,
                (_, _, _, _) => "no-session", TestContext.Current.CancellationToken)).RootElement;

            reply.TryGetProperty("error", out var error).Should().BeFalse($"the question ran: {error}");

            return new Proof([.. scripted.Vendors.Select(launch => launch.Prompt)], shown);
        }
        finally
        {
            Directory.Delete(data, recursive: true);
        }
    }

    // ---------- the scout and the judge ----------

    private static async Task<Proof> ReadOnlyRoleAsync(Route route, string id, string? saved)
    {
        var rig = await RoleFailoverRig.CreateAsync();
        try
        {
            ReadOnlyScenario.Lay(rig.Repo);
            await rig.Git.CommitAsync("the files");
            Save(rig.World.DataDir, id, saved);
            var shown = Shown(rig.World.DataDir, id);
            if (route == Route.Scout)
            {
                rig.Says("sonnet", FakeRoleAnswers.ClaudeSays(ReadOnlyScenario.Scout().ToJsonString()));
                await rig.RunAsync(rig.NewBriefJob(RoleDescriptors.Scout, ["claude/sonnet", "claude/haiku"], ReadOnlyScenario.Brief, string.Empty), [ReadOnlyScenario.ScoutDescriptor()]);
            }
            else
            {
                rig.Says("fable", FakeRoleAnswers.ClaudeSays(JudgeScenario.Judge().ToJsonString()));
                await rig.RunAsync(rig.NewBriefJob(RoleDescriptors.Judge, ["claude/fable", "codex/astra"], "Is the router plan sound?", string.Empty), [JudgeScenario.JudgeDescriptor()]);
            }

            return new Proof([.. rig.Launches().Select(argv => string.Join('\0', argv))], shown);
        }
        finally
        {
            await rig.DisposeAsync();
        }
    }

    // ---------- the coders ----------

    private static async Task<Proof> CoderAsync(string id, string? saved)
    {
        await using var rig = await CoderRig.CreateAsync();
        Save(rig.World.DataDir, id, saved);
        var shown = Shown(rig.World.DataDir, id);
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report()));
        var job = rig.NewJob(route: ["claude/sonnet"]);

        await rig.RunAsync(job);

        return new Proof([.. rig.Launches(job).Select(argv => string.Join('\0', argv))], shown);
    }

    private static async Task<Proof> CodexCoderAsync(string id, string? saved)
    {
        await using var world = await CodexRigWorld.CreateAsync();
        var rig = world.Rig;
        Save(rig.World.DataDir, id, saved);
        var shown = Shown(rig.World.DataDir, id);
        rig.SaysRaw("gpt-6.1-terra", CodexScript.Turn(CodexScript.Writes(CoderRig.Green), CodexScript.Report()));
        var job = rig.NewJob(route: ["codex/terra"]);

        await rig.RunAsync(job);

        return new Proof([.. rig.Launches(job).Select(argv => string.Join('\0', argv))], shown);
    }

    private static async Task<Proof> AgyCoderAsync(string id, string? saved)
    {
        await using var rig = await AgyCoderBed.RigAsync();
        Save(rig.World.DataDir, id, saved);
        var shown = Shown(rig.World.DataDir, id);
        rig.SaysEntries(AgyCoderBed.Model, AgyCoderBed.Launch([AgyCoderBed.Writes(CoderRig.Green)], null, AgyCoderBed.Conversation, string.Empty));
        var job = rig.NewJob(route: [$"agy/{AgyCoderBed.Model}"]);

        await rig.RunAsync(job);

        return new Proof([.. rig.Launches(job).Select(argv => string.Join('\0', argv))], shown);
    }
}
