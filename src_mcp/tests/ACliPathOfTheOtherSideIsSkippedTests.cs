using CoaiMcp.Core.Notices;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A reviewer row's CLI path spelled for the OTHER operating system is skipped — the runtime's CLI is looked up on PATH —
/// and said once at Information, never probed as a file and never refused (research/PLAN_paths_per_side.md E1.2).
/// </summary>
/// <remarks>
/// VS Code shares its user settings between a WSL window and a Windows window, and each side runs its own coai-mcp. A
/// settings file written by an OLDER extension still carries the other side's <c>C:\…\codex.cmd</c> in <c>COAI_VENDORS</c>;
/// the probe of that file answered <c>CliFound=false</c> and the card said "cannot review". The extension now writes
/// this side's value itself; this is the server's half, answered from the same vector file.
/// </remarks>
public sealed class ACliPathOfTheOtherSideIsSkippedTests
{

    private static ProviderSettings Read(string executablePath)
    {
        var vendors = System.Text.Json.JsonSerializer.Serialize(new[] { new Dictionary<string, string> { ["id"] = "codex", ["runtime"] = "codex", ["executablePath"] = executablePath } });
        var env = new Dictionary<string, string> { ["COAI_VENDORS"] = vendors };

        return PanelSettings.FromEnvironment(name => env.GetValueOrDefault(name)).Providers.Should().ContainSingle().Subject;
    }

    [Fact]
    public void ExecutablePaths_AnswerTheSharedExecutableVectors_AsTheExtensionDoes()
    {
        var vectors = SharedVectors.Rows("executable");

        vectors.Should().HaveCountGreaterThan(5, "the file is read, not an empty array");
        vectors.Should().Contain(v => v.Flag("existsHere") && !v.Flag("otherSide"), "an existing root-relative file is pinned in the file");
        foreach (var vector in vectors)
        {
            var windows = vector.Flag("windows");
            var presence = vector.Flag("existsHere") ? RootPresence.Present : vector.OptionalFlag("unknownHere") ? RootPresence.Unknown : RootPresence.Absent;
            var qualified = QuestionRoots.Qualified(vector.Text("path"), windows, vector.Text("systemDrive"));
            var asked = new List<string>();
            var answer = ExecutablePaths.Here(vector.Text("path"), Places(windows, vector.Text("systemDrive")), full => { asked.Add(full); return presence; });
            var said = $"{(windows ? "windows" : "posix")}: '{vector.Text("path")}' — {vector.Text("why")}";
            answer.Path.Should().Be(vector.Text("here"), said);
            answer.OtherSide.Should().Be(vector.Flag("otherSide") ? vector.Text("path").Trim() : string.Empty, said);
            asked.Where(full => full != qualified).Should().BeEmpty($"{said}: the disk is asked about the qualified path alone");
        }
    }

    private static SystemPlaces Places(bool windows, string systemDrive) => new(string.Empty, []) { Windows = windows, SystemDrive = systemDrive };

    private sealed class Sink(List<(Serilog.Events.LogEventLevel Level, string Text)> said) : Serilog.Core.ILogEventSink
    {
        public void Emit(Serilog.Events.LogEvent logEvent)
        {
            lock (said)
            {
                said.Add((logEvent.Level, logEvent.RenderMessage()));
            }
        }
    }
}
