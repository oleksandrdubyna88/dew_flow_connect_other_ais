using System.Text.RegularExpressions;
using CoaiMcp.Core.Catalog;
using CoaiMcp.Core.Findings;
using CoaiMcp.Core.Rounds;

namespace CoaiMcp.Server;

/// <summary>
/// The prompt a reviewer is handed: its role's text, what it has to work with, and the finding
/// contract — composed in one place, by the only code that knows which of those it is.
/// </summary>
// `partial` for exactly one reason: to host a source-generated regex. Native AOT cannot compile a
// regex at runtime, so [GeneratedRegex] does it at build time and needs a partial method to fill in.
internal sealed partial class ReviewerPrompt(RolePrompts prompts)
{
    private readonly RolePrompts _prompts = prompts;

    /// <param name="material">What this reviewer holds — a checkout, the change, or an outline with hunks.</param>
    /// <param name="answers">
    /// The schema it answers in, quoted from the same text the schema FILE holds: a feature reviewer is
    /// offered <c>sourceRequests</c>, and no other reviewer is offered a field nobody would serve.
    /// </param>
    /// <param name="followUps">
    /// How many follow-up turns a request for source buys this reviewer (S3.2) — zero for every reviewer
    /// but a feature reviewer with the switch on, and what the outline truth says about its requests.
    /// </param>
    /// <param name="codeCommit">The commit the copy in its folder was made from.</param>
    /// <param name="whyNoCode">Why it has no copy although its round asked for one — empty for every other reviewer.</param>
    internal string ComposePrompt(PromptChoice choice, string context, ReaderMaterial material, SchemaShape answers, int followUps = 0, string personInstruction = "", string codeCommit = "", string whyNoCode = "") =>
        $"{WithoutTheStaleClaim(_prompts.ForChoice(choice))}\n\n{WhatYouHave(material, followUps, codeCommit, whyNoCode)}\n\n{PersonInstruction.Section(personInstruction)}{PersonInstruction.ContractHeading}\n\nReturn ONLY a JSON object matching this schema — no fences, no prose:\n\n{SchemaFile.Text(answers)}\n\n{context}";

    /// <summary>
    /// What the reviewer actually has — said once, by the only code that knows which it is.
    /// </summary>
    /// <remarks>
    /// <para>Eighteen of the twenty-five shipped prompts opened with "You have the checkout
    /// read-only and the diff below", unconditionally — and the DEFAULT mode hands a code reviewer
    /// an empty temp directory and no checkout at all. So the product told the model a repository
    /// was there, the model went to look, and an agentic CLI running headless has nobody to ask for
    /// the permission a shell command needs: it refused itself and returned NOTHING. Measured
    /// 2026-09-06 over 71 antigravity reviewer runs: 15 of them, 21 %, all at that same wall, on two
    /// different reasoning efforts.</para>
    /// <para>The claim could never live in the prompt FILES, because there it can only ever be one
    /// of the two truths — and a prompt somebody has overridden in the catalog needs the sentence
    /// just as much as a shipped one, which is the second reason it is here.</para>
    /// </remarks>
    /// <summary>
    /// The old claim, removed from a prompt that still carries it.
    /// </summary>
    /// <remarks>
    /// <para>The prompt catalog is EDITABLE: a prompt somebody overrode before 2026-09-06 sits in
    /// their own data directory still opening with "You have the checkout read-only and the diff
    /// below", and no edit to the shipped files can reach it. Composing the true sentence underneath
    /// it hands the model two opposite instructions in one prompt — which is worse than either
    /// sentence alone, and is the shape that made a headless CLI go looking for a tool in the first
    /// place. Raised by gemini at the plan gate of the change that removed the claim, and again by
    /// the local reviewer at its code gate.</para>
    /// <para>Only that one sentence is removed. A person's own prompt is theirs; this strips the
    /// line the product used to put in it and nothing else.</para>
    /// </remarks>
    internal static string WithoutTheStaleClaim(string prompt)
    {
        var stripped = StaleClaim().Replace(prompt, string.Empty).TrimStart();

        // An override consisting ONLY of that sentence would become an empty prompt, and an empty
        // prompt to a reviewer is worse than a contradictory one: it produces the silent empty
        // answer this whole change exists to stop. Keep their text and let the composed sentence
        // disagree with it — visible beats blank. (Raised at the code gate, 2026-09-06.)
        return stripped.Length > 0 ? stripped : prompt;
    }

