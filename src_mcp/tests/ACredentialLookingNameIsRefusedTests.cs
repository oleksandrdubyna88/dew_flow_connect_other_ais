using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Notices;
using CoaiMcp.Runners.Context;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// What the source resolver refuses BY NAME, before git is asked anything — and what it must NOT
/// refuse, because the trial's reviewers were refused ordinary code files (plan D15, narrowed by the
/// operator on 2026-09-26).
/// </summary>
/// <remarks>
/// <para><b>The narrowing is the point of the positive tests.</b> The plan's first D15 applied the
/// redaction words of <c>shared/credential-words.json</c> to file NAMES; on 21 real features that
/// refused nine ordinary code files — <c>providers/credentials.ts</c>, <c>Auth.cs</c>,
/// <c>TokenIdentity.cs</c>, <c>tokens.rs</c>. The words stay where they belong, on file CONTENT
/// (<see cref="Redaction"/>); a NAME is refused only for the fixed shapes below.</para>
/// <para>Every list here is DERIVED from the pattern table, never retyped (testing.md — a test that
/// repeats a list the code also holds will not notice the third entry), and each scan has its
/// companion: the known instance the pattern still matches.</para>
/// </remarks>
public sealed class ACredentialLookingNameIsRefusedTests
{
    // --------------------------------------------------------------------------------------------
    // Credential-looking names: the fixed shapes, and nothing else.
    // --------------------------------------------------------------------------------------------

    /// <summary>One example per pattern, derived from the pattern itself — a `*` becomes `x`, so the list cannot go stale.</summary>
    public static TheoryData<string> AnExamplePerCredentialPattern
    {
        get
        {
            var examples = new TheoryData<string>();
            foreach (var pattern in CredentialFiles.Patterns)
            {
                examples.Add("config/" + pattern.Replace("*", "x", StringComparison.Ordinal));
                examples.Add(pattern.Replace("*", string.Empty, StringComparison.Ordinal));
            }

            return examples;
        }
    }

    /// <summary>The companion of the scan: the known instances, spelled out, so a pattern table that stopped matching goes red here.</summary>
    [Theory]
    [InlineData(".env", ".env*")]
    [InlineData(".env.local", ".env*")]
    [InlineData("deploy/.env.production", ".env*")]
    [InlineData("certs/server.pem", "*.pem")]
    [InlineData("certs/server.key", "*.key")]
    [InlineData("certs/client.pfx", "*.pfx")]
    [InlineData("certs/client.p12", "*.p12")]
    [InlineData(".ssh/id_rsa", "id_rsa*")]
    [InlineData(".ssh/id_rsa.pub", "id_rsa*")]
    [InlineData(".ssh/id_ed25519", "id_ed25519*")]
    [InlineData(".ssh/id_ecdsa", "id_ecdsa*")]
    [InlineData("CERTS/SERVER.PEM", "*.pem")]
    [InlineData("deploy\\.ENV", ".env*")]
    public void AKnownCredentialFile_IsRefused_NamingItsPattern(string path, string pattern)
    {
        CredentialFiles.LooksLikeOne(path).Should().BeTrue();
        CredentialFiles.WhichPattern(path).Should().Be(pattern);
    }

    // --------------------------------------------------------------------------------------------
    // Lock files and build output: the same list the diff already excludes, answered for one path.
    // --------------------------------------------------------------------------------------------

    /// <summary>One example per exclusion glob, derived from the glob — nested under two directories and at the root.</summary>
    public static TheoryData<string, string> AnExamplePerExclusion
    {
        get
        {
            var examples = new TheoryData<string, string>();
            foreach (var glob in DiffExclusions.Default)
            {
                var tail = glob["**/".Length..].Replace("/**", "/deep/file.txt", StringComparison.Ordinal)
                    .Replace("*", "x", StringComparison.Ordinal);
                examples.Add("a/b/" + tail, glob);
                examples.Add(tail, glob);
            }

            return examples;
        }
    }

    // --------------------------------------------------------------------------------------------
    // File CONTENT goes through the notices redaction — layout kept, nothing cut, fail closed.
    // --------------------------------------------------------------------------------------------

    [Fact]
    public void AKeyShapedStringInsideSource_IsRedacted_AndTheLayoutIsKept()
    {
        const string source = "const live = \"sk-abcdefghijklmnop1234\";\n\tconst next = 1;\r\nend\n";

        var safe = Redaction.SafeSource(source);

        safe.Should().Be("const live = \"sk-[redacted]\";\n\tconst next = 1;\r\nend\n",
            "the vendor-key shape is taken out and every tab, LF and CR stays where it was");
    }
}
