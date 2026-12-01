using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E4 s6 t3 (SPEC H): one wall clock — the job's <c>timeoutMinutes</c>, with ONE default for each role in ONE table (60 for the coder, the owner's answer of 2026-11-25 to question 1; 30 for every other role); a given value is used as given; the tool text and the refusal sentence read the table; no second
/// constant of a default (a scan, and a companion that shows the scan sees one). Before a fix turn the loop compares the time left with the duration of the last round of checks: with less left the job ends <c>timeout</c> at once, no model is started, and the sentence says both numbers. The envelope has <c>caps</c>.
/// </summary>
[Collection("fakecli-env")]
public sealed class ACoderJobHasOneClockTests
{
    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static RoleJobService ServiceFor(CoderRig rig) =>
        new(rig.World.DataDir, name => name switch { "COAI_ROLE_LAUNCHER" => "setsid", "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" => "1", _ => null }, rig.World.Log, _ => true)
        {
            Clock = rig.World.Clock,
            Launcher = new DetachedLauncher(new NothingStarted()),
        };

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // ---------- d1: the table ----------

    [Fact]
    public void D1_TheTable_HasOneDefaultForEachRole_60ForTheCoder_30ForEveryOther()
    {
        RoleTimeouts.DefaultMinutes(RoleDescriptors.Coder).Should().Be(60, "the owner's answer of 2026-11-25, question 1 of SPEC section N");
        new[] { RoleDescriptors.Ba, RoleDescriptors.Probe, RoleDescriptors.Scout, RoleDescriptors.Judge }.Select(RoleTimeouts.DefaultMinutes).Should().OnlyContain(minutes => minutes == 30, "every other role keeps 30");
        RoleTimeouts.DefaultMinutes("a-role-nobody-wrote").Should().Be(RoleTimeouts.Others);
        RoleTimeouts.Rows.Select(row => row.Role).Should().BeEquivalentTo(RoleDescriptors.Shipped.Select(descriptor => descriptor.Role), "every role that can be started has its row, and no row is for a role that cannot");
    }

    [Fact]
    public async Task D1_AStartWithNoTimeout_TakesTheRolesDefaultFromTheTable_AGivenValueIsUsedAsGiven()
    {
        await using var rig = await CoderRig.CreateAsync(needsLayer: false);
        var service = ServiceFor(rig);

        var none = Parse(await service.StartAsync(RoleDescriptors.Coder, rig.Repo, CoderRig.TaskFile, null, null, null, null, null, TestContext.Current.CancellationToken));
        var given = Parse(await service.StartAsync(RoleDescriptors.Coder, rig.Repo, CoderRig.TaskFile, null, null, 7, null, null, TestContext.Current.CancellationToken));

        none.TryGetProperty("error", out var error).Should().BeFalse(error.ToString());
        rig.World.Store.ReadRequest(none.GetProperty("jobId").GetString()!)!.TimeoutMinutes.Should().Be(60, "a coder with no timeoutMinutes gets the coder's default");
        rig.World.Store.ReadRequest(given.GetProperty("jobId").GetString()!)!.TimeoutMinutes.Should().Be(7, "a given value is used as given");
    }

    [Fact]
    public async Task D1_TheRefusalSentence_ReadsTheTable()
    {
        await using var rig = await CoderRig.CreateAsync(needsLayer: false);

        var refused = Parse(await ServiceFor(rig).StartAsync(RoleDescriptors.Coder, rig.Repo, CoderRig.TaskFile, null, null, 0, null, null, TestContext.Current.CancellationToken));

        refused.GetProperty("error").GetString().Should().Contain($"the default is {RoleTimeouts.Text()}").And.Contain("60 for the coder");
    }

    [Fact]
    public async Task D1_TheStartRoleText_ReadsTheTable()
    {
        using var data = TempDir.For("coai-clock-text-");
        var server = StdioServer.Start(data.Path);
        try
        {
            await StdioServer.InitializeAsync(server);
            using var list = await StdioServer.RoundTrip(server, """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""");
            var description = list.RootElement.GetProperty("result").GetProperty("tools").EnumerateArray().First(tool => tool.GetProperty("name").GetString() == "start_role").GetProperty("description").GetString()!;

            description.Should().Contain($"(default {RoleTimeouts.Text()})").And.NotContain("(default 30)");
        }
        finally
        {
            await StdioServer.StopAsync(server);
        }
    }

