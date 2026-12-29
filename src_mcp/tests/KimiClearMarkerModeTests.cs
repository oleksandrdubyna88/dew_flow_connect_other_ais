using System.Text.Json;
using CoaiMcp.Acp;
using CoaiMcp.Runners.Files;
using CoaiMcp.Runners.Kimi;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --kimi-clear-marker &lt;path&gt;</c> (DL9, S-K18; A3 §7): the card's button deletes ONE survivor marker, only when every process it names is gone, and signals nothing. Exit codes are
/// fixed — 0 cleared or absent, 65 a path that is not a marker under the lock root, 75 a member still runs, 74 a member or the file cannot be checked — and never 64.
/// </summary>
public sealed class KimiClearMarkerModeTests : IDisposable
{
    private static readonly DateTime Started = new(2026, 10, 16, 8, 0, 0, DateTimeKind.Utc);

    private readonly TempDir _dir = TempDir.For("clear-marker-");
    private readonly List<string> _notes = [];
    private readonly StringWriter _stdout = new();

    private string Root => _dir.At("locks");

    private string MarkerPath => Path.Combine(Root, "0123456789abcdef.survivors.json");

    public void Dispose() => _dir.Dispose();

    private static ProcessIdentity Member(int pid) => new(pid, Started);

    private static KimiSurvivorMarkerDto Running(params ProcessIdentity[] tree) =>
        new(new ReaderMarkerDto(ReaderPhases.Running, 424242, Started, DateTimeOffset.UtcNow, tree), "/owned/kimi-root", "/people/sign-in");

    private static KimiSurvivorMarkerDto Spawning() =>
        new(new ReaderMarkerDto(ReaderPhases.Spawning, 424242, Started, DateTimeOffset.UtcNow), "/owned/kimi-root", "/people/sign-in");

    private Task<int> RunAsync(string[] args, Func<ProcessIdentity, Liveness>? liveness = null, Func<KimiPresence>? presence = null) =>
        KimiClearMarkerMode.RunAsync(args, _notes.Add, _stdout, Root, liveness ?? (_ => new Liveness.Gone("no such process")), presence ?? (() => new KimiPresence.NoKimi()));

    private string Notes => string.Join("\n", _notes);

    private JsonElement Report() => JsonDocument.Parse(_stdout.ToString().Trim()).RootElement.Clone();

    // ---------- the marker's OWNER: a live turn's marker is never cleared, whatever its members say ----------

    private static Func<ProcessIdentity, Liveness> OwnerIs(Liveness owner, Liveness others) => member => member.Pid == 424242 ? owner : others;

    // ---------- 65: a request fault; nothing is deleted ----------

    [Fact]
    public async Task NoPath_OrAPathOutsideTheLockRoot_Exits65_DeletesNothing()
    {
        Directory.CreateDirectory(Root);
        var decoy = _dir.At("0123456789abcdef.survivors.json");
        KimiSurvivorMarker.Write(decoy, Running(Member(424243)));
        var elsewhere = Path.Combine(_dir.At("other-locks"), "0123456789abcdef.survivors.json");
        KimiSurvivorMarker.Write(elsewhere, Running(Member(424243)));
        var notAMarkerName = Path.Combine(Root, "notes.txt");
        File.WriteAllText(notAMarkerName, "keep me");
        var inASubfolder = Path.Combine(Root, "sub", "0123456789abcdef.survivors.json");
        KimiSurvivorMarker.Write(inASubfolder, Running(Member(424243)));

        var exits = new[]
        {
            await RunAsync(["--kimi-clear-marker"]),
            await RunAsync(["--kimi-clear-marker", "--something"]),
            await RunAsync(["--kimi-clear-marker", decoy]),
            await RunAsync(["--kimi-clear-marker", elsewhere]),
            await RunAsync(["--kimi-clear-marker", notAMarkerName]),
            await RunAsync(["--kimi-clear-marker", inASubfolder]),
            await RunAsync(["--kimi-clear-marker", Path.Combine(Root, "..", "0123456789abcdef.survivors.json")]),
        };

        exits.Should().AllBeEquivalentTo(65, "exit was 64 — a known mode never answers 64");
        new[] { decoy, elsewhere, notAMarkerName, inASubfolder }.Should().OnlyContain(path => File.Exists(path), "the clear mode deleted a file outside the Kimi lock root");
        Notes.Should().Contain("needs <path>").And.Contain("is not a Kimi survivor marker under");
    }

    private string SignIn() => Directory.CreateDirectory(_dir.At("people", "sign-in")).FullName;
}
