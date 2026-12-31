import { isClaudeSessionId, isSessionNameOfRecord } from './sessionRecords';
import type { HostChoice } from './sessionsController';

/**
 * What the "New saved session" command asks, as pure functions (epoch 4 E2 code gate, findings 9 and 10): the checks of the two input boxes and the host list that the first question needs.
 * The module of the view gives them its editor calls, so a test can run them with none.
 */

/** The sentence under the name box when the name is not one that the record and the create command accept. */
export const NAME_BOX_SENTENCE = 'Letters, digits, _ and - only; not first _ or -; at most 64 characters';

/** The sentence under the resume box when the text is neither empty nor a Claude session id. */
export const RESUME_BOX_SENTENCE = 'A UUID like 123e4567-e89b-12d3-a456-426614174000, or empty';

/** The sentence of the name box for `text`, or `undefined` when it is a name: the same checker as the record and the create command (the 64-character limit included). */
export const nameBoxProblem = (text: string): string | undefined => (isSessionNameOfRecord(text) ? undefined : NAME_BOX_SENTENCE);

/** The sentence of the resume box for `text`, or `undefined` when it is empty or a Claude session id (the checker of the record). */
export const resumeBoxProblem = (text: string): string | undefined => (text === '' || isClaudeSessionId(text) ? undefined : RESUME_BOX_SENTENCE);

/** What the view of the sessions gives the host list: reading it (once, until a refresh), the host entries of the last read, and why the last read failed. */
export interface HostSource {
  readonly items: () => Promise<unknown>;
  readonly hostChoices: () => readonly HostChoice[];
  /** The sentence of the last read that failed, or `undefined` when it did not. */
  readonly readFailure: () => string | undefined;
  /** Forgets the last read: the next `items` reads again. */
  readonly refresh: () => void;
}

/** The answer of the host question: the host entries to pick from, or the sentence that says why there are none. */
export type HostsAnswer =
  | { readonly kind: 'hosts'; readonly hosts: readonly HostChoice[] }
  | { readonly kind: 'none'; readonly sentence: string };

const NO_HOST_SENTENCE = 'No host entry is open to agents in creds yet. Open one in creds, then refresh the view.';

/**
 * The host entries a new session can be bound to. The list is READ FIRST (the command may run from the palette before the view has loaded), while `whileLoading` shows the loading state; only then are the host
 * entries asked for. A read that failed is said with creds' own sentence, never as "no host entry".
 */
/** A row of the host picker: the name, and beside it the folder and the user, so that two host entries of one name can be told apart. */
export interface HostPick extends HostChoice {
  readonly label: string;
  readonly description: string;
}

export const hostPicks = (hosts: readonly HostChoice[]): readonly HostPick[] =>
  hosts.map((one) => ({ ...one, label: one.name, description: [one.folder, one.user ?? ''].filter((part) => part !== '').join(' · ') }));

/** The host entries for a new session. creds is started first (`wake`), which may take a while and is shown as loading too; a read that failed before, as it does while creds sleeps, is not the answer: it is read again. */
export async function hostsForNew(source: HostSource, whileLoading: (work: Promise<unknown>) => Promise<unknown>, wake: () => Promise<unknown>): Promise<HostsAnswer> {
  await whileLoading(wake().then(() => {
    if (source.readFailure() !== undefined) {
      source.refresh();
    }

    return source.items();
  }));
  const failure = source.readFailure();
  if (failure !== undefined) {
    return { kind: 'none', sentence: `The host entries could not be read from creds. ${failure} Refresh the view to try again.` };
  }
  const hosts = source.hostChoices();

  return hosts.length === 0 ? { kind: 'none', sentence: NO_HOST_SENTENCE } : { kind: 'hosts', hosts };
}
