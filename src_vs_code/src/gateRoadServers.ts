/**
 * The road of the gate files to the servers that are open in this window's terminals (issue #1218). It is `onRequest`: the person's press of ⟳ asks them, one after another, and nothing else does.
 *
 * <p><b>Which servers.</b> The open terminals of CredsForDevs. A session's terminal runs creds' ssh as its own process, so the words it was started with say where it goes. A plain Connect terminal, and one through a jump
 * host, do not say it for certain: they are found by their title in the list of creds, and go through creds.</p>
 *
 * <p><b>Which way.</b> A place that the operating system's own SSH configuration leads to, matched exactly (`sshConfigMatch.ts`), is asked with plain ssh, which never asks the person anything. Any other one goes through
 * `creds_exec`, and creds shows its usual window. coai holds no consent of its own.</p>
 *
 * <p>No import of `vscode`: the terminals and creds are ports.</p>
 */
import { gunzipSync } from 'node:zlib';
import { TITLE_PREFIX, uniqueTitleMatch } from './credsSessionContract';
import type { CredsOutcome } from './credsMcpWire';
import { type GateRoad, type GateSide, lastLineOf, type SideCall, sideCommand, SIDE_SCRIPT, type SideRun } from './gateSides';
import type { GateSideName } from './gatesList';
import { onlyCredsWords, portsOf, PROGRAM } from './pasteImage';
import { shQuoted } from './remoteScript';
import { SSH_OPTIONS, sshExecutable } from './remoteSsh';
import { addressOf } from './sessionsController';
import { aliasAddress, realResolve, SshConfig, type SshMatch, type SshResolve, type SshTarget } from './sshConfigMatch';
import { capture } from './versionProbe';

/** A terminal of this window, as far as this module reads it. */
export interface OpenTerminal {
  readonly name: string;
  /** Its process ended: the tab is only what is left of it. */
  readonly ended: boolean;
  readonly creationOptions: object;
}

export interface ServersPorts {
  readonly terminals: () => readonly OpenTerminal[];
  /** One call of creds. `before` is asked right before it is sent, which may be minutes later when another dialog stands: its sentence says why it may not be sent. */
  readonly creds: (tool: string, args: Readonly<Record<string, string>>, before?: () => Promise<string | undefined>) => Promise<CredsOutcome>;
  /** The seams of the tests: ssh itself, `ssh -G`, and the home folder with the configuration. */
  readonly ssh?: (args: readonly string[], call: SideCall) => Promise<SideRun>;
  readonly resolve?: SshResolve;
  readonly home?: string;
}

const realSsh = (args: readonly string[], call: SideCall): Promise<SideRun> => {
  const exe = sshExecutable();

  return capture(exe.path, args, false, call.ms, call.stop, undefined, call.input ?? '', { cwd: exe.cwd, maxStdoutBytes: call.maxBytes, killTree: true });
};

const answerless = (why: string): SideRun => ({ code: -1, output: '', why });
const REFUSED = answerless('the call was refused');

// ---- the servers of the open terminals

/** A server that is open in a terminal. */
interface Open {
  /** The title of its terminal without creds' prefix; of each of its terminals, when they say one place under several names. */
  readonly title: string;
  readonly titles: readonly string[];
  /** Where its own ssh goes, when its words say it for certain. */
  readonly target: SshTarget | undefined;
  /** Its own ssh runs here, but with words that may lead elsewhere (a jump host): an equal address is no proof of the same server. */
  readonly elsewhere: boolean;
}

const SESSION = / \[[^\]]*\]$/;
const nameIn = (title: string): string => title.replace(SESSION, '');
const nameOf = (one: Open): string => nameIn(one.title);

const startsSsh = (started: { readonly shellPath?: unknown }): boolean => PROGRAM.test(String(started.shellPath));

/** Where creds' own ssh of a session goes: `ssh … [-p port] … -- user@host '<tmux …>'`, and no word before the target that could send it elsewhere. */
function targetOf(started: { readonly shellPath?: unknown; readonly shellArgs?: unknown }): SshTarget | undefined {
  const words: readonly unknown[] = Array.isArray(started.shellArgs) ? started.shellArgs : [];
  const [dash, destination] = words.slice(-3);
  const before = words.slice(0, -3);
  const ports = portsOf(before);
  const certain = [startsSsh(started), dash === '--', typeof destination === 'string', onlyCredsWords(before), ports.length < 2].every(Boolean);

  return certain ? { destination: String(destination), port: ports.map(String)[0] } : undefined;
}

