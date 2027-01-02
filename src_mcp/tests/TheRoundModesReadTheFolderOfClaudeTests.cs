using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Issue #1256: the Review rounds page of any window reads the folder that Claude Code's server uses. When that is resolved wrongly, the page shows an old database and says nothing; when a later read is not bound to the
/// listed folder, a round of one folder is shown under the name of another. The real binary, a scratch home, no other double.
/// </summary>
public sealed class TheRoundModesReadTheFolderOfClaudeTests : IDisposable
{
    private static readonly DateTime Newest = new(2026, 12, 11, 16, 20, 0, DateTimeKind.Utc);
    private readonly TempDir _root = TempDir.For("coai-rounds-claude-");
    private readonly string _home;
    private readonly string _named;
    private readonly string _around;

    public TheRoundModesReadTheFolderOfClaudeTests()
    {
        _home = _root.At("home");
        _named = _root.At("named");
        _around = _root.At("around");
        foreach (var folder in new[] { Path.Combine(_home, ".local", "share"), _named, _around })
        {
            Directory.CreateDirectory(folder);
        }
    }

    public void Dispose() => _root.Dispose();

    private string UserFile => Path.Combine(_home, ".claude.json");

    /// <summary>Claude Code's entry, with a data folder or without one.</summary>
    private void ClaudeNames(string? directory) => File.WriteAllText(UserFile, new JsonObject
    {
        ["mcpServers"] = new JsonObject
        {
            ["coai"] = new JsonObject
            {
                ["command"] = "/opt/coai/coai-mcp",
                ["env"] = directory is null ? new JsonObject() : new JsonObject { ["COAI_DATA_DIR"] = directory },
            },
        },
    }.ToJsonString());

    private static void Round(string folder, string subject, DateTime started, int number = 1, string provider = "codex")
    {
        using var db = RoundsDb.Open(folder, Serilog.Core.Logger.None)!;
        db.RecordRound(
            new SessionState("s1", "/work/garden", "feat/beds", new PanelConfig()) { Stage = Stage.CodeReview },
            new RoundRecord("CodeReview", number, "proceed", 0, "both reviewers answered", started.AddMinutes(4))
            {
                StartedUtc = started,
                Subject = subject,
                Status = RoundRecord.Done,
                TokensIn = 1200,
                TokensOut = 340,
                CostUsd = 0.25,
                ReviewerStates = [new ReviewerState(provider, "SecurityReliability", "done", 1, "", 61.5, Model: "gpt-9")],
            },
            [new Finding(Severity.Major, Category.Reliability, "src/Bed.cs", 4, $"{subject} finding", "because", "do this", ["codex"]) { Role = "SecurityReliability" }]);
    }

    private AskHookOutcome Run(string stdin, params string[] args) => Run(stdin, null, args);

    private AskHookOutcome Run(string stdin, string? around, string[] args)
    {
        ProcessStartInfo start = AskHookProcess.StartInfo(_named, _home, _home);
        start.ArgumentList.Clear();
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        foreach (var name in new[] { "COAI_DATA_DIR", "COAI_DATA_SIDE", "CLAUDE_CONFIG_DIR", "XDG_DATA_HOME" })
        {
            start.Environment.Remove(name);
        }

        if (around is not null)
        {
            start.Environment["COAI_DATA_DIR"] = around;
        }

        start.Environment["LOCALAPPDATA"] = Path.Combine(_home, ".local", "share");
        start.StandardOutputEncoding = Encoding.UTF8;

        return AskHookProcess.Run(start, Encoding.UTF8.GetBytes(stdin));
    }

    private static readonly string[] Log = ["--log", "--paged", "--claude-folder"];

    private static JsonNode Parsed(AskHookOutcome run)
    {
        run.Code.Should().Be(0, run.Err);

        return JsonNode.Parse(run.Out)!;
    }

    private static string[] Subjects(JsonNode log) => [.. log["rounds"]!.AsArray().Select(round => round!["row"]!["subject"]!.GetValue<string>())];

