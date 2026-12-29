using System.Text.RegularExpressions;
using CoaiMcp.Runners.Consultation;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Runners.Reviewers;
using CoaiMcp.Runners.Toolchain;
using CoaiMcp.Runners.Worktrees;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E3 s7 t1 — the vendor seam of the coder (judgement S5, S6; SPEC C2 and C6). d1: one type per vendor gives the probe, the argv, the unit's properties, its working directory, its environment, its home, its sign-in recipe, its program and the id of its
/// prompt, and claude's values are what they were. d2: a handle carries the vendor. d3 and d4: <c>shared/coder-boundary-releases.json</c> is the one table, and it is filled only from the judgement file. d5: the seam is built for every combination of verdicts.
/// </summary>
/// <remarks>
/// No CLI is started and no unit is made: the seam is values, and a vendor of these tests (<see cref="SeamProbeVendor"/>) stands in for codex and agy, which have no type yet. The real repository files are read as the product's two reference documents.
/// </remarks>
public sealed class ACoderVendorSeamTests
{
    private const string Session = "67289235-65f7-40b5-9532-e63515d90f30";
    private const string Job = "job-a";
    private const string W = "/w/coai-coder-job-a";
    private const string M = "/w/main";
    private const string J = "/w/job";
    private const string Guard = "/w/job/coder/guard";

    private static BoundaryHost NoHome() => new(BoundaryPlatform.Linux, "/nonexistent/home", string.Empty, string.Empty, "systemd-run", "systemctl", string.Empty, string.Empty);

    private static BoundaryJob TheJob() => new("job-a", new CoderTree(W, M, "gitdir: /w/main/.git/worktrees/job-a\n"), J, NetworkChoice.None("t"), NetworkChoice.None("t"), 2000);

    private static readonly CoderProgram Program = new("/usr/bin/true", string.Empty, string.Empty);

    private static string Json(string verdict, string measured = "[]", bool launchable = true) =>
        $$"""
        { "version": 1, "judgement": "j.md",
          "shared": [ { "id": "U1", "class": "pre" } ],
          "vendors": [ { "id": "probe", "verdict": "{{verdict}}", "launchable": {{(launchable ? "true" : "false")}}, "results": "r.md", "measured": {{measured}}, "properties": [ { "id": "PR-1", "class": "launch" } ], "pending": [] } ] }
        """;

    private const string OneRelease = """[ { "release": "1.0.0", "measuredOn": "a day", "what": "history", "resultsHeading": "H", "judgementHeading": "J", "programs": [ { "file": "probe", "sha256": "0000000000000000000000000000000000000000000000000000000000000000" } ] } ]""";

    // ---------- d1: claude is what it was ----------

    private static string[] Measured(string tree) =>
    [
        "-p", "--output-format", "json", "--restricted", "--tools", "Read,Edit,Write,Glob,Grep", "--permission-mode", "acceptEdits",
        "--permission-prompts", "none", "--strict-mcp-config", "--add-dir", tree,
    ];

    [Fact]
    public void D1_TheClaudeVendor_UnitValues_AreTheListsE2Recorded()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a systemd unit is given Linux paths: a Windows path (a drive colon, a backslash) cannot be one, and /w/... is not absolute there");
        var claude = CoderVendors.Claude;
        string[] e2 =
        [
            "ProtectSystem=strict", "ProtectHome=tmpfs", "TemporaryFileSystem=/run/user", "TemporaryFileSystem=/mnt", "TemporaryFileSystem=/dev/shm", "InaccessiblePaths=-/run/WSL", "InaccessiblePaths=-/var/lib/coai/slots",
            $"TemporaryFileSystem={M}:ro", $"BindReadOnlyPaths={M}/.git", "BindReadOnlyPaths=/w", $"BindPaths={W}", $"BindReadOnlyPaths={W}/.git", $"TemporaryFileSystem={J}:ro", $"BindPaths={J}/coder/claude", $"BindPaths={J}/coder-temp/claude/tmp:{BoundaryUnit.UnitTemp}", $"BindPaths={J}/coder-temp/claude/vartmp:{BoundaryUnit.UnitVarTemp}",
            // C3 item 2: the real sign-in file of codex (whose coder gets a copy) is in no unit, claude's coder unit included.
            "InaccessiblePaths=-/nonexistent/home/.codex/auth.json",
            "InaccessiblePaths=-/nonexistent/home/.gemini/antigravity-cli/antigravity-oauth-token",
            "NoNewPrivileges=yes", "PrivateUsers=yes", "RestrictSUIDSGID=yes", "LockPersonality=yes", "ProtectKernelTunables=yes", "ProtectControlGroups=yes", "Nice=10", "LimitCORE=0",
            "PrivateNetwork=no",
            "RuntimeMaxSec=300", "TimeoutStopSec=10", "MemoryMax=2000M", "MemorySwapMax=0",
        ];

