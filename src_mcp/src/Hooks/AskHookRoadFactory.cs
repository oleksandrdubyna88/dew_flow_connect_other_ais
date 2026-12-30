using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;

namespace CoaiMcp.Hooks;

/// <summary>Makes the production answer road: settings from the layered configuration, the one launcher, the vault read when a row needs it.</summary>
internal static class AskHookRoadFactory
{
    public static Task<IAskHookRoad> ForThisMachineAsync(AskHookRun run, Action<string> note, TimeProvider clock, CancellationToken ct)
    {
        var configuration = run.Configuration;
        var settings = PanelSettings.FromEnvironment(configuration);
        var launcher = new ProcessLauncher();
        var dataDir = PanelSettings.DataDirectoryFor(run.Env);
        var store = new QuestionWindowStore(settings.DataDir, clock);
        // One notice is one synchronous append: a one-shot process has no writer thread to drain (NoticeWriter), and the silent notice writer writes nothing.
        var notices = new AskHookNotices(notice => ServerNotices.Append(dataDir, notice), store, clock);
        var consultants = new AskHookConsultants(
            settings, launcher, token => KeyVault.ForThisMachine(launcher, run.Env).ReadFromConfigurationAsync(configuration, token), Serilog.Core.Logger.None, run.Env);

        return Task.FromResult<IAskHookRoad>(
            new AskHookRoad(new RolePrompts(settings.DataDir), settings.TranscriptHome, consultants, notices, run.WorkingDirectory, settings.DataDir, note));
    }
}
