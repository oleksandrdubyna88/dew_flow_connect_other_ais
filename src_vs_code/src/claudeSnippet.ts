import { DEFAULT_CONVENTIONS_SOURCE } from './conventionsDefault';
import { GATE_RULE } from './generated/gateRule';

/**
 * The coai snippet: the short block a person pastes into a repository's `AGENTS.md` (Claude Code reads it through a
 * `@AGENTS.md` line in `CLAUDE.md`; Codex reads `AGENTS.md` itself), telling the AI working there that its work passes
 * the gates, where the shared conventions are, what is always asked of the person and what to report.
 *
 * <p><b>One block since v21.</b> Until v20 the clipboard carried six "halves" (gate, document, feature, caller,
 * consultant, question; 47 KB) — most of it repeated what the server's instructions and the tool descriptions say, or
 * described tools and holds v2 removed. What a tool description cannot say is what is left. A paste that still carries a
 * retired half's marker is `older`, so the person is told to replace the whole old block.</p>
 *
 * <p><b>It carries a version, and the panel reads it back out of whatever it was pasted into.</b> The source moves, the
 * copy does not, and the copy is the one being obeyed. A number rather than a hash, because the useful sentence is
 * "OLDER than the current one": a stale paste and one from a newer build want opposite advice.</p>
 *
 * <p><b>It names the conventions source and nothing of this machine.</b> `{{source}}` is filled in at copy time from
 * the Conventions git URL setting: the default public URL without a question, any other URL only after the person
 * agrees to commit it, and a local folder or `off` never — a machine path does not enter a repository.</p>
 *
 * <p>Pure, so its claims are tests; the VS Code half (reading the files, the clipboard, the edit) is
 * `snippetInWorkspace.ts`.</p>
 */

/**
 * The revision of the pasted text, written in its opening marker. Raise it whenever the template changes, together with
 * {@link SNIPPET_BODY_SHA} and the command title in `package.json` ("Copy the coai snippet (vN)").
 */
export const SNIPPET_VERSION = 25;

/**
 * The version the menu and the messages name. One number since v21: there is one block, so the artefact and its marker
 * are the same thing (they were two numbers while the clipboard carried six halves).
 */
export const ARTEFACT_VERSION = SNIPPET_VERSION;

/**
 * The template's hash (first 16 hex of SHA-256 over the generated text, `{{source}}` unfilled), so a change to the text
 * without a new version is visible in review. Taken over the TEMPLATE: the fill-in never makes a paste look changed.
 */
export const SNIPPET_BODY_SHA = '2ec271d27812386a';

/**
 * Where a repository may keep the block, in the order a reader should believe them. `AGENTS.md` is its home; every
 * location that holds a block is judged (see {@link snippetStatusOf}), so a second copy — a `GEMINI.md`, an old
 * `CLAUDE.md` paste — can never sit stale behind a current one.
 */
export const SNIPPET_LOCATIONS: readonly string[] = [
  'CLAUDE.md',
  'AGENTS.md',
  'GEMINI.md',
  '.github/copilot-instructions.md',
  '.agents/PROJECT.md',
  '.agents/rules/common/review-gate.md',
  '.agents/rules/common/coai-review-gate.md',
  '.claude/rules/common/review-gate.md',
  '.claude/rules/common/coai-review-gate.md',
];

/** The heading a copy is recognised by, wherever it sits — word for word in every version. */
export const SNIPPET_MARKER = 'Multi-model review gate (ConnectOtherAIs)';

/** The closing marker (new in v21): what makes the in-place update possible — it replaces exactly up to here. */
export const SNIPPET_END_MARKER = '<!-- /coai-snippet -->';

/** The conventions source every install starts with (the owner's answer of 2026-12-29). */
export { DEFAULT_CONVENTIONS_SOURCE };

/**
 * The five half ids v21 retired. A paste carrying any of them is `older` — never `ahead`, which an unknown id would
 * otherwise read as, telling the person to keep the old text.
 */
export const RETIRED_HALVES: readonly string[] = ['coai-document', 'coai-caller', 'coai-consultant', 'coai-feature', 'coai-question'];

/** The block's own id, in its opening marker. */
const SNIPPET_ID = 'coai-snippet';

/** Every `coai-…` marker, whatever its id: what tells a retired half and a newer build's half from ours. */
const ANY_HALF_MARKER = /<!-- (coai-[a-z-]+) v(\d+) -->/g;

