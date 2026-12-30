/**
 * Whether the operating system's own SSH configuration already leads to a server (issue #1218): then coai goes there with plain ssh, and the person is asked nothing.
 *
 * <p>The answer is `ssh -G`'s, never a reading of the settings by this code: it prints what ssh WOULD use and connects to nowhere. This code only finds the literal names of the `Host` lines. An alias matches when ssh uses
 * the same host name, port, user and jump for it as for the target. The alias that IS the target's host wins. Else all that match must stand on one line, and every name must have been read and resolved: nothing here guesses.</p>
 */
import { readdir, readFile } from 'node:fs/promises';
import { homedir } from 'node:os';
import { dirname, isAbsolute, join } from 'node:path';
import { sshExecutable } from './remoteSsh';
import { capture } from './versionProbe';

/** Where a terminal's own ssh goes: the words it was started with. */
export interface SshTarget {
  /** `user@host`, or the host alone. */
  readonly destination: string;
  readonly port: string | undefined;
}

/** An alias of the configuration, and the address that ssh uses for it. */
export interface SshMatch {
  readonly alias: string;
  readonly address: string;
}

/** Runs `ssh -G` with these words: what it printed, or nothing when it failed. The seam of the tests. */
export type SshResolve = (words: readonly string[]) => Promise<string | undefined>;

const RESOLVE_MS = 5_000;
const RESOLVE_BYTES = 256 * 1024;

export const realResolve: SshResolve = async (words) => {
  const exe = sshExecutable();
  const run = await capture(exe.path, ['-G', ...words], false, RESOLVE_MS, undefined, undefined, '', { cwd: exe.cwd, maxStdoutBytes: RESOLVE_BYTES, killTree: true });

  return run.code === 0 ? run.output : undefined;
};

const DESTINATION = /^(?:[A-Za-z0-9_][A-Za-z0-9_.+-]{0,63}@)?[A-Za-z0-9_][A-Za-z0-9_.-]{0,252}$/;
const ALIAS = /^[A-Za-z0-9_][A-Za-z0-9_.-]{0,252}$/;
const PORT = /^\d{1,5}$/;

/** The settings that say which machine ssh reaches, and as whom. */
const PLACE = ['hostname', 'port', 'user', 'proxyjump', 'proxycommand'] as const;

function placeOf(printed: string): string {
  const said = new Map(printed.split(/\r?\n/).map((line) => [line.split(' ', 1)[0]!, line.slice(line.indexOf(' ') + 1)] as const));
  const value = (key: string): string => said.get(key)?.replace(/^none$/, '') ?? '';

  return JSON.stringify(PLACE.map((key) => (key === 'hostname' ? value(key).toLowerCase() : value(key))));
}

async function resolved(words: readonly string[], resolve: SshResolve): Promise<string | undefined> {
  const printed = await resolve(words).catch(() => undefined);

  return printed === undefined ? undefined : placeOf(printed);
}

/** The address of an alias as ssh uses it NOW: the configuration may have changed since the alias was matched. */
export const aliasAddress = (alias: string, resolve: SshResolve = realResolve): Promise<string | undefined> => resolved(['--', alias], resolve);

/** One name of a `Host` line. `line` tells the lines apart: two names of one line that lead to one place are one entry. */
interface Named {
  readonly alias: string;
  readonly line: string;
}

const MAX_FILES = 50;
const MAX_DEPTH = 4;
const MAX_BYTES = 1024 * 1024;
const MAX_NAMES = 200;
const AT_ONCE = 8;

const KEYWORD = /^\s*(host|include)(?:\s*=\s*|\s+)(.*)$/i;
const wordsOf = (text: string): readonly string[] => [...text.matchAll(/"([^"]*)"|([^\s"]+)/g)].map((one) => one[1] ?? one[2]!);

/** The `Host` and `Include` lines of a file, with their words. */
const settingsOf = (text: string): readonly { readonly index: number; readonly keyword: string; readonly words: readonly string[] }[] =>
  text.split(/\r?\n/).flatMap((line, index) => {
    const found = KEYWORD.exec(line);

    return found === null ? [] : [{ index, keyword: found[1]!.toLowerCase(), words: wordsOf(found[2]!) }];
  });

/** The files an `Include` word names: `~` is the home, a relative one is beside the user's file, and `*` and `?` stand for characters of the file name. */
async function included(word: string, folder: string): Promise<readonly string[]> {
  const path = word.startsWith('~') ? join(dirname(folder), word.slice(1)) : word;
  const whole = isAbsolute(path) ? path : join(folder, path);
  const name = whole.slice(dirname(whole).length).replace(/^[\\/]/, '');
  if (!/[*?]/.test(name)) {
    return [whole];
  }
  const fits = new RegExp(`^${name.replace(/[.+^${}()|[\]\\]/g, '\\$&').replaceAll('*', '.*').replaceAll('?', '.')}$`);
  const files = await readdir(dirname(whole)).catch(() => []);

  return files.filter((one) => fits.test(one)).sort((a, b) => a.localeCompare(b)).map((one) => join(dirname(whole), one));
}

