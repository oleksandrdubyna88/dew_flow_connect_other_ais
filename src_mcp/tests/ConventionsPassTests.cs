using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Context;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The conventions pass: what it judges, and where it lives.
/// </summary>
/// <remarks>
/// <para>Three reviewers already cover architecture, security and performance, each with its own
/// taste. The one thing none of them was doing is holding the change to the standard the project
/// WROTE DOWN — and that is the standard its human authors are held to, so the two halves were
/// being judged differently by construction.</para>
/// <para><b>It is a ROLE since 2026-09-08, not a prompt the other code roles can be given.</b> As a
/// prompt it had no budget: it borrowed somebody's round — first every code role's round 1, then
/// Architecture's alone — so giving it a round took one away from architecture or security, and its
/// findings counted against that role's threshold. It behaved like a role, and now it is one.</para>
/// <para>Its twin on the panel side is <c>panelServerPromptAgreement.test.ts</c>. Two suites for one
/// rule, because the rule is that two programs agree and neither can check that alone.</para>
/// </remarks>
public sealed class ConventionsPassTests
{

    [Fact]
    public void AnUnknownChoice_FallsBackRatherThanLeavingTheRoundWithNothing()
    {
        RoleCatalog.Builtin.ForRound(RoleCatalog.SecurityRole, 1, ["a-prompt-that-was-renamed"])
            .Id.Should().Be(RoleCatalog.Builtin.For(RoleCatalog.SecurityRole).First(p => p.Universal).Id);
    }
}
