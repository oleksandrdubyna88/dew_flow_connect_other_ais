/**
 * One read of the rounds of a store that is not read through the window's own files (issue #1256): the log of a folder that a `coai-mcp` names, as the page can draw it.
 *
 * <p>The page draws its rows from the session files of the window's own folder. Of any other folder it has only what that side's `coai-mcp` says, so the answer carries each round's whole row, and here it becomes the same
 * {@link SessionFile} the page knows. No import of `vscode`.</p>
 */
import type { RoundRecord, SessionFile } from './rounds';
import { type DbLog, parseLog } from './roundsDb';
import { type SideCall, type SideRun, whyNot } from './gateSides';

/** Starts the `coai-mcp` of one side. */
export type StoreRun = (args: readonly string[], call: SideCall) => Promise<SideRun>;

/** Which folder a read is of: the one that Claude Code uses on that side, or the one that the call itself is given. */
export type FolderFlag = '--claude-folder' | '--given-folder';

/** The folder as the server named it. */
export interface StoreName {
  readonly id: string;
  readonly dataDir: string;
  readonly claude: boolean;
  /** When its newest round started, or nothing. */
  readonly newest: string;
}

export type StoreRead =
  | { readonly kind: 'read'; readonly store: StoreName; readonly log: DbLog; readonly sessions: readonly SessionFile[] }
  /** A `coai-mcp` that does not know the flag: what it answered may be of another folder, so it is not shown. */
  | { readonly kind: 'old' }
  /** That side has no `coai-mcp` at all. */
  | { readonly kind: 'none' }
  | { readonly kind: 'unread'; readonly why: string };

const LOG: SideCall = { ms: 8_000, maxBytes: 16 * 1024 * 1024 };
const EX_USAGE = 64;
const EX_NOT_FOUND = 127;

const text = (value: unknown): string => (typeof value === 'string' ? value : '');
const fields = (value: unknown): Readonly<Record<string, unknown>> => (typeof value === 'object' && value !== null ? value as Record<string, unknown> : {});
const list = (value: unknown): readonly unknown[] => (Array.isArray(value) ? value : []);

/** The log of a folder. `since` is the period that the server counts over; `limit` 1 asks only how new it is, or only for the consultations that `words` choose. */
export async function readStore(run: StoreRun, flag: FolderFlag, limit: number, since = '', ...words: readonly string[]): Promise<StoreRead> {
  const args = ['--log', '--paged', '--limit', String(limit), ...(since === '' ? [] : ['--since', since]), ...words, flag];
  const answer = await run(args, LOG).catch((error: unknown): SideRun => ({ code: -1, output: '', why: String(error) }));

  return WITHOUT[answer.code] ?? read(answer);
}

/** The exits that say that there is no answer of this kind there. */
const WITHOUT: Readonly<Record<number, StoreRead>> = { [EX_NOT_FOUND]: { kind: 'none' }, [EX_USAGE]: { kind: 'old' } };

const read = (answer: SideRun): StoreRead => (answer.code === 0 ? answered(answer.output) : { kind: 'unread', why: whyNot(answer, LOG) });

function answered(output: string): StoreRead {
  const log = parseLog(output, true);
  if (!log.read) {
    return { kind: 'unread', why: 'its answer could not be read' };
  }
  const raw = fields(JSON.parse(output));
  const store = storeOf(raw['store']);

  return store === undefined ? { kind: 'old' } : { kind: 'read', store, log, sessions: list(raw['rounds']).flatMap(sessionOf) };
}

function storeOf(value: unknown): StoreName | undefined {
  const raw = fields(value);
  const id = text(raw['id']);

  return id === '' ? undefined : { id, dataDir: text(raw['dataDir']), claude: raw['client'] === 'claude', newest: text(raw['newestRound']) };
}

