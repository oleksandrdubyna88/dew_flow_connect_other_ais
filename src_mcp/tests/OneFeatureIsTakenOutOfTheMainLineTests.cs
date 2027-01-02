using CoaiMcp.Core.Feature;
using CoaiMcp.Normalizer;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Feature;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A review by issue shows ONE feature (issue #1295), on a real repository: what other work merged between and after its pull requests is not in it.
/// </summary>
/// <remarks>
/// The rule cannot be read off the code — it is git's merge that has to be right — so each case is a history, and the assertion is which files and lines
/// a reviewer is shown. Run from a LINKED worktree, whose <c>.git</c> is a file, because that is where the gate is called from here.
/// </remarks>
public sealed class OneFeatureIsTakenOutOfTheMainLineTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private readonly string _root = TempDir.For("coai-one-feature-").Path;
    private string _repo = string.Empty;

    public async ValueTask InitializeAsync()
    {
        // A colon separates the folders of the list in which git is told where the repository's objects are.
        _repo = Path.Combine(_root, OperatingSystem.IsWindows() ? "main" : "ma:in");
        Directory.CreateDirectory(_repo);
        await Git("init", "-q", "-b", "main");
    }

    public ValueTask DisposeAsync()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task OtherWorkMergedBetweenAndAfter_IsNotShown_AndTheRepositoryGetsNoObject()
    {
        await Commit("base", ("src/Shared.cs", Lines()), ("src/Old.cs", Class("Old", 1)), ("src/Foreign.cs", Class("Foreign", 1)));
        var one = await Commit("feature 1", ("src/Shared.cs", Lines(second: "feature")), ("src/Mine.cs", Class("Mine", 1)), ("src/Old.cs", Class("Old", 2)));
        await Commit("other 1", ("src/Foreign.cs", Class("Foreign", 2)), ("src/Shared.cs", Lines(second: "feature", ninth: "other")));
        var two = await Commit("feature 2", ("src/Mine.cs", Class("Mine", 2)));
        await Git("mv", "src/Old.cs", "src/Renamed.cs");
        await Commit("other 2", ("src/Foreign.cs", Class("Foreign", 3)));
        var three = await Commit("feature 3", ("src/Last.cs", Class("Last", 1)));
        await Commit("other 3", ("src/Renamed.cs", Class("Old", 2) + "// other\n"));
        await Git("worktree", "add", "-q", "--detach", Path.Combine(_root, "linked"));
        var before = await Objects();

        var outline = await OutlineAsync(Path.Combine(_root, "linked"), two, three, one);

        outline.Files.Select(f => f.Path).Should().BeEquivalentTo(["src/Shared.cs", "src/Mine.cs", "src/Renamed.cs", "src/Last.cs"]);
        outline.Section.Should().Contain("feature").And.NotContain("+// 9 other", "the line of the other work in a shared file is not this feature's");
        var later = outline.BaseNote.Split('\n').Single(line => line.Contains("changed by OTHER work", StringComparison.Ordinal));
        outline.Section.Should().Contain("### src/Shared.cs (M, +1/-1) — also changed by OTHER work later").And.Contain("(+1/-1) — also changed by OTHER work later\n").And.NotMatchRegex("Mine.cs .*OTHER work");
        later.Should().Contain("`src/Shared.cs`").And.Contain("`src/Renamed.cs`", "the file is followed through the rename").And.NotContain("Mine.cs").And.NotContain("Foreign.cs");
        (await Objects()).Should().Be(before, "the tool says it only reads");
    }

    [Fact]
    public async Task AFileGitCannotMerge_IsSettledByWhatTheFeatureDidToIt()
    {
        await Commit("base", ("src/Gone.cs", Class("Gone", 1)), ("src/Again.cs", Class("Again", 1)), ("src/folder", "a file\n"));
        var one = await Commit("feature", ("src/Added.cs", Class("Added", 1)), ("src/Gone.cs", Class("Gone", 2)), ("src/Again.cs", null), ("src/folder", "a file of the feature\n"));
        await Commit("other", ("src/Added.cs", Class("Added", 7)), ("src/Gone.cs", null), ("src/Again.cs", Class("SomethingElse", 1)), ("src/folder", null));
        await Commit("other too", ("src/folder/Inside.cs", Class("Inside", 1)));

        var outline = await OutlineAsync(_repo, one);

        outline.Files.Select(f => (f.Path, f.Change)).Should().Equal([("src/Added.cs", FileChange.Added)],
            "the added file is the feature's; the one removed later, the one somebody else made again and the folder are not");
        outline.BaseNote.Should().Contain("nothing of that is left at head").And.Contain("`src/Gone.cs`").And.Contain("`src/Again.cs`");
    }

    /// <summary>A clean-up of a whole folder that others filled again: more names than one command line of Windows holds, and every one of them is read.</summary>
    [Fact]
    public async Task HundredsOfUnsettledFiles_AreAllSettled_InAFewGitCalls()
    {
        string[] names = [.. Enumerable.Range(0, 300).Select(i => $"src/{new string('n', 80)}{i}.cs")];
        await Commit("base", [.. names.Select(name => (name, (string?)Class("Old", 1)))]);
        var one = await Commit("feature", [.. names.Select(name => (name, (string?)null)), ("src/Mine.cs", Class("Mine", 1))]);
        await Commit("other makes them again", [.. names.Select(name => (name, (string?)Class("SomethingElse", 1)))]);
        var counted = new CountingLauncher(_launcher);

        var outline = await new FeatureOutlineBuilder(counted, new TreeSitterOutliner()).BuildForFeatureAsync(
            _repo, ((FeatureInput<FeatureCommits>.Accepted)await FindAsync(_repo, [one])).Value, ct: TestContext.Current.CancellationToken);

        outline.Files.Select(f => f.Path).Should().Equal("src/Mine.cs");
        counted.ListedTrees.Should().BeInRange(4, 12, "one call for each file took minutes");
    }

    private sealed class CountingLauncher(IProcessLauncher inner) : IProcessLauncher
    {
        public int ListedTrees { get; private set; }

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
        {
            ListedTrees += request.Arguments.Contains("ls-tree") ? 1 : 0;

            return inner.RunAsync(request, cancellationToken);
        }
    }

    /// <summary>Git pairs a removed file with a like one that comes later and calls it a rename; the commits say who made it.</summary>
    [Fact]
    public async Task ALikeFileOfOtherWork_IsNotTheFeatures_ButARenameOfTheFeaturesOwnFileIs()
    {
        await Commit("base", ("README", "base\n"));
        var one = await Commit("feature", ("src/[id]/Gone.cs", Class("Gone", 1)), ("src/Moved.cs", Lines()));
        await Commit("other removes it", ("src/[id]/Gone.cs", null));
        await Commit("other adds a like one", ("src/[id]/Foreign.cs", Class("Gone", 1) + "// other\n"));
        await Git("mv", "src/Moved.cs", "src/Here.cs");
        await Commit("other moves the feature's file", ("README", "other\n"));

        var outline = await OutlineAsync(_repo, one);

        outline.Files.Select(f => f.Path).Should().Equal("src/Here.cs");
        outline.Section.Should().NotContain("Foreign");
    }

    /// <summary>The old name of a moved file is free again, and somebody uses it: git would take the feature out of the stranger.</summary>
    [Fact]
    public async Task AMovedFileOfTheFeature_IsFound_AlthoughOtherWorkUsesItsOldName()
    {
        await Commit("base", ("src/A.cs", Lines()));
        var one = await Commit("feature", ("src/A.cs", Lines(second: "feature")));
        await Git("mv", "src/A.cs", "src/B.cs");
        await Commit("other moves it");
        await Commit("other uses the old name", ("src/A.cs", Class("Stranger", 1)));

        var outline = await OutlineAsync(_repo, one);

        outline.Files.Select(f => (f.Path, f.Added, f.Deleted)).Should().Equal(("src/B.cs", 1, 1));
        outline.Section.Should().NotContain("Stranger");
    }

    /// <summary>The review says that it only reads; a merge driver is a program of the person's that git would start.</summary>
    [Theory]
    [InlineData("merge.text.driver", "")]
    [InlineData("merge.local.driver", "* merge=local\n")]
    public async Task AMergeDriverOfTheConfiguration_IsNeverStarted(string driver, string attributes)
    {
        await Commit("base", ("a.txt", "1\n2\n3\n"));
        var one = await Commit("feature", ("a.txt", "1\nfeature\n3\n"));
        await Commit("other", ("a.txt", "1\nother\n3\n"));
        var mark = Path.Combine(_root, "started");
        await Git("config", driver, $"touch '{mark}'");
        await File.WriteAllTextAsync(Path.Combine(_repo, ".git", "info", "attributes"), attributes);

        var review = async () => await OutlineAsync(_repo, one);

        (await review.Should().ThrowAsync<ContextException>()).Which.Message.Should().Contain(driver);
        File.Exists(mark).Should().BeFalse();
    }

    /// <summary>A clone that fetched no old files reads them when it needs them, as it does for every other review.</summary>
    [Fact]
    public async Task APartialClone_IsReviewedToo()
    {
        await Commit("base", ("src/Mine.cs", Class("Mine", 1)));
        var one = await Commit("feature", ("src/Mine.cs", Class("Mine", 2)));
        await Commit("other", ("src/Mine.cs", Class("Mine", 2) + "// other\n"));
        await Git("config", "uploadpack.allowFilter", "true");
        await Git("config", "uploadpack.allowAnySHA1InWant", "true");
        var partial = Path.Combine(_root, "partial");
        await Git("clone", "-q", "--filter=blob:none", new Uri(_repo).AbsoluteUri, partial);

        (await OutlineAsync(partial, one)).Files.Select(f => f.Path).Should().Equal("src/Mine.cs");
    }

    [Fact]
    public async Task APullRequestMergedByRebase_AndTheFirstCommitOfARepository_AreFound()
    {
        var first = await Commit("the first commit", ("src/First.cs", Class("First", 1)));
        var other = await Commit("other", ("src/Foreign.cs", Class("Foreign", 1)));
        await Commit("rebased 1", ("src/A.cs", Class("A", 1)));
        var last = await Commit("rebased 2", ("src/B.cs", Class("B", 1)));

        var outline = await OutlineAsync(_repo, first[..10], $"{other}..{last}");

        outline.Files.Select(f => f.Path).Should().BeEquivalentTo(["src/First.cs", "src/A.cs", "src/B.cs"]);
    }

    [Fact]
    public async Task WhatIsNotOnePullRequestOfTheMainLine_IsRefusedWithItsReason()
    {
        var (a, b) = (await Commit("a", ("a.cs", "1\n")), await Commit("b", ("a.cs", "2\n")));
        await Git("checkout", "-q", "-b", "side");
        var side = await Commit("side", ("side.cs", "1\n"));
        await Git("checkout", "-q", "main");
        await Git("merge", "-q", "--no-ff", "-m", "merge", "side");
        var merge = await Head();

        (await RefusalAsync(side)).Should().Contain("is not a commit of the main line");
        (await RefusalAsync(string.Empty)).Should().Contain("give its full id", "a beginning that several commits share is no reason to merge anything");
        (await RefusalAsync(b, b)).Should().Contain("name the same commit");
        (await RefusalAsync($"{b}..{a}")).Should().Contain("holds no commit");
        (await RefusalAsync($"{a}..{a}")).Should().Contain("holds no commit");
        (await RefusalAsync($"{a}..{merge}")).Should().Contain("holds the merge commit");
        (await RefusalAsync(merge)).Should().BeEmpty("a merge commit alone is one pull request");
    }

    private async Task<FeatureOutline> OutlineAsync(string repo, params string[] commits) =>
        await FindAsync(repo, commits) is FeatureInput<FeatureCommits>.Accepted { Value: var found }
            ? await new FeatureOutlineBuilder(_launcher, new TreeSitterOutliner()).BuildForFeatureAsync(repo, found, ct: TestContext.Current.CancellationToken)
            : throw new InvalidOperationException(await RefusalAsync(commits));

    private async Task<string> RefusalAsync(params string[] commits) =>
        await FindAsync(_repo, commits) is FeatureInput<FeatureCommits>.Refused no ? no.Sentence : string.Empty;

    private async Task<FeatureInput<FeatureCommits>> FindAsync(string repo, string[] commits) =>
        await FeatureMainLine.FindAsync(_launcher, repo, await Head(), [.. commits.Select((c, i) => new FeatureEpic("t", "s", string.Empty, $"#{i + 1}") { Commit = c })], TestContext.Current.CancellationToken);

    /// <summary>Commits these files; a null text removes the file.</summary>
    private async Task<string> Commit(string message, params (string Path, string? Text)[] files)
    {
        foreach (var (path, text) in files)
        {
            var full = Path.Combine(_repo, path);
            if (text is null)
            {
                File.Delete(full);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, text);
        }

        await Git("add", "-A");
        await Git("commit", "-q", "-m", message);

        return await Head();
    }

    private async Task<string> Head() => (await Git("rev-parse", "HEAD")).Trim();

    private async Task<string> Objects() => await Git("count-objects", "-v");

    private async Task<string> Git(params string[] args)
    {
        var result = await _launcher.RunAsync(new ProcessRequest("git", ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "-c", "core.autocrlf=false", .. args], _repo));
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.StdErr}");

        return result.StdOut;
    }

    private static string Class(string name, int value) => $"public sealed class {name}\n{{\n    public int Value() => {value};\n\n    public string Name() => \"{name}\";\n}}\n";

    private static string Lines(string second = "base", string ninth = "base") =>
        "public sealed class Shared\n{\n" + string.Concat(Enumerable.Range(1, 12).Select(i => $"    public string M{i}()\n    {{\n        return \"{(i == 2 ? second : i == 9 ? ninth : "base")}\"; // {i}\n    }}\n\n")) + "}\n";
}
