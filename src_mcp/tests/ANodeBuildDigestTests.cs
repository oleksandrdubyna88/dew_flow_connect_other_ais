using CoaiMcp.Core.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>Epoch 3 E4 s4 t2 (R1, R3): the readers of the error lines of <c>tsc</c> and of the error block of a failed <c>npm ci</c>, on the recordings of story s1. Pure, bounded as the readers of t1, redacted before any cut.</summary>
public sealed class ANodeBuildDigestTests
{

    [Fact]
    public void TheRedactionPass_RunsBeforeAnyCut_ForTheTscAndNpmReaders()
    {
        var secret = "ghp_0123456789abcdef0123456789abcdef0123";
        var tsc = FailureDigest.Of(CheckStep.Build, "node", $"src/a.ts(1,1): error TS2322: the value token={secret} is wrong\n");
        var npm = FailureDigest.Of(CheckStep.Restore, "node", $"npm error code E401\nnpm error auth token={secret} was refused\n");

        foreach (var digest in new[] { tsc, npm })
        {
            FailureDigest.Json(digest.Items).Should().NotContain(secret).And.Contain("[redacted]");
        }
    }
}
