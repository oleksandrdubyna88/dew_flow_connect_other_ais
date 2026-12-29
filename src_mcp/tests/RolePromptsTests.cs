using Xunit;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Server;
using FluentAssertions;

namespace CoaiMcp.Tests;

/// <summary>
/// The shipped defaults must live INSIDE the binary, and a prompt is found by its own id.
/// </summary>
/// <remarks>
/// <para>Found by the first real run (2026-08-31): the release asset carries one file — the
/// executable — while the prompts shipped as content copied beside it. In the test output they were
/// present (the project reference copies them), so 125 green tests said nothing about it; installed
/// from the release, every `review_plan` died with "An error occurred invoking 'review_plan'".</para>
/// <para>Keyed by PROMPT id since 2026-09-12. A role used to have exactly one prompt whose file name
/// this class knew by a switch statement; a role a person defines has prompts this build has never
/// heard of, and the file it wants is named by the prompt.</para>
/// </remarks>
public sealed class RolePromptsTests : IDisposable
{
    /// <summary>Every temporary directory this class made, gone when it ends.</summary>
    public void Dispose()
    {
        _data.Dispose();
    }
    private readonly TempDir _data = TempDir.For("coai-prompts-");

    /// <summary>
    /// A line only that prompt carries, for each role whose text says something unmistakable.
    /// </summary>
    /// <remarks>
    /// The markers cannot be derived — they are facts about the prose — but WHICH roles are checked
    /// can be, and is: the theory walks the catalog's roles and looks each one's general prompt up
    /// here, so a shipped role added without a marker fails rather than going unchecked. (codex, on
    /// story B1's code round.)
    /// </remarks>
    private static readonly Dictionary<string, string> Markers = new(StringComparer.Ordinal)
    {
        ["PlanCritique"] = "PLAN",
        // Never checked before this theory walked the catalog: the enum it used to walk had five
        // values mapping onto four files, and Conventions was the one that fell through.
        ["Conventions"] = "# Conventions reviewer",
        ["Architecture"] = "# Architecture reviewer",
        ["SecurityReliability"] = "SECURITY AND RELIABILITY",
        ["UxDxPerformance"] = "CODE ONLY: no browser",
        ["DocumentReview"] = "independent reviewer of a DOCUMENT",
        ["DocumentSummary"] = "Put the account in `notes`",
        // The feature stage's one role (S2.1 of the feature-review plan): the whole, not a slice.
        ["FeatureReview"] = "independent reviewer of a FEATURE",
        ["TestsReview"] = "independent reviewer of the TESTS",
    };

    public static TheoryData<string> ShippedRoles()
    {
        var data = new TheoryData<string>();
        foreach (var role in RoleCatalog.Builtin.Roles)
        {
            data.Add(role.Id);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ShippedRoles))]
    public void ShippedDefault_ComesFromTheAssembly_NotTheFilesystem(string roleId)
    {
        Markers.Should().ContainKey(roleId,
            "a shipped role needs a line of its own text here, or this theory checks nothing about it");

        // Embedded, so this holds for a binary installed ALONE from a release asset.
        var text = RolePrompts.ShippedDefaultFor(RoleCatalog.Builtin.UniversalFor(roleId).Id);

        OneLine(text).Should().Contain(Markers[roleId], $"{roleId}'s own general prompt");
    }

    /// <summary>
    /// Every prompt the catalog names, not every value of an enum.
    /// </summary>
    /// <remarks>
    /// It walked the enum, which had five values mapping onto four files — <c>Conventions</c> fell
    /// through a switch's default to the UX-DX prompt — so this checked four of the twenty-five
    /// texts and one of them twice. The seed knows what shipped, so the loop reads it, and the
    /// narrow lenses are held to the promise for the first time.
    ///
    /// Whitespace is collapsed before the search: the sentence is wrapped mid-phrase in twelve of
    /// the files, and a substring test that reads a line break as a missing instruction would have
    /// reported a defect in the prompts rather than in itself.
    /// </remarks>
    [Fact]
    public void EveryDefault_AsksForTheHonestEmptyAnswer()
    {
        foreach (var prompt in RoleCatalog.Builtin.Roles.SelectMany(r => r.Prompts))
        {
            OneLine(RolePrompts.ShippedDefaultFor(prompt.Id)).Should().Contain("empty findings list",
                $"{prompt.Id}: a reviewer told to always find something will always find something");
        }
    }

    private static string OneLine(string text) =>
        System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ");

    [Fact]
    public void OverrideWins_AndRestoreBringsTheShippedTextBack()
    {
        var prompts = new RolePrompts(_data);
        var architecture = RoleCatalog.Builtin.UniversalFor(RoleCatalog.ArchitectureRole).Id;
        var shipped = prompts.For(architecture);

        prompts.Override(architecture, "review it my way");
        prompts.For(architecture).Should().Be("review it my way");

        prompts.RestoreDefault(architecture);
        prompts.For(architecture).Should().Be(shipped, "restore is byte-exact");
    }

    [Fact]
    public void ANarrowLensHasItsOwnText_AndItsOwnOverride()
    {
        // The override layer was always keyed by prompt id underneath; what changed is that the
        // public surface admits it, which is what a role with prompts this build never shipped needs.
        var prompts = new RolePrompts(_data);
        prompts.For("arch-naming").Should().NotBe(prompts.For("architecture"));

        prompts.Override("arch-naming", "look at the names");
        prompts.For("arch-naming").Should().Be("look at the names");
        prompts.For("architecture").Should().NotBe("look at the names", "one lens's override is not another's");
    }

    /// <summary>
    /// Writing a prompt cannot reach outside the prompts directory either.
    /// </summary>
    /// <remarks>
    /// The read path was guarded and the WRITE path was not, which is the seam codex found: an
    /// editor calling `Override("../../settings", text)` would have written wherever the id pointed
    /// while `For` sanitised the same id. The prompt store is about to gain a caller in the
    /// extension, and a boundary only half a type honours is not one.
    /// </remarks>
    [Fact]
    public void OverridingAPromptWhoseIdIsAPath_WritesInsideThePromptsDirectory()
    {
        var prompts = new RolePrompts(_data);

        prompts.Override("../../escaped", "somebody else's file");

        var written = Directory.GetFiles(_data, "*", SearchOption.AllDirectories);

        written.Should().ContainSingle().Which.Should()
            .StartWith(Path.Combine(_data, "prompts"), "nothing this wrote may sit outside the directory it owns");
        Path.GetFileName(written[0]).Should().Be(".._.._escaped.md",
            "the separators are what made it a path, and they are what is replaced");
    }

    [Fact]
    public void RestoringAnUnoverriddenPrompt_IsNotAnError()
    {
        var prompts = new RolePrompts(_data);
        var act = () => prompts.RestoreDefault("plan-critique");

        act.Should().NotThrow();
    }
}
