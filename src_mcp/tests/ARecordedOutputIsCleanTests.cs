using System.Text.RegularExpressions;
using CoaiMcp.Core.Notices;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s4 t4 (R5): the recordings of story s1 under <c>fixtures/toolchain/</c> are real output with the checkout path and the user name replaced. A scan fails for a recording that holds a home folder path, the user name of the box that recorded it, or a line the Redaction pass would change; a companion proves
/// that the scan finds a planted line of each kind.
/// </summary>
public sealed partial class ARecordedOutputIsCleanTests
{
    private static readonly string[] OrdinaryNames = ["runner", "runneradmin", "root", "user", "ubuntu"];

    /// <summary>The names the recordings must not hold: the two boxes the recordings were made on, and the user of THIS machine unless it is an ordinary word (a CI runner is <c>runner</c>, and "test runner" is in the recordings).</summary>
    private static readonly string[] BoxUserNames = ["jinx", "strug", .. new[] { Environment.UserName }.Where(user => !OrdinaryNames.Contains(user, StringComparer.OrdinalIgnoreCase))];

    /// <summary>What is wrong with a recording, one sentence each; empty when it is clean.</summary>
    private static List<string> Problems(string name, string text)
    {
        var problems = new List<string>();
        var number = 0;
        foreach (var line in text.Split('\n'))
        {
            number++;
            if (HomePath().IsMatch(line))
            {
                problems.Add($"{name}:{number} holds a home folder path");
            }

            if (BoxUserNames.Where(user => user.Length >= 3).Any(user => Regex.IsMatch(line, $@"(?<![A-Za-z0-9_]){Regex.Escape(user)}(?![A-Za-z0-9_])", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))))
            {
                problems.Add($"{name}:{number} holds the user name of the recording box");
            }

            if (!string.Equals(Redaction.SafeSource(line), line, StringComparison.Ordinal))
            {
                problems.Add($"{name}:{number} is a line the Redaction pass would change");
            }
        }

        return problems;
    }

    [GeneratedRegex(@"(?:/home/(?!dev/coai(?:/|\b))[^\s/]+/|[A-Za-z]:\\Users\\|/Users/[^\s/]+/|/mnt/[a-z]/Users/)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HomePath();
}
