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
  readonly creds: (tool: string, args: Readonly<Record<string, string>>) => Promise<CredsOutcome>;
  /** The seams of the tests: ssh itself, `ssh -G`, and the home folder with the configuration. */
  readonly ssh?: (args: readonly string[], call: SideCall) => Promise<SideRun>;
  readonly resolve?: SshResolve;
  readonly home?: string;
}

const realSsh = (args: readonly string[], call: SideCall): Promise<SideRun> => {
  const exe = sshExecutable();

  return capture(exe.path, args, false, call.ms, undefined, undefined, call.input ?? '', { cwd: exe.cwd, maxStdoutBytes: call.maxBytes, killTree: true });
};

const answerless = (why: string): SideRun => ({ code: -1, output: '', why });
const REFUSED = answerless('the call was refused');

// ---- the servers of the open terminals

/** A server that is open in a terminal. */
interface Open {
  /** The terminal's title without creds' prefix. */
  readonly title: string;
  /** Where its own ssh goes, when its words say it for certain. */
  readonly target: SshTarget | undefined;
}

const SESSION = / \[[^\]]*\]$/;
const nameOf = (one: Open): string => one.title.replace(SESSION, '');

/** Where creds' own ssh of a session goes: `ssh … [-p port] … -- user@host '<tmux …>'`, and no word before the target that could send it elsewhere. */
function targetOf(started: { readonly shellPath?: unknown; readonly shellArgs?: unknown }): SshTarget | undefined {
  const words: readonly unknown[] = Array.isArray(started.shellArgs) ? started.shellArgs : [];
  const [dash, destination] = words.slice(-3);
  const before = words.slice(0, -3);
  const ports = portsOf(before);
  const certain = [PROGRAM.test(String(started.shellPath)), dash === '--', typeof destination === 'string', onlyCredsWords(before), ports.length < 2].every(Boolean);

  return certain ? { destination: String(destination), port: ports.map(String)[0] } : undefined;
}

const openServers = (terminals: readonly OpenTerminal[]): readonly Open[] =>
  terminals.filter((one) => !one.ended && one.name.startsWith(TITLE_PREFIX)).map((one) => ({ title: one.name.slice(TITLE_PREFIX.length), target: targetOf(one.creationOptions) }));

/** One text for one place; the same for a terminal's words and for an entry of creds. */
const placeKey = (target: SshTarget): string => `${target.destination}:${target.port ?? '22'}`;
const keyOf = (one: Open): string => (one.target === undefined ? `title:${nameOf(one)}` : placeKey(one.target));

/** Each server once, in the order of the terminals. */
const once = (all: readonly Open[]): readonly Open[] => [...new Map([...all].reverse().map((one) => [keyOf(one), one])).values()].reverse();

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

const askCreds = (ports: ServersPorts, tool: string, args: Readonly<Record<string, string>>): Promise<CredsOutcome> =>
  ports.creds(tool, args).catch((): CredsOutcome => ({ kind: 'refused', error: 'the creds client could not be started', hint: '' }));

/** The entries that creds opened to agents; this list opens no window. Or why there is none. */
async function entriesOf(ports: ServersPorts): Promise<readonly Entry[] | string> {
  const outcome = await askCreds(ports, 'creds_list', {});
  if (outcome.kind !== 'ok') {
    return refusalOf(outcome);
  }

  return Array.isArray(outcome.body) ? outcome.body.flatMap(entryOf) : 'the list of creds could not be read';
}

