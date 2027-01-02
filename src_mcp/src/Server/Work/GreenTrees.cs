using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoaiMcp.Core.Toolchain;
using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server.Work;

/// <summary>
/// One record of a green round (epoch 3 E5 s3 t2): the check id that was green, the inputs that give the id again, the commit that was checked, when, and where the record came from.
/// </summary>
/// <param name="CheckId">The id; also the file's name.</param>
/// <param name="RepositoryId">The repository the record is for (<see cref="GreenTrees.IsRepositoryId"/>).</param>
/// <param name="CommitTree">The tree id of the commit.</param>
/// <param name="BaseTree">The tree id of the base the resolution read.</param>
/// <param name="PlanDigest">The digest of the resolved step plan.</param>
/// <param name="FormatVersion">The version of the format of the id.</param>
/// <param name="Commit">The commit that was checked (a job's head, a candidate or a base).</param>
/// <param name="Time">When the record was written, ISO 8601 with the offset.</param>
/// <param name="Source"><c>job</c>, <c>candidate</c> or <c>base</c>.</param>
internal sealed record GreenRecord(string CheckId, string RepositoryId, string CommitTree, string BaseTree, string PlanDigest, int FormatVersion, string Commit, string Time, string Source);

/// <summary>What <see cref="GreenTrees.Record"/> answers.</summary>
internal abstract record GreenWrite
{
    /// <summary>The record is a file now.</summary>
    public sealed record Written(GreenRecord Record, string Path) : GreenWrite;

    /// <summary>Nothing was written, and the sentence says why.</summary>
    public sealed record Refused(string Sentence) : GreenWrite;

    private GreenWrite() { }
}

/// <summary>
/// The green records (epoch 3 E5 s3 t2; SPEC section E, plan gate F0): for a check id whose checks were green, one small file <c>&lt;data&gt;/work/trees/&lt;repository id&gt;/&lt;check id&gt;.json</c>. A caller that finds a record for the id of a candidate runs no step again; a caller that finds none checks. Only green is recorded:
/// the one writer is called by a round that ended green and by nothing else.
/// </summary>
/// <remarks>
/// <para><b>Nothing is trusted from the folder.</b> A path is made only from two ids that have been proved to have their strict shapes (<see cref="IsRepositoryId"/>, <see cref="CheckId.IsId"/>). A file is a record only when it is a regular file (a link is not followed, a folder is no file), small (<see cref="MaxBytes"/>), parses (as the JSON library does: an unknown or a double key passes, and the hash below still decides), is of this repository,
/// gives its own name again from its inputs (<see cref="CheckId.Hash"/> of the commit tree, the base tree, the plan digest and the version) and names a source, a commit and a time that are facts. Anything else is no record, and the caller checks again.</para>
/// <para><b>What keeps a record honest (E5-S16 of the security verify).</b> Not a signature: the file's name is a hash of four values that everybody can compute. The only thing that keeps a record true is that no unit can write <c>&lt;data&gt;/work/trees</c> (every unit has a read-only file system but the folders bound writable for the job), and that it is hidden when the data folder is under <c>/home</c>.
/// The folder of a repository must be a real folder: a link in its place is neither read nor written through. For the caller (s5): a record with the source <c>job</c> may be written only for a round with no excused test (a coder job's round can be green with one re-run, a candidate's cannot).</para>
/// <para><b>A write is a temporary file and a rename</b> (<see cref="AtomicFile"/>): a reader sees the old record or the new one, never half of one.</para>
/// <para><b>Retention.</b> <see cref="Sweep"/> keeps <see cref="KeepDays"/> days and the newest <see cref="KeepNewest"/> records of a repository, judged by the file's own time; it removes only regular files whose name is a check id and <c>.json</c>, in that repository's folder. It runs when it is asked (a run asks at its start), never inside a write.</para>
/// </remarks>
internal sealed partial class GreenTrees(string dataDir, TimeProvider clock)
{
    /// <summary>A record older than this many days is swept.</summary>
    public const int KeepDays = 30;

    /// <summary>The most records of one repository the sweep keeps.</summary>
    public const int KeepNewest = 500;

    /// <summary>A record of a job's head that ended green.</summary>
    public const string SourceJob = "job";

    /// <summary>A record of a candidate whose round was green.</summary>
    public const string SourceCandidate = "candidate";

    /// <summary>A record of a base commit that was checked.</summary>
    public const string SourceBase = "base";

    /// <summary>The most bytes of a record that is read.</summary>
    public const int MaxBytes = 64 * 1024;

