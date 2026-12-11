import { CALLER_KINDS } from './consultSettings';
import { healthKey } from './consultantHealthKey';
import { consultantListFrom } from './consultantList';

/**
 * The further consultants of every caller — the ones whose health the Cons tab shows under their own key (E2.S4 of
 * todo/PLAN_cons_asks_several_consultants.md, D13).
 *
 * <p>A caller's FIRST consultant keeps the files of today (`<kind>.*`) and the checks keyed by the kind, so it is not listed here: this
 * is the list of what is NEW — the watcher reads their check files, a Check press is decided against it, and a press names a consultant by
 * its key, never by anything the page could make up (the id of a command ends up in an argv).</p>
 */

/** One further consultant of one caller. */
export interface FurtherConsultant {
  /** The health key: `also-<kind>-<name>`. */
  readonly key: string;
  readonly kind: string;
  /** The name the server tells it by — its catalog row's id, else its vendor id. */
  readonly name: string;
  /** Its place in the caller's list; 1 and up, since the first is not a further one. */
  readonly position: number;
}

/** Every further consultant the stored `coai.consultants` map names, caller by caller, in the order they are asked. */
export function furtherConsultants(stored: Readonly<Record<string, unknown>>): readonly FurtherConsultant[] {
  return CALLER_KINDS.flatMap(({ id }) => consultantListFrom(id, stored[id]).choices
    .map((choice, position): FurtherConsultant => ({ key: healthKey(id, position, choice.vendor), kind: id, name: choice.vendor, position }))
    .filter((one) => one.position > 0));
}

/** The further consultant a health key names — nothing for a caller kind's own key, a model's, or one nobody is configured with. */
export function furtherByKey(further: readonly FurtherConsultant[], key: string): FurtherConsultant | undefined {
  return further.find((one) => one.key === key);
}
