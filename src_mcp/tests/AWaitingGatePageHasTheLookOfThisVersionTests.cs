using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.GateVariants;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Server.Gates;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1305: a session lives for days, so after an update its waiting gate pages keep the old look. <c>--gate-draw</c> of the installed binary draws them anew. A miss is a page that says something else than the one that
/// was shown, a file changed under the process that waits for the choice, or an empty page. The real binary, on a copy of what <c>show_variants</c> left.
/// </summary>
[Collection("fakecli-env")]
public sealed class AWaitingGatePageHasTheLookOfThisVersionTests : FakeCliRoundTests
{
    private const string Branch = "epic-1";
    private const string Reason = "the sidebar gets two new sections";
    private const string OldPage = "<!DOCTYPE html>\n<html lang=\"uk\">\n<head><title>the look of an older version</title></head><body></body></html>\n";
    private const string OldHash = "sha256-old";
    private readonly TempDir _root = TempDir.For("coai-gate-draw-");

    /// <summary>A file that waits, as an older version left it: its own page and hashes, the content of now.</summary>
    private sealed record Waiting(string FileId, string Sha, string Page, GateMeta Meta);

    private async Task<Waiting> ShownByAnOlderVersionAsync()
    {
        var service = ServiceFor(Defaults() with { Rounds = PanelConfig.Uniform(1, 2), GateLanguage = "uk" });
        await service.OpenAsync(_repo, Branch);
        Script(Clean);
        await service.ReviewPlanAsync(_repo, Branch, $"Two sidebar sections. The sidebar lists the design gates of every open session, so nobody has to look for them.\n\nUI change: yes — {Reason}.\nArchitecture change: no — no part is new.\n");
        await service.ResolveAsync(_repo, Branch, "[]");
        var file = GateVariantsSamples.File(GateKind.Design);
        await service.ReviewVariantsAsync(_repo, Branch, "design", string.Empty, file);
        await service.ResolveAsync(_repo, Branch, "[]");
        var shown = Parse(await service.ShowVariantsAsync(_repo, Branch, "design", string.Empty, file));
        var folder = Path.GetDirectoryName(shown.GetProperty("path").GetString()!)!;
        var page = await File.ReadAllTextAsync(Path.Combine(folder, GateFiles.Page), TestContext.Current.CancellationToken);
        var meta = GateFiles.ReadMeta(folder)!;
        GateFiles.WriteText(folder, GateFiles.Page, OldPage);
        GateFiles.WriteMeta(folder, meta with { PageScriptHash = OldHash, FrameScriptHash = OldHash });

        return new(meta.FileId, meta.FinalSha256, page, meta);
    }

    /// <summary>The sessions and the gate files alone, in a data folder of their own: whatever else is there after a run was made by it.</summary>
    private (string Data, string Folder) Copy(string name, Waiting file)
    {
        var data = _root.At(name);
        foreach (var from in new[] { "sessions", "gates" }.SelectMany(one => Directory.EnumerateFiles(Path.Combine(_data, one), "*", SearchOption.AllDirectories)).Where(one => !one.EndsWith(".turn", StringComparison.Ordinal)))
        {
            var to = Path.Combine(data, Path.GetRelativePath(_data, from));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(from, to);
        }

        return (data, GateFiles.FolderOf(data, file.FileId)!);
    }

    private AskHookOutcome Draw(string data, string fileId, string sha, bool consultations = true) =>
        Run(data, ["--gate-draw", "--file", fileId, "--sha256", sha], consultations);

    private AskHookOutcome Run(string data, string[] args, bool consultations = true)
    {
        var start = AskHookProcess.StartInfo(data, _root.At("home"), _root.Path);
        start.ArgumentList.Clear();
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["COAI_CONS_MANDATORY"] = consultations ? "1" : "0";
        start.StandardOutputEncoding = Encoding.UTF8;
        return AskHookProcess.Run(start, []);
    }

    private static string SessionIn(string data) => Directory.EnumerateFiles(Path.Combine(data, "sessions"), "session-*.json").Single();

    private static Dictionary<string, string> Everything(string data) =>
        Directory.EnumerateFiles(data, "*", SearchOption.AllDirectories).ToDictionary(one => one, one => Convert.ToHexString(File.ReadAllBytes(one)));

    private static (string Html, string Page, string Frame) Said(AskHookOutcome run)
    {
        run.Code.Should().Be(0, run.Err);
        var said = JsonNode.Parse(run.Out)!;

        return (said["html"]!.GetValue<string>(), said["pageScriptHash"]!.GetValue<string>(), said["frameScriptHash"]!.GetValue<string>());
    }

    [Fact]
    public async Task It_says_what_the_first_page_said_in_the_look_of_this_version_and_nothing_on_the_disk_changes()
    {
        var file = await ShownByAnOlderVersionAsync();
        file.Page.Should().Contain("lang=\"uk\"").And.Contain(Reason, "else the equality below says little");
        foreach (var state in new[] { GateStates.Waiting, GateStates.Picking })
        {
            var (data, folder) = Copy(state, file);
            GateFiles.WriteMeta(folder, GateFiles.ReadMeta(folder)! with { State = state });
            var before = Everything(data);

            Said(Draw(data, file.FileId, file.Sha)).Should().Be((file.Page, file.Meta.PageScriptHash, file.Meta.FrameScriptHash), $"this version would have shown it so ({state})");

            Everything(data).Should().BeEquivalentTo(before, "the process that waits for the choice goes on with the same files, and no database is made");
        }

        JsonNode.Parse(Run(_root.At(GateStates.Waiting), ["--gates-json"]).Out)!["drawsPages"]!.GetValue<bool>().Should().BeTrue("the extension asks only a server that says so");
    }

