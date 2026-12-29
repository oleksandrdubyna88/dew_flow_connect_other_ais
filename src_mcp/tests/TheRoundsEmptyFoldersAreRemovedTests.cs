using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// S7 of <c>todo/PLAN_the_suite_is_deterministic_and_leaves_no_temp.md</c> (D4, E3): a real code round removes the two folders it always makes empty — the
/// repair launch's <c>coai-repair-</c> and, in the <c>none</c> workspace mode, the review launch's <c>coai-noworkspace-</c> — when it ends. NON-recursive,
/// only when EMPTY; a folder that is not empty, that cannot be removed or that a surviving descendant still has as its working folder is said once
/// and left to the six-hour sweep, and the round's outcome is the same in every arm.
/// </summary>
[Collection("fakecli-env")]
public sealed class TheRoundsEmptyFoldersAreRemovedTests : IAsyncLifetime
{
    private readonly CodeRoundHarness _h = new();

    public ValueTask InitializeAsync() => _h.InitializeAsync();

    public ValueTask DisposeAsync() => _h.DisposeAsync();

    /// <summary>The folders the round's launches were GIVEN, read from the launches themselves — never from a name pattern over the shared temp.</summary>
    private sealed record RoundFolders(string Repair, string Workspace)
    {
        public static RoundFolders Of(CodeRoundHarness.RepairedRound round) => new(OnlyOne(round.Repairs, "coai-repair-"), OnlyOne(round.Reviews, "coai-noworkspace-"));

        private static string OnlyOne(IReadOnlyList<CodeRoundHarness.RepairLaunch> launches, string prefix)
        {
            var folders = launches.Select(launch => launch.WorkingDirectory).Distinct().ToList();
            folders.Should().ContainSingle("one round makes one such folder, and its launches share it").Which
                .Should().Match($"*{Path.DirectorySeparatorChar}{prefix}*");

            return folders[0];
        }
    }

    private static string Verdict(string answer)
    {
        using var parsed = JsonDocument.Parse(answer);
        parsed.RootElement.TryGetProperty("error", out var error).Should().BeFalse($"the round ended with an answer, not an error: {answer}");

        return parsed.RootElement.GetProperty("verdict").GetString() ?? string.Empty;
    }
}
