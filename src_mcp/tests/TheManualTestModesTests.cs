using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Core.ManualTests;
using CoaiMcp.Server.ManualTests;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>The real binary as a window starts it (issue #1264): the list with the name of the repository, a round, the person's answers with a picture, and the picture back.</summary>
public sealed class TheManualTestModesTests : IDisposable
{
    private const string Png = "iVBORw0KGgoBAgM=";
    private readonly TempDir _home = TempDir.For("coai-manual-home-");
    private readonly ManualWork _work = new();

    public void Dispose()
    {
        _work.Dispose();
        _home.Dispose();
    }

    private AskHookOutcome Run(string stdin, params string[] args)
    {
        ProcessStartInfo start = AskHookProcess.StartInfo(_work.Data, _home.Path, _home.Path);
        start.ArgumentList.Clear();
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        start.Environment["COAI_DATA_DIR"] = _work.Data;
        start.Environment.Remove("COAI_DATA_SIDE");
        start.StandardOutputEncoding = Encoding.UTF8;

        return AskHookProcess.Run(start, Encoding.UTF8.GetBytes(stdin));
    }

    [Fact]
    public async Task A_round_is_listed_read_answered_with_a_picture_and_read_again()
    {
        _work.Reviewed(ManualWork.Check("total"), ManualWork.Check("store", PersonCheck.After));
        var shown = (await _work.Show(new ManualAskTest("total"))).Answer!;

        var row = JsonNode.Parse(Run("", "--gates-json").Out)!["files"]!.AsArray().Should().ContainSingle().Subject!;
        row["gate"]!.GetValue<string>().Should().Be("manual");
        row["repoName"]!.GetValue<string>().Should().Be("shop", "the folder of the worktree does not say which repository it is");
        var page = JsonNode.Parse(Run("", "--manual-tests-json", "--file", shown.FileId).Out)!;
        page["file"]!["tests"]![0]!["check"]!["steps"]!.AsArray().Should().HaveCount(2);
        var sha = page["sha256"]!.GetValue<string>();

        var sent = $$"""{"answers":[{"id":"total","answer":"failed","words":"пусто","images":[{"n":3,"type":"image/png","base64":"{{Png}}","text":"тут"}]}]}""";
        Run(sent, "--manual-tests-answer", "--file", shown.FileId, "--sha256", new string('b', 64), "--in", "-").Code.Should().Be(75);
        var answered = Run(sent, "--manual-tests-answer", "--file", shown.FileId, "--sha256", sha, "--in", "-");

        answered.Code.Should().Be(0, answered.Err);
        answered.Err.Should().NotContain("not in the database");
        Run(sent, "--manual-tests-answer", "--file", shown.FileId, "--sha256", sha, "--in", "-").Code.Should().Be(0, "the reply got lost, and the same answer is sent again");
        Run(sent.Replace("пусто", "полно"), "--manual-tests-answer", "--file", shown.FileId, "--sha256", sha, "--in", "-").Code.Should().Be(75);
        Run(sent, "--manual-tests-answer", "--file", "../elsewhere", "--sha256", sha, "--in", "-").Code.Should().Be(65, "64 would say that this program is too old");
        var picture = (await _work.Result()).Tests.Single(one => one.Check.Id == "total").Images.Should().ContainSingle().Subject;
        File.ReadAllBytes(picture.Path!).Should().Equal(Convert.FromBase64String(Png));
        picture.Text.Should().Be("тут");
        JsonNode.Parse(Run("", "--manual-tests-image", "--file", shown.FileId, "--image", "3").Out)!["base64"]!.GetValue<string>().Should().Be(Png);
        Run("", "--manual-tests-image", "--file", shown.FileId, "--image", "4").Code.Should().Be(CoaiMcp.Server.Gates.GatesMode.NoFile);
        JsonNode.Parse(Run("", "--gates-json", "--history").Out)!["files"]![0]!["manual"]!["answers"]!["failed"]!.GetValue<int>().Should().Be(1);
    }
}
