using System.Formats.Tar;
using System.IO.Compression;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiBugs.Tests;

/// <summary>
/// The release's archive check, RUN, against archives built to be wrong on purpose.
/// </summary>
/// <remarks>
/// <para><b>Release-only shell is shell nothing executes until the day it matters.</b> This check
/// used to be six lines inside `release.yml`, and it had a hole that could not have been found
/// there: it looked for the wanted name anywhere in an entry, so `coai-bugs.dbg` satisfied the
/// search for `coai-bugs`. An archive carrying the debug symbols and NOT the executable passed the
/// one check whose entire job is to prove the executable is in the archive — and the failure would
/// have arrived as a host downloading an artefact with nothing to run.</para>
/// <para>So the condition is a file, and this suite executes it. The reviewer asked for exactly
/// this: "Extract this validation into a script or function. Execute it with valid and invalid tar
/// listings in the ordinary suite." (CodeRabbit, #328.)</para>
/// </remarks>
public sealed class TheArchiveCheckTests
{
    /// <summary>What `release.yml` asks for, spelled the way it spells it.</summary>
    private static readonly string[] WhatTheReleaseWants =
        ["coai-bugs", "*e_sqlite3*", "DEPLOY.md", "nginx-coai-bugs.conf"];

    /// <summary>The defect, as a test: debug symbols are not an executable.</summary>
    /// <remarks>
    /// This is the archive the old inline check passed. Building it and watching the loop answer
    /// `found coai-bugs`, with no `coai-bugs` in the archive, is what turned a reviewer's
    /// "a valid shell pattern can fail on real output" into a defect with a name.
    /// </remarks>
    [Fact]
    public void DebugSymbolsDoNotStandInForTheBinary()
    {
        var archive = Archive("coai-bugs.dbg", "libe_sqlite3.so", "DEPLOY.md", "nginx-coai-bugs.conf");

        var (code, error) = Check(archive, WhatTheReleaseWants);

        code.Should().Be(1, "there is no coai-bugs in this archive, only a file whose name contains it");
        error.Should().Contain("does not carry coai-bugs");
    }

    // ---------------------------------------------------------------------------------------------
    // THE ZIP. The Windows `coai-mcp` package is a `.zip` made AFTER signing, by the shared signing
    // workflow, so the product check runs on that final file and must read it the way it reads a
    // `.tar.gz`: same basename match, exact by default. Each case is an archive built to be wrong.
    // ---------------------------------------------------------------------------------------------

    /// <summary>What the Windows package must carry: the binary and the SQLite library beside it.</summary>
    private static readonly string[] WhatTheWindowsPackageWants = ["coai-mcp.exe", "*e_sqlite3*"];

    /// <summary>The basename check passes this zip, and that is the point of having a second check.</summary>
    [Fact]
    public void FilesOneLevelTooDeepPassTheBasenameCheckAndFailTheLayout()
    {
        var archive = ZipOf("coai-mcp-0.1.0-win-x64", "bin/coai-mcp.exe", "bin/e_sqlite3.dll");

        Check(archive, WhatTheWindowsPackageWants).Code.Should().Be(0, "a basename match cannot see depth");
        var (code, error) = Layout(archive);

        code.Should().Be(1, "a library one directory away from the binary is not where the loader looks");
        error.Should().Contain("coai-mcp-0.1.0-win-x64/coai-mcp.exe");
    }

    /// <summary>A `.zip` of one named folder holding empty files; a name with a slash is a file in a subfolder.</summary>
    private static string ZipOf(string directory, params string[] names)
    {
        var work = TempDir.For("archive-check-");
        var tree = System.IO.Directory.CreateDirectory(Path.Combine(work.Path, "tree"));
        var staged = System.IO.Directory.CreateDirectory(Path.Combine(tree.FullName, directory));
        foreach (var name in names)
        {
            var path = Path.Combine(staged.FullName, name.Replace('/', Path.DirectorySeparatorChar));
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, string.Empty);
        }

        var archive = Path.Combine(work.Path, $"{directory}.zip");
        ZipFile.CreateFromDirectory(tree.FullName, archive, CompressionLevel.Fastest, includeBaseDirectory: false);

        return archive;
    }

    /// <summary>`final-zip-layout.sh` the way `release.yml` runs it: relative zip name, from the zip's folder.</summary>
    private static (int Code, string Error) Layout(string archive) =>
        ShellScript.Run("final-zip-layout.sh", Path.GetDirectoryName(archive)!, Path.GetFileName(archive));

    /// <summary>A `.tar.gz` holding one directory of empty files, the way the release packages one.</summary>
    private static string Archive(params string[] names)
    {
        const string Directory = "coai-bugs-0.1.0-linux-x64";
        var work = TempDir.For("archive-check-");

        // The staging tree and the archive are SEPARATE: writing the `.tar.gz` inside the directory
        // being walked means the writer reads the file it is still writing.
        var tree = System.IO.Directory.CreateDirectory(Path.Combine(work.Path, "tree"));
        var staged = System.IO.Directory.CreateDirectory(Path.Combine(tree.FullName, Directory));
        foreach (var name in names)
        {
            File.WriteAllText(Path.Combine(staged.FullName, name), string.Empty);
        }

        var archive = Path.Combine(work.Path, $"{Directory}.tar.gz");
        using (var file = File.Create(archive))
        using (var gzip = new GZipStream(file, CompressionLevel.Fastest))
        {
            TarFile.CreateFromDirectory(tree.FullName, gzip, includeBaseDirectory: false);
        }

        return archive;
    }

    /// <summary>Run the real script the real way, and report what it said.</summary>
    /// <remarks>
    /// FROM the archive's own directory, naming it relatively — which is how `release.yml` calls it
    /// (`"$NAME.tar.gz"`, in the workspace) and, on Windows, the only way that works: GNU tar reads
    /// `C:/x/y.tar.gz` as a REMOTE `host:path` and answers "Cannot connect to C:".
    /// </remarks>
    private static (int Code, string Error) Check(string archive, params string[] wanted)
    {
        var arguments = new List<string> { Path.GetFileName(archive) };
        arguments.AddRange(wanted);

        return ShellScript.Run("archive-carries.sh", Path.GetDirectoryName(archive)!, [.. arguments]);
    }

}
