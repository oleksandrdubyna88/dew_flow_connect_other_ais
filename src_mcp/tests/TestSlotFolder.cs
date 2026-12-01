using CoaiMcp.Runners.Slots;
using CoaiMcp.Server.RoleJobs;
using Xunit;

[assembly: AssemblyFixture(typeof(CoaiMcp.Tests.TestSlotFolder))]

namespace CoaiMcp.Tests;

/// <summary>
/// The whole run names a slot folder of its own, never the machine's (epoch 3 E5 s2 t5; spec section I rule 7). A coder start looks at the host-level heavy slots and a coder's runner takes one, so a test that starts or runs a coder would otherwise open
/// <c>/var/lib/coai/slots</c> or the person's <c>~/.local/state/coai/slots</c>. The name is answered once, before the first test, with a folder inside the run's own temp folder, through the one seam the product reads the process's own value by (<c>HeavyRoles.ProcessSetting</c>), and put back with the fixture; the memory a test run reads is fixed too (<see cref="MemInfo.Current"/>: 100,000 MiB), so no test depends on what the machine has free at that moment. A test that needs a folder of its own (a count of slots,
/// a full host) names it through its own settings, which win over this one.
/// </summary>
/// <remarks>It writes no environment variable (a class that does must sit in a serial collection): the product asks <c>HeavyRoles.ProcessSetting</c> after the layered settings, so a settings function that never looks at the environment still meets the folder.</remarks>
public sealed class TestSlotFolder : IDisposable
{
    private readonly TempDir _folder = TempDir.For("coai-test-slots-");
    private readonly Func<string, string?> _before = HeavyRoles.ProcessSetting;
    private readonly MemInfo _memory = MemInfo.Current;

    public TestSlotFolder()
    {
        var folder = _folder.At("slots");
        var process = HeavyRoles.ProcessSetting;
        HeavyRoles.ProcessSetting = key => key == SlotDirectory.SettingKey ? folder : process(key);
        MemInfo.Current = MemInfo.Fixed(100_000);
    }

    public void Dispose()
    {
        HeavyRoles.ProcessSetting = _before;
        MemInfo.Current = _memory;
        _folder.Dispose();
    }
}
