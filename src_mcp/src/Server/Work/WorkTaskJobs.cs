using System.Text.Json;
using CoaiMcp.Runners.Worktrees;
using CoaiMcp.Server.RoleJobs;

namespace CoaiMcp.Server.Work;

/// <summary>How the start of a coder job came to: its id, a refusal that says "not now" (no free heavy slot, or not the memory for it, or another start in progress: nothing was made, and it is asked again), or another refusal (the task ends).</summary>
internal abstract record CoderStart
{
    private CoderStart()
    {
    }

    public sealed record Started(string JobId) : CoderStart;

    /// <summary>No room now: no job was made and the task is put back in line; this is not a try that counts.</summary>
    public sealed record RefusedNow(string Sentence) : CoderStart;

    /// <summary>Anything else that refused the start (the task is not bound, its file is wrong, no usable key): the task ends <c>failed</c> with this sentence.</summary>
    public sealed record Refused(string Sentence) : CoderStart;
}

/// <summary>A coder job as the loop reads it: still going, or ended with its state and stop word; for a job that succeeded, the facts of its envelope the run needs.</summary>
/// <param name="Live">The job is not over.</param>
/// <param name="State">The job's state word (<c>running</c>, <c>succeeded</c>, <c>failed</c>, <c>cancelled</c>, <c>lost</c>…); empty when the job is not there.</param>
/// <param name="Stop">The stop word of a job that did not succeed (<c>no-slot</c>, <c>checks-red</c>…); empty otherwise.</param>
/// <param name="Reason">The job's sentence.</param>
/// <param name="Branch">The branch of the envelope (<c>coder/&lt;jobId&gt;</c>).</param>
/// <param name="HeadSha">The head the job ended on (a full commit id); empty when the envelope has none.</param>
/// <param name="BaseSha">The base the job started from.</param>
/// <param name="CleanGreen">The round that gave the green: no step was excused and no test was flaky — only then may the run write a record for the head with the source <c>job</c> (E5 s3 todo).</param>
internal sealed record CoderJobView(bool Live, string State, string Stop, string Reason, string Branch, string HeadSha, string BaseSha, bool CleanGreen)
{
    public bool Succeeded => State == RoleJobStates.Succeeded;

    public static CoderJobView NotThere(string sentence) => new(false, "lost", "lost", sentence, string.Empty, string.Empty, string.Empty, false);
}

/// <summary>The jobs of the coder as the loop uses them: start one (with the id the run wrote down first), read one, cancel one. The product's is <see cref="CoderJobs"/>, over <see cref="RoleJobService"/>; a test brings its own.</summary>
internal interface ICoderJobs
{
    /// <summary>Starts the coder job <paramref name="jobId"/> for the task file at the base <paramref name="baseSha"/>: through <c>RoleJobService.StartAsync</c>, the one start road.</summary>
    Task<CoderStart> StartAsync(string repoPath, string taskFile, string baseSha, string jobId, CancellationToken ct);

    Task<CoderJobView> ReadAsync(string jobId, CancellationToken ct);

    /// <summary>The cancel of E1: the generation is fenced, then the runner and its child are stopped.</summary>
    Task CancelAsync(string jobId, CancellationToken ct);
}

/// <summary>
/// The coder jobs of the product (epoch 3 E5 s5 t3, R1): <c>start_role</c>, <c>role_status</c> and <c>role_cancel</c> through the one <see cref="RoleJobService"/> — a coder is a role job like the others, and the run starts it ONLY through <see cref="RoleJobService.StartWithIdAsync"/> (the start road: the router, the key pool, the look at
/// the heavy slots, the plan binding, the cap), with <c>baseSha</c> the integration head at that moment.
/// </summary>
internal sealed class CoderJobs(RoleJobService service) : ICoderJobs
{
    public async Task<CoderStart> StartAsync(string repoPath, string taskFile, string baseSha, string jobId, CancellationToken ct)
    {
        var workItem = taskFile.Contains('/', StringComparison.Ordinal) ? taskFile[..taskFile.LastIndexOf('/')] : null;
        using var answer = JsonDocument.Parse(await service.StartWithIdAsync(RoleDescriptors.Coder, repoPath, taskFile, null, null, null, workItem, baseSha, jobId, ct));
        var root = answer.RootElement;
        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
        {
            var sentence = error.GetString() ?? string.Empty;

            return NoRoomNow(sentence) ? new CoderStart.RefusedNow(sentence) : new CoderStart.Refused(sentence);
        }

        return root.TryGetProperty("jobId", out var id) && id.GetString() == jobId ? new CoderStart.Started(jobId) : new CoderStart.Refused("the start answered with no job id, or with another one than the run wrote down");
    }

    public async Task<CoderJobView> ReadAsync(string jobId, CancellationToken ct)
    {
        using var status = JsonDocument.Parse(await service.StatusAsync(jobId, 0, ct));
        var root = status.RootElement;
        var state = Text(root, "state");
        if (state.Length == 0)
        {
            return CoderJobView.NotThere(root.TryGetProperty("error", out var error) ? error.GetString() ?? "the job is not there" : "the job is not there");
        }

        var stop = Text(root, "stop");
        var live = !RoleJobStates.IsTerminal(state);
        if (state != RoleJobStates.Succeeded || !root.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object)
        {
            return new CoderJobView(live, state, stop.Length > 0 ? stop : state, Text(root, "reason"), string.Empty, string.Empty, string.Empty, false);
        }

        return new CoderJobView(live, state, stop, Text(root, "reason"), Text(result, "branch"), Text(result, "headSha"), Text(result, "baseSha"), CleanGreen(result));
    }

    public async Task CancelAsync(string jobId, CancellationToken ct) => await service.CancelAsync(jobId, ct);

    /// <summary>The refusals that say "not now": no free heavy slot, no memory for one, the cap, another start in progress. They are the sentences of <see cref="HeavyRoles"/> and the service, and name the setting or the moment.</summary>
    internal static bool NoRoomNow(string sentence) =>
        sentence.StartsWith("no free heavy slot", StringComparison.Ordinal)
        || sentence.Contains("but not the memory for it", StringComparison.Ordinal)
        || sentence.Contains(RoleJobSettings.JobsMaxKey, StringComparison.Ordinal)
        || sentence.Contains("another role start is in progress", StringComparison.Ordinal);

    private static string Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    /// <summary>The envelope says the round that was green had no excused step and no flaky test.</summary>
    private static bool CleanGreen(JsonElement result)
    {
        if (!result.TryGetProperty("green", out var green) || green.ValueKind != JsonValueKind.True)
        {
            return false;
        }

        var excused = result.TryGetProperty("checks", out var checks) && checks.ValueKind == JsonValueKind.Array && checks.EnumerateArray().Any(step => step.TryGetProperty("excused", out var flag) && flag.ValueKind == JsonValueKind.True);
        var flaky = result.TryGetProperty("flaky", out var tests) && tests.ValueKind == JsonValueKind.Array && tests.GetArrayLength() > 0;

        return !excused && !flaky;
    }
}
