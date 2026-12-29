using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A document is reviewed, end to end, through the public tool — and the summary comes back.
/// </summary>
/// <remarks>
/// <para><b>Asked for by the plan round, in these words: every other test can be green while
/// <c>review_document</c> returns an empty round.</b> The catalog tests prove the selection, the
/// parser tests prove the wire, the reader tests prove the refusals — and none of them touches the
/// wiring between them, which is where a stage that dispatches to nothing would live.</para>
/// <para>Scripted through the fake CLI's environment; nothing here touches a real model or the
/// network. The shape is <c>ACustomRoleReviewsAChangeTests</c>' — the test that exists for the same
/// reason one plan earlier.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ADocumentIsReviewedEndToEndTests : IAsyncLifetime
{
    private const string Purpose = """
        # What this document is for

        It is the requirements for a payments integration, written for the two engineers who will
        build it and the manager who signs it off. After reading it they must be able to start
        without asking anybody a question. It deliberately does not cover the contract with the
        provider or the pricing, both of which are settled elsewhere.
        """;

    private const string Document = """
        # Payments integration

        Payments must be fast. The team will migrate the existing records before launch, and the
        system will be reviewed afterwards.
        """;

    private const string WithNotes = """
        {"findings": [
          {"severity": "major", "category": "completeness", "file": null, "line": null,
           "title": "'fast' is not a number", "why": "nobody can tell whether the result meets it",
           "fix": "state a latency and a percentile"}
        ],
         "notes": "The document asks for a payments integration and settles almost nothing: one performance word with no number, a migration with no owner, and a review with no date."}
        """;

    private const string TheText = "You read one thing: whether a reader could act on this document.";

    private readonly ProcessLauncher _launcher = new();
    private string _repo = string.Empty;
    private string _data = string.Empty;

    private static string FakeCliExe => Path.Combine(
        AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public async ValueTask InitializeAsync()
    {
        _repo = TempDir.For("coai-doc-e2e-repo-").Path;
        _data = TempDir.For("coai-doc-e2e-data-").Path;

        Directory.CreateDirectory(Path.Combine(_data, "prompts"));
        await File.WriteAllTextAsync(Path.Combine(_data, "prompts", "spec-general.md"), TheText);

        await Git("init", "-b", "main");
        await File.WriteAllTextAsync(Path.Combine(_repo, "app.cs"), "v1\n");
        await Git("add", ".");
        await Git("commit", "-m", "base");

        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
    }

    public ValueTask DisposeAsync()
    {
        foreach (var name in (string[])["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_OUTFILE_TEXT", "FAKECLI_EXIT", "FAKECLI_STDERR"])
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        foreach (var dir in (string[])[_repo, _data])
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

    private static void Script(string answer)
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
        Environment.SetEnvironmentVariable("FAKECLI_STDERR", "");
    }

    private async Task Git(params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest(
            "git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", .. args], _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");
    }

    /// <summary>One custom DOCUMENT role, with every shipped role switched off.</summary>
    /// <param name="threshold">
    /// The gating count a round must fall under.
    /// </param>
    private PanelService Service(int threshold = 5)
    {
        var catalog = RoleComposition.Compose([
            new RoleEntry(RoleCatalog.PlanRole, Active: false),
            new RoleEntry(RoleCatalog.ConventionsRole, Active: false),
            new RoleEntry(RoleCatalog.ArchitectureRole, Active: false),
            new RoleEntry(RoleCatalog.SecurityRole, Active: false),
            new RoleEntry(RoleCatalog.UxDxRole, Active: false),
            new RoleEntry(RoleCatalog.DocumentRole, Active: false),
            new RoleEntry(RoleCatalog.DocumentSummaryRole, Active: false),
            new RoleEntry("Spec", Name: "The specification", Stage: RoleStages.Result,
                ProgrammingTask: false,
                Prompts: [new PromptEntry("spec-general", "General", "Whether a reader could act on it.")]),
        ]);

        return new PanelService(
            new PanelSettings
            {
                Providers = [new("codex") { ExecutablePath = FakeCliExe }],
                Rounds = new PanelConfig(
                    catalog.Roles.ToDictionary(r => r.Id, _ => new RoleGate(1, threshold)))
                {
                    Catalog = catalog,
                },
                DataDir = _data,
                ReviewerTimeout = TimeSpan.FromSeconds(30),
            },
            VaultKeys.None("no vault in tests"),
            default,
            _launcher,
            Logger.None, Noticing.None);
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    private string WriteDocument(string relative = "docs/spec.md", string text = Document)
    {
        var path = Path.Combine(_repo, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);

        return path;
    }

    /// <summary>
    /// The load-bearing test of this plan: a role nobody compiled in, marked NOT a programming task,
    /// reviews a document and its findings and its prose come back to the caller.
    /// </summary>
    [Fact]
    public async Task ADocumentRole_ReviewsADocument_AndItsSummaryComesBack()
    {
        var service = Service();
        await service.OpenAsync(_repo, "main");

        Script(WithNotes);
        var answer = Parse(await service.ReviewDocumentAsync(
            _repo, "main", Purpose, documentPath: WriteDocument()));

        answer.TryGetProperty("error", out var error).Should().BeFalse($"unexpected refusal: {error}");
        answer.GetProperty("reviewers").GetString().Should().Contain("1 reviewer",
            "every shipped role is off, so the round is the document role alone");
        answer.GetProperty("findings").EnumerateArray().Should().NotBeEmpty()
            .And.OnlyContain(f => f.GetProperty("role").GetString() == "Spec");
        answer.GetProperty("findings")[0].GetProperty("category").GetString().Should().Be("Completeness",
            "a document category survives the wire — it used to be dropped as unknown");

        // The summary. `notes: null` is a valid review, so nothing else on this page would notice a
        // round that answered findings and no prose. (codex, the plan round.)
        var notes = answer.GetProperty("notes").EnumerateArray().ToList();
        notes.Should().ContainSingle();
        notes[0].GetProperty("provider").GetString().Should().Be("codex");
        notes[0].GetProperty("role").GetString().Should().Be("Spec");
        notes[0].GetProperty("notes").GetString().Should().Contain("settles almost nothing");
    }

    /// <summary>A document review is its own session, and the branch's own is untouched by it.</summary>
    [Fact]
    public async Task ADocumentRound_LeavesTheBranchSessionAlone()
    {
        var service = Service();
        await service.OpenAsync(_repo, "main");

        Script(WithNotes);
        await service.ReviewDocumentAsync(_repo, "main", Purpose, documentPath: WriteDocument());

        var branch = Parse(await service.StatusAsync(_repo, "main"));
        branch.GetProperty("stage").GetString().Should().Be("PlanReview");
        branch.GetProperty("rounds").GetArrayLength().Should().Be(0,
            "the document's round belongs to the document's session");

        var document = Parse(await service.StatusAsync(_repo, "main", "docs/spec.md"));
        document.GetProperty("stage").GetString().Should().Be("DocumentReview");
        document.GetProperty("rounds").GetArrayLength().Should().Be(1);
    }

    /// <summary>
    /// The round is resolved on the document's own session, and the next round finds it — which is
    /// the loop the plan's first draft made impossible by keying on content.
    /// </summary>
    [Fact]
    public async Task AnEditedDocument_ContinuesTheSameReview()
    {
        var service = Service();
        await service.OpenAsync(_repo, "main");

        Script(WithNotes);
        var first = Parse(await service.ReviewDocumentAsync(
            _repo, "main", Purpose, documentPath: WriteDocument()));

        var decisions = JsonSerializer.Serialize(
            Enumerable.Range(0, first.GetProperty("findings").GetArrayLength())
                .Select(i => new { finding = i, action = "accept" }));
        var resolved = Parse(await service.ResolveAsync(_repo, "main", decisions, document: "docs/spec.md"));
        resolved.TryGetProperty("error", out var error).Should().BeFalse($"unexpected refusal: {error}");
        resolved.GetProperty("recordedDecisions").GetInt32().Should().Be(1);

        // The document is EDITED, which is what a person does between rounds.
        WriteDocument(text: $"{Document}\n\nLatency must be under 200 ms at the 95th percentile.\n");

        var status = Parse(await service.StatusAsync(_repo, "main", "docs/spec.md"));
        status.GetProperty("rounds").GetArrayLength().Should().Be(1,
            "round 2 is about to run in the session round 1 belongs to");
        status.GetProperty("awaitingResolve").GetBoolean().Should().BeFalse();
    }
}
