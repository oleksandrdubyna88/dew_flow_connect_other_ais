using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoaiMcp.Server.Keys;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s7 t1 — the key store of a device: one file per key under <c>&lt;dataDir&gt;/keys/claude</c>, an id from a hash prefix, metadata beside it, modes read back, a lock (KEY_POOL_SPEC.md section 3).
/// Scenarios K1 and K3 of the spec; the numbers in the names are the task's <c>dod</c> ids.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class AKeyStoreTests
{
    private static readonly UnixFileMode PrivateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private static readonly UnixFileMode PrivateFolder = PrivateFile | UnixFileMode.UserExecute;

    // ---------- d2: modes, read back ----------

    [Fact]
    public void D2_TheFolderIs0700_TheFilesAre0600_ReadBackFromTheDisk()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "modes are a Unix thing; the ACL leg is PrivateFolder's");
        using var world = new KeyWorld();
        world.AddKey("one", "a");

        File.GetUnixFileMode(Path.Combine(world.DataDir, "keys")).Should().Be(PrivateFolder);
        File.GetUnixFileMode(world.KeysRoot).Should().Be(PrivateFolder);
        foreach (var file in Directory.GetFiles(world.KeysRoot))
        {
            File.GetUnixFileMode(file).Should().Be(PrivateFile, $"{Path.GetFileName(file)} is private");
        }
    }
}
