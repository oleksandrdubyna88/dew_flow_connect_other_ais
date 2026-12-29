using CoaiMcp.Runners.Context;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The reviewers are shown the project's OWN conventions.
/// </summary>
/// <remarks>
/// <para>Every repository this gate reviews carries written rules — `CLAUDE.md`, `AGENTS.md`,
/// `GEMINI.md`, `.claude/rules/**` — and the reviewers had never been shown a line of them. So the
/// gate could call a change well written by the reviewer's own standards while it broke four rules
/// the project wrote down and enforces on humans. Measured on this product's own rounds: not one
/// finding in three rounds referenced a project rule, because no rule was in the prompt.</para>
/// <para>A reviewer cannot flag what it was never told, and its silence reads as approval.</para>
/// </remarks>
public sealed class RuleFilesTests : IDisposable
{
    private readonly string _repo = TempDir.For("coai-rules-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_repo, recursive: true);
        }
        catch (IOException) { }
    }

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_repo, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string Filler(string marker, int bytes) => marker + new string('x', bytes);

    [Fact]
    public void NeutralRulesIncludeProjectAndLocalPolicy_BeforeSharedBodies_WithoutMountHousekeeping()
    {
        Write(".gitmodules", "[submodule \"conventions\"]\n path = .agents/conventions\n url = https://example.invalid/rules\n");
        Write(".agents/PROJECT.md", "Project obligations");
        Write(".agents/rules/nested/local.md", "Local obligations");
        Write(".agents/conventions/common/security.md", "Shared security");
        Write(".agents/conventions/csharp/doctrine.md", "C# constraints");
        Write(".agents/conventions/typescript/doctrine.md", "TypeScript constraints");
        Write(".agents/conventions/rust/doctrine.md", "Rust constraints");
        Write(".agents/conventions/research/audit.md", "Historical audit");
        Write(".agents/conventions/.agents/PROJECT.md", "Conventions source obligations");
        Write(".agents/conventions/ENTRY.md", "Source loading procedure");

        var bundle = RuleFiles.Collect(_repo, RuleOrder.Walk);

        bundle.Files.Select(file => file.Path).Should().BeEquivalentTo([
            ".agents/PROJECT.md", ".agents/rules/nested/local.md",
            ".agents/conventions/common/security.md", ".agents/conventions/csharp/doctrine.md",
            ".agents/conventions/typescript/doctrine.md", ".agents/conventions/rust/doctrine.md",
        ]);
        bundle.Files.Take(2).Select(file => file.Path).Should().Equal([
            ".agents/PROJECT.md", ".agents/rules/nested/local.md",
        ]);
        bundle.MissingMounts.Should().BeEmpty();
    }

    [Fact]
    public void ADeclaredNeutralMountWithoutRuleBodies_IsReportedAsMissing()
    {
        Write(".gitmodules", "[submodule \"conventions\"]\n path = .agents/conventions\n url = https://example.invalid/rules\n");
        Write(".agents/conventions/.git", "gitdir: unpopulated\n");

        var bundle = RuleFiles.Collect(_repo);

        bundle.MissingMounts.Should().Equal([".agents/conventions"]);
        bundle.Render().Should().Contain("NOT in the tree");
    }

    // ---------- the budget, and saying what it cut ----------

    [Fact]
    public void PastTheBudget_TheOmissionsAreNamed_NeverSilent()
    {
        // A silent truncation lets a reviewer report compliance with rules it never saw, which is
        // worse than showing it none: it turns an absence of evidence into a clean bill of health.
        Write("CLAUDE.md", Filler("entry", 3_000));
        Write(".claude/rules/a.md", Filler("first", 3_000));
        Write(".claude/rules/b.md", Filler("second", 3_000));
        Write(".claude/rules/c.md", Filler("third", 3_000));

        var bundle = RuleFiles.Collect(_repo, budgetBytes: 7_000);

        bundle.Bytes.Should().BeLessThanOrEqualTo(7_000);
        bundle.Omitted.Should().NotBeEmpty();
        bundle.Render().Should().Contain("omitted for length").And.Contain(bundle.Omitted[0]);
    }

    [Fact]
    public void TheRenderedBlock_NamesEachFile_SoAFindingCanCiteTheRule()
    {
        Write("CLAUDE.md", "Records for DTOs. Cyclomatic complexity of four.");

        var rendered = RuleFiles.Collect(_repo).Render();

        rendered.Should().Contain("CLAUDE.md").And.Contain("Cyclomatic complexity of four");
    }
}
