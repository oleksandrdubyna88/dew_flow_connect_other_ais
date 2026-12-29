using CoaiMcp.Runners.Files;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// DL6's rule (S-K12, S-K12b of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>): a sign-in folder on a Windows filesystem is refused by the TYPE of the mount
/// that holds its real path, never by a prefix of the path. Over a fake table, so it runs on every platform.
/// </summary>
public sealed class MountLocalityTests
{
    private const string Root = "523 504 8:96 / / rw,relatime - ext4 /dev/sdg rw,discard,errors=remount-ro,data=ordered\n";

    /// <summary>A drvfs mount at a point NOT under <c>/mnt/</c>: what <c>mount -t drvfs D: /data/win</c> writes.</summary>
    private const string DataWin =
        @"600 523 0:210 / /data/win rw,relatime - 9p D:\134 rw,aname=drvfs;path=D:\;uid=1000;gid=1000;symlinkroot=/mnt/,cache=0x5,access=client,msize=65536,trans=fd,rfd=6,wfd=6" + "\n";

    /// <summary>The text rule alone: no kernel answer (the paths here do not exist).</summary>
    private static string Refusal(string table, string target) => MountLocality.Refusal(target, target, () => table, _ => new MountIdentity.NotAsked());

    private static string Refusal(string table, string target, MountIdentity kernel) => MountLocality.Refusal(target, target, () => table, _ => kernel);

    private const string Ext4Linux = "601 523 8:97 / /data/linux rw,relatime - ext4 /dev/sdh rw\n";

    /// <summary>A drvfs mounted LATER over <c>/data</c>: it hides the ext4 at <c>/data/linux</c>.</summary>
    private const string DrvfsOverData =
        @"700 523 0:230 / /data rw,relatime - 9p D:\134 rw,aname=drvfs;path=D:\;uid=1000;gid=1000;symlinkroot=/mnt/,cache=0x5,access=client,msize=65536,trans=fd,rfd=6,wfd=6" + "\n";

    [Fact]
    public void ADrvfsMountedOverAnExt4One_IsStillRefused_TheKernelNamesTheMountThatReallyHoldsThePath()
    {
        var table = Root + Ext4Linux + DrvfsOverData;
        var path = "/data/linux/kimi/credentials";

        Refusal(table, path).Should().BeEmpty("the TEXT rule picks the hidden ext4 — the fail-OPEN this test pins");
        Refusal(table, path, new MountIdentity.Mounted(700, 0, 230)).Should().Contain("is on a Windows filesystem").And.Contain("9p mounted at /data", "the kernel says the file is on mount 700, the drvfs");
        Refusal(table, path, new MountIdentity.Mounted(601, 8, 97)).Should().BeEmpty("the ext4 is the mount that really holds it when nothing is laid over it");
    }

    [Fact]
    public void ARealPathThatIsNotTheTarget_IsWhatIsJudged()
    {
        var table = Root + DataWin;

        MountLocality.Refusal("/home/me/link", "/data/win/real", () => table, _ => new MountIdentity.NotAsked()).Should().StartWith("/home/me/link is on a Windows filesystem", "the sentence names the target the person gave; the mount is the real path's");
        MountLocality.Refusal("/data/win/link", "/home/me/real", () => table, _ => new MountIdentity.NotAsked()).Should().BeEmpty("a link under a drvfs mount whose real folder is on ext4 is on ext4");
    }
}
