using CoaiMcp.Core.Toolchain;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Platform;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Slots;
using CoaiMcp.Runners.Toolchain;

namespace CoaiMcp.Server.RoleJobs;

/// <summary>What a coder's try for a heavy slot came to: the lease it holds, or the stop word and the sentence that end the job.</summary>
internal abstract record HeavyTake
{
    private HeavyTake()
    {
    }

    /// <summary>The slot and its reservation, held by this runner until the job's end.</summary>
    public sealed record Held(SlotLease Lease) : HeavyTake;

    /// <summary>The runner tried for the time it was given and no slot was free, or the memory test refused every time; or the folder, the ledger or the memory reading could not be used.</summary>
    public sealed record Refused(string Sentence) : HeavyTake;
}

/// <summary>
/// Which role jobs are heavy, and the road from a role job to the host-level slots (epoch 3 E5 section C, s2 t5). A <b>coder</b> holds ONE heavy slot for its whole life, taken by its runner before the worktree is made; a <b>work</b> run (E5 s5) holds none itself and is not counted
/// by the cap of <c>COAI_ROLE_JOBS_MAX</c>, which counts the live jobs of every other role. Everything that reads the slot settings, makes the broker or reads the toolchain file for the estimate goes through here, so a start and a runner agree.
/// </summary>
internal static class HeavyRoles
{
    /// <summary>The role of a run of E5 (s5): it asks no model and holds no slot; it is not counted by the cap either.</summary>
    public const string Work = "work";

    /// <summary>How long a runner tries for a slot before it ends the job <c>no-slot</c>: the start looked first, so this is only the rare race.</summary>
    public static readonly TimeSpan SlotWait = TimeSpan.FromSeconds(30);

    /// <summary>How often a runner tries again inside <see cref="SlotWait"/>.</summary>
    public static readonly TimeSpan TryEvery = TimeSpan.FromMilliseconds(500);

    /// <summary>Whether a job of this role holds a heavy slot for its life. Only on Linux: the slots are flock files that no other host has, and a coder is launched in a Linux unit only (the boundary refuses it on any other host before a model is asked), so there it holds none and the refusal that names the host stays the boundary's.</summary>
    public static bool HoldsASlot(string role) => role == RoleDescriptors.Coder && OperatingSystem.IsLinux();

    /// <summary>Whether a live job of this role counts against <c>COAI_ROLE_JOBS_MAX</c>: every role but <c>coder</c> and <c>work</c>.</summary>
    public static bool CountsForTheCap(string role) => role != RoleDescriptors.Coder && role != Work;

    // ---------- the broker ----------

    /// <summary>The broker of these settings, or the sentence that says why there is none (a setting that is not usable, a folder that is refused, a host with no slots).</summary>
    internal static (SlotBroker? Broker, string Refusal) BrokerFor(Func<string, string?> given, bool onWsl, MemInfo memory, TimeProvider clock)
    {
        var settings = WithTheProcessEnvironment(given);
        var read = RoleJobSettings.Read(settings, onWsl);
        if (read.Settings is not { } config)
        {
            return (null, read.Refusal);
        }

        return SlotDirectory.Open(settings, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) switch
        {
            SlotOpened.Ready ready => (new SlotBroker(ready.Directory, config.HeavySlots, memory, clock, onWsl ? HostKind.Wsl : HostKinds.Current), string.Empty),
            SlotOpened.Refused refused => (null, refused.Sentence),
            _ => (null, "the slot folder could not be opened"),
        };
    }

    /// <summary>
    /// The slot folder these settings name (the same place <see cref="BrokerFor"/> opens), or empty when no place can be named: handed to the boundary job, which hides it from every unit of the job (verify E5-M3). Nothing is made or judged here.
    /// </summary>
    internal static string SlotFolderOf(Func<string, string?> given) =>
        SlotDirectory.Place(WithTheProcessEnvironment(given), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) is SlotPlace.Chosen chosen ? chosen.Path : string.Empty;

    /// <summary>
    /// The layered settings of the product already put the environment over the settings file, so asking the process environment for the two slot names again changes nothing there; a settings function that does not read it (a test's own table) still sees the
    /// variables the process was given — which is how a test run names a slot folder of its own once for the whole run, and never reaches the real one.
    /// </summary>
    /// <summary>Where the process's own value of a slot name comes from: the environment. A test run replaces it once (<c>TestSlotFolder</c>) so that no test reaches the machine's slot folder; nothing else does.</summary>
    internal static Func<string, string?> ProcessSetting { get; set; } = Environment.GetEnvironmentVariable;

