import { DEFAULT_CONSULT, firstOf } from './consultSettings';
import { consultantListFrom } from './consultantList';
import { type AlsoMemory, rememberedAfter, restoreAlso } from './consultantAlsoMemory';
import { chooseConsultant, promoteConsultant, removeConsultant, type PickWrites } from './consultantEdit';
import { applyHealthPlan, isEmpty, planHealthMoves } from './consultantHealthMove';
import type { Vendor } from './vendors';

/**
 * The host's half of the Cons tab's several-consultants presses (E2.S3 of todo/PLAN_cons_asks_several_consultants.md): a pick at a
 * place, Remove, Ask first and Put them back. Free of `vscode` so it runs against fakes: what the provider hands in are four small
 * ports, and everything decided is in {@link consultantEdit.ts} and {@link consultantAlsoMemory.ts}.
 *
 * <p>One press is ONE write of `coai.consultants` plus its consequences, in this order: the setting, then the health files that follow
 * a changed FIRST consultant (D14 — the first's files are `<kind>.*`, so when it changes the promoted one's move in and a removed
 * one's go), then the memory of what was written. A refused press does none of them.</p>
 */

/** A press the page can make, as the host decodes it. */
export type Press =
  | { readonly kind: 'choose'; readonly caller: string; readonly position: number; readonly rowId: string }
  | { readonly kind: 'remove'; readonly caller: string; readonly position: number }
  | { readonly kind: 'promote'; readonly caller: string; readonly position: number }
  | { readonly kind: 'restore'; readonly caller: string };

/** What a press needs from the host. */
export interface PressPorts {
  /** The stored `coai.consultants` map NOW — a migration may have run since the message was posted. */
  readonly stored: () => Readonly<Record<string, unknown>>;
  readonly rows: () => readonly Vendor[];
  readonly save: (value: unknown) => Promise<void>;
  /** This side's data folder, whose `consultations/health/` holds the server's files. */
  readonly dataDir: () => string;
  readonly memory: { readonly read: () => AlsoMemory; readonly write: (next: AlsoMemory) => Promise<void> };
}

/** The caller and the place an id names — `<caller>:<place>`, or the caller alone; the place is the text after the colon. */
function splitId(id: string | undefined): readonly [string, string | undefined] {
  const [caller, place] = (id ?? '').split(':');

  return [caller!, place];
}

/** A place written as digits, or NaN — which the pure writes refuse as a place no page could have drawn. */
function placeOf(place: string | undefined): number {
  return place !== undefined && /^\d+$/u.test(place) ? Number(place) : Number.NaN;
}

/** What a command with a caller and a place decodes to — nothing for a command this module does not own. */
function pressOf(command: string, caller: string, position: number): Press | undefined {
  switch (command) {
    case 'removeConsultant':
      return { kind: 'remove', caller, position };
    case 'promoteConsultant':
      return { kind: 'promote', caller, position };
    case 'restoreAlso':
      return { kind: 'restore', caller };
    default:
      return undefined;
  }
}

/** A command's id as the page writes it — `<caller>:<place>`, or the caller alone — decoded; nothing for what the page never writes. */
export function pressFor(command: string, id: string | undefined): Press | undefined {
  const [caller, place] = splitId(id);

  return caller.length === 0 ? undefined : pressOf(command, caller, placeOf(place));
}

/** The pure write of a press that edits the list — a pick, a removal or a promotion. */
function editFor(press: Exclude<Press, { readonly kind: 'restore' }>, current: Readonly<Record<string, unknown>>, rows: readonly Vendor[]): PickWrites {
  switch (press.kind) {
    case 'choose':
      return chooseConsultant(current, press.caller, press.position, press.rowId, rows);
    case 'remove':
      return removeConsultant(current, press.caller, press.position);
    case 'promote':
      return promoteConsultant(current, press.caller, press.position);
  }
}

function writesFor(press: Press, ports: PressPorts): PickWrites {
  const current = ports.stored();

  return press.kind === 'restore' ? restoreAlso(current, press.caller, ports.memory.read()) : editFor(press, current, ports.rows());
}

/** The names a caller's stored entry asks, in order — what the health files are keyed by. An absent entry asks the shipped pair. */
function namesOf(stored: unknown, kind: string): readonly string[] {
  const names = consultantListFrom(kind, stored).choices.map((one) => one.vendor);

  return names.length > 0 ? names : [firstOf(DEFAULT_CONSULT.stored, kind)?.vendor ?? ''];
}

/**
 * Do one press. The sentence it was refused with, or '' when it was done.
 *
 * <p>Nothing is written when the press changes nothing (a prompt chosen again): no write means no repaint, and the page puts the
 * control back where it was.</p>
 */
export async function pressConsultant(press: Press, ports: PressPorts): Promise<string> {
  const before = ports.stored();
  const result = writesFor(press, ports);
  if (result.refusal.length > 0) {
    return result.refusal;
  }
  for (const write of result.writes) {
    await ports.save(write.value);
    await afterWrite(press.caller, before, write.value as Readonly<Record<string, unknown>>, ports);
  }

  return '';
}

/** The consequences of a saved map for one caller: its health files follow a changed first consultant, and the memory is brought level. */
async function afterWrite(caller: string, before: Readonly<Record<string, unknown>>, written: Readonly<Record<string, unknown>>, ports: PressPorts): Promise<void> {
  const plan = planHealthMoves(caller, namesOf(before[caller], caller), namesOf(written[caller], caller));
  if (!isEmpty(plan)) {
    await applyHealthPlan(ports.dataDir(), plan);
  }
  await ports.memory.write(rememberedAfter(ports.memory.read(), caller, written[caller]));
}
