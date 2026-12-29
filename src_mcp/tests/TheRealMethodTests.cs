using System.Reflection;
using System.Text.Json;
using CoaiMcp.Collecting;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Normalizer;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The un-anonymised view: one pair's method read back out of real git, at both of its commits,
/// with its class — and nothing written, nothing sent, nothing widened.
/// </summary>
/// <remarks>
/// <para><b>Real git and real SQLite</b>, for the reasons <c>CollectorTests</c> and
/// <c>ThePairsThemselvesTests</c> each give: the failures this guards against are git's (a commit
/// pruned, a file renamed, a branch deleted) and the guarantee it protects is the database's (the
/// send still reads what it read). A fake of either would assert a belief.</para>
/// <para><b>The one test here whose failure is a privacy regression rather than a bug</b> is
/// <see cref="AReadWritesNothing_AndTheSendStillTransmitsTheSkeleton"/>: with real text on the
/// screen, the serialised upload is byte-identical to what it was before the screen showed it. The
/// plan says so in those words — "whitespace, field order, null against absent, all of it" — and a
/// test that compared the page or the record would pass over a serialisation difference, which is
/// the only kind that could actually leak.</para>
/// </remarks>
[Collection("console-out")]
public sealed class TheRealMethodTests : IAsyncLifetime
{
    private readonly string _dir =
        Path.Combine(TempDir.Root, "coai-realmethod-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string? _was = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly ProcessLauncher _launcher = new();
    private TempGitRepo _git = null!;

    /// <summary>The defective method, and the same method fixed — one lock apart. `CollectorTests`' own pair.</summary>
    private const string Racy = """
        using System.Collections.Generic;

        public sealed class Totals
        {
            private readonly Dictionary<string, int> _items = new();

            public int GetOrAdd(string key, int value)
            {
                if (!_items.ContainsKey(key))
                {
                    _items.Add(key, value);
                }

                return _items[key];
            }
        }
        """;

    private const string Fixed = """
        using System.Collections.Generic;

        public sealed class Totals
        {
            private readonly Dictionary<string, int> _items = new();

            public int GetOrAdd(string key, int value)
            {
                lock (_items)
                {
                    if (!_items.ContainsKey(key))
                    {
                        _items.Add(key, value);
                    }

                    return _items[key];
                }
            }
        }
        """;

    /// <summary>What the collector stores for that pair — the two skeletons, and the name.</summary>
    private static readonly CollectedPair Skeletons = new(
        "GetOrAdd", "CSharp",
        "public int method_1(string var_1, int var_2)\n{\n    if (!var_3.ContainsKey(var_1))\n    {\n        var_3.Add(var_1, var_2);\n    }\n\n    return var_3[var_1];\n}",
        "public int method_1(string var_1, int var_2)\n{\n    lock (var_3)\n    {\n        if (!var_3.ContainsKey(var_1))\n        {\n            var_3.Add(var_1, var_2);\n        }\n\n        return var_3[var_1];\n    }\n}");

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_dir);
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dir);
        _git = await TempGitRepo.InitAsync(_launcher, "coai-realmethod-git-");
        await _git.WriteAsync("Totals.cs", Racy);
        await _git.CommitAsync("the defect");
    }

    public async ValueTask DisposeAsync()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _was);
        SqliteConnection.ClearAllPools();
        await _git.DisposeAsync();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>One collected pair, pointing at these two commits in this checkout — through <see cref="PairSeed"/>.</summary>
    private long Seed(string headSha, string fixSha, string file = "Totals.cs", int line = 10, string? repoPath = null) =>
        PairSeed.One(_dir, repoPath ?? _git.Path, headSha, fixSha, file, line, Skeletons);

    /// <summary>Whatever the mode wrote to stdout — through <see cref="Stdout"/>.</summary>
    private static Task<(string Out, int Code)> SpokenAsync(Func<Task<int>> mode) => Stdout.OfAsync(mode);

    /// <summary>The mode's answer for one pair, typed.</summary>
    private static async Task<RealMethod> AnswerAsync(long findingId)
    {
        var (json, code) = await SpokenAsync(() => Program.RealMethodAsync(["--real-method", "--id", findingId.ToString()]));
        code.Should().Be(0, "a domain outcome is data on stdout, never an exit code");

        return JsonSerializer.Deserialize(json, ServerJsonContext.Default.RealMethod)!;
    }

    /// <summary>The fix, committed, and its sha.</summary>
    private async Task<string> FixAsync(string text = Fixed, string file = "Totals.cs")
    {
        await _git.WriteAsync(file, text);
        await _git.CommitAsync("hold the lock");

        return await _git.HeadAsync();
    }

    // --------------------------------------------------------------------------------------------
    // The guard that matters: a view, never a payload.
    // --------------------------------------------------------------------------------------------

    /// <summary>
    /// With the real method on the screen, the database is byte-identical and the send transmits
    /// exactly what it transmitted before — the skeleton, and nothing of the real text.
    /// </summary>
    /// <remarks>
    /// <para>Two assertions, and they are not the same test. The FILE being identical proves the
    /// read wrote nothing. The serialised <c>UploadRequest</c> being identical — through the run's
    /// own <c>Wire</c>, reached by reflection as <c>OnlyFourFieldsLeaveTests</c> reaches it — is the
    /// plan's byte-level property: view on and view off, the bytes a send would put on the wire are
    /// the same bytes. And the third line is the leak test proper: the answer this test just read
    /// CONTAINS the real names, and the wire does not.</para>
    /// </remarks>
    [Fact]
    public async Task AReadWritesNothing_AndTheSendStillTransmitsTheSkeleton()
    {
        var broken = await _git.HeadAsync();
        var fix = await FixAsync();
        var id = Seed(broken, fix);
        using (var db = RoundsDb.Open(_dir, Serilog.Core.Logger.None)!)
        {
            db.RecordKeep([new KeepDecision(id, Keep.Kept)]).Should().Be(1, "a kept pair is what a send offers");
        }

        var wireBefore = WireOfEveryKeptPair();
        var fileBefore = await File.ReadAllBytesAsync(Path.Combine(_dir, RoundsDb.FileName));

        var real = await AnswerAsync(id);

        real.Before.Source.Should().Contain("_items", "the fixture must really have put real text on the screen");
        var wireAfter = WireOfEveryKeptPair();
        var fileAfter = await File.ReadAllBytesAsync(Path.Combine(_dir, RoundsDb.FileName));

        fileAfter.Should().Equal(fileBefore, "a read must write nothing — not a row, not a column, not a stamp");
        wireAfter.Should().Be(wireBefore, "view on and view off, the serialised upload is the same bytes");
        wireAfter.Should().Contain("method_1").And.Contain("var_3", "the skeleton is what leaves");
        wireAfter.Should().NotContain("_items").And.NotContain("GetOrAdd").And.NotContain("Totals",
            "nothing the un-anonymised view showed may reach the wire");
    }

    /// <summary>The bytes a send would transmit for every kept pair, through the run's own mapping.</summary>
    private string WireOfEveryKeptPair()
    {
        using var db = RoundsDb.Open(_dir, Serilog.Core.Logger.None)!;
        var wire = typeof(UploadRun).GetMethod("Wire", BindingFlags.NonPublic | BindingFlags.Static)!;
        var pairs = db.Sendable(UploadRun.PerBatch).Select(pair => (UploadedPair)wire.Invoke(null, [pair])!);

        return JsonSerializer.Serialize(new UploadRequest([.. pairs]), ServerJsonContext.Default.UploadRequest);
    }
}
