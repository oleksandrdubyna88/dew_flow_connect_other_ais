using System.Net.Http.Headers;
using CoaiMcp.Core.Collecting;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The server notices when its edge is misconfigured, instead of trusting a document.
/// </summary>
/// <remarks>
/// <para><b>The plan round's strongest theme, from two providers.</b> Everything that keeps a
/// contributor's address out of this system lives in `deploy/nginx/coai-bugs`: `access_log off`, the
/// forwarding headers cleared. A reviewer put it plainly — the binary has no way to verify the
/// environment it runs in matches the contract it promises, so an operator who copies a stale vhost,
/// or whose location block inherits a distro `proxy_params`, gets a server that records everybody and
/// says nothing.</para>
/// <para>One reviewer proposed a mode that reads the nginx file and checks it. That is the wrong
/// instrument: this process cannot know where that file is, `include` and templating mean the file on
/// disk is not the effective config, and a check that passes on a file nginx never loaded is worse
/// than no check at all. <b>The request itself is the evidence.</b></para>
/// <para><b>These run through the REAL SERVER, and the code round is why.</b> The first version
/// called <c>Program.EdgeSentAnAddress</c> directly, and a reviewer applied the repository's own test
/// rule to it: delete the production line whose absence a user would notice and watch THAT go red.
/// Deleting the whole warning left every one of those tests green, because they never reached it. A
/// test at the wrong layer is a test of the wrong thing.</para>
/// </remarks>
[Collection("the-server")]
public sealed class TheEdgeIsWatchedTests
{

    /// <summary>The name is the report. The value is the thing being protected.</summary>
    [Fact]
    public async Task TheAddressItselfIsNeverPartOfTheReport()
    {
        using var server = new BugsServer();
        using var http = server.CreateClient();
        http.DefaultRequestHeaders.TryAddWithoutValidation("X-Forwarded-For", "203.0.113.7");

        await http.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        server.Said.Should().NotContainMatch("*203.0.113.7*", "a warning quoting the address IS the leak");
    }

    /// <summary>And it writes no log that could hold an address.</summary>
    /// <remarks>
    /// `limit_req` emits `client: &lt;address&gt;` at ERROR level, so `error_log … warn` keeps a dated
    /// list of exactly the contributors the server throttled. The plan round caught it before the
    /// first deployment; this is what keeps it caught.
    /// </remarks>
    [Fact]
    public void TheVhostWritesNoLogThatCouldHoldAnAddress()
    {
        var vhost = File.ReadAllText(Path.Combine(Repository(), "deploy", "nginx", "coai-bugs"));

        vhost.Should().Contain("access_log off;");
        vhost.Should().Contain(
            "error_log /dev/null crit;",
            "limit_req writes the client address at ERROR level, so any real destination is a list");
    }

    private static string Repository()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "deploy", "nginx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("no deploy/nginx above the test binary");
    }
}
