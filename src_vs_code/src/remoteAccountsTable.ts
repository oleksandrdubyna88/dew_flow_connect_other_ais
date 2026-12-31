import { byCodeUnit } from './codeUnitOrder';
import { ACCOUNTS_SECONDS, ACCOUNTS_UNREADABLE_SAID, EMAIL_PLAIN_MAX, plainValue } from './remoteAccountsReply';
import type { AccountsRead, AgyGroup, ManagerWord } from './remoteAccountsReply';
import { NO_MANAGER_SAID, forList, unreadableClause, unsafeSaid } from './remoteAccountsRows';
import type { HostMemory, Memory, UsageMiss } from './remoteAccountsRound';
import type { HostStanding } from './remoteHosts';
import { HOSTS_SAID } from './remoteHostsSaid';
import { isWslKey, splitWslKey } from './remotePlaces';
import type { WslFacts } from './remoteWslRound';
import type { Permission } from './remotePermission';
import { percentLeft, windowLabel } from './usageWords';
import { EMAIL_COLOURS, emailSlots } from './vendorColour';
import { AGY_BLOCKS_MAX } from './remoteAccountsAgyBlocks';
import type { AgyBlock, AgyWhy } from './remoteAccountsAgyBlocks';

/**
 * The model of the accounts tab (E2.S2, contract C4). PURE: what the window holds goes in, and ONE JSON-serialisable value comes out, so the
 * page only draws. Every time in it is an ABSOLUTE instant (ms since the epoch), never an age: the page writes the ages from its own clock.
 *
 * <p><b>A missing number is never a zero.</b> A window's `left` is made by `percentLeft` in ONE place (`cellOf`) and is `null` for anything that
 * is not a number. <b>Every text that came from a VM goes through `forList` once</b>, and a command is never part of the model: a host without
 * `jq` carries its closed manager word, and the page and the panel look the command up in `INSTALL_JQ`.</p>
 *
 * <p>The groupings and the sort are NOT here: `remoteAccountsGroups.ts` derives them, in the page, from this one model.</p>
 */

const EMAIL_MAX = 254;
const NAME_MAX = 60;
const SENTENCE_MAX = 200;
const FIVE_HOURS = 300;
const WEEK = 10_080;

export type ToolName = 'claude-code' | 'codex' | 'agy';

/** A window as a cell: the percent LEFT or `null`, and the reset as an instant or `null`. */
export interface Cell {
  readonly left: number | null;
  readonly resetsAt: number | null;
}

/** A window named in its cell: Claude's single-model weekly windows, and a Codex window that is neither 5-hour nor weekly. */
export interface NamedCell extends Cell {
  readonly name: string;
}

export interface Account {
  /** The account as it is said: email and organization, or the sentence that stands for it. */
  readonly text: string;
  readonly plan: string | null;
  /** The email the text starts with, as it is drawn; `''` when the account is not known (the text is then a sentence). */
  readonly email: string;
  /** The closed class of this email's colour, `em-1` to `em-12`, the same for the same email in every tool and place; `null` for no email. Made by `marked`, never from a reply. */
  readonly tone: string | null;
}

/** One group of models of Antigravity's quota, with its two windows. */
export interface GroupCells {
  readonly name: string;
  readonly five: Cell;
  readonly week: Cell;
}

/** One tool's row at one place. */
export interface ToolRow {
  readonly place: string;
  readonly tool: ToolName;
  /** The version under the tool: its text, `not known`, or `null` for a tool that states none (Codex). */
  readonly version: string | null;
  readonly account: Account;
  /** Vendor and whole account text, or `null` when the account is not known (Claude Code only). */
  readonly accountKey: string | null;
  /** How many places of this window answered with this known account; `null` when it is one or not known. */
  readonly sharedAcross: number | null;
  readonly five: Cell;
  readonly week: Cell;
  /** Claude's single-model weekly windows. */
  readonly models: readonly NamedCell[];
  /** A Codex window of another length. */
  readonly others: readonly NamedCell[];
  /** Antigravity: one entry for each group of models whose quota was read, in a fixed order; `five` and `week` above are the first group's. Empty for every other row. */
  readonly groups: readonly GroupCells[];
  /** Why the two window cells are empty: spans both, with its own sentence. `null` when the numbers are shown. */
  readonly span: string | null;
  /** One muted line under the account when the program runs as root although a folder of its path is writable by another user; else `null`. The words are this module's, the path went through `forList`. */
  readonly warning: string | null;
  /** The tool was found and its account is the row's: `false` for a row that only says why it could not be read (signed out, a credential-shaped value). */
  readonly found: boolean;
  /** The instant of the read that this row comes from: the older read for a place whose last read failed. */
  readonly readAt: number;
}

export type HeadKind = 'read' | 'never' | 'not-allowed' | 'failed' | 'jq-missing' | 'wsl';

/** A place's heading: its kind, its instant and the whole sentence (the words of it are the model's, the time is the page's). */
export interface Head {
  readonly kind: HeadKind;
  /** The read's instant (`read`, `jq-missing`), the failure's (`failed`), else `null`. */
  readonly at: number | null;
  /** The sentence; `''` for `read`, whose words are the time only. */
  readonly said: string;
  /** `jq-missing`: the closed manager word. */
  readonly manager: ManagerWord | null;
}

/** One distro of the `wsl` block: its name and what is said of it (its users, or why it was not read). */
export interface WslDistroLine {
  readonly name: string;
  readonly said: string;
}

