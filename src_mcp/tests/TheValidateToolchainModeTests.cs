using System.Text.Json;
using CoaiMcp.Runners.Processes;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>--validate-toolchain &lt;repo&gt; [--base &lt;sha&gt;] [--head &lt;sha&gt;]</c> (epoch 3 E4 s7 t1): one JSON object on stdout, exit 0 for a resolved toolchain, 1 for <c>not_configured</c> and <c>toolchain_refused</c>, 65 for a wrong argument, never 64; the mode starts no step, reads no
/// file of the working tree and writes nothing. Real git, a fixture repository of each stack, and a launcher that writes down every process the mode starts.
/// </summary>
[Collection("console-out")]
public sealed class TheValidateToolchainModeTests : IAsyncLifetime
{
    private static readonly string NodePackage = "{\n  \"name\": \"app\",\n  \"version\": \"1.0.0\",\n  \"private\": true,\n  \"scripts\": {\n    \"test\": \"jest --ci\"\n  },\n  \"devDependencies\": {\n    \"jest\": \"^30.0.0\"\n  }\n}\n";

    private static readonly string NodeLock = "{\n  \"name\": \"app\",\n  \"version\": \"1.0.0\",\n  \"lockfileVersion\": 3,\n  \"requires\": true,\n  \"packages\": {}\n}\n";

    private static readonly string Solution = "<Solution><Project Path=\"src/Lib.csproj\" /><Project Path=\"tests/Lib.Tests.csproj\" /></Solution>\n";

    private static readonly string LibProject = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>\n";

    private static readonly string TestProject = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include=\"Microsoft.NET.Test.Sdk\" Version=\"17.0.0\" /><PackageReference Include=\"xunit\" Version=\"2.9.0\" /></ItemGroup><ItemGroup><ProjectReference Include=\"../src/Lib.csproj\" /></ItemGroup></Project>\n";

    private static readonly string FileOfOneProject = "version: 1\nprojects:\n  - path: .\n    adapter: node\n    build:\n      - npm\n      - run\n      - build\n    test:\n      - npm\n      - test\n";

    private readonly Recording _launcher = new();

    private readonly TempDir _data = TempDir.For("coai-vt-data-");

    private TempGitRepo _repo = null!;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        if (_repo is not null)
        {
            await _repo.DisposeAsync();
        }

