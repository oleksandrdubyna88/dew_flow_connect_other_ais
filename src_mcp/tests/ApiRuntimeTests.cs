using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A hosted OpenAI-compatible API, reviewed with directly: this binary in <c>--ask-api</c> mode, the
/// key in the child's environment and nowhere else, no engine to wait for.
/// </summary>
/// <remarks>
/// Story S1.2 of <c>PLAN_feature_review.md</c>. The three things this adapter must get right are the
/// three things a wrong adapter gets silently wrong: a key on a command line is in every process
/// listing; a shared resource would queue Grok behind a local GPU; and a dialect that is not passed
/// spells the request the way a local engine wants it, which a hosted reasoning model refuses.
/// </remarks>
public sealed class ApiRuntimeTests
{
    private const string Key = "sk-test-0123456789abcdefghijklmnop";

    private static ReviewerSettings Settings(string dialect = "", string effort = "") =>
        new("grok") { Model = "grok-4", ApiKey = Key, Dialect = dialect, ReasoningEffort = effort, Timeout = TimeSpan.FromMinutes(5) };

    private static ReviewerInvocation Build(ReviewerSettings settings, string baseUrl = "https://api.x.ai/v1") =>
        new ApiRuntime("grok", baseUrl).Build(RoleCatalog.ArchitectureRole, "the prompt", "/fake/wt", "/fake/schema.json", TempDir.Root, settings);

    [Fact]
    public void TheKeyIsInTheEnvironment_AndNoArgvElementCarriesIt()
    {
        var invocation = Build(Settings());

        invocation.Request.Environment.Should().ContainKey(ApiRuntime.KeyVariable).WhoseValue.Should().Be(Key);
        invocation.Request.Arguments.Should().NotContain(a => a.Contains(Key),
            "a command line is visible to every process listing on the machine and ends up in logs");
        File.ReadAllText(invocation.Request.Arguments.ElementAt(invocation.Request.Arguments.ToList().IndexOf("--prompt-file") + 1))
            .Should().NotContain(Key, "the prompt file is kept on disk as evidence");
    }
}
