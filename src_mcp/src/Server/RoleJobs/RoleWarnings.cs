using System.Text.Json.Nodes;
using CoaiMcp.Core.Notices;

namespace CoaiMcp.Server.RoleJobs;

/// <summary>
/// The <c>warnings</c> of a role job's result envelope: what the job did that is not a stop and that a person reading the result should see. Today one code, <see cref="ModelMismatch"/>.
/// </summary>
/// <remarks>
/// <para>A warning is added to the envelope the ROLE built — the scout's, the judge's, the BA's, the coder's — in one place, after the work ended, so no role carries its own copy. It never changes a state, a stop or a field the role wrote:
/// the key <c>warnings</c> is absent when there is nothing to warn about, so a result without one reads as it always did.</para>
/// <para><b>model-mismatch</b> (the port of PR #1065, research/RESULTS_haiku_alias_in_plan_mode.md): the CLI's own result named another model family than the one the route asked for. The answer was valid and was paid for, so the job
/// succeeds; the warning says which model ran, which is the one the money was spent on.</para>
/// </remarks>
internal static class RoleWarnings
{
    /// <summary>The CLI's own result says another family answered than the one asked for.</summary>
    public const string ModelMismatch = "model-mismatch";

    /// <summary>
    /// <paramref name="outcome"/> with a <c>model-mismatch</c> warning in its result when <paramref name="mismatch"/> says there was one: a success, and a failure that left a result behind (a coder's evidence). Any other outcome, an empty sentence, and a
    /// result that is not one JSON object come back as they were. Never throws.
    /// </summary>
    public static RoleWorkOutcome Added(RoleWorkOutcome outcome, string mismatch)
    {
        if (mismatch.Length == 0)
        {
            return outcome;
        }

        return outcome switch
        {
            RoleWorkOutcome.Succeeded done => done with { ResultJson = With(done.ResultJson, ModelMismatch, mismatch) },
            RoleWorkOutcome.Failed { ResultJson: { } json } failed => failed with { ResultJson = With(json, ModelMismatch, mismatch) },
            _ => outcome,
        };
    }

    private static string With(string resultJson, string code, string text)
    {
        try
        {
            if (JsonNode.Parse(resultJson) is not JsonObject envelope)
            {
                return resultJson;
            }

            JsonNode warning = new JsonObject { ["code"] = code, ["text"] = Redaction.SafeText(text, Redaction.DetailLimit) };
            if (envelope["warnings"] is JsonArray existing)
            {
                existing.Add(warning);
            }
            else
            {
                envelope["warnings"] = new JsonArray(warning);
            }

            return envelope.ToJsonString();
        }
        catch (System.Text.Json.JsonException)
        {
            return resultJson;
        }
    }
}
