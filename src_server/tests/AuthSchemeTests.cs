using FluentAssertions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// What each identity provider's token is actually checked against.
/// </summary>
/// <remarks>
/// <para><b>These assert what is CONFIGURED, not what is enforced, and the difference is the whole
/// caveat.</b> This repository's own security rule says a delegated option is a request until its
/// effect has been observed, and nothing here presents a token and watches it refused — the handler,
/// the key resolution and Google's own metadata are all outside what a test in this process can
/// reach without a loopback OIDC document.</para>
/// <para>What they DO catch is the regression that produced the defect in the first place. Until
/// 2026-09-11 `Auth.cs` read <c>ValidateAudience = googleAudiences.Count > 0</c>: a configuration
/// mistake silently turning the check off rather than stopping the server. `StartupGuardTests` now
/// refuses that configuration, but a later edit could reintroduce the conditional and startup would
/// still succeed — codex raised exactly that on this change's plan round, and it is a different
/// question from today's exposure. This is the cheapest thing that answers it.</para>
/// <para>The gap that remains is written down with its trigger rather than implied: a token carrying
/// the wrong <c>aud</c>, answered 401, is owed before Google is enabled on any deployment.
/// <c>coai.remsoft.dev</c> has it disabled (the operator, 2026-09-11).</para>
/// </remarks>
public sealed class AuthSchemeTests
{
    private const string GoogleClientId = "1234.apps.googleusercontent.com";

    private static JwtBearerOptions OptionsFor(
        string scheme, bool googleEnabled = true, IReadOnlyCollection<string>? googleAudiences = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        Auth.AddSchemes(
            services,
            msTenant: "5f0d6c1a-2b3c-4d5e-8f90-a1b2c3d4e5f6",
            msAudiences: ["api://something"],
            googleEnabled: googleEnabled,
            googleAudiences: googleAudiences ?? [GoogleClientId],
            localKey: null,
            localEnabled: false);

        return services.BuildServiceProvider()
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(scheme);
    }

    [Fact]
    public void TheGoogleSchemeChecksWhoTheTokenWasMintedFor()
    {
        var google = OptionsFor("Google");

        google.TokenValidationParameters.ValidateAudience.Should().BeTrue(
            "a Google ID token is handed to every application a person signs into with Google, so "
            + "without this any third-party app a colleague ever used could present that colleague here");
        google.TokenValidationParameters.ValidAudiences.Should().Equal([GoogleClientId]);
    }

    [Fact]
    public void TheMicrosoftSchemeChecksTheSameThing()
    {
        // Not duplication: the Google defect existed because a decision made for Microsoft was never
        // carried across, and one of these two going quiet while the other holds is how that happens
        // again. They are asserted side by side for that reason.
        var microsoft = OptionsFor("Microsoft");

        microsoft.TokenValidationParameters.ValidateAudience.Should().BeTrue();
        microsoft.TokenValidationParameters.ValidAudiences.Should().Equal(["api://something"]);
    }
}
