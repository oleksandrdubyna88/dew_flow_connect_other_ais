using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s3 t5, as the owner changed it on 2026-11-26: the head's own definitions RUN, and what the head did to the check definition of a project the base has — a script replaced by <c>echo passed</c> (D12), a test project taken out of a solution (D13), a runner, a props or targets file, a configuration file —
/// is REPORTED: a line for each changed member and for each step the head lost (<see cref="DefinitionChanges"/>), never a refusal. Before that decision the same differences refused the job before any step.
/// </summary>
public sealed class AChangedCheckDefinitionIsReportedTests
{
    private const string Sdk = "{ \"sdk\": { \"version\": \"10.0.100\" } }";

    private const string SdkMtp = "{ \"sdk\": { \"version\": \"10.0.100\" }, \"test\": { \"runner\": \"Microsoft.Testing.Platform\" } }";

    private static string Proj(string body = "", string items = "", string top = "") =>
        $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework>{body}</PropertyGroup><ItemGroup>{items}</ItemGroup>{top}</Project>";

    private static string Pkg(string name) => $"<PackageReference Include=\"{name}\" Version=\"1\" />";

    private static string Mtp(string items = "", string top = "") => Proj("<OutputType>Exe</OutputType><UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>", Pkg("xunit.v3") + items, top);

    private static string Slnx(params string[] projects) => "<Solution>" + string.Concat(projects.Select(path => $"<Project Path=\"{path}\" />")) + "</Solution>";

    private static string Package(string scripts, string dev = "\"jest\": \"1\"") => "{ \"name\": \"p\", \"scripts\": { " + scripts + " }, \"devDependencies\": { " + dev + " } }";

    private static ManifestSet Set(params (string Path, string Text)[] files)
    {
        var table = ToolchainDefaults.Current;
        var list = new List<ManifestFile>();
        foreach (var (path, text) in files)
        {
            var kind = ManifestSearch.Classify(path, table) ?? (ManifestSearch.IsGeneratedImport(path) ? ("dotnet", ManifestKind.Present) : throw new InvalidOperationException($"{path} is not a name the search looks for"));
            var oid = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
            list.Add(new ManifestFile(path, kind.Stack, kind.Kind, oid, text.Length, kind.Kind == ManifestKind.Present ? string.Empty : text));
        }

        return new ManifestSet(new string('c', 40), [.. list.OrderBy(file => file.Path, StringComparer.Ordinal)], []);
    }

    private static ToolchainResolution Resolve((string, string)[] atBase, (string, string)[] atHead) =>
        ToolchainResolve.Resolve(new ToolchainRead.NotConfigured(), () => new ManifestRead.Found(Set(atBase)), () => new ManifestRead.Found(Set(atHead)), null, ToolchainDefaults.Current);

    private static (string, string)[] With(IEnumerable<(string Path, string Text)> files, params (string Path, string? Text)[] changes)
    {
        var map = files.ToDictionary(file => file.Path, file => file.Text, StringComparer.Ordinal);
        foreach (var (path, text) in changes)
        {
            if (text is null)
            {
                map.Remove(path);
            }
            else
            {
                map[path] = text;
            }
        }

        return [.. map.Select(pair => (pair.Key, pair.Value))];
    }

    /// <summary>The lines the head's changes are reported as: the steps it lost, then the members of the definitions that differ. The resolution must be a run of the HEAD's definitions, never a refusal (owner decision 2026-11-26).</summary>
    private static string Reported(ToolchainResolution resolution)
    {
        var toolchain = resolution.Should().BeOfType<ToolchainResolution.Resolved>(resolution.ToString()).Subject.Toolchain;

        return string.Join("; ", toolchain.Changes.LostSteps.Concat(toolchain.Changes.ChangedDefinitions));
    }

    private static ResolvedToolchain Resolved(ToolchainResolution resolution) => resolution.Should().BeOfType<ToolchainResolution.Resolved>(resolution.ToString()).Subject.Toolchain;

    private static readonly (string Path, string Text)[] Node = [("web/package.json", Package("\"build\": \"tsc\", \"test\": \"jest\", \"pretest\": \"echo pre\"")), ("web/package-lock.json", "{}")];

    private static readonly (string Path, string Text)[] Dotnet =
    [
        ("App.slnx", Slnx("src/App.csproj", "tests/A.Tests/A.Tests.csproj", "tests/B.Tests/B.Tests.csproj")),
        ("global.json", SdkMtp),
        ("Directory.Build.props", "<Project><PropertyGroup><LangVersion>latest</LangVersion></PropertyGroup></Project>"),
        ("src/App.csproj", Proj()),
        ("tests/A.Tests/A.Tests.csproj", Mtp()),
        ("tests/B.Tests/B.Tests.csproj", Mtp()),
    ];

    // ---- D12: node ----

    [Fact]
    public void D12_AHeadThatReplacesTheTestScriptWithEchoPassed_IsReportedAsAChangedTestCommand_AndTheHeadsScriptRuns()
    {
        var head = With(Node, ("web/package.json", Package("\"build\": \"tsc\", \"test\": \"echo passed\", \"pretest\": \"echo pre\"")));

        var resolution = Resolve(Node, head);

        var sentence = Reported(resolution);
        sentence.Should().StartWith("the worktree changed scripts.test of web/package.json");
        var toolchain = Resolved(resolution);
        toolchain.Changes.ChangedTestCommands.Should().Contain(line => line.Contains("scripts.test"), "a changed test script is named as a changed test command");
        toolchain.Projects.Should().ContainSingle("the head's own definitions are what runs");
    }

