using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>E1.S6.T1 of <c>research/PLAN_data_folder_backup.md</c> — the arguments of <c>--backup</c> (D13): an unknown, repeated or contradictory one is a refusal that says so, never ignored.</summary>
public sealed class BackupArgsTests
{
    private static readonly string Id = BackupKit.Id(1);

    [Fact]
    public void NoArgumentsIsOneForegroundRun()
    {
        var parsed = BackupArgs.Parse([]);

        parsed.Ok.Should().BeTrue();
        parsed.Value.Should().Match<BackupArgs>(a => !a.IfDue && !a.Detach && !a.IsSeriesPress && !a.Worker);
    }

    [Fact]
    public void TheFlagsOfD13AreEachRead()
    {
        BackupArgs.Parse(["--if-due", "--detach", "--data-dir", "/d", "--to", "/t"]).Value.Should().Match<BackupArgs>(
            a => a.IfDue && a.Detach && a.DataDir == "/d" && a.To == "/t");
        BackupArgs.Parse(["--start-new-series", "--allow-same-volume"]).Value.Should().Match<BackupArgs>(a => a.StartNew && a.AllowSameVolume);
        BackupArgs.Parse(["--adopt-series"]).Value.Adopt.Should().BeTrue();
        BackupArgs.Parse(["--worker", "--run-id", Id, "--data-dir", "/d"]).Value.Should().Match<BackupArgs>(a => a.Worker && a.RunId == Id);
    }

    [Fact]
    public void TheSupervisorHandsItsWorkerTheFlagsItWasGiven_AndNotTheRunId()
    {
        var parsed = BackupArgs.Parse(["--if-due", "--data-dir", "/d", "--to", "/t"]);

        parsed.Value.PassedFlags.Should().Equal("--data-dir", "/d", "--to", "/t");
    }

    [Theory]
    [InlineData("--nope")]
    [InlineData("--backup")]
    [InlineData("positional")]
    [InlineData("-d")]
    public void AnUnknownArgumentIsRefusedByName(string flag)
    {
        var parsed = BackupArgs.Parse([flag]);

        parsed.Ok.Should().BeFalse();
        parsed.Why.Should().Contain(flag).And.Contain("--if-due");
    }

    [Theory]
    [InlineData("--if-due", "--if-due")]
    [InlineData("--detach", "--detach")]
    [InlineData("--data-dir", "/a", "--data-dir", "/b")]
    public void ARepeatedArgumentIsRefused(params string[] args)
    {
        BackupArgs.Parse(args).Why.Should().Contain("twice");
    }

    [Theory]
    [InlineData("--data-dir")]
    [InlineData("--to")]
    [InlineData("--data-dir", "--to", "/t")]
    [InlineData("--to", "  ")]
    public void AFlagThatNeedsAValueWithoutOneIsRefused(params string[] args)
    {
        BackupArgs.Parse(args).Why.Should().Contain("needs a value");
    }

    [Theory]
    [InlineData("--start-new-series", "--adopt-series")]
    [InlineData("--allow-same-volume")]
    [InlineData("--adopt-series", "--allow-same-volume")]
    [InlineData("--start-new-series", "--if-due")]
    [InlineData("--adopt-series", "--detach")]
    [InlineData("--worker")]
    [InlineData("--run-id", "2026-12-01T10-01-00Z")]
    [InlineData("--worker", "--run-id", "not-an-id")]
    [InlineData("--worker", "--run-id", "2026-12-01T10-01-00Z", "--detach")]
    [InlineData("--worker", "--run-id", "2026-12-01T10-01-00Z", "--if-due")]
    [InlineData("--worker", "--run-id", "2026-12-01T10-01-00Z", "--start-new-series")]
    public void AContradictionIsRefused(params string[] args)
    {
        var parsed = BackupArgs.Parse(args);

        parsed.Ok.Should().BeFalse();
        parsed.Why.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void TheDataFolderAndTheBackupFolderFlagsStandOverTheEnvironmentForThisRunOnly()
    {
        var env = BackupKit.Env("/from-env", "/share-env", ("OTHER", "x"));
        var over = BackupArgs.Parse(["--data-dir", "/from-flag", "--to", "/share-flag"]).Value.Env(env);

        over("COAI_DATA_DIR").Should().Be("/from-flag");
        over(BackupKeys.Directory).Should().Be("/share-flag");
        over("OTHER").Should().Be("x");
        BackupArgs.Parse([]).Value.Env(env)("COAI_DATA_DIR").Should().Be("/from-env");
    }
}
