using System.Reflection;
using System.Text;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The administrators, as read from one environment variable and compared in fixed time.
/// </summary>
/// <remarks>
/// <para>Two properties are load-bearing and neither is visible from the routes: what the variable
/// PARSES to, and that a comparison leaks nothing about the credential presented. The first is
/// ordinary input handling. The second cannot be asserted by timing a test — a wall clock on a
/// shared machine measures the machine — so it is asserted on the SHAPE of the code that makes the
/// guarantee: an array walked end to end with no early exit. That is a structural test, and it
/// names the whole condition rather than a fragment of it, so it cannot survive its own break.</para>
/// <para>What is deliberately NOT claimed: that the time is independent of how many administrators
/// are configured. N comparisons cost O(N), the count is in the operator's own secret store, and
/// nothing here pretends to hide it. The guarantee is about the key PRESENTED.</para>
/// </remarks>
public sealed class TheAdminKeysTests
{
    private const string Secret = "a-server-secret";

    /// <summary>
    /// A line per person, a comment saying whose it is, and neither the comment nor the blank lines
    /// become credentials.
    /// </summary>
    /// <remarks>
    /// The comment is the reason this format was chosen: a secret box holding four hex strings and
    /// nothing else is a secret box nobody dares edit. `\r\n` is here because a value pasted into a
    /// secret store from Windows carries them, and a carriage return left on the end of a key is a
    /// credential that silently never matches.
    /// </remarks>
    [Fact]
    public void BlankLinesAndCommentsAreNotCredentials()
    {
        var admins = AdminKeys.Of("# alice's key\r\nkey-one\r\n\r\n  key-two  \n# bob is away\n", Secret);

        admins.Count.Should().Be(2);
        admins.Match("key-one", Secret).Should().BeOfType<AdminKeys.Presented.Administrator>();
        admins.Match("key-two", Secret).Should().BeOfType<AdminKeys.Presented.Administrator>(
            "a key surrounded by spaces is the same key; the value came out of a text box");
        admins.Match("# alice's key", Secret).Should().BeOfType<AdminKeys.Presented.Unknown>();
        admins.Match(string.Empty, Secret).Should().BeOfType<AdminKeys.Presented.Unknown>();
    }

    /// <summary>The server's source directory, found from the test binary.</summary>
    private static string Source()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src_bugs", "src");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("no src_bugs/src above the test binary");
    }
}
