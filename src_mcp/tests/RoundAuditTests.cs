using CoaiMcp.Core.Rounds;
using System.Collections.Immutable;
using CoaiMcp.Core.Findings;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Captures what was logged, so the audit trail is asserted rather than eyeballed.</summary>
internal sealed class ListSink : ILogEventSink
{
    private readonly List<LogEvent> _events = [];

    public void Emit(LogEvent logEvent)
    {
        lock (_events)
        {
            _events.Add(logEvent);
        }
    }

    /// <summary>
    /// Rendered the way the real sinks render — <c>{Message:lj}</c> through
    /// <see cref="Serilog.Formatting.Display.MessageTemplateTextFormatter"/>.
    /// </summary>
    /// <remarks>
    /// Not <c>RenderMessage()</c>: that quotes every string property, so an asserted path arrives
    /// as <c>"src/TokenGate.cs":23</c> and the test would be measuring an artefact of itself
    /// rather than the line that lands in the file.
    /// </remarks>
    private static readonly Serilog.Formatting.Display.MessageTemplateTextFormatter Formatter =
        new("{Message:lj}");

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_events)
            {
                return [.. _events.Select(Render)];
            }
        }
    }

    private static string Render(LogEvent e)
    {
        var writer = new StringWriter();
        Formatter.Format(e, writer);
        return writer.ToString();
    }

    /// <summary>The raw events, for a test that needs to format one itself.</summary>
    public IReadOnlyList<LogEvent> Events
    {
        get
        {
            lock (_events)
            {
                return [.. _events];
            }
        }
    }

    public IReadOnlyList<LogEventLevel> Levels
    {
        get
        {
            lock (_events)
            {
                return [.. _events.Select(e => e.Level)];
            }
        }
    }

    public string All => string.Join('\n', Lines);
}
