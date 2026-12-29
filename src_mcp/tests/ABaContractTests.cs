using System.Text.Json;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Work;
using CoaiMcp.Roles;
using CoaiMcp.Server.RoleJobs;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E1 s4 t1 — the BA's contract: its output has ONE shape (<c>shared/ba-output.schema.json</c>), read strictly; the YAML coai writes from it reads back as the nodes it was made from, for every task and story file of
/// <c>v2/</c> (d1); and the prompt it is given carries the device's limits, so a changed limit shows in the built prompt (d2).
/// </summary>
public sealed class ABaContractTests
{
    private static readonly StrictYamlReader Reader = new();

    // ---------- d1: emit then read gives equal nodes ----------

    private static IReadOnlyList<string> V2Files(string name) =>
        [.. Directory.EnumerateFiles(Path.Combine(RepoPaths.Root(), "v2"), name, SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    public static TheoryData<string> TaskFiles => [.. V2Files("task.yaml").Select(path => Path.GetRelativePath(RepoPaths.Root(), path).Replace('\\', '/'))];

    public static TheoryData<string> StoryFiles => [.. V2Files("story.yaml").Select(path => Path.GetRelativePath(RepoPaths.Root(), path).Replace('\\', '/'))];

    private static YamlMap Map(string repoRelative)
    {
        var text = File.ReadAllText(Path.Combine(RepoPaths.Root(), repoRelative));

        return ((YamlRead.Parsed)Reader.Read(text)).Root.Should().BeOfType<YamlMap>().Subject;
    }

    private static string Str(YamlMap map, string key) => ((YamlScalar)map.Find(key)!.Value).Text;

    private static IReadOnlyList<string> Strings(YamlMap map, string key) => [.. ((YamlList)map.Find(key)!.Value).Items.Select(item => ((YamlScalar)item).Text)];

    private static bool? Flag(YamlMap map, string key) => map.Find(key)?.Value is YamlScalar { Kind: YamlScalarKind.Boolean } scalar ? scalar.Boolean : null;

    private static BaTask TaskOf(YamlMap map) => new(
        Str(map, "id"), Str(map, "title"), Str(map, "kind"), (int)((YamlScalar)map.Find("complexity")!.Value).Integer, Strings(map, "dependsOn"), Flag(map, "parallel")!.Value, Strings(map, "files"),
        [.. ((YamlList)map.Find("dod")!.Value).Items.Cast<YamlMap>().Select(item => new BaDod(Str(item, "id"), Str(item, "item")))], Flag(map, "security"));

    /// <summary>Two nodes are the same when they say the same thing: the lines they were read from do not count.</summary>
    private static bool Same(YamlNode a, YamlNode b) => (a, b) switch
    {
        (YamlScalar x, YamlScalar y) => x.Text == y.Text && x.Kind == y.Kind,
        (YamlList x, YamlList y) => x.Items.Count == y.Items.Count && x.Items.Zip(y.Items).All(pair => Same(pair.First, pair.Second)),
        (YamlMap x, YamlMap y) => x.Entries.Count == y.Entries.Count && x.Entries.Zip(y.Entries).All(pair => pair.First.Key == pair.Second.Key && Same(pair.First.Value, pair.Second.Value)),
        _ => false,
    };

    [Theory]
    [InlineData("a plain title")]
    [InlineData("true")]
    [InlineData("False")]
    [InlineData("null")]
    [InlineData("yes")]
    [InlineData("No")]
    [InlineData("10")]
    [InlineData("5.0")]
    [InlineData("-")]
    [InlineData("- item")]
    [InlineData("a: b")]
    [InlineData("# not a comment")]
    [InlineData("say \"hi\" and \\ back")]
    [InlineData("line one\nline two")]
    [InlineData("tab\there")]
    [InlineData("\u0001 control")]
    [InlineData("naive café — 日本語 ✓")]
    [InlineData("src/a/b.cs")]
    [InlineData(" leading and trailing ")]
    public void AnyText_SurvivesAQuotedOrPlainScalar_AsTheSameString(string text)
    {
        var task = new BaTask("t1-x", text, "code", 1, [text], true, [text], [new BaDod("d1", text)], false);

        var read = (YamlMap)((YamlRead.Parsed)Reader.Read(WorkPlanYaml.Task(task))).Root;

        Str(read, "title").Should().Be(text);
        ((YamlScalar)read.Find("title")!.Value).Kind.Should().Be(YamlScalarKind.String, "a title that looks like a number or a word is still a string");
        Strings(read, "dependsOn").Should().Equal(text);
        Strings(read, "files").Should().Equal(text);
        Str((YamlMap)((YamlList)read.Find("dod")!.Value).Items[0], "item").Should().Be(text);
    }

    private static BaRead ReadOf(JsonObject answer) => BaOutputReader.Read(JsonDocument.Parse(answer.ToJsonString()).RootElement);

    // ---------- the schema file and the reader say the same ----------

    private static JsonElement Schema()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoPaths.Root(), "shared", "ba-output.schema.json")));

        return document.RootElement.Clone();
    }

    private static IEnumerable<string> Keys(JsonElement def) => def.GetProperty("properties").EnumerateObject().Select(property => property.Name);

    private static IEnumerable<string> Required(JsonElement def) => def.GetProperty("required").EnumerateArray().Select(key => key.GetString()!);

    // ---------- d2: a changed limit shows in the built prompt ----------

    private static readonly BaPromptInputs Inputs = new(
        "v2/epoch-1/e1-core/epic.yaml", "v2/epoch-1/e1-core", "e1-core", "id: e1-core\ntitle: \"Core\"", "the plan text", "(no other epic)", "- `v2/architecture/server.md`", "(none yet)");

    private static WorkMethod Method(string? json = null) =>
        RolesAnswer.Compute(name => name == RolesKeys.WorkMethod ? json : null, string.Empty, string.Empty, claudeHook: false).WorkMethod;
}
