using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// Who has signed in — the admin's roster of unexpired sessions, projected to three fields and
/// nothing else.
/// </summary>
/// <remarks>
/// Story 2.1 of <c>PLAN_team_usage_by_person.md</c>. The risk this endpoint carries is the one its
/// plan names first: a wrong admin check hands every colleague's email and activity to any caller.
/// So the first test is the refusal, and the shape test pins that nothing beyond the three fields
/// — no token, no session id, no creation or expiry — is on the wire.
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class PeopleTests
{

    private static string Dev => $"dev@{TeamServer.Domain}";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
