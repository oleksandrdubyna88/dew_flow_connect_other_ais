using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// The harness of the scenarios that ask SEVERAL consultants in one <c>cons</c> call (E1.S3 of <c>todo/PLAN_cons_asks_several_consultants.md</c>):
/// every consultant is the fake codex on its own model name, so one steering file says what each one answers, and a launcher that can HOLD a
/// consultant's launch until the test lets it go says which one ends when.
/// </summary>
/// <remarks>
/// <para>The order of the endings is the thing the tree-watch rule is about, so it is never left to a sleep: a launch announces that it
/// entered, waits for its release, and the test waits for what it expects (a record settled) before it makes the next move.</para>
/// <para>Every wait here has a ceiling and says what it waited for, so a scenario that cannot reach its moment fails by name.</para>
/// </remarks>
public abstract class ConsultGroupScenarioBase : ConsultScenarioBase
{
    protected static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(60);

    /// <summary>What the fake answers for one model: its advice, and any behaviour of the process beside it.</summary>
    protected sealed record Says(string Advice)
    {
        public int? Exit { get; init; }

        public int? SleepMs { get; init; }

        /// <summary>A file the process writes below the checkout while it runs.</summary>
        public string? WritesFile { get; init; }

        /// <summary>A file the process removes again, in the same launch.</summary>
        public string? RemovesFile { get; init; }
    }

    /// <summary>The model name a consultant called <paramref name="name"/> runs on.</summary>
    protected static string ModelOf(string name) => "m-" + name;

    protected static ConsultantChoice Choice(string name) => new(name, Model: ModelOf(name), Runtime: "codex", ExecutablePath: FakeCliExe);

    /// <summary>The caller map for a Claude caller whose consultants are <paramref name="names"/>, the first one first.</summary>
    protected static IReadOnlyDictionary<string, ConsultantChoice> Consultants(params string[] names) => new Dictionary<string, ConsultantChoice>
    {
        [CallerIdentity.Claude] = Choice(names[0]) with { Also = [.. names.Skip(1).Select(Choice)] },
    };

    /// <summary>Writes the steering file: what each consultant's model answers. Cleared with the rest of the fake's variables.</summary>
    protected void Script(IReadOnlyDictionary<string, Says> byName)
    {
        var map = new JsonObject();
        foreach (var (name, says) in byName)
        {
            var entry = new JsonObject
            {
                ["stdout"] = $$"""{"type":"thread.started","thread_id":"thread-{{name}}"}""" + "\n",
                ["outfileText"] = says.Advice,
            };
            if (says.Exit is { } exit)
            {
                entry["exit"] = exit;
                entry["stderr"] = $"fake-cli: {name} was scripted to fail";
            }

            if (says.SleepMs is { } sleep)
            {
                entry["sleepMs"] = sleep;
            }

            if (says.WritesFile is { } writes)
            {
                entry["writeFiles"] = new JsonObject { [writes] = $"// written by {name}\n" };
            }

            if (says.RemovesFile is { } removes)
            {
                entry["cwdDelete"] = new JsonArray(removes);
            }

            map[ModelOf(name)] = entry;
        }

        var path = Path.Combine(_data, "group-steering.json");
        File.WriteAllText(path, map.ToJsonString());
        Environment.SetEnvironmentVariable("FAKECLI_MODEL_MAP", path);
    }

    /// <summary>A consultant's launch, held at the door until it is released — and the argv of every launch, for what the test asks of them.</summary>
    protected sealed class Gates(ConsultGroupScenarioBase test, params string[] held)
    {
        private readonly ConcurrentDictionary<string, TaskCompletionSource> _entered = new();
        private readonly ConcurrentDictionary<string, TaskCompletionSource> _released = new();

        /// <summary>Every launch's argv, in the order the launches began.</summary>
        public ConcurrentQueue<string[]> Launches { get; } = new();

        public TurnLauncher Launcher => new(test._launcher)
        {
            Consultant = async (request, ct) =>
            {
                Launches.Enqueue([.. request.Arguments]);
                var model = ModelArgument(request.Arguments);
                Entered(model).TrySetResult();
                if (held.Contains(model, StringComparer.Ordinal))
                {
                    await Released(model).Task.WaitAsync(Ceiling, ct);
                }

                return await test._launcher.RunAsync(request, ct);
            },
        };

        public Task EnteredAsync(string name) => Entered(ModelOf(name)).Task.WaitAsync(Ceiling);

        /// <summary>The same for a consultant that runs on a model of its own, named as it is configured.</summary>
        public Task EnteredModelAsync(string model) => Entered(model).Task.WaitAsync(Ceiling);

        public void ReleaseModel(string model) => Released(model).TrySetResult();

        public void Release(string name) => Released(ModelOf(name)).TrySetResult();

        private TaskCompletionSource Entered(string model) => _entered.GetOrAdd(model, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));

        private TaskCompletionSource Released(string model) => _released.GetOrAdd(model, _ => new(TaskCreationOptions.RunContinuationsAsynchronously));

        private static string ModelArgument(IReadOnlyList<string> arguments)
        {
            var at = arguments.ToList().FindIndex(argument => argument is "-m" or "--model");

            return at >= 0 ? arguments[at + 1] : string.Empty;
        }
    }

    /// <summary>Waits until a consultant's record, found by its own id, says what the test expects — or fails naming what it waited for.</summary>
    protected async Task SettledAsync(string id, Func<ConsultationRecord, bool> expected, string what)
    {
        var deadline = DateTime.UtcNow + Ceiling;
        var store = new ConsultationStore(_data);
        while (DateTime.UtcNow < deadline)
        {
            if (store.Read(id) is { } record && expected(record))
            {
                return;
            }

            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"waited {Ceiling.TotalSeconds:0} s for {what}");
    }

    /// <summary>The records of one call, in the order of <c>members</c>: the ones carrying the group id.</summary>
    protected IReadOnlyList<ConsultationRecord> RecordsOf(string group) =>
        [.. new ConsultationStore(_data).All().Where(r => r.Group == group).OrderBy(r => r.Members.ToList().IndexOf(r.Consultant))];

    /// <summary>One consultant's own row of a group reply.</summary>
    protected static JsonElement Row(JsonElement reply, string name) =>
        reply.GetProperty("consultants").EnumerateArray().Single(c => c.GetProperty("consultant").GetString() == name);

    protected static IReadOnlyList<string> Statuses(JsonElement reply) =>
        [.. reply.GetProperty("consultants").EnumerateArray().Select(c => c.GetProperty("status").GetString()!)];

    protected static IReadOnlyList<string> Names(JsonElement reply) =>
        [.. reply.GetProperty("consultants").EnumerateArray().Select(c => c.GetProperty("consultant").GetString()!)];

    /// <summary>How many calls this caller has used, counting the one this probe takes — so a fresh caller reads 1.</summary>
    protected static int UsedAfterOneMoreTake(string dataDir, string callerId) =>
        new ConsultCallCounter(dataDir).TryTake(callerId, int.MaxValue, DateTime.UtcNow).Used;

    /// <summary>The caller id a scenario's calls are made under — what the cap counts by.</summary>
    protected static string CallerId => "consult-scenario";

    protected static void NoError(JsonElement reply) =>
        reply.TryGetProperty("error", out _).Should().BeFalse(reply.ToString());
}
