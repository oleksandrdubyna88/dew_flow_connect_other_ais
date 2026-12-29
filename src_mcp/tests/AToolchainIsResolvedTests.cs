using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s2 t5 (security): <see cref="ToolchainResolve"/> — the file at the base wins; else detection at the base and at the head; a check the base had is never lost at the head; a stack that is known and not built is refused by name; neither
/// <c>not_configured</c> nor <c>toolchain_refused</c> plans a step. Scenarios D1 to D7, D11 of the SPEC that need no git (the golden trees, with real git, are story s2 t6).
/// </summary>
public sealed class AToolchainIsResolvedTests
{
    private static readonly string VsTestProject = "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"1\" /></ItemGroup></Project>";

    private static readonly string LibProject = "<Project Sdk=\"Microsoft.NET.Sdk\"/>";

    private static string Package(string scripts = "\"test\": \"jest\"") => "{ \"name\": \"p\", \"scripts\": { " + scripts + " }, \"devDependencies\": { \"jest\": \"1\" } }";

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

    private static readonly (string, string)[] Node = [("package.json", Package()), ("package-lock.json", "{}")];

    private static readonly (string, string)[] Solution = [("App.slnx", "x"), ("src/App.csproj", LibProject), ("tests/T.csproj", VsTestProject)];

    private sealed class Reads(ManifestRead atBase, ManifestRead atHead)
    {
        public int Base { get; private set; }

        public int Head { get; private set; }

        public ManifestRead AtBase() { Base++; return atBase; }

        public ManifestRead AtHead() { Head++; return atHead; }
    }

    private static Reads Tree(IEnumerable<(string, string)> atBase, IEnumerable<(string, string)>? atHead = null) =>
        new(new ManifestRead.Found(Set([.. atBase])), new ManifestRead.Found(Set([.. atHead ?? atBase])));

    private static ToolchainResolution Resolve(ToolchainRead file, Reads reads, string? setting = null) =>
        ToolchainResolve.Resolve(file, reads.AtBase, reads.AtHead, setting, ToolchainDefaults.Current);

    private static ToolchainRead NoFile => new ToolchainRead.NotConfigured();

    private static ToolchainRead File(params ToolchainProject[] projects) => new ToolchainRead.Configured(new RepoToolchain(projects, [], ToolchainTimeouts.Default));

    private static ToolchainCommand Cmd(params string[] argv) => new(true, argv);

    private static ResolvedToolchain Resolved(ToolchainResolution resolution) => resolution.Should().BeOfType<ToolchainResolution.Resolved>(resolution.ToString()).Subject.Toolchain;

    /// <summary>The lines the head's changes are reported as; the resolution must be a run of the head's definitions (owner decision 2026-11-26).</summary>
    private static string Reported(ToolchainResolution resolution) =>
        string.Join("; ", Resolved(resolution).Changes.LostSteps.Concat(Resolved(resolution).Changes.ChangedDefinitions));

    private static string Refused(ToolchainResolution resolution) => resolution.Should().BeOfType<ToolchainResolution.Refused>(resolution.ToString()).Subject.Sentence;

    [Fact]
    public void AStepTheBaseHadAndTheHeadHasNot_IsReportedAsLost_AndTheHeadsOwnStepsRun()
    {
        var noTest = new[] { ("package.json", Package("\"build\": \"tsc\"")), ("package-lock.json", "{}") };
        var resolution = Resolve(NoFile, Tree(Node, noTest));

        Reported(resolution).Should().StartWith("the worktree removed test of package.json");
        Resolved(resolution).Projects.Single().Detected!.Steps.Select(step => step.Name).Should().Equal("restore", "build");
    }

    [Fact]
    public void AScriptAddedAtTheHead_IsAChangeOfTheDefinition_AndIsReported()
    {
        var head = new[] { ("package.json", Package("\"test\": \"jest\", \"build\": \"tsc\"")), ("package-lock.json", "{}") };

        Reported(Resolve(NoFile, Tree(Node, head))).Should().Contain("the worktree changed scripts.build of package.json");
    }

    [Fact]
    public void OneRefusedProject_RefusesTheRepository_EvenWhenAnotherCouldBeChecked()
    {
        var files = Node.Concat([("broken/package.json", "{ nope")]);

        Refused(Resolve(NoFile, Tree(files))).Should().Contain("broken/package.json");
    }
}
