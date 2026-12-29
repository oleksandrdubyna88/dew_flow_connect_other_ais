using CoaiMcp.Core.Context;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// E7.S3, the size half — a stored code round's size is written through the two shipped writers inside ONE transaction, carries the backfill origin
/// in the file and in the database alike, and survives a live re-record that measured nothing. Over a real <see cref="PanelService"/>, real git and FakeCli.
/// </summary>
[Collection("fakecli-env")]
public sealed class ABackfilledSizeIsWrittenWithItsRowsTests : LiveSizedGateBase
{
    private BackfillRig Rig(Action<WritePoint>? fault = null) =>
        new(Data, new PanelSettings { DataDir = Data, AgentLogDir = Temp.At("home") }, new SessionStore(Data), fault: fault);

    [Fact]
    public async Task ALiveReRecordWithoutASize_KeepsTheBackfilledSize()
    {
        await RecordTwoCodeRoundsLiveAsync();
        StripSizes();
        using (var rig = Rig())
        {
            await rig.RunAsync();
        }

        var before = StoreDump.AuthorsAndSize(Data);
        var session = new SessionStore(Data).Load(Repo, "feature")!;

        using (var db = RoundsDb.Open(Data, Serilog.Core.Logger.None)!)
        {
            foreach (var round in session.Rounds)
            {
                db.RecordRound(session.State, round with { Size = null, Gitlinks = null, Authors = null }, []);
            }
        }

        StoreDump.AuthorsAndSize(Data).Should().Be(before, "a null size writes nothing: not recorded, never recorded empty");
    }
}
