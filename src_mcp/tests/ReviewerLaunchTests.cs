using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What ONE launch produced, before anyone reads it as findings.
/// </summary>
/// <remarks>
/// <para>The seam exists because a second binary needs the first half of a reviewer run and not the
/// second: the planned Team server launches the same vendor CLIs through the same adapters and hands
/// the vendor's RAW answer back over HTTP, while parsing, the repair launch and de-duplication stay
/// on the client that asked for the review.</para>
/// <para>So <c>Terminal == null</c> means exactly one thing — the process ran and exited zero. It is
/// NOT a promise that there is an answer to read: an adapter whose output file never appeared says
/// so with a null <c>Answer</c>, and deciding what that means is the caller's job, which is the
/// whole point of the split.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ReviewerLaunchTests : IDisposable
{
    /// <summary>Every temporary directory this class made, gone when it ends.</summary>
    public void Dispose()
    {
        _dir.Dispose();
    }
    private readonly ReviewerExecutor _executor = new(new ProcessLauncher());
    private readonly TempDir _dir = TempDir.For("coai-launch-");

    [Fact]
    public async Task AnExecutableThatIsNotThere_IsNotStarted_AndNamesIt()
    {
        var missing = new ReviewerInvocation(
            "codex",
            RoleCatalog.ArchitectureRole,
            new ProcessRequest(Path.Combine(_dir, "no-such-cli.exe"), ["--version"], _dir));

        var launch = await _executor.LaunchAsync(missing, TestContext.Current.CancellationToken);

        launch.Terminal.Should().BeOfType<ReviewerOutcome.NotStarted>()
            .Which.Reason.Should().Contain("no-such-cli");
    }
}