    [Fact]
    public async Task It_names_the_consultants_nobody_heard_only_where_consultations_are_asked_for()
    {
        var file = await ShownByAnOlderVersionAsync();
        var (data, _) = Copy("nobody heard", file);
        var path = SessionIn(data);
        var session = JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken))!.AsObject();
        session["duties"] = JsonNode.Parse("[{\"step\":\"" + ConsultSteps.GateDesign + "\",\"file\":1,\"state\":\"not_answered\",\"callId\":\"c\",\"utc\":\"2027-01-01T10:00:00Z\",\"problemHash\":\"h\",\"said\":\"no seat left\"}]");
        await File.WriteAllTextAsync(path, session.ToJsonString(), TestContext.Current.CancellationToken);

        Said(Draw(data, file.FileId, file.Sha)).Html.Should().Contain("nobody answered (no seat left)");
        Said(Draw(data, file.FileId, file.Sha, consultations: false)).Html.Should().Be(file.Page, "show_variants does not say it there either");
    }

    [Fact]
    public async Task A_file_from_before_the_page_named_the_problem_is_drawn_without_that_part()
    {
        var file = await ShownByAnOlderVersionAsync();
        var (data, folder) = Copy("before the problem", file);
        var content = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(folder, GateFiles.Final), TestContext.Current.CancellationToken))!.AsObject();
        content.Remove("problem").Should().BeTrue();
        var json = content.ToJsonString();
        GateFiles.WriteText(folder, GateFiles.Final, json);
        GateFiles.WriteMeta(folder, GateFiles.ReadMeta(folder)! with { FinalSha256 = GateFiles.Sha256(json) });

        var drawn = Said(Draw(data, file.FileId, GateFiles.Sha256(json)));

        var heading = $"<h2>{GateLabels.In("uk").Problem}</h2>";
        file.Page.Should().Contain(heading);
        drawn.Page.Should().Be(file.Meta.PageScriptHash, "such files wait now, and they are the ones with the old look");
        drawn.Html.Should().NotContain(heading).And.Contain(content["whatChanges"]!.GetValue<string>());
        GateVariantsReader.Read(json, GateKind.Design).File.Should().BeNull("a new file has to name it");
    }

    [Fact]
    public async Task Any_other_file_is_given_as_it_is_stored_and_never_an_empty_page()
    {
        var file = await ShownByAnOlderVersionAsync();
        static void Edit(string path, Func<string, string> change) => File.WriteAllText(path, change(File.ReadAllText(path)));
        static void Meta(string folder, Func<GateMeta, GateMeta> change) => GateFiles.WriteMeta(folder, change(GateFiles.ReadMeta(folder)!));
        var cases = new (string Name, Action<string, string> Change)[]
        {
            ("a choice is there, and cannot be read", (_, folder) => GateFiles.WriteText(folder, "choice.json", "{")),
            ("the meta says that it is decided", (_, folder) => Meta(folder, meta => meta with { State = GateStates.Chosen })),
            ("the content is not the one that was shown", (_, folder) => Edit(Path.Combine(folder, GateFiles.Final), text => text + " ")),
            ("the content is gone", (_, folder) => File.Delete(Path.Combine(folder, GateFiles.Final))),
            ("this version does not take the content", (_, folder) =>
            {
                GateFiles.WriteText(folder, GateFiles.Final, "{}");
                Meta(folder, meta => meta with { FinalSha256 = GateFiles.Sha256("{}") });
            }),
            ("the session is gone", (data, _) => File.Delete(SessionIn(data))),
            ("the session cannot be read", (data, _) => File.WriteAllText(SessionIn(data), "{\"state\":")),
            ("the session is another one", (data, _) => Edit(SessionIn(data), text => text.Replace($"\"{file.Meta.SessionId}\"", "\"ffffffff\"", StringComparison.Ordinal))),
            ("the session draws the next file", (data, _) => Edit(SessionIn(data), text => text.Replace("\"fileNumber\": 1", "\"fileNumber\": 2", StringComparison.Ordinal))),
            ("the session is at the code", (data, _) => Edit(SessionIn(data), text => text.Replace("\"stage\": \"DesignGate\",", "\"stage\": \"CodeReview\",", StringComparison.Ordinal))),
        };
        foreach (var (name, change) in cases)
        {
            var (data, folder) = Copy(name, file);
            var before = Everything(data);
            change(data, folder);
            Everything(data).Should().NotBeEquivalentTo(before, $"the case must change something: {name}");

            Said(Draw(data, file.FileId, GateFiles.ReadMeta(folder)!.FinalSha256)).Should().Be((OldPage, OldHash, OldHash), name);
        }

        var (unknown, place) = Copy("language", file);
        GateFiles.WriteText(place, GateFiles.Page, "<!DOCTYPE html><html><body><p lang=\"uk\">a page of nobody knows whom</p></body></html>");
        Said(Draw(unknown, file.FileId, file.Sha)).Page.Should().Be(OldHash, "its language is not known, so its words around the drawing would be a guess");
        Draw(unknown, file.FileId, new string('b', 64)).Should().Match<AskHookOutcome>(run => run.Code == 75 && run.Out.Length == 0, "a page of other content is never given");
        File.Delete(Path.Combine(place, GateFiles.Page));
        Draw(unknown, file.FileId, file.Sha).Should().Match<AskHookOutcome>(run => run.Code == 74 && run.Out.Length == 0, "an exit code says it, not an empty page");
    }
}