        claude.UnitProperties(NoHome(), TheJob(), Program, TimeSpan.FromMinutes(5)).Should().Equal(e2);
        claude.UnitProperties(NoHome(), TheJob(), Program, TimeSpan.FromMinutes(5)).Should().Equal(CoderUnit.Properties(NoHome(), TheJob(), Program, TimeSpan.FromMinutes(5)));
        claude.WorkingDirectory(TheJob()).Should().Be(W, "claude's unit starts in the worktree");
        claude.Environment(NoHome(), TheJob()).Select(pair => pair.Key).Should().Equal("PATH", "HOME", "TMPDIR", "LANG", "TERM", "NO_COLOR", "GIT_TERMINAL_PROMPT");
        claude.Environment(NoHome(), TheJob()).Should().Equal(CoderUnit.Environment(NoHome(), TheJob()));
        var home = claude.Home(TheJob());
        (home.Home, home.SignInFile).Should().Be(($"{J}/coder/claude/home", $"{J}/coder/claude/home/.claude/.credentials.json"));
        home.Folders.Should().Equal(TheJob().CoderFolders);
        claude.SignIn.Should().Be(new CoderSignInRecipe.BindRealFile(".claude/.credentials.json"));
        claude.PromptId.Should().Be("coder");
        claude.Id.Should().Be("claude");
    }

    [Fact]
    public void D3_AVendorIsLaunchableOnlyWhenTheVerdictIsShipAndTheMarkIsOn_WhateverItsHistoryHolds()
    {
        foreach (var (verdict, measured, mark, launches) in new[] { ("ship", OneRelease, true, true), ("ship", "[]", true, true), ("ship", OneRelease, false, false), ("ship", "[]", false, false), ("refuse", OneRelease, true, false), ("refuse", "[]", true, false) })
        {
            var table = CoderBoundaryTable.Parse(Json(verdict, measured, mark));

            table.Row("probe")!.Ships.Should().Be(launches, $"verdict {verdict}, mark {mark}, history {(measured == "[]" ? "none" : "one")}");
            table.LaunchableVendors.Should().Equal(launches ? ["claude", "probe"] : ["claude"]);
        }

        CoderBoundaryTable.Parse(Json("ship", "[]", launchable: false)).WhyNot("probe").Should().Contain("not launchable yet");
        CoderBoundaryTable.Parse(Json("ship", OneRelease)).Row("probe")!.LastMeasured!.Release.Should().Be("1.0.0", "the last measure is what a job's record names beside the installed release");
    }

    private static string Repo() => Path.GetDirectoryName(Path.GetDirectoryName(SharedFixtures.PathOf("coder-boundary-releases.json")))!;

    // ---------- d4: the table is filled only from the judgement file ----------

    private static string Section(string text, string heading)
    {
        var lines = text.Split('\n');
        var at = Array.FindIndex(lines, line => line.StartsWith('#') && line.TrimStart('#').Trim() == heading);
        if (at < 0)
        {
            return string.Empty;
        }

        var level = lines[at].TakeWhile(c => c == '#').Count();
        var end = Array.FindIndex(lines, at + 1, line => line.StartsWith('#') && line.TakeWhile(c => c == '#').Count() <= level);

        return string.Join('\n', lines[at..(end < 0 ? lines.Length : end)]);
    }

    private static IReadOnlyDictionary<string, string> JudgementIds(string judgement)
    {
        var section8 = judgement.Split("\n## 8. ")[1].Split("\n## 9. ")[0];

        return Regex.Matches(section8, @"^\| \*{0,2}([A-Z]+(?:-[A-Z]+)?-?\d+)\*{0,2} \| .* \| ([^|]+) \| [^|]*\|$", RegexOptions.Multiline | RegexOptions.CultureInvariant)
            .ToDictionary(match => match.Groups[1].Value, match => Regex.Match(match.Groups[2].Value.Trim(), "^(pre|launch|turn|release)").Value);
    }

    private static string JudgementVerdict(string judgement, string vendor)
    {
        var row = judgement.Split('\n').FirstOrDefault(line => line.StartsWith($"| {vendor} |", StringComparison.Ordinal)) ?? string.Empty;

        return row.Contains("**ship", StringComparison.Ordinal) ? "ship" : row.Contains("**refuse", StringComparison.Ordinal) ? "refuse" : string.Empty;
    }

    /// <summary>Everything wrong between the table and the two documents it is filled from: results (one text per vendor) and the judgement. Empty when there is nothing.</summary>
    private static IReadOnlyList<string> Problems(CoderBoundaryTable table, Func<string, string> resultsOf, string judgement)
    {
        var problems = new List<string>();
        var ids = JudgementIds(judgement);
        foreach (var property in table.Shared.Concat(table.Vendors.SelectMany(row => row.Properties)))
        {
            if (!ids.TryGetValue(property.Id, out var kind))
            {
                problems.Add($"the id {property.Id} is not listed by the judgement");
            }
            else if (kind != property.Class)
            {
                problems.Add($"the id {property.Id} has the class {property.Class} and the judgement says {kind}");
            }
        }

        foreach (var row in table.Vendors)
        {
            if (JudgementVerdict(judgement, row.Id) != row.Verdict)
            {
                problems.Add($"the verdict of {row.Id} is {row.Verdict} and the judgement says '{JudgementVerdict(judgement, row.Id)}'");
            }

            foreach (var measure in row.Measured)
            {
                var results = resultsOf(row.Id);
                problems.AddRange(MeasureProblems(row.Id, measure, results, judgement));
            }

            problems.AddRange(row.Pending.Where(id => !ids.ContainsKey(id)).Select(id => $"the pending id {id} is not listed by the judgement"));
        }

        return problems;
    }

    /// <summary>What is wrong between one record of the history and the two documents: a results heading that is not there, a program sha256 that is under none of the record's results headings, a judgement heading that is not there or that does not name the release.</summary>
    private static IEnumerable<string> MeasureProblems(string vendor, CoderMeasure measure, string results, string judgement)
    {
        var heard = Section(results, measure.ResultsHeading);
        if (heard.Length == 0)
        {
            yield return $"{vendor} {measure.Release}: the results heading '{measure.ResultsHeading}' is not there";
        }

        var later = measure.LaterResultsHeadings.Select(heading => Section(results, heading)).ToList();
        foreach (var heading in measure.LaterResultsHeadings.Where(heading => Section(results, heading).Length == 0))
        {
            yield return $"{vendor} {measure.Release}: the later results heading '{heading}' is not there";
        }

        foreach (var program in measure.Programs.Where(program => heard.Length > 0 && !new[] { heard }.Concat(later).Any(text => text.Contains(program.Sha256, StringComparison.OrdinalIgnoreCase))))
        {
            yield return $"{vendor} {measure.Release}: the sha256 of {program.File} is not under a results heading of the record";
        }

        var judged = Section(judgement, measure.JudgementHeading);
        if (judged.Length == 0)
        {
            yield return $"{vendor} {measure.Release}: the judgement heading '{measure.JudgementHeading}' is not there";
        }
        else if (!string.Join('\n', judged.Split('\n').Skip(1)).Contains(measure.Release.Replace("codex-cli ", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal))
        {
            yield return $"{vendor} {measure.Release}: the judgement section does not name the release";
        }
    }

    private const string Judgement = """
        # Judgement
        ## 1. Verdicts
        | Vendor | Release | Verdict |
        |---|---|---|
        | probe | 1.0.0 | **ship** |
        ## 8. Properties
        | Id | Property | Class | Rows |
        |---|---|---|---|
        | U1 | the worktree | pre | B1 |
        | PR-1 | something | launch | B2 |
        ## 9. End
        ## Judgement of 1.0.0
        probe 1.0.0 ships.
        """;

    private static string Results(string sha) => $"# Results\n## Measure of 1.0.0\nthe program {sha}\n## Next\n";

    private static CoderBoundaryTable TableOf(string verdict = "ship", string heading = "Measure of 1.0.0", string judging = "Judgement of 1.0.0", string sha = null!) =>
        CoderBoundaryTable.Parse(Json(verdict, $$"""[ { "release": "1.0.0", "resultsHeading": "{{heading}}", "judgementHeading": "{{judging}}", "programs": [ { "file": "probe", "sha256": "{{sha ?? new string('a', 64)}}" } ] } ]"""));
}
