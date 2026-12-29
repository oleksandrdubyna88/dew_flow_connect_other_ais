using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// One server URL has one token path, whatever spelling either side wrote.
/// </summary>
/// <remarks>
/// The vector below is SHARED with the extension: the panel writes the token file and the shim reads
/// it, and if the two normalise differently a person signs in successfully and is told they are not
/// signed in one second later — then signs in again, and it happens again.
/// </remarks>
public sealed class TeamServerAuthTests
{
    [Theory]
    // The pair that motivated this: the panel saves a trailing slash, a vendor row usually has none.
    [InlineData("https://coai.example.com", "https://coai.example.com/")]
    [InlineData("https://coai.example.com", "https://coai.example.com///")]
    // A default port is not part of the identity; the same server written both ways is one server.
    [InlineData("https://coai.example.com", "https://coai.example.com:443")]
    [InlineData("http://coai.example.com", "http://coai.example.com:80")]
    // Scheme and host are case-insensitive by the URL spec, so two spellings are one server.
    [InlineData("https://coai.example.com", "HTTPS://COAI.EXAMPLE.COM/")]
    // A path is part of the identity — a server can live under one.
    [InlineData("https://host/team", "https://host/team/")]
    public void OneServerHasOneFingerprintHoweverItIsSpelled(string a, string b) =>
        TeamServerAuth.Fingerprint(a).Should().Be(TeamServerAuth.Fingerprint(b));

    [Theory]
    // A NON-default port is part of the identity: two servers on one host are two servers.
    [InlineData("https://host", "https://host:8443")]
    [InlineData("https://host/a", "https://host/b")]
    [InlineData("https://host", "http://host")]
    public void DifferentServersHaveDifferentFingerprints(string a, string b) =>
        TeamServerAuth.Fingerprint(a).Should().NotBe(TeamServerAuth.Fingerprint(b));
}

/// <summary>Every exit the shim can take, and the sentence that belongs to it.</summary>
public sealed class RemoteAskTests
{

    [Fact]
    public void ATokenWrittenOwnerOnlyReportsNothingToWorryAbout()
    {
        var dir = Path.Combine(TempDir.Root, "coai-mode-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = TeamServerAuth.TokenPath(dir, "https://s");

            // On a filesystem that takes the mode this is silence; the warning path is what a CIFS
            // mount or a foreign-uid volume produces, and cannot be reproduced on this runner —
            // `IsOwnerOnly` is the seam that decides it, and it is asserted directly below.
            TeamServerAuth.WriteToken(path, "t").Should().BeEmpty();
            TeamServerAuth.IsOwnerOnly(path).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}

/// <summary>The adapter, and the claim file that makes a killed shim still cancellable.</summary>
public sealed class RemoteRuntimeTests
{
    private static ReviewerInvocation Build(string dataDir)
    {
        var output = Path.Combine(TempDir.Root, "coai-remote-" + Guid.NewGuid().ToString("N"));

        return new RemoteRuntime("codex", "https://coai.example.com/").Build(
            RoleCatalog.ArchitectureRole,
            "review this",
            output,
            Path.Combine(output, "schema.json"),
            output,
            new ReviewerSettings("codex") { Model = "m", DataDir = dataDir, Timeout = TimeSpan.FromMinutes(10) });
    }

    [Fact]
    public void TheVENDORSentIsTheOneTheSERVERKnowsNotTheRowsOwnId()
    {
        // The defect this exists to prevent: a row is named `<server>-<vendor>` so that two Team
        // servers each offering `codex` do not collide on one id — the id names the row, its usage
        // history and its vault key. But the SERVER only knows `codex`. Sending the row id would be
        // refused by every server, and the probe would report a vendor the server "does not offer",
        // which reads exactly like a typo.
        var output = Path.Combine(TempDir.Root, "coai-remote-" + Guid.NewGuid().ToString("N"));
        var invocation = new RemoteRuntime("remsoft-dev-codex", "https://coai.example.com", "codex").Build(
            RoleCatalog.ArchitectureRole, "review this", output, Path.Combine(output, "s.json"), output,
            new ReviewerSettings("remsoft-dev-codex") { Model = "m", DataDir = "/data" });

        var args = invocation.Request.Arguments.ToList();
        args[args.IndexOf("--vendor") + 1].Should().Be("codex");
        // The row keeps its own name everywhere else — the round files findings under it.
        invocation.Provider.Should().Be("remsoft-dev-codex");
    }

    [Fact]
    public async Task AClaimSurvivesSoAKilledShimCanStillBeCancelled()
    {
        var file = Path.Combine(TempDir.Root, "coai-claim-" + Guid.NewGuid().ToString("N") + ".job");
        try
        {
            RemoteRuntime.Claim(file, "https://coai.example.com/", "123-abc", "/data/servers/abc.token")
                .Should().BeEmpty("a written claim reports no failure");

            // The parent reads this after killing the child, because a killed process runs no
            // cleanup and this file is the only thing left that can stop the job.
            var claim = await RemoteRuntime.ReadClaimAsync(file, TestContext.Current.CancellationToken);
            claim.Server.Should().Be("https://coai.example.com");
            claim.JobId.Should().Be("123-abc");
            // It carries its own token path: the parent resolves the adapter from a vendor row, which
            // has no data directory in it, so a claim that could not authenticate itself would need
            // something its reader does not have.
            claim.TokenFile.Should().Be("/data/servers/abc.token");
        }
        finally
        {
            RemoteRuntime.Forget(file);
        }
    }
}

/// <summary>The registry: every place that had to learn the name.</summary>
public sealed class RemoteRegistryTests
{

    [Fact]
    public void ARemoteVendorGetsTheRemoteAdapterAndNotTheCodexOne()
    {
        // A remote row HAS a base URL — the Team server's — so without an arm before the base-URL
        // one, every Team server vendor resolved to a custom codex endpoint. This file's own
        // remarks predicted that split before the name existed.
        var vendor = new VendorIdentity("my-team", "remote", "https://coai.example.com");

        RuntimeResolution.NameOf(vendor).Should().Be("remote");
        RuntimeResolution.For(vendor).Should().BeOfType<RemoteRuntime>();
    }
}