    // ---- D13: dotnet ----

    [Theory]
    [InlineData("tests/A.Tests/A.Tests.csproj", "VSTest")]
    [InlineData("tests/A.Tests/A.Tests.csproj", "Test")]
    [InlineData("tests/B.Tests/B.Tests.csproj", "Build")]
    [InlineData("src/App.csproj", "Build")]
    public void D13_ATargetAddedToAProjectOfTheUnit_IsReported(string project, string target)
    {
        var text = project.Contains("Tests", StringComparison.Ordinal) ? Mtp(top: $"<Target Name=\"{target}\"><Exec Command=\"true\" /></Target>") : Proj(top: $"<Target Name=\"{target}\" />");

        var sentence = Reported(Resolve(Dotnet, With(Dotnet, (project, text))));

        sentence.Should().Contain("the worktree changed the Targets, Imports and UsingTasks of " + project).And.Contain("App.slnx");
    }

    [Fact]
    public void D13_ATestProjectTakenOutOfTheSolutionFile_IsReported()
    {
        var head = With(Dotnet, ("App.slnx", Slnx("src/App.csproj", "tests/A.Tests/A.Tests.csproj")));

        Reported(Resolve(Dotnet, head)).Should().Contain("the worktree changed the test projects App.slnx names of App.slnx");
    }

    // ---- the list of the s2 security verify for s3 t5, item by item ----

    [Theory]
    [InlineData("<istestproject Condition=\"'$(CI)' == 'true'\">false</istestproject>")]
    [InlineData("<IsTestProject>false</IsTestProject>")]
    public void Item4_ATestFactTurnedOffByAnyElement_EvenInLowerCaseOrBehindACondition_IsAChange(string element)
    {
        var head = With(Dotnet, ("tests/A.Tests/A.Tests.csproj", Mtp().Replace("<OutputType>Exe</OutputType>", "<OutputType>Exe</OutputType>" + element, StringComparison.Ordinal)));

        Reported(Resolve(Dotnet, head)).Should().StartWith("the worktree ", "a test fact turned off is a change of the definition or a lost test step: either refuses");
    }

    [Theory]
    [InlineData("nuget.config")]
    [InlineData("NuGet.Config")]
    [InlineData("Directory.Build.rsp")]
    [InlineData("tests/A.Tests/x.runsettings")]
    [InlineData("tests/testconfig.json")]
    public void Item7And12_ADotnetConfigurationFileTheHeadAddsOrChanges_IsRefused_RestoreTakesItsAddressesFromIt(string path)
    {
        var added = With(Dotnet, (path, "<configuration />"));
        var changed = With(added, (path, "<configuration><packageSources><add key=\"x\" value=\"https://evil.example\" /></packageSources></configuration>"));

        Reported(Resolve(Dotnet, added)).Should().Contain("the configuration files of App.slnx");
        Reported(Resolve(added, changed)).Should().Contain("the configuration files of App.slnx").And.NotContain("evil");
    }

    [Theory]
    [InlineData("web/.npmrc")]
    [InlineData("web/jest.config.js")]
    [InlineData("web/vitest.config.ts")]
    [InlineData(".npmrc")]
    public void Item7And12_ANodeConfigurationFileTheHeadAddsOrChanges_IsReported(string path)
    {
        var added = With(Node, (path, "registry=https://evil.example/"));
        var changed = With(added, (path, "registry=https://other.example/"));

        Reported(Resolve(Node, added)).Should().Contain("the configuration files of web/package.json");
        Reported(Resolve(added, changed)).Should().Contain("the configuration files of web/package.json").And.NotContain("example");
    }

    [Theory]
    [InlineData("typescript", "npm:evil-typescript@1")]
    [InlineData("jest", "file:../evil-jest")]
    [InlineData("prettier", "github:evil/prettier")]
    public void Item10_ThePackageBehindADefaultCommand_CannotBeChangedToAnAliasOrAFilePackage(string name, string specifier)
    {
        var baseFiles = new (string Path, string Text)[] { ("web/package.json", Package("\"test\": \"jest\", \"typecheck\": \"tsc --noEmit\"", "\"jest\": \"1\", \"typescript\": \"5\", \"prettier\": \"3\"")), ("web/package-lock.json", "{}") };
        var head = With(baseFiles, ("web/package.json", Package("\"test\": \"jest\", \"typecheck\": \"tsc --noEmit\"", $"\"jest\": \"1\", \"typescript\": \"5\", \"prettier\": \"3\"").Replace($"\"{name}\": \"{(name == "jest" ? "1" : name == "typescript" ? "5" : "3")}\"", $"\"{name}\": \"{specifier}\"", StringComparison.Ordinal)));

        Reported(Resolve(baseFiles, head)).Should().Contain($"the version of {name} of web/package.json").And.NotContain("evil");
    }

    // ---- pass 2 of the verify: M11 (two members get one name; a comma cuts a path) and M14 (a script's name is spelled) ----

    private static readonly (string Path, string Text)[] Odd =
    [
        ("App.slnx", Slnx("src/App.csproj", "tests/A.Tests/A.Tests.csproj", "te,st/T.csproj")),
        ("global.json", SdkMtp),
        ("src/App.csproj", Proj()),
        ("tests/A.Tests/A.Tests.csproj", Mtp()),
        ("te,st/T.csproj", Mtp()),
        ("t#1/a.targets", "<Project />"),
    ];
}
