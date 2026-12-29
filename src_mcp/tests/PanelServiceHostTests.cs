using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Settings edited in the panel must reach the NEXT round, not the next restart.
/// </summary>
/// <remarks>
/// The gap was invisible from both ends: the panel saves instantly and says so, the server had
/// already read the file, and nothing anywhere reported a setting that had not applied. The
/// operator diagnosed it from the symptom alone — "maybe they only apply after a restart" — which
/// is exactly the kind of question a product should never make anyone ask.
/// </remarks>
public sealed class PanelServiceHostTests : IDisposable
{
    private readonly string _dataDir = TempDir.For("coai-host-").Path;
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    private string SettingsPath => Path.Combine(_dataDir, SettingsFile.Name);

    private string? Env(string name) => name == "COAI_DATA_DIR" ? _dataDir : null;

    private PanelServiceHost NewHost(CancellationToken hostStopping = default) =>
        new(Env, VaultKeys.None("no vault in this test"), default, new ProcessLauncher(), _log, Noticing.None, hostStopping);

    private void WriteVendors(string json) =>
        File.WriteAllText(SettingsPath, $$"""{"COAI_VENDORS": {{System.Text.Json.JsonSerializer.Serialize(json)}}}""");

    public void Dispose() => Directory.Delete(_dataDir, recursive: true);

    [Fact]
    public void AVendorAddedInThePanel_ReachesTheNextCall_WithoutRestartingTheServer()
    {
        WriteVendors("""[{"id":"codex","runtime":"codex","model":"","baseUrl":""}]""");
        var host = NewHost();
        host.Current.Should().NotBeNull();

        // The person adds gemini in the sidebar; the panel rewrites the file underneath us.
        Touch(() => WriteVendors(
            """[{"id":"codex","runtime":"codex","model":"","baseUrl":""},{"id":"gemini","runtime":"gemini","model":"","baseUrl":""}]"""));

        Providers(host).Should().BeEquivalentTo(["codex", "gemini"]);
    }

    /// <summary>
    /// The host's stopping token reaches EVERY service it builds (decision D4) — the first
    /// and the one rebuilt when the settings change — so a round's cancellation can be told a host stop from a withdrawal.
    /// </summary>
    [Fact]
    public void TheHost_HandsItsStopToEveryServiceItBuilds()
    {
        WriteVendors("""[{"id":"codex","runtime":"codex","model":"gpt-5.6-terra","baseUrl":""}]""");
        using var stopping = new CancellationTokenSource();
        var host = NewHost(stopping.Token);
        var first = host.Current;

        Touch(() => WriteVendors("""[{"id":"codex","runtime":"codex","model":"gpt-5.6-mini","baseUrl":""}]"""));
        var rebuilt = host.Current;

        rebuilt.Should().NotBeSameAs(first, "the settings changed, so a service was rebuilt");
        first.HostStopping.Should().Be(stopping.Token);
        rebuilt.HostStopping.Should().Be(stopping.Token, "a rebuild must not drop the host's token");
    }