    private static readonly string RepoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    /// <summary>A line that fixes a default of timeoutMinutes by a number, or names the old constant.</summary>
    private static readonly Regex SecondDefault = new(@"DefaultTimeoutMinutes|(?<!Most)[Tt]imeoutMinutes\s*(\?\?|=)\s*\d|Minutes\s*=\s*30\b", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    private static IEnumerable<string> LinesWithASecondDefault(string path, string text) =>
        text.Split('\n').Select((line, index) => (line, index)).Where(row => SecondDefault.IsMatch(row.line)).Select(row => $"{Path.GetFileName(path)}:{row.index + 1}: {row.line.Trim()}");

    [Fact]
    public void D1_NoConstantOfADefaultStandsOutsideTheTable_AScanOfTheProduct()
    {
        string[] all = [Path.Combine(RepoRoot, "src_mcp", "src", "Tools.cs"), .. Directory.EnumerateFiles(Path.Combine(RepoRoot, "src_mcp", "src", "Server", "RoleJobs"), "*.cs")];
        var files = all.Where(path => !path.EndsWith("RoleTimeouts.cs", StringComparison.Ordinal));

        var found = files.SelectMany(path => LinesWithASecondDefault(path, File.ReadAllText(path))).ToList();

        found.Should().BeEmpty("the default of a role's timeoutMinutes is one number in RoleTimeouts and nowhere else");
    }

    [Fact]
    public void D1_Companion_TheScanSeesASecondDefault_WhenOneIsPlanted()
    {
        LinesWithASecondDefault("Planted.cs", "var minutes = timeoutMinutes ?? 45;").Should().ContainSingle();
        LinesWithASecondDefault("Planted.cs", "public const int DefaultTimeoutMinutes = 30;").Should().ContainSingle();
        LinesWithASecondDefault("Planted.cs", "var request = new RoleJobRequest { TimeoutMinutes = 30 };").Should().ContainSingle();
        LinesWithASecondDefault("Planted.cs", "public const int MostTimeoutMinutes = 24 * 60;").Should().BeEmpty("a limit is not a default");
        LinesWithASecondDefault("Planted.cs", "var minutes = Math.Max(1, run.Request.TimeoutMinutes);").Should().BeEmpty("a read of the job's value is not a default");
    }

    // ---------- d2: a fix turn that could not be checked is not begun ----------

    [Fact]
    public async Task D2_WithLessTimeLeftThanTheLastRoundOfChecksTook_TheJobEndsTimeoutAtOnce_NoModelIsStarted_AndTheSentenceSaysBothNumbers()
    {
        await using var rig = await CoderRig.CreateAsync(toolchain: ToolchainFixture.Shell("echo built", "sleep 35; if grep -rq 'state: red' src 2>/dev/null; then echo 'FAILED thing: the state is red'; exit 1; fi; echo tested"));
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Red + "\n" }, CoderRig.Report()), new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report()));
        var job = rig.NewJob(timeoutMinutes: 1);

        var (_, ended) = await rig.RunAsync(job);

        (ended.State, ended.Stop).Should().Be((RoleJobStates.Failed, "timeout"), ended.Reason);
        rig.Launches(job).Should().ContainSingle("turn 0 only: the fix turn could not have been checked in the time left, so it was not begun");
        ended.Reason.Should().MatchRegex(@"\d+ seconds are left").And.MatchRegex(@"last round of checks took \d+ seconds", "both numbers are in the sentence");
    }

    // ---------- d3: the caps in the envelope ----------

    [Fact]
    public async Task D3_TheEnvelopeHasTheCapsTheJobHad()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report()));
        rig.Rig.Setting("COAI_FIX_ROUNDS", "2");
        rig.Rig.Setting("COAI_FLAKY_RERUNS", "0");
        var job = rig.NewJob(timeoutMinutes: 9);

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var caps = rig.Envelope(job).GetProperty("caps");
        (caps.GetProperty("fixRounds").GetInt32(), caps.GetProperty("timeoutMinutes").GetInt32(), caps.GetProperty("noProgressRepeats").GetInt32(), caps.GetProperty("flakyReruns").GetInt32()).Should().Be((2, 9, 2, 0));
        caps.GetProperty("notes").EnumerateObject().Should().BeEmpty("both settings were usable");
    }

    [Fact]
    public async Task D3_ASettingThatWasNotUsable_HasItsNoteBesideTheValueThatWasUsed()
    {
        await using var rig = await CoderRig.CreateAsync();
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { [CoderRig.StateFile] = CoderRig.Green + "\n" }, CoderRig.Report()));
        rig.Rig.Setting("COAI_FIX_ROUNDS", "99");
        rig.Rig.Setting("COAI_FLAKY_RERUNS", "maybe");
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var caps = rig.Envelope(job).GetProperty("caps");
        (caps.GetProperty("fixRounds").GetInt32(), caps.GetProperty("flakyReruns").GetInt32()).Should().Be((3, 1), "the default is used for a setting that is not usable");
        caps.GetProperty("notes").GetProperty("fixRounds").GetString().Should().Contain("COAI_FIX_ROUNDS").And.Contain("99");
        caps.GetProperty("notes").GetProperty("flakyReruns").GetString().Should().Contain("COAI_FLAKY_RERUNS");
    }
}