    private static Func<string, string?> WithTheProcessEnvironment(Func<string, string?> settings) =>
        key => settings(key) ?? (key is SlotMath.SettingKey or SlotDirectory.SettingKey or "XDG_STATE_HOME" ? ProcessSetting(key) : null);

    /// <summary>
    /// The estimate of a coder job (<see cref="SlotMath.CoderEstimateMb"/>): the largest <c>memoryMb</c> of the projects of the toolchain file AT THE JOB'S BASE; the named default when the file is not there, is refused or no project says one. The file is read from the main repository's
    /// object store, never from a worktree.
    /// </summary>
    internal static async Task<long> EstimateAsync(string repoPath, string baseSha, CancellationToken ct)
    {
        var launcher = new ProcessLauncher();
        var read = await new ChecksAtBase(new GitHistory(launcher), new CheckRunner(launcher)).ToolchainAtBaseAsync(repoPath, baseSha, ct);

        return SlotMath.CoderEstimateMb(read is ToolchainRead.Configured configured ? configured.Toolchain.Projects.Select(project => project.MemoryMb) : []);
    }

    // ---------- the start looks, the runner takes ----------

    /// <summary>The start of a coder looks first (a peek: nothing is taken): empty when a slot is free and the memory test passes, else the refusal that names the holders. No job folder is made by the caller before this answers.</summary>
    internal static async Task<string> LookAsync(Func<string, string?> settings, bool onWsl, MemInfo memory, TimeProvider clock, string repoPath, string baseSha, CancellationToken ct)
    {
        var (broker, refusal) = BrokerFor(settings, onWsl, memory, clock);
        if (broker is null)
        {
            return refusal;
        }

        var answer = broker.Peek(await EstimateAsync(repoPath, baseSha, ct));

        return answer is SlotAnswer.Room ? string.Empty : Sentence(answer, "a coder is not started");
    }

    /// <summary>
    /// The runner of a coder takes its slot BEFORE the worktree is made (and so before any model): it tries for <paramref name="within"/> and, when no slot or no memory is there, answers the refusal. The lease is held until the caller disposes it —
    /// at the end of the job.
    /// </summary>
    internal static async Task<HeavyTake> TakeAsync(Func<string, string?> settings, bool onWsl, MemInfo memory, TimeProvider clock, string repoPath, string baseSha, string holder, TimeSpan within, CancellationToken ct)
    {
        var (broker, refusal) = BrokerFor(settings, onWsl, memory, clock);
        if (broker is null)
        {
            return new HeavyTake.Refused(refusal);
        }

        var estimate = await EstimateAsync(repoPath, baseSha, ct);
        var until = clock.GetTimestamp() + (long)(within.TotalSeconds * clock.TimestampFrequency);
        while (true)
        {
            var answer = broker.Take(estimate, holder);
            if (answer is SlotAnswer.Taken taken)
            {
                return new HeavyTake.Held(taken.Lease);
            }

            if (answer is not (SlotAnswer.NoSlot or SlotAnswer.NoMemory) || clock.GetTimestamp() >= until)
            {
                return new HeavyTake.Refused(Sentence(answer, $"no heavy slot was free in {within.TotalSeconds:0.#} seconds, so no worktree was made and no model was called"));
            }

            await Task.Delay(TryEvery, clock, ct);
        }
    }

    // ---------- {jobs} ----------

    /// <summary>
    /// <c>{jobs}</c> of a round of checks (S8), read from the broker at the start of the round: 4 when this job's entry is the only live one, 2 with another holder. When the broker cannot be had (a setting that is refused, no folder) it is 2, the conservative value (fewer jobs, never more).
    /// </summary>
    internal static int JobsFor(IRoleRun run)
    {
        var (broker, _) = BrokerFor(run.Settings, RoleJobSettings.OnWsl, MemInfo.Current, run.Clock);

        return broker is null ? SlotMath.Jobs(2) : SlotMath.Jobs(broker.Others(run.Request.JobId) + 1);
    }

    private static string Sentence(SlotAnswer answer, string ending) => answer switch
    {
        SlotAnswer.NoSlot none => $"{none.Sentence}; {ending}",
        SlotAnswer.NoMemory none => $"there is a free heavy slot but not the memory for it: {none.Sentence}{HoldersOf(none.Holders)}; {ending}",
        SlotAnswer.Refused refused => $"{refused.Sentence}; {ending}",
        SlotAnswer.Unsupported unsupported => unsupported.Sentence,
        _ => ending,
    };

    private static string HoldersOf(IReadOnlyList<SlotHolder> holders) =>
        holders.Count == 0 ? string.Empty : $" (held now: {string.Join("; ", holders.Select(holder => $"{holder.Slot} by {holder.Holder}, {holder.Mb} MiB"))})";
}
