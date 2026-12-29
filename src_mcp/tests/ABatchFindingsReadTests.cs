using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Reading MANY rounds' findings in one process — the read behind a bulk export.
/// </summary>
/// <remarks>
/// <para>The extension used to spawn this binary once per round. Five hundred selected rounds were
/// five hundred processes, four at a time; they are one now.</para>
/// <para><b>Why <c>--findings-many</c> is its own <c>args[0]</c> and not a flag on
/// <c>--findings</c>.</b> A server that predates the mode must REFUSE it legibly. Given
/// <c>--findings --keys-file …</c> an older binary accepts <c>--findings</c>, finds no
/// <c>--session</c>, and exits 69 — "no such round, its findings were never recorded" — which a
/// client renders faithfully as a round that recorded nothing, and a whole export would have
/// declared every selected round empty. An unknown <c>args[0]</c> exits 64, which is the only code
/// meaning "this binary is too old" and the only one the client falls back on.</para>
/// </remarks>
[Collection("console-out")]
public sealed class ABatchFindingsReadTests : IDisposable
{
    private readonly string _dir = Path.Combine(TempDir.Root, "coai-many-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly Serilog.ILogger _log = Serilog.Core.Logger.None;

    private static SessionState Session(string id) =>
        new(id, "D:/repo", "feat/x", new PanelConfig()) { Stage = Stage.CodeReview };

    private static Finding Found(string title) =>
        new(Severity.Major, Category.Reliability, "src/Panel.cs", 40, title, title + " — because", "do this", ["codex"])
        {
            Role = "SecurityReliability",
        };

    private static RoundRecord Round(string stage, int number) =>
        new(stage, number, "proceed", 2, "all 3 reviewers answered", DateTime.UtcNow)
        {
            StartedUtc = DateTime.UtcNow.AddMinutes(-4),
            Subject = "SCOPE — something",
        };

    /// <summary>
    /// The happy path THROUGH the one-shot mode, so the JSON contract is exercised end to end.
    /// </summary>
    /// <remarks>
    /// The server is Native-AOT: a DTO missing from <c>ServerJsonContext</c> is a RUNTIME failure,
    /// not a compile error, and every other test here calls <c>FindingsOfMany</c> directly and would
    /// stay green while the mode itself threw on serialization. The plan round's local reviewer
    /// named exactly that gap. This reads what the mode actually writes to stdout.
    /// </remarks>
    [Fact]
    public void TheModeWritesTheAnswerAsJson_WhichIsWhatTheAotContextMustCarry()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dir);
        try
        {
            using (var db = RoundsDb.Open(_dir, _log)!)
            {
                db.RecordRound(Session("s1"), Round("CodeReview", 1), [Found("the retry never gives up")]);
            }
            var asked = Path.Combine(_dir, "asked.json");
            File.WriteAllText(asked, "[{\"sessionId\":\"s1\",\"stage\":\"CodeReview\",\"number\":1},{\"sessionId\":\"s9\",\"stage\":\"PlanReview\",\"number\":3}]");

            var (written, code) = Stdout.Of(
                () => Program.FindingsManyJson(["--findings-many", "--keys-file", asked]));

            code.Should().Be(0);
            using var answer = System.Text.Json.JsonDocument.Parse(written);
            var rounds = answer.RootElement.GetProperty("rounds");
            rounds.GetArrayLength().Should().Be(2, "one entry per round asked, in the order asked");
            rounds[0].GetProperty("sessionId").GetString().Should().Be("s1");
            rounds[0].GetProperty("known").GetBoolean().Should().BeTrue();
            rounds[0].GetProperty("findings").GetArrayLength().Should().Be(1);
            rounds[0].GetProperty("findings")[0].GetProperty("title").GetString().Should().Be("the retry never gives up");
            rounds[1].GetProperty("sessionId").GetString().Should().Be("s9");
            rounds[1].GetProperty("known").GetBoolean().Should().BeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("COAI_DATA_DIR", null);
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
            // Nothing was written — the no-database test.
        }
    }
}
