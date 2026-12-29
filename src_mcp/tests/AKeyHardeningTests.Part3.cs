using System.Diagnostics;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Roles;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server.Keys;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The third security judgement of s7 (cb82b7ee..9392d443, <c>v2/epoch-3/e2-coder-one-task/RESULTS_s7_security_judgement_part3.md</c>): an exposed mark is never lost.</summary>
public sealed partial class AKeyHardeningTests
{
    private static RoleKeyRoad RoadOf(KeyWorld world) =>
        RoleKeyRoad.For(world.DataDir, world.Clock, offered =>
        {
            world.Notices.Add(offered);

            return true;
        }, _ => null);

    /// <summary>Makes every call that takes <c>pool.lock</c> fail at once: the lock path is a folder, which the pool never locks through.</summary>
    private static void BreakTheLock(KeyWorld world)
    {
        var path = Path.Combine(world.KeysRoot, "pool.lock");
        File.Delete(path);
        Directory.CreateDirectory(path);
    }

    private static void MendTheLock(KeyWorld world) => Directory.Delete(Path.Combine(world.KeysRoot, "pool.lock"));

    [Fact]
    public void P3_AnExposedMarkThatCannotBeWritten_RaisesOneNotice_NamingTheKeyAsStillEnabled_AndNeverTheText()
    {
        using var world = new KeyWorld();
        var row = world.AddKey("A", "a");
        BreakTheLock(world);

        var marked = RoadOf(world).Exposed(row.Id);

        marked.Should().BeFalse("the mark was not written");
        var notice = world.Notices.Should().ContainSingle().Subject;
        notice.Code.Should().Be(ServerNoticeCodes.ClaudeKeyExposed);
        notice.Subject.Should().Be(row.Id);
        $"{notice.Title} {notice.Detail} {notice.Cure}".Should().Contain("still enabled").And.Contain($"--keys disable --id {row.Id}").And.NotContain(KeyWorld.Sentinel);
        MendTheLock(world);
        world.Admin.List(false).Value!.Rows.Single().State.Should().Be(KeyStates.Enabled, "the companion: the key really was left enabled, so the notice told the truth");
    }
}
