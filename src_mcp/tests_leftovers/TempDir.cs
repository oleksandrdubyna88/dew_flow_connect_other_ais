namespace CoaiMcp.Tests;

/// <summary>
/// A temporary directory that removes itself.
/// </summary>
/// <remarks>
/// <para><c>using var work = TempDir.For("coai-thing-");</c> — and the directory is gone when the
/// scope ends, whether the test passed, failed or threw. Eleven classes in this suite created one
/// and deleted it nowhere at all, which is a leak on every single run; the rest do it by hand in
/// <c>Dispose</c>, which is the same thing written out forty times.</para>
/// <para><b>It does not throw on the way out — except when a link's target lost a file.</b> A delete loses a race whenever something still holds
/// a file open — a spawned CLI, a SQLite handle, a reader mid-poll — and a leftover temp directory
/// is not a failing test. What catches those leftovers is <see cref="TempDirsAreSwept"/>, which runs
/// once per assembly; this only means there are far fewer for it to find.</para>
/// <para>That re-throw happens inside <c>Dispose</c>, so in an unwinding <c>using</c> it HIDES the failure that started the unwind: read the
/// inner exception of a test that fails with <c>LinkTargetLostException</c> before blaming the link.</para>
/// <para><b>Read-only files and folders are cleared first</b>, by the product's own deleter. Git marks every object file read-only and
/// <c>Directory.Delete(recursive: true)</c> refuses one with <c>UnauthorizedAccessException</c> — so
/// a directory that ever held a clone could not be removed at all, which is how 5,476 of them
/// accumulated before anybody looked (see <c>GitScratch.DeleteEvenIfReadOnly</c>, which learned
/// this first).</para>
/// </remarks>
public sealed class TempDir : IDisposable
{
    private TempDir(string path) => Path = ItsRealPath(path);

    /// <summary>Where it is. Also what an implicit conversion to <see cref="string"/> gives you.</summary>
    public string Path { get; }

    /// <summary>The machine's temp root, as the one helper door gives it (the run folder's, once <c>RunTemp</c> moved the variables).</summary>
    public static string Root => Leftovers.Owned.TempRoot();

    /// <summary>A fresh directory under the system temp root, named for the test that wanted it.</summary>
    public static TempDir For(string prefix) =>
        // testsToDelete-exempt: raw-temp — a helper of the gated test assemblies; the module initializer moved TEMP into the run folder before this runs, the gated Main refuses a run where it did not, and the forced runs prove the gate
        new(Directory.CreateTempSubdirectory(prefix).FullName);

    /// <summary>So it can be passed anywhere a path is taken, without <c>.Path</c> at every call.</summary>
    public static implicit operator string(TempDir directory) => directory.Path;

    /// <summary>A path inside it.</summary>
    public string At(params string[] parts) =>
        System.IO.Path.Combine([Path, .. parts]);

    public void Dispose()
    {
        try
        {
            // The product's deleter: read-only files AND folders (a Vibe home's plugin folders, research/RESULTS_vibe_confinement.md
            // §26), and a link unlinked by its own name, never entered.
            Runners.Files.GitScratch.DeleteEvenIfReadOnly(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException && e is not Runners.Files.LinkTargetLostException)
        {
            // Somebody still holds a file in it, or it is already gone. Neither is a test result. A folder a LINK pointed at
            // that lost a file is: it propagates (E4.1 of PLAN_vibe_and_kimi_runtimes_E4.md) — a lost target is a failing test.
        }
    }

    /// <summary>
    /// macOS keeps its temp root behind a link (<c>/var</c> is <c>/private/var</c>), so a folder made there is not at its own real path, and a test of the product's real-path rules (a home, a jobs folder) would be refused for the link
    /// in the CI runner's temp root and not for what it sets out to prove. There the folder is named by its real path; everywhere else the name is as it was made.
    /// </summary>
    private static string ItsRealPath(string path)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return path;
        }

        var real = Runners.Files.RealPath.Resolve(path);

        return real.Ok ? real.Path : path;
    }
}
