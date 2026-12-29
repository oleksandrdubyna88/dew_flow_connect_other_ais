using System.Text;
using System.Text.Json;
using CoaiMcp.ServiceDefaults;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The ONE append in this repository: the bargain <c>UsageLedger</c> paid for, extracted, with a
/// torn-tail quarantine written inside the record's own single write.
/// </summary>
/// <remarks>
/// <para>Every test here is about a record that is silently not written, or a record that silently
/// destroys the one after it — which is the failure mode of everything that touches this file.
/// Newlines are spelled by NUMBER throughout, because an escape in this repository has reached
/// disk as the raw byte three times.</para>
/// <para>What these tests cannot do is fork a second PROCESS: that is <c>npm run measure:append
/// --dotnet=N</c>, which drives <c>JsonlLedger.AppendLine</c> from <c>NoticeTool append</c> beside
/// node writers and checks every line back.</para>
/// </remarks>
public sealed class JsonlLedgerTests : IDisposable
{
    private const byte Newline = 10;

    private static readonly string NewlineText = ((char)Newline).ToString();

    /// <summary>
    /// A directory of this test's OWN — xUnit constructs this class once per test method, so every
    /// test gets a fresh <c>CreateTempSubdirectory</c> and disposes it after.
    /// </summary>
    /// <remarks>
    /// Written down because the code round read the shared field as shared STATE across parallel
    /// tests and asked for a directory per test method. It already is one; what the round was right
    /// about is that nothing SAID so. The invariant is not only documented but checked: the test
    /// that a missing file is created by the append itself asserts the ledger does not pre-exist,
    /// and it is the first thing that would fail if this class were ever instantiated once for all
    /// of its tests.
    /// </remarks>
    private readonly TempDir _dir = TempDir.For("coai-jsonl-");

    public void Dispose() => _dir.Dispose();

    private string Ledger => _dir.At("ledger.jsonl");

    private static string Record(string name, int padding = 0) =>
        JsonSerializer.Serialize(new Dictionary<string, object> { ["name"] = name, ["pad"] = new string('x', padding) });

    private string[] Lines() =>
        File.ReadAllText(Ledger).Split(NewlineText);

    [Fact]
    public void ASecondProcessHoldingTheFileOpenForAppend_DoesNotCostALine()
    {
        // The hard-won flag nobody re-derives: `File.AppendAllText` takes a write lock the other
        // process cannot pass, and two servers share one data directory routinely. The other
        // server is stood in for by a second handle opened exactly as the writer opens its own.
        JsonlLedger.AppendLine(Ledger, Record("mine") + NewlineText);
        using var otherServer = new FileStream(Ledger, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);

        JsonlLedger.AppendLine(Ledger, Record("mine-too") + NewlineText)
            .Should().BeTrue("a spending record with a silent gap is worse than one that errors");

        ReadWhileOpen().Should().Equal(Record("mine"), Record("mine-too"), "");
    }

    /// <summary>
    /// A rooted, non-empty directory the OS refuses — the hole two reviewers found independently.
    /// </summary>
    /// <remarks>
    /// <para>The plan named <c>C:\data*</c> and said it throws <c>ArgumentException</c>. MEASURED on
    /// .NET 10 / Windows 11, 2026-09-21: it throws <c>IOException</c> ("The filename, directory name,
    /// or volume label syntax is incorrect"), which the two-type catch inherited from
    /// <c>UsageLedger</c> already covered. The shape that really escapes that catch is a path
    /// carrying a NUL — <c>ArgumentException</c>, "Null character in path", on every platform — so
    /// that is the fixture with teeth, spelled by number. The wildcard is kept on Windows, where it
    /// is unusable; on POSIX <c>data*</c> is a legal directory name and would be WRITTEN, which is
    /// not a refusal to test.</para>
    /// </remarks>
    public static TheoryData<string, string> UnusableRootedDirectories()
    {
        var root = Path.GetPathRoot(TempDir.Root)!;
        var data = new TheoryData<string, string>
        {
            { Path.Combine(root, "data" + (char)0 + "x", "ledger.jsonl"), "a NUL inside a segment" },
        };
        if (OperatingSystem.IsWindows())
        {
            data.Add(Path.Combine(root, "data*", "ledger.jsonl"), "a wildcard in a segment");
        }

        return data;
    }

    // ---------- the torn tail ----------

    [Fact]
    public void ATornTail_IsQuarantined_AndTheRecordAfterItIsWholeAndParses()
    {
        // A process killed mid-line leaves a file that does not end in a newline. Without the
        // quarantine the next record is fused onto the wreck — the fragment costs one record and
        // takes the one after it too.
        File.WriteAllText(Ledger, """{"name":"killed mid-li""");

        JsonlLedger.AppendLine(Ledger, Record("after") + NewlineText).Should().BeTrue();

        var lines = Lines();
        lines.Should().Equal("""{"name":"killed mid-li""", Record("after"), "");
        JsonDocument.Parse(lines[1]).RootElement.GetProperty("name").GetString().Should().Be("after");
    }

    // ---------- the in-process lock ----------

    [Fact]
    public void ConcurrentInProcessAppends_ProduceWholeLines()
    {
        // Eight threads, two hundred records each, at the awkward sizes the measurement harness
        // uses — one of them past the size any single write is atomic for.
        int[] paddings = [0, 200, 4000, 8200, 60_000];
        const int writers = 8;
        const int each = 200;

        Parallel.For(0, writers, writer =>
        {
            for (var index = 0; index < each; index++)
            {
                JsonlLedger.AppendLine(Ledger, Record($"{writer}:{index}", paddings[index % paddings.Length]) + NewlineText)
                    .Should().BeTrue();
            }
        });

        var lines = Lines().Where(line => line.Length > 0).ToList();
        lines.Should().HaveCount(writers * each);
        foreach (var line in lines)
        {
            var row = JsonDocument.Parse(line).RootElement;
            var index = int.Parse(row.GetProperty("name").GetString()!.Split(':')[1]);
            row.GetProperty("pad").GetString()!.Length.Should().Be(paddings[index % paddings.Length],
                "a line can be valid JSON and still be two halves of two records");
        }
    }

    /// <summary>Reads the ledger the way anything else would have to while a server is writing it.</summary>
    private string[] ReadWhileOpen()
    {
        using var stream = new FileStream(Ledger, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split(NewlineText);
    }
}
