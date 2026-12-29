using System.Diagnostics;
using CoaiMcp.Core.Work;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// B12 — <c>coai-mcp --validate-work</c> run as a PROCESS answers the same bytes, and the same exit code, as the validator run in this test's own process, on every vector of
/// <c>shared/work-plan-vectors.json</c> and on the repository's <c>v2/</c> folder.
/// </summary>
/// <remarks>
/// The binary is the one <see cref="ServerBinary"/> names: the built (JIT) one, or — with <c>COAI_CONTRACT_EXE</c> set to a PUBLISHED binary, the release smoke — the Native AOT one. So the same
/// test is "JIT against in-process" in an ordinary run and "native against JIT" in the smoke, and a trim or AOT difference of the YAML reader or the JSON writer shows up as a byte that differs.
/// </remarks>
[Collection("console-out")]
public sealed class TheBinaryAnswersLikeTheInProcessValidatorTests : IDisposable
{
    private readonly TempDir _root = TempDir.For("coai-validate-binary-");

    private string DataDir => _root.At("data");

    private (int Code, string Out) InProcess(string cwd, WorkLimits limits)
    {
        var output = new StringWriter();
        var code = ValidateWorkMode.Run(["--validate-work", "plan"], Env(limits), cwd, output, _ => { });

        return (code, output.ToString());
    }

    private Func<string, string?> Env(WorkLimits limits) => name => name switch
    {
        "COAI_DATA_DIR" => DataDir,
        "COAI_ROLES_WORK_METHOD" => LimitsJson(limits),
        _ => null,
    };

    private static string LimitsJson(WorkLimits limits) =>
        $$"""{"maxEpicsPerEpoch":{{limits.MaxEpicsPerEpoch}},"mvpEpics":{"min":{{limits.MvpMin}},"max":{{limits.MvpMax}}},"maxStoriesPerEpic":{{limits.MaxStoriesPerEpic}},"maxTasksPerStory":{{limits.MaxTasksPerStory}}}""";

    public void Dispose() => _root.Dispose();
}
