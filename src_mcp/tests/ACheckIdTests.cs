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
}
