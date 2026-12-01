using System.Text.RegularExpressions;
using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s3 t2, DoD d1 and d4 (<c>v2/epoch-3/e5-work-scheduler/stories/s3-candidate-merge/tasks/t2-green-trees/task.yaml</c>; plan gate F0; scenario C12): the check id is ONE hash over the tree of the commit, the tree of the base that the resolution read, the digest of the resolved step
/// plan and the version of the id's format — pure, and made from the same <see cref="ToolchainResolve"/> and <see cref="StepPlan"/> that the checks run on. For one tree, each input that defines the checks gives another id, so no record is found and the checks run again.
/// </summary>
/// <remarks>The resolutions here are made by the product's own <see cref="ToolchainResolve"/> over in-memory manifests (the same fixtures the resolver's own suite uses): no git and no disk. The git-backed road to the same function is in the candidate suites.</remarks>
public sealed partial class ACheckIdTests
{
    private static readonly string TreeA = new('a', 40);

    private static readonly string TreeB = new('b', 40);

    private static readonly string TreeC = new('c', 40);

    private static readonly string LibProject = "<Project Sdk=\"Microsoft.NET.Sdk\"/>";

    private static readonly string VsTestProject = "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"1\" /></ItemGroup></Project>";

    private static readonly (string, string)[] Solution = [("App.slnx", "x"), ("src/App.csproj", LibProject), ("tests/T.csproj", VsTestProject)];

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Hex { get; }

    private static ManifestSet Set(params (string Path, string Text)[] files)
    {
        var table = ToolchainDefaults.Current;
        var list = new List<ManifestFile>();
        foreach (var (path, text) in files)
        {
            var kind = ManifestSearch.Classify(path, table) ?? throw new InvalidOperationException($"{path} is not a name the search looks for");
            list.Add(new ManifestFile(path, kind.Stack, kind.Kind, new string('a', 40), text.Length, kind.Kind == ManifestKind.Present ? string.Empty : text));
        }

        return new ManifestSet(new string('c', 40), [.. list.OrderBy(file => file.Path, StringComparer.Ordinal)], []);
    }

    private static ToolchainResolution Detected(string? setting = null, ToolchainDefaults? table = null, IEnumerable<(string, string)>? tree = null)
    {
        var found = new ManifestRead.Found(Set([.. tree ?? Solution]));

        return ToolchainResolve.Resolve(new ToolchainRead.NotConfigured(), () => found, () => found, setting, table ?? ToolchainDefaults.Current);
    }

    private static ToolchainCommand Cmd(params string[] argv) => new(true, argv);

    private static ToolchainRead FileOf(ToolchainTimeouts? timeouts = null, params ToolchainProject[] projects) =>
        new ToolchainRead.Configured(new RepoToolchain(projects, [], timeouts ?? ToolchainTimeouts.Default));

    private static ToolchainProject Project(string build = "build", string test = "test", string path = "src") =>
        new(path, "dotnet", Cmd("dotnet", build, "-m:{jobs}"), Cmd("dotnet", test), null);

    private static ToolchainResolution FromFile(ToolchainRead file, ToolchainRead? baseFile = null)
    {
        var none = new ManifestRead.Refused("not asked");

        return ToolchainResolve.Resolve(file, () => none, () => none, null, ToolchainDefaults.Current, baseFile);
    }

    private static string? IdOf(ToolchainResolution resolution, string commitTree = "c", string baseTree = "b", ToolchainDefaults? table = null) =>
        CheckId.ForResolution(resolution, table ?? ToolchainDefaults.Current, Tree(commitTree), Tree(baseTree));

    private static string Tree(string letter) => new(letter[0], 40);

    private static ResolvedToolchain Resolved(ToolchainResolution resolution) => resolution.Should().BeOfType<ToolchainResolution.Resolved>(resolution.ToString()).Subject.Toolchain;

    // ---------- d1: the id is one hash of four inputs, and pure ----------

