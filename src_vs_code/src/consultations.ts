/**
 * A consultation as it sits in `<dataDir>/consultations/<id>.json`, and the card the sidebar draws.
 *
 * <p>Pure and `vscode`-free, like `rounds.ts` and `escalations.ts` beside it: the parser meets files
 * written by a server that may be a version ahead or behind, so every fallback here is a unit test
 * rather than a claim.</p>
 *
 * <p><b>Running ones only.</b> The sidebar is present tense — the 2026-09-05 ruling that took the
 * finished rounds out of it — so a consultation that is closed or failed is read in the log page,
 * not here. What a person wants from the sidebar is "is something being asked right now, and of
 * whom".</p>
 */

import { kindOf } from './consultKind';

/** One answered turn, as the record keeps it. */
export interface ConsultationTurn {
  readonly utc: string;
  readonly problem: string;
  readonly advice: string;
  readonly seconds: number;
  readonly tokensIn: number;
  readonly tokensOut: number;
  readonly costUsd: number | null;
}

/** The states the server writes. `closed` and `failed` are over; the other three are not. */
export const RUNNING_STATUSES: readonly string[] = ['asking', 'open', 'interrupted'];

/**
 * How a consultation ENDED, as against why it stopped — the two questions `Reason` used to answer
 * with one string.
 *
 * <p>Three of the four are somebody's verdict: a caller that verified the advice, or a person
 * closing one by hand. The fourth is the server's own, and it is deliberately not a verdict —
 * `lapsed` says the budget ran out or the thing sat idle, which is a fact about the clock rather
 * than about whether the advice was any good. Flattening it into `abandoned` would put words in
 * somebody's mouth. (issue #309, the plan round.)</p>
 */
export const OUTCOMES: Readonly<Record<string, string>> = {
  solved: 'solved',
  not_solved: 'not solved',
  abandoned: 'abandoned',
  lapsed: 'ran out',
};

/**
 * What a PERSON may record when they close one by hand, and what each word means.
 *
 * <p>Three, not four: `lapsed` is the server's own statement that the clock ran out, and offering it
 * here would be asking somebody to state a fact that is not theirs — the server refuses it from this
 * door anyway. The detail beside each is the catalogue's own sentence, for the reason the consultant
 * picker carries one: a list of bare words leaves a person choosing between them with nothing to
 * choose ON. (issue #309.)</p>
 */
export const CLOSE_CHOICES: readonly { readonly outcome: string; readonly label: string; readonly detail: string }[] = [
  { outcome: 'solved', label: 'Solved', detail: 'the advice was verified and it worked' },
  { outcome: 'not_solved', label: 'Not solved', detail: 'it was verified and it did not' },
  { outcome: 'abandoned', label: 'Abandoned', detail: 'nobody is going to act on it' },
];

/**
 * The sentence out of a one-shot mode's answer, or the raw text when it is not ours.
 *
 * <p>The server writes `{"error": "…"}` for a refusal and a `CloseAnswer` for a success, both on
 * stdout. A caller that showed the raw JSON would be showing a person braces; one that showed
 * nothing when the JSON did not parse would hide a crash. (issue #309.)</p>
 */
export function refusalIn(output: string): string {
  try {
    const parsed: unknown = JSON.parse(output);
    const said = (parsed as { error?: unknown; said?: unknown } | null);
    const sentence = typeof said?.error === 'string' ? said.error
      : typeof said?.said === 'string' ? said.said
        : '';

    return sentence.length > 0 ? sentence : output.trim();
  } catch {
    return output.trim().length > 0 ? output.trim() : 'the server said nothing at all';
  }
}

/** What no outcome at all looks like. A dash, and never a word that could be read as a verdict. */
export const NO_OUTCOME = '\u2014';

/**
 * What the log says about how a consultation ended.
 *
 * <p><b>Absent is not a verdict, and that is the whole of this function.</b> Every record written
 * before this field existed carries nothing, and so does every one an older server still writes —
 * and reading that as `not_solved`, or inferring `solved` from a `closed` status, would turn "the
 * budget ran out" into "it worked". A value this build does not recognise is treated the same way:
 * a newer server may write a fifth word, and guessing at it is the same mistake one release later.</p>
 */
export function outcomeSaid(outcome: string | undefined): string {
  return OUTCOMES[outcome ?? ''] ?? NO_OUTCOME;
}

