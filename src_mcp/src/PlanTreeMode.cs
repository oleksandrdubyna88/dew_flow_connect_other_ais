using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Core.Work;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using CoaiMcp.Work;

namespace CoaiMcp;

/// <summary>
/// <c>coai-mcp --plan-tree &lt;feature-dir&gt; --json</c> — the whole YAML tree of a plan as ONE JSON object on stdout, then exit 0 (epoch 4 E5 s1; <c>v2/epoch-4/e5-features-page/SPEC.md</c> section A).
/// Each item (the feature, an epoch, an epic, a story, a task) has its path — the spelling a caller sends as <c>workItem</c> — its title and parent; a task has its kind, complexity, security flag,
/// <c>dependsOn</c>, declared status and dod items. Beside each item sit the errors and notes of the validator that name it, its computed status, the counts of its tasks and the report numbers of
/// <c>--plan-report</c> (its own and its rollup).
/// </summary>
/// <remarks>
/// <para><b>One reader of the plan.</b> The tree is the one <c>--validate-work</c> reads: the same loader and strict YAML reader (<see cref="WorkPlanValidator.Read"/>), under the same device limits, so the
/// counts of the two answers are equal for the same folder and a broken plan is a tree with its errors, not an empty one. The extension never parses YAML.</para>
/// <para><b>A reader, and it never makes the data directory.</b> It reads the working tree and the rounds database read-only (no migration, no new file); an absent database is an answer with no events.
/// <b>The status is computed when the tree is read</b> (<see cref="WorkStatusRule"/>) and coai writes no YAML file.</para>
/// <para><b>Exit codes.</b> 0 with the object, also for a plan with errors (they are IN the answer); <b>65</b> for the wrong arguments, a folder with no <c>feature.yaml</c> or one that is not inside a git
/// checkout (an item has no path from the top level otherwise); <b>74</b> for a file or a database the disk will not read. Never 64 — that is "never heard of this mode", how a caller takes an older binary.</para>
/// </remarks>
internal static class PlanTreeMode
{
    internal const string Usage = "--plan-tree takes a feature folder and --json: coai-mcp --plan-tree <feature-dir> --json";

    private static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static int Run(string[] args, Func<string, string?> env, string workingDirectory, TextWriter output, Action<string> note)
    {
        var rest = args.Skip(1).ToList();
        if (rest.Count != 2 || rest.Count(one => one == "--json") != 1 || rest.Any(IsAnotherFlag))
        {
            note(Usage);

            // 65, NOT 64: this binary HAS the mode and is refusing the request.
            return 65; // EX_DATAERR
        }

        var folder = System.IO.Path.GetFullPath(rest.Single(one => one != "--json"), workingDirectory);
        if (!Directory.Exists(folder))
        {
            note($"--plan-tree: {folder} is not a folder");

            return 65;
        }

        if (PlanReportMode.RepositoryRoot(folder) is not { } root)
        {
            note($"--plan-tree: {folder} is not inside a git checkout, so an item has no path from the repository's top level to be named by");

            return 65;
        }

        return Answer(env, root, folder, output, note);
    }

    /// <summary>An argument that spells a flag other than <c>--json</c>: the mode takes one folder and that flag, nothing else.</summary>
    private static bool IsAnotherFlag(string argument) => string.CompareOrdinal(argument, 0, "--", 0, 2) == 0 && argument != "--json";

    private static int Answer(Func<string, string?> env, string root, string folder, TextWriter output, Action<string> note)
    {
        WorkPlanRead read;
        try
        {
            read = new WorkPlanValidator(new StrictYamlReader()).Read(new DiskWorkFolder(folder), ValidateWorkMode.LimitsOf(env));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            note($"--plan-tree: the plan could not be read: {e.Message}");

            return 74; // EX_IOERR
        }

        if (read.Feature is not { } feature)
        {
            note($"--plan-tree: {folder} has no feature.yaml, so it is not a work plan");

            return 65;
        }

        try
        {
            var prefix = PlanReportMode.Relative(root, folder);
            var events = PlanEvents.Of(PanelSettings.FromEnvironment(env).DataDir, root, prefix);
            output.WriteLine(Json(read.Report, PlanTreeBuilder.Build(feature, prefix, System.IO.Path.GetFileName(folder.TrimEnd(System.IO.Path.DirectorySeparatorChar, '/'))), events, prefix));

            return 0;
        }
        catch (Exception e) when (Program.Unreadable(e))
        {
            note($"--plan-tree: {Program.WhyUnreadable(e)}");

            return 74;
        }
    }

    private static string Json(WorkReport report, PlanTreeNode root, PlanEvents.Read events, string prefix)
    {
        var statuses = PlanTreeStatus.Of(root, events.Events);
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            json.WriteString("mode", "plan-tree");
            json.WriteString("featureDir", prefix);
            json.WriteBoolean("valid", report.Valid);
            json.WriteStartObject("counts");
            json.WriteNumber("epochs", report.Counts.Epochs);
            json.WriteNumber("epics", report.Counts.Epics);
            json.WriteNumber("stories", report.Counts.Stories);
            json.WriteNumber("tasks", report.Counts.Tasks);
            json.WriteEndObject();
            json.WriteBoolean("truncated", report.Truncated);
            PlanTreeJson.WriteItems(json, root, report, statuses, events.Events);
            events.Left.Write(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
