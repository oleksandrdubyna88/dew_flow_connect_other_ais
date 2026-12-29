using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The agy hook takes the coai folder from where it runs — the parent of its own <c>.agents</c> working folder — and never from the
/// payload's <c>cwd</c>, which agy sets to the first of its SORTED <c>workspacePaths</c>: a granted root whenever one sorts before the coai
/// folder (research/PLAN_the_agy_hook_on_windows_folds_dot_dot_as_text_E1_S1_spec.md, W3).
/// </summary>
/// <remarks>The tests set <c>cwd</c> and the order of the entries themselves; none of them sorts.</remarks>
public sealed class TheAgyHookKnowsItsOwnFolderTests : AgyHookFixture
{

    private string AsAgySends(string path, string[] entries, string tool = "read_file") => Sent(path, entries[0], entries, tool).ToJsonString();

    [Fact]
    public void F3_InEveryOrderOfTheEntries_TheRootsAreReadable_AndTheCoaiFolderIsNot()
    {
        string[] entries = [At("aaa"), Home, At("job-1")];
        var orders = Permutations(entries).ToList();
        orders.Should().HaveCount(6);

        foreach (var order in orders)
        {
            var spelled = string.Join(", ", order.Select(Path.GetFileName));
            Allowed(AsAgySends(At("aaa/inside.txt"), order), $"aaa/inside.txt, order {spelled}");
            Allowed(AsAgySends(At("job-1/inside.txt"), order), $"job-1/inside.txt, order {spelled}");
            Denied(AsAgySends(At("home/.agents/hooks.json"), order), control: AsAgySends(At("aaa/inside.txt"), order), why: $"hooks.json, order {spelled}");
        }
    }

    private static IEnumerable<string[]> Permutations(string[] items) =>
        items.Length <= 1
            ? [items]
            : items.SelectMany((item, i) => Permutations([.. items.Where((_, j) => j != i)]).Select(rest => (string[])[item, .. rest]));
}
