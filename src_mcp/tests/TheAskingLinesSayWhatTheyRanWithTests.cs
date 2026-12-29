using System.Collections.Concurrent;
using System.Text.Json;
using CoaiMcp.Core.Catalog;
using CoaiMcp.Core.QuestionConsult;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Server;
using FluentAssertions;
using Serilog.Core;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The ledger lines a consultation, a consultant check and a question row write say what their launch RAN WITH — the CLI,
/// the release when one was already asked, the effort and the tier each with its source — E3.S1 of
/// <c>todo/PLAN_the_round_counter_tail_E3.md</c>. Story 3.4 of the promoted plan labelled the reviewers' lines and left these
/// blank, so a consult line could not say which CLI had answered or at which tier.
/// </summary>
/// <remarks>
/// <para>Every test steers the fake CLI and <c>CODEX_HOME</c> through the process environment (or, for a question row, whose child
/// is started on a minimal environment, the steering FILE), so the class runs in the collection that does not run in parallel.
/// The probe's own twin is <c>ProbeApiModeTests.AProbeLine_SaysWhatItRanWith</c>.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class TheAskingLinesSayWhatTheyRanWithTests : ConsultScenarioBase
{
    private const string Release = "codex-cli 0.131.0";

    private static string Text(JsonElement line, string name) =>
        line.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;

    /// <summary>Process-wide variables set for one test and put back (or cleared) afterwards.</summary>
    private sealed class Environ(TempDir? owned = null) : IDisposable
    {
        private readonly List<(string Name, string? Before)> _saved = [];

        public Environ Set(string name, string value)
        {
            _saved.Add((name, Environment.GetEnvironmentVariable(name)));
            Environment.SetEnvironmentVariable(name, value);

            return this;
        }

        public void Dispose()
        {
            foreach (var (name, before) in _saved)
            {
                Environment.SetEnvironmentVariable(name, before);
            }

            owned?.Dispose();
        }
    }

    /// <summary>A codex home holding <paramref name="config"/>, made the process's for the test.</summary>
    private static Environ CodexHome(string config)
    {
        var home = TempDir.For("coai-asking-home-");
        File.WriteAllText(home.At("config.toml"), config);

        return new Environ(home).Set("CODEX_HOME", home.Path);
    }

    /// <summary>Every request the service made, kept — so a plant that asks <c>--version</c> per launch is seen.</summary>
    private sealed class Counting(ConcurrentQueue<ProcessRequest> asked, IProcessLauncher inner) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            asked.Enqueue(request);

            return inner.RunAsync(request, ct);
        }
    }
}
