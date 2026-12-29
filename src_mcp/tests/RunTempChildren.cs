using CoaiMcp.Tests.Leftovers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The names the gate's child runs look for (E5 S3). Each class is meant ONLY for a child that <see cref="SuiteChild"/> starts with its variable set; in a
/// normal run each skips, naming why. A child whose gate works never reaches any of them.
/// </summary>
public static class RunTempChildren
{
    /// <summary>The file a sentinel appends one line to — set only by a scenario that asks "did discovery or a test body run".</summary>
    public const string SentinelVariable = "COAI_S3_SENTINEL";

    /// <summary>Set to 1 by the scenario that kills a child on purpose.</summary>
    public const string KilledVariable = "COAI_S3_KILLED_CHILD";

    internal static void Append(string what)
    {
        if (Environment.GetEnvironmentVariable(SentinelVariable) is { Length: > 0 } file)
        {
            File.AppendAllText(file, what + "\n");
        }
    }
}
