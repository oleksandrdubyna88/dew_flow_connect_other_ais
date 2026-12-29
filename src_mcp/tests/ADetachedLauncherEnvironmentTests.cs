using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// One rule on every road (<see cref="DetachSpec.Environment"/>): the spec's value stands over the caller's for its name, and every other name is the caller's. The <c>systemd-run</c> road used to start the unit from the user manager's
/// environment, so a name the caller had and the spec did not mention was lost; it now names every one of the caller's variables on the unit (<c>--setenv=NAME</c>, no value, so <c>systemd-run</c> copies it from its own environment and no value —
/// a secret among them — is ever in an argument). Real processes, one test per road; the shell roads and the Windows block are held to the same rule.
/// </summary>
[Collection("console-out")]
public sealed class ADetachedLauncherEnvironmentTests
{
    private const string CallerName = "COAI_TEST_CALLER_ONLY";
    private const string OverriddenName = "COAI_TEST_OVERRIDDEN";
    private const string SecretName = "COAI_TEST_API_TOKEN";

    private static DetachSpec Spec(IReadOnlyDictionary<string, string>? environment = null) =>
        new("/opt/coai-mcp", ["--role-run", "x"], "/work", "coai-test-env", 256, environment);

    [Fact]
    public void TheSystemdUnitIsGivenEveryNameOfTheCaller_ByNameOnly_SoNoValueIsInTheCommandLine()
    {
        var spec = Spec(new Dictionary<string, string> { [OverriddenName] = "the-spec-value", ["COAI_BACKUP_DIR"] = "/mnt/v/b" });

        var arguments = DetachedLauncher.SystemdRunArguments(spec, ["PATH", "HOME", CallerName, SecretName, OverriddenName]).ToList();

        arguments.Should().Contain(["--setenv=PATH", "--setenv=HOME", $"--setenv={CallerName}", $"--setenv={SecretName}", $"--setenv={OverriddenName}", "--setenv=COAI_BACKUP_DIR"]);
        arguments.Where(argument => argument.StartsWith("--setenv", StringComparison.Ordinal)).Should().OnlyContain(argument => argument.IndexOf('=', "--setenv=".Length) < 0, "an option has its name and nothing after it");
        arguments.Should().NotContain(argument => argument.Contains("the-spec-value", StringComparison.Ordinal) || argument.Contains("/mnt/v/b", StringComparison.Ordinal), "no value, secret or not, is in the argv a process list shows");
        arguments.Count(argument => argument == $"--setenv={OverriddenName}").Should().Be(1, "a name given twice is given once");
        arguments.IndexOf($"--setenv={CallerName}").Should().BeLessThan(arguments.IndexOf("--"), "an option after -- would be the program's argument");
    }

    [Fact]
    public void TheNamesASystemdUnitCannotTake_AndTheOnesItOwns_AreLeftOut()
    {
        var arguments = DetachedLauncher.SystemdRunArguments(Spec(), ["GOOD_1", "BASH_FUNC_f%%", "1BAD", "WITH-DASH", "INVOCATION_ID", "JOURNAL_STREAM", "NOTIFY_SOCKET", "LISTEN_FDS", "MAINPID", "COAI_CLAUDE_KEY_1", string.Empty]).ToList();

        arguments.Where(argument => argument.StartsWith("--setenv", StringComparison.Ordinal)).Should().Equal("--setenv=GOOD_1");
    }

    private sealed class Recording(List<ProcessRequest> seen, int exit) : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            seen.Add(request);

            return Task.FromResult(new ProcessResult(exit, string.Empty, "not started on purpose", TimedOut: false));
        }
    }
}