/** What the `wsl` block holds beyond a host's: the count, the login-session line (S13, always), a line for each distro, and the notes (S3, S11, S12). */
export interface WslPart {
  readonly heading: string;
  readonly count: string;
  readonly login: string;
  readonly distros: readonly WslDistroLine[];
  readonly notes: readonly string[];
}

export interface Block {
  /** The place's id, WHOLE (its alphabet is closed): the scope host as the terminal named it, the scope host `wsl`, or the key `wsl:<distro>/<user>` of a WSL user. What a message names and what groups. */
  readonly host: string;
  /** The place as it is drawn: the host cut at the sentence length through `forList`, or `<distro> · <user>`. Never a key and never posted. */
  readonly shown: string;
  /** How long this place's last call took, in ms; `null` when no call was timed (the hover of its age says it). */
  readonly tookMs: number | null;
  /** The `wsl` block's own part (E3.S3); `null` for every other block. */
  readonly wsl: WslPart | null;
  readonly head: Head;
  readonly rows: readonly ToolRow[];
  /** The instant of the older read whose rows these are, after a failure; else `null`. */
  readonly olderAt: number | null;
  /** A read place with no tool: one line. */
  readonly line: string | null;
  /** Why this place has no Claude account, as a sentence. */
  readonly noClaude: string;
  /** *Not this host* is on the heading. */
  readonly canRefuse: boolean;
  /** *Read this host again* is on the heading. */
  readonly canReadAgain: boolean;
}

export type RoundPart =
  | { readonly kind: 'idle' }
  | { readonly kind: 'running'; readonly host: string; readonly index: number; readonly total: number }
  | { readonly kind: 'ended'; readonly at: number; readonly read: number; readonly asked: number };

export interface Toolbar {
  readonly stopped: boolean;
  readonly round: RoundPart;
}

export type PermissionPart =
  | { readonly kind: 'none' | 'waiting'; readonly said: string }
  | { readonly kind: 'given'; readonly at: number | null; readonly utc: string };

export interface TableModel {
  readonly v: 1;
  readonly toolbar: Toolbar;
  readonly permission: PermissionPart;
  readonly blocks: readonly Block[];
  /** The one sentence when no `Creds:` terminal is open; else `null`. */
  readonly empty: string | null;
}

/** What the round is doing, as the window knows it. */
export type RoundNow =
  | { readonly kind: 'idle' }
  | { readonly kind: 'running'; readonly host: string; readonly index: number; readonly total: number }
  | { readonly kind: 'ended'; readonly endedMs: number; readonly read: number; readonly asked: number };

export interface TableInput {
  /** The scope hosts of the live `Creds:` terminals, in any order. */
  readonly hosts: readonly string[];
  readonly memory: Memory;
  readonly standings: readonly HostStanding[];
  readonly stopped: boolean;
  readonly permission: Permission;
  /** The refusals list or file cannot be read: every host's door says `damaged` (W11). */
  readonly damaged?: 'list' | 'file' | undefined;
  readonly round: RoundNow;
  /** The window runs on Windows (the `wsl` sentence). */
  readonly windows: boolean;
}

// ───────────────── the sentences the model owns ─────────────────

export const NO_TERMINAL_SAID = 'No host to read: no `Creds: <host> / <session>` terminal is open, and no saved session that can be read. A `Creds SSH: …` tab counts when its entry has exactly the name of a Host in your ssh configuration (no pattern, not `wsl`), a `coai local: WSL: …` tab in a Windows window; if you have not allowed the saved sessions yet, run CoAI: hosts read over ssh.';
export const WSL_ELSEWHERE_SAID = 'WSL is read from a Windows window only';
export const WSL_HEADING = 'wsl — this PC';
/** S13: under the heading of `wsl`, always. */
export const WSL_LOGIN_SAID = 'On a distro with systemd, WSL opens a login session for each user that is read. It runs that user’s profile — root’s as root — and stays until the distro stops.';
const NEVER_SAID = 'never read yet';
const REFUSED_SAID = 'not allowed: your answer for this host is “Not this host”';
const NO_PERMISSION_SAID = 'not read: there is no permission to read hosts';
const JQ_SAID = 'jq is missing on this host, so nothing can be read there.';
const NO_TOOL_SAID = 'no Claude Code, Codex or Antigravity found';
const NO_CLAUDE_SAID = 'no Claude Code found';
const NOT_SHOWN_SAID = 'not shown: a value in the answer looked like a credential';
const NOT_KNOWN = 'not known';
/** What the account cell of a row that only says why its tool could not be read holds: the reason stands once, in the cells of the windows. */
const NO_ACCOUNT = '—';
const ACCOUNT_NOT_KNOWN = 'account not known';
const AGY_ACCOUNT_SAID = 'account not read';
const NO_FIGURE_SAID = 'no figure was read for this tool';
const GROUP_NAMES: Readonly<Record<AgyGroup, string>> = { gemini: 'Gemini', 'third-party': 'Claude and GPT' };
export const PERMISSION_NONE_SAID = 'CoAI reads nothing yet. With your permission it logs in over ssh, with your own keys, to every host of an open “Creds: <host> / <session>” terminal or saved session every 10 minutes, and reads which of Claude Code, Codex and Antigravity are there, with their accounts and usage.';
export const PERMISSION_WAITING_SAID = HOSTS_SAID.waiting;

