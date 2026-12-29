using System.Reflection;
using CoaiMcp.Core;
using CoaiMcp.Core.Collecting;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the code gate of epic E1 asked for: one entry point that skips no guard, a preparation that overlaps its git calls and
/// answers within a deadline, a sentence for every state a plan can be dirty in, and the small shared helpers.
/// </summary>
public sealed class TheCodeGateFixesTests : IAsyncLifetime
{
    private readonly ProcessLauncher _launcher = new();
    private TempGitRepo _repo = null!;
    private string _sha = string.Empty;

    public async ValueTask InitializeAsync()
    {
        _repo = await TempGitRepo.InitAsync(_launcher, "coai-gate-fix-");
        await _repo.GitAsync("config", "core.autocrlf", "false");
        await _repo.WriteAsync("plan.md", "hello plan\n");
        await _repo.CommitAsync("a plan");
        _sha = await _repo.HeadAsync();
    }

    public async ValueTask DisposeAsync() => await _repo.DisposeAsync();

    [Theory]
    [InlineData("key.pem.", "*.pem")]
    [InlineData("secrets/id_rsa. ", "id_rsa*")]
    [InlineData("config\\server.PEM...", "*.pem")]
    [InlineData(".env. .", ".env*")]
    public void ACredentialNameWithTrailingDotsOrSpaces_IsStillACredentialName(string path, string shape)
    {
        // Windows ignores trailing dots and spaces in a file name, so `key.pem.` IS `key.pem` there.
        CredentialFiles.WhichPattern(path).Should().Be(shape);
    }
}
