using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s7 t3 — the instruction step (SPEC C9). d1: the toolchain file gets ONE optional top-level key, <c>instructions</c>, read at the base commit, with <c>argv</c>, <c>perFile</c> and <c>timeoutSeconds</c>; the schema file and the reader are held equal; coai never reads an instruction
/// file to find a command. d2 to d4 run the step in a real check unit (the second half of this class); d5 is the file of this repository.
/// </summary>
public sealed class ACoderInstructionStepTests
{
    private const string Head = "version: 1\nprojects:\n  - path: src_mcp\n    adapter: dotnet\n";

    private static ToolchainRead Read(string text) => ToolchainFile.Read(new WorkFile.Text(text.ReplaceLineEndings("\n") + "\n"));

    private static RepoToolchain Right(string text) => Read(text).Should().BeOfType<ToolchainRead.Configured>($"the file is right: {text}").Subject.Toolchain;

    private static ToolchainRead.Refused Refused(string text) => Read(text).Should().BeOfType<ToolchainRead.Refused>($"the file is wrong: {text}").Subject;

    [Fact]
    public void D7_TheRecordOfAStep_WritesItsArgvThroughTheRedactor_AndTheStderrTailToo_ButNeverTheExitCodeOrTheSize()
    {
        // V24, the re-review of 2026-11-26 (F0): the failure record keeps the argv and the last lines of standard error, and both go through the redactor before they are written. The argv that is RUN is the real one; the record is not.
        const string InArgv = "ghp_ARGVSENTINEL0123456789abcdefghijklmnop";
        const string InStderr = "ghp_STDERRSENTINEL0123456789abcdefghijklmn";
        var record = new CoderInstructionsRecord(true, ["tool", $"--token={InArgv}", "--keep=plain"], 3, 42, "abc", 7, [$"the step said {InStderr}", "a last line"]);
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            record.Write(json);
            json.WriteEndObject();
        }

        var written = Encoding.UTF8.GetString(stream.ToArray());

        written.Should().NotContain("ARGVSENTINEL").And.NotContain(InArgv, "the sentinel in an argv item is not in the record");
        written.Should().Contain("--keep=plain").And.Contain("\"exitCode\":3").And.Contain("\"bytes\":42", "the exit code, the size and the plain items are");
        written.Should().NotContain("STDERRSENTINEL", "the stderr tail went through the redactor already");
    }
}

[Collection("fakecli-env")]
public sealed class ACoderInstructionStepRunTests
{
    private const string Canary = "instruction-canary-line";

    private static string InstructionsBlock(string script, string tail = "", string shell = "/bin/sh") =>
        $"instructions:\n  argv:\n    - \"{shell}\"\n    - \"-c\"\n    - {ToolchainFixture.Quote(script)}\n{tail}";

    /// <summary>The fixture toolchain of the coder tests, with this instruction step.</summary>
    private static string With(string script, string tail = "", string shell = "/bin/sh") => CoderRig.DefaultToolchain() + InstructionsBlock(script, tail, shell);

    private static CoderRig.Launch Green() => new(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report());

    private static JsonElement Step(JsonElement envelope) => envelope.GetProperty("instructions");

    private static string Sha(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string Kept(CoderRig rig, RoleJobRecord job) => File.ReadAllText(Path.Combine(rig.World.Store.FolderOf(job.JobId)!.Location, "instructions", "stdout.txt"));

    private static string Probe(string file, int port) =>
        $"if cat {file} >/dev/null 2>&1; then echo signin=readable; else echo signin=hidden; fi; if (exec 3<>/dev/tcp/127.0.0.1/{port}) 2>/dev/null; then echo net=reachable; else echo net=unreachable; fi";

    [Fact]
    public async Task D2_OnARealUnit_AStepCannotReadAStandInSignInFile_NorReachAListenerOnTheHostLoopback_AndAControlSeesBoth()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        await using var rig = await CoderRig.CreateAsync(toolchainOf: home => With(Probe(Path.Combine(home, ".claude", ".credentials.json"), port), shell: "/bin/bash"));
        rig.Says("sonnet", Green());
        var job = rig.NewJob();
        var control = await new ProcessLauncher().RunAsync(new ProcessRequest("/bin/bash", ["-c", Probe(Path.Combine(rig.Host.RealHome, ".claude", ".credentials.json"), port)], rig.Repo), TestContext.Current.CancellationToken);

        var (_, ended) = await rig.RunAsync(job);

        control.StdOut.Should().Be("signin=readable\nnet=reachable\n", "outside the unit the same step sees the file and the listener, so what the unit shows is the unit's doing");
        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        Kept(rig, job).Should().Be("signin=hidden\nnet=unreachable\n");
    }

    // ---------- d3: a step that cannot run refuses the job, before any model ----------

    private static async Task<(CoderRig Rig, RoleJobRecord Job, RoleJobRecord Ended)> FailsAsync(string toolchain, Action<CoderRig>? prepare = null)
    {
        var rig = await CoderRig.CreateAsync(toolchain: toolchain);
        prepare?.Invoke(rig);
        rig.Says("sonnet", Green());
        var job = rig.NewJob();
        var (_, ended) = await rig.RunAsync(job);

        return (rig, job, ended);
    }
}
