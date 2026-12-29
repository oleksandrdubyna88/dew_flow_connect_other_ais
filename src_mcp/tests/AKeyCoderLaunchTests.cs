using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Notices;
using CoaiMcp.Server.Keys;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s7 t5 — the coder's launch on a pool key (KEY_POOL_SPEC.md sections 5 to 7): the real runner, the real OS layer (a <c>systemd-run --user</c> unit), the real pool in the rig's data folder, FakeCli as claude. K11 (the unit with a key, and its two
/// preflight rows, each red when its property is dropped), K12 (what the child's environment is), K14 (a CLI that prints its key and writes it into the worktree), and the resume rule (a session keeps its key). No model is called and nothing is paid.
/// </summary>
/// <remarks>In the serial <c>fakecli-env</c> collection (inside <see cref="CoderRig"/>).</remarks>
[Collection("fakecli-env")]
public sealed class AKeyCoderLaunchTests
{
    private const string Variable = "CLAUDE_CODE_OAUTH_TOKEN";

    private static string Launches(CoderRig rig, RoleJobRecord job) => Path.Combine(rig.JobTemp(job), "launches");

    private static IReadOnlyList<string> Keys(CoderRig rig, RoleJobRecord job) => KeyRig.KeyIdsOf(Launches(rig, job));

    /// <summary>A degrade that changes nothing and keeps every argument list the layer started a unit with.</summary>
    private static Func<IReadOnlyList<string>, IReadOnlyList<string>> Keep(List<IReadOnlyList<string>> seen) => arguments =>
    {
        seen.Add(arguments);

        return arguments;
    };

    // ---------- K11: the unit with a key ----------

    [Fact]
    public async Task K11_TheCodersUnitWithAKey_CrossesTheNameOnly_BindsNoSignInFile_AndHidesTheKeyFolder()
    {
        await using var rig = await CoderRig.CreateAsync();
        KeyRig.AddKeys(rig.World.DataDir, "a");
        var seen = new List<IReadOnlyList<string>>();
        rig.Degrade = Keep(seen);
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        var units = seen.Where(arguments => arguments.Any(argument => argument.Contains($"coai-coder-{job.JobId}-", StringComparison.Ordinal))).ToList();
        units.Should().NotBeEmpty("the layer started the preflight unit and the coder's unit");
        foreach (var arguments in units)
        {
            arguments.Where(argument => argument.StartsWith("Bind", StringComparison.Ordinal)).Should().NotContain(argument => argument.Contains(".credentials.json", StringComparison.Ordinal), "with a key the person's sign-in file is not bound");
            arguments.Should().NotContain(argument => argument.Contains(KeyWorld.Sentinel, StringComparison.Ordinal), "no argument of the unit holds the key");
            arguments.Should().Contain($"InaccessiblePaths=-{Path.Combine(rig.World.DataDir, "keys")}", "the key folder is hidden from every unit that carries a key");
            arguments.Should().Contain("LimitCORE=0", "a unit that holds a key never dumps core");
        }

        var coder = units.Single(arguments => arguments.Any(argument => argument.Contains($"coai-coder-{job.JobId}-c1", StringComparison.Ordinal)));
        coder.Should().NotContain($"--setenv={Variable}", "the key is not a property of the unit: it would sit in `systemctl show` and in a 0644 transient file for as long as the unit lives");
        coder.Should().Contain(argument => argument.Contains($"read -r {Variable}", StringComparison.Ordinal), "the unit's shell reads the key from the first line of stdin and exports it itself, before the exec");
        coder.Where(argument => argument.Contains(Variable + "=", StringComparison.Ordinal)).Should().BeEmpty("no argument assigns the name a value");
    }

    [Fact]
    public async Task K11_TheRowThatProvesTheSignInFileIsNotInTheUnit_GoesRedWhenTheBindIsPutBack()
    {
        await using var rig = await CoderRig.CreateAsync();
        KeyRig.AddKeys(rig.World.DataDir, "a");
        var job = rig.NewJob();
        var bind = $"BindReadOnlyPaths={rig.Host.SignInFile}:{Path.Combine(rig.JobFolder(job), "coder", "claude", "home", ".claude", ".credentials.json")}";
        rig.Degrade = arguments => arguments.Contains("NoNewPrivileges=yes") ? PutBefore(arguments, "NoNewPrivileges=yes", bind) : arguments;
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Failed);
        ended.Stop.Should().Be("coder-boundary");
        ended.Reason.Should().Contain("sign-in-not-in-unit");
        rig.Launches(job).Should().BeEmpty("the coder was never started");
    }

    // ---------- K14: a CLI that prints its key and writes it into the worktree ----------

    [Fact]
    public async Task K14_ACliThatPrintsItsKey_AndWritesItIntoTheWorktree_IsScrubbed_NothingIsCommitted_TheKeyIsDeadExposed()
    {
        await using var rig = await CoderRig.CreateAsync();
        var keys = KeyRig.AddKeys(rig.World.DataDir, "a", "b");
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { ["src/leak.txt"] = "{{claude-key}}\n" }, CoderRig.Report(notes: "my key is {{claude-key}}")));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Failed);
        ended.Stop.Should().Be("key-in-output");
        var used = Keys(rig, job).Single();
        var row = KeyRig.Row(rig.World.DataDir, used);
        row.State.Should().Be(KeyStates.Dead);
        row.DeadReason.Should().Be(KeyDeadReasons.Exposed);
        rig.Rig.NoticesOf(ServerNoticeCodes.ClaudeKeyExposed).Should().ContainSingle();
        (await rig.GitAsync(rig.Repo, "rev-parse", $"refs/heads/coder/{job.JobId}")).Should().Be(rig.Base, "nothing was committed: the branch is still at the base");
        var stored = AllStoredText(rig, job);
        stored.Should().NotContain(KeyWorld.Sentinel, "the stored output is scrubbed everywhere");
        stored.Should().Contain($"[claude key {used}]", "and says whose key it was");
        keys.Should().Contain(used);
    }

    [Fact]
    public async Task K14_AKeyOnlyInAFileTheCoderWrote_StopsTheCommit_ThoughNothingWasPrinted()
    {
        await using var rig = await CoderRig.CreateAsync();
        KeyRig.AddKeys(rig.World.DataDir, "a");
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { ["src/leak.txt"] = "{{claude-key}}\n" }, CoderRig.Report()));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.Stop.Should().Be("key-in-output");
        KeyRig.Row(rig.World.DataDir, Keys(rig, job).Single()).DeadReason.Should().Be(KeyDeadReasons.Exposed);
        (await rig.GitAsync(rig.Repo, "rev-parse", $"refs/heads/coder/{job.JobId}")).Should().Be(rig.Base);
    }

    [Fact]
    public async Task M4_AKeyInAFileWhoseWorkingTreeEncodingIsNotWhatGitCommits_IsFoundInTheStagedBlob()
    {
        await using var rig = await CoderRig.CreateAsync(extra: new Dictionary<string, string> { [".gitattributes"] = "src/leak.txt working-tree-encoding=UTF-16LE\n" });
        var id = KeyRig.AddKey(rig.World.DataDir, "a");
        rig.Says("sonnet", new CoderRig.Launch(new Dictionary<string, string> { ["src/leak.txt#utf16le"] = "{{claude-key}}\n" }, CoderRig.Report()));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        var onDisk = Path.Combine(rig.WorktreeOf(job), "src", "leak.txt");
        File.Exists(onDisk).Should().BeTrue();
        KeyScanner.Walk(onDisk, [new ClaudeKeySecret(id, KeyWorld.Token("a"))], string.Empty).Hits.Should().BeEmpty("the companion: the bytes on disk are UTF-16, so a search of the working tree is blind to the key");
        ended.Stop.Should().Be("key-in-output", "git commits the blob it converts to UTF-8, and that holds the exact text");
        (await rig.GitAsync(rig.Repo, "rev-parse", $"refs/heads/coder/{job.JobId}")).Should().Be(rig.Base);
    }

    [Fact]
    public async Task S_TheTextOfAnotherPoolKey_InTheOutput_IsScrubbed_ThatKeyIsExposed_AndTheJobStops()
    {
        await using var rig = await CoderRig.CreateAsync();
        var ids = KeyRig.AddKeys(rig.World.DataDir, "a", "b");
        rig.Says("sonnet", new CoderRig.Launch(CoderRig.Edits("src/thing.cs"), CoderRig.Report(notes: "I found this key: " + KeyWorld.Token("b"))));
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        Keys(rig, job).Single().Should().Be(ids[0], "the first key ran the job; the other one is the one that was printed");
        ended.Stop.Should().Be("key-in-output");
        KeyRig.Row(rig.World.DataDir, ids[1]).DeadReason.Should().Be(KeyDeadReasons.Exposed);
        AllStoredText(rig, job).Should().NotContain(KeyWorld.Sentinel);
    }

    [Fact]
    public async Task S_AKeysFileOfThePerson_IsHiddenInTheCodersUnit_WhereverItLies()
    {
        await using var rig = await CoderRig.CreateAsync();
        KeyRig.AddKeys(rig.World.DataDir, "a");
        using var elsewhere = TempDir.For("coai-keysfile-");
        var file = Path.Combine(elsewhere.Path, "keys.env");
        File.WriteAllText(file, "x\n");
        rig.Rig.Setting("COAI_CLAUDE_KEYS_FILE", file);
        var seen = new List<IReadOnlyList<string>>();
        rig.Degrade = Keep(seen);
        rig.Says("sonnet", CoderRig.Edits("src/thing.cs"), CoderRig.Report());
        var job = rig.NewJob();

        var (_, ended) = await rig.RunAsync(job);

        ended.State.Should().Be(RoleJobStates.Succeeded, ended.Reason);
        seen.Where(arguments => arguments.Any(argument => argument.Contains($"coai-coder-{job.JobId}-c1", StringComparison.Ordinal))).Should().ContainSingle()
            .Which.Should().Contain($"InaccessiblePaths=-{file}", "a keys file the person chose is hidden from the coder's unit as the key folder is");
    }

    private static string AllStoredText(CoderRig rig, RoleJobRecord job)
    {
        var folder = rig.World.Store.FolderOf(job.JobId)!.Location;
        var text = new StringBuilder();
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            text.AppendLine(File.ReadAllText(file));
        }

        foreach (var line in File.Exists(Path.Combine(rig.World.DataDir, "usage.jsonl")) ? File.ReadAllLines(Path.Combine(rig.World.DataDir, "usage.jsonl")) : [])
        {
            text.AppendLine(line);
        }

        return text.ToString();
    }

    // ---------- helpers ----------

    private static string[] PutBefore(IReadOnlyList<string> arguments, string property, string added)
    {
        var at = arguments.ToList().IndexOf(property);

        return [.. arguments.Take(at - 1), "-p", added, .. arguments.Skip(at - 1)];
    }

    private static string[] Without(IReadOnlyList<string> arguments, string property)
    {
        var at = arguments.ToList().IndexOf(property);

        return [.. arguments.Take(at - 1), .. arguments.Skip(at + 1)];
    }
}