    [GeneratedRegex(@"^[0-9a-f]{16}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RepositoryShape { get; }

    [GeneratedRegex(@"^[0-9a-f]{64}\.json\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RecordName { get; }

    /// <summary>True only for a repository id: 16 lower-case hex characters.</summary>
    public static bool IsRepositoryId(string? text) => text is not null && RepositoryShape.IsMatch(text);

    /// <summary>The repository id of a common git folder: the first 16 hex digits of the SHA-256 of its path text. No path is in it.</summary>
    public static string RepositoryIdOf(string commonGitDir) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(commonGitDir)))[..16].ToLowerInvariant();

    /// <summary>The folder of a repository's records. The caller has checked the id.</summary>
    public string FolderOf(string repositoryId) => Path.Combine(dataDir, "work", "trees", repositoryId);

    /// <summary>The data folder this store lives in.</summary>
    internal string DataDir => dataDir;

    /// <summary>Writes the record of a green round for <paramref name="inputs"/>: one file, by a temporary file and a rename.</summary>
    public GreenWrite Record(string repositoryId, CheckIdInputs inputs, string commit, string source)
    {
        if (!IsRepositoryId(repositoryId))
        {
            return new GreenWrite.Refused("The repository id is not of its strict shape (16 lower-case hex characters), so no record was written.");
        }

        if (!CheckId.IsTreeId(inputs.CommitTree) || !CheckId.IsTreeId(inputs.BaseTree) || !CheckId.IsId(inputs.PlanDigest) || inputs.Version < 1)
        {
            return new GreenWrite.Refused("The inputs of the check id are not of their strict shapes, so no record was written.");
        }

        if (!CoaiMcp.Runners.Worktrees.CandidateGit.IsFullId(commit) || source is not (SourceJob or SourceCandidate or SourceBase))
        {
            return new GreenWrite.Refused("The commit is not a full commit id or the source is not job, candidate or base, so no record was written.");
        }

        var id = CheckId.Hash(inputs);
        var record = new GreenRecord(id, repositoryId, inputs.CommitTree, inputs.BaseTree, inputs.PlanDigest, inputs.Version, commit, clock.GetUtcNow().ToString("o", CultureInfo.InvariantCulture), source);
        var folder = FolderOf(repositoryId);
        var path = Path.Combine(folder, id + ".json");
        try
        {
            if (RealPath.Lstat(folder).Kind is not (CoaiMcp.Runners.Files.EntryKind.Missing or CoaiMcp.Runners.Files.EntryKind.Directory))
            {
                return new GreenWrite.Refused("The folder of this repository's records is a link or a file, not a folder, so nothing was written through it.");
            }

            Directory.CreateDirectory(folder);
            AtomicFile.Write(path, JsonSerializer.Serialize(record, IntegrationJsonContext.Default.GreenRecord), AtomicFile.SharingRetry);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new GreenWrite.Refused($"The record could not be written: {e.Message}");
        }

        return new GreenWrite.Written(record, path);
    }

    /// <summary>The record of <paramref name="checkId"/> in this repository, or null when there is none — no file, a file that is not a record, a record of another repository or whose inputs do not give its name.</summary>
    public GreenRecord? Find(string repositoryId, string checkId)
    {
        if (!IsRepositoryId(repositoryId) || !CheckId.IsId(checkId))
        {
            return null;
        }

        var path = Path.Combine(FolderOf(repositoryId), checkId + ".json");
        string text;
        try
        {
            if (RealPath.Lstat(FolderOf(repositoryId)).Kind != CoaiMcp.Runners.Files.EntryKind.Directory || RealPath.Lstat(path).Kind != CoaiMcp.Runners.Files.EntryKind.File || new FileInfo(path).Length > MaxBytes)
            {
                return null;
            }

            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        GreenRecord? record;
        try
        {
            record = JsonSerializer.Deserialize(text, IntegrationJsonContext.Default.GreenRecord);
        }
        catch (JsonException)
        {
            return null;
        }

        return record is not null && Stands(record, repositoryId, checkId) ? record : null;
    }

    /// <summary>
    /// Removes the records of <paramref name="repositoryId"/> that are older than <see cref="KeepDays"/> days or beyond the newest <see cref="KeepNewest"/>: regular files of the strict name in that repository's folder, nothing else, no link followed. A cancelled run stops it, without an exception. Answers how many files it removed.
    /// </summary>
    public int Sweep(string repositoryId, CancellationToken ct = default)
    {
        if (!IsRepositoryId(repositoryId))
        {
            return 0;
        }

        var folder = FolderOf(repositoryId);
        var kept = new List<(string Path, DateTime Time, string Name)>();
        try
        {
            if (RealPath.Lstat(folder).Kind != CoaiMcp.Runners.Files.EntryKind.Directory)
            {
                return 0;
            }

            foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
            {
                if (ct.IsCancellationRequested)
                {
                    return 0;
                }

                var name = Path.GetFileName(entry);
                if (RecordName.IsMatch(name) && RealPath.Lstat(entry).Kind == CoaiMcp.Runners.Files.EntryKind.File)
                {
                    kept.Add((entry, File.GetLastWriteTimeUtc(entry), name));
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }

        var oldest = clock.GetUtcNow().UtcDateTime.AddDays(-KeepDays);
        var removed = 0;
        foreach (var (entry, time, index) in kept.OrderByDescending(file => file.Time).ThenBy(file => file.Name, StringComparer.Ordinal).Select((file, index) => (file.Path, file.Time, index)))
        {
            if (ct.IsCancellationRequested)
            {
                break;
            }

            if (index < KeepNewest && time >= oldest)
            {
                continue;
            }

            try
            {
                // Written again by another run since the listing: a new record, so it stays. A write between this line and the next can still be lost; that costs one more check.
                if (File.GetLastWriteTimeUtc(entry) != time)
                {
                    continue;
                }

                File.Delete(entry);
                removed++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A file that could not be removed stays; the next sweep asks again.
            }
        }

        return removed;
    }

    private static bool Stands(GreenRecord record, string repositoryId, string checkId) =>
        string.Equals(record.CheckId, checkId, StringComparison.Ordinal)
        && string.Equals(record.RepositoryId, repositoryId, StringComparison.Ordinal)
        && CheckId.IsTreeId(record.CommitTree)
        && CheckId.IsTreeId(record.BaseTree)
        && CheckId.IsId(record.PlanDigest)
        && CoaiMcp.Runners.Worktrees.CandidateGit.IsFullId(record.Commit)
        && record.Source is SourceJob or SourceCandidate or SourceBase
        && DateTimeOffset.TryParse(record.Time, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _)
        && string.Equals(CheckId.Hash(new CheckIdInputs(record.CommitTree, record.BaseTree, record.PlanDigest, record.FormatVersion)), checkId, StringComparison.Ordinal);
}
