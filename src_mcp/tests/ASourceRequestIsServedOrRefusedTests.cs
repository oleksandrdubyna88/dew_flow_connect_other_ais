using System.Text;
using CoaiMcp.Core.Feature;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Outlining;
using CoaiMcp.Normalizer;
using CoaiMcp.Runners.Collecting;
using CoaiMcp.Runners.Feature;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// A feature reviewer asks for code and gets exactly the git object at the round's pinned head —
/// never the working tree, never a path outside the repository, never a credential-looking file,
/// never more than the caps — and every refusal says why (plan §4.9, story S3.1).
/// </summary>
/// <remarks>
/// <para><b>Real git</b>, for the reason <c>TheFileAtRevisionTests</c> gives: what this guards
/// against is git's behaviour — an edit not yet committed, a symlink git will not follow, a blob
/// that is binary — and a fake would assert a belief about it. The fake launcher is used only where
/// the assertion is that NO process starts, which only a recording launcher can see.</para>
/// <para>The caps are asserted through <see cref="SourceBudget"/> rather than retyped, so the trial's
/// correction (48 KB refused more requests than anything else; it is 64 KB now) is one edit.</para>
/// </remarks>
public sealed class ASourceRequestIsServedOrRefusedTests : IAsyncLifetime
{
    private static readonly ISourceOutliner Outliner = new TreeSitterOutliner();
    private readonly ProcessLauncher _launcher = new();
    private TempGitRepo _git = null!;
    private string _head = string.Empty;