    [Fact]
    public void The_folder_that_the_entry_names_wins_over_the_environment_and_the_log_says_which_one_it_is()
    {
        ClaudeNames(_named);
        Round(_named, "of the entry", Newest);
        Round(_around, "of the environment", Newest.AddDays(1));

        var log = Parsed(Run("", _around, Log));

        Subjects(log).Should().Equal("of the entry");
        var store = log["store"]!;
        store["dataDir"]!.GetValue<string>().Should().Be(_named);
        store["client"]!.GetValue<string>().Should().Be("claude");
        store["id"]!.GetValue<string>().Should().MatchRegex("^[0-9a-f]{16}$");
        DateTime.Parse(store["newestRound"]!.GetValue<string>(), null, System.Globalization.DateTimeStyles.RoundtripKind).Should().Be(Newest);
    }

    [Fact]
    public void The_map_of_the_gates_counts_the_folder_that_it_names()
    {
        ClaudeNames(_named);
        Round(_named, "of the entry", Newest);
        Round(_around, "of the environment", Newest);
        Round(_around, "of the environment too", Newest, number: 2);

        foreach (var (flag, folder, rounds) in new[] { ("--claude-folder", _named, 1), ("--given-folder", _around, 2) })
        {
            string[] ask = ["--gate-counts", "--now", Newest.AddHours(1).ToString("O"), flag];
            var counts = Parsed(Run("", _around, ask));

            counts["store"]!["dataDir"]!.GetValue<string>().Should().Be(folder);
            counts["stops"]!.AsArray().Single(stop => stop!["key"]!.GetValue<string>() == "CodeReview")!["count"]!.GetValue<int>().Should().Be(rounds, "the numbers are of the folder that the answer names");
            Run("", _around, [.. ask, "--store", counts["store"]!["id"]!.GetValue<string>()]).Code.Should().Be(0);
        }
    }

    [Fact]
    public void An_entry_without_a_folder_takes_the_environment_as_the_server_it_starts_does()
    {
        ClaudeNames(null);
        Round(_around, "of the environment", Newest);

        var log = Parsed(Run("", _around, Log));

        Subjects(log).Should().Equal("of the environment");
        log["store"]!["client"]!.GetValue<string>().Should().Be("claude");
    }

    [Fact]
    public void A_row_has_all_that_the_page_shows()
    {
        ClaudeNames(_named);
        Round(_named, "the beds", Newest);
        Round(_named, "the paths", Newest.AddDays(-1), number: 2, provider: "gemini");

        var log = Parsed(Run("", Log));

        log["rounds"]!.AsArray().Select(round => $"{round!["number"]} {round["row"]!["subject"]} {string.Join(",", round["row"]!["reviewers"]!.AsArray().Select(one => one!["provider"]))}")
            .Should().Equal("1 the beds codex", "2 the paths gemini");
        var row = log["rounds"]![0]!["row"]!;

        row["status"]!.GetValue<string>().Should().Be("done");
        row["verdict"]!.GetValue<string>().Should().Be("proceed");
        row["tokensIn"]!.GetValue<long>().Should().Be(1200);
        row["costUsd"]!.GetValue<double>().Should().Be(0.25);
        var reviewer = row["reviewers"]!.AsArray().Should().ContainSingle().Subject!;
        reviewer["provider"]!.GetValue<string>().Should().Be("codex");
        reviewer["model"]!.GetValue<string>().Should().Be("gpt-9");
        reviewer["seconds"]!.GetValue<double>().Should().Be(61.5);
    }

