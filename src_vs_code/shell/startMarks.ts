// What a window writes down about the start of VS Code (issue #1260), before anything else of the extension runs in it. Part of the entry bundle: it imports only `./ids`.
//
// A window that was reloaded by Close Folder or Close Remote looks like an empty window of a fresh start. The marks tell them apart, so they are written at once, by every window, also while nothing is chosen.
import { REMOTE_WINDOW_KEY, START_UNKNOWN_KEY, START_USED_KEY } from './ids';

/** This window is the first one of a start of VS Code, and the first of its reloads. */
export interface StartClaim {
  /** The name of the start's log folder: its local time, `20270101T093000`. */
  readonly start: string;
  /** When a remote window last started, as it was stored when this window started; any shape. */
  readonly remoteAt: unknown;
}

/** The part of `globalState` that the marks use. */
export interface MarkStore {
  readonly get: (key: string) => unknown;
  readonly update: (key: string, value: unknown) => PromiseLike<void>;
}

/** What a window is for the marks: the path of its log folder, its remote name, and now. */
export interface MarkedWindow {
  readonly logPath: string;
  readonly remoteName: string | undefined;
  readonly now: number;
}

/** `<user data>/logs/<start>/window<N>/exthost/<extension id>`: the folder after `logs` is made once for each start of the editor, and a reload of a window keeps both names. */
const WINDOW_LOG = /\/logs\/(\d{8}T\d{6})\/window(\d+)\/exthost/u;

/** Writes the marks of this window. Answers the claim of the first window of a start that no window has used yet, and only when the mark was stored: without it a later Close Folder would open the workspace again. */
export async function markStart(store: MarkStore, { logPath, remoteName, now }: MarkedWindow): Promise<StartClaim | undefined> {
  if (remoteName === undefined) {
    return markLocal(store, WINDOW_LOG.exec(logPath));
  }
  await store.update(REMOTE_WINDOW_KEY, now);

  return undefined;
}

async function markLocal(store: MarkStore, shape: RegExpExecArray | null): Promise<StartClaim | undefined> {
  const claimed = shape?.[2] === '1' ? await claim(store, String(shape[1])) : undefined;
  // This mark is only for a sentence: a failure of it does not take the claim away.
  await rememberShape(store, shape !== null).catch(() => undefined);

  return claimed;
}

/** Keeps whether this VS Code names its log folders in the way that a start is told by; the row in Saved Sessions says it when not. */
async function rememberShape(store: MarkStore, known: boolean): Promise<void> {
  if (known === (store.get(START_UNKNOWN_KEY) === true)) {
    await store.update(START_UNKNOWN_KEY, known ? undefined : true);
  }
}

async function claim(store: MarkStore, start: string): Promise<StartClaim | undefined> {
  if (store.get(START_USED_KEY) === start) {
    return undefined;
  }
  const remoteAt = store.get(REMOTE_WINDOW_KEY);
  await store.update(START_USED_KEY, start);

  return { start, remoteAt };
}
