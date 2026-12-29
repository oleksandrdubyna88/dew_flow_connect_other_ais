using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The REAL codex through the product's own coder road (epoch 3 E3, pass 7 follow-up): the preflight in the real unit with no model call, and two paid calls (turn 0 and one fix turn) on a made-up task in a scratch repository. The flip is NOT made: the table of the
/// scenario is a test table (the one <see cref="CodexRigWorld.Vendors"/> makes), the product's own table keeps the mark off.
/// </summary>
/// <remarks>
/// <para>Runs ONLY when <c>COAI_REAL_CODEX_PHASE</c> is <c>preflight</c> or <c>calls</c> — any other value is a skip, never a pass. The process HOME is a temp folder for the whole test; the person's real home is named by <c>COAI_REAL_CODEX_HOME</c> and is read
/// only by the product's own sign-in copy (the recipe of the codex vendor). The program is <c>COAI_REAL_CODEX_EXE</c>. What the test writes (redacted argv, times, exit codes, rows, the answers of the turn check) goes to the file <c>COAI_REAL_CODEX_RESULTS</c>:
/// never a token, never an environment, never the content of a sign-in file.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheRealCodexCoderRunTests
{
    private static string Model => Environment.GetEnvironmentVariable("COAI_REAL_CODEX_MODEL") is { Length: > 0 } named ? named : "gpt-6.1-terra";

    private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? string.Empty;

    private sealed class Report
    {
        private readonly StringBuilder _text = new();

        public void Line(string text = "") => _text.AppendLine(text);

        public void Flush() => File.AppendAllText(Env("COAI_REAL_CODEX_RESULTS"), _text.ToString());
    }

    private static string TaskYaml() => WorkPlanYaml.Task(new BaTask(
        CoderRig.TaskId,
        "Create the file src/thing.txt holding exactly one line: state: ready",
        "code",
        4,
        [],
        false,
        ["src/thing.txt"],
        [new BaDod("d1", "src/thing.txt exists and holds the line: state: ready"), new BaDod("d2", "no other file of the repository is changed")],
        null));

    /// <summary>The checks: the test step wants a word the task never names, so the first turn ends red and the digest of the failure is what the fix turn works from.</summary>
    private static string Toolchain() => ToolchainFixture.Shell(
        "echo built",
        "if [ -f src/thing.txt ] && grep -q 'state: ready' src/thing.txt && grep -qi kestrel src/thing.txt; then echo tested; else echo 'FAILED thing: src/thing.txt must hold the line state: ready and also the word kestrel'; exit 1; fi");
}