const CLAUDE_SIDE_SAID: Readonly<Record<string, string>> = {
  'signed-out': 'signed out',
  auth: 'the account command of Claude Code printed nothing this version understands',
  timeout: `the account command of Claude Code did not answer within ${ACCOUNTS_SECONDS.account} s`,
  'credential-shape': NOT_SHOWN_SAID,
};

const CODEX_FAILED_SAID: Readonly<Record<'none' | 'error' | 'timeout' | 'not-started', string>> = {
  none: 'Codex stated no rate limits',
  error: 'Codex did not answer (no app-server in this version, or it did not start)',
  timeout: `Codex did not answer within ${ACCOUNTS_SECONDS.codex} s`,
  'not-started': 'Codex\'s program was not found on the PATH the script uses, so it was not asked',
};

type Reading = Extract<AccountsRead, { kind: 'read' }>;
type Found = Extract<Reading['claude'], { state: 'found' }>;
type CodexFound = Extract<Reading['codex'], { state: 'found' }>;
type Figures = Pick<ToolRow, 'five' | 'week' | 'models'>;

// ───────────────── cells ─────────────────

const instantOf = (ms: number | null | undefined): number | null => (typeof ms === 'number' && Number.isFinite(ms) ? ms : null);

/** THE one place that makes a number "left": `percentLeft` answers `null` for anything that is not a finite number. */
const cellOf = (window: { readonly usedPercent: number | null; readonly resetsAtMs: number | null } | undefined): Cell =>
  ({ left: percentLeft(window?.usedPercent), resetsAt: instantOf(window?.resetsAtMs) });

const NO_CELL: Cell = { left: null, resetsAt: null };

const versionText = (version: string | null): string => forList(version ?? NOT_KNOWN, NAME_MAX);

const planOf = (plan: string | null): string | null => (plan === null ? null : forList(plan, NAME_MAX));

/** The three sentences that span the window cells when the usage call of the round did not come to figures (§ R2.8), and the one for a reply that names no account lines. */
const usageMissSaid = (miss: UsageMiss): string => (MISS_SAID[miss.why] as (one: UsageMiss) => string)(miss);

const MISS_SAID: Readonly<Record<UsageMiss['why'], (miss: never) => string>> = {
  'call-failed': (miss: Extract<UsageMiss, { why: 'call-failed' }>) => `Usage not read: the usage call failed — ${forList(miss.sentence, SENTENCE_MAX)}`,
  unreadable: (miss: Extract<UsageMiss, { why: 'unreadable' }>) => `Usage not read: the usage reply could not be read (${ACCOUNTS_UNREADABLE_SAID[miss.word]})`,
  'claude-unreadable': (miss: Extract<UsageMiss, { why: 'claude-unreadable' }>) => `Usage not read: the usage call could not read the Claude Code account (${CLAUDE_SIDE_SAID[miss.word] ?? 'jq is missing on this host'}); the account above is from the first read`,
  'account-changed': () => 'Usage not read: the account changed between the two reads',
  'no-account-lines': () => 'Usage not read: this reply names no account lines',
};

const BLOCKED_SAID = 'Usage not read: the usage command went wrong on this host, so CoAI stopped asking it';
const NOT_ASKED_SAID = 'Usage not read: it was not asked for in this round';
/** While the round is at this place: its first reading has landed and its usage call may be running, so "not asked" would not be true yet. */
export const USAGE_READING_NOW_SAID = 'Usage is being read now…';

/** What a place's memory says of its usage call: the miss, whether the host is blocked at a version, and whether the round is at this place now. */
interface UsageContext {
  readonly miss: UsageMiss | undefined;
  readonly blocked: boolean;
  readonly readingNow: boolean;
  /** The block of this place's Antigravity quota, with the reason: what a `skipped` reply says. */
  readonly agyBlock?: AgyBlock | undefined;
  /** The quota was not asked because the store of blocks was full and held no slot for this place. */
  readonly agyStoreFull?: boolean | undefined;
}

/** Why a reading with no usage figures has none, when the script did not say it failed. */
function usageNotReadSaid(context: UsageContext): string {
  if (context.miss !== undefined) {
    return usageMissSaid(context.miss);
  }
  if (context.blocked) {
    return BLOCKED_SAID;
  }

  return context.readingNow ? USAGE_READING_NOW_SAID : NOT_ASKED_SAID;
}

const usageFailedSaid = (found: Found, context: UsageContext): string => {
  const { usage } = found;
  if (usage.state !== 'failed') {
    return usageNotReadSaid(context);
  }
  const version = `Claude Code ${versionText(found.version)}`;
  const said: Readonly<Record<typeof usage.why, string>> = {
    format: `${version} printed no usage line this version understands`,
    'model-call': `the usage command of ${version} asked the model, so CoAI stopped asking this host`,
    timeout: `Claude Code did not answer within ${ACCOUNTS_SECONDS.usage} s`,
    error: `the usage command of ${version} ended with an error`,
  };

  return `Usage unavailable: ${said[usage.why]}`;
};

const usageContextOf = (memory: HostMemory, readingNow: boolean): UsageContext => ({ miss: memory.usageMiss, blocked: memory.usageBlockedAt !== undefined, readingNow, agyBlock: memory.agyBlock, agyStoreFull: memory.agyStoreFull === true });

/** The round is at this place now: at its ssh host, or, for a WSL place, at the scope host `wsl` whose turn reads it. */
const readingNowAt = (round: RoundNow, key: string): boolean => round.kind === 'running' && (round.host === key || (round.host === 'wsl' && isWslKey(key)));

