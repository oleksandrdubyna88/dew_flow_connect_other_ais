using System.Text;
using System.Text.Json;
using CoaiMcp.Server.Keys;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// Epoch 3 E2 s7 t2 — the one-shot mode <c>--keys</c>: list, add (ONE line on stdin, no echo), import, relabel, disable, enable, remove (KEY_POOL_SPEC.md sections 4 and 8). Scenarios K1 and K2 of the spec; the numbers
/// in the names are the task's <c>dod</c> ids. The sources (environment, file, creds) and <c>scan</c> are in <see cref="AKeySourcesTests"/>.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class AKeysModeTests
{

    [Theory]
    [InlineData("add", "--label", "one", "--token", "{T}")]
    [InlineData("add", "--label", "one", "--key", "{T}")]
    [InlineData("add", "--label", "one", "--token-file", "some-folder/anything")]
    [InlineData("add", "--label", "one", "--file", "some-folder/anything")]
    [InlineData("add", "--label", "one", "--from-env", "SOME_VARIABLE")]
    [InlineData("add", "--label", "one", "--secret", "{T}")]
    [InlineData("add", "--label", "one", "{T}")]
    [InlineData("add", "{T}")]
    [InlineData("import", "--token", "{T}")]
    public void D2_NoVerbTakesTheTextAsAnArgument_FromAFile_OrFromTheEnvironment(params string[] arguments)
    {
        using var world = new KeyWorld();
        var run = new KeysRun(world);
        run.Variables["SOME_VARIABLE"] = KeyWorld.Token("a");
        var args = arguments.Select(argument => argument.Replace("{T}", KeyWorld.Token("a"), StringComparison.Ordinal)).ToArray();

        var (code, output, said) = run.Do(string.Empty, args);

        code.Should().Be(65);
        (output + said).Should().NotContain(KeyWorld.Sentinel, "an answer never echoes an argument it does not understand");
        run.List().GetProperty("rows").GetArrayLength().Should().Be(0);
    }

    // ---------- d4: import ----------

    private static string Line(string label, string tag) => $$"""{"label":"{{label}}","token":"{{KeyWorld.Token(tag)}}"}""";

    // ---------- d5: list, relabel, disable, enable, remove, the revision ----------

    [Fact]
    public void D5_ListAnswersTheMetadataRows_TheUsableCount_TheRevision_AndTheSwitch_NeverAText()
    {
        using var world = new KeyWorld();
        var run = new KeysRun(world);
        run.Do(KeyWorld.Token("a"), "add", "--label", "one");
        run.Do(KeyWorld.Token("b"), "add", "--label", "two");
        var disabled = run.Do(string.Empty, "disable", "--id", KeyWorld.IdOf(KeyWorld.Token("b")), "--json");
        run.Settings["COAI_ROLE_CLAUDE_PERSON_SIGN_IN"] = "1";

        var listed = run.Do(string.Empty, "list", "--json");

        disabled.Code.Should().Be(0, disabled.Err);
        listed.Out.Should().NotContain(KeyWorld.Sentinel);
        using var answer = JsonDocument.Parse(listed.Out);
        answer.RootElement.GetProperty("usable").GetInt32().Should().Be(1);
        answer.RootElement.GetProperty("personSignInSwitch").GetBoolean().Should().BeTrue();
        answer.RootElement.GetProperty("adminRevision").GetInt32().Should().Be(3, "two adds and a disable");
        var rows = answer.RootElement.GetProperty("rows").EnumerateArray().ToList();
        rows.Should().HaveCount(2);
        rows[0].GetProperty("id").GetString().Should().Be(KeyWorld.IdOf(KeyWorld.Token("a")));
        rows[1].GetProperty("state").GetString().Should().Be("disabled");
        rows.SelectMany(row => row.EnumerateObject().Select(property => property.Name)).Should().NotContain(["token", "secret", "text"]);
        run.Do(string.Empty, "list").Out.Should().Contain("2 key(s), 1 usable").And.NotContain(KeyWorld.Sentinel);
    }

    [Theory]
    [InlineData("../../etc/passwd")]
    [InlineData("k-zzzzzzzzzzzz")]
    [InlineData("k-0123456789ab/../x")]
    [InlineData("")]
    public void D5_AnIdThatIsNotTheExactShape_IsRefused_BeforeAnyPathIsBuilt(string id)
    {
        using var world = new KeyWorld();
        var run = new KeysRun(world);
        run.Do(KeyWorld.Token("a"), "add", "--label", "one");

        foreach (var verb in new[] { "disable", "enable", "remove" })
        {
            run.Do(string.Empty, verb, "--id", id).Code.Should().Be(65, verb);
        }

        run.Do(string.Empty, "relabel", "--id", id, "--label", "x").Code.Should().Be(65);
        run.List().GetProperty("rows").GetArrayLength().Should().Be(1);
    }

}
