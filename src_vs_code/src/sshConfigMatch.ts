/**
 * Whether the operating system's own SSH configuration already leads to a server (issue #1218): then coai goes there with plain ssh, and the person is asked nothing.
 *
 * <p>The answer is `ssh -G`'s, never a reading of the settings by this code: it prints what ssh WOULD use and connects to nowhere. This code only finds the literal names of the `Host` lines. An alias matches when ssh uses
 * the same host name, port, user and jump for it as for the target. Two lines that both match are no answer: nothing here guesses.</p>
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

/** The `Host` and `Include` lines of a file, with their words; nothing of a file that is far too large to be one. */
const settingsOf = (text: string): readonly { readonly index: number; readonly keyword: string; readonly words: readonly string[] }[] =>
  (text.length > MAX_BYTES ? '' : text).split(/\r?\n/).flatMap((line, index) => {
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
  private readonly read = new Set<string>();

  constructor(private readonly folder: string) {}

  async of(path: string, depth = 0): Promise<void> {
    if (this.takes(path, depth)) {
      this.read.add(path);
      await this.lines(path, depth);
    }
  }

  private async lines(path: string, depth: number): Promise<void> {
    for (const { index, keyword, words } of settingsOf(await readFile(path, 'utf8').catch(() => ''))) {
      await (keyword === 'host' ? this.name(words, `${path}:${index}`) : this.include(words, depth + 1));
    }
  }

  /** The literal names; a pattern (`*`, `!`) names no single place. */
  private name(words: readonly string[], line: string): void {
    this.found.push(...words.filter((one) => ALIAS.test(one)).map((alias) => ({ alias, line })));
  }

  private readonly takes = (path: string, depth: number): boolean => depth <= MAX_DEPTH && this.read.size < MAX_FILES && !this.read.has(path);

  private async include(words: readonly string[], depth: number): Promise<void> {
    for (const path of (await Promise.all(words.map((one) => included(one, this.folder)))).flat()) {
      await this.of(path, depth);
    }
  }
}

/** The literal names of the user's configuration, each once, at the first line that has it. */
async function namesIn(home: string): Promise<readonly Named[]> {
  const folder = join(home, '.ssh');
  const names = new Names(folder);
  await names.of(join(folder, 'config'));

  return [...new Map([...names.found].reverse().map((one) => [one.alias, one])).values()].reverse().slice(0, MAX_NAMES);
}

const isSound = (target: SshTarget): boolean => DESTINATION.test(target.destination) && (target.port === undefined || PORT.test(target.port));
const hostOf = (target: SshTarget): string => target.destination.slice(target.destination.indexOf('@') + 1);

/** The only line among the names, by its first name. */
function onlyLine(names: readonly Named[]): string | undefined {
  return new Set(names.map((one) => one.line)).size === 1 ? names[0]!.alias : undefined;
}

/** The matches of ONE press: the configuration is read once, and each name is resolved once. */
export class SshConfig {
  private names: Promise<readonly Named[]> | undefined;
  private places: Promise<ReadonlyMap<string, string | undefined>> | undefined;

  constructor(private readonly resolve: SshResolve = realResolve, private readonly home: string = homedir()) {}

  /** The alias that leads exactly to the target, or nothing: no name, several, or a target that is not in the class of words ssh may be given. */
  async match(target: SshTarget): Promise<SshMatch | undefined> {
    if (!isSound(target)) {
      return undefined;
    }
    const names = await (this.names ??= namesIn(this.home));
    const address = await this.addressOf(target, names);

    return address === undefined ? undefined : this.leadingTo(address, hostOf(target), names);
  }

  /** Where ssh goes for the terminal's own words; not asked when the configuration names nobody. */
  private addressOf(target: SshTarget, names: readonly Named[]): Promise<string | undefined> {
    return names.length === 0 ? Promise.resolve(undefined) : resolved([...(target.port === undefined ? [] : ['-p', target.port]), '--', target.destination], this.resolve);
  }

  private async leadingTo(address: string, host: string, names: readonly Named[]): Promise<SshMatch | undefined> {
    const places = await (this.places ??= this.placesOf(names));
    const same = names.filter((one) => places.get(one.alias) === address);
    const alias = same.some((one) => one.alias === host) ? host : onlyLine(same);

    return alias === undefined ? undefined : { alias, address };
  }

  private async placesOf(names: readonly Named[]): Promise<ReadonlyMap<string, string | undefined>> {
    const places = new Map<string, string | undefined>();
    for (let at = 0; at < names.length; at += AT_ONCE) {
      await Promise.all(names.slice(at, at + AT_ONCE).map(async (one) => { places.set(one.alias, await aliasAddress(one.alias, this.resolve)); }));
    }

    return places;
  }
}
