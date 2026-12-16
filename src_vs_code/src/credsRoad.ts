import { statSync } from 'node:fs';
import { posix, win32 } from 'node:path';
import { isAbsoluteTarget } from './credsMcpClient';
import type { CredsRoad, CredsSpikeFacts } from './credsSpikeFacts';

/**
 * The road to the creds MCP (v2 epoch 4 E2, follow-up a of the spike): where the extension host finds the program that the CredsForDevs extension installed, and
 * what the person is told when it is not there. The spike measured both roads (RESULTS_s1_spike.md rows 1 and 2); this file is that measurement as code.
 *
 * <p>Pure: the platform, the environment, the home folder, the storage folder of this extension and "is this a file" are PORTS, so every road runs in a unit test on any
 * machine. The program is then started by the one client (`credsMcpClient.ts`) through the shared launcher (`processLauncher.ts`): an executable and an argument list, a
 * deadline, the whole tree ended. Nothing here starts a program, reads a key, or opens the vault.</p>
 *
 * <ul>
 * <li><b>Windows host</b> (a local Windows window). The creds extension installs `creds-mcp.exe` into ITS OWN storage folder, `bin\creds-mcp.exe`, which is the sibling of this
 *     extension's storage folder (`globalStorage\&lt;extension id&gt;`): the one place that is right for the stable editor, Insiders and a portable install alike. It is not on the PATH
 *     (the installer says so on purpose), so a bare name would find nothing.</li>
 * <li><b>Remote-WSL host</b> (this host runs inside a distribution). The creds extension runs on the Windows side, so the program here is the LINUX half, `~/.local/bin/creds-mcp`
 *     (`/usr/local/bin` for `install.sh`), which relays to the Windows half. It must be told where the Windows half is: the variable `CREDS_MCP_WINDOWS_BINARY` (a path, not a
 *     secret; measured 2026-12-05: without it `initialize` fails). creds' own lookup (`WslInterop.cs`) takes the variable, else the PATH; so does this file. It does not guess a
 *     `/mnt/c/Users/...` path: that depends on the disk, the user and the automount root.</li>
 * <li><b>Any other Linux host</b>: the same Linux program, no Windows half.</li>
 * </ul>
 */

/** What the road needs of the machine. Every field is a value or a function of one: a test builds them. */
export interface RoadPorts {
  readonly platform: NodeJS.Platform;
  /** The environment of this host: only `WSL_DISTRO_NAME`, `CREDS_MCP_WINDOWS_BINARY` and `PATH` are read. */
  readonly env: Readonly<Record<string, string | undefined>>;
  readonly home: string;
  /** `context.globalStorageUri.fsPath` of this extension; `undefined` when the host has none. */
  readonly storageFolder: string | undefined;
  /** True only for a file (not a folder, not missing). */
  readonly isFile: (path: string) => boolean;
}

/** The road, with the names of the environment the child needs on top of the plan's list; or the sentence that says what to do. */
export type RoadAnswer =
  | { readonly found: true; readonly road: CredsRoad; readonly envNames: readonly string[] }
  | { readonly found: false; readonly sentence: string };

/** The folder of the creds extension in `globalStorage`: its id, in lower case, as the editor names it. */
export const CREDS_EXTENSION_FOLDER = 'remsoftdev.creds-for-devs';

/** The variable the Linux half reads to find the Windows half. */
export const WINDOWS_BINARY_VARIABLE = 'CREDS_MCP_WINDOWS_BINARY';

const INSTALL = 'In VS Code run “Install the MCP Server…” of the CredsForDevs extension';
const WINDOWS_MISSING = `${INSTALL} (on this machine), then refresh the view.`;
const LINUX_MISSING = `${INSTALL}, and choose this Linux system (“Inside WSL”) when it asks where the agent runs; or run its install.sh here. Then refresh the view.`;
const WSL_NEEDS_WINDOWS_HALF =
  `This window runs inside WSL, so the creds MCP is its Linux half, and that half needs the Windows one: set ${WINDOWS_BINARY_VARIABLE} to the full Linux path of the Windows creds-mcp.exe ` +
  '(for example in ~/.vscode-server/server-env-setup, then reload the window), or put creds-mcp.exe on the PATH. ' +
  `${INSTALL} and choose WSL to see the path.`;

