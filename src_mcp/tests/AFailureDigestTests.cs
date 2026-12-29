using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Toolchain;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The failure digest of a failed step (epoch 3 E2 s1 t3): MSBuild error lines and the test executable's failed tests, each as <c>{step, file, line, code, message}</c>, at most 40 items and 16 KB, with the last
/// lines of the raw output when no reader knows it, and credential-like text redacted by the product's own redaction.
/// </summary>
/// <remarks>
/// The two main fixtures are REAL recorded output of this repository on 2026-11-23 (<c>fixtures/toolchain/</c>): <c>dotnet build -m:4</c> of the core project with two deliberate compile errors in a scratch file, and the
/// <c>CoaiMcp.Tests</c> executable run on a scratch class of one passing test, two failing ones and a theory with one failing case. Two edits were made to the recordings, for what a repository should not carry:
/// the checkout path <c>/home/jinx/git/coai-v2-ep3e2</c> became <c>/home/dev/coai</c> and the line naming the run's temporary folder was dropped. The scratch files were never committed.
/// </remarks>
public sealed class AFailureDigestTests
{
    private const string Tree = "/home/dev/coai";

    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "toolchain", name));

    private static FailureDigestResult Build(string output, string adapter = "dotnet") => FailureDigest.Of(CheckStep.Build, adapter, output, Tree);

    private static FailureDigestResult Test(string output, string adapter = "dotnet") => FailureDigest.Of(CheckStep.Test, adapter, output, Tree);

    private static string Error(int number, string message = "something is wrong") => $"{Tree}/src/File{number}.cs({number},5): error CS{1000 + number}: {message} [{Tree}/src/App.csproj]";

    [Theory]
    [InlineData("ghp_0123456789abcdef0123456789abcdef0123")]
    [InlineData("sk-0123456789abcdefghijklmnop")]
    public void CredentialLikeText_IsRedactedByTheProductsOwnRule_InEveryKindOfItem(string secret)
    {
        var msbuild = Build(Error(1, $"the value token={secret} is not allowed"));
        var tests = Test($"failed CoaiMcp.Tests.X.Y (3ms)\n  Expected the key {secret} to be absent\n    at CoaiMcp.Tests.X.Y() in {Tree}/src/X.cs:line 9\n");
        var raw = Build($"first\nthe password is password={secret}\nlast\n", "node");

        foreach (var digest in new[] { msbuild, tests, raw })
        {
            FailureDigest.Json(digest.Items).Should().NotContain(secret).And.Contain("[redacted]");
        }
    }
}
