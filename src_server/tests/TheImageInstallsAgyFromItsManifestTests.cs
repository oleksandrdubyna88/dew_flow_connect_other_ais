using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CoaiMcp.Tests;
using FluentAssertions;
using Xunit;

namespace CoaiServer.Tests;

/// <summary>
/// The container image installs agy from Google's release MANIFEST — checked, hashed, and never from the
/// <c>antigravity.google</c> page.
/// </summary>
/// <remarks>
/// <para><b>Why the page is gone.</b> On GitHub's runners <c>https://antigravity.google/cli/install.sh</c> answered an
/// HTML page instead of the script (release run 38075423539), while the same URL serves <c>text/x-sh</c> here — and the
/// image is built only by the release workflow, so it broke a release. That script does not need the page for the real
/// download anyway: it reads <c>…run.app/manifests/&lt;platform&gt;.json</c> (<c>{version, url, sha512}</c>), downloads the
/// tarball, checks its SHA-512, and copies the <c>antigravity</c> binary to <c>~/.local/bin/agy</c>.
/// <c>src_server/install-agy.sh</c> does exactly that from the same endpoints.</para>
/// <para>Every case runs the REAL script with bash against <c>file://</c> fixtures built here: a tarball with a fake
/// <c>antigravity</c>, a manifest naming it and its hash, and stub <c>uname</c>/<c>ldd</c> first on PATH so the machine the
/// script believes it is on is the test's choice, not the runner's. Where no bash can be found the case reports
/// itself skipped rather than passing.</para>
/// </remarks>
public sealed class TheImageInstallsAgyFromItsManifestTests : IDisposable
{
    private const string FakeAgy = "#!/bin/sh\necho 'agy 9.9.9-fixture'\n";

    private const string Refused = "did not answer with a release manifest";

    private readonly TempDir _dir = TempDir.For("coai-install-agy-");

    private string Home => Path.Combine(_dir, "home");

    private string Installed => Path.Combine(Home, ".local", "bin", "agy");

    private string Manifests => Path.Combine(_dir, "manifests");

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void APayloadWhoseHashDiffers_IsRefused_AndNothingIsInstalled()
    {
        var (tarball, _) = Tarball();
        Manifest("linux_amd64", FileUrl(tarball), new string('0', 128));

        var (code, stderr) = Run();

        code.Should().NotBe(0, "a payload the manifest does not vouch for must fail the build");
        stderr.Should().Contain("does not match", "the build log must say why");
        File.Exists(Installed).Should().BeFalse("a payload that failed its checksum is never installed");
    }

    /// <summary>A tarball holding one file, <c>antigravity</c>, mode 0755 — the shape Google's tarballs have.</summary>
    private (string Path, string Sha512) Tarball()
    {
        var path = Path.Combine(_dir, "cli_linux_x64.tar.gz");
        using (var file = File.Create(path))
        using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Ustar, leaveOpen: false))
        {
            tar.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, "antigravity")
            {
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute,
                DataStream = new MemoryStream(Encoding.UTF8.GetBytes(FakeAgy)),
            });
        }

        return (path, Sha512(path));
    }

    /// <summary>A manifest in Google's own layout: pretty-printed, one key per line.</summary>
    private void Manifest(string platform, string url, string sha512)
    {
        Directory.CreateDirectory(Manifests);
        Write(Path.Combine(Manifests, platform + ".json"),
            $"{{\n  \"version\": \"1.3.3-fixture\",\n  \"url\": \"{url}\",\n  \"sha512\": \"{sha512}\"\n}}\n");
    }

    private static string Sha512(string path) => Convert.ToHexStringLower(SHA512.HashData(File.ReadAllBytes(path)));

    private static void Write(string path, string text) =>
        File.WriteAllText(path, text.Replace("\r\n", "\n", StringComparison.Ordinal));

    private static void Script(string path, string text)
    {
        Write(path, text);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>
    /// Runs the real <c>install-agy.sh</c> with bash, no pause between attempts, <c>HOME</c> in the temp directory, the
    /// manifests read from <c>file://</c>, and <c>uname</c>/<c>ldd</c> stubs saying which machine this is.
    /// </summary>
    private (int Code, string StdErr) Run(string machine = "x86_64", string libc = "glibc")
    {
        var bin = Directory.CreateDirectory(Path.Combine(_dir, "bin")).FullName;
        Script(Path.Combine(bin, "uname"),
            $"#!/bin/sh\ncase \"$1\" in -m) echo '{machine}' ;; -o) echo 'GNU/Linux' ;; *) echo 'Linux' ;; esac\n");
        Script(Path.Combine(bin, "ldd"),
            libc == "musl" ? "#!/bin/sh\necho 'musl libc (stub)'\n" : "#!/bin/sh\necho 'libc.so.6 => /lib/libc.so.6 (stub)'\n");
        Directory.CreateDirectory(Home);
        var script = ShellScripts.Posix(Path.Combine(ShellScripts.RepoRoot(), "src_server", "install-agy.sh"));

        return Bash($"export PATH='{ShellScripts.PathEntry(bin)}':\"$PATH\"; exec bash '{script}'");
    }

    private (int Code, string Text) Bash(string command, bool readStdout = false)
    {
        var bash = ShellScripts.Bash();
        Assert.SkipWhen(bash.Length == 0, "no bash on this machine — the script's behaviour runs on CI's Linux and macOS legs");
        var start = new ProcessStartInfo(bash)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(command);
        start.Environment["HOME"] = ShellScripts.Posix(Home);
        start.Environment["INSTALL_CLI_PAUSE"] = "0";
        start.Environment["AGY_MANIFEST_BASE"] = FileUrl(Manifests);
        RunTemp.RequireChildTempInRunFolder(start);
        using var process = Process.Start(start)!;
        var stderr = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit(TimeSpan.FromSeconds(60)).Should().BeTrue("the script must not hang");

        return (process.ExitCode, readStdout ? stdout + stderr.Result : stderr.Result);
    }

    private static string FileUrl(string path) => "file:///" + ShellScripts.Posix(path).TrimStart('/');
}
