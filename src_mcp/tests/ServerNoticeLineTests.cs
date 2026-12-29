using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Notices;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The server's notice line is the extension's line — held as bytes, not as a resemblance.
/// </summary>
/// <remarks>
/// <para><b>Every expected string here was produced by node</b>, through the extension's compiled
/// <c>safeText</c> and <c>notificationLine</c> (2026-09-21, node 24), and copied in — never derived
/// from what the .NET code happened to return. A test whose expectation comes from the code under
/// test proves the code agrees with itself.</para>
/// <para>What these tests cannot do is drive the TypeScript serialiser: CI runs the .NET tests before
/// <c>npm ci</c>, and the plan forbids a shared list of vectors in words. So the LIVE agreement — 395
/// generated cases and four whole records, diffed byte for byte across both runtimes — was measured
/// by a scratch harness outside the repository on the day this was written (0 differences), and the
/// cases pinned below are the ones that carry a decision: each shape, each language, each place .NET
/// and JavaScript were measured to disagree before the port answered it.</para>
/// </remarks>
public sealed class ServerNoticeLineTests
{
    private const string Secret = "abcdefghijklmnopqrstuvwxyz0123456789";

    private static string U(int unit) => ((char)unit).ToString();

    private static string Safe(string value) => Redaction.SafeText(value, Redaction.TitleLimit);

    /// <summary>Every string field this record type has, filled — so the sweep below has something to sweep.</summary>
    private static ServerNotice EveryFieldFilled(string value) => new()
    {
        Utc = "2026-09-16T17:05:39.812Z",
        Class = "stand-down",
        Source = value,
        // NOT `value`, and the reason is worth the line. `Code` was in this sweep until
        // 2026-09-21, when a code-round finding made it a catalog entry: the extension groups
        // notices by `(code, subject)`, so a code carrying a round number or an error sentence
        // mints a new key every time and nothing ever coalesces. A secret can no longer BE a code,
        // which is stronger than redacting one — and the redaction of this field is still asserted,
        // by `EveryCodeSurvivesTheRedactorUntouched` over the whole catalog.
        Code = ServerNoticeCodes.Refused,
        Subject = value,
        Title = value,
        Detail = value,
        Cure = value,
        Action = value,
        Offered = value,
        Answer = value,
        Run = value,
        Repo = value,
        Branch = value,
        Session = value,
        Provider = value,
        Role = value,
        Pid = 37308,
        Seq = 10,
        Bound = 100,
        More = new Dictionary<string, object> { ["whatTheServerSent"] = value, ["n"] = 7 },
    };

    private static JsonElement Parsed(string line) => JsonDocument.Parse(line).RootElement.Clone();