/**
 * Who supplied the outcome, as a person reads it.
 *
 * <p>Three doors and they are three different claims: an AI that verified its own advice, a person
 * who decided, and the clock. The server keeps them apart as a field precisely so that nobody has
 * to read a free-text note to tell them apart — so showing the word and not its author would throw
 * the distinction away one layer before the eye.</p>
 *
 * <p>Empty for an author this build does not recognise, on the same rule `outcomeSaid` follows: a
 * newer server may write a fourth source, and a guess at it is the same mistake one release later.
 * Empty for `server` too — `ran out` already says the clock did it, and "ran out · by the server"
 * is the same sentence twice. (issue #309.)</p>
 */
export function outcomeBySaid(outcomeBy: string | undefined): string {
  return outcomeBy === 'caller' ? 'by the AI' : outcomeBy === 'person' ? 'by hand' : '';
}

/**
 * The exit code that means "this binary has never heard of that mode", and NOTHING else.
 *
 * <p>`.agents/PROJECT.md` reserves 64 for exactly this, so that a caller can tell a server too old
 * for a feature from a server that understood the request and declined it — which answers 65. The
 * two halves of this product update separately, so an extension newer than its server is an
 * ordinary Tuesday rather than a corner case, and it is the one failure whose cure is a version
 * rather than a different click.</p>
 */
export const SERVER_TOO_OLD = 64;

export interface Consultation {
  readonly id: string;
  readonly callerKind: string;
  readonly repoPath: string;
  readonly branch: string;
  readonly vendor: string;
  readonly model: string;
  readonly status: string;
  readonly startedUtc: string;
  readonly updatedUtc: string;
  readonly maxTurns: number;
  readonly turns: readonly ConsultationTurn[];
  readonly alert: string;
  readonly reason: string;
  /** `stuck`, `cadence` or `risk` — `stuck` for a record written before the kinds existed. */
  readonly kind: string;
  /** The plan an ordered consultation named, repo-relative; empty for a stuck one. */
  readonly plan: string;
  /** What it covered: `4-6`, `7`, `5/5.1`; empty for a stuck one. */
  readonly epics: string;
}

/**
 * One record, or nothing.
 *
 * <p>An id and a status are what make a file a consultation; everything else is defaulted, because a
 * server one version behind wrote fewer fields and a card missing a number is better than a sidebar
 * that refuses to draw. The same decision `parseSession` made, for the same reason.</p>
 */
export function parseConsultation(text: string): Consultation | undefined {
  try {
    const parsed = JSON.parse(text) as Partial<Consultation>;
    if (typeof parsed.id !== 'string' || parsed.id.length === 0 || typeof parsed.status !== 'string') {
      return undefined;
    }

    return {
      id: parsed.id,
      callerKind: text_(parsed.callerKind),
      repoPath: text_(parsed.repoPath),
      branch: text_(parsed.branch),
      vendor: text_(parsed.vendor),
      model: text_(parsed.model),
      status: parsed.status,
      startedUtc: text_(parsed.startedUtc),
      updatedUtc: text_(parsed.updatedUtc),
      maxTurns: typeof parsed.maxTurns === 'number' && parsed.maxTurns > 0 ? parsed.maxTurns : 0,
      turns: Array.isArray(parsed.turns) ? parsed.turns.filter(isTurn) : [],
      alert: text_(parsed.alert),
      reason: text_(parsed.reason),
      kind: kindOf(text_(parsed.kind)),
      plan: text_(parsed.plan),
      epics: text_(parsed.epics),
    };
  } catch {
    return undefined;
  }
}

/** Whether this one is still going, which is the only kind the sidebar shows. */
export function isLive(consultation: Consultation): boolean {
  return RUNNING_STATUSES.includes(consultation.status);
}

/**
 * A turn is an object whose numbers are numbers.
 *
 * <p>Loose enough to take a turn from a server that added a field, strict enough that the card's
 * token sum cannot become `NaN` — which is a number nobody can read, and the only way this file can
 * put one on screen. (gemini, code round.)</p>
 */
function isTurn(value: unknown): value is ConsultationTurn {
  if (typeof value !== 'object' || value === null) {
    return false;
  }
  const turn = value as Partial<ConsultationTurn>;

  return Number.isFinite(turn.seconds) && Number.isFinite(turn.tokensIn) && Number.isFinite(turn.tokensOut);
}

function text_(value: unknown): string {
  return typeof value === 'string' ? value : '';
}
