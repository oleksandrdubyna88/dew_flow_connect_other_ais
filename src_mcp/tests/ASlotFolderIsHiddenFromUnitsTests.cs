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

    private const string SharedHidden = "InaccessiblePaths=-/var/lib/coai/slots";

    [Fact]
    public void TheSharedSlotFolder_IsHiddenFromEveryUnit_WhateverTheJobNames()
    {
        var job = Job() with { SlotsFolder = string.Empty };
        var program = new CoderProgram("/usr/bin/true", string.Empty, string.Empty);

        BoundaryUnit.Properties(NoHome(), job, CheckNetwork.Private, TimeSpan.FromMinutes(5)).Should().Contain(SharedHidden);
        CoderVendors.Claude.UnitProperties(NoHome(), job, program, TimeSpan.FromMinutes(5)).Should().Contain(SharedHidden);
    }

    [Fact]
    public void AJobWithNoSlotFolderNamed_HasNoSuchProperty_ThePropertyListsAreOtherwiseWhatTheyWere()
    {
        var job = Job() with { SlotsFolder = string.Empty };
        var program = new CoderProgram("/usr/bin/true", string.Empty, string.Empty);

        BoundaryUnit.Properties(NoHome(), job, CheckNetwork.Private, TimeSpan.FromMinutes(5)).Should().NotContain(property => property.Contains("slots", StringComparison.Ordinal) && property != SharedHidden, "no property of the job's own field; the shared folder is a constant of the isolation");
        CoderVendors.Claude.UnitProperties(NoHome(), job, program, TimeSpan.FromMinutes(5)).Should().NotContain(property => property.Contains("slots", StringComparison.Ordinal) && property != SharedHidden);
    }

    [Fact]
    public void ASlotFolderSpelledThroughALink_IsHiddenAtItsRealPath_NotItsSpelling()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a privilege on Windows");
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "the temp folder of a macOS runner is behind a link (/var is /private/var), so the folder the test makes is not at its real path before the link is made");
        using var temp = TempDir.For("coai-slots-hidden-");
        var real = Path.Combine(temp.Path, "real-slots");
        Directory.CreateDirectory(real);
        var link = Path.Combine(temp.Path, "linked-slots");
        Directory.CreateSymbolicLink(link, real);

        var job = Job() with { SlotsFolder = link };

        job.SlotsFolder.Should().Be(real);
        BoundaryUnit.Properties(NoHome(), job, CheckNetwork.Private, TimeSpan.FromMinutes(5)).Should().Contain($"InaccessiblePaths=-{real}").And.NotContain(property => property.Contains("linked-slots", StringComparison.Ordinal));
    }

    [Fact]
    public void ASlotFolderThatCannotBeSpelledIntoTheProperty_IsAProblem_BeforeAnyUnit()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the default slot folder of the test is a Linux path that a Windows full path turns into a drive path with a colon and backslashes, which the rule refuses; the slots and the units are Linux only");
        foreach (var odd in new[] { "/a folder/slots", "/a:b/slots", "/a\\b", "/a\nb" })
        {
            (Job() with { SlotsFolder = odd }).SlotsFolderProblem().Should().Contain("cannot be hidden", odd);
        }

        Job().SlotsFolderProblem().Should().BeEmpty();
        (Job() with { SlotsFolder = string.Empty }).SlotsFolderProblem().Should().BeEmpty("none named: nothing to hide");
    }

    /// <summary>A slot folder the unit WOULD see: inside the job's worktree, which is bound into every unit (the main checkout is an empty tmpfs in a unit since E4, and a folder under the temp folders is out of sight anyway, so either would prove nothing). It holds a lock file and a ledger, as the real one does.</summary>
    private static string SlotsAt(string worktree)
    {
        var folder = Path.Combine(worktree, "slots-under-test");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "slots.lock"), string.Empty);
        File.WriteAllText(Path.Combine(folder, "reservations.json"), "{\"capacityMb\":0,\"entries\":[]}");

        return folder;
    }

    private static string[] Without(IReadOnlyList<string> arguments, string what)
    {
        var at = arguments.ToList().IndexOf(what);
        at.Should().BeGreaterThan(-1, $"the degrade must find '{what}' in the real argument list, or it proves nothing");

        return [.. arguments.Take(at - 1), .. arguments.Skip(at + 1)];
    }

    [Fact]
    public async Task TheSlotFolder_IsHiddenFromACheckUnit_AndTheRowGoesRedWhenTheHidingIsTakenAway()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        var slots = SlotsAt(bed.Worktree);
        var job = bed.Job with { SlotsFolder = slots };
        var hide = $"InaccessiblePaths=-{slots}";

        var healthy = await bed.Boundary().AdmitAsync(job, [CheckNetwork.Private]);
        var admitted = healthy.Should().BeOfType<BoundaryAdmission.Admitted>(healthy.ToString()).Subject;
        admitted.Records[CheckNetwork.Private].Properties.Should().Contain(hide);
        admitted.Records[CheckNetwork.Private].Preflight.Single(row => row.Item == "slots-folder-hidden").Held.Should().BeTrue();

        var broken = await bed.Boundary(arguments => Without(arguments, hide)).AdmitAsync(job, [CheckNetwork.Private]);
        var refused = broken.Should().BeOfType<BoundaryAdmission.Refused>(broken.ToString()).Subject;
        refused.Sentence.Should().Contain("slots-folder-hidden");
        refused.Record.Preflight.Single(row => row.Item == "slots-folder-hidden").Held.Should().BeFalse();
    }

    [Fact]
    public async Task AJobWithOnlyAnOddSlotFolder_IsRefusedBeforeAnyUnitOfTheCheckBoundary()
    {
        NeedAUserManager();
        await using var bed = await BoundaryBed.CreateAsync();
        var launches = bed.Launcher.Requests.Count;

        var admission = await bed.Boundary().AdmitAsync(bed.Job with { SlotsFolder = "/a folder/with a space" }, [CheckNetwork.Private]);

        admission.Should().BeOfType<BoundaryAdmission.Refused>().Which.Sentence.Should().Contain("cannot be hidden");
        bed.Launcher.Requests.Count.Should().Be(launches, "no unit was started");
    }

    [Fact]
    public async Task TheSlotFolder_IsHiddenFromTheCodersUnit_AndTheRowGoesRedWhenTheHidingIsTakenAway()
    {
        NeedAUserManager();
        await using var bed = await CoderBed.CreateAsync();
        var slots = SlotsAt(bed.Worktree);
        var job = bed.Job with { SlotsFolder = slots };
        var hide = $"InaccessiblePaths=-{slots}";
        var request = bed.Fake("write-files", Path.Combine(bed.Worktree, "the-coder-ran.txt"));

        var healthy = await bed.Turns(bed.Boundary()).RunAsync(job, request, "c1");

        healthy.Should().NotBeOfType<CoderTurnOutcome.Refused>(healthy.ToString());
        bed.Launcher.Requests.SelectMany(rq => rq.Arguments).Should().Contain(hide);

        await using var broken = await CoderBed.CreateAsync();
        var brokenSlots = SlotsAt(broken.Worktree);
        var brokenJob = broken.Job with { SlotsFolder = brokenSlots };
        var degraded = await broken.Turns(broken.Boundary(arguments => Without(arguments, $"InaccessiblePaths=-{brokenSlots}"))).RunAsync(brokenJob, broken.Fake("write-files", Path.Combine(broken.Worktree, "the-coder-ran.txt")), "c1");

        var refused = degraded.Should().BeOfType<CoderTurnOutcome.Refused>(degraded.ToString()).Subject;
        refused.Sentence.Should().Contain("slots-folder-hidden");
        refused.Record.Preflight.Single(row => row.Item == "slots-folder-hidden").Held.Should().BeFalse();
    }
}