    [Fact]
    public void Without_a_coai_entry_the_answer_says_so_and_is_no_error()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "only Linux takes the default folder from HOME; elsewhere this would read the real one");

        var store = Parsed(Run("", Log))["store"]!;

        store["client"]!.GetValue<string>().Should().Be("none");
        store["dataDir"]!.GetValue<string>().Should().Be(Path.Combine(_home, ".local", "share", "coai-mcp"));
        store["newestRound"].Should().BeNull("there is no round");
    }

    [Theory]
    [InlineData("{ damaged", "not readable")]
    [InlineData("coai-data", "relative")]
    [InlineData("/unplugged", "not found")]
    public void A_folder_that_cannot_be_known_is_a_refusal_and_never_an_empty_log(string named, string reason)
    {
        if (named.StartsWith('{'))
        {
            File.WriteAllText(UserFile, named);
        }
        else
        {
            ClaudeNames(named.StartsWith('/') ? _root.Path + named : named);
        }

        foreach (var args in new[] { Log, ["--findings", "--session", "s1", "--stage", "CodeReview", "--number", "1", "--claude-folder"], ["--findings-many", "--keys-file", "-", "--claude-folder"] })
        {
            var run = Run("[]", args);

            run.Code.Should().Be(74, args[0]);
            run.Out.Should().BeEmpty();
            run.Err.Should().Contain(reason);
        }
    }

    [Fact]
    public void The_reads_after_the_log_are_of_the_listed_folder_or_of_none()
    {
        const string keys = """[{"sessionId":"s1","stage":"CodeReview","number":1}]""";
        string[] one = ["--findings", "--session", "s1", "--stage", "CodeReview", "--number", "1", "--claude-folder", "--store"];
        string[] many = ["--findings-many", "--keys-file", "-", "--claude-folder", "--store"];
        ClaudeNames(_named);
        Round(_named, "the beds", Newest);
        Round(_around, "other", Newest);
        var id = Parsed(Run("", Log))["store"]!["id"]!.GetValue<string>();

        Parsed(Run("", [.. one, id]))["findings"]![0]!["title"]!.GetValue<string>().Should().Be("the beds finding");
        Parsed(Run(keys, [.. many, id]))["rounds"]![0]!["findings"]![0]!["title"]!.GetValue<string>().Should().Be("the beds finding");

        ClaudeNames(_around);
        string[][] bound = [[.. one, id], [.. many, id], [.. Log, "--store", id], [.. Log, "--store"]];
        foreach (var args in bound)
        {
            Run(keys, args).Should().Match<AskHookOutcome>(run => run.Code == 75 && run.Out.Length == 0 && run.Err.Contains("changed"), args[0]);
        }
    }

    [Fact]
    public void A_link_to_the_folder_is_the_same_store()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a link needs a right of its own there");
        Round(_named, "the beds", Newest);
        ClaudeNames(_named);
        var id = Parsed(Run("", Log))["store"]!["id"]!.GetValue<string>();
        var link = _root.At("link");
        Directory.CreateSymbolicLink(link, _named);
        ClaudeNames(link);

        Run("", [.. Log, "--store", id]).Code.Should().Be(0);
    }

    [Fact]
    public void A_list_of_keys_over_one_mebibyte_is_refused_for_its_size()
    {
        ClaudeNames(_named);
        Round(_named, "the beds", Newest);

        var run = Run("""[{"sessionId":"s1","stage":"CodeReview","number":1}]""".PadRight((1024 * 1024) + 1), "--findings-many", "--keys-file", "-", "--claude-folder");

        run.Code.Should().Be(65);
        run.Err.Should().Contain("bytes of keys");
        run.Out.Should().BeEmpty();
    }

    [Fact]
    public void The_folder_that_a_window_gives_is_read_the_same_way_and_never_that_of_the_entry()
    {
        ClaudeNames(_named);
        Round(_named, "of the entry", Newest);
        Round(_around, "of the window", Newest.AddDays(-1));

        var log = Parsed(Run("", _around, ["--log", "--paged", "--given-folder"]));

        Subjects(log).Should().Equal("of the window");
        log["store"]!["dataDir"]!.GetValue<string>().Should().Be(_around);
        log["store"]!["client"]!.GetValue<string>().Should().Be("none");
        var id = log["store"]!["id"]!.GetValue<string>();
        Run("", _named, ["--log", "--paged", "--given-folder", "--store", id]).Code.Should().Be(75);
        Run("", _root.At("unplugged"), ["--log", "--paged", "--given-folder"]).Code.Should().Be(74);
    }

    [Fact]
    public void Without_the_flags_the_log_is_what_it_was()
    {
        ClaudeNames(_named);
        Round(_around, "of the window", Newest);

        var log = Parsed(Run("", _around, ["--log", "--paged"]));

        log["store"].Should().BeNull();
        log["rounds"]![0]!["row"].Should().BeNull();
        log["rounds"]![0]!["sessionId"]!.GetValue<string>().Should().Be("s1");
        Run("", _around, ["--log", "--paged", "--store", "0123456789abcdef"]).Code.Should().Be(65, "a store is named only together with --claude-folder or --given-folder");
        Run("", "--log", "--claude-folder").Code.Should().Be(65, "without --paged the answer could not name its folder, as if the server were an older one");
    }
}