const found = (target: string, envNames: readonly string[]): RoadAnswer => ({ found: true, road: { target, args: [] }, envNames });
const missing = (sentence: string): RoadAnswer => ({ found: false, sentence });

function windowsRoad(ports: RoadPorts): RoadAnswer {
  const storage = ports.storageFolder;
  if (storage === undefined || !isAbsoluteTarget(storage, 'win32')) {
    return missing(WINDOWS_MISSING);
  }
  const target = win32.join(win32.dirname(storage), CREDS_EXTENSION_FOLDER, 'bin', 'creds-mcp.exe');

  return ports.isFile(target) ? found(target, []) : missing(WINDOWS_MISSING);
}

/** Whether `creds-mcp.exe` is a file in a folder of the PATH (WSL appends the Windows PATH by default). */
const exeOnPath = (ports: RoadPorts): boolean => (ports.env.PATH ?? '').split(':').some((folder) => posix.isAbsolute(folder) && ports.isFile(posix.join(folder, 'creds-mcp.exe')));

/** The Linux program of creds: the user's `~/.local/bin` (the installer of the extension), then `/usr/local/bin` (`install.sh`). A home that is not absolute is not used. */
function linuxProgram(ports: RoadPorts): string | undefined {
  const own = posix.isAbsolute(ports.home) ? [posix.join(ports.home, '.local', 'bin', 'creds-mcp')] : [];

  return [...own, '/usr/local/bin/creds-mcp'].find((one) => ports.isFile(one));
}

/** Whether the variable names a file of this system: the only way that is measured to reach the Windows half. */
function variableNamesFile(ports: RoadPorts): boolean {
  const windows = ports.env[WINDOWS_BINARY_VARIABLE];

  return windows !== undefined && posix.isAbsolute(windows) && ports.isFile(windows);
}

/** What the Linux half needs of the environment to reach the Windows half (the names to pass on), or `undefined` when it has no way to. */
function windowsHalf(ports: RoadPorts): readonly string[] | undefined {
  if (variableNamesFile(ports)) {
    return [WINDOWS_BINARY_VARIABLE];
  }

  return exeOnPath(ports) ? [] : undefined;
}

/** Whether this host runs inside a WSL distribution (the distribution sets the variable for every process in it). */
const isWsl = (env: RoadPorts['env']): boolean => (env.WSL_DISTRO_NAME ?? '') !== '';

/** A host in WSL; and one whose variable names a file: an editor that came over ssh into a WSL distribution has no WSL_DISTRO_NAME, and the creds MCP knows WSL by the kernel. */
const needsWindowsHalf = (ports: RoadPorts): boolean => isWsl(ports.env) || variableNamesFile(ports);

function linuxRoad(ports: RoadPorts): RoadAnswer {
  const target = linuxProgram(ports);
  if (target === undefined) {
    return missing(LINUX_MISSING);
  }
  const names = needsWindowsHalf(ports) ? windowsHalf(ports) : [];

  return names === undefined ? missing(WSL_NEEDS_WINDOWS_HALF) : found(target, names);
}

/** Finds the creds MCP for the host that `ports` describes. */
export function findCredsRoad(ports: RoadPorts): RoadAnswer {
  return ports.platform === 'win32' ? windowsRoad(ports) : linuxRoad(ports);
}

/** The facts with the road of `answer`: a road adds only its variable name to the environment of the child; a miss keeps no road and carries the cure. The facts given are not changed. */
export function factsWithRoad(facts: CredsSpikeFacts, answer: RoadAnswer): CredsSpikeFacts {
  return answer.found
    ? { ...facts, road: answer.road, envNames: [...facts.envNames, ...answer.envNames] }
    : { ...facts, road: undefined, roadSentence: answer.sentence };
}

/** The real "is this a file". */
export function isFileOnDisk(path: string): boolean {
  try {
    return statSync(path).isFile();
  } catch {
    return false;
  }
}

/** The ports of the host this code runs on. `storageFolder` is `context.globalStorageUri.fsPath`. */
export function hostRoadPorts(storageFolder: string | undefined, home: string): RoadPorts {
  return { platform: process.platform, env: process.env, home, storageFolder, isFile: isFileOnDisk };
}
