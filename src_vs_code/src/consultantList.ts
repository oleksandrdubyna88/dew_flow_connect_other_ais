/**
 * The consultants of one caller, read from one entry of `coai.consultants` (E2.S1 of todo/PLAN_cons_asks_several_consultants.md).
 *
 * <p>The entry is the FIRST consultant, exactly as it always was; its optional `also` holds the further ones, each of the same
 * shape (D1). An older extension reads an entry's `vendor` and skips `also`, and an older server does the same, so both ask the
 * first consultant — which is why this is a member and not an array. The rules are D2's, and they are the SERVER's
 * (`ConsultantRouting.AllFor`): three at most, a name twice is asked once, an `also` inside an `also` is ignored, and an `also`
 * that is not a list of objects is a setting the server cannot read at all.</p>
 *
 * <p>This module owns the reading of one entry too (`consultantChoiceFrom`), moved here from `consultSettings.ts` so that file
 * holds no list code and stays under its line limit. It imports that file's TYPES only, so the two do not depend on each other
 * at run time.</p>
 */

import { Runtime, RUNTIMES } from './models';

/**
 * What a caller's consultant IS — not the name of somebody's reviewer.
 *
 * <p>Until 2026-09-14 this was `{ vendor, model }`, and `vendor` was a REVIEWER ROW's id: the
 * consultant borrowed that row's runtime, endpoint and CLI path, and an empty model meant the row's
 * own. So a reviewer removed took the consultant with it, a reviewer switched off refused a
 * consultation nobody had switched off, and the shipped `codex → claude` was dead on every machine
 * without a `claude` reviewer row — the opening symptom of `PLAN_the_consultant_has_its_own_vendors`.
 * The chat made the same move for the same reason: `ModelPreset` carries the whole of what it needs
 * to run, and its type comment records the operator asking five times.</p>
 *
 * <p>`vendor` stays, because the vault entry and the usage ledger are keyed by it — a credential is
 * not a setting. URL, model and CLI path are, and those three are now the consultant's own.</p>
 *
 * <p><b>`runtime: ''` means a LEGACY reference</b>: an entry written before these fields existed, or
 * one of the shipped pairs. `resolveConsultant` in consultSettings.ts is the one place that says what such an entry
 * means.</p>
 */
export interface ConsultantChoice {
  /** The id — names the vault entry, the usage ledger, and every refusal. */
  readonly vendor: string;
  /** Which CLI answers. `''` = a legacy reference, resolved by {@link resolveConsultant}. */
  readonly runtime: Runtime | '';
  /** Empty = the runtime's own default. */
  readonly model: string;
  /** For a vendor riding the codex CLI. Empty = the CLI's own endpoint. */
  readonly baseUrl: string;
  /** Where the CLI is. Empty = look it up on PATH. */
  readonly executablePath: string;
}

/**
 * The most consultants one caller has: its entry and two `also` entries. ONE number, held level with the server's
 * `ConsultantRouting.MaxConsultants` by `panelServerDefaultsAgreement.test.ts`, which reads the C#.
 */
export const MAX_CONSULTANTS = 3;

/** What one caller's stored entry says: the consultants it names, and what was set aside or cannot be read on the way. */
export interface ConsultantList {
  /** The first consultant and the further ones, in the order they are asked — empty when the entry names no first consultant. */
  readonly choices: readonly ConsultantChoice[];
  /** One sentence per thing set aside, as the setting's complaints say it. */
  readonly complaints: readonly string[];
  /** The server cannot parse this entry: it refuses every `cons` until it is fixed (an `also` that is not a list of objects). */
  readonly unreadable: boolean;
}

const NONE: ConsultantList = { choices: [], complaints: [], unreadable: false };

/**
 * One caller's stored entry as a list.
 *
 * <p>Lenient where the server is strict, and it SAYS so: an `also` that is not a list, or an entry of it that is not an object,
 * stops the server parsing the setting, so the reader keeps what it can place (the first consultant, the other objects) and
 * flags the entry `unreadable` for the page to say. Everything the server only sets aside — a name twice, an entry with no
 * vendor, a fourth, an `also` of an `also` — is set aside here the same way, with the same sentence.</p>
 *
 * @param kind the caller kind, for the sentences
 */
export function consultantListFrom(kind: string, raw: unknown): ConsultantList {
  if (!isObject(raw)) {
    return NONE;
  }
  const first = consultantChoiceFrom(raw);

  return first.vendor.length === 0 ? withoutFirst(kind, raw['also']) : withFirst(kind, first, raw['also']);
}

/** An entry with no first consultant names nobody; an `also` beside it is said and ignored. */
function withoutFirst(kind: string, also: unknown): ConsultantList {
  return Array.isArray(also) && also.length > 0
    ? { ...NONE, complaints: [`${kind} has also but no first consultant — the also entries are ignored`] }
    : NONE;
}

/** The first consultant and what its `also` says: nothing, a list to read, or something the server cannot parse. */
function withFirst(kind: string, first: ConsultantChoice, also: unknown): ConsultantList {
  if (also === undefined || also === null) {
    return { choices: [first], complaints: [], unreadable: false };
  }

  return Array.isArray(also)
    ? furtherOf(kind, first, also)
    : { choices: [first], complaints: [`also of ${kind} is not a list of consultants — coai-mcp refuses every cons until it is fixed`], unreadable: true };
}

/** What is gathered while the entries of an `also` are read in the order written. */
interface Gathered {
  readonly choices: ConsultantChoice[];
  readonly complaints: string[];
  readonly seen: Set<string>;
  notObjects: number;
  leftOut: number;
}

