using System.Text.RegularExpressions;
using CoaiMcp.Core.Roles;
using CoaiMcp.Server;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s1 t4 — the scout's prompt and the judge's prompt: each holds the brief, the path of the file the brief is about, the output shape, the rule that the role writes nothing and that an evidence text is copied from
/// the file and is never blank, and the refused arm; a person's override in <c>RolePrompts</c> is used first (d1). The numbers in them come from the tables of the readers, never from the prompt file (d2).
/// </summary>
public sealed partial class AScoutAndJudgePromptTests
{
    private const string Brief = "Which classes decide the route of a role job?";

    private const string TaskFile = "src_mcp/core/Roles/RoleRouter.cs";

    [GeneratedRegex(@"(?<![\w.])(40|400|5|60|20|300|1500|30|120|600|8)(?![\w.])")]
    private static partial Regex LimitNumber();

    private static RoleJobRequest Request(string taskFile = TaskFile, string brief = Brief) => new() { Role = "scout", Brief = brief, TaskFile = taskFile, RepoPath = "/repo" };

    private static string Scout(RolePrompts prompts, RoleJobRequest? request = null) => ScoutPrompt.Build(request ?? Request(), prompts, 2);

    private static string Judge(RolePrompts prompts, RoleJobRequest? request = null) => JudgePrompt.Build(request ?? Request(), prompts, 2);

    private static string Shipped(string name) => File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "src", "Roles", "prompts", name));

    public static TheoryData<string> Roles => ["scout", "judge"];

    /// <summary>The built prompt with every run of white space as one space: the shipped text wraps its lines, and what is asserted is its words.</summary>
    private static string Build(string role, RolePrompts prompts, RoleJobRequest? request = null) => Regex.Replace(role == "scout" ? Scout(prompts, request) : Judge(prompts, request), "\\s+", " ");

    private static string PromptId(string role) => role == "scout" ? ScoutPrompt.PromptId : JudgePrompt.PromptId;
}
