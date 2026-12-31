/**
 * Whether the operating system's own SSH configuration already leads to a server (issue #1218): then coai goes there with plain ssh, and the person is asked nothing.
 *
 * <p>The answer is `ssh -G`'s, never a reading of the settings by this code: it prints what ssh WOULD use and connects to nowhere. This code only finds the literal names of the `Host` lines. An alias matches when ssh uses
 * the same host name, port, user and jump for it as for the target. The alias that IS the target's host wins, whatever else the configuration says. Else all that match must stand on one line, and every name must have been read and resolved: nothing here guesses.</p>
 */
import { readdir, readFile, stat } from 'node:fs/promises';
import { homedir } from 'node:os';
import { basename, dirname, isAbsolute, join } from 'node:path';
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
const PATTERN = /^[A-Za-z0-9_.*?-]*[*?][A-Za-z0-9_.*?-]*$/;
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

/**
 * The address of an alias as ssh uses it NOW: the configuration may have changed since the alias was matched. With the options and the remote command of a call it is the address of THAT call: a `Match command` of the
 * configuration can send one command elsewhere.
 */
export const aliasAddress = (alias: string, resolve: SshResolve = realResolve, options: readonly string[] = [], command: readonly string[] = []): Promise<string | undefined> =>
  resolved([...options, '--', alias, ...command], resolve);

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

/** The words of a line up to its comment, without their quotes. */
function wordsOf(text: string): readonly string[] {
  const words = [...text.matchAll(/"([^"]*)"|'([^']*)'|(\S+)/g)].map((one) => ({ plain: one[3], word: one[1] ?? one[2] ?? one[3]! }));
  const comment = words.findIndex((one) => one.plain?.startsWith('#'));

  return words.slice(0, comment < 0 ? undefined : comment).map((one) => one.word);
}

/** The `Host` and `Include` lines of a file, with their words. */
const settingsOf = (text: string): readonly { readonly index: number; readonly keyword: string; readonly words: readonly string[] }[] =>
  text.split(/\r?\n/).flatMap((line, index) => {
    const found = KEYWORD.exec(line);

    return found === null ? [] : [{ index, keyword: found[1]!.toLowerCase(), words: wordsOf(found[2]!) }];
  });

/** What is not there is no gap: ssh passes it over too. Any other failure is. */
const noneThere = (error: NodeJS.ErrnoException): [] | undefined => (error.code === 'ENOENT' ? [] : undefined);

/** Brackets, variables and tokens, a pattern before the last part, and more stars than a name can be tried against in no time. */
const UNCLEAR = /[[\]{}$%]|[*?].*[\\/]|\*[^*]+\*[^*]+\*/;

const smallFile = async (path: string): Promise<string | undefined> => ((await stat(path)).size > MAX_BYTES ? undefined : readFile(path, 'utf8'));

/** The files an `Include` word names, or nothing when that cannot be said (a folder that is there but could not be read, a pattern in a folder's name, brackets, more than two `*`): `~` is the home, a relative one is beside the user's file, and `*` and `?` stand for characters of the file name. */
async function included(word: string, folder: string): Promise<readonly string[] | undefined> {
  const path = word.startsWith('~') ? join(dirname(folder), word.slice(1)) : word;
  const whole = isAbsolute(path) ? path : join(folder, path);

  return UNCLEAR.test(whole) ? undefined : fitting(dirname(whole), basename(whole).replace(/\*+/g, '*'));
}

