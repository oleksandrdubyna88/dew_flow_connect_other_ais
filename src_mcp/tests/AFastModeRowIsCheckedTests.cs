using System.Text.Json;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The person's flow of research/PLAN_fast_mode.md, Story D, below the page: a row with its fast mode set is handed to
/// <c>--check-model</c> exactly as the card's ✓ Check hands it, and the CLI the check really launches is told the tier —
/// the fake CLI records the argv it was started with. The page half (the select drawn, saved, sent only to a binary that
/// lists <c>fastMode</c>) is <c>aRowHasAFastModeSwitch.test.ts</c>; the seam leg reads <c>--providers</c>' <c>fast</c>.
/// </summary>
[Collection("fakecli-env")]
public sealed class AFastModeRowIsCheckedTests : IDisposable
{
    private static readonly string[] Steering = ["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_OUTFILE_TEXT", "FAKECLI_RECORD_DIR"];

    private readonly string _data = TempDir.For("coai-fastcheck-data-").Path;
    private readonly string _temp = TempDir.For("coai-fastcheck-temp-").Path;
    private readonly string _record = TempDir.For("coai-fastcheck-argv-").Path;

    private static string FakeCliExe => Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "FakeCli.exe" : "FakeCli");

    public AFastModeRowIsCheckedTests()
    {
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", _record);
        // The codex stand-in: a thread id on stdout, the answer in its -o file.
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", """{"type":"thread.started","thread_id":"0198f2c1-fast"}""" + "\n");
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", "marker: {{cwd-file:CHECK.md}}\ncanary: CANNOT");
    }

    public void Dispose()
    {
        foreach (var name in Steering)
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        foreach (var dir in (string[])[_data, _temp, _record])
        {
            try
            {
                Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A leftover temp directory is not the behaviour under test.
            }
        }
    }

    private static IEnumerable<string> Tiers(IReadOnlyList<string> argv) =>
        argv.Zip(argv.Skip(1)).Where(pair => pair.First == "-c" && pair.Second.StartsWith("service_tier=", StringComparison.Ordinal)).Select(pair => pair.Second);
}