type Shell = Omit<ToolRow, 'version' | 'account' | 'span'>;

const base = (place: string, tool: ToolName, readAt: number): Shell => ({
  place, tool, found: true, accountKey: null, sharedAcross: null, five: NO_CELL, week: NO_CELL, models: [], others: [], groups: [], warning: null, readAt,
});

/** The warning of a vendor program that runs as root from a path another user can write (the owner's decision of 2026-11-27: one login for the three root places). */
const warningOf = (unsafePath: string | null | undefined): string | null => {
  if (unsafePath === undefined) {
    return null;
  }
  const where = unsafePath === null ? 'a folder of its path' : forList(unsafePath, SENTENCE_MAX);

  return `runs as root although ${where} is writable by another user`;
};

/** The account of a row: the email (cut through `forList`) with what follows it in the text, or the sentence when no email is known. The `tone` is set later, by `marked`. */
const accountOf = (email: string, rest: string, plan: string | null, sentence: string): Account =>
  (email === '' ? { text: sentence, plan, email: '', tone: null } : { text: rest === '' ? email : `${email} · ${rest}`, plan, email, tone: null });

/** A row that only says why its tool could not be read. */
const sentenceRow = (shell: Shell, said: string): ToolRow => ({ ...shell, found: false, version: null, account: accountOf('', '', null, NO_ACCOUNT), span: said });

// ───────────────── Claude ─────────────────

/** The key of a KNOWN Claude account: the vendor and the whole account text. `null` when the account is not known. */
export const accountKeyOf = (found: Found): string | null => (found.email === '' ? null : JSON.stringify(['claude', 'account', plainValue(found.email, EMAIL_PLAIN_MAX), plainValue(found.org ?? '')]));

const claudeAccount = (found: Found): Account => accountOf(forList(found.email, EMAIL_MAX), forList(found.org ?? '', NAME_MAX), planOf(found.plan), ACCOUNT_NOT_KNOWN);

const claudeFoundRow = (shell: Shell, found: Found): ToolRow =>
  ({ ...shell, version: versionText(found.version), account: claudeAccount(found), accountKey: accountKeyOf(found), warning: warningOf(found.unsafePath), span: null });

/** `no-jq` is the heading's: the host says `jq` is missing, and this tool has no row of its own. */
function claudeSideRow(shell: Shell, claude: Exclude<Reading['claude'], { state: 'absent' | 'found' }>): ToolRow | undefined {
  if (claude.state === 'unsafe') {
    return sentenceRow(shell, unsafeSaid(claude.path));
  }
  const said = CLAUDE_SIDE_SAID[claude.state === 'signed-out' ? 'signed-out' : claude.why];

  return said === undefined ? undefined : { ...sentenceRow(shell, said), warning: warningOf(claude.unsafePath) };
}

function claudeRow(place: string, claude: Reading['claude'], readAt: number): ToolRow | undefined {
  if (claude.state === 'absent') {
    return undefined;
  }
  const shell = base(place, 'claude-code', readAt);

  return claude.state === 'found' ? claudeFoundRow(shell, claude) : claudeSideRow(shell, claude);
}

/** The figures of a Claude row from a reading that has them. */
function claudeFigures(found: Found): Figures | undefined {
  const { usage } = found;
  if (usage.state !== 'read') {
    return undefined;
  }
  const named = (name: '5h' | 'week'): Cell => cellOf(usage.windows.find((one) => one.name === name));

  return {
    five: named('5h'),
    week: named('week'),
    models: usage.windows.flatMap((one) => (typeof one.name === 'string' ? [] : [{ name: forList(one.name.model, NAME_MAX), ...cellOf(one) }])),
  };
}

interface Seen extends UsageContext {
  readonly host: string;
  readonly read: Reading;
  /** When the first call of the place was read: Codex's and agy's rows, and the heading. */
  readonly at: number;
  /** When Claude's part was read: the first call's time, or the usage call's when it joined the reading. */
  readonly claudeAt: number;
}

/** The figures of one known account: the newest reading, of any place, that HAS them; else the sentence why not. */
interface Shared {
  readonly places: readonly string[];
  readonly figures: Figures | undefined;
  readonly span: string;
}

interface Member extends UsageContext {
  readonly host: string;
  readonly found: Found;
  readonly at: number;
}

const newestFirst = (members: readonly Member[]): readonly Member[] => [...members].sort((one, other) => other.at - one.at);

function sharedAccount(members: readonly Member[]): Shared {
  const [withNumbers] = newestFirst(members.filter((one) => one.found.usage.state === 'read'));
  const [failed] = newestFirst(members.filter((one) => one.found.usage.state === 'failed'));
  const source = withNumbers ?? failed ?? members[0];

  return {
    places: [...new Set(members.map((one) => one.host))],
    figures: withNumbers === undefined ? undefined : claudeFigures(withNumbers.found),
    span: usageFailedSaid(source.found, source),
  };
}

function sharedOf(seen: readonly Seen[]): ReadonlyMap<string, Shared> {
  const members = seen.flatMap((one): readonly Member[] => (one.read.claude.state === 'found' ? [{ host: one.host, found: one.read.claude, at: one.claudeAt, miss: one.miss, blocked: one.blocked, readingNow: one.readingNow }] : []));
  const keys = new Set(members.flatMap((one) => accountKeyOf(one.found) ?? []));

  return new Map([...keys].map((key) => [key, sharedAccount(members.filter((one) => accountKeyOf(one.found) === key))]));
}

