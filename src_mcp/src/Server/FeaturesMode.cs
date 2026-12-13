using System.Text.Json;

namespace CoaiMcp.Server;

/// <summary>
/// <c>--features</c>: the capabilities this build has, printed as <c>{"features":[...]}</c>, and leave.
/// </summary>
/// <remarks>
/// <para>The extension writes a catalog field, or passes a flag, only when the installed binary lists it
/// (research/PLAN_one_model_catalog.md, epic 2 as revised by its plan round): the binary is the one thing that knows what
/// it does, where a <c>*_SINCE</c> constant would guess a release number nobody has cut yet. An older binary exits 64
/// for this mode, which the extension reads as an empty list.</para>
/// <para><b>An entry is added in the commit that makes it true, never ahead of it</b> — a listed capability the build
/// does not have is a field the extension sends and this binary ignores, the silence the list exists to end.</para>
/// </remarks>
internal static class FeaturesMode
{
    /// <summary>What this build accepts, each with the story that added it.</summary>
    internal static readonly IReadOnlyList<string> Listed =
    [
        // E2.1: `--collect-bugs --runtime <runtime>` — the Bugz ranking model is allowed by its row's runtime.
        "bugzRuntime",
        // E2.2: a row's `systemPrompt`, delivered in the prompt body after the product's instruction, never in argv.
        "systemPrompt",
        // E2.2: a CLI row's `timeoutMinutes`, its launch timeout in place of the round's.
        "timeoutMinutes",
        // E2.2: a CLI row's `effort` — claude's levels as --effort, a local row's per call; a codex row's kept, not sent.
        "cliEffort",
        // E2.3: a consultant on an api row, or a codex row on somebody else's endpoint (its provider on every turn).
        "apiConsultant",
        // E2.4: `--check-model` — the consultant's check of any catalog row, read on stdin (D10).
        "checkModel",
        // A row's `stream`: an api row asks for its answer as a stream (research/PLAN_api_streaming.md).
        "apiStream",
        // C2 (the epics 1–3 consultation): a consultant entry's and a question row's `row` — the whole catalog row, read
        // by the reviewer row's parser, its options applied to the consultation.
        "consultantRow",
        // A row's `fast`: its fast mode, Off by default, for codex and claude launches (research/PLAN_fast_mode.md).
        "fastMode",
        // `--providers` carries `settingProblems` — which setting and which stored value a refusal is about, by kind
        // (research/PLAN_paths_per_side.md E5.2); the Settings page prefers it to its own probe from a server that lists it.
        "settingProblems",
        // A row's `maxPromptKib`: the most its reviewer is sent in a first prompt; an over-cap reviewer is left out of the round, said
        // in the reply (research/PLAN_a_reviewer_is_not_sent_more_than_it_can_read.md). `providers` carries it back when set.
        "maxPromptKib",
        // The policy `auto` for When the rounds run out, the meaning of an absent COAI_ON_EXHAUSTED: no hold, no wait, no card;
        // not_reviewed, consult_first (research/PLAN_auto_never_asks_a_person.md, E1).
        "onExhaustedAuto",
        // The data folder backup (research/PLAN_data_folder_backup.md, E1): `--backup` and `--backup-status`. The extension enables its Backup block only for a binary that lists this.
        "dataBackup",
        // E1.S1 of research/PLAN_cons_asks_several_consultants.md: a consultant entry's `also` — further consultants for the caller —
        // is read, validated and reported; the extension writes it only to a binary that lists this. Until E1.S3 only the FIRST is asked.
        "consultantsMany",
    ];

    internal static async Task<int> RunAsync()
    {
        await Console.Out.WriteLineAsync(Answer());

        return 0;
    }

    /// <summary>The answer: one object, so a later field (a contract version, say) is an addition, not a new shape.</summary>
    internal static string Answer()
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartArray("features");
            foreach (var feature in Listed)
            {
                json.WriteStringValue(feature);
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }
}
