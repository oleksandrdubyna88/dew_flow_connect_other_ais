using System.Text;
using CoaiMcp.Core.Notices;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Migrations;
using FluentAssertions;
using Serilog;
using Serilog.Events;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the final code round of E1 accepted: ONE conversion boundary for the migration and for convert-on-load (an answered hold is announced, and the notice read back,
/// BEFORE the session leaves its hold, by either door), a load failure that is said through the server log, an injected clock on the load's journal line and notices, and
/// a notice confirmation that reads only the bytes it appended.
/// </summary>
public sealed class MigrateV2FinalRoundTests : IDisposable
{
    private const string AnsweredCard = "20ef85d344a0";

    private const string Code = "v2-converted-answered-hold";

    private readonly TempDir _root = TempDir.For("coai-migrate-v2-final-");

    private int _folders;

    public void Dispose() => _root.Dispose();

    private string Folder()
    {
        var dir = Path.Combine(_root.Path, "data" + _folders++);
        Directory.CreateDirectory(dir);

        return dir;
    }

    private static PersistedSession Load(SessionStore store, string dir, string file)
    {
        var state = MigrateV2Data.Load(dir, file).State;

        return store.Load(MigrateV2Data.Repo, state.Branch, state.Document, state.Feature)!;
    }

    private static (MigrationV2 Migration, List<(long Offset, long Bytes)> Tails, List<long> Before, Func<int> Scans) Measured(string dir, string notices)
    {
        var tails = new List<(long, long)>();
        var before = new List<long>();
        var scans = 0;
        var inner = MigrateV2Data.Sink(dir);
        var migration = new MigrationV2(dir, _ => { }, notice =>
        {
            before.Add(new FileInfo(notices).Length);

            return inner(notice);
        })
        {
            NoticeLines = folder =>
            {
                scans++;

                return ServerNotices.Lines(folder);
            },
            NoticeTail = (folder, offset) =>
            {
                var read = ServerNotices.LinesFrom(folder, offset).ToList();
                tails.Add((offset, read.Sum(l => (long)Encoding.UTF8.GetByteCount(l) + 1)));

                return read;
            },
        };

        return (migration, tails, before, () => scans);
    }

    // ---------- 5. an answer file that exists but cannot be read is UNKNOWN, not "no answer" ----------

    private static string AnswerFile(string dir) => Path.Combine(dir, "escalations", AnsweredCard + ".answer.json");

    /// <summary>Runs <paramref name="body"/> while the answer file of the answered hold exists and cannot be read (mode 000), then makes it readable again.</summary>
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private static void WhileTheAnswerCannotBeRead(string dir, Action body)
    {
        var mode = File.GetUnixFileMode(AnswerFile(dir));
        File.SetUnixFileMode(AnswerFile(dir), UnixFileMode.None);
        try
        {
            body();
        }
        finally
        {
            File.SetUnixFileMode(AnswerFile(dir), mode);
        }
    }
}
