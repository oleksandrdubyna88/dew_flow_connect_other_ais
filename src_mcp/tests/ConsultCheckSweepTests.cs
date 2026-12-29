using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The consultant check's retention (E4.4): leftover scratch older than a day goes, a live check's never does, and the
/// test suite's own temp sweep keeps its hands off the prefix.
/// </summary>
public sealed class ConsultCheckSweepTests : IDisposable
{
    private readonly string _temp = TempDir.For("coai-checksweep-temp-").Path;
    private readonly string _data = TempDir.For("coai-checksweep-data-").Path;

    public void Dispose()
    {
        foreach (var dir in (string[])[_temp, _data])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A leftover temp directory is not a failing test.
            }
        }
    }

    private string Scratch(string name, TimeSpan age)
    {
        var dir = Directory.CreateDirectory(Path.Combine(_temp, name)).FullName;
        File.WriteAllText(Path.Combine(dir, "CHECK.md"), "The check word is wren-1.\n");
        Directory.SetLastWriteTimeUtc(dir, DateTime.UtcNow - age);

        return dir;
    }

    [Fact]
    public void ScratchOlderThanADay_IsRemoved_AndYoungerOrForeignIsLeft()
    {
        var stale = Scratch(ConsultCheckScratch.Prefix + "stale", TimeSpan.FromDays(2));
        var live = Scratch(ConsultCheckScratch.Prefix + "live", TimeSpan.FromMinutes(3));
        var foreign = Scratch("coai-answers-stale", TimeSpan.FromDays(2));
        File.SetAttributes(Path.Combine(stale, "CHECK.md"), FileAttributes.ReadOnly);

        ConsultCheckScratch.Sweep(_temp, DateTime.UtcNow, _ => { }).Should().Be(1);

        Directory.Exists(stale).Should().BeFalse("a check never runs a day, and git's read-only files are no obstacle");
        Directory.Exists(live).Should().BeTrue("a scratch three minutes old may be a check running now");
        Directory.Exists(foreign).Should().BeTrue("only the check's own prefix is its to take");
    }
}
