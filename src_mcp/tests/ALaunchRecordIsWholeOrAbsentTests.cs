using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The fake CLI's launch record (<c>FAKECLI_RECORD_DIR</c>) is either whole or not there: a test that lists and reads
/// the records WHILE a launch runs must never meet a record the child is still writing.
/// </summary>
/// <remarks>
/// <para>The defect, as it cost a release on 2026-10-07: tag <c>mcp-v0.44.1</c> failed its <c>coai-mcp (win-x64)</c>
/// job twice on <see cref="QuestionRowOnAgyScenarioTests"/>'s cut-short test, with <c>IOException: The process cannot
/// access the file '…\&lt;guid&gt;.argv' because it is being used by another process</c>. That test polls the records
/// until the follow-up has launched. The child wrote its record with <c>File.WriteAllText</c> — write access, other
/// READERS allowed — and the test read it with <c>File.ReadAllText</c>, which allows other readers only. On Windows a
/// share mode is enforced, so a read that lands while the child still holds its handle throws. Reproduced on a 24-core
/// machine: 3 of 30 runs under CPU load, 0 of 5 without.</para>
/// <para>The gate (<c>FAKECLI_RECORD_GATE</c>) holds the child inside that window, so the race is a fixed state here
/// rather than a timing: the child has written its record and has not closed it.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class ALaunchRecordIsWholeOrAbsentTests : IDisposable
{
    private const string Prompt = "the prompt\nover two lines";

    private static readonly string[] Steering = ["FAKECLI_MODE", "FAKECLI_STDOUT", "FAKECLI_RECORD_DIR", "FAKECLI_RECORD_GATE"];

    private readonly ProcessLauncher _launcher = new();
    private readonly string _dir = TempDir.For("coai-record-").Path;
    private readonly string _record;
    private readonly string _gate;

    public ALaunchRecordIsWholeOrAbsentTests()
    {
        _record = Directory.CreateDirectory(Path.Combine(_dir, "record")).FullName;
        _gate = Path.Combine(_dir, "release");
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", """{"findings": []}""");
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_DIR", _record);
        Environment.SetEnvironmentVariable("FAKECLI_RECORD_GATE", _gate);
    }

    public void Dispose()
    {
        foreach (var name in Steering)
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>What the scenario tests do with the records: list them, read each one, split it into its argv.</summary>
    private IReadOnlyList<string[]> Records() =>
        [.. Directory.EnumerateFiles(_record, "*.argv").Select(path => LaunchRecords.Read(path).Split('\0'))];
}