/** One round of the answer as the session file that it came from, with that one round in it. */
function sessionOf(value: unknown): readonly SessionFile[] {
  const round = fields(value);
  const row = round['row'];
  if (typeof row !== 'object' || row === null) {
    return [];
  }

  return [{
    state: { sessionId: text(round['sessionId']), repoPath: text(round['repoPath']), branch: text(round['branch']), stage: text(round['stage']), awaitingResolve: false },
    rounds: [recordOf(round, fields(row))],
  }];
}

function recordOf(round: Readonly<Record<string, unknown>>, row: Readonly<Record<string, unknown>>): RoundRecord {
  const reviewerStates = list(row['reviewers']).map(reviewerOf);

  return {
    stage: text(round['stage']),
    number: Number(round['number']),
    verdict: text(row['verdict']),
    gatingCount: Number(row['gating']),
    reviewers: answeredText(reviewerStates),
    completedUtc: text(row['completedUtc']),
    status: text(row['status']),
    startedUtc: text(round['startedUtc']),
    subject: text(row['subject']),
    note: text(round['note']),
    reviewerStates,
    ...tokensOf(row),
    costUsd: typeof row['costUsd'] === 'number' ? row['costUsd'] : null,
    ...extras(round),
  };
}

/** The database keeps 0 for "nobody said": no count is shown then, never a zero. */
function tokensOf(row: Readonly<Record<string, unknown>>): Pick<RoundRecord, 'tokensIn' | 'tokensOut'> {
  const [tokensIn, tokensOut] = [Number(row['tokensIn']), Number(row['tokensOut'])];

  return tokensIn + tokensOut > 0 ? { tokensIn, tokensOut } : {};
}

/** The parts of a round that the log has always carried, under the names that a session file has them. */
const extras = (round: Readonly<Record<string, unknown>>): Partial<RoundRecord> =>
  Object.fromEntries(['caller', 'planSource', 'size'].filter((name) => round[name] !== undefined && round[name] !== null).map((name) => [name, round[name]]));

/**
 * The rounds of the database that stand in for session files nobody has read yet (issue #1291), as those files would have them.
 *
 * <p>The database keeps an instant with all seven digits of its fraction, and the writer of the session files leaves the zeros at its end out. A row is known by the
 * instant its round started, so what was opened or ticked on a row stays when the round of the file takes its place.</p>
 */
export function standIns(log: DbLog | undefined, read: readonly SessionFile[]): readonly SessionFile[] {
  const known = new Set(read.flatMap(namesOf));

  return (log?.sessions ?? []).filter((one) => one.state.sessionId !== '' && !namesOf(one).some((name) => known.has(name)))
    .map((one) => ({ ...one, rounds: one.rounds.map((round) => ({ ...round, startedUtc: asInAFile(round.startedUtc ?? ''), completedUtc: asInAFile(round.completedUtc) })) }));
}

/** A round of a session by its stage and number, which is how the database knows one too. */
const namesOf = ({ state, rounds }: SessionFile): readonly string[] => rounds.map((round) => `${state.sessionId} ${round.stage} ${round.number}`);

const asInAFile = (instant: string): string => instant.replace(/(\.\d*?)0+Z$/, '$1Z').replace('.Z', 'Z');

type Reviewer = NonNullable<RoundRecord['reviewerStates']>[number];

function reviewerOf(value: unknown): Reviewer {
  const raw = fields(value);

  return {
    provider: text(raw['provider']), role: text(raw['role']), status: text(raw['status']), findings: Number(raw['findings']), note: text(raw['note']), seconds: Number(raw['seconds']),
    ...(text(raw['model']) === '' ? {} : { model: text(raw['model']) }),
    ...(text(raw['effort']) === '' ? {} : { effort: text(raw['effort']) }),
  };
}

function answeredText(reviewers: readonly Reviewer[]): string {
  const done = reviewers.filter((one) => one.status === 'done').length;

  return done === reviewers.length ? `all ${done} reviewers answered` : `${done} of ${reviewers.length} reviewers answered`;
}
