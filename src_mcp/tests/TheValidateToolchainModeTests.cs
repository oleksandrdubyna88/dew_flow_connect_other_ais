using System.Text.Json;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>--validate-toolchain &lt;repo&gt; [--base &lt;sha&gt;] [--head &lt;sha&gt;]</c> (epoch 3 E4 s7 t1): one JSON object on stdout, exit 0 for a resolved toolchain, 1 for <c>not_configured</c> and <c>toolchain_refused</c>, 65 for a wrong argument, never 64; the mode starts no step, reads no
/// file of the working tree and writes nothing. Real git, a fixture repository of each stack, and a launcher that writes down every process the mode starts.
/// </summary>
[Collection("console-out")]
public sealed class TheValidateToolchainModeTests : IAsyncLifetime
{

    private readonly Recording _launcher = new();

    private readonly TempDir _data = TempDir.For("coai-vt-data-");

    private TempGitRepo _repo = null!;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_repo is not null)
        {
            await _repo.DisposeAsync();
        }

        _data.Dispose();
    }

    private sealed class Recording : IProcessLauncher
    {
        private readonly ProcessLauncher _real = new();

        public List<ProcessRequest> Started { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            lock (Started)
            {
                Started.Add(request);
            }

            return _real.RunAsync(request, ct);
        }
    }

    private async Task<string> Repo(params (string Path, string Text)[] files)
    {
        _repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-vt-");
        foreach (var (path, text) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_repo.Path, path))!);
            await _repo.WriteAsync(path, text);
        }

        await _repo.CommitAsync("base");

        return await _repo.HeadAsync();
    }

    private async Task<(int Code, string Out, string Err)> RunAsync(params string[] args)
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = await ValidateToolchainMode.RunAsync(["--validate-toolchain", .. args], name => null, _data.Path, _launcher, output, errors.Add, TestContext.Current.CancellationToken);

        return (code, output.ToString(), string.Join('\n', errors));
    }

    private static JsonElement Parse(string text) => JsonDocument.Parse(text).RootElement.Clone();

    private static string[] Steps(JsonElement project) => [.. project.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("name").GetString()!)];

    private static string[] Argv(JsonElement step) => [.. step.GetProperty("argv").EnumerateArray().Select(item => item.GetString()!)];
}