    // ANCHORED, and only to horizontal whitespace. Both halves were bought at the same gate round:
    // unanchored, "I know you have the checkout read-only and the diff below." inside somebody's own
    // sentence would be stripped and leave "I know"; with \s* instead of [ \t]*, a claim standing
    // between two paragraphs took a paragraph separator with it. So the match must begin a line or
    // follow a sentence end, and it may only eat the indentation in front of itself. The \s+ BETWEEN
    // the words stays — that is what tolerates the line wrap the prompt files were written with.
    // The TAIL matters as much: eat the line's own terminator when the claim stood on its own line,
    // otherwise eat the space after it. Without that, removing a mid-sentence claim left two spaces
    // and removing a whole line left a blank one.
    [GeneratedRegex(
        @"(?:(?<=^)|(?<=[.!?][ \t]))[ \t]*You\s+have\s+the\s+(?:repository\s+)?checkout\s+read-only\s+and\s+the\s+diff\s+below\.(?:[ \t]*\r?\n)?[ \t]*",
        RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex StaleClaim();

    /// <summary>The sentence for each truth, for a reviewer with no follow-up turn — every reviewer but a feature reviewer with the switch on.</summary>
    internal static string WhatYouHave(ReaderMaterial material) => WhatYouHave(material, followUps: 0);

    /// <summary>The sentence for each truth — a material with none throws when the prompt is composed, rather than a silent default.</summary>
    internal static string WhatYouHave(ReaderMaterial material, int followUps, string codeCommit = "", string whyNoCode = "") => material switch
    {
        ReaderMaterial.Checkout => ACopyOfTheCode(codeCommit) + " If the change touches one of those files, you see it in the change below. The copy has no "
            + "git history, so git commands do not work in it. Review the change, not the codebase.",
        ReaderMaterial.Change when whyNoCode.Length > 0 => "## What you have\n\nThe material below — the change, the plan and this "
            + "project's written rules — and NOTHING else. You were to have a copy of the project's code too, but it could not be made: "
            + $"{whyNoCode}. So you have NOT seen the code around the change; say so where a finding depends on it. There is no tool you "
            + "can call: do not try to run a command, list a directory or read a file. Answer from what is here.",
        ReaderMaterial.Change => "## What you have\n\nThe material below — the change, the plan and this "
            + "project's written rules — and NOTHING else. There is no checkout in your working "
            + "directory and no tool you can call: do not try to run a command, list a directory "
            + "or read a file. Answer from what is here.\n\nThat is deliberate: a reviewer "
            + "given the change alone finds more of what matters than one sent exploring a "
            + "repository.",
        ReaderMaterial.Outline => OutlineTruth + (followUps > 0 ? RequestsAreServed(followUps) : RequestsAreRecorded),
        ReaderMaterial.CodeCopy => CodeCopyTruth(codeCommit),
        ReaderMaterial.WithoutCode => WithoutCodeTruth,
        _ => throw new ArgumentOutOfRangeException(nameof(material), material, "a reader material with no sentence — say what the reviewer holds"),
    };

    /// <summary>What the copy in a reviewer's folder is, for every stage that gives one (issues #1199, #1201).</summary>
    private static string ACopyOfTheCode(string commit) =>
        $"## What you have\n\nA READ-ONLY copy of the project's committed files at commit {commit} — in your working directory, or in the folder that "
        + "the end of this prompt names — and the material below. Work that is not committed is not in the copy, and files that configure an AI tool (AGENTS.md, CLAUDE.md, "
        + ".claude, .codex and the like) were left out of it.";

    /// <summary>
    /// A gate reviewer's truth with the code (issue #1199): what the copy is, and how much of it to read. The owner's rule:
    /// read as much as the review needs, and stop once it is found.
    /// </summary>
    private static string CodeCopyTruth(string commit) =>
        ACopyOfTheCode(commit) + "\n\n"
        + "Use the code to check what the variants file, the plan or a drawing says about the product: a control, a text, a block "
        + "name, a data flow. Start from the names in the file and open those places. As soon as a statement is confirmed or "
        + "disproved, stop reading for it and go to the next one. When every such statement is checked, stop reading and answer.\n\n"
        + "Do not tour the repository, do not review code the variants do not touch, and do not build or run tests.";

    /// <summary>A gate reviewer's truth without the code: no copy could be made, or this reviewer reads no files.</summary>
    private const string WithoutCodeTruth =
        "## What you have\n\nThe material below and NOTHING else. You have NOT seen the project's code, so what the variants say "
        + "about the product is unchecked. There is no checkout in your working directory and no tool you can call: do not try to "
        + "run a command, list a directory or read a file. Answer from what is here.";

    /// <summary>
    /// The feature reviewer's truth (plan §4.6): an outline with the changed hunks, no files — and source
    /// it may ask for.
    /// </summary>
    /// <remarks>
    /// <para>Every mark it explains is one the context really carries: the <c>*</c> of
    /// <c>OutlineComposer</c>, the truncation marker of <c>MemberHunks</c>, the "What this context left out"
    /// section of <c>OmissionsRenderer</c>.</para>
    /// <para><b>What a request buys is said by the switch, not by the version.</b> With follow-up turns
    /// (S3.2, the default), a request is answered in the next turn and only the LAST answer counts — so
    /// the reviewer is told to ask, and told that its findings are asked for again with the source in
    /// hand. With <c>COAI_FEATURE_SOURCE_FOLLOWUPS=0</c> nobody answers a request inside the round, and
    /// saying "you will be sent the source" would make a reviewer hold a finding back for a turn that
    /// never comes — so that sentence says what happens, and asks for the findings now. Both agree with
    /// <c>feature-review.md</c>, which asks for source by name and says a seam suspected but unconfirmed is
    /// a request rather than a finding.</para>
    /// </remarks>
    private static readonly string OutlineTruth =
        "## What you have\n\nThe material below and NOTHING else. There is no checkout in your working directory "
        + "and no tool you can call: do not try to run a command, list a directory or read a file.\n\n"
        + "Of the code you have an OUTLINE and the CHANGED HUNKS, not the files. The outline lists every changed file's "
        + "declarations at head — signatures only, no bodies, with their line spans — and marks with `*` each "
        + "declaration a change touched. Under it, the changed hunks of each changed member (`git diff -U3`), the "
        + "smallest changes chosen first; a member's hunk longer than "
        + $"{Core.Feature.FeatureBudget.MaxHunkBytesPerMember / 1024} KB is truncated and ends with "
        + "\"[N more changed lines — ask for source]\". Files and hunks the budget could not hold are named under "
        + "\"What this context left out\".\n\n"
        + "Where a signature or a truncated hunk is not enough to judge, ask for the source in `sourceRequests` — the "
        + "file, a symbol or a line span, and why. ";

    private const string RequestsAreRecorded =
        "In this round a request is RECORDED with your answer and handed to the implementer; it is NOT answered "
        + "inside this review. So put every finding you can stand behind from what is here into `findings` now, and "
        + "put what you would need to confirm a suspicion into `sourceRequests`.";

    /// <summary>What a request buys with the turn loop on: the next turn, up to the cap, and only the last answer counts.</summary>
    private static string RequestsAreServed(int followUps) =>
        $"A request is ANSWERED: the source arrives in a follow-up turn appended below this material — up to {followUps} "
        + $"follow-up turn{(followUps == 1 ? string.Empty : "s")} — read from the commit under review, at most "
        + $"{Core.Feature.SourceBudget.RequestsPerTurn} requests a turn and {Core.Feature.SourceBudget.TurnBytes / 1024} KB "
        + $"a turn ({Core.Feature.SourceBudget.ReviewerBytes / 1024} KB in all); a request that cannot be served says why. "
        + "Only your LAST answer counts, so put every finding you can already stand behind into `findings` now, "
        + "put what you need to confirm a suspicion into `sourceRequests`, and answer again in full when the source arrives.";
}
