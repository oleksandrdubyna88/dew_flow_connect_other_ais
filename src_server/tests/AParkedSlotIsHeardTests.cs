using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using CoaiServer;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// A parked account is heard — story 5.3b of <c>research/PLAN_every_round_is_counted.md</c>, the Team server's half.
/// </summary>
/// <remarks>
/// <para><b>What was missing.</b> Since 5.3a the server parks an exhausted slot until the instant its vendor stated, and
/// nobody outside the box could see it: the catalog counted the parked accounts and said nothing of when they come back,
/// and a job queued behind them was told only that it was queued. <c>SlotSelector.Explain</c> already wrote the sentence
/// — <i>every account is rate-limited; the first comes back at …</i> — and no status path called it (5.3a's code round).</para>
/// <para><b>What must hold.</b> The catalog says, per vendor, the earliest instant a parked account comes back — and no
/// account's name and no email; and a QUEUED job that no account can take says why in its status, in the new optional
/// <c>waiting</c> field, while a job that is not queued behind anything says nothing there. Over real HTTP, with the
/// slots parked on disk by the real <see cref="SlotRegistry"/>: no vendor process is ever started (no account is ready).</para>
/// </remarks>
[Collection(ServerCollection.Name)]
public sealed class AParkedSlotIsHeardTests
{
}
