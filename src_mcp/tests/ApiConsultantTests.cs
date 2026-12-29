using System.Text.Json;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Normalizer;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Feature;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A hosted API as a QUESTION consultant (PLAN_question_consultant.md, S1 acceptance 4): it composes
/// <c>ApiRuntime</c> the way <c>LocalConsultant</c> composes <c>LocalRuntime</c>, answers one shot on a
/// <c>none</c> grant only, is given the context after the secret check plus the outline of what exists
/// at HEAD, and serves a symbol request from the committed HEAD — never from the working tree (A9).
/// </summary>
public sealed class ApiConsultantTests : IAsyncLifetime
{
    private const string Key = "sk-test-0123456789abcdefghijklmnop";

    private const string CartAtHead =
        "public sealed class Cart\n"
        + "{\n"
        + "    public int Add(int n)\n"
        + "    {\n"
        + "        return n + 1; // committed\n"
        + "    }\n"
        + "}\n";

    private const string CartUncommitted =
        "public sealed class Cart\n"
        + "{\n"
        + "    public int Add(int n)\n"
        + "    {\n"
        + "        return n + 2; // UNCOMMITTED\n"
        + "    }\n"
        + "}\n";

    private readonly ProcessLauncher _launcher = new();
    private readonly string _data = TempDir.For("coai-apiq-").Path;
    private TempGitRepo _git = null!;
    private string _head = string.Empty;

    private string Scratch => Path.Combine(_data, "scratch");