/** An account that is not known has only its own place's reading. */
const withOwn = (row: ToolRow, found: Found, context: UsageContext): ToolRow => {
  const figures = claudeFigures(found);

  return { ...row, ...figures, span: figures === undefined ? usageFailedSaid(found, context) : null };
};

function withShared(row: ToolRow, found: Found, shared: Shared | undefined, context: UsageContext): ToolRow {
  if (shared === undefined) {
    return withOwn(row, found, context);
  }

  return { ...row, ...shared.figures, span: shared.figures === undefined ? shared.span : null, sharedAcross: shared.places.length > 1 ? shared.places.length : null };
}

// ───────────────── Codex and Antigravity ─────────────────

/** A Codex window is placed by its LENGTH: 300 is the 5-hour cell, 10 080 the weekly one, another is named in its cell. */
function codexWindows(row: ToolRow, codex: CodexFound): ToolRow {
  const { usage } = codex;
  if (usage.state === 'failed') {
    return { ...row, span: CODEX_FAILED_SAID[usage.why] };
  }
  const others = usage.windows.filter((one) => one.minutes !== FIVE_HOURS && one.minutes !== WEEK).map((one) => ({ name: windowLabel({ minutes: one.minutes }), ...cellOf(one) }));

  return {
    ...row,
    five: cellOf(usage.windows.find((one) => one.minutes === FIVE_HOURS)),
    week: cellOf(usage.windows.find((one) => one.minutes === WEEK)),
    others,
  };
}

const codexFoundRow = (shell: Shell, codex: CodexFound): ToolRow =>
  codexWindows({ ...shell, version: codex.version === null ? null : versionText(codex.version), account: accountOf(forList(codex.email, EMAIL_MAX), '', planOf(codex.plan), ACCOUNT_NOT_KNOWN), warning: warningOf(codex.unsafePath), span: null }, codex);

/** A Codex that is not absent: its row, or nothing for `no-jq`, which is the heading's. */
function codexSideRow(shell: Shell, codex: Exclude<Reading['codex'], { state: 'absent' }>): ToolRow | undefined {
  if (codex.state === 'found') {
    return codexFoundRow(shell, codex);
  }
  if (codex.state === 'unsafe') {
    return sentenceRow(shell, unsafeSaid(codex.path));
  }

  return codex.why === 'credential-shape' ? { ...sentenceRow(shell, NOT_SHOWN_SAID), warning: warningOf(codex.unsafePath) } : undefined;
}

const codexRow = (place: string, codex: Reading['codex'], readAt: number): ToolRow | undefined =>
  (codex.state === 'absent' ? undefined : codexSideRow(base(place, 'codex', readAt), codex));

// ───────────────── Antigravity ─────────────────

type AgyFound = Extract<Reading['agy'], { state: 'found' }>;

/** A cell of agy's quota: the percent LEFT as it states it (a missing number is `null`), and the reset instant, `null` for a window that has not started. */
const agyCell = (window: { readonly leftPercent: number | null; readonly resetsAtMs: number | null } | undefined): Cell =>
  ({ left: window === undefined ? null : instantOf(window.leftPercent), resetsAt: window === undefined ? null : instantOf(window.resetsAtMs) });

/** The sentences of a quota that is not figures, by reason: every one of them stops the round from asking this place at this version of agy. */
const AGY_WHY_SAID: Readonly<Record<AgyWhy, (version: string) => string>> = {
  'model-call': (version) => `Quota not read: the quota command of ${version} asked the model, ${STOPPED}`,
  format: (version) => `Quota not read: ${version} printed no quota this version understands, ${STOPPED}`,
  timeout: (version) => `Quota not read: ${version} did not answer within ${ACCOUNTS_SECONDS.agyQuota} s, ${STOPPED} (Refresh now asks again)`,
  error: (version) => `Quota not read: the quota command of ${version} ended with an error, ${STOPPED} (Refresh now asks again)`,
};
const STOPPED = 'so CoAI stopped asking this host';
const STORE_FULL_SAID = `Quota not asked: CoAI already stopped asking ${AGY_BLOCKS_MAX} hosts, the most it keeps, so it does not ask this one until one of them is free`;

/** The reason a row without figures gives: a failed reply's own, a skipped reply's from its block (the safe one when the memory holds none), or `no-jq`. */
const agyReasonOf = (usage: AgyFound['usage'], block: AgyBlock | undefined): AgyWhy | 'no-jq' => (usage.state === 'failed' ? usage.why as AgyWhy | 'no-jq' : (block?.why ?? 'model-call'));

/** The quota was skipped, the place has no block, and the store had no room for one. */
const notAskedForRoom = (usage: AgyFound['usage'], block: AgyBlock | undefined, storeFull: boolean): boolean => usage.state === 'skipped' && block === undefined && storeFull;

/** The sentence of a quota that is not figures. A timeout and an error end with *Refresh now*, which asks again; the others do not. */
function agyMissSaid(agy: AgyFound, block: AgyBlock | undefined, storeFull: boolean): string {
  if (notAskedForRoom(agy.usage, block, storeFull)) {
    return STORE_FULL_SAID;
  }
  const why = agyReasonOf(agy.usage, block);

  return why === 'no-jq' ? 'Quota not read: jq is missing on this host' : AGY_WHY_SAID[why](`Antigravity ${versionText(agy.version)}`);
}

