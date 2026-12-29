using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Vibe;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// No Vibe home lives under TEMP any more (D1 of <c>research/PLAN_vibe_live_round_fixes.md</c>, A6/A7): a TEMP of any length — the
/// person's, a CI runner's — cannot push Vibe's deepest write past Windows' path limit, because the homes live under the
/// homes root. A round's reservation is a folder holding its lock, and takes a read-only plugin folder with it when it ends.
/// </summary>
/// <remarks>
/// TEMP, TMP and TMPDIR are all pointed at a 150-character folder (<c>Path.GetTempPath</c> reads <c>TMP</c> first on Windows,
/// <c>TMPDIR</c> elsewhere) and restored in <c>finally</c>, so this class is in the non-parallel <c>fakecli-env</c> collection.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AVibeHomesNeverLiveUnderTempTests : IDisposable
{
    private static readonly string[] TempVariables = ["TEMP", "TMP", "TMPDIR"];

    private readonly TempDir _long = TempDir.For("vh-longtemp-");
    private readonly TempDir _homes = TempDir.For("vh-root-");
    private readonly Dictionary<string, string?> _before = TempVariables.ToDictionary(name => name, Environment.GetEnvironmentVariable);

    public void Dispose()
    {
        foreach (var (name, value) in _before)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        _long.Dispose();
        _homes.Dispose();
    }
}
