using CoaiMcp.Runners.Files;

namespace CoaiMcp.Server;

/// <summary>What a prune did, for the run's record and for the tests.</summary>
/// <param name="Kept">The restore points kept: the newest <see cref="BackupRetention.Keep"/>.</param>
/// <param name="Expired">Restore points whose <c>complete.json</c> this prune removed.</param>
/// <param name="FoldersRemoved">Dated folders removed whole: no kept manifest names their bytes.</param>
/// <param name="FilesRemoved">Files removed from a folder that is still named by a kept manifest.</param>
/// <param name="StoppedByPin">A restore or a verify holds the series: the prune stopped and a later run takes it up.</param>
/// <param name="Failures">Removals the disk refused; the backup itself is complete all the same.</param>
internal sealed record BackupPruneResult(IReadOnlyList<string> Kept, int Expired, int FoldersRemoved, int FilesRemoved, bool StoppedByPin, int Failures);

/// <summary>
/// Retention (D12): only after a complete backup, the newest seven restore points are kept, and the home then holds exactly the bytes those seven manifests name.
/// </summary>
/// <remarks>
/// <para><b>The order is the safety.</b> An older restore point first stops being one — its <c>complete.json</c> goes — and only then do its bytes go, and only the ones no
/// kept manifest names. Its <c>manifest.json</c> stays while any of its bytes are still named, because the entries whose <c>in</c> is its id are the list of what it holds. Every run prunes
/// EVERY dated folder that is not kept, so a run that was stopped half way is finished by the next. The newest restore point is in the kept set and is never touched.</para>
/// <para><b>A restore pins the series</b> with <c>&lt;home&gt;/pins/&lt;random&gt;.json</c>, written before it reads and removed at its end, and touched again while the restore runs; the prune looks for one before each folder
/// and stops while one is younger than <see cref="PinFresh"/>. A pin older than that is a restore that died, and is ignored. The look and the delete of each folder, and the writing of a pin, are one step each under one lock
/// (<see cref="BackupHomeLock"/>): a pin cannot be written between a prune's look and its delete.</para>
/// <para><b>Nothing is deleted on a manifest's say-so alone</b>: a path comes from the folder's holds (its own manifest), is judged by <see cref="BackupSet"/> and has to resolve BELOW
/// the folder's <c>data</c> folder by real path (<see cref="BackupManifestValidator.ResolveBelow"/>); a folder that is a link is left alone.</para>
/// </remarks>
internal static class BackupRetention
{
    public const int Keep = 7;

    public static readonly TimeSpan PinFresh = TimeSpan.FromHours(24);

    public const string PinsFolder = "pins";

    public static BackupPruneResult Prune(BackupLayout layout, string home, TimeProvider clock, Action<string>? at = null)
    {
        var ids = BackupRestorePoints.Ids(home);
        var points = ids.Select(id => (Id: id, Manifest: BackupPrevious.ManifestOf(layout, home, id))).Where(point => point.Manifest is not null).ToList();
        var kept = points.Take(Keep).ToList();
        var keptIds = kept.Select(point => point.Id).ToHashSet(StringComparer.Ordinal);
        var named = kept.SelectMany(point => point.Manifest!.Files).Select(entry => (entry.In, entry.StoredPath)).ToHashSet();
        var run = new Pruning(layout, home, clock, named, at);
        var stopped = run.ExpireAll(points.Skip(Keep).Select(point => point.Id)) || run.TidyAll(ids.Reverse().Where(id => !keptIds.Contains(id)));

        return run.Result(kept, stopped);
    }

    /// <summary>Whether a pin that is not older than <see cref="PinFresh"/> is in the home. A pins folder that is not there has none; one that cannot be read is not proof that there is none, so it counts as a pin.</summary>
    public static bool IsPinned(string home, TimeProvider clock)
    {
        try
        {
            return FreshPinIn(Path.Combine(home, PinsFolder), clock);
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true; // a pins folder that cannot be read is not proof that there is none: stop
        }
    }

    /// <summary>A file where the pins folder should be is no pin on any host: Linux answers "not a folder" for it, Windows an I/O error, which would read as "cannot be read: stop".</summary>
    private static bool FreshPinIn(string pins, TimeProvider clock) =>
        !File.Exists(pins) && Directory.EnumerateFiles(pins, "*.json").Any(pin => IsFresh(pin, clock));

