using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s5 t1, d1 and d2 (V6; the owner's decision of 2026-11-26, which replaces id CX-P1 of the judgement): what the installed codex must say before it is given the coder's write launch — <c>exec --help</c> and <c>exec resume --help</c> each DECLARE every flag of the argv, as an option and never
/// as a word in prose. The RELEASE is a record, never a condition: a release one patch above the measured one, one patch below it and one the CLI does not name are each launched, and no sentence of the product asks for a new measure or a new judgement.
/// </summary>
/// <remarks>
/// The fixtures are the REAL help texts of codex-cli 0.164.0 on the measuring machine (<c>fixtures/codex/exec-help-0.164.0-wsl.txt</c>, <c>exec-resume-help-0.164.0-wsl.txt</c>, captured 2026-11-26 with a scratch home — a release that is NOT the measured 0.171.0, which is the point); the broken variants are that
/// text with one option taken out, so each refusal is tested against a help that is otherwise acceptable.
/// </remarks>
public sealed class ACodexWriteCapabilityTests
{
    private const string Measured = "0.171.0";

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "codex", name));

    private static string ExecHelp() => Fixture("exec-help-0.164.0-wsl.txt");

    private static string ResumeHelp() => Fixture("exec-resume-help-0.164.0-wsl.txt");

    /// <summary>The help without the option block that starts at <paramref name="flag"/>: its line and the wrapped lines under it.</summary>
    private static string WithoutOption(string help, string flag)
    {
        var kept = new List<string>();
        var inside = false;
        foreach (var line in help.Split('\n'))
        {
            inside = (line.TrimStart().StartsWith(flag, StringComparison.Ordinal) || line.TrimStart().StartsWith("-", StringComparison.Ordinal) && line.Contains($", {flag}", StringComparison.Ordinal)) && line.StartsWith("  ", StringComparison.Ordinal)
                || (inside && line.StartsWith("          ", StringComparison.Ordinal));
            if (!inside)
            {
                kept.Add(line);
            }
        }

        return string.Join('\n', kept);
    }

    private static CodexWriteCapability.Refused Refusal(string version, string exec, string resume) =>
        CodexWriteCapability.Judge(version, exec, resume).Should().BeOfType<CodexWriteCapability.Refused>().Subject;

    [Theory]
    [InlineData("codex-cli 0.171.0", "0.171.0")]
    [InlineData("codex-cli 0.171.1", "0.171.1")]
    [InlineData("codex-cli 0.170.9", "0.170.9")]
    [InlineData("codex-cli 0.110.0", "0.110.0")]
    [InlineData("codex-cli 1.0.0", "1.0.0")]
    [InlineData("codex-cli 0.172.0-alpha.3", "0.172.0")]
    public void AnOlderOneNewerAndTheMeasuredRelease_AreEachReady_AndNamedAsPrinted(string printed, string named)
    {
        CodexWriteCapability.Judge(printed + "\n", ExecHelp(), ResumeHelp()).Should().Be(new CodexWriteCapability.Ready(named));
    }

    // ---------- d3: the margin CX-R1, with an injected clock ----------

    private static string Jwt(DateTime expires) =>
        $"{B64("{\"alg\":\"none\"}")}.{B64($"{{\"exp\":{new DateTimeOffset(expires).ToUnixTimeSeconds()}}}")}.{B64("signature-made-up")}";

    private static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