/** Where a terminal of creds goes, `user@host:port`, when the words that it was started with say it for certain. */
export function terminalPlace(started: object): string | undefined {
  const target = targetOf(started);

  return target === undefined ? undefined : placeKey(target);
}

const openServers = (terminals: readonly OpenTerminal[]): readonly Open[] =>
  terminals.filter((one) => !one.ended && one.name.startsWith(TITLE_PREFIX)).map((one) => {
    const target = targetOf(one.creationOptions);

    const title = one.name.slice(TITLE_PREFIX.length);

    return { title, titles: [title], target, elsewhere: target === undefined && startsSsh(one.creationOptions) };
  });

/** One text for one place; the same for a terminal's words and for an entry of creds. */
const placeKey = (target: SshTarget): string => `${target.destination}:${target.port ?? '22'}`;
const keyOf = (one: Open): string => (one.target === undefined ? `title:${nameOf(one)}` : placeKey(one.target));

/** Each server once, in the order of the terminals. Two terminals of one title that do not say their place are one: the title is all that is known of either. */
const once = (all: readonly Open[]): readonly Open[] =>
  all.filter((one, index) => all.findIndex((other) => keyOf(other) === keyOf(one)) === index).map((one) => ({ ...one, titles: all.filter((other) => keyOf(other) === keyOf(one)).map((other) => other.title) }));

/** A server of the open terminals: where it is, or `title:<name>` when its terminal does not say, and how a person calls it. */
export interface OpenServer {
  readonly key: string;
  readonly label: string;
}

/** The servers that are open in the terminals, each place once: nothing is asked for it. Two places of one name say their place too. */
export function openPlaces(terminals: readonly OpenTerminal[]): readonly OpenServer[] {
  const all = once(openServers(terminals)).map((one) => ({ key: keyOf(one), label: nameOf(one), target: one.target }));

  return all.map(({ key, label, target }) => ({ key, label: target !== undefined && all.filter((other) => other.label === label).length > 1 ? `${label} (${key})` : label }));
}

/** Whether a side that the road found is that server. A title says it only of a side that was found by its title: another server may have the same name. */
export const isPlace = ({ key }: OpenServer, { server }: GateSide): boolean =>
  [server?.place, titleKey(server?.title)].includes(key);
const titleKey = (title: string | undefined): string | undefined => (title === undefined ? undefined : `title:${title}`);

// ---- the entries of creds

interface Entry {
  readonly id: string;
  readonly name: string;
  readonly folder: string;
  readonly place: string;
}

const text = (value: unknown): string => (typeof value === 'string' ? value : '');

function entryOf(raw: unknown): Entry[] {
  const one = Object(raw) as Record<string, unknown>;
  const address = one['kind'] === 'ssh' ? addressOf(one) : undefined;

  return address === undefined || text(one['id']) === '' ? [] : [{ id: text(one['id']), name: text(one['name']), folder: text(one['folder']), place: placeKey({ destination: address.destination, port: String(address.port) }) }];
}

/** The first sentence of what creds said, without its full stop: the list has one line for it. */
const short = (said: string): string => said.replace(/\p{Cc}/gu, ' ').split(/\.\s/, 1)[0]!.trim().replace(/\.$/, '').slice(0, 200);

const refusalOf = (outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): string => short(outcome.kind === 'refused' ? outcome.error : outcome.sentence);

const askCreds = (ports: ServersPorts, ...call: Parameters<ServersPorts['creds']>): Promise<CredsOutcome> =>
  ports.creds(...call).catch((): CredsOutcome => ({ kind: 'refused', error: 'the creds client could not be started', hint: '' }));

