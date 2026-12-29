using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server.Keys;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s7 t4 — the pool: the next usable key after the persisted cursor for every fresh session, a cooldown after a limit, dead after a refusal with ONE notice, safe with many callers and processes, no wait when nothing
/// is usable (KEY_POOL_SPEC.md section 5). Scenarios K4, K5, K6, K8, K9 and K10 of the spec at the pool's own surface; the launch wiring of K7 and K9's route rules are story t5. The numbers in the names are the task's <c>dod</c> ids.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class AKeyPoolTests
{
    private static KeyPool PoolOf(KeyWorld world) => new(world.Access());

    private static string IdOf(string tag) => KeyWorld.IdOf(KeyWorld.Token(tag));

    private static string PickedId(KeyPool pool) => pool.Pick().Should().BeOfType<PickResult.Picked>().Subject.Secret.Id;

    private static KeyRow Row(KeyWorld world, string tag) => world.Admin.List(false).Value!.Rows.Single(row => row.Id == IdOf(tag));

    private static KeyWorld ThreeKeys()
    {
        var world = new KeyWorld();
        world.AddKey("A", "a");
        world.AddKey("B", "b");
        world.AddKey("C", "c");

        return world;
    }

    [Fact]
    public void D1_AKeyThatIsDisabled_Dead_Cooling_Missing_OrWideModeIsNotPicked()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "this key pool test sets Unix file modes, which Windows has none of; the pool runs on Linux, macOS and WSL");

        using var world = new KeyWorld();
        world.AddKey("disabled", "d1");
        world.AddKey("dead", "d2");
        world.AddKey("cooling", "d3");
        world.AddKey("missing", "d4");
        world.AddKey("wide", "d5");
        world.AddKey("good", "g");
        var pool = PoolOf(world);
        world.Admin.Disable(IdOf("d1"));
        pool.Record(IdOf("d2"), new KeyLaunchReport(KeyLaunchEnd.AuthRefused));
        pool.Record(IdOf("d3"), new KeyLaunchReport(KeyLaunchEnd.Limit, "Resets in 2h"));
        File.Delete(world.KeyFile("d4"));
        File.SetUnixFileMode(world.KeyFile("d5"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.OtherRead);

        var picked = Enumerable.Range(0, 4).Select(_ => PickedId(pool)).ToList();

        picked.Should().OnlyContain(id => id == IdOf("g"));
    }

    [Fact]
    public async Task D2_EightRealProcessesAtOnce_AddTwentyFourKeys_NoneIsLostRefusedOrTorn()
    {
        using var data = TempDir.For("coai-keyspool-");
        var tags = Enumerable.Range(0, 24).Select(number => $"p{number:00}").ToList();

        var codes = await Task.WhenAll(Enumerable.Range(0, 8).Select(worker => Task.Run(() =>
            tags.Where((_, index) => index % 8 == worker).Select(tag => RealAdd(data.Path, tag)).ToList(), TestContext.Current.CancellationToken)));

        codes.SelectMany(list => list).Should().OnlyContain(code => code == 0, "the lock is waited for, so a crowd of processes all get their turn");
        var list = OneShotProcess.Run(data.Path, "--keys", "list", "--json");
        using var answer = JsonDocument.Parse(list.Out);
        answer.RootElement.GetProperty("rows").GetArrayLength().Should().Be(24);
        answer.RootElement.GetProperty("adminRevision").GetInt32().Should().Be(24);
        answer.RootElement.GetProperty("rows").EnumerateArray().All(row => row.GetProperty("problem").GetString() == string.Empty).Should().BeTrue();
        Directory.GetFiles(Path.Combine(data.Path, "keys", "claude"), "*.tmp").Should().BeEmpty();
    }

    private static int RealAdd(string dataDir, string tag) => KeysBinary.Run(dataDir, KeyWorld.Token(tag) + "\n", "--keys", "add", "--label", tag).Code;

    // ---------- d3: limit, throttle, success ----------

    [Fact]
    public void D3_ALimitWithAStatedReset_KeepsTheKeyOutUntilThen_AndThenItIsPickedAgain_WithNoNotice()
    {
        using var world = ThreeKeys();
        var pool = PoolOf(world);
        var reset = world.Clock.Now.AddHours(2);

        var recorded = pool.Record(IdOf("b"), new KeyLaunchReport(KeyLaunchEnd.Limit, "weekly limit", reset));

        recorded.Value!.CooldownUntilUtc.Should().Be(reset.UtcDateTime);
        Row(world, "b").LimitStops.Should().Be(1);
        var seen = Enumerable.Range(0, 4).Select(_ => PickedId(pool)).ToList();
        seen.Should().Equal(IdOf("a"), IdOf("c"), IdOf("a"), IdOf("c")); // B is skipped while it cools
        world.Clock.Advance(TimeSpan.FromHours(2) + TimeSpan.FromSeconds(1));
        Enumerable.Range(0, 3).Select(_ => PickedId(pool)).Should().Contain(IdOf("b"), "B is picked again after the reset");
        world.Notices.Should().BeEmpty("a limit is not a notice");
    }

    [Theory]
    [InlineData("Transient")]
    [InlineData("Throttled")]
    [InlineData("Succeeded")]
    [InlineData("Limit")]
    public void D4_ANetworkErrorA5xxATimeoutOrALimit_NeverMakesAKeyDead(string endName)
    {
        using var world = ThreeKeys();

        PoolOf(world).Record(IdOf("a"), new KeyLaunchReport(Enum.Parse<KeyLaunchEnd>(endName), "HTTP 503 upstream connect error or timeout"));

        Row(world, "a").State.Should().Be("enabled");
        world.Notices.Should().BeEmpty();
    }

    [Fact]
    public void D5_ADisabledOrDeadKey_IsStillAKey_SoThePoolIsNotEmpty()
    {
        using var world = new KeyWorld();
        world.AddKey("one", "a");
        world.AddKey("two", "b");
        var pool = PoolOf(world);
        world.Admin.Disable(IdOf("a"));
        pool.Record(IdOf("b"), new KeyLaunchReport(KeyLaunchEnd.AuthRefused));

        var none = pool.Pick().Should().BeOfType<PickResult.Unusable>().Subject;

        none.EarliestFreeUtc.Should().BeNull("only a person ends these");
        none.Counts.Should().Be(new KeyCounts(0, 0, 1, 1, 0));
    }
}