    private static bool IsFresh(string pin, TimeProvider clock) => clock.GetUtcNow() - new DateTimeOffset(File.GetLastWriteTimeUtc(pin), TimeSpan.Zero) < PinFresh;

    private sealed class Pruning(BackupLayout layout, string home, TimeProvider clock, HashSet<(string In, string StoredPath)> named, Action<string>? at)
    {
        private int _expired;
        private int _folders;
        private int _files;
        private int _failures;

        private BackupHomeLock? _gate;

        public bool Pinned() => IsPinned(home, clock);

        /// <summary>
        /// One decision of the prune, made under the home's lock (<see cref="BackupHomeLock"/>) so that a pin is not written between its look and its delete: true when it did not go ahead because
        /// a pin is there or the lock stayed taken.
        /// </summary>
        private bool Stopped(Action<string> decision, string id)
        {
            using var gate = BackupHomeLock.Take(home, clock);
            if (gate is null || Pinned())
            {
                return true;
            }

            _gate = gate;
            decision(id);
            _gate = null;

            return false;
        }

        public BackupPruneResult Result(List<(string Id, BackupManifest? Manifest)> kept, bool stopped) =>
            new([.. kept.Select(point => point.Id)], _expired, _folders, _files, stopped, _failures);

        /// <summary>Takes the <c>complete.json</c> off each restore point; true when a pin stopped it.</summary>
        public bool ExpireAll(IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                if (Stopped(Expire, id))
                {
                    return true;
                }

                Thread.Sleep(BackupHomeLock.Yield);
            }

            return false;
        }

        /// <summary>Tidies each folder that no kept restore point names; true when a pin stopped it.</summary>
        public bool TidyAll(IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                if (Stopped(Tidy, id))
                {
                    return true;
                }

                Thread.Sleep(BackupHomeLock.Yield);
            }

            return false;
        }

        private void Expire(string id)
        {
            var complete = Path.Combine(home, id, BackupRestorePoints.CompleteFile);
            if (File.Exists(complete) && Try(() => File.Delete(complete)))
            {
                _expired++;
                at?.Invoke($"expired:{id}");
            }
        }

        private void Tidy(string id)
        {
            var folder = Path.Combine(home, id);
            if (!IsPlainFolder(folder))
            {
                return;
            }

            if (named.Any(pair => pair.In == id))
            {
                TidyFiles(id);
            }
            else
            {
                RemoveFolder(id, folder);
            }
        }

        private void RemoveFolder(string id, string folder)
        {
            if (Try(() => GitScratch.DeleteEvenIfReadOnly(folder)))
            {
                BackupHolds.Remove(layout, id);
                _folders++;
                at?.Invoke($"removed:{id}");
            }
        }

        private void TidyFiles(string id)
        {
            var data = Path.Combine(home, id, "data");
            var holds = BackupHolds.Of(layout, home, id);
            List<string> left = [];
            foreach (var stored in holds)
            {
                if (!Removed(id, data, stored))
                {
                    left.Add(stored);
                }
            }

            RecordLeft(id, holds.Count, left);
        }

        private void RecordLeft(string id, int before, List<string> left)
        {
            if (left.Count != before)
            {
                Try(() => BackupHolds.Write(layout, id, left));
                at?.Invoke($"pruned:{id}");
            }
        }

        /// <summary>Whether the stored file was removed: not one a kept restore point names, and the delete worked.</summary>
        private bool Removed(string id, string data, string stored)
        {
            if (named.Contains((id, stored)) || !RemoveFile(data, stored))
            {
                return false;
            }

            _gate?.Touch();
            _files++;

            return true;
        }

        private bool RemoveFile(string data, string stored)
        {
            var resolved = BackupManifestValidator.ResolveBelow(data, StripGzip(stored));
            if (!resolved.Ok)
            {
                return false; // a path that does not stay below the folder is never touched
            }

            var target = stored.EndsWith(".gz", StringComparison.Ordinal) ? resolved.Path + ".gz" : resolved.Path!;

            return Try(() => File.Delete(target)); // a file that is not there is deleted already: File.Delete does not throw for it
        }

        private static string StripGzip(string stored) => stored == "coai.db.gz" ? "coai.db" : stored;

        private static bool IsPlainFolder(string folder) =>
            Directory.Exists(folder) && !new DirectoryInfo(folder).Attributes.HasFlag(FileAttributes.ReparsePoint);

        private bool Try(Action action)
        {
            try
            {
                action();

                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _failures++;

                return false;
            }
        }
    }
}
