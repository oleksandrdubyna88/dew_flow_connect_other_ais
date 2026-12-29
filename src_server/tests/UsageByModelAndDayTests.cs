using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The two additive answers on the wire — <c>models[]</c> under every vendor and <c>daily</c> under
/// the company answer — read as RAW JSON, because what a client of an older or a newer server sees is
/// the property's presence, not a deserialised default.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class UsageByModelAndDayEndpointTests
{
    private static string Dev => $"dev@{TeamServer.Domain}";

    private static int Launches(JsonElement daily) =>
        daily.GetProperty("days").EnumerateArray()
            .Sum(day => day.GetProperty("vendors").EnumerateArray().Sum(v => v.GetProperty("runs").GetInt32()));
}
