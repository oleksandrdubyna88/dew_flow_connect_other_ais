using CoaiMcp.Core.Rounds;
using Xunit;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>Every safety flag asserted literally — these argvs were verified against the real
/// CLIs (codex 0.147.0, gemini 0.55.1) before being pinned here.</summary>
public sealed class ReviewerRuntimeTests
{
    private const string Worktree = "D:/storage/coai-wt-s1-r1";
    private const string Schema = "D:/storage/schema.json";
    private const string OutDir = "D:/storage/out";

    private static ReviewerInvocation Codex(ReviewerSettings? s = null) =>
        new CodexRuntime().Build(RoleCatalog.ArchitectureRole, "review this", Worktree, Schema, OutDir, s ?? new("codex"));

    private static ReviewerInvocation Gemini(ReviewerSettings? s = null) =>
        new GeminiRuntime().Build(RoleCatalog.SecurityRole, "review this", Worktree, Schema, OutDir, s ?? new("gemini"));

    private static ReviewerInvocation Deepseek(ReviewerSettings? s = null) =>
        new DeepseekRuntime().Build(RoleCatalog.UxDxRole, "review this", Worktree, Schema, OutDir, s ?? new("deepseek") { ApiKey = "sk-ds" });

    /// <summary>
    /// The rule that would have caught the real run's silent failure: a multi-line argument is
    /// truncated at its first newline by cmd.exe, which parses every npm `.cmd` shim on Windows.
    /// The model then answers as if it had been handed nothing, and says so politely.
    /// </summary>
    [Fact]
    public void NoArgument_EverContainsANewline_TheyDoNotSurviveAWindowsShim()
    {
        var multiline = "line one\nline two\n\n## a heading\nand more";

        foreach (var invocation in (ReviewerInvocation[])
                 [
                     new CodexRuntime().Build(RoleCatalog.ArchitectureRole, multiline, Worktree, Schema, OutDir, new("codex")),
                     new GeminiRuntime().Build(RoleCatalog.ArchitectureRole, multiline, Worktree, Schema, OutDir, new("gemini")),
                     new DeepseekRuntime().Build(RoleCatalog.ArchitectureRole, multiline, Worktree, Schema, OutDir, new("deepseek") { ApiKey = "k" }),
                 ])
        {
            invocation.Request.Arguments.Should().OnlyContain(a => !a.Contains('\n'),
                $"{invocation.Provider} would lose everything after the first line");
            invocation.Request.StdIn.Should().Be(multiline, $"{invocation.Provider} must carry the prompt on stdin");
        }
    }

    [Fact]
    public void CodexArgv_IsReadOnlyEphemeralAndSchemaBound()
    {
        var args = Codex().Request.Arguments;

        args.Should().ContainInOrder("exec", "-s", "read-only");
        args.Should().Contain("--ephemeral").And.Contain("--skip-git-repo-check");
        args.Should().ContainInOrder("-C", Worktree);
        args.Should().ContainInOrder("--output-schema", Schema);
        args.Should().Contain("-o");
        args[^1].Should().Be("-", "codex's documented 'instructions come from stdin'");
        Codex().Request.StdIn.Should().Be("review this");
        Codex().OutputFile.Should().StartWith(OutDir, "the answer is read from -o, not stdout");
    }

    [Fact]
    public void Key_LandsInChildEnv_NeverInArgv()
    {
        foreach (var invocation in (ReviewerInvocation[])
                 [
                     Codex(new("codex") { ApiKey = "sk-secret-1" }),
                     Gemini(new("gemini") { ApiKey = "sk-secret-2" }),
                     Deepseek(new("deepseek") { ApiKey = "sk-secret-3" }),
                 ])
        {
            string.Join(' ', invocation.Request.Arguments).Should().NotContain("sk-secret");
            invocation.Request.Environment.Values.Should().Contain(v => v!.StartsWith("sk-secret"));
        }
    }

    [Fact]
    public void WorkingDirectory_IsTheWorktree_NeverTheLiveCheckout()
    {
        foreach (var invocation in (ReviewerInvocation[])[Codex(), Gemini(), Deepseek()])
        {
            invocation.Request.WorkingDirectory.Should().Be(Worktree);
        }
    }
}