/** Reads the names of a file and of the files it includes, each file once. */
class Names {
  readonly found: Named[] = [];
  /** Something was left out, so another name may lead to the same place. */
  partial = false;
  private readonly read = new Set<string>();

  constructor(private readonly folder: string) {}

  async of(path: string, depth = 0): Promise<void> {
    if (!this.read.has(path) && this.hasRoom(depth)) {
      this.read.add(path);
      await this.lines(path, depth);
    }
  }

  /** A file for which there is no room is a gap. */
  private hasRoom(depth: number): boolean {
    const room = depth <= MAX_DEPTH && this.read.size < MAX_FILES;
    this.partial ||= !room;

    return room;
  }

  private async lines(path: string, depth: number): Promise<void> {
    for (const { index, keyword, words } of settingsOf(await this.textOf(path))) {
      await (keyword === 'host' ? this.name(words, `${path}:${index}`) : this.include(words, depth + 1));
    }
  }

  /** The literal names; a pattern (`*`, `!`) names no single place. */
  private name(words: readonly string[], line: string): void {
    this.found.push(...words.filter((one) => ALIAS.test(one)).map((alias) => ({ alias, line })));
  }

  /** A file that is not there is no gap: ssh passes it over too. */
  private async textOf(path: string): Promise<string> {
    const text = await readFile(path, 'utf8').catch((error: NodeJS.ErrnoException) => (error.code === 'ENOENT' ? '' : undefined));
    const sound = text !== undefined && text.length <= MAX_BYTES;
    this.partial ||= !sound;

    return sound ? text : '';
  }

  private async include(words: readonly string[], depth: number): Promise<void> {
    for (const path of (await Promise.all(words.map((one) => included(one, this.folder)))).flat()) {
      await this.of(path, depth);
    }
  }
}

interface Listed {
  readonly names: readonly Named[];
  readonly partial: boolean;
}

/** The literal names of the user's configuration, each once, at the first line that has it: two lines of one name are one entry for ssh. */
async function namesIn(home: string): Promise<Listed> {
  const folder = join(home, '.ssh');
  const names = new Names(folder);
  await names.of(join(folder, 'config'));

  const all = [...new Map([...names.found].reverse().map((one) => [one.alias, one])).values()];

  return { names: all.reverse().slice(0, MAX_NAMES), partial: names.partial || all.length > MAX_NAMES };
}

const isSound = (target: SshTarget): boolean => DESTINATION.test(target.destination) && (target.port === undefined || PORT.test(target.port));
const hostOf = (target: SshTarget): string => target.destination.slice(target.destination.indexOf('@') + 1);

/** The only line among the names, by its first name. */
function onlyLine(names: readonly Named[]): string | undefined {
  return new Set(names.map((one) => one.line)).size === 1 ? names[0]!.alias : undefined;
}

/** The matches of ONE press: the configuration is read once, and each name is resolved once. */
export class SshConfig {
  private listed: Promise<Listed> | undefined;
  private readonly places = new Map<string, Promise<string | undefined>>();

  constructor(private readonly resolve: SshResolve = realResolve, private readonly home: string = homedir()) {}

  /** The alias that leads exactly to the target, or nothing: no name, several, or a target that is not in the class of words ssh may be given. */
  async match(target: SshTarget): Promise<SshMatch | undefined> {
    if (!isSound(target)) {
      return undefined;
    }
    const listed = await (this.listed ??= namesIn(this.home));
    const address = await this.addressOf(target, listed.names);

    return address === undefined ? undefined : this.leadingTo(address, hostOf(target), listed);
  }

  /** Where ssh goes for the terminal's own words; not asked when the configuration names nobody. */
  private addressOf(target: SshTarget, names: readonly Named[]): Promise<string | undefined> {
    return names.length === 0 ? Promise.resolve(undefined) : resolved([...(target.port === undefined ? [] : ['-p', target.port]), '--', target.destination], this.resolve);
  }

  private async leadingTo(address: string, host: string, { names, partial }: Listed): Promise<SshMatch | undefined> {
    if (await this.isPlace(host, address, names)) {
      return { alias: host, address };
    }
    const alias = partial ? undefined : await this.onlyOneTo(address, names);

    return alias === undefined ? undefined : { alias, address };
  }

  private readonly isPlace = async (host: string, address: string, names: readonly Named[]): Promise<boolean> => names.some((one) => one.alias === host) && await this.placeOf(host) === address;

  /** The name of the only line that leads there; nobody when a name could not be resolved, because it may lead there too. */
  private async onlyOneTo(address: string, names: readonly Named[]): Promise<string | undefined> {
    const places: (string | undefined)[] = [];
    for (let at = 0; at < names.length; at += AT_ONCE) {
      places.push(...await Promise.all(names.slice(at, at + AT_ONCE).map((one) => this.placeOf(one.alias))));
    }

    return places.includes(undefined) ? undefined : onlyLine(names.filter((_one, index) => places[index] === address));
  }

  /** Each name is resolved once. */
  private placeOf(alias: string): Promise<string | undefined> {
    const place = this.places.get(alias) ?? aliasAddress(alias, this.resolve);
    this.places.set(alias, place);

    return place;
  }
}