/** The entries that creds opened to agents; this list opens no window. Or why there is none. */
async function entriesOf(ports: ServersPorts): Promise<readonly Entry[] | string> {
  const outcome = await askCreds(ports, 'creds_list', {});
  if (outcome.kind !== 'ok') {
    return refusalOf(outcome);
  }

  return Array.isArray(outcome.body) ? outcome.body.flatMap(entryOf) : 'the list of creds could not be read';
}

/** The one entry that the server's terminal is of: its title fits, and so does its address where the terminal says one. */
const entryFor = (one: Open, entries: readonly Entry[]): Entry | undefined => one.titles.flatMap((title) => entryOfTitle(title, one.target, entries) ?? [])[0];

function entryOfTitle(title: string, target: SshTarget | undefined, entries: readonly Entry[]): Entry | undefined {
  const session = title.slice(title.replace(SESSION, '').length);
  const there = target === undefined ? entries : entries.filter((entry) => entry.place === placeKey(target));
  const claims = there.flatMap((entry) => [...new Set([entry.name, `${entry.name}${session}`])].map((terminal) => ({ terminal, folder: entry.folder, hostEntryId: entry.id, entry })));

  return uniqueTitleMatch(`${TITLE_PREFIX}${title}`, claims, [])?.entry;
}

// ---- the two ways

/** The remote command line: the fixed script on one line, quoted for the login shell, and the checked words after it. */
function lineOf(args: readonly string[], around: (script: string) => string = (script) => script): string | undefined {
  const words = sideCommand(args)?.slice(3);

  return words === undefined ? undefined : `/bin/sh -c ${shQuoted(around(SIDE_SCRIPT.replaceAll('\n', '; ')))} ${words.join(' ')}`;
}

/** ssh's own exit: it could not connect, sign in, or trust the host. */
const EX_SSH = 255;
const withSshWords = (run: SideRun): SideRun => (run.code === EX_SSH ? { ...run, why: short(lastLineOf(run.stderrTail ?? '')) || 'ssh could not connect' } : run);

const CALL_OPTIONS: readonly string[] = [...SSH_OPTIONS, '-o', 'UpdateHostKeys=no', '-o', 'PermitLocalCommand=no'];

/** Plain ssh to an alias of the configuration. With this very command the alias must still lead where it led when it was matched: the person may have changed the file since. */
function overSsh(match: SshMatch, { ssh = realSsh, resolve = realResolve }: ServersPorts): GateSide['run'] {
  return async (args, call) => {
    const line = lineOf(args);
    if (line === undefined) {
      return REFUSED;
    }

    return await aliasAddress(match.alias, resolve, CALL_OPTIONS, [line]) === match.address
      ? withSshWords(await ssh([...CALL_OPTIONS, '--', match.alias, line], call))
      : answerless('its entry in the SSH configuration leads elsewhere now; look for gate files again');
  };
}

/** creds takes a command of this length at most. */
const CREDS_COMMAND_MAX = 8000;
const EXIT = 'coai-exit:';

/**
 * The same call for `creds_exec`, which gives the command no stdin and cuts an answer at 256 KB, below the size a gate page may have. So the note travels as base64 in the command, and the answer comes packed, with the exit
 * code as the last line of stderr.
 */
const packed = (input: string | undefined) => (script: string): string =>
  `{ ${input === undefined ? '' : `printf %s ${Buffer.from(input, 'utf8').toString('base64')} | base64 -d | `}( ${script} ); echo ${EXIT}$? >&2; } | gzip -c | base64`;

function unpacked(body: unknown, maxBytes: number): SideRun {
  const said = Object(body) as Record<string, unknown>;
  const cut = CUTS.find(([flag]) => said[flag] === true);

  return cut === undefined ? endedWell(said, text(said['stderr']), maxBytes) : answerless(cut[1]);
}

/** What creds says of a call that it stopped: whatever came of it is not an answer. */
const CUTS: readonly (readonly [string, string])[] = [['timedOut', 'it did not answer in time'], ['stdoutTruncated', 'its answer was too large']];

/** An exit of 0 without its exit line is no success: nobody knows how the server's own call ended. */
const failureOf = (exit: unknown): number => Number(exit) || -1;

/** Only as the very last line. */
const EXIT_LINE = /(?:^|\n)coai-exit:(\d{1,3})\s*$/;

