using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E5 s2 t3, the security verify (E5-M3): the host-level slot folder is hidden from every unit of the family by its real path, as the key folder is. A unit runs with the person's uid and groups; a read-only mount stops a write but not a <c>flock</c>, so a unit that could see
/// <c>/var/lib/coai/slots</c> (a folder not under a tree <c>ProtectHome</c> hides) could hold <c>slots.lock</c> and stop every start of every user for the life of the unit. The property lists are compared here; the effect is read off real units by the preflight row
/// <c>slots-folder-hidden</c> (skipped, with the reason, where there is no user manager), and the row is proved able to say no by taking the property away.
/// </summary>
public sealed class ASlotFolderIsHiddenFromUnitsTests
{
    private const string Slots = "/var/lib/coai/slots";

    private static readonly string Hide = $"InaccessiblePaths=-{Slots}";

    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    private static BoundaryHost NoHome() => BoundaryHost.Current() with { RealHome = string.Empty, NuGetPackages = string.Empty, Path = string.Empty, ResolverFile = string.Empty };

    private static BoundaryJob Job() =>
        new("j1", new CoderTree("/w/coai-coder-j1", "/w/main", "gitdir: /w/main/.git/worktrees/j1\n"), "/w/job", NetworkChoice.None("t"), NetworkChoice.None("t"), 2000) { SlotsFolder = Slots };

    [Fact]
    public void EveryUnitOfTheFamily_HidesTheSlotFolder_AtItsRealPath()
    {
        var job = Job();
        var program = new CoderProgram("/usr/bin/true", string.Empty, string.Empty);
        var five = TimeSpan.FromMinutes(5);

        BoundaryUnit.Properties(NoHome(), job, CheckNetwork.Private, five).Should().Contain(Hide, "the check unit");
        CoderVendors.Claude.UnitProperties(NoHome() with { BindSignIn = true }, job, program, five).Should().Contain(Hide, "claude's coder unit, with the person's own sign-in bound");
        CoderVendors.Claude.UnitProperties(NoHome() with { BindSignIn = false }, job, program, five).Should().Contain(Hide, "claude's coder unit, keyed");
        CodexCoderVendor.Instance.UnitProperties(NoHome(), job, program, five).Should().Contain(Hide, "codex's coder unit");
        AgyCoderBed.Vendor().UnitProperties(NoHome(), job, program, five).Should().Contain(Hide, "agy's coder unit");
        SignInRefresh.Properties(NoHome(), job, job.RefreshFolder, program).Should().Contain(Hide, "the sign-in refresh unit");
    }

    private static string[] Without(IReadOnlyList<string> arguments, string what)
    {
        var at = arguments.ToList().IndexOf(what);
        at.Should().BeGreaterThan(-1, $"the degrade must find '{what}' in the real argument list, or it proves nothing");

        return [.. arguments.Take(at - 1), .. arguments.Skip(at + 1)];
    }
}
