using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the installed claude must say before it is given the coder's write launch (epoch 3 E2 s2 t3, d3): a <c>--help</c> that declares <c>--restricted</c>, <c>--permission-prompts</c> and
/// <c>acceptEdits</c> as a permission mode — each one read as an OPTION, never as a word in prose. The RELEASE is a record, never a condition (owner decision of
/// 2026-11-26): an older, a newer or an unreadable release is ready, and is named as it was printed (or <c>unknown</c>).
/// </summary>
/// <remarks>
/// The fixture is the REAL help text of claude 2.1.330 on the measuring machine (<c>fixtures/claude/help-2.1.330-wsl.txt</c>, captured 2026-11-23);
/// the broken variants are that text with one thing taken out, so each refusal is tested against a help that is otherwise acceptable (a fixture the
/// code rejects for another reason proves nothing).
/// </remarks>
public sealed class ClaudeWriteCapabilityTests
{
    private const string Version = "2.1.330 (Claude Code)\n";

    private static string Help(string name = "help-2.1.330-wsl.txt") =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "claude", name));

    /// <summary>The help without the option block that starts at <paramref name="flag"/>: its line and the wrapped lines under it.</summary>
    private static string WithoutOption(string help, string flag)
    {
        var kept = new List<string>();
        var inside = false;
        foreach (var line in help.Split('\n'))
        {
            inside = line.StartsWith($"  {flag}", StringComparison.Ordinal) || (inside && line.StartsWith("    ", StringComparison.Ordinal));
            if (!inside)
            {
                kept.Add(line);
            }
        }

        return string.Join('\n', kept);
    }

    private static ClaudeWriteCapability.Refused Refusal(string version, string help) =>
        ClaudeWriteCapability.Judge(version, help).Should().BeOfType<ClaudeWriteCapability.Refused>().Subject;

    [Fact]
    public void AHelpWithoutRestricted_IsRefused_ByName()
    {
        var refused = Refusal(Version, WithoutOption(Help(), "--restricted"));

        refused.Said.Should().Contain("--restricted").And.NotContain("--permission-prompts");
        refused.Cure.Should().Contain("update claude");
    }
}
