using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Resolving a path through links is ONE road — <c>RealPath</c> — and every other reader of a link says why it is
/// not a containment decision.
/// </summary>
/// <remarks>
/// <para><b>The class, counted mechanically (2026-11-01).</b> The same hand-written walk, taking
/// <c>ResolveLinkTarget(…).FullName</c> for a link, stood at four sites: the document reader, the worktree
/// deletion guard, the worktree path comparison and the guard's own resolver. A walk like that never resolves the
/// directories INSIDE a link's target and folds a <c>..</c> in link text lexically. This scan is what was written
/// BEFORE the fix, per <c>common/security.md</c>: its first failure is the list of sites.</para>
/// <para>Every remaining reader of <c>.LinkTarget</c> is listed with its reason. A new one fails this test and has
/// to be added here — with a reason that it decides nothing about containment — or to use the shared resolver.</para>
/// </remarks>
public sealed class TheLinkResolverIsOneRoadTests
{
    private const string TheResolver = "src_mcp/runners/Files/RealPath.cs";

    /// <summary>Readers of the raw link text, and why each is not a containment decision.</summary>
    private static readonly Dictionary<string, string> RawReaders = new()
    {
        ["src_mcp/runners/Files/OwnedPaths.cs"] = "reports a link's stored text, one level, for ownership checks of the product's own links",
        ["src_mcp/runners/Files/Junctions.cs"] = "reads back the link the product just made, one level, to verify it",
        ["src_mcp/runners/Snapshots/SnapshotPlanner.cs"] = "asks whether the entry ITSELF is a link, to name it and never follow it",
        ["src_mcp/runners/Files/HandleRead.cs"] = "reads the kernel's own name for an open handle (/proc/self/fd/N), which is already real",
        ["src_mcp/runners/Files/PrivateFolder.cs"] = "refuses a folder that is itself a link",
        ["src_mcp/src/Server/Keys/KeyFolder.cs"] = "refuses the key store's folder (or its parent) when it is itself a link and never follows it; the store lives in the product's own data folder, and a link there would hide where a key is written",
        ["src_mcp/src/Server/Keys/KeySession.cs"] = "refuses a pool.lock that is itself a link and never opens through it: a link there could point the lock, and the mode set on it, at another file",
        ["src_mcp/src/Server/Keys/KeySourceReader.cs"] = "refuses a keys file that is itself a link and never reads through it; the person names the real file",
        ["src_mcp/runners/Files/BoundedFile.cs"] = "refuses a file that is itself a link, on a path the product owns",
        ["src_mcp/src/Server/RolePrompts.cs"] = "refuses an override file or its folder that is itself a link and reads no text through it; the folder is the product's own data folder, and the refusal is shown beside the prompt",
        ["src_mcp/runners/Context/ContextAssembler.cs"] = "names an untracked link git listed, and never follows it; git lists no path through a link",
        ["src_mcp/src/Install/ClaudeMod.cs"] = "refuses a mods folder, or the mod folder, that is itself a link and never follows it; the folder is under the person's own Claude config folder, and a link there would send the files the installer writes (and deletes) to another place",
    };

    [Fact]
    public void NoProductionCodeResolvesALinkTargetByItself()
    {
        var sites = ProductionSources.FilesMatching(new Regex(@"\bResolveLinkTarget\b"));

        sites.Keys.Should().BeEmpty(
            "ResolveLinkTarget(...).FullName never resolves the directories inside a link's target and folds `..` lexically; "
            + "a containment decision goes through RealPath. Found: {0}", string.Join(", ", sites.Select(site => $"{site.Key} x{site.Value}")));
    }

    [Fact]
    public void EveryReaderOfRawLinkText_IsEitherTheResolverOrListedWithItsReason()
    {
        var readers = ProductionSources.FilesMatching(new Regex(@"\.LinkTarget\b")).Keys.Except([TheResolver]).Order(StringComparer.Ordinal).ToList();

        readers.Should().Equal(RawReaders.Keys.Order(StringComparer.Ordinal),
            "a new reader of .LinkTarget is a new place that may decide containment from a link; it uses RealPath or is listed here with its reason");
    }

