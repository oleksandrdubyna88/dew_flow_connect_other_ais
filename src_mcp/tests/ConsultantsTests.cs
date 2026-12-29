using CoaiMcp.Core.Consultation;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The other three consultants. Every flag was verified against the installed CLIs on 2026-09-12 —
/// claude 2.1.258, agy 1.2.2, codex 0.153.4 — before it was pinned here.
/// </summary>
public sealed class ConsultantsTests : IDisposable
{
    private const string Repo = "D:/rsd/some-checkout";

    private readonly string _data = TempDir.For("coai-consultants-").Path;

    /// <summary>
    /// Where the answer is told to land — a REAL directory, because the local engine creates it.
    /// </summary>
    /// <remarks>
    /// It was a constant under a drive letter, and a drive letter is not a fact about the machine
    /// the tests run on. Every runner that happens to have a <c>D:</c> created the tree there and
    /// passed; win-arm64 has none, so <c>CreateDirectory</c> threw before the assertion was reached
    /// and five tests failed on the release rather than on a pull request. The repository learned
    /// this once already — <c>22bd5b2b</c>, "the adapter tests write to a real directory, not to
    /// D:" — which is why this is a temp directory and not a better-chosen constant.
    /// </remarks>
    private string Answers => Path.Combine(_data, "answers");

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    /// <remarks>
    /// The claude capability is set as <c>PrepareAsync</c> would have set it: a claude launch nobody prepared is
    /// refused by <c>Build</c> (epic 3's code round). The whole claude argv is <c>ClaudeConsultantArgvTests</c>'.
    /// </remarks>
    private ConsultantLaunch Launch(string handle = "", string model = "", string prompt = "help me") =>
        new(Repo, prompt, handle, Answers, new ReviewerSettings("v") { Model = model, ClaudeCli = ClaudeCapability.WithRestricted });

    private static ProcessResult Said(string stdout, string stderr = "", int exit = 0) =>
        new(exit, stdout, stderr, TimedOut: false);

    // ---------- claude ----------

    private static ClaudeConsultant Claude() => new(new ClaudeRuntime());

    // ---------- antigravity ----------

    private static AntigravityConsultant Agy() => new(new AntigravityRuntime());

    [Fact]
    public void AgyResumesByConversationId()
    {
        Agy().Build(Launch()).Request.Arguments.Should().NotContain("--conversation");
        Agy().Build(Launch(handle: "005ad061-c4ed-42e9-a09b-f51ccac80a46")).Request.Arguments
            .Should().ContainInOrder(["--conversation", "005ad061-c4ed-42e9-a09b-f51ccac80a46"]);
    }

    [Fact]
    public void AgysConversationIdIsReadFromANESTEDEvent_AndFromTheLASTOneThatNamesIt()
    {
        // The id is on every step_update as well as the result, and a KILLED turn has no result at
        // all — which is exactly the turn whose handle has to survive.
        var stream = """
            {"event":"step_update","step_update":{"conversation_id":"005ad061-c4ed-42e9-a09b-f51ccac80a46","state":"DONE"}}
            {"event":"step_update","step_update":{"conversation_id":"005ad061-c4ed-42e9-a09b-f51ccac80a46","step_index":1}}
            """;

        Agy().ReadHandle(Said(stream, exit: -1)).Should().Be("005ad061-c4ed-42e9-a09b-f51ccac80a46");
    }

    // ---------- local ----------

    private static LocalConsultant Local() => new(new LocalRuntime("local", LocalRuntime.DefaultEndpoint), "local");

    /// <summary>The schema as the SERVICE provisions it — once, before any launch is built.</summary>
    private string Schema() => ConsultSchemaFile.Ensure(Path.Combine(_data, "schemas")).Path;

    // ---------- shared ----------

    [Fact]
    public void EVERYConsultantRefusesALineBreakInAnyArgument()
    {
        // The MODEL, because it is the one configured value every route puts in argv. (A repository
        // path reaches argv for the three CLIs and not for the local engine, whose shim takes a
        // prompt FILE and a working directory — so a path is not the shared case; a model is.)
        foreach (var consultant in Consultants())
        {
            var build = () => consultant.Build(new ConsultantLaunch(
                Repo, "p", string.Empty, Answers,
                new ReviewerSettings("v") { Model = "gpt-5.6\n--dangerously-bypass-approvals-and-sandbox" }));

            build.Should().Throw<ArgumentException>($"{consultant.Vendor} would lose everything after the first line");
        }
    }

    [Fact]
    public void EVERYConsultantRefusesAMalformedHandleBeforeItReachesAnArgv()
    {
        foreach (var consultant in Consultants())
        {
            foreach (var hostile in (string[])["a & calc", "a|b", "\"x\"", "../../etc/passwd"])
            {
                var build = () => consultant.Build(Launch(handle: hostile));

                build.Should().Throw<ArgumentException>($"{consultant.Vendor} + '{hostile}'");
            }
        }
    }

    [Fact]
    public void TheThreeCLIsCarryThePromptOnStdin_AndTheLocalEngineInAFile()
    {
        // Two shapes, both of which keep a multi-line prompt away from a Windows shim's argv: the
        // CLIs read stdin, the local shim is handed a `--prompt-file` it reads itself.
        foreach (var consultant in Consultants().Where(c => c.Vendor != "local"))
        {
            consultant.Build(Launch(prompt: "line one\nline two")).Request.StdIn
                .Should().Contain("line two", consultant.Vendor);
        }

        var local = Local().Build(new ConsultantLaunch(Repo, "line one\nline two", string.Empty, Answers, new ReviewerSettings("local"), Schema()));
        var promptFile = local.Request.Arguments[Array.IndexOf([.. local.Request.Arguments], "--prompt-file") + 1];
        File.ReadAllText(promptFile).Should().Contain("line two");
    }

    [Fact]
    public void EVERYConsultantReachesTheCheckout_AndAgyAloneDoesNotRunFromIt()
    {
        foreach (var consultant in Consultants().Where(c => c is not AntigravityConsultant))
        {
            consultant.Build(Launch()).Request.WorkingDirectory.Should().Be(Repo, consultant.Vendor);
        }

        // agy runs from coai's read-only folder — its reader agent and hook are found from the cwd — and reaches the
        // checkout through --add-dir (research/PLAN_agy_cannot_write_its_roots.md: plan mode alone let it write there).
        var agy = Agy().Build(Launch()).Request;
        agy.WorkingDirectory.Should().Be(AntigravityReadOnly.Home());
        agy.Arguments.Should().ContainInConsecutiveOrder("--add-dir", Repo);
    }

    private static IConsultantRuntime[] Consultants() =>
        [new CodexConsultant(new CodexRuntime()), Claude(), Agy(), Local()];
}
