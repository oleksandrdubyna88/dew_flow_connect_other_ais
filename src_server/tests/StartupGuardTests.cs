using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The states this server refuses to start in. Each one would otherwise start, report healthy, and
/// answer 401 or 403 to everything with nothing in the log connecting the two.
/// </summary>
public sealed class StartupGuardTests
{
    private static readonly List<string> Company = ["example.com"];

    private static Action Guard(
        string? tenant = null,
        IReadOnlyCollection<string>? audiences = null,
        bool google = false,
        IReadOnlyCollection<string>? googleAudiences = null,
        string? localKey = "coai-server-test-signing-key-32b!!",
        IReadOnlyCollection<string>? domains = null,
        bool allowAny = false,
        string? dataDir = null,
        int ttlDays = 7) =>
        () => Startup.Guard(
            tenant,
            audiences ?? [],
            google,
            googleAudiences ?? [],
            !string.IsNullOrWhiteSpace(localKey),
            localKey,
            domains ?? Company,
            allowAny,
            dataDir ?? TempDir.For("coai-guard-").Path,
            ttlDays);

    [Fact]
    public void AnEmptyDomainList_RefusesUnlessTheOverrideIsExplicit()
    {
        Guard(domains: []).Should().Throw<InvalidOperationException>()
            .WithMessage("*AllowedDomains is empty*");

        Guard(domains: [], allowAny: true).Should().NotThrow(
            "running without a boundary is allowed, but only as a decision somebody wrote down");
    }

    /// <summary>
    /// Stricter than the vault server, and this is the reason: without an audience, ANY token from
    /// the tenant — including one minted for a different application entirely — would buy a
    /// seven-day pass to the company's paid subscriptions.
    /// </summary>
    /// <remarks>Raised on this story's plan round; the app registration exists from day one.</remarks>
    [Fact]
    public void AMicrosoftTenantWithNoAudience_RefusesToStart()
    {
        Guard(tenant: "5f0d6c1a-2b3c-4d5e-8f90-a1b2c3d4e5f6").Should().Throw<InvalidOperationException>()
            .WithMessage("*Audiences is empty*");

        // `localKey: null` is the point of this line rather than noise: a real provider and the
        // local scheme together are refused by the guard below, so leaving the helper's default
        // key here would pass for the wrong reason.
        Guard(tenant: "5f0d6c1a-2b3c-4d5e-8f90-a1b2c3d4e5f6", audiences: ["api://something"], localKey: null)
            .Should().NotThrow();
    }

    [Fact]
    public void TheLocalSchemeBesideARealProvider_RefusesToStart()
    {
        Guard(tenant: "5f0d6c1a-2b3c-4d5e-8f90-a1b2c3d4e5f6", audiences: ["api://something"])
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*alongside a real identity provider*");

        // Audiences given, and they have to be: since 2026-09-11 a Google-enabled server with none
        // is refused BEFORE this check, so without them this half would pass on the wrong sentence —
        // and its subject is the local scheme beside a REAL provider, which a misconfigured one is
        // not. The same reason the Microsoft half above carries its audiences.
        Guard(google: true, googleAudiences: ["1234.apps.googleusercontent.com"])
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*alongside a real identity provider*");
    }
}
