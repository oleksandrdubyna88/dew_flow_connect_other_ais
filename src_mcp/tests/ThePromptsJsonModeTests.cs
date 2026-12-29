using System.Text;
using System.Text.Json;
using CoaiMcp.Core.Rounds;
using CoaiMcp.Runners.Processes;
using CoaiMcp.Server;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// <c>coai-mcp --prompts-json</c> (epoch 4 E4 s2 t1): ONE JSON object with every prompt this build sends to another model — id, facet, title, the shipped text, the effective text the resolver gives, the override, whether it is
/// editable and why not, the bytes, a token estimate and the mark <c>long</c> — for the page of prompts.
/// </summary>
/// <remarks>
/// <para>A reader: it never makes the data directory (<c>AReaderModeNeverMakesTheDataDirectoryTests</c> lists the mode), answers 0, 65 for a wrong argument, 74 for a file the disk will not read — never 64. That an editable
/// id is read by its real invocation is <c>ASavedOverrideReachesTheRealInvocationTests</c>; here the list is only asked for and shown.</para>
/// </remarks>
[Collection("console-out")]
public sealed class ThePromptsJsonModeTests : IDisposable
{
    private readonly string _data = TempDir.For("coai-prompts-json-").Path;
    private readonly string? _dirWas = Environment.GetEnvironmentVariable("COAI_DATA_DIR");
    private readonly string? _sideWas = Environment.GetEnvironmentVariable("COAI_DATA_SIDE");

