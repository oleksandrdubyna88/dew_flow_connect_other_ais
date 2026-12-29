using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// How one caller kind's facts become its <c>--consultants</c> row — per platform, by an injected host, so the Linux and
/// WSL rows are asserted on a Windows machine too.
/// </summary>
/// <remarks>
/// E4.1 of PLAN_the_consultant_works_on_every_vendor.md; requirements 8, 12 and 13: a claude row's limitation follows
/// what its installed CLI SAID; agy's allow-rule snippet appears on Linux/WSL only, with its warning; a failure is shown
/// as current only when it is later than the last answer (<see cref="ConsultHealth.Current"/>, the one rule).
/// </remarks>
public sealed class ConsultantsReportTests
{
    private static readonly ConsultPreflight Available = new(true, string.Empty);

    /// <summary>What one probed claude-kind row is built from, as the tests vary it.</summary>
    private sealed record Given(ProviderSettings Vendor, ClaudeCapability? Claude, ConsultHealthAnswer? Answer, ConsultHealthFailure? Failure);

    private static Given Facts(
        ProviderSettings vendor,
        ClaudeCapability? claude = null,
        ConsultHealthAnswer? answer = null,
        ConsultHealthFailure? failure = null) => new(vendor, claude, answer, failure);

    private static HealthOnDisk<T> OnDisk<T>(T? value) where T : class =>
        value is null ? new HealthOnDisk<T>.None() : new HealthOnDisk<T>.Found(value);

    private static ConsultantRowReport Row(Given given, HostKind host) =>
        ConsultantsReport.Row(
            new SurveyedConsultant.Probed("claude", Available, given.Vendor, new VendorHealth(true, true, "1.2.15", "own auth", "fine"),
                given.Claude is null ? new CliCapability.NotApplicable() : new CliCapability.Claude(given.Claude)),
            new ConsultantOutcomes(OnDisk(given.Answer), OnDisk(given.Failure), new CheckOnDisk.None()),
            host,
            path => "<home>" + path);

    private static readonly ProviderSettings Agy = new("antigravity") { Runtime = "antigravity" };

    private static readonly ProviderSettings Claude = new("claude") { Runtime = "claude" };

    [Fact]
    public void AClaudeRowsLimitation_FollowsWhatItsHelpSaid()
    {
        var confined = Row(Facts(Claude, ClaudeCapability.WithRestricted), HostKind.Windows);
        var unconfined = Row(Facts(Claude, ClaudeCapability.NoRestricted), HostKind.Windows);
        var unknown = Row(Facts(Claude, ClaudeCapability.Unknown("asked twice: claude --help exited 1")), HostKind.Windows);

        confined.Capability.Should().Be("restricted");
        confined.Limitation!.Standing.Should().Be("confined");
        confined.Limitation.Evidence.Should().Be("measured");
        unconfined.Capability.Should().Be("no-restricted");
        unconfined.Limitation!.Standing.Should().Be("unconfined", "a claude without --restricted is not confined on any platform");
        unknown.Capability.Should().Be("unknown");
        unknown.Limitation!.Standing.Should().Be("unmeasured", "a claude nobody could probe matches no claude row");
    }
}
