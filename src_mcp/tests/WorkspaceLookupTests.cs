using CoaiMcp.Runners.Files;
using CoaiMcp.Core.Consultation;
using CoaiMcp.Core.Feature;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// coai's own read-only list and search, served to an antigravity consultant that cannot list or search in plan mode
/// (research/PLAN_agy_searches_through_coai.md §3): contained in the granted roots with links resolved, never showing
/// credentials, <c>.git</c>, dependency folders or binary contents, redacted, and saying out loud when a cap cut it.
/// </summary>
public sealed class WorkspaceLookupTests : IAsyncLifetime
{
    private const string MarkerOne = "MARKER_ONE_7731";
    private const string MarkerTwo = "MARKER_TWO_5512";

    private string _base = string.Empty;
    private string _root = string.Empty;
    private string _outside = string.Empty;

    public ValueTask InitializeAsync()
    {
        _base = TempDir.For("coai-lookup-").Path;
        _root = Directory.CreateDirectory(Path.Combine(_base, "root")).FullName;
        _outside = Directory.CreateDirectory(Path.Combine(_base, "outside")).FullName;
        Write("projA/README.md", "hello\n");
        Write("projB/src/mailer.ts", $"line one\nconst sent = '{MarkerOne}';\n");
        Write("projB/keep.txt", "keep me\n");
        Write(".git/config", $"{MarkerOne}\n");
        Write("node_modules/dep/index.js", $"{MarkerOne}\n");
        Write("projB/id_rsa", $"{MarkerOne}\n");
        Write("projB/notes.md", "password = hunter2\n");
        File.WriteAllBytes(Path.Combine(_root, "projB", "blob.bin"), [0x00, .. System.Text.Encoding.ASCII.GetBytes(MarkerOne)]);
        File.WriteAllText(Path.Combine(_outside, "secret.txt"), $"{MarkerTwo}\n");

        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        DirectoryLink.Remove(Path.Combine(_root, "escape"));
        try
        {
            Directory.Delete(_base, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

        return ValueTask.CompletedTask;
    }

    private void Write(string relative, string text)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private WorkspaceLookup Lookup(LookupLimits? limits = null, params string[] roots) =>
        new(roots.Length == 0 ? [_root] : roots, limits);

    private static string Serve(WorkspaceLookup lookup, params LookupRequest[] requests) =>
        lookup.Serve(requests, TestContext.Current.CancellationToken).Text;

    private static LookupRequest.List List(string path) => new($"list {path}", path);

    private static LookupRequest.Search Search(string text, string path = "") =>
        new($"search \"{text}\"" + (path.Length > 0 ? $" in {path}" : string.Empty), text, path);

    [Fact]
    public void ASearch_FindsTheLine_AndNeverLooksInGitDependenciesCredentialsOrBinaries()
    {
        var text = Serve(Lookup(), Search(MarkerOne));

        text.Should().Contain("projB/src/mailer.ts:2:");
        text.Should().NotContain(".git").And.NotContain("node_modules").And.NotContain("id_rsa").And.NotContain("blob.bin");
    }

    [Fact]
    public void WhatASearchReturns_IsRedacted()
    {
        var text = Serve(Lookup(), Search("password"));

        text.Should().Contain("notes.md:1:").And.Contain("[redacted]").And.NotContain("hunter2");
    }

    [Fact]
    public void DotDot_OutOfTheRoot_IsRefusedByName_AndNothingOutsideIsRead()
    {
        var text = Serve(Lookup(), List("../outside"), Search(MarkerTwo, "../outside"));

        text.Should().Contain("not served").And.Contain("outside the granted roots");
        // The request line itself names the marker; a LEAKED hit would end a line with it.
        text.Should().NotContain("secret.txt").And.NotContain(MarkerTwo + "\n");
    }

    [Fact]
    public async Task ALinkInsideTheRootLeadingOut_IsNeitherListedThroughNorSearched()
    {
        await DirectoryLink.MakeAsync(new ProcessLauncher(), Path.Combine(_root, "escape"), _outside);

        var text = Serve(Lookup(), List("escape"), Search(MarkerTwo));

        text.Should().Contain("not served").And.Contain("outside the granted roots");
        text.Should().NotContain("secret.txt").And.NotContain(MarkerTwo + "\n").And.NotContain("escape/secret");
    }

    [Fact]
    public void AFileTheDiffExcludes_IsNotSearchedWhenNamedDirectly()
    {
        // code round, gemini: a folder walk skipped it, but naming the file went straight to the read.
        Write("projB/package-lock.json", $"{MarkerOne}\n");

        var text = Serve(Lookup(), Search(MarkerOne, "projB/package-lock.json"));

        text.Should().Contain("not served").And.Contain("excluded").And.NotContain("package-lock.json:1:");
    }
}
