using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog;
using Serilog.Events;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Every decision policy auto makes in a round that ran is written down three times: the session file's note, <c>coai.db</c>'s
/// <c>rounds.note</c> and a Serilog line — a Warning when nothing was reviewed (<c>research/PLAN_auto_never_asks_a_person_E1.md</c>, § 8.2).
/// </summary>
/// <remarks>Real plan rounds over the fake CLI, in a throwaway repository and data folder, with a sink that keeps what was logged.</remarks>
[Collection("fakecli-env")]
public sealed class AutoRoundsAreWrittenDownTests
{
    private const string Plan = "# PLAN — a thing\n\n## Build order\n\n1. one\n2. two\n";

    private readonly ListSink _sink = new();

    private ILogger Log => new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_sink).CreateLogger();

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
