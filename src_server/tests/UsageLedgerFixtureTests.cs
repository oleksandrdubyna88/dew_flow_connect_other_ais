using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Tests;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The ledger lines the deployed Team server actually WRITES — three of them, copied from its live
/// <c>usage.jsonl</c> on 2026-10-10 and redacted (story 1.2 of <c>research/PLAN_every_round_is_counted.md</c>).
/// </summary>
/// <remarks>
/// <para>One <c>ok</c>, one withdrawal the server wrote as <c>TimedOut</c> with zero tokens (8.4 s — the client
/// gave up, the vendor was not slow; <c>ProcessLauncher</c> marks it <c>Cancelled</c> and <c>ReviewerExecutor</c>
/// read only <c>TimedOut</c> until story 3.2), one <c>RateLimited</c>. They are history, not a shape this suite
/// composed: a reader change in E3 is tested against what is on disk, and the three defects E3 fixes are visible in
/// them — no cached or reasoning count, no usage note, a withdrawal filed as a timeout. The withdrawal test below
/// holds the deployed bytes beside what THIS server now writes for the same event (<c>WithdrawnJob</c>).</para>
/// <para><b>The repository is public.</b> Every line keeps only the ledger's own keys, its one address is a
/// placeholder, nothing in it names a host, and no string field holds anything shaped like a credential — the
/// E1 code round found that an allow-listed free-text field (<c>usageNote</c>, <c>costNote</c>) would have let a
/// <c>Bearer …</c>, an <c>sk-…</c> key or a JWT through the first three guards. The tests below hold all four for
/// every file in the folder, so a fourth fixture pasted from the live ledger is refused until it is redacted the
/// same way.</para>
/// </remarks>
public sealed partial class UsageLedgerFixtureTests
{
    /// <summary>The one address a fixture may carry, standing where the person's email was.</summary>
    internal const string Placeholder = "person@example.invalid";

    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "usage");

    public static TheoryData<string> Fixtures =>
        [.. Directory.EnumerateFiles(Folder, "*.jsonl").Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    private static IReadOnlyList<string> Lines(string file) =>
        [.. File.ReadAllLines(Path.Combine(Folder, file)).Where(line => line.Trim().Length > 0)];

    [GeneratedRegex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b")]
    private static partial Regex Ipv4();

    /// <summary>A label, a dot, two or more letters — a host name's shape; a model id's <c>5.6</c> is digits after the dot and does not match.</summary>
    [GeneratedRegex(@"\b[a-z0-9-]+\.[a-z]{2,}\b", RegexOptions.IgnoreCase)]
    private static partial Regex HostLike();

    [GeneratedRegex(@"\b(?:Bearer|Basic)\s+[A-Za-z0-9+/=_.\-]{8,}", RegexOptions.IgnoreCase)]
    private static partial Regex HttpCredential();

    [GeneratedRegex(@"\b(?:sk-[A-Za-z0-9_\-]{8,}|ghp_[A-Za-z0-9]{8,}|github_pat_[A-Za-z0-9_]{8,})")]
    private static partial Regex KeyPrefix();

    [GeneratedRegex(@"\beyJ[A-Za-z0-9_\-]{4,}\.[A-Za-z0-9_\-]{4,}\.[A-Za-z0-9_\-]{4,}")]
    private static partial Regex Jwt();

    [GeneratedRegex(@"[A-Za-z0-9+/_\-]{32,}")]
    private static partial Regex LongRun();

    [GeneratedRegex(@"^[a-z0-9]+(?:[.\-][a-z0-9]+)+$")]
    private static partial Regex ModelIdShape();
}