    /// <summary>
    /// Production files that spell BOTH a <c>GetFullPath(</c> and a <c>StartsWith(</c> — the shape of a LEXICAL containment check — and why
    /// each is safe. A new one fails this test: it routes through <c>RealPath</c>, or it is listed here with its reason.
    /// </summary>
    private static readonly Dictionary<string, string> LexicalByDesign = new()
    {
        ["src_mcp/runners/Acp/AcpReadBoundary.cs"] = "a reader's request is placed lexically, then every component is lstat-ed (LinkOnTheWay refuses ANY link) and the bytes are read by handle whose own name is verified (HandleRead)",
        ["src_mcp/runners/Consultation/FilesystemInvariant.cs"] = "compares two paths git itself printed (absolute, already real) to fingerprint a repository; decides no access",
        ["src_mcp/runners/Files/AtomicFile.cs"] = "names a temp file beside the target; no containment decision, and StartsWith is on a file NAME",
        ["src_mcp/runners/Files/Junctions.cs"] = "classifies a link target as local or network by its spelling (and reads back the link the product made); it deletes and reads nothing by it",
        ["src_mcp/runners/Worktrees/SubmoduleMounts.cs"] = "decides which declared mounts of a tree the product made are INSPECTED (read-only git status); nothing is deleted by it, and the tree's removal is guarded by RealPath",
        ["src_mcp/runners/Worktrees/SubmodulePopulator.cs"] = "the clone source IS the folded path it checked: NoLinksBetween lstat-s every directory from the checkout down to it, so no link can sit on the way",
        ["src_mcp/src/Acp/KimiClearMarkerMode.cs"] = "deletes one file whose DIRECT parent string equals the product's own lock root and whose name matches 16 hex digits plus .survivors.json; a link there is unlinked, never followed",
        ["src_mcp/src/PlanReportMode.cs"] = "--plan-report folds the folder argument only to NAME the items below it and reads no file through it: the walk skips every link (a reparse point) and descends only by directory name; the StartsWith is over the recorded workItem STRINGS, a text comparison that opens nothing",
        ["src_mcp/src/Server/RoleJobs/CoderCommits.cs"] = "folds the names git itself printed for the coder's own worktree only to OPEN those files for the key search, skipping every link and every missing file; it decides no access and writes nothing, and the StartsWith is over a field of git's raw diff (a leading colon), a text, not a path",
        ["src_mcp/src/Server/QuestionConsult/QuestionConsultSettings.cs"] = "a deny-list of places: every root is compared as written AND at its RealPath, and a root that cannot be resolved is refused",
        ["src_mcp/src/Server/Backup/BackupRestoreStatusFile.cs"] = "makes the full path of the status file the caller named, and its StartsWith is on a STEP NAME (\"place:\"), never a path; the file is the caller's own and no containment is decided by it",
        ["src_mcp/src/Server/Backup/BackupSettings.cs"] = "judges the spelled backup folder against the data folder (equal, inside, holds) WITHOUT asking the disk, because the folder is usually a network share and a check of one can hang; it is a refusal of a setting, not an access decision, and nothing is read or written through the path. The server judges again on real paths when a run starts (E1.S4)",
        ["src_mcp/src/Server/Keys/KeySourceReader.cs"] = "folds the keys-file path only to NAME the source (`file:<path>`); every StartsWith in it is over a variable NAME (COAI_CLAUDE_KEY_) or a source label, never a path, and the file is judged by its own mode and size before it is read",
        ["src_mcp/src/Server/Keys/KeySourceSync.cs"] = "folds the keys-file path only to NAME the source; the StartsWith is over an environment variable NAME (COAI_CLAUDE_KEY_), not a path",
        ["src_mcp/src/Server/Keys/KeyScanner.cs"] = "--keys scan folds the path argument and compares it with the key store's own folder only to SKIP the store (so the keys are not reported as found in their own files); the walk skips every link and reads by name, and the answer is a path and a key id — it decides no access and reads nothing through a link",
        ["src_mcp/src/ValidateToolchainMode.cs"] = "--validate-toolchain folds the repository argument only to give git its working folder and to NAME the repository in the answer; the product opens nothing through it (git reads the objects, never the working tree), and the StartsWith is over the argument TEXT (a flag is refused), not a path",
        ["src_mcp/src/ValidateWorkMode.cs"] = "--validate-work folds the folder argument only to open it as the plan root; the StartsWith is over the argument TEXT (a flag is refused), and every read below the root goes through DiskWorkFolder, which skips every link (a reparse point) for folders and files alike; the tool twin refuses a link on the way (ValidateWorkTool.LinkOnTheWay)",
    };

    [Fact]
    public void EveryLexicalContainmentShape_IsEitherRoutedThroughRealPathOrListedWithItsReason()
    {
        var shaped = ProductionSources.FilesMentioning("GetFullPath(").Keys
            .Intersect(ProductionSources.FilesMentioning("StartsWith(").Keys)
            .Order(StringComparer.Ordinal)
            .ToList();

        shaped.Should().Equal(LexicalByDesign.Keys.Order(StringComparer.Ordinal),
            "a file that folds a path with GetFullPath and then tests StartsWith is a lexical containment check, which cannot see a link; "
            + "route it through RealPath, or list it here with the reason it is safe. A stale entry fails too.");
    }

    [Fact]
    public void TheScansStillSeeTheirKnownInstances_SoAReformatCannotTurnThemIntoAPass()
    {
        ProductionSources.FilesMatching(new Regex(@"\.LinkTarget\b")).Keys.Should().Contain(RawReaders.Keys,
            "each listed reader really reads .LinkTarget; a stale entry would hide a missing scan");
        ProductionSources.Files().Should().HaveCountGreaterThan(200);
    }
}
