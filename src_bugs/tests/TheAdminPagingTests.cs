using System.Net;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// Paging, which is keyset — and the arithmetic that made it so.
/// </summary>
/// <remarks>
/// <para><b>Why not `OFFSET`.</b> An offset is not insert-stable: issuing a key between the first
/// page and the second shifts every boundary after it, so a row is duplicated or hidden.
/// <see cref="StabilityAcrossAnInsert"/> is that exact sequence, and it is the test an offset
/// implementation cannot pass — with `skip=2` the second page would answer the row already seen.
/// On a table of tens of rows the performance argument for keyset never applies; correctness does.
/// </para>
/// <para><b>An illegal value is a 400 naming what was legal, never a silent clamp.</b> A clamp
/// answers a question nobody asked and hides the caller's bug until it matters. `limit=0` in
/// particular does not mean "everything" — a limit nobody can exceed is how a listing endpoint
/// quietly becomes a full-table read.</para>
/// <para><b>`total` is on the keys page and not on the audit</b>, and both halves are asserted on
/// the raw bytes: `api_keys` is tens of rows so counting is free, while the audit is bounded at
/// 50 000 and counting it on every page would scan the table while holding the corpus gate.</para>
/// </remarks>
[Collection("the-server")]
public sealed class TheAdminPagingTests
{
    private const string AdminKey = "an-administrators-key";

    /// <summary>Issues a key at a known instant, so "newest" means something.</summary>
    private static async Task<TheAdminRoutesTests.Issued> Issued(
        BugsServer server, HttpClient http, string note, int minutes)
    {
        server.Clock.Set(new DateTimeOffset(2026, 9, 17, 10, minutes, 0, TimeSpan.Zero));

        return await TheAdminRoutesTests.Issue(http, note);
    }

    private static async Task<string> Body(HttpClient http, string route)
    {
        var reply = await http.GetAsync(route, TestContext.Current.CancellationToken);
        reply.StatusCode.Should().Be(HttpStatusCode.OK, $"{route} must answer");

        return await reply.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
