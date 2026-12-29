using System.Text.Json;
using CoaiMcp.Server;
using CoaiMcp.Store;
using FluentAssertions;
using Xunit;

namespace CoaiMcp.Tests;

/// <summary>
/// coai v2 E3.S8 end to end: a review, a <c>cons</c> and a <c>consask</c> that name a plan item are recorded with it, and <c>--plan-report</c> — the REAL binary, over the
/// data folder the service wrote — lists the item with its counts; a call that names none is the old call, unchanged; and a path that could leave the repository is
/// refused before anything runs.
/// </summary>
/// <remarks>
/// Driven through the real <see cref="PanelService"/> and FakeCli, like <see cref="ARoundIsMintedAKeyTests"/>: the item travels from the argument through the engine, the
/// live record and the projection, and no unit of the three proves they agree.
/// </remarks>
[Collection("fakecli-env")]
public sealed class AWorkItemIsRecordedAndReportedTests : ConsultScenarioBase
{
    private const string Epic = "v2/epoch-1/e3-x";

    private const string Story = "v2/epoch-1/e3-x/stories/s8-y";

    private const string Task = "v2/epoch-1/e3-x/stories/s8-y/tasks/t1-z";

    private const string Clean = """{"findings": []}""";

    private const string Plan = "# PLAN — attributed\n\n1. one\n2. two\n";

    private const string Scope = """
        # SCOPE

        The parser counts the separator as a field. A reviewer that reads only the diff can say whether the change is defensible and never whether it is what was asked for.

        When it is done: a two-field input counts two, the suite shows it, and the separator is no field. Constraint: no new dependency.
        """;

    private static void Script(string answer)
    {
        Environment.SetEnvironmentVariable("FAKECLI_STDOUT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_OUTFILE_TEXT", answer);
        Environment.SetEnvironmentVariable("FAKECLI_EXIT", "0");
    }

    private static JsonElement Item(JsonElement report, string path) =>
        report.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("path").GetString() == path);
}
