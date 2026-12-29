using CoaiMcp.Tests;
using Xunit;
using FluentAssertions;
using CoaiBench.Running;

namespace CoaiBench.Tests;

/// <summary>
/// A run starts from a clean session, or it measures the previous campaign.
/// </summary>
/// <remarks>
/// It cost a whole run to learn: a campaign wrote into a directory an earlier one had used, `open`
/// handed back the old session with its stored configuration, and every round came out on the
/// DEFAULT rounds and thresholds while the operator's settings said otherwise. The numbers looked
/// like a product problem and were a bench problem.
/// </remarks>
public sealed class SessionsTests : IDisposable
{
    private readonly TempDir _dir = TempDir.For("coai-sessions-reset-");

    public void Dispose() => _dir.Dispose();

    private string Write(string name, string repoPath, string branch)
    {
        var sessions = Path.Combine(_dir, "sessions");
        Directory.CreateDirectory(sessions);
        var file = Path.Combine(sessions, name);
        File.WriteAllText(file, $$"""
            { "state": { "repoPath": "{{repoPath.Replace("\\", "\\\\")}}", "branch": "{{branch}}" },
              "rounds": [], "pending": [] }
            """);

        return file;
    }

    [Fact]
    public void AnotherBranchIsLeftAlone()
    {
        var mine = Write("session-aaa.json", "D:/repo", "abc123");
        var theirs = Write("session-bbb.json", "D:/repo", "feat/somebody-else");

        Sessions.Reset(_dir, "D:/repo", "abc123");

        File.Exists(mine).Should().BeFalse();
        File.Exists(theirs).Should().BeTrue("the real data directory is shared with the person's own work");
    }
}
