using System.Text.Json;
using CoaiMcp.Core.Roles;
using CoaiMcp.Core.Work;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Detach;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s3 t2 — the coder's request check: <c>taskFile</c> is a file called <c>story.yaml</c> inside the repository that passes the work-plan story rules (a story is the last level of a plan, issue #1161), or the start is refused with a sentence before any folder is made (d1);
/// and the story's complexity and security go to the router: the band model then the coder list, the important list for a security or complexity-10 story, claude entries only, and a route with no claude model refused naming
/// <c>COAI_ROLES_MODELS</c> (d2).
/// </summary>
/// <remarks>
/// The tests hand <see cref="RoleJobService"/> their own descriptor for <c>coder</c> (the check, the route as <c>coder</c>, a work that is never run): registering the real one is story s3's task 3, which owns <c>CoderWork</c>.
/// Every refusal test has a positive twin on the same fixture, so a fixture the check quietly declines would be seen.
/// </remarks>
public sealed class ACoderTaskCheckTests
{
    private sealed class NothingStarted : IProcessLauncher
    {
        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default) =>
            Task.FromResult(new ProcessResult(0, string.Empty, string.Empty, TimedOut: false));
    }

    private static readonly RoleDescriptor Coder = new("coder", "a test-only coder: the real check and route, a work that is never run", () => new FailoverProbeWork(TimeSpan.FromSeconds(1), []), RouteAs: "coder", Check: CoderTask.Refusal);

    private const string Story = "plan/epoch-1/e1-core/stories/s1-first";

    private static BaStory StoryOf(int complexity = 4, string kind = "code", bool? security = null) =>
        new("s1-first", "Write the thing", [], kind, complexity, false, ["src/thing.cs", "src/tests"], [new BaDod("d1", "the thing works"), new BaDod("d2", "the thing is tested")], Security: security);

    /// <summary>A git repository with the demo plan and one story, committed (a coder's start reads the HEAD it will work from); the story is written again by <see cref="Put"/>.</summary>
    private static async Task<TempDir> RepoAsync()
    {
        var repo = TempDir.For("coai-coder-task-");
        BaScenario.Lay(repo);
        BaScenario.Write(repo, $"{Story}/story.yaml", WorkPlanYaml.Story(StoryOf()));
        foreach (var args in new string[][] { ["init", "-b", "main"], ["add", "-A"], ["-c", "user.email=t@t", "-c", "user.name=t", "-c", "commit.gpgsign=false", "commit", "-m", "the plan"] })
        {
            var ran = await new ProcessLauncher().RunAsync(new ProcessRequest("git", args, repo.Path));
            ran.ExitCode.Should().Be(0, ran.StdErr);
        }

        return repo;
    }

    /// <summary>Writes the story file and answers its repository-relative path.</summary>
    private static string Put(string repo, BaStory story, Func<string, string>? change = null)
    {
        var relative = $"{Story}/story.yaml";
        BaScenario.Write(repo, relative, (change ?? (text => text))(WorkPlanYaml.Story(story)));

        return relative;
    }

    private static RoleJobService ServiceFor(RoleJobWorld world, Dictionary<string, string?>? settings = null)
    {
        var values = settings ?? [];
        values.TryAdd("COAI_ROLE_LAUNCHER", "setsid");

        return new RoleJobService(world.DataDir, name => name == "COAI_ROLE_CLAUDE_PERSON_SIGN_IN" ? values.GetValueOrDefault(name) ?? "1" : values.GetValueOrDefault(name), world.Log, notice => { world.Notices.Enqueue(notice); return true; })
        {
            Clock = world.Clock,
            Launcher = new DetachedLauncher(new NothingStarted()),
            Descriptors = [Coder, .. RoleDescriptors.Shipped],
        };
    }

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static Task<string> Start(RoleJobService service, string repo, string? taskFile, string? model = null, string? brief = null) =>
        service.StartAsync("coder", repo, taskFile, taskFile is null ? brief ?? "do something" : null, model, null, null, TestContext.Current.CancellationToken);

    private static string[] Route(JsonElement answer) => [.. answer.GetProperty("route").EnumerateArray().Select(entry => entry.GetString()!)];

    private static string Error(JsonElement answer) => answer.GetProperty("error").GetString()!;

    private static void NoJobFolder(RoleJobWorld world)
    {
        world.Store.JobIds().Should().BeEmpty("a refused start makes no job");
        Directory.Exists(world.Store.JobsRoot).Should().BeFalse("a refused start makes no folder");
    }

    [Fact]
    public async Task AStoryFile_ThatIsALinkOutOfTheRepository_IsRefused()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a privilege there");
        using var world = new RoleJobWorld();
        using var repo = await RepoAsync();
        using var outside = TempDir.For("coai-coder-outside-");
        var file = Put(repo, StoryOf());
        File.Copy(Path.Combine(repo, file), Path.Combine(outside, "story.yaml"));
        File.Delete(Path.Combine(repo, file));
        File.CreateSymbolicLink(Path.Combine(repo, file), Path.Combine(outside, "story.yaml"));

        var answer = Parse(await Start(ServiceFor(world), repo, file));

        Error(answer).Should().Contain("inside the repository");
        NoJobFolder(world);
    }

    // ---------- d2: the route ----------

    private static Task<string> StartWith(RoleJobWorld world, string repo, BaStory story, Dictionary<string, string?>? settings = null, string? model = null) =>
        Start(ServiceFor(world, settings), repo, Put(repo, story), model);
}
