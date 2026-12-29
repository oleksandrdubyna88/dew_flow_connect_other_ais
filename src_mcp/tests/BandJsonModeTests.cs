using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --band-json</c> (v2 E3.S4, <c>v2/architecture/extension.md</c> §6 and §10 row 5): ONE JSON object
/// <c>{phrases[], consultations[], failures[]</c>}, read from the local data folder, for the Claude mod's 5 s tick.
/// </summary>
/// <remarks>
/// <para>A reader: it opens no home, no lock and no network, and never makes the data directory (the missing-root
/// classification is <c>AReaderModeNeverMakesTheDataDirectoryTests</c>, which lists the mode). It answers 0 with the object, an
/// EMPTY one for a folder with nothing in it; a wrong argument is 65, and the mode never exits 64 — 64 is "never heard of the
/// mode", how the mod would take an old binary.</para>
/// <para>The phrases are the person's, and they live in VS Code's user settings (<c>coai.phrases</c>); the server has no copy and
/// no reader of that file, so the list is empty from here — a statement these tests pin, so a phrase source that appears
/// later is a decision and not a drift.</para>
/// </remarks>
[Collection("console-out")]
public sealed class BandJsonModeTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly string _data = TempDir.For("coai-band-json-").Path;
    private readonly string? _dirWas = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly string? _sideWas = Environment.GetEnvironmentVariable("COAI_DATA_SIDE");

    public BandJsonModeTests()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _data);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", null);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dirWas);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", _sideWas);
        Directory.Delete(_data, recursive: true);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = BandJsonMode.Run(args, name => name == "COAI_DATA_DIR" ? _data : null, output, errors.Add, new FixedClock(Now));

        return (code, output.ToString(), string.Join('\n', errors));
    }

    private JsonElement Band()
    {
        var (code, said, err) = Run("--band-json");
        code.Should().Be(0, err);
        said.TrimEnd('\n').Should().NotContain("\n", "ONE object, on one line — the whole interface is stdout");

        return JsonDocument.Parse(said).RootElement.Clone();
    }

    private static string Stamp(TimeSpan ago) => ConsultationStore.Stamp(Now.UtcDateTime - ago);

    private void Consultation(string status, TimeSpan ago, string repo = "D:/repo") =>
        new ConsultationStore(_data).Write(new ConsultationRecord(
            ConsultationStore.NewId(), $"repo:{repo}", "claude", "s1", repo, "feat/x", "sha", "codex", "gpt-6", "codex",
            ConsultationMemories.VendorRemembers, 5, Stamp(ago + TimeSpan.FromMinutes(1)))
        {
            Status = status,
            UpdatedUtc = Stamp(ago),
        });

    private void Question(string status, TimeSpan ago) =>
        new QuestionConsultStore(_data).Write(new QuestionConsultRecord(
            QuestionConsultStore.NewId(), "caller-1", "claude", "no-session", "D:/repo", "main", "sha", "Which shape?", Stamp(ago + TimeSpan.FromMinutes(1)))
        {
            Status = status,
            UpdatedUtc = Stamp(ago),
        });

    private void Notice(string @class, TimeSpan ago, string title = "it broke") =>
        ServerNotices.Append(
            ResolvedDataDir.For(_data),
            new ServerNotice
            {
                Utc = ServerNotice.Iso(Now - ago),
                Class = @class,
                Source = "test",
                Code = ServerNoticeCodes.Crash,
                Title = title,
                Detail = "the detail",
                Cure = "look at the log",
            });
}
