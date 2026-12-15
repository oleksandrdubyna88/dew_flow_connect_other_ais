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

    [Fact]
    public async Task TheShellRoadsInheritTheCallersEnvironmentAndAddOnlyTheSpecsValues()
    {
        var seen = new List<ProcessRequest>();
        var spec = Spec(new Dictionary<string, string> { [OverriddenName] = "the-spec-value" });
        DetachSpec? reachedWindows = null;
        var windowsRoad = (DetachSpec given) =>
        {
            reachedWindows = given;

            return new DetachResult(false, string.Empty, string.Empty, "not started on purpose");
        };

        await new DetachedLauncher(new Recording(seen, exit: 1), windowsRoad).StartAsync(spec, LauncherChoice.Setsid, TestContext.Current.CancellationToken);
        await new DetachedLauncher(new Recording(seen, exit: 1), windowsRoad).StartAsync(spec, LauncherChoice.SystemdRun, TestContext.Current.CancellationToken);

        if (OperatingSystem.IsWindows())
        {
            seen.Should().BeEmpty("Windows has no shell road: both asks went to its own road");
            reachedWindows!.Environment.Should().Equal(new Dictionary<string, string> { [OverriddenName] = "the-spec-value" }, "and the spec's values are what that road is given");

            return;
        }

        seen.Should().HaveCount(3, "setsid, sh-nohup and systemd-run each asked once");
        seen.Should().OnlyContain(request => request.InheritsEnvironment, "every other name is the caller's");
        seen.Should().OnlyContain(request => request.Environment.Count == 1 && request.Environment[OverriddenName] == "the-spec-value", "the spec's value is applied over it, and nothing else is added");
    }

    [Fact]
    public async Task OnTheSystemdRoad_ANameTheCallerHasAndTheSpecDoesNotMention_IsInTheUnit_AndTheSpecsValueStandsOverTheCallers()
    {
        Assert.SkipUnless(SystemdUser.Works(out var why), why);
        using var folder = TempDir.For("coai-launch-env-");
        var spec = SpecWith(folder, $"unit{Guid.NewGuid():N}"[..20]);

        var found = await RunWithCallerValuesAsync(spec, LauncherChoice.SystemdRun, folder);

        found.Should().Be("from-the-caller|the-spec-value|a-secret-from-the-caller");
    }

    [Fact]
    public async Task OnTheSetsidRoad_ANameTheCallerHasAndTheSpecDoesNotMention_IsInTheProgram_AndTheSpecsValueStandsOverTheCallers()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the shell roads are POSIX");
        using var folder = TempDir.For("coai-launch-env-");
        var spec = SpecWith(folder, "coai-test-env-setsid");

        var found = await RunWithCallerValuesAsync(spec, LauncherChoice.Setsid, folder);

        found.Should().Be("from-the-caller|the-spec-value|a-secret-from-the-caller");
    }

    private static DetachSpec SpecWith(TempDir folder, string unit) =>
        new("/bin/sh", ["-c", $"printf '%s|%s|%s' \"${CallerName}\" \"${OverriddenName}\" \"${SecretName}\" > \"$0\"", System.IO.Path.Combine(folder.Path, "answer.txt")], folder.Path, $"coai-{unit}", 256,
            new Dictionary<string, string> { [OverriddenName] = "the-spec-value" });

    private static async Task<string> RunWithCallerValuesAsync(DetachSpec spec, LauncherChoice choice, TempDir folder)
    {
        var before = (Environment.GetEnvironmentVariable(CallerName), Environment.GetEnvironmentVariable(OverriddenName), Environment.GetEnvironmentVariable(SecretName));
        Environment.SetEnvironmentVariable(CallerName, "from-the-caller");
        Environment.SetEnvironmentVariable(OverriddenName, "the-caller-value-that-must-lose");
        Environment.SetEnvironmentVariable(SecretName, "a-secret-from-the-caller");
        try
        {
            var result = await new DetachedLauncher(new ProcessLauncher()).StartAsync(spec, choice, TestContext.Current.CancellationToken);
            result.Started.Should().BeTrue(result.Detail);
            var answer = System.IO.Path.Combine(folder.Path, "answer.txt");
            var until = DateTime.UtcNow.AddSeconds(20);
            while (!File.Exists(answer) && DateTime.UtcNow < until)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }

            return File.Exists(answer) ? await File.ReadAllTextAsync(answer, TestContext.Current.CancellationToken) : "the program never wrote its answer";
        }
        finally
        {
            Environment.SetEnvironmentVariable(CallerName, before.Item1);
            Environment.SetEnvironmentVariable(OverriddenName, before.Item2);
            Environment.SetEnvironmentVariable(SecretName, before.Item3);
        }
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