/** The groups of a quota that was read, in the fixed order of the closed words: one entry for each group that has a window. */
function agyGroups(windows: readonly { readonly group: AgyGroup; readonly window: '5h' | 'weekly'; readonly leftPercent: number | null; readonly resetsAtMs: number | null }[]): readonly GroupCells[] {
  return (Object.keys(GROUP_NAMES) as AgyGroup[]).flatMap((group) => {
    const of = (window: '5h' | 'weekly') => windows.find((one) => one.group === group && one.window === window);

    return of('5h') === undefined && of('weekly') === undefined ? [] : [{ name: GROUP_NAMES[group], five: agyCell(of('5h')), week: agyCell(of('weekly')) }];
  });
}

function agyFoundRow(shell: Shell, agy: AgyFound, block: AgyBlock | undefined, storeFull: boolean): ToolRow {
  const row = { ...shell, version: versionText(agy.version), account: accountOf(forList(agy.email, EMAIL_MAX), '', null, AGY_ACCOUNT_SAID), warning: warningOf(agy.unsafePath) };
  const groups = agy.usage.state === 'read' ? agyGroups(agy.usage.windows) : [];
  const [first] = groups;

  return first === undefined ? { ...row, span: agyMissSaid(agy, block, storeFull) } : { ...row, five: first.five, week: first.week, groups, span: null };
}

function agyRow(place: string, agy: Reading['agy'], readAt: number, block: AgyBlock | undefined, storeFull: boolean): ToolRow | undefined {
  if (agy.state === 'absent') {
    return undefined;
  }
  const shell = base(place, 'agy', readAt);
  if (agy.state === 'unsafe') {
    return sentenceRow(shell, unsafeSaid(agy.path));
  }

  return agy.state === 'unreadable' ? { ...sentenceRow(shell, NOT_SHOWN_SAID), warning: warningOf(agy.unsafePath) } : agyFoundRow(shell, agy, block, storeFull);
}

// ───────────────── a place ─────────────────

const bare = (cell: Cell): boolean => cell.left === null && cell.resetsAt === null;

const noFigure = (row: ToolRow): boolean => bare(row.five) && bare(row.week) && row.models.length === 0 && row.others.length === 0;

/** A row whose cells are empty always says why: a tool row with no figure and no reason does not leave this module. */
const reasoned = (row: ToolRow): ToolRow => (noFigure(row) && row.span === null ? { ...row, span: NO_FIGURE_SAID } : row);

function rowsOf(shown: string, seen: Seen, shared: ReadonlyMap<string, Shared>): readonly ToolRow[] {
  const { read, at } = seen;
  const claude = claudeRow(shown, read.claude, seen.claudeAt);
  const withFigures = claude === undefined || read.claude.state !== 'found' ? claude : withShared(claude, read.claude, shared.get(claude.accountKey ?? ''), seen);

  return [withFigures, codexRow(shown, read.codex, at), agyRow(shown, read.agy, at, seen.agyBlock, seen.agyStoreFull === true)].flatMap((one) => (one === undefined ? [] : [reasoned(one)]));
}

/** Claude's own sentence when it could not be read as an account. */
function claudeSaid(rows: readonly ToolRow[]): string | undefined {
  const claude = rows.find((one) => one.tool === 'claude-code');

  return claude !== undefined && !claude.found ? (claude.span ?? claude.account.text) : undefined;
}

/** The sentence why a place has no Claude account: Claude's own row, else its heading's when it was not read, else that there is none. */
const noClaudeOf = (head: Head, rows: readonly ToolRow[], olderAt: number | null): string =>
  claudeSaid(rows) ?? (head.kind === 'read' || olderAt !== null ? NO_CLAUDE_SAID : head.said);

const headOf = (kind: HeadKind, at: number | null, said: string, manager: ManagerWord | null = null): Head => ({ kind, at, said, manager });

const damagedSaid = (damaged: TableInput['damaged']): string | undefined =>
  (damaged === undefined ? undefined : damaged === 'file' ? HOSTS_SAID.rowDamagedFile : HOSTS_SAID.rowDamagedList);

const permissionSaid = (permission: Permission): string | undefined =>
  (permission === 'waiting' ? HOSTS_SAID.rowWaiting : permission === 'none' ? NO_PERMISSION_SAID : undefined);

/** Why a place is not read at all, by the door's own order: a refusal, damage, an unsaved change, no permission. `undefined`: it is read. */
function notReadSaid(input: TableInput, standing: HostStanding | undefined): string | undefined {
  if (standing?.answer === 'no') {
    return REFUSED_SAID;
  }

  return damagedSaid(input.damaged) ?? permissionSaid(input.permission);
}

const failureSaid = (failure: NonNullable<HostMemory['failure']>): string => {
  const sentence = forList(failure.sentence, SENTENCE_MAX);

  return sentence === '' ? 'the last read failed' : `the last read failed: ${sentence}`;
};

const unreadableHead = (host: string, unreadable: NonNullable<HostMemory['unreadable']>): Head =>
  headOf('failed', unreadable.atMs, `The AI accounts on “${forList(host, SENTENCE_MAX)}” could not be read: ${unreadableClause(unreadable)}.`);

function readHead(reading: NonNullable<HostMemory['reading']>): Head {
  const word = reading.read.jqMissing;

  return word === undefined ? headOf('read', reading.atMs, '') : headOf('jq-missing', reading.atMs, word === 'none' ? NO_MANAGER_SAID : JQ_SAID, word);
}