/** The one entry that the terminal is of: its title fits, and so does its address where the terminal says one. */
function entryFor(one: Open, entries: readonly Entry[]): Entry | undefined {
  const session = one.title.slice(nameOf(one).length);
  const { target } = one;
  const there = target === undefined ? entries : entries.filter((entry) => entry.place === placeKey(target));
  const claims = there.flatMap((entry) => [...new Set([entry.name, `${entry.name}${session}`])].map((terminal) => ({ terminal, folder: entry.folder, hostEntryId: entry.id, entry })));

  return uniqueTitleMatch(`${TITLE_PREFIX}${one.title}`, claims, [])?.entry;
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

const NO_CHANGES: readonly string[] = ['-o', 'UpdateHostKeys=no', '-o', 'PermitLocalCommand=no'];

/** Plain ssh to an alias of the configuration. The alias must still lead where it led when it was matched: the person may have changed the file since. */
function overSsh(match: SshMatch, { ssh = realSsh, resolve = realResolve }: ServersPorts): GateSide['run'] {
  return async (args, call) => {
    const line = lineOf(args);
    if (line === undefined) {
      return REFUSED;
    }

    return await aliasAddress(match.alias, resolve) === match.address
      ? withSshWords(await ssh([...SSH_OPTIONS, ...NO_CHANGES, '--', match.alias, line], call))
      : answerless('its entry in the SSH configuration has changed; look for gate files again');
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
  const stderr = text(said['stderr']);
  const exit = /^coai-exit:(\d{1,3})\s*$/m.exec(stderr)?.[1];

  return exit === undefined ? notRun(said, stderr) : { ...contentOf(said, maxBytes, Number(exit)), stderrTail: stderr.replace(/^coai-exit:.*$/m, '') };
}

/** The command did not come to its end there: creds stopped it, or its ssh could not connect. */
const notRun = (said: Readonly<Record<string, unknown>>, stderrTail: string): SideRun =>
  (said['timedOut'] === true ? answerless('it did not answer in time') : withSshWords({ code: Number(said['exitCode'] ?? -1), output: '', stderrTail }));

/** A cut answer never unpacks, so a page is whole or not shown. */
function contentOf(said: Readonly<Record<string, unknown>>, maxBytes: number, code: number): SideRun {
  try {
    return { code, output: gunzipSync(Buffer.from(text(said['stdout']), 'base64'), { maxOutputLength: maxBytes }).toString('utf8') };
  } catch {
    return answerless(said['stdoutTruncated'] === true ? 'its answer was too large' : 'its answer could not be read');
  }
}

function throughCreds(entry: Entry, ports: ServersPorts): GateSide['run'] {
  return async (args, call) => {
    const command = lineOf(args, packed(call.input));
    if (command === undefined) {
      return REFUSED;
    }

    return command.length > CREDS_COMMAND_MAX ? answerless('the note is too long for the way through CredsForDevs; shorten it and send again') : exec(entry, command, call, ports);
  };
}

async function exec(entry: Entry, command: string, call: SideCall, ports: ServersPorts): Promise<SideRun> {
  const outcome = await askCreds(ports, 'creds_exec', { entry: entry.id, command });

  return outcome.kind === 'ok' ? unpacked(outcome.body, call.maxBytes) : answerless(refusalOf(outcome));
}

// ---- the road

const SERVER = { key: 'server', label: 'Servers' } as const;

const sideOf = (one: Open, label: string, run: GateSide['run']): GateSide => ({ key: `${SERVER.key}:${keyOf(one)}`, label, run });

/** A server that creds must be asked for, as its entry, or as the reason why nobody can ask it. */
function credsSide(one: Open, entries: readonly Entry[] | string, ports: ServersPorts): { readonly side: GateSide; readonly entry?: Entry } {
  const entry = typeof entries === 'string' ? undefined : entryFor(one, entries);
  if (entry !== undefined) {
    return { side: sideOf(one, entry.name, throughCreds(entry, ports)), entry };
  }
  const why = typeof entries === 'string' ? entries : 'creds lists no entry that is this server for certain';

  return { side: sideOf(one, nameOf(one), () => Promise.resolve(answerless(why))) };
}

/** Two servers may have one name: then each says its place too. */
const toldApart = (sides: readonly GateSide[]): readonly GateSide[] =>
  sides.map((one) => (sides.filter((other) => other.label === one.label).length === 1 ? one : { ...one, label: `${one.label} (${one.key.slice(SERVER.key.length + 1).replace(/^title:/, '')})` }));

/** The servers that only creds reaches. */
async function credsSides(open: readonly Open[], places: ReadonlySet<string>, ports: ServersPorts): Promise<readonly GateSide[]> {
  if (open.length === 0) {
    return [];
  }
  const entries = await entriesOf(ports);
  const found = open.map((one) => ({ one, ...credsSide(one, entries, ports) }));

  return found.filter(({ one, entry }, index) => one.target !== undefined || !isThere(entry, places, found.slice(0, index))).map(({ side }) => side);
}

/** Whether the entry of a terminal that does not say its place is a server that is asked already. */
const isThere = (entry: Entry | undefined, places: ReadonlySet<string>, before: readonly { readonly entry?: Entry }[]): boolean =>
  entry !== undefined && (places.has(entry.place) || before.some((one) => one.entry?.id === entry.id));

export function serversRoad(ports: ServersPorts): GateRoad {
  return {
    name: SERVER,
    onRequest: true,
    sides: async () => {
      const open = once(openServers(ports.terminals()));
      const config = new SshConfig(ports.resolve, ports.home);
      const matched = await Promise.all(open.map(async (one) => ({ one, match: one.target === undefined ? undefined : await config.match(one.target) })));
      const direct = matched.flatMap(({ one, match }) => (match === undefined ? [] : [sideOf(one, nameOf(one), overSsh(match, ports))]));
      const places = new Set(open.flatMap((one) => (one.target === undefined ? [] : [placeKey(one.target)])));

      return toldApart([...direct, ...await credsSides(matched.filter(({ match }) => match === undefined).map(({ one }) => one), places, ports)]);
    },
  };
}