/** The first consultant and the entries of its `also`, validated one by one. */
function furtherOf(kind: string, first: ConsultantChoice, also: readonly unknown[]): ConsultantList {
  const gathered: Gathered = { choices: [first], complaints: [], seen: new Set([first.vendor.toLowerCase()]), notObjects: 0, leftOut: 0 };
  for (const written of also) {
    addEntry(kind, gathered, written);
  }
  if (gathered.leftOut > 0) {
    gathered.complaints.push(`${kind} lists more than ${MAX_CONSULTANTS} consultants — only the first ${MAX_CONSULTANTS} are asked, ${gathered.leftOut} left out`);
  }

  return { choices: gathered.choices, complaints: gathered.complaints, unreadable: gathered.notObjects > 0 };
}

/** One entry of an `also`: skipped with its sentence, or placed. */
function addEntry(kind: string, gathered: Gathered, written: unknown): void {
  if (!isObject(written)) {
    gathered.notObjects++;
    gathered.complaints.push(`an also entry of ${kind} is not an object — coai-mcp refuses every cons until it is fixed`);

    return;
  }
  const entry = consultantChoiceFrom(written);
  if (entry.vendor.length === 0) {
    gathered.complaints.push(`an also entry of ${kind} has no vendor — it is set aside`);

    return;
  }
  place(kind, gathered, entry, hasAlso(written));
}

/** A name once, three at most, and an `also` of its own — which nothing reads — said. */
function place(kind: string, gathered: Gathered, entry: ConsultantChoice, nested: boolean): void {
  const name = entry.vendor.toLowerCase();
  if (gathered.seen.has(name)) {
    gathered.complaints.push(`${kind} lists the consultant '${entry.vendor}' more than once — it is asked once`);

    return;
  }
  if (gathered.choices.length >= MAX_CONSULTANTS) {
    gathered.leftOut++;

    return;
  }
  gathered.seen.add(name);
  gathered.choices.push(entry);
  if (nested) {
    gathered.complaints.push(`the also entry '${entry.vendor}' of ${kind} has an also of its own — it is ignored`);
  }
}

/** Whether an entry carries an `also` that says anything: absent, null and an empty list are nothing. */
function hasAlso(entry: Record<string, unknown>): boolean {
  const also = entry['also'];

  return also !== undefined && also !== null && !(Array.isArray(also) && also.length === 0);
}

/**
 * The entries of one stored value, as raw objects: the first WITHOUT its `also`, then each object of the `also` (what is not an
 * object is skipped). The position in this list is the position the page names and a write rebuilds from.
 */
export function rawEntriesOf(raw: unknown): readonly Record<string, unknown>[] {
  if (!isObject(raw)) {
    return [];
  }
  const { also, ...first } = raw;

  return [first, ...(Array.isArray(also) ? also.filter(isObject) : [])];
}

/**
 * The stored value those entries make: the first entry, with the rest as its `also` — and the first alone when it is the only one.
 * The inverse of {@link rawEntriesOf}, so a write that changes one entry rebuilds the value around it without touching the others.
 */
export function valueOfEntries(entries: readonly Record<string, unknown>[]): Record<string, unknown> | undefined {
  const [first, ...rest] = entries;

  return first === undefined || rest.length === 0 ? first : { ...first, also: rest };
}

/**
 * Every consultant a stored value names, flat — for the sites that look for a REFERENCE (a catalog row, an endpoint, a CLI)
 * and do not care which position holds it. An entry with no vendor names nothing; an `also` of an `also` is not followed.
 */
export function consultantChoicesIn(raw: unknown): readonly ConsultantChoice[] {
  return rawEntriesOf(raw).map(consultantChoiceFrom).filter((one) => one.vendor.length > 0);
}

/**
 * ONE stored entry, read exactly as `consultSettingsFrom` reads it.
 *
 * <p>Exported for the catalog's fold and migration and the endpoint check, which each read an entry as stored. It is the same
 * reader rather than a second one on purpose: two spellings of "what does this entry say" is how the panel comes to store a
 * shape its own reader will not accept. Every field trimmed and junk of any type read as empty: a hand-edited `settings.json`
 * can hold a number, a null or an array where a string belongs, and a reader that throws leaves the panel on its previous
 * paint with nothing saying why.</p>
 */
export function consultantChoiceFrom(row: unknown): ConsultantChoice {
  const entry = isObject(row) ? row : {};

  return {
    vendor: text(entry['vendor']),
    runtime: runtimeOf(entry['runtime']),
    model: text(entry['model']),
    baseUrl: text(entry['baseUrl']),
    executablePath: text(entry['executablePath']),
  };
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function text(value: unknown): string {
  return typeof value === 'string' ? value.trim() : '';
}

/**
 * A stored runtime, recognised WITHOUT case and answered in the list's own spelling.
 *
 * <p>Both halves have to recognise a runtime the same way or they disagree about the same file: `"Codex"` was no runtime at
 * all once, the entry fell back to a legacy reference, and the panel drew a consultant the SERVER then refused by name, because
 * the server reads any non-empty runtime as a definition. A name this build has never heard of still reads as `''` — a legacy
 * reference, resolved by id — and that residual difference from the server is deliberate: this is how an extension meets a
 * runtime a NEWER one wrote, while the half that would LAUNCH it fails closed instead.</p>
 */
function runtimeOf(value: unknown): Runtime | '' {
  const name = text(value).toLowerCase();

  return RUNTIMES.find((one) => one === name) ?? '';
}
