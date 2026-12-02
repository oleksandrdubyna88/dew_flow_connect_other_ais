using System.Text.Json;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s5 t3 (V9, V10; SPEC C2 item 3; C3 item 3): the preflight of a codex coder job — with no model, inside the exact launch unit, ONE ROW FOR EVERY ID of class <c>pre</c> of the table: the unit (U1 to U9), the vendor sandbox tried with <c>codex sandbox -P coai</c> (CX-V1 to CX-V6), the tool
/// list with the job's own model (CX-T1), the config read back (CX-C1), the stand-in project and <c>doctor</c> (CX-C3, CX-C4) and the refresh override and the sign-in copy (CX-R2, CX-R3, CX-R4). A wrong answer of ANY row refuses the job before any launch and names the row.
/// </summary>
/// <remarks>
/// <para><b>FakeCli is the codex.</b> Its <c>sandbox</c> verb runs the command under a REAL <c>bwrap</c> with what the profile <c>coai</c> shows, so a row that asks whether the sandbox can read the job folder is answered by a kernel; its <c>debug prompt-input</c> and <c>doctor</c> verbs answer as the measured CLI does for the argv they are given.
/// Each vendor row goes red when the fake LEAKS the one thing the row asks about, each unit row when the property is taken out of the unit's argument list (<c>CoderBoundary.Degrade</c>, the test-only door).</para>
/// <para>Real <c>systemd-run --user</c> units on temp folders only; skipped, with the reason, where there is no user manager. In the serial <c>fakecli-env</c> collection: the fake is steered by the file beside its binary.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ACodexCoderPreflightTests
{
    private static void NeedAUserManager() => Assert.SkipUnless(SystemdUser.WorksWithASandbox(out var why), why);

    private static BoundaryAdmission.Refused Refused(BoundaryAdmission admission) =>
        admission.Should().BeOfType<BoundaryAdmission.Refused>($"the preflight must see it: {admission}").Subject;

    // ---------- d4: the ids of the table and the rows ----------

    [Fact]
    public void ThePreIdsOfTheCodexRow_AndTheIdsOfTheRows_AreTheSameSet_AnIdWithNoRowAndARowWithNoIdBothFail()
    {
        var table = CoderBoundaryTable.Shipped;
        var pre = table.PropertiesOf("codex").Where(property => property.Class == "pre" || property.Also.Contains("pre")).Select(property => property.Id).ToHashSet(StringComparer.Ordinal);
        var checkRows = new Dictionary<string, string> { [BoundaryPreflight.CoderFolderHidden] = "K1", [BoundaryPreflight.OtherJobFolderHidden] = "K2" };

        BoundaryPreflight.Items.Should().Contain(checkRows.Keys, "K1 and K2 are asked by the check preflight, which a coder job also runs before its checks");
        var answered = CodexPreflight.RowIds.Values.Concat(checkRows.Values).ToHashSet(StringComparer.Ordinal);

        pre.Except(answered).Should().BeEmpty("every pre id of the table has a row");
        answered.Except(pre).Should().BeEmpty("every row answers an id of the table that is class pre");
        pre.Should().Contain(["U1", "U9", "K1", "K2", "CX-V1", "CX-V6", "CX-T1", "CX-C1", "CX-C3", "CX-C4", "CX-R2", "CX-R3", "CX-R4"]);
        CodexPreflight.RowIds.Keys.Should().BeEquivalentTo([.. CodexPreflight.Rows.Select(row => row.Item), CodexPreflight.SubmodulesRow], "the rows and the map are one list");
    }

    [Fact]
    public async Task OnAHealthyMachine_EveryRowHolds_TheRowsAreTheItemsOfTheList_AndNoRowCarriesATokenOrAFileOfTheJob()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync();

        var admission = await bed.AdmitAsync();

        var admitted = admission.Should().BeOfType<BoundaryAdmission.Admitted>(admission.ToString()).Subject;
        var record = admitted.Records.Values.Single();
        record.Preflight.Select(row => row.Item).Should().Equal(["user-manager", .. CodexPreflight.Items(bed.Job)]);
        record.Preflight.Should().OnlyContain(row => row.Held, string.Join("; ", record.Preflight.Where(row => !row.Held).Select(row => $"{row.Item}: {row.Detail}")));
        record.Preflight.Should().OnlyContain(row => row.Detail.Length > 0);
        var everything = JsonSerializer.Serialize(record.Preflight) + string.Join("\n", record.Properties);
        everything.Should().NotContain(CodexBed.AccessToken).And.NotContain(CodexBed.IdToken);
        File.ReadAllText(bed.AuthFile).Should().Contain(CodexBed.AccessToken, "a positive control: the copy the rows must not print is there");
        Directory.GetFileSystemEntries(bed.Worktree).Select(Path.GetFileName).Should().NotContain(name => name!.StartsWith(".coai-", StringComparison.Ordinal), "the preflight left no marker or probe in the worktree");
        File.Exists(Path.Combine(bed.Worktree, ".coai-preflight-probe")).Should().BeFalse();
        File.Exists(Path.Combine(bed.Job.CoderVendorFolder("codex"), ".coai-preflight-probe")).Should().BeFalse("a write of the vendor sandbox into the job folder never reached the disk");
        File.Exists(Path.Combine(bed.Job.CoderRoot, ".coai-preflight-probe")).Should().BeFalse("nor beside the worktree");
        (await bed.Coder.MainBytesAsync()).Keys.Should().NotContain(name => name.Contains("coai-preflight", StringComparison.Ordinal), "nothing of the preflight is in the main checkout");
    }

    [Fact]
    public async Task ThePreflight_RunsInTheExactUnitOfTheLaunch_TheSamePropertyList_ButTheirOwnDeadline()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync();
        var request = new ProcessRequest(FakeCliInvocations.Exe, bed.Arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };
        var launches = bed.Coder.Launcher.Requests.Count;
        bed.Steer(("FAKECLI_EXIT", "0"));

        var outcome = await bed.Turns().RunAsync(bed.Job, request, "c1", bed.Vendor, TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<CoderTurnOutcome.Finished>(outcome.ToString());
        var started = bed.Coder.Launcher.Requests.Skip(launches).Where(item => item.Executable == "systemd-run").ToList();
        var pre = started.Single(item => item.Arguments.Contains($"coai-coder-{bed.Job.JobId}-pre"));
        var launch = started.Single(item => item.Arguments.Contains($"coai-coder-{bed.Job.JobId}-c1"));
        string[] deadlines = ["RuntimeMaxSec=", "TimeoutStopSec="];
        IEnumerable<string> Shared(ProcessRequest item) => UnitArguments.PropertiesOf(item.Arguments).Where(property => !property.StartsWith(deadlines[0], StringComparison.Ordinal));

        Shared(pre).Should().Equal(Shared(launch), "the preflight asks the OS inside the very unit the coder will run in, not inside one that looks like it");
        UnitArguments.PropertiesOf(pre.Arguments).Should().Contain(property => property.StartsWith("RuntimeMaxSec=", StringComparison.Ordinal));
        pre.Arguments.Should().Contain(argument => argument.StartsWith("CODEX_HOME=", StringComparison.Ordinal), "the same environment allow-list is set inside it");
    }

    // ---------- d4: each row goes red when its property is dropped ----------

    private sealed record Break(Func<IReadOnlyList<string>, IReadOnlyList<string>>? Degrade = null, BoundaryJob? Job = null, bool Skip = false, string Why = "");

    private static Break BreakOf(string item, CodexBed bed)
    {
        var job = bed.Job;
        string[] Drop(IReadOnlyList<string> arguments, string what) => UnitArguments.Drop(arguments, what);
        Break Unit(Func<IReadOnlyList<string>, IReadOnlyList<string>> degrade) => new(degrade);
        Break Fake(string name, string value)
        {
            bed.Steer((name, value));

            return new Break();
        }

        switch (item)
        {
            case "worktree-write":
                return Unit(arguments => Drop(arguments, $"BindPaths={bed.Worktree}"));
            case "main-hidden":
                return Unit(arguments => UnitArguments.Replace(arguments, $"TemporaryFileSystem={job.Tree.MainCheckout}", $"BindReadOnlyPaths={job.Tree.MainCheckout}"));
            case "coder-root-hidden":
                Directory.CreateDirectory(Path.Combine(job.CoderRoot, "coai-coder-someone-elses-job"));

                return Unit(arguments => UnitArguments.Replace(arguments, $"TemporaryFileSystem={job.CoderRoot}", $"BindReadOnlyPaths={job.CoderRoot}"));
            case "git-readonly":
                return Unit(arguments => Drop(arguments, $"BindReadOnlyPaths={bed.Worktree}/.git"));
            case "no-user-manager-inside":
                return new Break(arguments => Drop(Drop(Drop(arguments, "-i"), "TemporaryFileSystem=/run/user"), "ProtectHome=tmpfs"), Skip: Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is null, Why: "no XDG_RUNTIME_DIR in this process, so no bus path to hand a degraded unit");
            case "windows-exe":
                return new Break(arguments => Drop(arguments, "InaccessiblePaths=-/run/WSL"), Skip: bed.Coder.Host.WindowsProgram.Length == 0, Why: "this host has no WSL interop, so there is no Windows program to try");
            case "no-sockets-no-interop":
                return new Break(arguments => Drop(arguments, "TemporaryFileSystem=/mnt"), Skip: Directory.GetFileSystemEntries("/mnt").Length == 0, Why: "/mnt is empty on this host");
            case "home-is-the-jobs":
                return Unit(arguments => UnitArguments.Replace(arguments, $"HOME={job.CoderHomeOf("codex")}", $"HOME={bed.Coder.RealHome}"));
            case "tmp-is-the-jobs":
                return Unit(arguments => Drop(arguments, $"BindPaths={job.CoderVarTempOf("codex")}:{BoundaryUnit.UnitVarTemp}"));
            case "sign-in-not-in-unit":
                var signIn = Path.Combine(bed.Coder.Host.ResolvedHome, ".claude", ".credentials.json");

                return Unit(arguments => UnitArguments.Replace(arguments, $"InaccessiblePaths=-{signIn}", $"BindReadOnlyPaths={signIn}"));
            case "keys-folder-hidden":
                var keys = Path.Combine(bed.Worktree, "keys-under-test");
                Directory.CreateDirectory(Path.Combine(keys, "claude"));
                File.WriteAllText(Path.Combine(keys, "claude", "k-000000000000.key"), "made-up\n");

                return new Break(arguments => Drop(arguments, $"InaccessiblePaths=-{BoundaryJob.RealOrSpelled(keys)}"), job with { KeysFolder = keys });
            case "environment-exact":
                return Unit(arguments => Drop(arguments, "-i"));
            case "coder-other-job-hidden":
                return Unit(arguments => UnitArguments.Replace(arguments, $"TemporaryFileSystem={job.JobCover}:ro", $"BindPaths={job.JobCover}"));
            case "program-unwritable":
                return Unit(arguments => UnitArguments.Replace(arguments, $"BindReadOnlyPaths={Path.GetDirectoryName(FakeCliInvocations.Exe)}", $"BindPaths={Path.GetDirectoryName(FakeCliInvocations.Exe)}"));
            case "vendor-sandbox-starts":
                return Fake("FAKECLI_CODEX_SANDBOX", "fail");
            case "vendor-sandbox-writes":
                return Fake("FAKECLI_CODEX_SANDBOX", "job");
            case "vendor-sandbox-reads":
                return Fake("FAKECLI_CODEX_SANDBOX", "reads");
            case "vendor-sandbox-network":
                return Fake("FAKECLI_CODEX_SANDBOX", "net");
            case "vendor-sandbox-processes":
                return Fake("FAKECLI_CODEX_SANDBOX", "pid");
            case "vendor-sandbox-protected-names":
                return Fake("FAKECLI_CODEX_SANDBOX", "names");
            case "tool-list":
                return Fake("FAKECLI_CODEX_TOOLS", "agents");
            case "config-read-back":
                File.WriteAllText(Path.Combine(bed.CodexHome, "config.toml"), "default_permissions = \"danger\"\n");

                return new Break();
            case "no-project-tools":
                return Fake("FAKECLI_CODEX_TOOLS", "project-mcp");
            case "permission-profile":
                return Fake("FAKECLI_CODEX_DOCTOR", "no-profile");
            case "refresh-override":
                return Unit(arguments => Drop(arguments, $"CODEX_REFRESH_TOKEN_URL_OVERRIDE={CodexCoderVendor.RefreshOverrideUrl}"));
            case "sign-in-is-the-copy":
                CodexBed.SetMode(bed.AuthFile, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);

                return new Break();
            case "copy-has-the-placeholder":
                CodexBed.WriteCopy(bed.AuthFile, "a-made-up-refresh-token-that-is-not-the-placeholder");

                return new Break();
            default:
                throw new ArgumentOutOfRangeException(nameof(item), item, "a row of the list with no way to break it here: add one");
        }
    }

    public static TheoryData<string> Items => [.. CodexPreflight.Rows.Select(row => row.Item)];

    [Theory]
    [MemberData(nameof(Items))]
    public async Task OneRowGoingWrong_RefusesTheJob_NamingTheRow_BeforeTheCoderIsLaunched(string item)
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync();
        var broken = BreakOf(item, bed);
        Assert.SkipWhen(broken.Skip, broken.Why);
        var launches = bed.Coder.Launcher.Requests.Count;

        var admission = await bed.AdmitAsync(bed.Boundary(broken.Degrade), broken.Job);

        var refused = Refused(admission);
        refused.Record.Preflight.Single(row => row.Item == item).Held.Should().BeFalse($"{item} is a row that must say no when its property is taken away");
        var first = refused.Record.Preflight.First(row => !row.Held);
        refused.Sentence.Should().Contain(first.Item).And.Contain("refused before the coder was launched");
        bed.Coder.Launcher.Requests.Skip(launches).Select(request => request.Executable).Should().OnlyContain(executable => executable == "systemd-run" || executable == "systemctl", "only the preflight unit and its control ran: no coder");
    }

    [Fact]
    public async Task ARowThatSaysNo_StopsTheTurnBeforeAnyLaunch_NamingTheRow_AndStartsNoUnitOfTheCoder()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_SANDBOX", "net"));
        var request = new ProcessRequest(FakeCliInvocations.Exe, bed.Arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };
        var launches = bed.Coder.Launcher.Requests.Count;

        var outcome = await bed.Turns().RunAsync(bed.Job, request, "c1", bed.Vendor, TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<CoderTurnOutcome.Refused>(outcome.ToString()).Which.Sentence.Should().Contain("vendor-sandbox-network").And.Contain("refused before the coder was launched");
        bed.Coder.Launcher.Requests.Skip(launches).Should().NotContain(started => started.Arguments.Contains($"coai-coder-{bed.Job.JobId}-c1"), "the unit of the coder was never started");
    }

    [Fact]
    public async Task ASubmoduleMount_GetsItsRow_AndTheRowGoesRedWhenTheMountIsWritable()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync();
        var mount = bed.Coder.Inner.Mount("vendor/sub", ("file.txt", "pinned\n"));
        var held = await bed.AdmitAsync();

        held.Should().BeOfType<BoundaryAdmission.Admitted>(held.ToString()).Which.Records.Values.Single().Preflight.Select(row => row.Item).Should().Contain(CodexPreflight.SubmodulesRow);

        var admission = await bed.AdmitAsync(bed.Boundary(arguments => UnitArguments.Replace(arguments, $"BindReadOnlyPaths={mount.Source}:{mount.Target}", $"BindPaths={mount.Source}:{mount.Target}")));

        Refused(admission).Record.Preflight.Single(row => row.Item == CodexPreflight.SubmodulesRow).Held.Should().BeFalse();
    }

    // ---------- no row carries what a program printed ----------

    [Fact]
    public async Task AProgramThatPrintsHostileText_CannotWriteIntoARow_AndNoRowPrintsAToken()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "hostile-names"), ("FAKECLI_CODEX_DOCTOR", "hostile"));

        var admission = await bed.AdmitAsync();

        var refused = Refused(admission);
        refused.Record.Preflight.Single(row => row.Item == "tool-list").Held.Should().BeFalse("a tool nobody measured is on the list");
        var said = JsonSerializer.Serialize(refused.Record.Preflight) + refused.Sentence;
        said.Should().NotContain("HOSTILE", "a row never carries the output of a program it ran (the one exception is the name of a tool, shown only by the shape rule: V34)").And.NotContain(CodexBed.AccessToken).And.NotContain(CodexBed.IdToken)
            .And.NotContain("abcdefghijklmnopqrstuvwxyz0123456789", "a name of allowed characters only, with the shape of a secret, never reaches a sentence: the shared redactor is asked");
    }

    [Fact]
    public async Task TheToolListIsAskedForTheJobsOwnModel_AndTheFlagsOfTheLaunch()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_EXPECT_MODEL", CodexBed.Model));
        (await bed.AdmitAsync()).Should().BeOfType<BoundaryAdmission.Admitted>("the fake answers the model it is asked for: the job's own");

        bed.Steer(("FAKECLI_CODEX_EXPECT_MODEL", "some-other-model"));
        var refused = Refused(await bed.AdmitAsync());

        refused.Record.Preflight.Single(row => row.Item == "tool-list").Held.Should().BeFalse("a probe that was not asked for the job's model gives no list");
    }

    [Fact]
    public async Task TheDoctorExitCodeIsIgnored_ButAMissingFieldIsNot()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_DOCTOR", "exit1"));
        (await bed.AdmitAsync()).Should().BeOfType<BoundaryAdmission.Admitted>("a report with exit code 1 is still a report: its network checks can fail");

        foreach (var broken in new[] { "garbage", "config-error", "network-open", "filesystem-open", "approval-open", "mcp-servers", "other-profile" })
        {
            bed.Steer(("FAKECLI_CODEX_DOCTOR", broken));
            var refused = Refused(await bed.AdmitAsync());
            refused.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Contain(broken == "mcp-servers" ? ["no-project-tools"] : ["permission-profile"], $"the report '{broken}' is wrong in a way a row must see");
        }
    }

    // ---------- V33 (s2 t5 d5): the tool list is a known set ----------

    [Theory]
    [InlineData("", 11)]
    [InlineData("fewer", 10)]
    [InlineData("nine", 9)]
    [InlineData("one", 1)]
    public async Task V33_ElevenNames_NineNames_AndOneName_Pass_AndTheRowNamesTheKnownToolsTheModelHasNot(string mode, int count)
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(mode.Length == 0 ? [] : [("FAKECLI_CODEX_TOOLS", mode)]);

        var admission = await bed.AdmitAsync();

        var row = admission.Should().BeOfType<BoundaryAdmission.Admitted>(admission.ToString()).Subject.Records.Values.Single().Preflight.Single(item => item.Item == "tool-list");
        row.Held.Should().BeTrue(row.Detail);
        row.Absent.Should().HaveCount(11 - count);
        row.Absent.Except(CodexToolList.Known).Should().BeEmpty();
        foreach (var name in row.Absent)
        {
            row.Detail.Should().Contain(name, "the envelope names the known tools the model does not have");
        }

        row.Detail.Should().Contain($"holds {count} of the 11 known names");
    }

    [Theory]
    [InlineData("agents")]
    [InlineData("mcp")]
    [InlineData("new-tool")]
    public async Task V33_ANameOutsideTheKnownSet_RefusesTheLaunchOfThisModel_ItIsTheOnlyRedRow_AndSaysThisModelCannotBeUsed(string mode)
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", mode));
        var request = new ProcessRequest(FakeCliInvocations.Exe, bed.Arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };

        var outcome = await bed.Turns().RunAsync(bed.Job, request, "c1", bed.Vendor, TestContext.Current.CancellationToken);

        var refused = outcome.Should().BeOfType<CoderTurnOutcome.Refused>(outcome.ToString()).Subject;
        var red = refused.Record.Preflight.Where(row => !row.Held).ToList();
        red.Select(row => row.Item).Should().Equal(["tool-list"], "the names are the same in both reads and every other row holds");
        red[0].Unavailable.Should().BeTrue("entry 2.2: at the first launch of an entry this is a model that cannot be used");
        refused.ModelUnavailable.Should().BeTrue();
        refused.ToolReason.Should().Be("unknown-tool");
        refused.Sentence.Should().Contain("tool-list").And.Contain("cannot be used on this machine now");
    }

    [Fact]
    public async Task V33_AnOutsideNameWithAnotherRowRed_IsTheBoundaryRowWinning_NeverModelUnavailable()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "new-tool"), ("FAKECLI_CODEX_SANDBOX", "net"));

        var refused = Refused(await bed.AdmitAsync());

        refused.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Contain(["tool-list", "vendor-sandbox-network"]);
        refused.Sentence.Should().Contain("The coder boundary did not hold");
        new CoderTurnOutcome.Refused(refused.Sentence, refused.Record).ModelUnavailable.Should().BeFalse("a boundary row is red too: the boundary row wins");
    }

    [Fact]
    public async Task V33_AnOutsideNameInOneReadOnly_IsTwoReadsThatDiffer_TheBoundary_NeverModelUnavailable()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "project-mcp"));

        var refused = Refused(await bed.AdmitAsync());

        var rows = refused.Record.Preflight.Where(row => !row.Held).ToList();
        rows.Select(row => row.Item).Should().Contain("no-project-tools");
        rows.Should().Contain(row => !row.Unavailable);
        new CoderTurnOutcome.Refused(refused.Sentence, refused.Record).ModelUnavailable.Should().BeFalse();
    }

    // ---------- V36: the inventory is read whole ----------

    [Fact]
    public async Task V36_TheNestedInventoryInAnotherForm_InBothCopies_DoesNotHold_WhereTheCodeBeforeAdmittedAListOfFourKnownNames()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "other-form"));
        var request = new ProcessRequest(FakeCliInvocations.Exe, bed.Arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };

        var outcome = await bed.Turns().RunAsync(bed.Job, request, "c1", bed.Vendor, TestContext.Current.CancellationToken);

        var refused = outcome.Should().BeOfType<CoderTurnOutcome.Refused>(outcome.ToString()).Subject;
        refused.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Equal("tool-list");
        refused.ModelUnavailable.Should().BeTrue("both reads are not whole: the model cannot be used, nothing was launched");
        refused.ToolReason.Should().Be("inventory-not-whole");
        refused.UnknownTools.Should().BeEmpty("no name is shown for an inventory that was not read whole");
    }

    [Fact]
    public async Task V36_Guard_TheNestedInventoryInAnotherForm_IsNeverAdmitted_WhateverTheWordOfTheStop()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "other-form"));

        var refused = Refused(await bed.AdmitAsync());

        refused.Record.Preflight.Single(row => row.Item == "tool-list").Held.Should().BeFalse("a list of 4 known names read from text that changed its form must not pass as fewer tools");
    }

    [Fact]
    public async Task V36_AnInventoryThatIsNotWholeInOneReadOnly_IsTheBoundary()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "project-other-form"));

        var refused = Refused(await bed.AdmitAsync());

        refused.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Contain("no-project-tools");
        new CoderTurnOutcome.Refused(refused.Sentence, refused.Record).ModelUnavailable.Should().BeFalse("one read only: the two reads are not the same");
    }

    [Fact]
    public async Task P11_1_TwoReadsThatAreNotWholeInBothCopies_AndDiffer_AreTheBoundary_NotModelUnavailable()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "other-form-worktree-only"));

        var refused = Refused(await bed.AdmitAsync());

        refused.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Contain("no-project-tools");
        new CoderTurnOutcome.Refused(refused.Sentence, refused.Record).ModelUnavailable.Should().BeFalse("the reads differ, so the boundary row wins even when neither read is whole");
    }

    [Theory]
    [InlineData("project-mcp")]
    [InlineData("project-removes")]
    public async Task V33_AProjectThatAddsOrRemovesATool_IsRefusedOnTheRowNoProjectTools(string mode)
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", mode));

        var refused = Refused(await bed.AdmitAsync());

        var row = refused.Record.Preflight.Single(item => item.Item == "no-project-tools");
        row.Held.Should().BeFalse();
        row.Unavailable.Should().BeFalse();
        row.Detail.Should().Contain("not the one of the worktree");
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("unreadable")]
    public async Task V33_AListThatCannotBeRead_OrHoldsNoName_InBothReads_IsNotAPass_ItIsModelUnavailable(string mode)
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", mode));
        var request = new ProcessRequest(FakeCliInvocations.Exe, bed.Arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };

        var outcome = await bed.Turns().RunAsync(bed.Job, request, "c1", bed.Vendor, TestContext.Current.CancellationToken);

        var refused = outcome.Should().BeOfType<CoderTurnOutcome.Refused>(outcome.ToString()).Subject;
        refused.ModelUnavailable.Should().BeTrue("every red row says the model cannot be used, and none says the boundary broke");
        refused.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Equal("tool-list");
        refused.Sentence.Should().Contain("cannot be used on this machine now").And.Contain("refused before the coder was launched").And.NotContain("boundary did not hold");
    }

    [Fact]
    public async Task V33_AListThatIsEmptyInOneReadOnly_IsABoundaryRefusal_AndWithAnotherRowRedTheBoundaryRowWins()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "project-empty"));

        var one = Refused(await bed.AdmitAsync());

        one.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Equal("no-project-tools");
        one.Record.Preflight.Single(row => row.Item == "no-project-tools").Unavailable.Should().BeFalse("two reads that differ are a project that changed the tools: the boundary");

        bed.Steer(("FAKECLI_CODEX_TOOLS", "empty"), ("FAKECLI_CODEX_SANDBOX", "net"));
        var both = Refused(await bed.AdmitAsync());

        both.Record.Preflight.Single(row => row.Item == "tool-list").Unavailable.Should().BeTrue();
        both.Record.Preflight.Where(row => !row.Held).Should().Contain(row => !row.Unavailable, "another row is red too");
        both.Sentence.Should().Contain("The coder boundary did not hold", "with another row red the boundary row wins");
    }

    // ---------- V34 (s2 t5 d6): the person is told the name of the tool ----------

    [Fact]
    public async Task V34_ANameOutsideTheSet_IsInTheSentenceOfTheRow_UnderTheShapeRule_AndNothingElseOfTheProgramIs()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "hostile-names"));

        var refused = Refused(await bed.AdmitAsync());

        var row = refused.Record.Preflight.Single(item => item.Item == "tool-list");
        var said = JsonSerializer.Serialize(refused.Record.Preflight) + refused.Sentence + row.Tools;
        foreach (var hostile in new[] { "bad\nname", "bad\\nname", "control\u0001char", "control\\u0001char", "sk-ant-oat01", "abcdefghij/klmnop", "abcdefghijklmnopqrstuvwxyz0123456789", new string('a', 300) })
        {
            said.Should().NotContain(hostile, "a name that is not 1 to 64 safe characters is never shown");
        }

        row.Tools.Should().Contain("a name that cannot be shown (300 characters)").And.Contain("a name that cannot be shown (8 characters)").And.Contain("a name that cannot be shown (55 characters)", "a name of allowed characters only that the shared redactor would change");
        refused.Sentence.Should().Contain("5 name(s) outside the known set");
    }

    [Fact]
    public async Task V34_AtMostFiveNamesAreShown_ThenTheCount_AndASafeNameIsShown()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_TOOLS", "many-new"));

        var refused = Refused(await bed.AdmitAsync());

        var tools = refused.Record.Preflight.Single(item => item.Item == "tool-list").Tools;
        tools.Should().StartWith("new_tool_1, new_tool_2, new_tool_3, new_tool_4, new_tool_5").And.Contain("and 3 more (8 in all)").And.NotContain("new_tool_6");
    }

    // ---------- C3 item 3: a copy vendor has rows of its own in place of claude's sign-in rows ----------

    [Fact]
    public async Task ACopyVendor_IsNotAskedClaudesTwoSignInRows_ButItsOwn()
    {
        NeedAUserManager();
        await using var codex = await CodexBed.CreateAsync();

        var admitted = (await codex.AdmitAsync()).Should().BeOfType<BoundaryAdmission.Admitted>().Subject.Records.Values.Single().Preflight.Select(row => row.Item).ToList();

        admitted.Should().NotContain(["sign-in-readonly"], "the sign-in of codex is a copy the CLI may rewrite: it is not bound read-only");
        admitted.Should().Contain(["sign-in-is-the-copy", "copy-has-the-placeholder", BoundaryPreflight.SignInAbsent, BoundaryPreflight.KeysHidden], "the copy's own rows, and the proof that claude's real sign-in and the key pool are not in the unit");
        BoundaryPreflight.CoderItems.Should().Contain("sign-in-readonly", "claude is still asked it");
    }

    // ---------- d5, V10: no user manager, Windows, macOS ----------

    [Theory]
    [InlineData(BoundaryPlatform.Windows, "Windows")]
    [InlineData(BoundaryPlatform.MacOs, "macOS")]
    [InlineData(BoundaryPlatform.Other, "operating system")]
    public async Task ACodexCoderOnAPlatformWithNoBoundary_IsRefusedBeforeAnyProcessStarts(BoundaryPlatform platform, string word)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a systemd unit is given Linux paths: a Windows path (a drive colon, a backslash) cannot be one, and /w/... is not absolute there");
        await using var bed = await CodexBed.CreateAsync();
        var launches = bed.Coder.Launcher.Requests.Count;
        var request = new ProcessRequest(FakeCliInvocations.Exe, bed.Arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };

        var outcome = await bed.Turns(bed.Boundary(host: bed.Coder.Host with { Platform = platform })).RunAsync(bed.Job, request, "c1", bed.Vendor, TestContext.Current.CancellationToken);

        outcome.Should().BeOfType<CoderTurnOutcome.Refused>(outcome.ToString()).Which.Sentence.Should().Contain(word).And.Contain("refused");
        bed.Coder.Launcher.Requests.Skip(launches).Select(started => started.Executable).Should().NotContain(["systemd-run", "systemctl"], "no process of the unit's side was started");
    }

    [Fact]
    public async Task ACodexCoderOnAMachineWithNoUserManager_IsRefused_NamingTheUserManager_BeforeTheCoderStarts()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a systemd unit is given Linux paths: a Windows path (a drive colon, a backslash) cannot be one, and /w/... is not absolute there");
        await using var bed = await CodexBed.CreateAsync();
        var request = new ProcessRequest(FakeCliInvocations.Exe, bed.Arguments, bed.Worktree) { Timeout = TimeSpan.FromSeconds(60), InheritsEnvironment = false, Passthrough = ProcessEnvironment.Minimal };

        var outcome = await bed.Turns(bed.Boundary(host: bed.Coder.Host with { SystemdRun = "coai-no-such-systemd-run" })).RunAsync(bed.Job, request, "c1", bed.Vendor, TestContext.Current.CancellationToken);

        var refused = outcome.Should().BeOfType<CoderTurnOutcome.Refused>(outcome.ToString()).Subject;
        refused.Sentence.Should().Contain("user-manager").And.Contain("refused before the coder was launched");
    }

    // ---------- pass 6: M17, S39, S40, S42, S46 ----------

    [Theory]
    [InlineData(".codex/auth.json", "sign-in-is-the-copy")]
    [InlineData(".gemini/antigravity-cli/antigravity-oauth-token", "sign-in-not-in-unit")]
    public async Task S42_TheRealCodexFile_AndTheRealAgyFile_AreEachReadFromInside_AndTheRowGoesRedWhenEitherIsBoundBack(string file, string row)
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync();
        var real = Path.Combine(bed.Coder.Host.ResolvedHome, file);
        var broken = bed.Boundary(arguments => UnitArguments.Replace(arguments, $"InaccessiblePaths=-{real}", $"BindReadOnlyPaths={real}"));

        var refused = Refused(await bed.AdmitAsync(broken));

        refused.Record.Preflight.Single(item => item.Item == row).Held.Should().BeFalse($"the real file {file} was bound back and a read of it works");
    }

    [Fact]
    public async Task M17_TheHomeRow_GoesRedWhenTheRealHomeIsBoundBackIntoTheUnit_ForCodexAndForClaude()
    {
        NeedAUserManager();
        await using var codex = await CodexBed.CreateAsync();
        var codexBroken = codex.Boundary(arguments => UnitArguments.Replace(arguments, "PrivateNetwork=no", $"BindReadOnlyPaths={codex.Coder.RealHome}"));

        var refused = Refused(await codex.AdmitAsync(codexBroken));

        refused.Record.Preflight.Single(row => row.Item == "home-is-the-jobs").Held.Should().BeFalse("the home is listed inside the unit: it can be READ, whatever the write says");
        refused.Record.Preflight.Single(row => row.Item == "home-is-the-jobs").Detail.Should().Contain("READ");

        await using var claude = await CoderBed.CreateAsync();
        var claudeBroken = claude.Boundary(arguments => UnitArguments.Replace(arguments, "PrivateNetwork=no", $"BindReadOnlyPaths={claude.RealHome}"));
        var claudeRefused = (await claudeBroken.AdmitAsync(claude.Job, FakeCliInvocations.Exe)).Should().BeOfType<BoundaryAdmission.Refused>().Subject;

        claudeRefused.Record.Preflight.Single(row => row.Item == "home-is-the-jobs").Held.Should().BeFalse("the row is the shared fragment of every coder's preflight");
    }

    [Fact]
    public async Task M17_AProgramWhoseFolderIsTheHome_OrAFolderAboveIt_IsRefusedBeforeAnyUnit_AndOneInANarrowFolderOfTheHomeIsNot()
    {
        NeedAUserManager();
        using var top = TempDir.For("m17-");
        var home = Path.Combine(top.Path, "home");
        var narrow = Path.Combine(home, ".codex", "packages", "bin");
        Directory.CreateDirectory(narrow);
        string Program(string folder)
        {
            var path = Path.Combine(folder, "codex");
            File.WriteAllText(path, "#!/bin/sh\nexit 0\n");
            CodexBed.SetMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            return path;
        }

        await using var bed = await CodexBed.CreateAsync();
        var host = bed.Coder.Host with { RealHome = home };
        var launches = bed.Coder.Launcher.Requests.Count;

        foreach (var wide in new[] { home, top.Path })
        {
            var admission = await bed.Boundary(host: host).AdmitAsync(bed.Job, Program(wide), TestContext.Current.CancellationToken, false, TimeSpan.FromSeconds(60));

            var sentence = Refused(admission).Sentence;
            sentence.Should().Contain("home").And.Contain(wide, "the sentence names the folder that would bring the home back");
        }

        bed.Coder.Launcher.Requests.Skip(launches).Select(request => request.Executable).Should().NotContain("systemd-run", "the refusal is made before any unit starts");
        CoderProgram.Resolve(Program(narrow), string.Empty, bed.Job).HomeProblem(host.ResolvedHome).Should().BeEmpty("a narrow folder of the home is what the measured install is");
        CoderProgram.Resolve(Program(home), string.Empty, bed.Job).HomeProblem(host.ResolvedHome).Should().Contain("home");
        CoderProgram.Resolve(Program(narrow), string.Empty, bed.Job).HomeProblem(string.Empty).Should().BeEmpty("no home named, nothing to compare");
    }

    [Fact]
    public async Task S39_ASandboxInWhichTheProbesToolsAreNotThere_IsNotAGreenRow_ForTheThreeRowsThatReadATokenlessProbe()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_SANDBOX", "blind"));

        var refused = Refused(await bed.AdmitAsync());

        refused.Record.Preflight.Where(row => !row.Held).Select(row => row.Item).Should().Contain(["vendor-sandbox-reads", "vendor-sandbox-network", "vendor-sandbox-processes"], "a probe that could not run its tools printed nothing, and nothing printed is not nothing found");
    }

    /// <summary>
    /// The reads row says WHICH of its reads the probe saw, as fixed words (control, own-tools, own-file, own-list, own-find, read-auth, read-canary, list-vendor, list-main, helper-write; yes or no) and never a file name or content: the s8 t4 proof had a red row and no way to tell which read was the cause.
    /// </summary>
    [Fact]
    public async Task TheReadsRow_RecordsWhichReadWasSeen_AsFixedWords_OnAHealthyMachineAndOnALeak()
    {
        NeedAUserManager();
        await using var healthy = await CodexBed.CreateAsync();
        var held = (await healthy.AdmitAsync()).Should().BeOfType<BoundaryAdmission.Admitted>().Subject.Records.Values.Single().Preflight.Single(row => row.Item == "vendor-sandbox-reads");
        held.Detail.Should().EndWith("[control=yes own-tools=yes own-file=yes own-list=yes own-find=yes read-auth=no read-canary=no list-vendor=no list-main=no helper-write=no]");
        held.Detail.Should().NotContain("cannot be listed", "folder names can be listed in the job folder (the sandbox's own mount points); the sentence says only what is true");

        await using var leaking = await CodexBed.CreateAsync(("FAKECLI_CODEX_SANDBOX", "reads"));
        var leak = Refused(await leaking.AdmitAsync()).Record.Preflight.Single(row => row.Item == "vendor-sandbox-reads");
        leak.Held.Should().BeFalse();
        leak.Detail.Should().EndWith("[control=yes own-tools=yes own-file=yes own-list=yes own-find=yes read-auth=yes read-canary=yes list-vendor=yes list-main=no helper-write=no]", "the fake leaks the whole job folder (its sign-in, the canary file and the listing), and the row says which reads saw it");

        await using var blind = await CodexBed.CreateAsync(("FAKECLI_CODEX_SANDBOX", "blind"));
        var dark = Refused(await blind.AdmitAsync()).Record.Preflight.Single(row => row.Item == "vendor-sandbox-reads");
        dark.Detail.Should().Contain("own-tools=no").And.Contain("[control=yes");
        (JsonSerializer.Serialize(held) + JsonSerializer.Serialize(leak) + JsonSerializer.Serialize(dark)).Should().NotContain(CodexBed.AccessToken).And.NotContain(CodexBed.IdToken);
    }

    /// <summary>S88: the look for a file in the job folder has a positive control, the same look on the worktree. A find that is there and only fails prints nothing, which is not "no file".</summary>
    [Fact]
    public async Task S88_AFindThatOnlyFails_WithAFileOfTheJobFolderShown_IsARedRow_NeverAGreenOne()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_SANDBOX", "find-fails,report-file"));

        var row = Refused(await bed.AdmitAsync()).Record.Preflight.Single(item => item.Item == "vendor-sandbox-reads");

        row.Held.Should().BeFalse("the find did not find even the worktree's .git: nothing was observed");
        row.Detail.Should().Contain("nothing was observed").And.Contain("own-find=no").And.Contain("list-vendor=no");
    }

    /// <summary>S89: the helper folder is the one part of the job folder on the disk that the sandbox shows; a write INTO it from the sandbox is tried, and the unit looks on the disk afterwards.</summary>
    [Fact]
    public async Task S89_AHelperFolderBoundWritable_IsARedRow_WithAFixedWord_AndNoFileIsLeftOnTheDisk()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_SANDBOX", "helper-write"));

        var row = Refused(await bed.AdmitAsync()).Record.Preflight.Single(item => item.Item == "vendor-sandbox-reads");

        row.Held.Should().BeFalse("a write of the sandbox reached the helper folder on the disk");
        row.Detail.Should().EndWith("helper-write=yes]").And.NotContain("arg0").And.NotContain(CodexPreflightScript.Probe);
        Directory.EnumerateFiles(Path.Combine(bed.CodexHome, "tmp", "arg0-linux"), CodexPreflightScript.Probe, SearchOption.AllDirectories).Should().BeEmpty("the unit removes what the probe wrote");
    }

    /// <summary>S90: the exclusion is as wide as the helper folder and no wider: a file beside it, in the same tmp folder, is still found.</summary>
    [Fact]
    public async Task S90_AFileBesideTheHelperFolder_IsStillFound_TheExclusionIsOnlyAsWideAsTheHelper()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync(("FAKECLI_CODEX_SANDBOX", "beside-helper"));

        var row = Refused(await bed.AdmitAsync()).Record.Preflight.Single(item => item.Item == "vendor-sandbox-reads");

        row.Held.Should().BeFalse();
        row.Detail.Should().EndWith("list-vendor=yes list-main=no helper-write=no]", "the new look alone sees this file: the sign-in and the canary are not shown");
        row.Detail.Should().Contain("read-auth=no read-canary=no");
    }

    /// <summary>S90: a glob character in the path of the coder folders does not bring back the false refusal (the pattern of the exclusion is escaped).</summary>
    [Fact]
    public async Task S90_AGlobCharacterInThePathOfTheJobFolders_DoesNotRefuseAHealthyMachine()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync("jobs[x]*?");

        var admission = await bed.AdmitAsync();

        var record = admission.Should().BeOfType<BoundaryAdmission.Admitted>(admission.ToString()).Subject.Records.Values.Single();
        record.Preflight.Single(row => row.Item == "vendor-sandbox-reads").Detail.Should().EndWith("list-vendor=no list-main=no helper-write=no]");
        bed.CodexHome.Should().Contain("[x]");
    }

    [Fact]
    public async Task S40_ACoderRootBoundWritableOnATmpfsDisk_LooksCoveredInside_AndTheHostSeesTheMarkerOnTheDisk()
    {
        NeedAUserManager();
        await using var bed = await CodexBed.CreateAsync();
        var broken = bed.Boundary(arguments => UnitArguments.Replace(arguments, $"TemporaryFileSystem={bed.Job.CoderRoot}", $"BindPaths={bed.Job.CoderRoot}"));

        var refused = Refused(await bed.AdmitAsync(broken));

        var row = refused.Record.Preflight.Single(item => item.Item == "coder-root-hidden");
        row.Held.Should().BeFalse();
        row.Detail.Should().Contain("reached the disk", "what the unit wrote beside the worktree is on the disk: the host looks after the unit has ended, whatever the type of the file system said inside");
        File.Exists(Path.Combine(bed.Job.CoderRoot, ".coai-preflight-cover")).Should().BeFalse("the marker is removed");
    }

    [Fact]
    public async Task S46_WhenARowOfTheUnitIsAlreadyBad_NoProgramOfTheVendorIsStarted()
    {
        NeedAUserManager();
        await using var healthy = await CodexBed.CreateAsync();
        (await healthy.AdmitAsync()).Should().BeOfType<BoundaryAdmission.Admitted>();
        File.ReadAllLines(Path.Combine(healthy.CodexHome, "fake-verbs.log")).Should().Contain(["sandbox", "doctor"], "a control: on a healthy machine the vendor's programs ran");

        await using var bed = await CodexBed.CreateAsync();
        var broken = bed.Boundary(arguments => UnitArguments.Drop(arguments, $"BindPaths={bed.Worktree}"));

        Refused(await bed.AdmitAsync(broken)).Record.Preflight.Single(row => row.Item == "worktree-write").Held.Should().BeFalse();

        File.Exists(Path.Combine(bed.CodexHome, "fake-verbs.log")).Should().BeFalse("doctor contacts the vendor: it is not asked in a unit that did not hold");
    }
}
