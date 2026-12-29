using System.Diagnostics;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// This repository's own <c>.coai/toolchain.yaml</c> (epoch 3 E2 s1 t4): the <c>src_mcp</c> build and the MTP test executable — never <c>dotnet test</c>, which has no VSTest host here and aborts. It is the
/// fixture of the whole epic: the one repository a coder job is run on, so its checks must start a real test.
/// </summary>
/// <remarks>
/// The check runner is run on this file in two ways. Always, in <see cref="TheCommittedTestStep_StartsTheRealExecutable_AndItsRunIsGreen"/>: the committed test command with a narrowing filter, in the repository
/// root, on the executable this very run was built into. On request, in <see cref="ARecordedRunOnACleanCheckout"/>: the whole file on a clean clone of HEAD, build and the full suite, which takes minutes and
/// is the recorded run of the task — set <c>COAI_RECORD_CLEAN_CHECKOUT_RUN</c> to a folder for its logs. It is not part of the ordinary run: it would build while the suite that runs it is running.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AThisRepositoryToolchainFileTests
{
    private const string RecordVariable = "COAI_RECORD_CLEAN_CHECKOUT_RUN";

    private static string CommittedText() => File.ReadAllText(Path.Combine(RepoPaths.Root(), ".coai", "toolchain.yaml"));

    private static RepoToolchain Committed()
    {
        var read = ToolchainFile.Read(new WorkFile.Text(CommittedText()));

        return read.Should().BeOfType<ToolchainRead.Configured>($"the committed file must pass the real reader: {(read as ToolchainRead.Refused)?.Sentence}").Subject.Toolchain;
    }

    private const string ProbeFile = "src_mcp/tests/ASelectedRunProbeTests.cs";

    private static string ProbeText(bool fixedProbe) =>
        "using Xunit;\n\nnamespace CoaiMcp.Tests;\n\npublic sealed class ASelectedRunProbeTests\n{\n    [Fact]\n    public void TheProbe() => "
        + (fixedProbe ? "Assert.True(true);" : "Assert.Fail(\"the probe class is red on purpose (E4 s5 t6 d2)\");")
        + "\n}\n";

    private static string Describe(string label, CheckResult result, TimeSpan total, List<string> lines)
    {
        lines.Add($"{label}: {result.State.Wire()} in {total} - {result.Note}");
        var summary = new List<string>();
        foreach (var step in result.Steps)
        {
            lines.Add($"  {step.Project} {step.Step} scope {step.Scope} (files {step.ScopeFiles}): exit {step.ExitCode}, {step.Duration}, nothingSelected {step.NothingSelected}, network {step.Boundary.Network}, argv {string.Join(' ', step.Argv)}, log {step.LogPath}");
            var log = File.ReadAllText(step.LogPath);
            summary.AddRange(log.Split('\n').Where(line => line.Contains("Test run summary", StringComparison.Ordinal) || new[] { "total:", "failed:", "succeeded:", "skipped:", "failed CoaiMcp" }.Any(start => line.TrimStart().StartsWith(start, StringComparison.Ordinal))).Select(line => "    " + line.Trim()));
            lines.AddRange(summary);
            summary.Clear();
        }

        return string.Join('\n', result.Steps.Where(step => step.Step == CheckStep.Test).Select(step => File.ReadAllText(step.LogPath)));
    }
}
