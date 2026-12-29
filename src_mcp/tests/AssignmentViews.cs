using System.Text.Json;
using CoaiMcp.Core.Authors;

namespace CoaiMcp.Tests;

/// <summary>Short ways for a test to say what one assignment holds, in the minutes of <see cref="AttributionScenario"/>.</summary>
internal static class AssignmentViews
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public static double Minutes(DateTimeOffset at) => (at - AttributionScenario.Base).TotalMinutes;

    public static double? Minutes(DateTimeOffset? at) => at is { } instant ? Minutes(instant) : null;

    /// <summary>The placement of the message <paramref name="agent"/> sent at <paramref name="minute"/>.</summary>
    public static Placement Msg(this WindowAssignment assignment, string agent, double minute) =>
        assignment.Messages.Single(placement => placement.Agent.Id == agent && Minutes(placement.At) == minute);

    public static string Label(this WindowAssignment assignment, string agent, double minute) => assignment.Msg(agent, minute).Association;

    /// <summary>The launch placement of <paramref name="agent"/> (there is at most one per window an agent launches in).</summary>
    public static LaunchPlacement Launch(this WindowAssignment assignment, string agent) =>
        assignment.Launches.Single(placement => placement.Agent.Id == agent);

    public static string Key(Placement placement) => placement.Agent.Id + "@" + Minutes(placement.At);

    public static WindowState StateOf(this WindowAssignment assignment, Window window) => assignment.States.Single(state => state.Window == window);
}
