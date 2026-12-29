using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The BUILT environment of a Kimi launch on a Linux or WSL host (S-K8 and DL11 of <c>research/PLAN_kimi_and_vibe_on_linux.md</c>, E6): <c>HOME</c> alone redirects the OS home (no <c>USERPROFILE</c>, <c>HOMEDRIVE</c>,
/// <c>HOMEPATH</c>), and <c>XDG_CACHE_HOME</c> points at a <c>cache/</c> folder beside <c>os/</c> — NOT inside <c>KIMI_CODE_HOME</c> — so Kimi's native-file extraction (L-K3: about 2 MB into
/// <c>$HOME/.cache/kimi-code/native/…</c> on every launch) leaves <c>os/</c> empty. The pure decisions run on every machine through the explicit platform flag.
/// </summary>
public sealed class KimiEnvironmentOnLinuxTests : IDisposable
{
    private static readonly string Tmp = Path.Combine(TempDir.Root, "kimi-env-unix");

    private static readonly KimiPlaces Places = new(Path.Combine(Tmp, "owned", "kh-x"), Path.Combine(Tmp, "ki"), Path.Combine(Tmp, "ki", "bin"), [], string.Empty, Path.Combine(Tmp, "ki", "bin", "kimi"));

    private static readonly string Parent = string.Join(Path.PathSeparator, Path.Combine(Tmp, "usr-bin"), Path.Combine(Tmp, "bin"));

    private readonly KimiFixture _person = new();

    public void Dispose() => _person.Dispose();

    private static ProcessRequest Raw(params string[] arguments) => new(Places.Executable, arguments, Places.Home);

    private static ProcessRequest Built() => KimiEnvironment.Built(Raw("--version"), Places, Parent, windows: false);

    private static ProcessRequest With(ProcessRequest request, string name, string? value) =>
        request with { Environment = new Dictionary<string, string?>(request.Environment) { [name] = value } };

    [Fact]
    public void TheUnixEnvironment_IsHomeAlone_AndTheCache()
    {
        var built = Built();

        built.InheritsEnvironment.Should().BeFalse();
        built.Passthrough.Should().BeEquivalentTo(ProcessEnvironment.Minimal);
        built.Environment.Keys.Should().BeEquivalentTo(
            ["KIMI_CODE_HOME", "KIMI_CODE_NO_AUTO_UPDATE", "HOME", "XDG_CACHE_HOME", "PATH"],
            "HOME alone redirects the OS home on Unix: no USERPROFILE, HOMEDRIVE or HOMEPATH");
        built.Environment["HOME"].Should().Be(Places.Os);
        built.Environment["XDG_CACHE_HOME"].Should().Be(Places.Cache);
        built.Environment["KIMI_CODE_HOME"].Should().Be(Places.Home);
        built.Environment["KIMI_CODE_NO_AUTO_UPDATE"].Should().Be("1");
        KimiEnvironment.Built(built, Places, built.Environment["PATH"]!, windows: false).Should().BeEquivalentTo(built, "building a built request changes nothing — idempotent");
    }

    public static TheoryData<string> Rows => new()
    {
        "a changed HOME", "a changed XDG_CACHE_HOME", "a missing XDG_CACHE_HOME", "an XDG_CACHE_HOME inside KIMI_CODE_HOME", "a USERPROFILE", "a HOMEDRIVE", "inherited",
    };
}