    public ThePromptsJsonModeTests()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _data);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", null);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("COAI_DATA_DIR", _dirWas);
        Environment.SetEnvironmentVariable("COAI_DATA_SIDE", _sideWas);
        Directory.Delete(_data, recursive: true);
    }

    private (int Code, string Out, string Err) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new List<string>();
        var code = PromptsJsonMode.Run(args, name => name == "COAI_DATA_DIR" ? _data : null, output, errors.Add);

        return (code, output.ToString(), string.Join('\n', errors));
    }

    private JsonElement Object()
    {
        var (code, said, err) = Run("--prompts-json");
        code.Should().Be(0, err);

        return JsonDocument.Parse(said).RootElement.Clone();
    }

    private JsonElement Row(string id) =>
        Object().GetProperty("prompts").EnumerateArray().Should().ContainSingle(row => row.GetProperty("id").GetString() == id, $"one row for '{id}'").Subject;

    private static string[] Ids(JsonElement root) => [.. root.GetProperty("prompts").EnumerateArray().Select(row => row.GetProperty("id").GetString()!)];

    // ---------- d4: a reader ----------

    [Fact]
    public void ItIsAMode_NotTheUnknownArgumentAnOldBinaryAnswers()
    {
        Program.Classify(["--prompts-json"]).Should().Be(Program.Startup.PromptsJson, "an unknown flag exits 64, and the extension takes 64 for an old binary");
        Program.WriterModes.Should().NotContain(Program.Startup.PromptsJson, "it writes nothing, so a missing named data folder must not stop it");
    }

    [Fact]
    public void ARunOverAMissingDataFolder_AnswersWithTheObject_AndMakesNoFolder()
    {
        var missing = Path.Combine(_data, "not-made-yet");
        var output = new StringWriter();

        var code = PromptsJsonMode.Run(["--prompts-json"], name => name == "COAI_DATA_DIR" ? missing : null, output, _ => { });

        code.Should().Be(0);
        JsonDocument.Parse(output.ToString()).RootElement.GetProperty("prompts").GetArrayLength().Should().BeGreaterThan(0);
        Directory.Exists(missing).Should().BeFalse("a reader never makes the data directory");
        Directory.GetFileSystemEntries(_data).Should().BeEmpty();
    }

    [Fact]
    public void AWrongArgumentIsAnAnswerOf65_NeverOf64_AndStdoutStaysEmpty()
    {
        foreach (var args in new[] { new[] { "--prompts-json", "--bogus" }, ["--prompts-json", "extra"], ["--prompts-json", "--prompts-json"] })
        {
            var (code, said, err) = Run(args);

            code.Should().Be(65, $"`{string.Join(' ', args)}` is a request fault in a mode this binary knows");
            said.Should().BeEmpty("a refusal's sentence goes to stderr, never into the object a caller parses");
            err.Should().Contain("--prompts-json");
        }
    }

    [Fact]
    public void TheObjectCarriesTheServersOverrideCap_SoAPageRefusesWhatTheServerWouldNotRead()
    {
        // The page's Save is held to this number before it writes anything (src_vs_code/src/promptsPageHost.ts): one constant, the server's.
        var root = Object();

        root.GetProperty("overrideCapBytes").GetInt32().Should().Be(RolePrompts.OverrideCapBytes);
    }

    [Fact]
    public void AnOverrideThatIsASymbolicLink_IsNotRead_TheShippedTextStaysAndTheRowSaysWhy()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a right Windows gives only to some users");
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var prompts = new RolePrompts(_data);
        var outside = Path.Combine(_data, "outside-the-prompts-folder.txt");
        File.WriteAllText(outside, "TEXT-BEHIND-THE-LINK");
        Directory.CreateDirectory(Path.GetDirectoryName(prompts.FileToWrite("plan-critique"))!);
        File.CreateSymbolicLink(prompts.FileToWrite("plan-critique"), outside);

        var layered = prompts.Layered("plan-critique", () => "the shipped text");
        var row = Row("plan-critique");

        layered.Should().Be(new PromptText("the shipped text", Overridden: false), "a link is no override");
        prompts.OverrideRefusal("plan-critique").Should().Contain("symbolic link");
        row.GetProperty("overrideRefused").GetString().Should().Contain("symbolic link");
        row.GetProperty("effective").GetString().Should().NotContain("TEXT-BEHIND-THE-LINK");
        row.TryGetProperty("override", out _).Should().BeFalse();
    }

    [Fact]
    public async Task AnOverrideThatIsANamedPipe_IsNeverWaitedOn_TheShippedTextStays_AndTheRefusalSaysItIsNotARegularFile()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a named pipe made with mkfifo is a Unix file");
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var prompts = new RolePrompts(_data);
        var file = prompts.FileToWrite("plan-critique");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var made = await new ProcessLauncher().RunAsync(
            new ProcessRequest("mkfifo", [file], Path.GetDirectoryName(file)!) { Timeout = TimeSpan.FromSeconds(30) },
            TestContext.Current.CancellationToken);
        made.TimedOut.Should().BeFalse("mkfifo makes one file and exits; a hang is a fault of the machine, not a skip");
        Assert.SkipWhen(made.ExitCode != 0, "mkfifo is not usable here");

        var call = Task.Run(() => prompts.Layered("plan-critique", () => "the shipped text"), TestContext.Current.CancellationToken);
        var done = await Task.WhenAny(call, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

        done.Should().BeSameAs(call, "an open of a pipe would wait for a writer for ever");
        (await call).Should().Be(new PromptText("the shipped text", Overridden: false));

        // The judgement is of the OPENED descriptor (opened without blocking), so the person is told why the file there is not used.
        var refusal = Task.Run(() => prompts.OverrideRefusal("plan-critique"), TestContext.Current.CancellationToken);
        (await Task.WhenAny(refusal, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken))).Should().BeSameAs(refusal);
        (await refusal).Should().Contain("not a regular file");
        if (OperatingSystem.IsLinux())
        {
            (await refusal).Should().Contain("a FIFO", "Linux asks the descriptor its type (statx); macOS can only say it cannot seek");
        }
    }

    [Fact]
    public void AnOverrideInAFolderThatIsASymbolicLink_IsNotRead()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a symbolic link needs a right Windows gives only to some users");
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var prompts = new RolePrompts(_data);
        var elsewhere = Path.Combine(_data, "another-folder");
        Directory.CreateDirectory(elsewhere);
        File.WriteAllText(Path.Combine(elsewhere, Path.GetFileName(prompts.FileToWrite("plan-critique"))), "TEXT-IN-THE-OTHER-FOLDER");
        Directory.CreateSymbolicLink(Path.GetDirectoryName(prompts.FileToWrite("plan-critique"))!, elsewhere);

        prompts.Layered("plan-critique", () => "the shipped text").Should().Be(new PromptText("the shipped text", Overridden: false));
        prompts.OverrideRefusal("plan-critique").Should().Contain("symbolic link");
    }

    [Fact]
    public void AnOverrideOverTheCap_IsNotRead_AndOneAtTheCapIs()
    {
        var prompts = new RolePrompts(_data);
        var file = prompts.FileToWrite("plan-critique");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        File.WriteAllText(file, new string('a', RolePrompts.OverrideCapBytes));
        prompts.OverrideRefusal("plan-critique").Should().BeEmpty();
        prompts.Layered("plan-critique", () => "shipped").Overridden.Should().BeTrue("a file of exactly 64 KiB is read");

        File.WriteAllText(file, new string('a', RolePrompts.OverrideCapBytes + 1));
        prompts.Layered("plan-critique", () => "shipped").Should().Be(new PromptText("shipped", Overridden: false));
        prompts.OverrideRefusal("plan-critique").Should().Contain("64 KiB");
        Row("plan-critique").GetProperty("overrideRefused").GetString().Should().Contain("64 KiB");
    }

    [Fact]
    public void TheCapIsCountedOnTheBytesReadFromTheOpenedFile_NeverOnALengthAskedOfThePath()
    {
        // A file that grows between a size asked of the path and the read: on disk it is ten bytes when it is looked at, and the opened
        // handle serves one byte over the cap. The open is a seam here because the race cannot be timed in a test.
        var file = new RolePrompts(_data).FileToWrite("plan-critique");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "ten bytes!");
        var opened = new List<string>();
        var grown = new RolePrompts(_data, path =>
        {
            opened.Add(path);

            return new MemoryStream(Encoding.UTF8.GetBytes(new string('a', RolePrompts.OverrideCapBytes + 1)), writable: false);
        });

        grown.Layered("plan-critique", () => "shipped").Should().Be(new PromptText("shipped", Overridden: false));
        grown.OverrideRefusal("plan-critique").Should().Contain("64 KiB");
        opened.Should().AllBe(file, "the file opened is the override file itself");
        opened.Should().NotBeEmpty("the subject read through the open it was given");

        // The same seam with the cap exactly: read, so the refusal above is the count and not the seam.
        var atCap = new RolePrompts(_data, _ => new MemoryStream(Encoding.UTF8.GetBytes(new string('a', RolePrompts.OverrideCapBytes)), writable: false));
        atCap.Layered("plan-critique", () => "shipped").Overridden.Should().BeTrue();
    }

    [Fact]
    public void AnOverrideFileTheDiskWillNotRead_IsAnAnswerOf74()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "a file mode that denies reading is a Unix one");
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        new RolePrompts(_data).Override("plan-critique", "written");
        var file = new RolePrompts(_data).FileToWrite("plan-critique");
        File.SetUnixFileMode(file, UnixFileMode.None);
        try
        {
            if (CanRead(file))
            {
                return; // running with a right that ignores the mode (root): the failure cannot be made here
            }

            var (code, said, err) = Run("--prompts-json");

            code.Should().Be(74);
            said.Should().BeEmpty();
            err.Should().Contain("--prompts-json");
        }
        finally
        {
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    private static bool CanRead(string file)
    {
        try
        {
            _ = File.ReadAllText(file);

            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    [Fact]
    public async Task TheProcessEntryAnswersTheSameWay_OnOneLine()
    {
        var (said, code) = await Stdout.OfAsync(() => Program.RunAsync(["--prompts-json"]));

        code.Should().Be(0);
        said.TrimEnd('\n').Should().NotContain("\n", "one JSON object on one line, and nothing else on stdout");
        JsonDocument.Parse(said).RootElement.GetProperty("prompts").GetArrayLength().Should().BeGreaterThan(0);

        var (refused, refusedCode) = await Stdout.OfAsync(() => Program.RunAsync(["--prompts-json", "--nope"]));
        refusedCode.Should().Be(65);
        refused.Should().BeEmpty();
    }

    [Fact]
    public void TheModeIsInTheHelp_AndInTheOneShotList()
    {
        Program.HelpText.Should().Contain("`--prompts-json`");
        File.ReadAllText(Path.Combine(ProductionSources.RepositoryRoot(), ".agents", "PROJECT.md"))
            .Should().Contain("`--prompts-json`", "adding a one-shot mode means adding it to PROJECT.md's list");
    }

    // ---------- d1: the object ----------

    [Fact]
    public void WithNoOverride_EachRowCarriesItsFieldsAndTheEffectiveTextIsTheShippedText()
    {
        var root = Object();

        root.GetProperty("tokensEstimateNote").GetString().Should().Contain("estimate");
        root.GetProperty("longBytes").GetInt32().Should().Be(TextSizes.LongBytes);
        foreach (var row in root.GetProperty("prompts").EnumerateArray())
        {
            var id = row.GetProperty("id").GetString();
            row.GetProperty("effective").GetString().Should().Be(row.GetProperty("shipped").GetString(), $"'{id}' has no override");
            row.GetProperty("source").GetString().Should().Be("shipped");
            row.TryGetProperty("override", out _).Should().BeFalse($"'{id}' has no override to show");
            row.GetProperty("shipped").GetString().Should().NotBeNullOrWhiteSpace($"'{id}' ships a text");
            row.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
            row.GetProperty("facet").GetString().Should().NotBeNullOrWhiteSpace();
            row.GetProperty("editable").ValueKind.Should().BeOneOf(JsonValueKind.True, JsonValueKind.False);
        }
    }

    [Fact]
    public void ASavedOverride_IsTheEffectiveText_AndTheShippedTextIsStillShown()
    {
        var shipped = Row("plan-critique").GetProperty("shipped").GetString();
        new RolePrompts(_data).Override("plan-critique", "My own plan critique.\n");

        var row = Row("plan-critique");

        row.GetProperty("effective").GetString().Should().Be("My own plan critique.\n");
        row.GetProperty("override").GetString().Should().Be("My own plan critique.\n");
        row.GetProperty("shipped").GetString().Should().Be(shipped);
        row.GetProperty("source").GetString().Should().Be("override");
        row.GetProperty("overrideBytes").GetInt32().Should().Be(Encoding.UTF8.GetByteCount("My own plan critique.\n"));
    }

    [Fact]
    public void AnOverrideWithNoText_IsNoOverride_AsInTheInvocation()
    {
        new RolePrompts(_data).Override("plan-critique", "  \n\t\n");

        var row = Row("plan-critique");

        row.GetProperty("source").GetString().Should().Be("shipped");
        row.GetProperty("effective").GetString().Should().Be(row.GetProperty("shipped").GetString());
        row.TryGetProperty("override", out _).Should().BeFalse();
    }

    [Fact]
    public void TheEffectiveTextIsWhatTheResolverGives_ForEveryEditableId()
    {
        foreach (var id in RolePrompts.EditableIds)
        {
            new RolePrompts(_data).Override(id, $"Saved text of {id}.");
        }

        var rows = Object().GetProperty("prompts").EnumerateArray().ToDictionary(row => row.GetProperty("id").GetString()!);

        foreach (var id in RolePrompts.EditableIds)
        {
            rows[id].GetProperty("effective").GetString().Should().Be($"Saved text of {id}.", $"the page shows what the resolver gives for '{id}'");
        }
    }

    [Fact]
    public void ASizeIsInBytesOfTheEffectiveText_TheEstimateIsAQuarterRoundedUp_AndLongIsAboveTheConstant()
    {
        var prompts = new RolePrompts(_data);
        prompts.Override("plan-critique", new string('a', TextSizes.LongBytes));
        prompts.Override("conventions", new string('a', TextSizes.LongBytes + 1));
        prompts.Override("architecture", new string('é', 2)); // 4 bytes, 2 characters

        Row("plan-critique").GetProperty("long").GetBoolean().Should().BeFalse("at the constant is not above it");
        Row("conventions").GetProperty("long").GetBoolean().Should().BeTrue("one byte above the constant is long");
        var small = Row("architecture");
        small.GetProperty("effectiveBytes").GetInt32().Should().Be(4);
        small.GetProperty("tokensEstimate").GetInt32().Should().Be(1);
        foreach (var row in Object().GetProperty("prompts").EnumerateArray())
        {
            var bytes = row.GetProperty("effectiveBytes").GetInt32();
            bytes.Should().Be(Encoding.UTF8.GetByteCount(row.GetProperty("effective").GetString()!));
            row.GetProperty("shippedBytes").GetInt32().Should().Be(Encoding.UTF8.GetByteCount(row.GetProperty("shipped").GetString()!));
            row.GetProperty("tokensEstimate").GetInt32().Should().Be((bytes + 3) / 4);
            row.GetProperty("long").GetBoolean().Should().Be(bytes > TextSizes.LongBytes);
        }
    }

    // ---------- d2: editable is the resolver's word ----------

    [Fact]
    public void EditableIsTrueExactlyForTheIdsOfTheResolversList_AndEveryOtherRowSaysWhy()
    {
        var rows = Object().GetProperty("prompts").EnumerateArray().ToList();

        rows.Where(row => row.GetProperty("editable").GetBoolean()).Select(row => row.GetProperty("id").GetString())
            .Should().BeEquivalentTo(RolePrompts.EditableIds, "ONE list, owned by the resolver");
        foreach (var row in rows)
        {
            var reason = row.GetProperty("reason").GetString();
            if (row.GetProperty("editable").GetBoolean())
            {
                reason.Should().BeEmpty();
            }
            else
            {
                reason.Should().NotBeNullOrWhiteSpace($"'{row.GetProperty("id").GetString()}' is read-only and the page says why");
            }
        }
    }

    [Fact]
    public void TheNarrowLensesAndTheBa_AreReadOnly_AndTheUniversalPromptsAreEditable()
    {
        var universal = RoleCatalog.Builtin.Roles.Select(role => role.General.Id).ToList();
        var lenses = RoleCatalog.Builtin.Roles.SelectMany(role => role.Prompts).Where(choice => !choice.Universal).Select(choice => choice.Id).ToList();

        universal.Should().HaveCount(9);
        lenses.Should().HaveCount(22);
        universal.Should().OnlyContain(id => Row(id).GetProperty("editable").GetBoolean());
        foreach (var id in lenses.Append("ba"))
        {
            Row(id).GetProperty("editable").GetBoolean().Should().BeFalse($"no invocation reads an override of '{id}'");
        }
    }

    [Fact]
    public void ASavedFileForAReadOnlyPrompt_IsNotShownAsTheEffectiveText()
    {
        // The lens is shipped and listed, and no invocation selects it: a file saved for it is text nobody takes.
        new RolePrompts(_data).Override("plan-assumptions", "Text that no round will read.");

        var row = Row("plan-assumptions");

        row.GetProperty("effective").GetString().Should().Be(row.GetProperty("shipped").GetString());
        row.GetProperty("source").GetString().Should().Be("shipped");
        row.GetProperty("editable").GetBoolean().Should().BeFalse();
    }

    // ---------- d5: the coder of each vendor, one row each ----------

    [Fact]
    public void TheCoderPromptOfEachVendorIsOneRowEach()
    {
        var ids = Ids(Object());

        ids.Should().Contain(["coder", "coder.codex", "coder-agy"]);
        ids.Should().OnlyHaveUniqueItems();
        Row("coder").GetProperty("facet").GetString().Should().Be("coder");
        Row("coder.codex").GetProperty("facet").GetString().Should().Be("coder");
        Row("coder-agy").GetProperty("facet").GetString().Should().Be("coder");
    }

    // ---------- d3: the facets ----------

    [Fact]
    public void TheFacetsAreTheSevenOfTheSpecAndTheTestsGates_InTheOrderThePageShowsThem()
    {
        PromptFacets.Current.Facets.Select(facet => facet.Id).Should().Equal("gates", "tests", "review", "documents", "cons", "consask", "roles", "coder");
        JsonDocument.Parse(Run("--prompts-json").Out).RootElement.GetProperty("facets").EnumerateArray().Select(facet => facet.GetProperty("id").GetString())
            .Should().Equal("gates", "tests", "review", "documents", "cons", "consask", "roles", "coder");
    }

    [Fact]
    public void EveryPromptTheBuildEmbedsHasAFacet_AndTheFailureNamesThePrompt()
    {
        var embedded = typeof(PromptSources).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("CoaiMcp.prompts.", StringComparison.Ordinal) && name.EndsWith(".md", StringComparison.Ordinal))
            .Select(name => name["CoaiMcp.prompts.".Length..^".md".Length])
            .Concat(["ba", "scout", "judge", "coder", "coder.codex", "coder-agy"])
            .Distinct()
            .ToList();
        var listed = PromptSources.All().Select(source => source.Id).ToList();

        embedded.Except(listed).Should().BeEmpty("a prompt the build embeds is listed by the page, or the failure names it here");
        listed.Where(id => !PromptFacets.Current.Prompts.ContainsKey(id)).Should().BeEmpty("a prompt with no facet in shared/prompt-facets.json: the ids named here");
        PromptFacets.Current.Prompts.Keys.Except(listed).Should().BeEmpty("an entry of shared/prompt-facets.json whose prompt is gone: the ids named here");
    }

    [Fact]
    public void AFacetFileThatNamesAnUnknownFacet_IsABuildFault_AndAPromptItDoesNotNameIsRefusedByName()
    {
        var act = () => PromptFacets.Parse("""{"facets":[{"id":"gates","title":"Gates"}],"prompts":{"x":"nope"},"commands":{}}""");
        act.Should().Throw<InvalidOperationException>().WithMessage("*'x'*'nope'*gates*");

        var facets = PromptFacets.Parse("""{"facets":[{"id":"gates","title":"Gates"}],"prompts":{"x":"gates"},"commands":{}}""");
        facets.ForPrompt("x").Should().Be("gates");
        var missing = () => facets.ForPrompt("y");
        missing.Should().Throw<InvalidOperationException>().WithMessage("*'y'*no facet*");
    }

    [Fact]
    public void TheFacetFileInTheRepository_IsTheOneTheBinaryEmbeds()
    {
        var file = File.ReadAllText(Path.Combine(ProductionSources.RepositoryRoot(), "shared", "prompt-facets.json"));
        using var stream = typeof(PromptFacets).Assembly.GetManifestResourceStream(PromptFacets.Resource);

        stream.Should().NotBeNull("the build embeds shared/prompt-facets.json");
        using var reader = new StreamReader(stream!);
        reader.ReadToEnd().Should().Be(file);
    }
}