    private string Answers => Path.Combine(_data, "answers");

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(Scratch);
        Directory.CreateDirectory(Answers);
        _git = await TempGitRepo.InitAsync(_launcher, "coai-apiq-repo-");
        Directory.CreateDirectory(Path.Combine(_git.Path, "src"));
        await _git.WriteAsync("src/Cart.cs", CartAtHead);
        await _git.CommitAsync("the cart");
        _head = await _git.HeadAsync();
        // An edit nobody committed: what the resolver must NOT serve (the stated limit of A9).
        await _git.WriteAsync("src/Cart.cs", CartUncommitted);
    }

    public async ValueTask DisposeAsync()
    {
        await _git.DisposeAsync();
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    private static ApiConsultant Consultant(QuestionMaterial? material = null) =>
        new(new ApiRuntime("grok-openrouter", "https://openrouter.ai/api/v1"), "grok-openrouter", "openrouter", material);

    private ConsultantLaunch Launch(string prompt = "the question", Confinement.Planned? plan = null) =>
        new(_git.Path, prompt, string.Empty, Answers, new ReviewerSettings("grok-openrouter") { Model = "x-ai/grok-4.7", ApiKey = Key }, SchemaFile())
        {
            Confinement = new LaunchConfinement.Planned(plan ?? ((Confinement.Planned)ConfinementPlanner.Plan("api", CapabilityGrant.None))),
            ScratchDir = Scratch,
        };

    private string SchemaFile() =>
        ConsultSchemaFile.Ensure(_data, QuestionAnswerSchema.Name, QuestionAnswerSchema.Json, "An api question row needs it and will be refused").Path;

    private SourceResolver Resolver() => new(new GitHistory(_launcher), new TreeSitterOutliner(), _git.Path, _head);

    // ---------- the launch ----------

    [Fact]
    public void ItLaunchesThisBinaryInAskApiMode_FromTheScratchDirectory_WithTheKeyInTheEnvironmentOnly()
    {
        var invocation = Consultant().Build(Launch());

        invocation.Request.Arguments.Should().Contain("--ask-api").And.ContainInOrder("--vendor", "grok-openrouter");
        invocation.Request.Arguments.Should().ContainInOrder("--model", "x-ai/grok-4.7");
        invocation.Request.WorkingDirectory.Should().Be(Scratch, "a none row stands nowhere near the checkout");
        invocation.Role.Should().Be(ConsultantRoles.Question);
        invocation.Request.Environment.Should().ContainKey(ApiRuntime.KeyVariable).WhoseValue.Should().Be(Key);
        invocation.Request.Arguments.Should().NotContain(a => a.Contains(Key), "a command line is visible to every process listing");
        File.ReadAllText(PromptFileOf(invocation)).Should().NotContain(Key, "the prompt file is kept as evidence");
        invocation.Request.InheritsEnvironment.Should().BeFalse("the minimal child environment (S1 acceptance 6)");
        invocation.Request.Passthrough.Should().BeEquivalentTo(ProcessEnvironment.Minimal);
        invocation.SharedResource.Should().BeEmpty("a hosted vendor's fleet is bounded by its rate limit, not by a card here");
    }

    // ---------- the prompt: context after SecretCheck, plus the outline (A9) ----------

    [Fact]
    public async Task GivenAContext_ThePromptCarriesItAfterSecretCheck_PlusTheOutlineOfWhatExists()
    {
        const string context = "I tried `dotnet build`; the launcher at src/Cart.cs returns n + 1 and I expected n + 2";
        var checkedContext = SecretCheck.Inspect(context).Should().BeOfType<SecretCheckResult.Clean>().Which.Context;
        var outline = await new FeatureOutlineBuilder(_launcher, new TreeSitterOutliner()).BuildAtHeadAsync(_git.Path, _head);
        var prompt = ApiQuestionPrompt.Compose(new ApiQuestionInput("You are the best developer in the world.", "Why is Add off by one?", checkedContext, outline.Section, FollowUps: 3, Nonce: "n0nce"));

        var invocation = Consultant().Build(Launch(prompt));

        var sent = File.ReadAllText(PromptFileOf(invocation));
        sent.Should().Be(prompt, "the prompt travels as a file, byte for byte");
        sent.Should().Contain(context, "the context, unredacted, after the check").And.Contain("Why is Add off by one?");
        sent.Should().Contain("src/Cart.cs").And.Contain("Add", "the outline names what exists at HEAD");
        // A body line, not `return n` — the context above says "returns n + 1", which contains that.
        sent.Should().NotContain("return n + 1").And.NotContain("// committed", "an outline has signatures and no bodies");
        sent.Should().Contain("(n0nce)", "the material is fenced with the turn's nonce");
        sent.Should().Contain("sourceRequests").And.Contain("3 follow-up", "the model is told it may ask for source, and how often");
        sent.Should().Contain("committed", "the stated limit: source is served from HEAD, uncommitted work only through the context");
        outline.Files.Should().OnlyContain(f => f.Change == FileChange.Added, "against the empty tree every file is new");
        outline.BaseNote.Should().Contain("exists");
    }

    [Fact]
    public async Task TheFollowUpCap_AndSourceTurnsOff_EndTheConversation_NamingWhatWasNotServed()
    {
        var asked = """{"answer":"more","sourceRequests":[{"file":"src/Cart.cs","symbol":"Add","startLine":null,"endLine":null,"why":"w"}]}""";
        var capped = Consultant(new QuestionMaterial(string.Empty, new SourceTurns.On(Resolver(), FollowUps: 1)));
        var off = Consultant(new QuestionMaterial(string.Empty, SourceTurns.None));
        var launch = Launch();

        var secondTurn = AnsweringMemory.Start(launch.Prompt) with { Turn = 2 };
        var atCap = await capped.AfterAsync(launch, secondTurn, asked, TestContext.Current.CancellationToken);
        var noTurns = await off.AfterAsync(launch, AnsweringMemory.Start(launch.Prompt), asked, TestContext.Current.CancellationToken);

        atCap.Should().BeOfType<AnsweringTurn.Done>().Which.Note.Should().Contain("follow-up cap");
        var done = noTurns.Should().BeOfType<AnsweringTurn.Done>().Which;
        done.Advice.Should().Be("more");
        done.Note.Should().Contain("src/Cart.cs").And.Contain("not served", "a request no turn will answer is written down, never dropped");
        off.FollowUps.Should().Be(0);
        capped.FollowUps.Should().Be(1);
    }

    [Fact]
    public async Task ARequestOutsideTheRepository_IsARefusalLineInTheNextTurn_NeverAnException()
    {
        var consultant = Consultant(new QuestionMaterial(string.Empty, new SourceTurns.On(Resolver(), FollowUps: 3)));
        var launch = Launch();
        var asked = """{"answer":"x","sourceRequests":[{"file":"../secrets.txt","symbol":null,"startLine":null,"endLine":null,"why":"w"},{"file":"src/Cart.cs","symbol":"Nope","startLine":null,"endLine":null,"why":"w"}]}""";

        var next = (await consultant.AfterAsync(launch, AnsweringMemory.Start(launch.Prompt), asked, TestContext.Current.CancellationToken))
            .Should().BeOfType<AnsweringTurn.Next>().Which;

        next.Launch.Prompt.Should().Contain("could not be read", "the parser's refusal of a path that climbs out");
        next.Launch.Prompt.Should().Contain("not served: src/Cart.cs Nope", "the resolver's refusal of a symbol the file does not declare");
        next.Memory.ServedSoFar.Should().BeEmpty();
    }

    private static string PromptFileOf(ReviewerInvocation invocation)
    {
        var args = invocation.Request.Arguments.ToList();

        return args[args.IndexOf("--prompt-file") + 1];
    }
}