    /// <summary>The C# golden fixture, committed as <c>src/Cart.cs</c> — its lines are the outline golden's lines.</summary>
    private static string CartSource =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "outline", "csharp.cs.txt")).ReplaceLineEndings("\n");

    /// <summary>A launcher that records every request and answers as if git had said yes — for the assertions that nothing was asked.</summary>
    private sealed class Recording : IProcessLauncher
    {
        public List<ProcessRequest> Launched { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Launched.Add(request);

            return Task.FromResult(new ProcessResult(0, "text", string.Empty, false));
        }
    }

    /// <summary>The real launcher, counted — for the assertion about how many reads a file costs.</summary>
    private sealed class Watching(IProcessLauncher real) : IProcessLauncher
    {
        public List<ProcessRequest> Launched { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            Launched.Add(request);

            return real.RunAsync(request, ct);
        }

        public int Reads => Launched.Count(one => one.Arguments.Count > 0 && one.Arguments[0] == "show");
    }

    public async ValueTask InitializeAsync()
    {
        _git = await TempGitRepo.InitAsync(_launcher, "coai-source-");
        Directory.CreateDirectory(Path.Combine(_git.Path, "src"));
        await _git.WriteAsync("src/Cart.cs", CartSource);
        await _git.WriteAsync("README.md", "# notes\n\nplain prose\n");
        await _git.CommitAsync("the feature");
        _head = await _git.HeadAsync();
    }

    public async ValueTask DisposeAsync() => await _git.DisposeAsync();

    private SourceResolver Resolver(IProcessLauncher? launcher = null, string? head = null) =>
        new(new GitHistory(launcher ?? _launcher), Outliner, _git.Path, head ?? _head);

    private static SourceRequest Whole(string file) => new(file, string.Empty, 0, 0, "why");

    private static SourceRequest Lines(string file, int from, int to) => new(file, string.Empty, from, to, "the lock");

    private static string Lines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string LinesOf(string text, int from, int to) =>
        string.Join('\n', Lines(text).Split('\n').Skip(from - 1).Take(to - from + 1));

    /// <summary>Commits a file and moves the head the resolver is pinned to.</summary>
    private async Task CommitAsync(string path, string text)
    {
        Directory.CreateDirectory(Path.Combine(_git.Path, Path.GetDirectoryName(path) ?? string.Empty));
        await _git.WriteAsync(path, text);
        await _git.CommitAsync("more");
        _head = await _git.HeadAsync();
    }

    // --------------------------------------------------------------------------------------------
    // Refused by NAME, before any process — traversal, credentials, lock files, build output.
    // --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("../secrets.txt")]
    [InlineData("src/../../etc/passwd")]
    [InlineData("src/..\\..\\etc\\passwd")]
    [InlineData("/etc/passwd")]
    [InlineData("\\Windows\\win.ini")]
    [InlineData("C:/Users/x/.ssh/config")]
    [InlineData("\\\\server\\share\\x")]
    [InlineData("src/Cart.cs\0evil")]
    public async Task APathOutsideTheRepository_IsRefusedWithoutAProcess(string path)
    {
        var launcher = new Recording();

        var turn = await Resolver(launcher).ServeAsync([Whole(path)], SourceSpend.None);

        launcher.Launched.Should().BeEmpty($"'{path}' must be refused before any process is started");
        turn.Served.Should().BeEmpty();
        turn.Refused.Should().ContainSingle().Which.Reason.Should().Contain("only files in the repository are served");
    }

    [Theory]
    [InlineData(".env")]
    [InlineData("deploy/.env.production")]
    [InlineData("certs/server.pem")]
    [InlineData("certs/server.key")]
    [InlineData("certs/client.pfx")]
    [InlineData("certs/client.p12")]
    [InlineData(".ssh/id_rsa")]
    [InlineData(".ssh/id_ed25519.pub")]
    [InlineData(".ssh/id_ecdsa")]
    public async Task ACredentialLookingFile_IsRefusedWithoutAProcess(string path)
    {
        var launcher = new Recording();

        var turn = await Resolver(launcher).ServeAsync([Whole(path)], SourceSpend.None);

        launcher.Launched.Should().BeEmpty($"'{path}' is refused on its name, and git is never asked");
        turn.Served.Should().BeEmpty();
        turn.Refused.Should().ContainSingle().Which.Reason.Should().StartWith("looks like a credential file");
    }

    // --------------------------------------------------------------------------------------------
    // Git objects at the pinned head — never the working tree.
    // --------------------------------------------------------------------------------------------

    [Fact]
    public async Task AnUncommittedEdit_IsNotServed()
    {
        await _git.WriteAsync("README.md", "# notes\n\nEDITED BUT NOT COMMITTED\n");

        var turn = await Resolver().ServeAsync([Whole("README.md")], SourceSpend.None);

        var slice = turn.Served.Should().ContainSingle().Subject;
        slice.Text.Should().NotContain("NOT COMMITTED", "the working tree is never read");
        Lines(slice.Text).Should().Be("# notes\n\nplain prose\n");
        slice.Sha.Should().Be(_head);
    }

    [Fact]
    public async Task TheReviewerBudget_IsCarriedAcrossTurns_AndRefusesPastIt()
    {
        var alreadySpent = new SourceSpend(SourceBudget.ReviewerBytes - 100);
        Encoding.UTF8.GetByteCount(CartSource).Should().BeGreaterThan(100, "the fixture must not fit in what is left");

        var turn = await Resolver().ServeAsync([Whole("src/Cart.cs"), Lines("README.md", 1, 1)], alreadySpent);

        turn.Refused.Should().ContainSingle().Which.File.Should().Be("src/Cart.cs", "100 bytes are left and the file is bigger than that");
        turn.Refused.Single().Reason.Should().Contain("budget spent").And.Contain($"{SourceBudget.ReviewerBytes / 1024} KB");
        turn.Served.Should().ContainSingle().Which.File.Should().Be("README.md");
        turn.Spent.Bytes.Should().Be(alreadySpent.Bytes + Encoding.UTF8.GetByteCount(turn.Served.Single().Text));
    }

    [Fact]
    public async Task AKeyShapedStringInsideServedContent_IsRedacted()
    {
        await CommitAsync("src/Keys.cs", "const string Live = \"sk-abcdefghijklmnop1234\";\nconst int Other = 1;\n");

        var turn = await Resolver().ServeAsync([Whole("src/Keys.cs")], SourceSpend.None);

        var text = turn.Served.Should().ContainSingle().Subject.Text;
        text.Should().NotContain("sk-abcdefghijklmnop1234");
        text.Should().Contain("sk-[redacted]").And.Contain("const int Other = 1;");
    }
}
