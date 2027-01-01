import { createHash } from 'node:crypto';
import { LOCAL_DISTRO_CLASS } from './sessionLocalId';

/**
 * The workspaces that were opened last on this PC (issue #1260). VS Code gives an extension no list of its own, so every window that starts with a workspace writes one record into `globalState`, which all windows of a
 * profile share, a WSL window and a Windows window too.
 *
 * <p><b>One key for each workspace</b> (the precedent of `sidesSeen.ts`), so two windows never read, change and write one value. The record keeps only the URI and the time; the name and the path that a person reads are
 * made from the URI.</p>
 *
 * <p><b>The URI is the one that a LOCAL window can open</b>, because the window that opens it at a start of VS Code is a local one. In a WSL window the extension runs in the distro: there a path of the distro has the scheme
 * `file` and a path on Windows has `vscode-local`. In an SSH or container window only a path on this PC can be named: the extension is not told the host.</p>
 */

/** The parts of a `vscode.Uri` that name a place. */
export interface PlaceUri {
  readonly scheme: string;
  readonly authority: string;
  readonly path: string;
}

/** The window that names a place: what it is connected to, and its WSL distro (`''` when there is none). */
export interface PlaceWindow {
  readonly remoteName: string | undefined;
  readonly distro: string;
}

/** A folder or a workspace file that a local window can open. */
export interface Place {
  readonly uri: string;
  /** The name without the folder and without `.code-workspace`. */
  readonly label: string;
  /** The path as its system spells it. */
  readonly path: string;
  /** The WSL distro, or `''` for a place on this PC itself. */
  readonly distro: string;
}

/** The part of a `vscode.Memento` that the records use. */
export interface PlaceStore {
  readonly keys: () => readonly string[];
  readonly get: (key: string) => unknown;
  readonly update: (key: string, value: unknown) => PromiseLike<void>;
}

export const PLACE_PREFIX = 'coai.workspace@';

/** How many workspaces are kept. */
export const MOST_PLACES = 20;