async function fitting(folder: string, name: string): Promise<readonly string[] | undefined> {
  if (!/[*?]/.test(name)) {
    return [join(folder, name)];
  }
  const fits = new RegExp(`^${name.replace(/[.+^${}()|[\]\\]/g, '\\$&').replaceAll('*', '.*').replaceAll('?', '.')}$`);
  const files = await readdir(folder).catch(noneThere);

  return files?.filter((one) => fits.test(one)).sort((a, b) => a.localeCompare(b)).map((one) => join(folder, one));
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

  /** The literal names; a pattern names no single place. A line that takes names out again (`!`), or holds a word that is neither, is a gap. */
  private name(words: readonly string[], line: string): void {
    const clear = words.every((one) => ALIAS.test(one) || PATTERN.test(one));
    this.partial ||= !clear;
    this.found.push(...words.filter((one) => clear && ALIAS.test(one)).map((alias) => ({ alias, line })));
  }

  private async textOf(path: string): Promise<string> {
    const text = await smallFile(path).catch((error: NodeJS.ErrnoException) => noneThere(error)?.join(''));
    this.partial ||= text === undefined;

    return text ?? '';
  }

  private async include(words: readonly string[], depth: number): Promise<void> {
    const files = await Promise.all(words.map((one) => included(one, this.folder)));
    this.partial ||= files.includes(undefined);
    for (const path of files.flatMap((one) => one ?? [])) {
      await this.of(path, depth);
    }
  }
}

interface Listed {
  readonly names: readonly Named[];
  readonly partial: boolean;
}

/** Every literal name of the user's configuration, each once, at the first line that has it: two lines of one name are one entry for ssh. */
async function everyName(home: string): Promise<Listed> {
  const folder = join(home, '.ssh');
  const names = new Names(folder);
  await names.of(join(folder, 'config'));

  const all = [...new Map([...names.found].reverse().map((one) => [one.alias, one])).values()];

  return { names: all.reverse(), partial: names.partial };
}

/** The names that a match asks ssh about: at most {@link MAX_NAMES}. */
async function namesIn(home: string): Promise<Listed> {
  const { names, partial } = await everyName(home);

  return { names: names.slice(0, MAX_NAMES), partial: partial || names.length > MAX_NAMES };
}

/** The literal `Host` names of the user's own ssh configuration, with the files it includes; none when there is no configuration. */
export const hostNames = async (home: string = homedir()): Promise<ReadonlySet<string>> => new Set((await everyName(home)).names.map((one) => one.alias));

const isSound = (target: SshTarget): boolean => DESTINATION.test(target.destination) && (target.port === undefined || PORT.test(target.port));
const hostOf = (target: SshTarget): string => target.destination.slice(target.destination.indexOf('@') + 1);

const linesOf = (names: readonly Named[]): number => new Set(names.map((one) => one.line)).size;

const onlyLine = (names: readonly Named[]): string | undefined => (linesOf(names) === 1 ? names[0]!.alias : undefined);

/** The matches of ONE press: the configuration is read once and the place of each name is kept; each terminal's target is resolved by itself. */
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
    const alias = partial ? undefined : await this.onlyOneTo(address, names, []);

    return alias === undefined ? undefined : { alias, address };
  }

  private readonly isPlace = async (host: string, address: string, names: readonly Named[]): Promise<boolean> => names.some((one) => one.alias === host) && await this.placeOf(host) === address;

  /** The name of the only line that leads there; nobody as soon as a name could not be resolved (it may lead there too) or a second line leads there. */
  private async onlyOneTo(address: string, names: readonly Named[], same: readonly Named[]): Promise<string | undefined> {
    if (names.length === 0 || linesOf(same) > 1) {
      return onlyLine(same);
    }
    const more = await this.ledTo(address, names.slice(0, AT_ONCE));

    return more === undefined ? undefined : this.onlyOneTo(address, names.slice(AT_ONCE), [...same, ...more]);
  }

  /** The names that lead there, or nothing when one of them could not be resolved. */
  private async ledTo(address: string, names: readonly Named[]): Promise<readonly Named[] | undefined> {
    const places = await Promise.all(names.map((one) => this.placeOf(one.alias)));

    return places.includes(undefined) ? undefined : names.filter((_one, index) => places[index] === address);
  }

  /** Each name is resolved once. */
  private placeOf(alias: string): Promise<string | undefined> {
    const place = this.places.get(alias) ?? aliasAddress(alias, this.resolve);
    this.places.set(alias, place);

    return place;
  }
}