/** With no exit line at the end the command did not come to its end there: ssh could not connect, or a program is missing. */
function endedWell(said: Readonly<Record<string, unknown>>, stderr: string, maxBytes: number): SideRun {
  const exit = EXIT_LINE.exec(stderr)?.[1];

  return exit === undefined
    ? withSshWords({ code: failureOf(said['exitCode']), output: '', stderrTail: stderr })
    : { ...contentOf(said, maxBytes, Number(exit)), stderrTail: stderr.replace(EXIT_LINE, '') };
}

/** An answer unpacks whole or not at all. */
function contentOf(said: Readonly<Record<string, unknown>>, maxBytes: number, code: number): SideRun {
  try {
    return { code, output: gunzipSync(Buffer.from(text(said['stdout']), 'base64'), { maxOutputLength: maxBytes }).toString('utf8') };
  } catch {
    return answerless('its answer could not be read');
  }
}

/** How much of the person's text has to go: in base64 four characters are three bytes, and a letter may be more than one. */
function tooLong(over: number, input: string): string {
  const letters = Math.ceil(over * 0.75 * (input.length / Math.max(1, Buffer.byteLength(input, 'utf8'))));

  return `what you wrote is too long for the way through CredsForDevs; shorten it by ${letters} characters and send again`;
}

function throughCreds(entry: Entry, ports: ServersPorts): GateSide['run'] {
  return async (args, call) => {
    const command = lineOf(args, packed(call.input));
    if (command === undefined) {
      return REFUSED;
    }

    return command.length > CREDS_COMMAND_MAX ? answerless(tooLong(command.length - CREDS_COMMAND_MAX, call.input ?? '')) : exec(entry, command, call, ports);
  };
}

async function exec(entry: Entry, command: string, call: SideCall, ports: ServersPorts): Promise<SideRun> {
  const outcome = await askCreds(ports, 'creds_exec', { entry: entry.id, command }, () => changedSince(entry, ports));

  return outcome.kind === 'ok' ? unpacked(outcome.body, call.maxBytes) : answerless(refusalOf(outcome));
}

/** The entry must still lead where it led when it was found: the person may have edited it since, and a note is for one server. The list opens no window. */
async function changedSince(entry: Entry, ports: ServersPorts): Promise<string | undefined> {
  const now = await entriesOf(ports);
  if (typeof now === 'string') {
    return now;
  }

  return now.some((one) => one.id === entry.id && one.place === entry.place) ? undefined : 'its entry in CredsForDevs has changed; look for gate files again';
}

// ---- the road

const SERVER = { key: 'server', label: 'Servers' } as const;

/** The key names the PLACE, so a file, or a panel that is still open, never belongs to another server that has the same name now. */
const sideOf = (key: string, label: string, run: GateSide['run'], one: Open, entry?: Entry): GateSide =>
  ({ key: `${SERVER.key}:${key}`, label, run, server: { ...(entry === undefined ? { names: namesIn(one), ...placed(placeOf(one)) } : { names: [...new Set([...namesIn(one), titleOf(entry)])], place: entry.place, entry: entry.id }), ...titled(one) } });

const placeOf = (one: Open): string | undefined => (one.target === undefined ? undefined : placeKey(one.target));
const titled = (one: Open): { readonly title?: string } => (one.target === undefined ? { title: nameOf(one) } : {});
const placed = (place: string | undefined): { readonly place?: string } => (place === undefined ? {} : { place });

const namesIn = (one: Open): readonly string[] => [...new Set(one.titles.map(nameIn))];

/** How creds titles a terminal of this entry. Another terminal of the same server may have it while this one is called otherwise. */
const titleOf = ({ folder, name }: Entry): string => (folder === '' ? name : `${folder} / ${name}`);

const unasked = (one: Open, why: string): GateSide => sideOf(keyOf(one), nameOf(one), () => Promise.resolve(answerless(why)), one);

/** creds could not be read: the server keeps its key of the last press, so its files stay beside the reason. A terminal that says its place has the same key always. */
const unlisted = (one: Open, why: string, last: ReadonlyMap<string, GateSide>): GateSide => ({ ...unasked(one, why), ...named(one.target === undefined ? last.get(one.title) : undefined) });
const named = (side: GateSide | undefined): Partial<GateSideName> => (side === undefined ? {} : { key: side.key, label: side.label });

