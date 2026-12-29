using Xunit;
using FluentAssertions;
using CoaiMcp.Runners.Processes;

namespace CoaiMcp.Tests;

/// <summary>
/// `-o` means two different things to two vendors, and the stand-in believed only one of them.
/// </summary>
/// <remarks>
/// <para>Codex takes <c>-o &lt;absolute path&gt;.json</c> — where to WRITE the answer. Gemini takes
/// <c>-o json</c> — what FORMAT to answer in. The fake CLI read every <c>-o</c> as codex's, so a
/// gemini-shaped launch made it write a file literally called <c>json</c>, in its working
/// directory.</para>
/// <para>Every reviewer of a round shares that directory. Three gemini reviewers therefore opened
/// one file at once, and on Windows — where a share mode is enforced rather than advisory — the
/// losers died. It cost two release attempts, reported as
/// <c>gemini/SecurityReliability: exit -532462766</c> with a stack tail that named neither the
/// exception nor the path, and it never reproduced on a developer machine.</para>
/// </remarks>
[Collection("fakecli-env")]
public sealed class DashOIsNotAlwaysAPathTests : IDisposable
{
    private readonly string _dir = TempDir.For("coai-dasho-").Path;
    private readonly ProcessLauncher _launcher = new();

    public DashOIsNotAlwaysAPathTests()
    {
        Environment.SetEnvironmentVariable("FAKECLI_MODE", "vendor");
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", """{"findings": []}""");
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", """{"findings": []}""");
    }

    public void Dispose()
    {
        foreach (var name in (string[])["FAKECLI_MODE", "FAKECLI_OUTFILE_TEXT", "FAKECLI_STDOUT"])
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>The gemini argv, in the shape `GeminiRuntime` actually builds it.</summary>
    private ProcessRequest Gemini() =>
        new(FakeCliInvocations.Exe, ["-o", "json", "--approval-mode", "plan"], _dir)
        {
            StdIn = "the prompt",
            Timeout = TimeSpan.FromSeconds(30),
        };
}
