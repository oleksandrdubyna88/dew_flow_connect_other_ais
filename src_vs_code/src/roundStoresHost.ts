/**
 * The ways to the databases of rounds that this window has (issue #1256): the local `coai-mcp` in a named folder, the WSL distros, and the servers in the open terminals. No import of `vscode`: what the editor knows comes in.
 */
import { realpath } from 'node:fs/promises';
import { serverNames, type OpenTerminal } from './gateRoadServers';
import type { GateRoad, SideCall } from './gateSides';
import { RoundStores, type StorePorts } from './roundStores';
import type { StoreRun } from './roundStoreRead';
import { capture, type CaptureOptions } from './versionProbe';

/**
 * The `coai-mcp` of this side, started with the folder that is named and no other, or — with none — as the AI client starts it: without the folder of this window's own setting.
 *
 * <p>With a folder the side is taken out of the environment: a resolved folder already has it in its path.</p>
 */
export const localRun = (executable: () => string | undefined, folder?: string): StoreRun => async (args, call) => {
  const program = executable();

  return program === undefined
    ? { code: -1, output: '', why: 'coai-mcp is not installed on this side' }
    : capture(program, args, false, call.ms, undefined, folder === undefined ? undefined : { COAI_DATA_DIR: folder }, call.input ?? '', optionsFor(call, folder));
};

const optionsFor = ({ maxBytes }: SideCall, folder: string | undefined): CaptureOptions => ({ maxStdoutBytes: maxBytes, killTree: true, ...(folder === undefined ? {} : { withoutEnv: ['COAI_DATA_SIDE'] }) });

const real = (path: string): Promise<string> => realpath(path).catch(() => path);

/** One folder under two names is one folder: a link, a mapped drive, another spelling. */
export const samePlace = async (one: string, other: string): Promise<boolean> => {
  const [a, b] = await Promise.all([real(one), real(other)]);

  return process.platform === 'win32' ? a.toLowerCase() === b.toLowerCase() : a === b;
};

export interface HostWays extends Pick<StorePorts, 'here' | 'ownFolder' | 'roads' | 'seen' | 'kept' | 'since'> {
  readonly executable: () => string | undefined;
  readonly terminals: () => readonly OpenTerminal[];
  readonly servers: GateRoad;
}

export const roundStoresOf = ({ executable, terminals, servers, ...ways }: HostWays, landed: () => void): RoundStores =>
  new RoundStores({
    ...ways,
    claude: localRun(executable),
    inFolder: (folder) => localRun(executable, folder),
    samePlace,
    servers: { names: () => serverNames(terminals()), road: servers },
  }, landed);