/** A server that creds must be asked for, as its entry, or as the reason why nobody can ask it. */
function credsSide(one: Open, entries: readonly Entry[] | string, ports: ServersPorts, last: ReadonlyMap<string, GateSide>): { readonly side: GateSide; readonly entry?: Entry } {
  const entry = typeof entries === 'string' ? undefined : entryFor(one, entries);
  if (entry === undefined) {
    return { side: typeof entries === 'string' ? unlisted(one, entries, last) : unasked(one, 'creds lists no entry that is this server for certain') };
  }

  return { side: { ...sideOf(entryKey(one, entry), entry.name, throughCreds(entry, ports), one, entry), textOnly: true }, entry };
}

/** A terminal that does not say its place is known by its entry, and by where that one leads. */
const entryKey = (one: Open, entry: Entry): string => (one.target === undefined ? `${entry.place} ${entry.id}` : keyOf(one));

/** Whether the titles of two servers can be the same. */
const oneName = (one: GateSide, other: GateSide): boolean => one !== other && namesOf(one).some((name) => namesOf(other).includes(name));
const namesOf = (side: GateSide): readonly string[] => side.server?.names ?? [];

const withShared = (sides: readonly GateSide[]): readonly GateSide[] =>
  sides.map((one) => (sides.some((other) => oneName(one, other)) ? { ...one, server: { ...one.server!, shared: true as const } } : one));

/** Two servers may have one name: then each says its place too. */
const toldApart = (sides: readonly GateSide[]): readonly GateSide[] =>
  withShared(sides).map((one) => (sides.filter((other) => other.label === one.label).length === 1 ? one : { ...one, label: `${one.label} (${one.key.split(' ', 1)[0]!.replace(/^server:/, '')})` }));

/** The servers that only creds reaches. */
async function credsSides(open: readonly Open[], places: ReadonlySet<string>, ports: ServersPorts, last: Map<string, GateSide>): Promise<readonly GateSide[]> {
  if (open.length === 0) {
    return [];
  }
  const entries = await entriesOf(ports);
  const found = open.map((one) => ({ one, ...credsSide(one, entries, ports, last) }));
  found.forEach(({ one, side }) => { last.set(one.title, side); });

  return found.filter((each, index) => !(each.one.target === undefined ? isThere(each, places, found.filter((other, at) => at < index || other.one.target !== undefined)) : isCovered(each, found))).map(({ side }) => side);
}

interface Found {
  readonly one: Open;
  readonly entry?: Entry;
}

/** Whether the entry of a terminal that does not say its place is a server that is asked already: directly, or through an entry. */
const isThere = ({ one, entry }: Found, places: ReadonlySet<string>, others: readonly Found[]): boolean =>
  entry !== undefined && ((!one.elsewhere && places.has(entry.place)) || others.some((other) => other.entry?.id === entry.id));

/** Whether a terminal that says its place, but has no entry, is a server that another terminal's entry reads. */
const isCovered = ({ one, entry }: Found, all: readonly Found[]): boolean => entry === undefined && all.some((other) => !other.one.elsewhere && other.entry?.place === keyOf(one));

export function serversRoad(ports: ServersPorts): GateRoad {
  /** The side of each title as the last press found it. */
  const last = new Map<string, GateSide>();

  return {
    name: SERVER,
    onRequest: true,
    sides: async () => {
      const open = once(openServers(ports.terminals()));
      const config = new SshConfig(ports.resolve, ports.home);
      const matched = await Promise.all(open.map(async (one) => ({ one, match: one.target === undefined ? undefined : await config.match(one.target) })));
      const direct = matched.flatMap(({ one, match }) => (match === undefined ? [] : [sideOf(`${keyOf(one)} ${match.address}`, nameOf(one), overSsh(match, ports), one)]));
      const places = new Set(matched.flatMap(({ one, match }) => (match === undefined ? [] : [keyOf(one)])));

      return toldApart([...direct, ...await credsSides(matched.filter(({ match }) => match === undefined).map(({ one }) => one), places, ports, last)]);
    },
  };
}
