using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s1 t1 (M1, M2, M3, M10): the .NET commands of a detected project, run INSIDE the check unit of E2 exactly as a coder job's steps are — the product's own <see cref="CheckBoundary"/> and <see cref="BoundaryJob"/>, no property changed — on a clone of this
/// repository and on scratch projects (a VSTest project, an MTP project with the runner in <c>global.json</c>, one without). The numbers and the recorded consoles are in <c>v2/epoch-3/e4-adapters-coder-hardening/RESULTS_s1_dotnet.md</c> and
/// <c>src_mcp/tests/fixtures/toolchain</c>.
/// </summary>
/// <remarks>
/// Skipped unless <c>COAI_RECORD_DOTNET</c> names an ABSENT folder on a real disk with a short path. It needs the network (a cold restore), builds this repository once, and takes about 10 minutes. It uses the stand-in home of <see cref="MeasureBed"/>, never the real one,
/// and starts no model.
/// </remarks>
[Collection("fakecli-env")]
public sealed class ADotnetStepsAreMeasuredTests
{
    private const string RecordVariable = "COAI_RECORD_DOTNET";

    private const string Sdk = """{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" } }""";

    private const string SdkWithMtp = """{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" }, "test": { "runner": "Microsoft.Testing.Platform" } }""";

    private const string VsTestProject = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <IsPackable>false</IsPackable>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
            <PackageReference Include="xunit" Version="2.9.3" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
          </ItemGroup>
        </Project>
        """;

    private const string MtpProject = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <UseMicrosoftTestingPlatformRunner>true</UseMicrosoftTestingPlatformRunner>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="xunit.v3" Version="4.0.2" />
          </ItemGroup>
        </Project>
        """;

    private const string BadRestoreProject = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Coai.Scratch.NoSuchPackage.Anywhere" Version="1.2.3" />
          </ItemGroup>
        </Project>
        """;

    // One passing and two failing tests, one of them failing by an assertion and one by an exception: the three lines a digest reader must tell apart.
    private const string Tests = """
        using Xunit;

        namespace Scratch;

        public class SampleTests
        {
            [Fact]
            public void PassesAlways() => Assert.Equal(2, 1 + 1);

            [Fact]
            public void FailsOnTheValue() => Assert.Equal(3, 1 + 1);

            [Fact]
            public void FailsByThrowing() => throw new InvalidOperationException("boom from the scratch test");
        }

        public class OtherTests
        {
            [Fact]
            public void AlsoPasses() => Assert.True(true);
        }
        """;

    private static IReadOnlyDictionary<string, string> Scratch() => new Dictionary<string, string>
    {
        [".gitignore"] = "bin/\nobj/\n",
        ["vstest/global.json"] = Sdk,
        ["vstest/Scratch.Vs.csproj"] = VsTestProject,
        ["vstest/SampleTests.cs"] = Tests,
        ["mtp-global/global.json"] = SdkWithMtp,
        ["mtp-global/Scratch.Mtp.csproj"] = MtpProject,
        ["mtp-global/SampleTests.cs"] = Tests,
        ["mtp-plain/global.json"] = Sdk,
        ["mtp-plain/Scratch.Mtp.csproj"] = MtpProject,
        ["mtp-plain/SampleTests.cs"] = Tests,
        ["badrestore/global.json"] = Sdk,
        ["badrestore/Scratch.Bad.csproj"] = BadRestoreProject,
        ["badrestore/Program.cs"] = "System.Console.WriteLine(\"x\");\n",
    };

    private static string Root => Environment.GetEnvironmentVariable(RecordVariable) ?? string.Empty;

    private static void Note(MeasureBed bed, string title, string text)
    {
        bed.Note($"{title}: {(text.Length == 0 ? "(clean)" : text.Replace('\n', '|'))}");
    }
}