const WSL = 'vscode-remote';
const PLACE_TEXT = /^(file|vscode-remote):\/\/([^/?#]*)(\/[^?#]*)$/u;

/** The URI in one spelling: each part of the path encoded, the letter of a Windows drive small. */
function textOf(scheme: string, authority: string, path: string): string {
  const spelled = path.replace(/^\/[A-Z]:/u, (drive) => drive.toLowerCase());

  return `${scheme}://${authority}${spelled.split('/').map(encodeURIComponent).join('/')}`;
}

/** What the schemes of a window mean for a local window, by the kind of the window. */
function localSchemes({ remoteName, distro }: PlaceWindow): Readonly<Record<string, (uri: PlaceUri) => string>> {
  const here = (uri: PlaceUri): string => textOf('file', uri.authority, uri.path);
  if (remoteName === undefined) {
    return { file: here };
  }

  return remoteName === 'wsl' && LOCAL_DISTRO_CLASS.test(distro)
    ? { 'vscode-local': here, file: (uri) => textOf(WSL, `wsl+${distro}`, uri.path) }
    : { 'vscode-local': here };
}

/** The URI by which a local window opens the place, or `undefined` when it cannot: an untitled workspace, a place on an SSH host or in a container. */
export function localUriOf(uri: PlaceUri, window: PlaceWindow): string | undefined {
  const text = localSchemes(window)[uri.scheme]?.(uri);

  return placeOf(text) === undefined ? undefined : text;
}

function decoded(path: string): string | undefined {
  try {
    return path.split('/').map(decodeURIComponent).join('/');
  } catch {
    return undefined;
  }
}

/** The path as a person reads it: `D:\plants\garden` and `\\server\share` on Windows, else as it is. */
function shownPath(scheme: string, authority: string, path: string): string {
  if (scheme === 'file' && authority !== '') {
    return `\\\\${authority}${path.replaceAll('/', '\\')}`;
  }

  return /^\/[a-z]:/u.test(path) ? `${path.charAt(1).toUpperCase()}${path.slice(2).replaceAll('/', '\\')}` : path;
}

const nameOf = (path: string, shown: string): string => (path.split('/').filter((part) => part !== '').pop() ?? shown).replace(/(.)\.code-workspace$/u, '$1');

/** The distro of a WSL authority, `''` for a place on this PC itself, or `undefined` for any other remote. */
function distroIn(scheme: string, authority: string): string | undefined {
  const name = authority.replace(/^wsl\+/u, '');

  return scheme === 'file' ? '' : name !== authority && LOCAL_DISTRO_CLASS.test(name) ? name : undefined;
}

/** A stored or converted URI as a place; anything but the one spelling of a place on this PC or in a WSL distro is none. */
export function placeOf(uri: unknown): Place | undefined {
  const parts = typeof uri === 'string' ? PLACE_TEXT.exec(uri) : null;

  return parts === null ? undefined : placeFrom(parts as unknown as readonly [string, string, string, string]);
}

function placeFrom([text, scheme, authority, raw]: readonly [string, string, string, string]): Place | undefined {
  const path = decoded(raw);
  const distro = distroIn(scheme, authority);
  if (path === undefined || distro === undefined || textOf(scheme, authority, path) !== text) {
    return undefined;
  }
  const shown = shownPath(scheme, authority, path);

  return { uri: text, label: nameOf(path, shown), path: shown, distro };
}

/** The path, and the distro when the place is in one. */
export const whereIs = (place: Place): string => (place.distro === '' ? place.path : `${place.path} · WSL: ${place.distro}`);

/** The URI of what a window has open: its workspace file, else its one folder. Several folders without a file have no name that lasts. */
export function openedUri(held: { readonly file: PlaceUri | undefined; readonly folders: readonly PlaceUri[] }, window: PlaceWindow): string | undefined {
  const [only, second] = held.folders;
  const uri = held.file ?? (second === undefined ? only : undefined);

  return uri === undefined ? undefined : localUriOf(uri, window);
}

interface Kept {
  readonly key: string;
  readonly place: Place | undefined;
  readonly opened: number;
}

const isRecord = (value: unknown): value is Readonly<Record<string, unknown>> => typeof value === 'object' && value !== null;

/** The place that a stored `{uri}` names. */
export const storedPlace = (value: unknown): Place | undefined => (isRecord(value) ? placeOf(value['uri']) : undefined);

function keptOf(key: string, value: unknown): Kept {
  const opened = isRecord(value) ? value['opened'] : undefined;

  return Number.isFinite(opened) ? { key, place: storedPlace(value), opened: opened as number } : { key, place: undefined, opened: 0 };
}

/** The records, the newest first; the unreadable ones have no place. */
const keptIn = (store: Pick<PlaceStore, 'keys' | 'get'>): readonly Kept[] =>
  store.keys().filter((key) => key.startsWith(PLACE_PREFIX)).map((key) => keptOf(key, store.get(key))).sort((a, b) => b.opened - a.opened);

/** The workspaces opened last, the newest first. */
export const recentPlaces = (store: Pick<PlaceStore, 'keys' | 'get'>): readonly Place[] => keptIn(store).flatMap(({ place }) => place ?? []);

const keyOf = (uri: string): string => PLACE_PREFIX + createHash('sha256').update(uri).digest('hex').slice(0, 16);

/** Keeps the place as opened now, and drops the unreadable records and the oldest ones over {@link MOST_PLACES}; the chosen one has its place among them. */
export async function keepPlace(store: PlaceStore, uri: string, now: number, chosen: string | undefined): Promise<void> {
  await store.update(keyOf(uri), { uri, opened: now });
  const stays = (one: Kept): boolean => one.place?.uri === uri || one.place?.uri === chosen;
  const kept = keptIn(store);
  const others = kept.filter((one) => one.place !== undefined && !stays(one));
  const old = others.slice(MOST_PLACES - kept.filter((one) => one.place !== undefined && stays(one)).length);
  for (const { key } of [...kept.filter((one) => one.place === undefined), ...old]) {
    await store.update(key, undefined);
  }
}
