using CoaiBench.Store;
using FluentAssertions;
using Xunit;

namespace CoaiBench.Tests;

/// <summary>
/// A round reads its case's plan text from the checkout it reviews, so a corpus that names a file the tree no longer holds
/// fails only when somebody pays for a run. Asked here instead.
/// </summary>
public sealed class TheCorpusNamesRealPlansTests
{
    [Fact]
    public async Task EveryCaseOfTheShippedCorpus_NamesAPlanFileOfThisTree()
    {
        var root = Root();
        var corpus = await RunStore.LoadCorpusAsync(Path.Combine(root, "src_bench", "corpus.json"), TestContext.Current.CancellationToken);

        corpus.Should().NotBeEmpty("a corpus of nothing would pass the check below for ever");
        corpus.Should().OnlyContain(work => File.Exists(Path.Combine(root, work.PlanFile)), "a case's plan is read from the tree");
    }

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src_bench", "corpus.json")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("no src_bench/corpus.json above the test binary");
    }
}