        _data.Dispose();
    }

    private sealed class Recording : IProcessLauncher
    {
        private readonly ProcessLauncher _real = new();

        public List<ProcessRequest> Started { get; } = [];

        public Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct = default)
        {
            lock (Started)
            {
                Started.Add(request);
            }

            return _real.RunAsync(request, ct);
        }
    }

    private async Task<string> Repo(params (string Path, string Text)[] files)
    {
        _repo = await TempGitRepo.InitAsync(new ProcessLauncher(), "coai-vt-");
        foreach (var (path, text) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_repo.Path, path))!);
            await _repo.WriteAsync(path, text);
        }

        await _repo.CommitAsync("base");

        return await _repo.HeadAsync();
    }

    private async Task<(int Code, string Out, string Err)> RunAsync(params string[] args)
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = await ValidateToolchainMode.RunAsync(["--validate-toolchain", .. args], name => null, _data.Path, _launcher, output, errors.Add, TestContext.Current.CancellationToken);

        return (code, output.ToString(), string.Join('\n', errors));
    }

    private static JsonElement Parse(string text) => JsonDocument.Parse(text).RootElement.Clone();

    private static string[] Steps(JsonElement project) => [.. project.GetProperty("steps").EnumerateArray().Select(step => step.GetProperty("name").GetString()!)];

    private static string[] Argv(JsonElement step) => [.. step.GetProperty("argv").EnumerateArray().Select(item => item.GetString()!)];

    // ---- d1: the answer ----

    [Fact]
    public async Task ANodeRepositoryWithNoFile_IsDetected_AndAnswersOneObjectOnOneLine()
    {
        await Repo(("package.json", NodePackage), ("package-lock.json", NodeLock), ("src/app.js", "module.exports = 1;\n"));

        var (code, said, err) = await RunAsync(_repo.Path);

        code.Should().Be(0, err);
        err.Should().BeEmpty();
        said.TrimEnd('\r', '\n').Should().NotContain("\n", "one object, one line, and nothing else on stdout");
        var answer = Parse(said);
        answer.EnumerateObject().Select(property => property.Name).Should().Equal("mode", "repository", "base", "head", "state", "detection", "toolchainFile", "source", "projects", "sentences", "notes", "changes");
        answer.GetProperty("mode").GetString().Should().Be("validate-toolchain");
        answer.GetProperty("state").GetString().Should().Be("resolved");
        answer.GetProperty("source").GetString().Should().Be("detected");
        answer.GetProperty("toolchainFile").GetString().Should().Be("unchanged");
        answer.GetProperty("detection").GetString().Should().Be("on");
        answer.GetProperty("base").GetString().Should().Be(answer.GetProperty("head").GetString(), "the base is the head when none is named");
        var project = answer.GetProperty("projects").EnumerateArray().Should().ContainSingle().Subject;
        project.GetProperty("path").GetString().Should().Be("package.json");
        project.GetProperty("adapter").GetString().Should().Be("node");
        project.GetProperty("origin").GetString().Should().Be("detected");
        Steps(project).Should().Equal("restore", "test");
        var restore = project.GetProperty("steps")[0];
        Argv(restore).Should().Equal("npm", "ci", "--ignore-scripts");
        restore.GetProperty("network").GetString().Should().Be("host");
        restore.GetProperty("workingFolder").GetString().Should().Be(".");
        restore.GetProperty("networkReason").GetString().Should().NotBeNullOrEmpty();
        var test = project.GetProperty("steps")[1];
        Argv(test).Should().Equal("npm", "test");
        test.GetProperty("network").GetString().Should().Be("none");
    }

    [Fact]
    public async Task ADotnetSolution_IsDetected_WithItsUnitsSteps()
    {
        await Repo(("App.slnx", Solution), ("src/Lib.csproj", LibProject), ("tests/Lib.Tests.csproj", TestProject));

        var (code, said, err) = await RunAsync(_repo.Path);

        code.Should().Be(0, err);
        var project = Parse(said).GetProperty("projects").EnumerateArray().Should().ContainSingle().Subject;
        project.GetProperty("adapter").GetString().Should().Be("dotnet");
        Steps(project).Should().StartWith("restore", "build");
        Argv(project.GetProperty("steps")[0]).Should().Equal("dotnet", "restore", "./App.slnx");
    }

    [Fact]
    public async Task AFileOfTheRepository_DecidesTheSteps_AndNothingIsDetected()
    {
        await Repo((".coai/toolchain.yaml", FileOfOneProject), ("package.json", NodePackage), ("package-lock.json", NodeLock));

        var (code, said, err) = await RunAsync(_repo.Path);

        code.Should().Be(0, err);
        var answer = Parse(said);
        answer.GetProperty("source").GetString().Should().Be("file");
        var project = answer.GetProperty("projects").EnumerateArray().Should().ContainSingle().Subject;
        project.GetProperty("origin").GetString().Should().Be("file");
        Steps(project).Should().Equal("build", "test");
        project.GetProperty("steps")[0].GetProperty("network").GetString().Should().Be("job", "a step of the file takes the job's own network state");
        Argv(project.GetProperty("steps")[1]).Should().Equal("npm", "test");
    }

    [Fact]
    public async Task TheHeadsFileWins_AndTheTransitionIsReported()
    {
        var baseSha = await Repo(("package.json", NodePackage), ("package-lock.json", NodeLock));
        Directory.CreateDirectory(Path.Combine(_repo.Path, ".coai"));
        await _repo.WriteAsync(".coai/toolchain.yaml", FileOfOneProject);
        await _repo.CommitAsync("the head adds the file");
        var head = await _repo.HeadAsync();

        var (code, said, err) = await RunAsync(_repo.Path, "--base", baseSha, "--head", head);

        code.Should().Be(0, err);
        var answer = Parse(said);
        answer.GetProperty("toolchainFile").GetString().Should().Be("added");
        answer.GetProperty("source").GetString().Should().Be("file", "the head's file decides");
        answer.GetProperty("base").GetString().Should().Be(baseSha);
        answer.GetProperty("head").GetString().Should().Be(head);
    }

    [Fact]
    public async Task AnUnbuiltStack_IsRefused_ExitsOne_AndTheSentenceNamesThePathAndTheCure()
    {
        await Repo(("Cargo.toml", "[package]\nname = \"x\"\n"), ("src/main.rs", "fn main() {}\n"));

        var (code, said, err) = await RunAsync(_repo.Path);

        code.Should().Be(1, err);
        var answer = Parse(said);
        answer.GetProperty("state").GetString().Should().Be("toolchain_refused");
        answer.GetProperty("source").ValueKind.Should().Be(JsonValueKind.Null);
        answer.GetProperty("projects").GetArrayLength().Should().Be(0);
        var sentence = answer.GetProperty("sentences").EnumerateArray().Should().ContainSingle().Subject.GetString()!;
        sentence.Should().Contain("Cargo.toml").And.Contain(".coai/toolchain.yaml");
    }

    [Fact]
    public async Task ARepositoryOfDocuments_IsNotConfigured_AndExitsOne()
    {
        await Repo(("README.md", "documents only\n"));

        var (code, said, _) = await RunAsync(_repo.Path);

        code.Should().Be(1);
        Parse(said).GetProperty("state").GetString().Should().Be("not_configured");
    }

    [Fact]
    public async Task DetectionOff_GivesEveryNodeRepositoryNotConfigured()
    {
        await Repo(("package.json", NodePackage), ("package-lock.json", NodeLock));
        var output = new StringWriter();

        var code = await ValidateToolchainMode.RunAsync(["--validate-toolchain", _repo.Path], name => name == "COAI_TOOLCHAIN_DETECT" ? "off" : null, _data.Path, _launcher, output, _ => { }, TestContext.Current.CancellationToken);

        code.Should().Be(1);
        var answer = Parse(output.ToString());
        answer.GetProperty("state").GetString().Should().Be("not_configured");
        answer.GetProperty("detection").GetString().Should().Be("off");
    }

    // ---- d1: no step, no working tree, nothing written ----

    [Fact]
    public async Task TheModeStartsOnlyReadOnlyGit_ReadsNoFileOfTheWorkingTree_AndWritesNothing()
    {
        await Repo(("package.json", NodePackage), ("package-lock.json", NodeLock), ("src/app.js", "module.exports = 1;\n"));
        var committed = await RunAsync(_repo.Path);
        _launcher.Started.Clear();

        // The working tree says something else: an edited manifest, a manifest of an unbuilt stack, an ignored folder. None of it is a commit.
        await _repo.WriteAsync("package.json", "{ not json at all");
        await _repo.WriteAsync("Cargo.toml", "[package]\n");
        var before = Directory.GetFileSystemEntries(_repo.Path, "*", SearchOption.AllDirectories).Where(path => !path.Contains(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar, StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();
        var stamps = before.Where(File.Exists).ToDictionary(path => path, File.GetLastWriteTimeUtc);

        var again = await RunAsync(_repo.Path);

        again.Out.Should().Be(committed.Out, "the answer is the commit's, not the working tree's");
        _launcher.Started.Should().NotBeEmpty().And.OnlyContain(request => request.Executable == "git", "no step is ever started");
        var allowed = new[] { "rev-parse", "cat-file", "ls-tree", "show", "diff-tree" };
        _launcher.Started.Select(request => request.Arguments.First(argument => !argument.StartsWith("--", StringComparison.Ordinal))).Should().OnlyContain(verb => allowed.Contains(verb), "git is only asked, never told");
        Directory.GetFileSystemEntries(_repo.Path, "*", SearchOption.AllDirectories).Where(path => !path.Contains(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar, StringComparison.Ordinal)).Order(StringComparer.Ordinal).Should().Equal(before);
        before.Where(File.Exists).ToDictionary(path => path, File.GetLastWriteTimeUtc).Should().BeEquivalentTo(stamps, "no file of the working tree was written");
        Directory.GetFileSystemEntries(_data.Path).Should().BeEmpty("the data directory is never made or used");
        (await _repo.RunAsync("status", "--porcelain")).StdOut.Should().Contain("package.json").And.Contain("Cargo.toml", "the tree is as the test left it");
    }

    // ---- d2: the exit codes ----

    [Theory]
    [InlineData]
    [InlineData("--base")]
    [InlineData("--head")]
    [InlineData("--base", "--head")]
    [InlineData("--unknown", "x")]
    [InlineData("--json")]
    public async Task AWrongArgument_Exits65_NeverThe64OfAnOldBinary(params string[] args)
    {
        var (code, said, err) = await RunAsync(args);

        code.Should().Be(65, "this binary HAS the mode and refuses the request");
        said.Should().BeEmpty("a refusal prints no object");
        err.Should().Contain("--validate-toolchain");
    }

    [Fact]
    public async Task ARepeatedFlag_AFlagWithNoValue_AndAnExtraWord_AreWrongArguments()
    {
        var folder = _data.At("somewhere");
        Directory.CreateDirectory(folder);

        foreach (var args in new[] { new[] { folder, "--base", "a", "--base", "b" }, new[] { folder, "--head" }, new[] { folder, "extra" }, new[] { folder, "--base", "--head", "x" } })
        {
            (await RunAsync(args)).Code.Should().Be(65, string.Join(' ', args));
        }
    }

    [Fact]
    public async Task AFolderThatIsNotThere_AFolderThatIsNotARepository_AndACommitThatIsNotThere_Exit65()
    {
        (await RunAsync(_data.At("missing"))).Code.Should().Be(65);

        var plain = _data.At("plain");
        Directory.CreateDirectory(plain);
        var notARepository = await RunAsync(plain);
        notARepository.Code.Should().Be(65);
        notARepository.Err.Should().Contain("not a git repository");

        await Repo(("package.json", NodePackage), ("package-lock.json", NodeLock));
        var absent = new string('a', 40);
        var badBase = await RunAsync(_repo.Path, "--base", absent);
        badBase.Code.Should().Be(65);
        badBase.Err.Should().Contain("--base").And.Contain("not a commit");
        (await RunAsync(_repo.Path, "--head", absent)).Code.Should().Be(65);
        var shortId = await RunAsync(_repo.Path, "--head", "abc1234");
        shortId.Code.Should().Be(65);
        shortId.Err.Should().Contain("forty hex characters");
        (await RunAsync(_repo.Path, "--head", "HEAD; rm -rf /")).Code.Should().Be(65, "a value that is not a commit id never reaches git");
        _launcher.Started.Should().OnlyContain(request => request.Executable == "git");
    }

    // ---- the binary's own dispatch ----

    [Fact]
    public async Task TheDispatch_KnowsTheMode_ItIsNotAWriter_AndTheRealEntryAnswersTheSameObject()
    {
        await Repo(("package.json", NodePackage), ("package-lock.json", NodeLock));
        Program.Classify(["--validate-toolchain", _repo.Path]).Should().Be(Program.Startup.ValidateToolchain);
        Program.WriterModes.Should().NotContain(Program.Startup.ValidateToolchain, "it is a reader: it never makes the data directory");
        var direct = await RunAsync(_repo.Path);
        var dataWas = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _data.At("named-but-missing"));
        try
        {
            var (said, code) = await Stdout.OfAsync(() => Program.RunAsync(["--validate-toolchain", _repo.Path]));

            code.Should().Be(0);
            Parse(said).GetRawText().Should().Be(Parse(direct.Out).GetRawText());
            Directory.Exists(_data.At("named-but-missing")).Should().BeFalse("a reader leaves a missing named data directory absent");
            var (_, wrong) = await Stdout.OfAsync(() => Program.RunAsync(["--validate-toolchain"]));
            wrong.Should().Be(65);
        }
        finally
        {
            Environment.SetEnvironmentVariable("COAI_DATA_DIR", dataWas);
        }
    }

    [Fact]
    public void TheModeIsInTheOneShotListOfProjectMd_AndTheHelpSaysItsExitCodes()
    {
        var project = File.ReadAllText(Path.Combine(RepoPaths.Root(), ".agents", "PROJECT.md"));
        project.Should().Contain("`--validate-toolchain`");
        var source = File.ReadAllText(Path.Combine(RepoPaths.Root(), "src_mcp", "src", "Program.cs"));
        source.Should().Contain("`--validate-toolchain <repo> [--base <sha>] [--head <sha>]`");
    }
}
