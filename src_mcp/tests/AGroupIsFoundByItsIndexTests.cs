using System.Collections.Concurrent;
using System.Text.Json;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The code gate of 2026-12-10 on E1.S4 of <c>todo/PLAN_cons_asks_several_consultants.md</c> (D7, and the deviation that gave a group an index): a follow-up or a
/// close finds a call's members by <c>consultations/groups/&lt;group id&gt;.json</c>, written under the repository lock BEFORE any launch, never by reading the
/// whole consultation history. The cost is counted in file reads through the store's seam, never timed.
/// </summary>
[Collection("fakecli-env")]
public sealed class AGroupIsFoundByItsIndexTests : ConsultGroupScenarioBase
{
    private const string Problem = "The parser returns 3 where 4 is expected, after two fix attempts.";
    private const string Verified = "I printed the field count and it is 3: the separator is counted as a field.";

    private static readonly Dictionary<string, Says> Both = new()
    {
        ["codex-a"] = new("Advice from A."),
        ["codex-b"] = new("Advice from B."),
    };

    private const int Unrelated = 12;

    private ConsultationStore _store = null!;
    private readonly ConcurrentQueue<string> _reads = new();

    /// <summary>A group of a and b opened through a service whose store counts its reads, and <see cref="Unrelated"/> records of other conversations beside it.</summary>
    private async Task<(PanelService Service, JsonElement First, string Group)> OpenedAmongOthersAsync()
    {
        Script(Both);
        _store = new ConsultationStore(_data, readObserved: _reads.Enqueue);
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), store: _store);
        var first = await Consult(service, Problem);
        NoError(first);
        var group = first.GetProperty("consultationId").GetString()!;
        var template = RecordsOf(group)[0];
        for (var i = 0; i < Unrelated; i++)
        {
            _store.Write(template with { Id = ConsultationStore.NewId(), Group = string.Empty, Consultant = string.Empty, Members = [], Status = ConsultationStatuses.Closed });
        }

        _reads.Clear();

        return (service, first, group);
    }

    private string IdOf(JsonElement reply, string name) => Row(reply, name).GetProperty("id").GetString()!;

    private IReadOnlyList<string> Read() => [.. _reads.Distinct().Order(StringComparer.Ordinal)];

    private IReadOnlyList<string> Files(params string[] paths) => [.. paths.Order(StringComparer.Ordinal)];

    [Fact]
    public async Task TheIndexIsWrittenBeforeAnyLaunch_NamingTheMembersRecordsInOrder()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        Script(Both);
        var gates = new Gates(this, ModelOf("codex-a"), ModelOf("codex-b"));
        var service = Service(providers: [], consultants: Consultants("codex-a", "codex-b"), launcher: gates.Launcher);

        var call = Consult(service, Problem);
        await gates.EnteredAsync("codex-a");
        await gates.EnteredAsync("codex-b");

        var indexes = Directory.EnumerateFiles(Path.Combine(_data, "consultations", "groups"), "*.json").ToList();
        indexes.Should().ContainSingle("a call that asked several wrote its index before it launched anyone");
        var index = JsonDocument.Parse(File.ReadAllText(indexes[0])).RootElement;
        var group = index.GetProperty("group").GetString()!;
        Path.GetFileNameWithoutExtension(indexes[0]).Should().Be(group);
        var members = index.GetProperty("members").EnumerateArray().Select(id => id.GetString()!).ToList();
        members.Should().Equal(RecordsOf(group).Select(record => record.Id), "the ids of the members' records, in the order the call named them");
        RecordsOf(group).Should().OnlyContain(record => record.Status == ConsultationStatuses.Asking && record.Members.Count == 2);

        gates.Release("codex-a");
        gates.Release("codex-b");
        NoError(await call);
    }

    [Fact]
    public async Task AFollowUpOnAMembersOwnId_ReadsThatRecordAndNoOther_NotTheHistory()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, _) = await OpenedAmongOthersAsync();
        var aId = IdOf(first, "codex-a");

        NoError(await Consult(service, Verified, id: aId));

        Read().Should().Equal(Files(_store.PathFor(aId)), "one record, and no scan of the other " + Unrelated);
    }

    [Fact]
    public async Task AFollowUpOnTheGroupsId_ReadsTheIndexAndItsMembersOnly()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAmongOthersAsync();

        var second = await Consult(service, Verified, id: group);

        NoError(second);
        Statuses(second).Should().OnlyContain(status => status == "answered");
        Read().Should().Equal(Files(_store.GroupPathFor(group), _store.PathFor(IdOf(first, "codex-a")), _store.PathFor(IdOf(first, "codex-b"))));
    }

    [Fact]
    public async Task ACloseOnTheGroupsId_ReadsTheIndexAndItsMembersOnly_AndACloseOnAMembersId_ReadsThatRecordOnly()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAmongOthersAsync();
        var aId = IdOf(first, "codex-a");
        var bId = IdOf(first, "codex-b");

        NoError(await Close(service, aId, "solved"));
        Read().Should().Equal(Files(_store.PathFor(aId)));

        _reads.Clear();
        NoError(await Close(service, group, "solved"));
        Read().Should().Equal(Files(_store.GroupPathFor(group), _store.PathFor(aId), _store.PathFor(bId)));
    }

    [Fact]
    public async Task AMemberTheIndexNamesWhoseRecordIsGone_IsReportedMissing_AndTheOthersAreAsked()
    {
        using var calling = CallingAs("CLAUDE_CODE_SESSION_ID");
        var (service, first, group) = await OpenedAmongOthersAsync();
        File.Delete(_store.PathFor(IdOf(first, "codex-b")));

        var second = await Consult(service, Verified, id: group);

        NoError(second);
        Statuses(second).Should().Equal("answered", "skipped");
        Row(second, "codex-b").GetProperty("reason").GetString().Should().Contain("missing");
    }

    // ---------- the retention sweep ----------

    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private ConsultationRecord Written(ConsultationStore store, string group)
    {
        var record = new ConsultationRecord(ConsultationStore.NewId(), "caller", "claude", "s", "/repo", "main", "sha", "codex", "m", "codex", ConsultationMemories.VendorRemembers, 5, ConsultationStore.Stamp(Now))
        {
            Group = group,
            Status = ConsultationStatuses.Closed,
            EndedUtc = ConsultationStore.Stamp(Now),
        };
        store.Write(record);

        return record;
    }

    private static void Aged(string path, int days) => File.SetLastWriteTimeUtc(path, Now.AddDays(-days));

    [Fact]
    public void TheSweepRemovesAnIndexOnceEveryMemberItNamesIsGone_AndNotBefore()
    {
        var store = new ConsultationStore(_data);
        var group = ConsultationStore.NewId();
        var one = Written(store, group);
        var two = Written(store, group);
        store.WriteGroup(group, [one.Id, two.Id]);
        Aged(store.GroupPathFor(group), 30);

        store.Sweep(_ => true, Now, TimeSpan.FromMinutes(15), ConsultationStore.Retention);
        File.Exists(store.GroupPathFor(group)).Should().BeTrue("its members are still there");

        File.Delete(store.PathFor(one.Id));
        store.Sweep(_ => true, Now, TimeSpan.FromMinutes(15), ConsultationStore.Retention);
        File.Exists(store.GroupPathFor(group)).Should().BeTrue("one member is still there");

        File.Delete(store.PathFor(two.Id));
        store.Sweep(_ => true, Now, TimeSpan.FromMinutes(15), ConsultationStore.Retention);
        File.Exists(store.GroupPathFor(group)).Should().BeFalse("every member is gone");
    }

    [Fact]
    public void TheSweepLeavesAYoungIndexWhoseRecordsAreNotWrittenYet_BecauseACallWritesItsIndexFirst()
    {
        var store = new ConsultationStore(_data);
        var group = ConsultationStore.NewId();
        store.WriteGroup(group, [ConsultationStore.NewId(), ConsultationStore.NewId()]);
        File.SetLastWriteTimeUtc(store.GroupPathFor(group), Now.AddMinutes(-1));

        store.Sweep(_ => true, Now, TimeSpan.FromMinutes(15), ConsultationStore.Retention);

        File.Exists(store.GroupPathFor(group)).Should().BeTrue("a call that is being set up has an index and no record yet");
    }

    [Fact]
    public void AnIdThatIsARecordsOwn_IsNeverLookedUpAsAGroup_AndAnIdWithNeitherIsNothing()
    {
        var store = new ConsultationStore(_data);
        var record = Written(store, group: string.Empty);

        store.IsGroup(record.Id).Should().BeFalse();
        store.IsGroup(ConsultationStore.NewId()).Should().BeFalse();
        store.IsGroup("not-an-id").Should().BeFalse();
        store.OfGroup(ConsultationStore.NewId()).Should().BeEmpty();
    }
}
