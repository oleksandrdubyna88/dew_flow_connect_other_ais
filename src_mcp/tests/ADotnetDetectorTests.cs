using System.Net;
using System.Net.Sockets;
using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s2 t3: the .NET detector, pure, from the manifests of a commit. Units from solution files and unreferenced project files, the ProjectReference graph, the test projects and their runner as story s1 measured them; what is ambiguous is refused with the cure.
/// </summary>
public sealed class ADotnetDetectorTests
{
    private const string Sdk = "{ \"sdk\": { \"version\": \"10.0.100\" } }";

    private const string SdkMtp = "{ \"sdk\": { \"version\": \"10.0.100\" }, \"test\": { \"runner\": \"Microsoft.Testing.Platform\" } }";

    private static string Project(string body = "", string references = "", string packages = "") =>
        $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework>{body}</PropertyGroup><ItemGroup>{references}{packages}</ItemGroup></Project>";

    private static string Ref(string include) => $"<ProjectReference Include=\"{include}\" />";

    private static string Pkg(string name) => $"<PackageReference Include=\"{name}\" Version=\"1.0.0\" />";

    private static readonly string Mtp = Project("<OutputType>Exe</OutputType><UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>", packages: Pkg("xunit.v3"));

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

    private static IReadOnlyList<DetectedProject> Detected(Detection detection) => detection.Should().BeOfType<Detection.Detected>(detection.ToString()).Subject.Projects;

    private static string Refused(Detection detection) => detection.Should().BeOfType<Detection.Refused>(detection.ToString()).Subject.Sentence;

    private static Detection Detect(params (string Path, string Text)[] files) => DotnetDetector.Detect(Set(files), ToolchainDefaults.Current);

    // ---- d2: the XML is untrusted ----

    [Fact]
    public async Task AnExternalEntity_ReadsNoFileAndAsksForNoAddress()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var hostile = $"<?xml version=\"1.0\"?><!DOCTYPE Project [ <!ENTITY pwn SYSTEM \"http://127.0.0.1:{port}/xxe\"> <!ENTITY file SYSTEM \"file:///etc/hostname\"> ]><Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><Description>&pwn;&file;</Description></PropertyGroup></Project>";

        var sentence = Refused(Detect(("src/Evil.csproj", hostile)));
        await Task.Delay(300);

        sentence.Should().Contain("src/Evil.csproj").And.Contain("DOCTYPE").And.Contain(".coai/toolchain.yaml");
        listener.Pending().Should().BeFalse("no connection may be made for an external entity of a manifest");
    }

    [Fact]
    public void ATestSdkReferenceUnderACondition_StillMakesAProjectATestProject_TheTestStepIsPlannedConservatively()
    {
        var conditioned = Project(references: string.Empty, packages: "<ItemGroup Condition=\"'$(TargetFramework)' == 'net10.0'\"><PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"1\" /></ItemGroup>");

        var unit = Detected(Detect(("App.slnx", "x"), ("t/T.csproj", conditioned))).Single();

        unit.TestsNone.Should().BeFalse("a test marker under a condition is still a test marker: dropping it would leave the project with no test step");
        unit.Steps.Select(step => step.Name).Should().Contain("test");
        unit.TestPaths.Should().Equal("t/T.csproj");
    }
}