    [Fact]
    public void NoStringFieldOfARecordReachesTheLine_CarryingASecret_IdentityFieldsIncluded()
    {
        // The extension's own first test, and the one that rejected the exemption for `source`,
        // `code` and `run`: a secret in EVERY string field, and none of it on the line. The fields are
        // read off the record type rather than named, so a field added next year is swept the day it
        // is added — the defect the plan round found in the plan's own first draft.
        var record = EveryFieldFilled($"something went wrong: Bearer {Secret}");

        var line = ServerNoticeLine.Of(record);

        line.Should().NotContain(Secret);
        line.Should().Contain("[redacted]");
        var strings = typeof(ServerNotice).GetProperties()
            .Where(p => p.PropertyType == typeof(string) && (string?)p.GetValue(record) is { } s && s.Contains(Secret))
            .Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..])
            .ToList();
        // FOURTEEN, and it was fifteen until 2026-09-21. `Code` left this sweep when a code-round
        // finding made it a catalog entry — a secret cannot BE a code now, so it cannot be planted
        // in one. The number is here at all because a sweep that found NO fields would pass
        // silently; lowering it by the one field that deliberately left is not the same as
        // lowering it because the sweep stopped working, which is why the reason is written down.
        strings.Should().HaveCountGreaterThanOrEqualTo(14, "the record must have string fields to sweep");
        var back = Parsed(line);
        foreach (var field in strings.Append("whatTheServerSent"))
        {
            back.GetProperty(field).GetString().Should().NotContain(Secret, $"{field} kept the secret");
        }
    }

    [Theory]
    [InlineData("Authorization: Bearer abcdefghijkl", "Authorization: [redacted] [redacted]")]
    [InlineData("https://user:pw@host/x", "https://[redacted]@host/x")]
    [InlineData("failed against https://someone:hunter2@coai.remsoft.dev/api", "failed against https://[redacted]@coai.remsoft.dev/api")]
    [InlineData("?api-version=2024-02-01", "?api-version=2024-02-01")]
    [InlineData("GET /models?api-version=2024-02-01&api_key=abcd1234efgh", "GET /models?api-version=2024-02-01&api_key=[redacted]")]
    [InlineData("?access_token=xyz", "?access_token=[redacted]")]
    [InlineData("password=letmein", "password=[redacted]")]
    [InlineData("api_key: abc123def456 and {\"client_secret\": \"s3cr3t-value\"} and PASSWORD = hunter2",
        "api_key: [redacted] and {\"client_secret\": \"[redacted]\"} and PASSWORD = [redacted]")]
    [InlineData("the cli said: sk-abcdefghijklmnop", "the cli said: sk-[redacted]")]
    [InlineData("the cli said: ghp_abcdefghijklmnop", "the cli said: ghp_[redacted]")]
    [InlineData("the cli said: gho_abcdefghijklmnop", "the cli said: gho_[redacted]")]
    [InlineData("the cli said: ghu_abcdefghijklmnop", "the cli said: ghu_[redacted]")]
    [InlineData("the cli said: ghs_abcdefghijklmnop", "the cli said: ghs_[redacted]")]
    [InlineData("the cli said: github_pat_abcdefghijklmnop", "the cli said: github_pat_[redacted]")]
    [InlineData("the cli said: xoxb-abcdefghijklmnop", "the cli said: xoxb-[redacted]")]
    [InlineData("Token abcdefgh", "Token [redacted]")]
    [InlineData("token=abcdefgh", "token=[redacted]")]
    [InlineData("x-auth-token: abcdefghijkl", "x-auth-token: [redacted]")]
    [InlineData("Your account org-0a1b2c3d4e5f6a7b <ak-9z8y7x6w5v4u3t2s> is suspended", "Your account org-[redacted] <ak-[redacted]> is suspended")]
    [InlineData("Your account org-0a1b_2c3d_4e5f <ak-9z8y-7x6w-5v4u> is suspended", "Your account org-[redacted] <ak-[redacted]> is suspended")]
    [InlineData("Your account org-0a1b2c3d4e5f_6a7b8c9d is suspended", "Your account org-[redacted] is suspended")]
    public void EachShape_IsRedactedExactlyAsTheExtensionRedactsIt(string given, string expected)
    {
        // `Authorization: Bearer …` comes back with TWO [redacted]: the bearer pattern takes the
        // value, then the labelled pass sees `Authorization: Bearer` and takes that too. The
        // extension's docstring claims the opposite; its code does this, and the code is the contract.
        Safe(given).Should().Be(expected);
    }

    [Fact]
    public void TheLineIsCompactJson_EndingInOneNewline_WithTheExtensionsNames()
    {
        var line = ServerNoticeLine.Of(new() { Utc = "2026-09-16T17:05:39.812Z", Class = "failure", Source = "coai-mcp", Code = "refused" });

        // Exactly node's 90 units for the same record.
        line.Should().Be("{\"utc\":\"2026-09-16T17:05:39.812Z\",\"class\":\"failure\",\"source\":\"coai-mcp\",\"code\":\"refused\"}\n");
    }
}