/** The opening marker of the block itself. */
const START_MARKER = /<!-- coai-snippet v(\d+) -->/g;

/** The URL a filled-in block names, read back out of its own sentence. */
const NAMED_SOURCE = /coai's\s+local\s+copy\s+of\s+(\S+?);\s+works\s+offline\)/;

/** The two template phrases a fill-in changes; `prepare-gate.mjs` refuses a template that lacks either. */
const WITH_SOURCE = "coai's local copy of {{source}}; works offline)";
const WITHOUT_COAI = 'Without coai, read {{source}}.';

/**
 * What the Conventions git URL setting means for the snippet: a URL that may be written into a repository, or none —
 * `off`, a local folder, or a value that is not a shareable URL (it carries a password, a token, a query …).
 */
export type ConventionsFill =
  | { readonly kind: 'url'; readonly url: string; readonly isDefault: boolean }
  | { readonly kind: 'none'; readonly why: 'off' | 'local' | 'unshareable' };

/** The fill for the setting as saved; empty is the default source. */
export function conventionsFill(setting: string): ConventionsFill {
  const value = setting.trim();

  return value.length === 0 ? { kind: 'url', url: DEFAULT_CONVENTIONS_SOURCE, isDefault: true } : notAUrl(value) ?? urlFill(value);
}

/** `off` or a local folder — what fills in no URL by the person's own choice. */
function notAUrl(value: string): ConventionsFill | undefined {
  if (value.toLowerCase() === 'off') {
    return { kind: 'none', why: 'off' };
  }

  return isLocalPath(value) ? { kind: 'none', why: 'local' } : undefined;
}

/** A URL, when it is one that may be shared. */
function urlFill(value: string): ConventionsFill {
  return isShareableUrl(value)
    ? { kind: 'url', url: value, isDefault: sameSource(value, DEFAULT_CONVENTIONS_SOURCE) }
    : { kind: 'none', why: 'unshareable' };
}

function isLocalPath(value: string): boolean {
  return value.startsWith('/') || value.startsWith('~') || value.startsWith('\\\\') || /^[A-Za-z]:[\\/]/.test(value);
}

/**
 * The URL forms the server accepts and that carry no secret: `https://host/path` with no userinfo, `ssh://[user@]host/path`
 * and `user@host:path` whose user is a bare name — never a password part, a query or a fragment.
 */
