using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The confirmation of a supervised teardown over seams (DL9; the E5 risk consultant, 2026-10-17, gap 3): only a member that is PROVABLY gone leaves the list. One whose start time cannot be read — the listing omits
/// what it cannot identify, and a two-state "alive?" calls it dead — is kept, is a survivor at the bound, and so keeps the marker. Everywhere: no real process, no platform call.
/// </summary>
public sealed class TeardownRoundsTests
{
    private static readonly DateTime Started = new(2026, 10, 17, 8, 0, 0, DateTimeKind.Utc);

    private static ProcessIdentity Member(int pid, DateTime? started = null) => new(pid, started ?? Started);

    private sealed class Rounds(Func<int, IReadOnlyList<ProcessIdentity>> descendants, Func<ProcessIdentity, int, Liveness> liveness, int roundsUntilBound)
    {
        public List<IReadOnlyList<ProcessIdentity>> Killed { get; } = [];

        public int Round { get; private set; }

        public RoundSeams Seams => new(
            () => descendants(Round),
            _ => { },
            member => liveness(member, Round),
            members => Killed.Add(members),
            () =>
            {
                Round++;

                return Task.CompletedTask;
            },
            () => Round >= roundsUntilBound);
    }

    [Fact]
    public async Task AnOrphanBornAfterTheFirstListing_IsFoundByTheRelisting_AndEnded()
    {
        var born = Member(900);
        var rounds = new Rounds(round => round == 0 ? [born] : [], (member, round) => member.Pid == 900 && round < 1 ? new Liveness.Alive() : new Liveness.Gone("no such process"), roundsUntilBound: 10);

        (await TeardownRounds.ConfirmedAsync([], rounds.Seams)).Should().BeEmpty();
        rounds.Killed.Should().ContainSingle().Which.Should().Equal(born);
    }
}