    /// <summary>
    /// Issue #1153: a window wrote one data folder while the server read another, and nothing said which file the server read. The
    /// service names its settings file, the writer's stamp and the time, and a reload names the new file's.
    /// </summary>
    [Fact]
    public void TheService_NamesTheSettingsFileItWasBuiltFrom_AndAReloadNamesTheNewOne()
    {
        var host = NewHost();
        host.Current.Settings.SettingsSource.Should().BeEquivalentTo(new { Path = SettingsPath, State = "missing", WrittenBy = "", WrittenUtc = "" });
        host.Current.Settings.SettingsSource.Sentence().Should().Contain($"no settings file at {SettingsPath}");

        Touch(() => File.WriteAllText(SettingsPath, """{"COAI_WRITTEN_BY": "2.3.0"}"""));
        var first = host.Current.Settings.SettingsSource;
        first.Should().BeEquivalentTo(new { Path = SettingsPath, State = "read", WrittenBy = "2.3.0" });
        first.WrittenUtc.Should().MatchRegex(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$");
        first.Sentence().Should().Contain($"settings file {SettingsPath}, written by extension 2.3.0 at {first.WrittenUtc}");

        Touch(() => File.WriteAllText(SettingsPath, """{"COAI_WRITTEN_BY": "2.6.0"}"""));
        host.Current.Settings.SettingsSource.WrittenBy.Should().Be("2.6.0", "a reload carries the facts of the file it read");
    }

    private static IEnumerable<string> Providers(PanelServiceHost host) =>
        host.Current.Settings.Providers.Select(p => p.Provider);

    /// <summary>
    /// E3 S2 (C14, gate G3): `Current` is read by twenty callers on every tool call and by the sweeper's beat, so a rebuild
    /// that throws must never reach them — it answers with the last good settings under the OLD stamp, and each later call
    /// tries again until the cause is gone.
    /// </summary>
    [Fact]
    public void CurrentNeverThrows_WhenTheRebuildThrows()
    {
        WriteVendors("""[{"id":"codex","runtime":"codex","model":"gpt-5.6-terra","baseUrl":""}]""");
        var host = NewHost();
        var sessions = Directory.CreateDirectory(Path.Combine(_dataDir, "sessions")).FullName;
        var bad = Path.Combine(sessions, "session-bad.json");
        File.WriteAllText(bad, """{"state":null,"rounds":[]}"""); // a session the startup sweep cannot survive
        Touch(() => WriteVendors("""[{"id":"codex","runtime":"codex","model":"gpt-5.6-mini","baseUrl":""}]"""));

        var first = Record.Exception(() => host.Current);
        var second = Record.Exception(() => host.Current);

        first.Should().BeNull("a rebuild that throws is answered with the last good settings");
        second.Should().BeNull("and so is the retry on the next call, while the cause is still there");
        File.Delete(bad);
        CodexModel(host).Should().Be("gpt-5.6-mini", "the next call after the cause is gone shows the new file");
    }

    /// <summary>
    /// The busy path on EVERY OS, through the host's read seam (the arm above holds a real file and is Windows'): a read that fails with a sharing violation
    /// (HResult 0x80070020) keeps the last good settings, says so ONCE for that stamp however many calls ask, and sees the new file as soon as the read recovers.
    /// </summary>
    [Fact]
    public void ABusyRead_KeepsTheLastGoodSettings_SaysSoOncePerStamp_AndRecovers()
    {
        WriteVendors("""[{"id":"codex","runtime":"codex","model":"gpt-5.6-terra","baseUrl":""}]""");
        var busy = false;
        var events = new List<Serilog.Events.LogEvent>();
        var host = new PanelServiceHost(
            Env, VaultKeys.None("no vault in this test"), default, new ProcessLauncher(),
            new Serilog.LoggerConfiguration().WriteTo.Sink(new CapturedEvents(events)).CreateLogger(), Noticing.None,
            path => busy ? throw new IOException("The process cannot access the file because it is being used by another process.", unchecked((int)0x80070020)) : File.ReadAllText(path));
        Touch(() => WriteVendors("""[{"id":"codex","runtime":"codex","model":"gpt-5.6-mini","baseUrl":""}]"""));
        busy = true;

        var whileBusy = new[] { CodexModel(host), CodexModel(host), CodexModel(host) };

        whileBusy.Should().OnlyContain(model => model == "gpt-5.6-terra", "a file its writer holds is not a file with no settings in it");
        events.Count(e => e.Level == Serilog.Events.LogEventLevel.Warning && e.RenderMessage().Contains("held open by its writer")).Should().Be(1,
            "the retry is on every call, so the warning is one per stamp");
        busy = false;
        CodexModel(host).Should().Be("gpt-5.6-mini", "the stamp did not move, so the first call after the read recovers sees the new file");
    }

    private sealed class CapturedEvents(List<Serilog.Events.LogEvent> into) : Serilog.Core.ILogEventSink
    {
        public void Emit(Serilog.Events.LogEvent logEvent) => into.Add(logEvent);
    }

    // ---------- a settings read that failed ----------

    private sealed record Heard(List<Serilog.Events.LogEvent> Events, List<CoaiMcp.Core.Notices.ServerNotice> Notices)
    {
        public Serilog.ILogger Log { get; } = new Serilog.LoggerConfiguration().WriteTo.Sink(new CapturedEvents(Events)).CreateLogger();

        public Noticing Noticing => new(notice => { Notices.Add(notice); return true; }, Log);

        /// <summary>The Warnings that say the file could not be read — the note, not the retry's own line.</summary>
        public IReadOnlyList<string> Notes() =>
            [.. Events.Where(e => e.Level == Serilog.Events.LogEventLevel.Warning).Select(e => e.RenderMessage()).Where(m => m.Contains("could not be read"))];

        public IReadOnlyList<CoaiMcp.Core.Notices.ServerNotice> NoticesOfTheNote() =>
            [.. Notices.Where(n => ((n.Detail?.Length > 0 ? n.Detail : n.Title) ?? string.Empty).Contains("could not be read"))];
    }

    private static Heard NewHeard() => new([], []);

    private const string BusyHuman = """{"COAI_MAX_CONCURRENCY":"7"}""";

    private static string SentenceOf(CoaiMcp.Core.Notices.ServerNotice notice) => (notice.Detail?.Length > 0 ? notice.Detail : notice.Title) ?? string.Empty;

    /// <summary>
    /// The first read at start is busy while the file holds the operator's own value (a concurrency of 7). A failed read gives the shipped defaults, so
    /// the service runs on them — and, because the stamp is NOT recorded for a read that gave nothing, the first call after the file
    /// can be read gives the operator's own values (F25: the stamp used to be taken before the first read, so the defaults stayed for good).
    /// </summary>
    [Fact]
    public void ABusyReadAtStart_IsReadAgain_AndTheValuesAreTheOperatorsOnceItReads()
    {
        File.WriteAllText(SettingsPath, BusyHuman);
        var heard = NewHeard();
        var busy = true;
        var host = new PanelServiceHost(
            Env, VaultKeys.None("no vault in this test"), default, new ProcessLauncher(), heard.Log, heard.Noticing,
            path => busy ? throw new IOException("in use by another process", unchecked((int)0x80070020)) : File.ReadAllText(path));

        var first = host.Current;
        var whileBusy = new[] { first, host.Current, host.Current };

        whileBusy.Should().OnlyContain(service => ReferenceEquals(service, first), "one service per stamp, not one per call");
        first.Settings.GlobalConcurrency.Should().Be(3, "a read that gave nothing runs on the shipped defaults");
        heard.Notes().Should().ContainSingle("the note is said once, however many calls ask");
        var notice = heard.NoticesOfTheNote().Should().ContainSingle().Subject;
        notice.Code.Should().Be("unrecognised-setting");
        notice.Class.Should().Be("stand-down");
        notice.Subject.Should().Be(Path.GetFullPath(SettingsPath));
        var sentence = heard.Notes().Single();
        sentence.Should().Contain(SettingsPath).And.Contain("held open by its writer").And.Contain("is at its default");
        SentenceOf(notice).Should().Contain(SettingsPath).And.Contain("held open by its writer");

        busy = false;
        var after = host.Current.Settings;

        after.GlobalConcurrency.Should().Be(7, "the file can be read now, and it says 7");
    }

    public static TheoryData<string, bool> UnusableFiles() => new()
    {
        { "not json", false }, { "not json", true },
        { "an empty file", false }, { "an empty file", true },
        { "an array", false }, { "an array", true },
        { "a denied read", false }, { "a denied read", true },
    };

    private static string CodexModel(PanelServiceHost host) =>
        host.Current.Settings.Providers.FirstOrDefault(p => p.Provider == "codex")?.Model ?? "(no codex row)";

    private void Touch(Action write)
    {
        write();
        File.SetLastWriteTimeUtc(SettingsPath, DateTime.UtcNow.AddSeconds(1));
    }
}
