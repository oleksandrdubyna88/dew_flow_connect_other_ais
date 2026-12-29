using System.Text.Json;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s3 t4: the envelope of a coder job says where its checks came from — the toolchain's source, projects, facts and notes, and what differs between the base and the head — and every step of <c>checks</c> carries its network state and working folder beside the fields of E2.
/// The real coder rig (FakeCli for the model; real git, real units), so the envelope is the one a client reads.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderEnvelopeNamesItsToolchainTests
{

    private const string Library = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup></Project>";

    private static CoderRig.Launch Writes(string text, string file = CoderRig.StateFile) =>
        new(new Dictionary<string, string> { [file] = text + "\n" }, CoderRig.Report());
}