    [Fact]
    public void D1_TheId_IsOneSha256_OfTheTwoTrees_TheDigestOfThePlan_AndTheVersion_AndTheSameInputsGiveTheSameId()
    {
        var digest = CheckId.PlanDigest(Resolved(FromFile(FileOf(null, Project()))), ToolchainDefaults.Current);

        var id = CheckId.Of(TreeA, TreeB, digest);

        Sha256Hex.IsMatch(id).Should().BeTrue();
        CheckId.IsId(id).Should().BeTrue();
        CheckId.Of(TreeA, TreeB, digest).Should().Be(id, "pure: the same inputs, the same id");
        CheckId.Of(TreeC, TreeB, digest).Should().NotBe(id, "the tree of the commit is an input");
        CheckId.Of(TreeA, TreeC, digest).Should().NotBe(id, "the tree of the base is an input");
        CheckId.Of(TreeB, TreeA, digest).Should().NotBe(id, "the two trees are not interchangeable");
        CheckId.Of(TreeA, TreeB, new string('0', 64)).Should().NotBe(id, "the digest of the plan is an input");
        CheckId.Hash(new CheckIdInputs(TreeA, TreeB, digest, CheckId.FormatVersion)).Should().Be(id);
        CheckId.Hash(new CheckIdInputs(TreeA, TreeB, digest, CheckId.FormatVersion + 1)).Should().NotBe(id, "the version of the id's own format is an input");
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789")]
    [InlineData("../aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\n")]
    public void D1_AnId_HasOneStrictShape_SixtyFourLowerCaseHex(string text) => CheckId.IsId(text).Should().BeFalse();

    [Fact]
    public void D1_TheDigest_IsMadeFromTheSamePlanTheChecksRunOn_OneLinePerPlannedStep_WithTheFieldsOfTheDoD()
    {
        var resolution = Detected();
        var toolchain = Resolved(resolution);
        var plan = StepPlan.Of(toolchain, ToolchainDefaults.Current, 2);

        var lines = CheckId.PlanLines(toolchain, ToolchainDefaults.Current);

        plan.Should().NotBeEmpty();
        lines.Should().HaveCount(plan.Count, "one line for each planned step, the same steps");
        for (var n = 0; n < plan.Count; n++)
        {
            lines[n].Should().Contain(plan[n].Project, "the project of the step");
            lines[n].Should().Contain(plan[n].Step.Wire(), "the name of the step");
            lines[n].Should().Contain(plan[n].WorkingFolder, "the working folder");
            lines[n].Should().Contain(((int)plan[n].Timeout.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture), "the timeout");
            plan[n].Argv.Where(item => !item.Contains("-m:", StringComparison.Ordinal)).Should().OnlyContain(item => lines[n].Contains(item, StringComparison.Ordinal), "the argv");
        }

        lines.Should().Contain(line => line.Contains("host", StringComparison.Ordinal), "the restore step's network state is in it");
        lines.Should().Contain(line => line.Contains("none", StringComparison.Ordinal), "the test step's network state is in it");
        CheckId.PlanDigest(toolchain, ToolchainDefaults.Current).Should().Be(CheckId.PlanDigest(Resolved(Detected()), ToolchainDefaults.Current), "the digest of the same resolution twice is the same");
    }

    [Fact]
    public void D1_ANotConfiguredAndARefusedResolution_HaveNoId_BecauseNothingIsPlanned()
    {
        var notConfigured = ToolchainResolve.Resolve(new ToolchainRead.NotConfigured(), () => new ManifestRead.Found(Set()), () => new ManifestRead.Found(Set()), "off", ToolchainDefaults.Current);
        var refused = ToolchainResolve.Resolve(new ToolchainRead.Refused(["bad"]), () => new ManifestRead.Found(Set()), () => new ManifestRead.Found(Set()), null, ToolchainDefaults.Current);

        notConfigured.Should().BeOfType<ToolchainResolution.NotConfigured>();
        refused.Should().BeOfType<ToolchainResolution.Refused>();
        IdOf(notConfigured).Should().BeNull();
        IdOf(refused).Should().BeNull();
        CheckId.InputsOf(refused, ToolchainDefaults.Current, TreeA, TreeB).Should().BeNull();
    }

    [Fact]
    public void D1_TheInputsOfAnId_AreWhatTheDoDNames_AndGiveThatIdAgain()
    {
        var resolution = FromFile(FileOf(null, Project()));

        var inputs = CheckId.InputsOf(resolution, ToolchainDefaults.Current, TreeA, TreeB);

        inputs.Should().NotBeNull();
        inputs!.CommitTree.Should().Be(TreeA);
        inputs.BaseTree.Should().Be(TreeB);
        inputs.Version.Should().Be(CheckId.FormatVersion);
        inputs.PlanDigest.Should().Be(CheckId.PlanDigest(Resolved(resolution), ToolchainDefaults.Current));
        CheckId.Hash(inputs).Should().Be(CheckId.ForResolution(resolution, ToolchainDefaults.Current, TreeA, TreeB));
    }

    // ---------- d4 / C12: each input that defines the checks gives another id ----------

    [Fact]
    public void C12_TheSameInputs_GiveTheSameId_AndANewResolutionOfTheSameTree_FindsTheSameId()
    {
        var first = IdOf(FromFile(FileOf(null, Project())));
        var again = IdOf(FromFile(FileOf(null, Project())));
        var detectedA = IdOf(Detected());
        var detectedB = IdOf(Detected());

        first.Should().NotBeNull().And.Be(again);
        detectedA.Should().NotBeNull().And.Be(detectedB);
        first.Should().NotBe(detectedA);
    }

    [Fact]
    public void C12_AnotherToolchainFileAtTheHead_AChangedTestCommand_GivesAnotherId()
    {
        var before = IdOf(FromFile(FileOf(null, Project(test: "test"))));
        var after = IdOf(FromFile(FileOf(null, Project(test: "test-other"))));
        var buildChanged = IdOf(FromFile(FileOf(null, Project(build: "build-other"))));
        var timeoutChanged = IdOf(FromFile(FileOf(new ToolchainTimeouts(TimeSpan.FromMinutes(7), TimeSpan.FromMinutes(31)), Project())));
        var projectMoved = IdOf(FromFile(FileOf(null, Project(path: "other"))));

        new[] { before, after, buildChanged, timeoutChanged, projectMoved }.Should().OnlyHaveUniqueItems().And.NotContainNulls("each change of the file's own checks is another id");
    }

    [Fact]
    public void C12_AFileThatWasAddedOrRemoved_FileAgainstDetection_GivesAnotherId()
    {
        var detection = IdOf(Detected());
        var file = IdOf(FromFile(FileOf(null, Project())));
        var found = new ManifestRead.Found(Set([.. Solution]));
        var removedAtHead = IdOf(ToolchainResolve.Resolve(new ToolchainRead.NotConfigured(), () => found, () => found, null, ToolchainDefaults.Current, FileOf(null, Project()))); // the head dropped the file the base had: detection decides

        detection.Should().NotBeNull();
        file.Should().NotBeNull().And.NotBe(detection, "a file at the head against none");
        removedAtHead.Should().Be(detection, "a removed file is the same plan as no file at all");
    }

    [Fact]
    public void C12_AnotherBaseTree_GivesAnotherId()
    {
        var resolution = FromFile(FileOf(null, Project()));

        IdOf(resolution, baseTree: "b").Should().NotBe(IdOf(resolution, baseTree: "d"), "the resolution read the base, and the base is another tree");
        IdOf(resolution, commitTree: "c").Should().NotBe(IdOf(resolution, commitTree: "e"), "another tree of the commit");
    }

    [Fact]
    public void C12_AChangedDefaultOfSharedToolchainsJson_AFakeTable_GivesAnotherId()
    {
        var text = File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "toolchains.json"));
        const string build = "\"build\", \"{unit}\", \"-c\", \"Debug\", \"--no-restore\", \"-m:{jobs}\"";
        text.Should().Contain(build, "the fake table changes a default that this fixture knows by its text");
        var fake = ToolchainDefaults.Parse(text.Replace(build, "\"build\", \"{unit}\", \"-c\", \"Debug\", \"--no-restore\", \"-v:q\", \"-m:{jobs}\"", StringComparison.Ordinal));