/** A place's heading from its memory. */
function memoryHead(host: string, memory: HostMemory): Head {
  if (memory.unreadable !== undefined) {
    return unreadableHead(host, memory.unreadable);
  }
  if (memory.failure !== undefined) {
    return headOf('failed', memory.failure.atMs, failureSaid(memory.failure));
  }

  return memory.reading === undefined ? headOf('never', null, NEVER_SAID) : readHead(memory.reading);
}

const noTime = (memory: HostMemory | undefined): number | null => instantOf(memory?.tookMs);

const distroLine = (fact: WslFacts['distros'][number]): WslDistroLine =>
  ({ name: forList(fact.distro, NAME_MAX), said: fact.state === 'read' ? `${fact.users} ${fact.users === 1 ? 'user' : 'users'}` : forList(fact.said, SENTENCE_MAX) });

const distrosSaid = (n: number): string => (n === 0 ? 'no distros' : `${n} ${n === 1 ? 'distro' : 'distros'}`);

/** The count of the heading: nothing known, a list that failed, or the distros of the list. */
const countOf = (facts: WslFacts | undefined): string => (facts === undefined ? 'not read yet' : facts.failed === '' ? distrosSaid(facts.distros.length + facts.moreDistros) : 'not read');

/** The notes under the distros, in this order: the failure (S3), the distros past the cap (S11), the users past a cap (S11), the lines not understood (S12). */
function notesOf(facts: WslFacts): readonly string[] {
  const lines: readonly (readonly [boolean, string])[] = [
    [facts.failed !== '', forList(facts.failed, SENTENCE_MAX)],
    [facts.moreDistros > 0, `and ${facts.moreDistros} more distros are not read (the limit is 16)`],
    [facts.moreUsers > 0, `and ${facts.moreUsers} more users are not read (the limit is 16 for a distro, 32 in all)`],
    [facts.ignored > 0, `${facts.ignored} lines of the list were not understood and are not read.`],
  ];

  return lines.flatMap(([on, text]) => (on ? [text] : []));
}

function wslPart(facts: WslFacts | undefined): WslPart {
  return { heading: WSL_HEADING, count: countOf(facts), login: WSL_LOGIN_SAID, distros: (facts?.distros ?? []).map(distroLine), notes: facts === undefined ? [] : notesOf(facts) };
}

/** What the scope host `wsl` says of itself: not Windows (S1), a closed door, a failed list (S3 or S2), or nothing when it was read. */
const failedOf = (facts: WslFacts | undefined): string => forList(facts?.failed ?? '', SENTENCE_MAX);

function wslSaid(input: TableInput, facts: WslFacts | undefined, closed: string | undefined): string {
  return input.windows ? (closed ?? failedOf(facts)) : WSL_ELSEWHERE_SAID;
}

/** The sentence of the scope host's `none` line in *Claude account*: what it said, or its heading and its count. */
const noClaudeOfWsl = (said: string, facts: WslFacts | undefined): string => (said === '' ? `${WSL_HEADING} · ${countOf(facts)}` : said);

function wslBlock(input: TableInput, closed: string | undefined): Block {
  const facts = input.memory.get('wsl')?.wsl;
  const said = wslSaid(input, facts, closed);
  const part = input.windows && closed === undefined ? wslPart(facts) : null;

  return {
    host: 'wsl', shown: 'wsl', tookMs: null, wsl: part, head: headOf('wsl', null, said), rows: [], olderAt: null, line: null, noClaude: noClaudeOfWsl(said, facts),
    canRefuse: false, canReadAgain: false,
  };
}

function closedBlock(host: string, shown: string, refused: boolean, said: string): Block {
  return {
    host, shown, tookMs: null, wsl: null, head: headOf('not-allowed', null, said), rows: [], olderAt: null, line: null, noClaude: said, canRefuse: !refused, canReadAgain: refused,
  };
}

/** When Claude's part of a reading was read: the usage call's time when one joined it, else the first read's. */
const claudeAtOf = (reading: { readonly atMs: number; readonly claudeAtMs?: number | undefined }): number => reading.claudeAtMs ?? reading.atMs;

/** The instant of the older read whose rows a failed place keeps. */
const olderAtOf = (head: Head, reading: HostMemory['reading']): number | null => (head.kind === 'failed' && reading !== undefined ? reading.atMs : null);

/** A place's id and its name on screen. */
interface Ident {
  readonly host: string;
  readonly shown: string;
}

/** The name a tool row carries: a host's whole name, or a WSL user's `<distro> · <user>`. */
const placeNameOf = (id: Ident): string => (isWslKey(id.host) ? id.shown : id.host);

/** A read place with no tool has one line — but a root place has none: root is a place of nearly every distro, and a line for each would be noise (E3.S3). */
const lineOf = (head: Head, rows: readonly ToolRow[], root: boolean): string | null => (head.kind === 'read' && rows.length === 0 && !root ? NO_TOOL_SAID : null);

function readBlock(id: Ident, memory: HostMemory, head: Head, shared: ReadonlyMap<string, Shared>, root: boolean, readingNow: boolean): Block {
  const { reading } = memory;
  const rows = reading === undefined ? [] : rowsOf(placeNameOf(id), { host: id.host, read: reading.read, at: reading.atMs, claudeAt: claudeAtOf(reading), ...usageContextOf(memory, readingNow) }, shared);
  const olderAt = olderAtOf(head, reading);

  return {
    host: id.host, shown: id.shown, tookMs: noTime(memory), wsl: null, head, rows, olderAt, line: lineOf(head, rows, root), noClaude: noClaudeOf(head, rows, olderAt),
    canRefuse: !isWslKey(id.host), canReadAgain: false,
  };
}