function isShareableUrl(value: string): boolean {
  if (/\s/.test(value)) {
    return false;
  }
  if (/^(https|ssh):\/\//i.test(value)) {
    return parsedShareable(value);
  }

  return /^[A-Za-z0-9._-]+@[A-Za-z0-9.-]+:[^?#:@]+$/.test(value);
}

function parsedShareable(value: string): boolean {
  const url = parsed(value);

  return url !== undefined && carriesNoSecret(url) && !/[?#]/.test(value);
}

function parsed(value: string): URL | undefined {
  try {
    return new URL(value);
  } catch {
    return undefined;
  }
}

/** A host, and no password, query or fragment — nor any user name in an https URL (that is where a token goes). */
function carriesNoSecret(url: URL): boolean {
  const secretParts = url.password + url.search + url.hash + (url.protocol === 'https:' ? url.username : '');

  return url.hostname.length > 0 && secretParts.length === 0;
}

/** Two spellings of one repository: a trailing slash and `.git` do not make another source. */
function sameSource(a: string, b: string): boolean {
  const plain = (url: string): string => url.trim().replace(/\/+$/, '').replace(/\.git$/, '').replace(/\/+$/, '');

  return plain(a) === plain(b);
}

/**
 * The snippet as it goes on the clipboard: the template with `url` filled in, or — with none — the sentence that the
 * conventions come only through coai. Split and joined rather than `replace`d, so a `$` in a URL is text.
 */
export function renderSnippet(url: string | undefined): string {
  if (url !== undefined) {
    return GATE_RULE.split('{{source}}').join(url);
  }

  return GATE_RULE
    .split(WITH_SOURCE).join("coai's local copy; works offline)")
    .split(WITHOUT_COAI).join('Without coai they are not available.');
}

/** One block in a file: from its opening marker to just after its closing marker, or to the next block when it has none. */
interface Block {
  readonly start: number;
  readonly end: number;
  readonly version: number;
  readonly closed: boolean;
  readonly text: string;
}

/** Every block in a text, in order. */
function blocksIn(text: string): readonly Block[] {
  const starts = [...text.matchAll(START_MARKER)];

  return starts.map((match, i) => blockAt(text, match.index, starts[i + 1]?.index ?? text.length, Number.parseInt(match[1], 10)));
}

/** The block opening at `start`: closed when its closing marker comes before the next block opens. */
function blockAt(text: string, start: number, next: number, version: number): Block {
  const close = text.indexOf(SNIPPET_END_MARKER, start);
  const closed = close >= 0 && close < next;
  const end = closed ? close + SNIPPET_END_MARKER.length : next;

  return { start, end, version, closed, text: text.slice(start, end) };
}

/** Every `coai-…` marker in a text, with its version. */
function markersIn(text: string): readonly { readonly id: string; readonly version: number }[] {
  return [...text.matchAll(ANY_HALF_MARKER)].map((match) => ({ id: match[1], version: Number.parseInt(match[2], 10) }));
}

/** A marker only a newer build could have written: our id at a higher number, or an id this build has never heard of. */
function isNewer(marker: { readonly id: string; readonly version: number }): boolean {
  return marker.id === SNIPPET_ID ? marker.version > SNIPPET_VERSION : !RETIRED_HALVES.includes(marker.id);
}

/** A marker this build replaces: our id at a lower number, or a retired half. */
function isBehind(marker: { readonly id: string; readonly version: number }): boolean {
  return marker.id === SNIPPET_ID ? marker.version < SNIPPET_VERSION : RETIRED_HALVES.includes(marker.id);
}

/** What one file's copy is, or nothing when the file holds none. Newer first: pasting over a newer build's text deletes rules this build has never heard of. */
function verdictOf(text: string): Verdict | undefined {
  return text.includes(SNIPPET_MARKER) ? verdictOfMarkers(markersIn(text)) : undefined;
}

type Verdict = 'current' | 'older' | 'ahead';

function verdictOfMarkers(markers: readonly { readonly id: string; readonly version: number }[]): Verdict {
  if (markers.some(isNewer)) {
    return 'ahead';
  }

  // A heading with no marker of ours is a paste from before versioning: older, like a lower number.
  return markers.some((marker) => marker.id === SNIPPET_ID) && !markers.some(isBehind) ? 'current' : 'older';
}

/**
 * Whether a current block names another source than the copy would fill in now. A block with no URL matches any
 * non-default source (a declined private URL must not keep raising this); a setting that fills in no URL — `off`, a
 * local folder — proposes nothing, so it flags nothing.
 */
function sourceDiffers(block: Block, fill: ConventionsFill): boolean {
  if (fill.kind !== 'url') {
    return false;
  }
  const named = NAMED_SOURCE.exec(block.text)?.[1];

  return named === undefined ? fill.isDefault : !sameSource(named, fill.url);
}

/** A block the update action may replace: both markers, nothing newer inside, and behind — or current with another source. */
function replaceable(block: Block, fill: ConventionsFill): boolean {
  if (!block.closed || markersIn(block.text).some(isNewer)) {
    return false;
  }

  return block.version < SNIPPET_VERSION || sourceDiffers(block, fill);
}

/** One instruction file as read: its repository-relative name and its text ('' when absent). */
export interface SnippetFile {
  readonly name: string;
  readonly text: string;
}

/** What else the panel says beside the kind: the files the update can fix, a changed source, a missing import. */
export interface SnippetNotes {
  /** Files with at least one block the update action replaces in place. */
  readonly updatable: readonly string[];
  /** Files whose current block names another conventions source than the setting would fill in. */
  readonly sourceChanged: readonly string[];
  /** The block is in AGENTS.md and CLAUDE.md neither imports it (`@AGENTS.md`) nor holds a block. */
  readonly claudeNeedsImport: boolean;
}

/**
 * What a workspace's pasted copies are, relative to what this build hands out — the WORST over every file that holds a
 * block (`older` over `ahead` over `current`), each file that is behind or ahead named.
 */
export type SnippetStatus =
  | { readonly kind: 'current'; readonly current: number; readonly notes?: SnippetNotes }
  | { readonly kind: 'older'; readonly behind: readonly string[]; readonly current: number; readonly notes?: SnippetNotes }
  | { readonly kind: 'ahead'; readonly newer: readonly string[]; readonly current: number; readonly notes?: SnippetNotes }
  | { readonly kind: 'absent'; readonly current: number };

const IMPORTS_AGENTS = /^[ \t]*@AGENTS\.md[ \t]*$/m;

/** The status over every location that holds a block, for the setting as saved. */
export function snippetStatusOf(files: readonly SnippetFile[], fill: ConventionsFill = conventionsFill('')): SnippetStatus {
  const judged = files.flatMap(withVerdict);

  return judged.length === 0 ? { kind: 'absent', current: ARTEFACT_VERSION } : statusOf(judged, notesOf(judged, files, fill));
}

/** A file that holds a block, with what it is. */
interface JudgedFile extends SnippetFile {
  readonly verdict: Verdict;
}

function withVerdict(file: SnippetFile): JudgedFile[] {
  const verdict = verdictOf(file.text);

  return verdict === undefined ? [] : [{ ...file, verdict }];
}

/** The worst over the files: older over ahead over current. */
function statusOf(judged: readonly JudgedFile[], notes: SnippetNotes): SnippetStatus {
  const current = ARTEFACT_VERSION;
  const behind = namesWith(judged, 'older');
  if (behind.length > 0) {
    return { kind: 'older', behind, current, notes };
  }
  const newer = namesWith(judged, 'ahead');

  return newer.length > 0 ? { kind: 'ahead', newer, current, notes } : { kind: 'current', current, notes };
}

function namesWith(judged: readonly JudgedFile[], verdict: Verdict): readonly string[] {
  return judged.filter((file) => file.verdict === verdict).map((file) => file.name);
}

function notesOf(judged: readonly JudgedFile[], files: readonly SnippetFile[], fill: ConventionsFill): SnippetNotes {
  return {
    updatable: judged.filter((file) => blocksIn(file.text).some((block) => replaceable(block, fill))).map((file) => file.name),
    sourceChanged: judged.filter((file) => file.verdict === 'current' && namesOtherSource(file.text, fill)).map((file) => file.name),
    claudeNeedsImport: needsImport(judged, claudeText(files)),
  };
}

function namesOtherSource(text: string, fill: ConventionsFill): boolean {
  return blocksIn(text).some((block) => block.closed && sourceDiffers(block, fill));
}

function claudeText(files: readonly SnippetFile[]): string {
  return files.find((file) => file.name === 'CLAUDE.md')?.text ?? '';
}

/** The block is in AGENTS.md, and CLAUDE.md neither imports it nor holds a block of its own. */
function needsImport(judged: readonly JudgedFile[], claude: string): boolean {
  return judged.some((file) => file.name === 'AGENTS.md') && !claude.includes(SNIPPET_MARKER) && !IMPORTS_AGENTS.test(claude);
}

/** One text as if it were the only instruction file — the panel's first paint and simple callers. */
export function snippetStatus(pasted: string | undefined, fill?: ConventionsFill): SnippetStatus {
  return snippetStatusOf(pasted === undefined ? [] : [{ name: 'CLAUDE.md', text: pasted }], fill);
}

/** Every location read, then judged together. */
export async function readSnippetStatus(read: (name: string) => Promise<string>, fill?: ConventionsFill): Promise<SnippetStatus> {
  return snippetStatusOf(await readLocations(read), fill);
}

/** Every location's text, '' for an absent one. */
export async function readLocations(read: (name: string) => Promise<string>): Promise<readonly SnippetFile[]> {
  const texts = await Promise.all(SNIPPET_LOCATIONS.map(read));

  return SNIPPET_LOCATIONS.map((name, i) => ({ name, text: texts[i] }));
}

/** One in-place replacement: the span `[start, end)` of `name` becomes `replacement`. */
export interface SnippetEdit {
  readonly name: string;
  readonly start: number;
  readonly end: number;
  readonly replacement: string;
}

/**
 * The replacements "Update the snippet" makes: EVERY replaceable block in every file, each exactly its marked span —
 * nothing outside it. `url` is what goes in (after the person's consent for a non-default one); `fill` decides which
 * current blocks name another source.
 */
export function snippetEdits(files: readonly SnippetFile[], fill: ConventionsFill, url: string | undefined): readonly SnippetEdit[] {
  const replacement = renderSnippet(url).replace(/\n+$/, '');

  return files.flatMap((file) => blocksIn(file.text)
    .filter((block) => replaceable(block, fill))
    .map((block) => ({ name: file.name, start: block.start, end: block.end, replacement })));
}

/** A text with its edits applied, last first so earlier offsets stay true. */
export function applySnippetEdits(text: string, edits: readonly SnippetEdit[]): string {
  return [...edits].sort((a, b) => b.start - a.start)
    .reduce((out, edit) => out.slice(0, edit.start) + edit.replacement + out.slice(edit.end), text);
}

/** Files as a readable list — "AGENTS.md and GEMINI.md". */
function names(files: readonly string[]): string {
  return files.length < 2 ? files[0] ?? '' : `${files.slice(0, -1).join(', ')} and ${files.at(-1)}`;
}

const IMPORT_SENTENCE = ' Claude Code reads CLAUDE.md — add `@AGENTS.md` to it.';

/** The sentences every non-absent status may add: a changed source, a missing import. */
function extras(status: SnippetStatus): string {
  const notes = status.kind === 'absent' ? undefined : status.notes;

  return notes === undefined ? '' : changedSourceSentence(notes) + (notes.claudeNeedsImport ? IMPORT_SENTENCE : '');
}

function changedSourceSentence(notes: SnippetNotes): string {
  return notes.sourceChanged.length > 0
    ? ` The snippet in ${names(notes.sourceChanged)} names another conventions source — press Update the snippet.`
    : '';
}

/** What to do about files that are behind: update in place where both markers are there, copy and replace where not. */
function behindAdvice(status: { readonly behind: readonly string[]; readonly current: number; readonly notes?: SnippetNotes }): string {
  const updatable = status.notes?.updatable ?? [];

  return updateAdvice(status.behind, updatable) + copyAdvice(status.behind.filter((file) => !updatable.includes(file)), status.current);
}

function updateAdvice(behind: readonly string[], updatable: readonly string[]): string {
  return behind.some((file) => updatable.includes(file)) ? ' Press Update the snippet to replace it in place, then review and save.' : '';
}

function copyAdvice(byHand: readonly string[], current: number): string {
  return byHand.length > 0
    ? ` Copy v${current} from the ⋯ menu of the ConnectOtherAIs sidebar and replace the whole old coai block in ${names(byHand)} with the copied one.`
    : '';
}

/** One sentence-builder per status kind — a table rather than a switch, so a fifth kind is a compile error here. */
type ByKind = { readonly [K in SnippetStatus['kind']]: (status: Extract<SnippetStatus, { readonly kind: K }>) => string };

function sayFor(status: SnippetStatus, table: ByKind): string {
  return (table[status.kind] as (one: SnippetStatus) => string)(status);
}

const NOTES: ByKind = {
  older: (status) => `The coai snippet in ${names(status.behind)} is behind v${status.current}; what changed is what the AI reading it is told to do.`
    + behindAdvice(status) + extras(status),
  ahead: (status) => `The coai snippet in ${names(status.newer)} is newer than this build (v${status.current}) — somebody updated the `
    + 'repository from a newer build, so update this extension rather than pasting over it.' + extras(status),
  current: (status) => extras(status).trim(),
  absent: () => '',
};

/** One line for the panel, saying what to do about it — or nothing when there is nothing to say. */
export function snippetNote(status: SnippetStatus): string {
  return sayFor(status, NOTES);
}

const WHERE = ' Paste it into AGENTS.md; CLAUDE.md needs `@AGENTS.md`.';

const took = (status: SnippetStatus): string => `The coai snippet (v${status.current}) is on your clipboard`;

const COPIED: ByKind = {
  older: (status) => `${took(status)}. This repository's copy in ${names(status.behind)} is behind — replace the whole old coai block with the copied one.`
    + WHERE + extras(status),
  ahead: (status) => `${took(status)}, and this repository's copy in ${names(status.newer)} is NEWER than this build. Keep what you have.` + extras(status),
  current: (status) => `${took(status)}, and this repository is already on it — nothing to replace.` + extras(status),
  absent: (status) => `${took(status)}.${WHERE}`,
};

/** What to say the moment somebody copies it: the version they took, where it goes, and what this repository has. */
export function copiedMessage(status: SnippetStatus): string {
  return sayFor(status, COPIED);
}

/** The snippet with the default source filled in — what a caller with no setting at hand gets. */
export function claudeSnippet(): string {
  return renderSnippet(DEFAULT_CONVENTIONS_SOURCE);
}
