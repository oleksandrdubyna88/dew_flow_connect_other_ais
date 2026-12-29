using CoaiMcp.Runners.Context;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Which rules survive a budget that cannot hold them all.
/// </summary>
/// <remarks>
/// <para>The family corpus is far larger than the 90 KB a round can carry, and selection is
/// whole-file — so the ORDER decides what a reviewer is judged against, and what it is never shown.
/// Measured 2026-09-06: in plain enumeration order the two longest files took a quarter of the
/// budget, and <c>testing.md</c>, <c>security.md</c>, <c>reuse-first.md</c> and all three language
/// doctrines reached no reviewer at all. The draw was installed against that, at the cost of a gate
/// whose answer changes between two rounds over one fix.</para>
/// <para>These tests pin the other cure: a priority that is written down, so the same tree gives the
/// same bundle and the rules a finding is most often written against are the ones that fit.</para>
/// </remarks>
public sealed class RuleOrderTests : IDisposable
{
    private readonly string _repo = TempDir.For("coai-order-").Path;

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

    private void WriteFamilyMount()
    {
        Write(".gitmodules", "[submodule \"conventions\"]\n path = .agents/conventions\n url = https://example.invalid/rules\n");
        Write(".agents/conventions/common/development-workflow.md", Filler("development-workflow", 14_000));
        Write(".agents/conventions/common/http-contracts.md", Filler("http-contracts", 11_000));
        Write(".agents/conventions/common/security.md", Filler("security", 8_500));
        Write(".agents/conventions/common/testing.md", Filler("testing", 25_000));
        Write(".agents/conventions/csharp/doctrine.md", Filler("csharp", 4_600));
        Write(".agents/conventions/rust/doctrine.md", Filler("rust", 4_450));
        Write(".agents/conventions/typescript/doctrine.md", Filler("typescript", 5_800));
    }

    [Fact]
    public void TheFallbackOrder_ShowsTheDoctrines_NotOnlyTheTwoLongestFiles()
    {
        WriteFamilyMount();

        var bundle = RuleFiles.Collect(_repo, 49_000, RuleOrder.Walk);

        bundle.Files.Select(file => file.Path).Should().Contain([
            ".agents/conventions/common/testing.md",
            ".agents/conventions/common/security.md",
            ".agents/conventions/csharp/doctrine.md",
            ".agents/conventions/typescript/doctrine.md",
        ]);
        bundle.Omitted.Should().Contain([
            ".agents/conventions/common/development-workflow.md",
            ".agents/conventions/common/http-contracts.md",
        ]);
    }
}