function readBlockFor(input: TableInput, id: Ident, shared: ReadonlyMap<string, Shared>): Block {
  const memory = input.memory.get(id.host) ?? {};
  const root = splitWslKey(id.host)?.user === 'root';

  return readBlock(id, memory, memoryHead(placeNameOf(id), memory), shared, root, readingNowAt(input.round, id.host));
}

/** Why the scope host `host` is not read at all, or nothing when it is. */
const closedSaidOf = (input: TableInput, host: string): string | undefined => notReadSaid(input, input.standings.find((one) => one.host === host));

function blockFor(input: TableInput, host: string, shared: ReadonlyMap<string, Shared>): Block {
  if (host === 'wsl') {
    return wslBlock(input, closedSaidOf(input, 'wsl'));
  }
  const shown = forList(host, SENTENCE_MAX);
  const standing = input.standings.find((one) => one.host === host);
  const closed = notReadSaid(input, standing);

  return closed === undefined ? readBlockFor(input, { host, shown }, shared) : closedBlock(host, shown, standing?.answer === 'no', closed);
}

/** The key's name on screen: `<distro> · <user>`. */
const wslLabel = (key: string): string => {
  const place = splitWslKey(key);

  return place === undefined ? key : forList(`${place.distro} · ${place.user}`, SENTENCE_MAX);
};

/** The keys of the WSL places the model shows: a Windows window with the scope host `wsl` open and not closed; each is a place of the memory. */
function wslKeys(input: TableInput, hosts: readonly string[]): readonly string[] {
  const on = input.windows && hosts.includes('wsl') && closedSaidOf(input, 'wsl') === undefined;

  return on ? [...input.memory.keys()].filter(isWslKey).sort(byCodeUnit) : [];
}

const roundPart = (round: RoundNow): RoundPart =>
  (round.kind === 'running'
    ? { kind: 'running', host: forList(round.host, SENTENCE_MAX), index: round.index, total: round.total }
    : round.kind === 'ended' ? { kind: 'ended', at: round.endedMs, read: round.read, asked: round.asked } : { kind: 'idle' });

const PERMISSION_OF = (permission: Permission): PermissionPart => {
  if (typeof permission === 'object') {
    return { kind: 'given', at: instantOf(Date.parse(permission.given)), utc: forList(permission.given, SENTENCE_MAX) };
  }

  return permission === 'none' ? { kind: 'none', said: PERMISSION_NONE_SAID } : { kind: 'waiting', said: PERMISSION_WAITING_SAID };
};

const seenOf = (input: TableInput, keys: readonly string[]): readonly Seen[] =>
  keys.flatMap((key) => {
    const reading = input.memory.get(key)?.reading;

    return reading === undefined ? [] : [{ host: key, read: reading.read, at: reading.atMs, claudeAt: claudeAtOf(reading), ...usageContextOf(input.memory.get(key) ?? {}, readingNowAt(input.round, key)) }];
  });

// ───────────────── the colour of an email ─────────────────


/**
 * Every email of the model gets ONE class, over the sorted and de-duplicated list of the emails of ALL rows (`emailSlots`, with no slot held back for a vendor: the same email is the same colour in every
 * tool and place, and up to twelve emails are twelve colours). The class is the extension's own closed name; no text of a reply is ever a class.
 */
export function marked(blocks: readonly Block[]): readonly Block[] {
  const slot = emailSlots(blocks.flatMap((block) => block.rows.map((row) => row.account.email)));
  const classOf = (email: string): string | null => {
    const at = slot(email);

    return at === undefined || at >= EMAIL_COLOURS.length ? null : `em-${at + 1}`;
  };
  const mark = (row: ToolRow): ToolRow => (row.account.email === '' ? row : { ...row, account: { ...row.account, tone: classOf(row.account.email) } });

  return blocks.map((block) => ({ ...block, rows: block.rows.map(mark) }));
}

/** The model, from what the window holds. Deterministic: the same input gives the same model. */
export function tableModel(input: TableInput): TableModel {
  const hosts = [...new Set(input.hosts)].sort(byCodeUnit);
  const keys = wslKeys(input, hosts);
  const shared = sharedOf(seenOf(input, [...hosts, ...keys]));
  const placeBlock = (key: string): Block => readBlockFor(input, { host: key, shown: wslLabel(key) }, shared);

  return {
    v: 1,
    toolbar: { stopped: input.stopped, round: roundPart(input.round) },
    permission: PERMISSION_OF(input.permission),
    blocks: marked(hosts.flatMap((host) => [blockFor(input, host, shared), ...(host === 'wsl' ? keys.map(placeBlock) : [])])),
    empty: hosts.length === 0 ? NO_TERMINAL_SAID : null,
  };
}

/** One scope host's part of the model, or `undefined` for a host the model does not hold. */
export const blockOf = (model: TableModel, scopeHost: string): Block | undefined => model.blocks.find((one) => one.host === scopeHost);

/** The blocks of `next` that differ from `prev` (or are new): what a landed place may have changed, the shared figures of other places included. */
export function changedBlocks(prev: TableModel | undefined, next: TableModel): readonly Block[] {
  return next.blocks.filter((block) => {
    const before = prev === undefined ? undefined : blockOf(prev, block.host);

    return before === undefined || JSON.stringify(before) !== JSON.stringify(block);
  });
}
