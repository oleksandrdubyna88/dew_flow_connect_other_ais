using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The background start behind <c>initialize</c> (<c>todo/PLAN_an_idle_server_is_idle_and_starts_at_once.md</c>, D2):
/// a call waits for it without a thread and is served by what it built, a failure is a failure of its own type, a stop is
/// not one, and the sweeper beats only after a successful start. The real-binary order is
/// <see cref="TheServerAnswersInitializeAtOnceTests"/>.
/// </summary>
public sealed class StartingHostTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-starting-").Path;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_data, recursive: true);
        }
        catch (IOException) { }
    }

    private sealed class Boom() : Exception("the start broke");

    private PanelServiceHost Host() => new(
        name => name == "COAI_DATA_DIR" ? _data : null,
        VaultKeys.None("no vault in this test"),
        default,
        new Runners.Processes.ProcessLauncher(),
        Serilog.Core.Logger.None,
        Noticing.None,
        CancellationToken.None);

    [Fact]
    public async Task ACallDuringTheStart_WaitsForIt_AndIsServedByTheServiceItBuilt()
    {
        var host = Host();
        var gate = new TaskCompletionSource<PanelServiceHost>(TaskCreationOptions.RunContinuationsAsynchronously);
        var starting = StartingHost.Start(() => gate.Task, CancellationToken.None);

        var call = starting.CurrentAsync().AsTask();
        await Task.Delay(50);
        call.IsCompleted.Should().BeFalse("the service is not built yet");

        gate.SetResult(host);
        (await call).Should().BeSameAs(host.Current, "the call is served by the host the start built, per call");
        starting.Failed.Should().BeFalse();
    }
}