        var shipped = IdOf(Detected());
        var changed = IdOf(Detected(table: fake), table: fake);

        shipped.Should().NotBeNull();
        changed.Should().NotBeNull().And.NotBe(shipped, "a changed default of the table is a changed step");
    }

    [Fact]
    public void C12_ADifferentSettingOfDetection_GivesNoRecordToFind_BecauseThereIsNoPlanOrAnotherOne()
    {
        var on = IdOf(Detected(setting: "on"));
        var unset = IdOf(Detected(setting: null));
        var off = IdOf(ToolchainResolve.Resolve(new ToolchainRead.NotConfigured(), () => new ManifestRead.Found(Set([.. Solution])), () => new ManifestRead.Found(Set([.. Solution])), "off", ToolchainDefaults.Current));

        on.Should().NotBeNull().And.Be(unset, "on is the default");
        off.Should().BeNull("with detection off and no file nothing is planned, so there is no id and no record can stand for it: the caller must check again");
    }

    [Fact]
    public void C12_AFileThatNamesNoCommand_TakesTheDefaultsOfItsFolder_AndAChangedManifestIsAnotherId()
    {
        ToolchainRead File() => new ToolchainRead.Configured(new RepoToolchain([new ToolchainProject("app", "dotnet", ToolchainCommand.NotStated, ToolchainCommand.NotStated, null)], [], ToolchainTimeouts.Default));
        var tree = Solution.Select(file => ($"app/{file.Item1}", file.Item2)).Append(("global.json", "{}")).ToList();
        var more = tree.Where(file => !file.Item1.EndsWith("tests/T.csproj", StringComparison.Ordinal)).ToList();
        ToolchainResolution Resolve(List<(string, string)> files)
        {
            var found = new ManifestRead.Found(Set([.. files]));

            return ToolchainResolve.Resolve(File(), () => found, () => found, null, ToolchainDefaults.Current);
        }

        IdOf(Resolve(tree)).Should().NotBeNull().And.Be(IdOf(Resolve(tree)));
        IdOf(Resolve(more)).Should().NotBe(IdOf(Resolve(tree)), "a project the manifests lose is a step the plan loses");
    }

    [Fact]
    public void C12_AChangeOfJobsAlone_DoesNotChangeTheId_TheDigestIsOfTheArgvBeforeJobsIsFilled()
    {
        var resolution = FromFile(FileOf(null, Project()));
        var toolchain = Resolved(resolution);
        var two = StepPlan.Of(toolchain, ToolchainDefaults.Current, 2);
        var four = StepPlan.Of(toolchain, ToolchainDefaults.Current, 4);

        two.SelectMany(step => step.Argv).Should().NotEqual(four.SelectMany(step => step.Argv), "the precondition: the filled argv does differ with {jobs}");
        CheckId.PlanLines(toolchain, ToolchainDefaults.Current).Should().Contain(line => line.Contains("{jobs}", StringComparison.Ordinal), "the argv in the digest is the one with {jobs} still in it");
        IdOf(resolution).Should().Be(IdOf(FromFile(FileOf(null, Project()))));
    }

    [Fact]
    public void C12_ADetectedProjectThatTheHeadAddsOrRemoves_IsAnotherPlan_AndSoAnotherId()
    {
        var without = IdOf(Detected(tree: Solution));
        var with = IdOf(Detected(tree: Solution.Append(("package.json", "{ \"name\": \"p\", \"scripts\": { \"test\": \"jest\" }, \"devDependencies\": { \"jest\": \"1\" } }")).Append(("package-lock.json", "{}"))));

        without.Should().NotBeNull();
        with.Should().NotBeNull().And.NotBe(without);
    }
}
