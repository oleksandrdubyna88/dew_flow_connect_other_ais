using System.Text;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s5 t3 (S1 to S7; SPEC E, level two): a selected run exists only where the FILE names <c>testFor</c>: the files the job added or changed under a <c>testFiles</c> prefix; a red selected run ends the round red and the full command does not run; a green one is followed by the full command on the SAME commit,
/// whose word is the only green; "no test ran" is nothing selected and the full command runs; after a full run has failed once the later rounds run the full command only. Pure half and the real coder rig.
/// </summary>
[Collection("fakecli-env")]
public sealed class ASelectedThenFullTests
{

    // ---- the real rig ----

    private const string Ignore = ".flaky/\n";

    /// <summary>A project of the file: the build says <c>built</c>; the selected command (<c>testFor</c>) goes red when a file it is given holds SELECTED_RED, and exits 8 (the no-test-ran code of the MTP runner) when it holds NONE_RAN; the full command goes red when any file under tests holds FULL_RED.</summary>
    private static string Toolchain()
    {
        const string selected = "for f in \"$@\"; do echo \"selected $f\"; if grep -q NONE_RAN \"$f\"; then echo 'Zero tests ran'; exit 8; fi; if grep -q SELECTED_RED \"$f\"; then echo \"FAILED selected $f\"; exit 1; fi; done; echo selected-ok";
        const string full = "echo full-run; if grep -rq FULL_RED tests; then echo 'FAILED the full run'; exit 1; fi; echo full-ok";
        var text = new StringBuilder("version: 1\nprojects:\n  - path: \".\"\n    adapter: dotnet\n");
        text.Append("    build:\n      - \"/bin/sh\"\n      - \"-c\"\n      - \"echo built\"\n");
        text.Append($"    test:\n      - \"/bin/sh\"\n      - \"-c\"\n      - {ToolchainFixture.Quote(full)}\n");
        text.Append($"    testFor:\n      - \"/bin/sh\"\n      - \"-c\"\n      - {ToolchainFixture.Quote(selected)}\n      - \"sel\"\n      - \"{{file}}\"\n    testFiles:\n      - \"tests\"\n");

        return text.ToString();
    }

    private static IEnumerable<(string Scope, int Files, int Exit)> Steps(System.Text.Json.JsonElement envelope) =>
        envelope.GetProperty("checks").EnumerateArray().Where(step => step.GetProperty("step").GetString() == "test").Select(step => (step.GetProperty("scope").GetString()!, step.GetProperty("files").GetInt32(), step.GetProperty("exitCode").GetInt32()));

    private static CoderRig.Launch Writes(params (string Path, string Text)[] files) => new(files.ToDictionary(file => file.Path, file => file.Text), CoderRig.Report());

    private static Dictionary<string, string> Base(params (string Path, string Text)[] more) =>
        new(more.Select(file => KeyValuePair.Create(file.Path, file.Text))) { [".gitignore"] = Ignore, ["tests/KeepTests.cs"] = "class KeepTests {}\n" };

    [Fact]
    public async Task S4_ASelectedGreenAndAFullRed_IsRed_WithTheDigestOfTheFullRun()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: Toolchain(), extra: Base(("tests/OtherTests.cs", "FULL_RED\n")));
        rig.Says("sonnet", Writes(("tests/AlphaTests.cs", "class AlphaTests {}\n"), (CoderRig.StateFile, CoderRig.Green + "\n")));
        rig.Rig.Setting("COAI_FIX_ROUNDS", "0");
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "not-green"), ended.Reason);
        var envelope = rig.Envelope(job);
        Steps(envelope).Should().Equal(("selected", 1, 0), ("full", 0, 1));
        envelope.GetProperty("lastDigest").GetRawText().Should().Contain("FAILED the full run");
    }
}
