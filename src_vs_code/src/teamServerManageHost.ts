import type { ProbeResult } from './claudeModels';
import { coaiDataDir } from './dataDir';
import { type ModelChoice, modelsFor, type Runtime, RUNTIMES } from './models';
import { changeCli, saveModels } from './teamManageApi';
import type { ServerResult } from './teamServerApi';
import { readToken } from './teamServerAuth';
import { type ManageDeps, TeamServerManage } from './teamServerManage';
import type { TeamServer } from './teamServers';
import { REAL_TIMERS } from './unrefTimers';

/** What this PC knows of the vendors' models, as the last render had it. */
export interface KnownModels {
  readonly codex: readonly ModelChoice[];
  readonly agy: readonly ModelChoice[];
  readonly claude: ProbeResult | undefined;
}

export const NO_MODELS: KnownModels = { codex: [], agy: [], claude: undefined };

export interface ManagePorts extends Pick<ManageDeps, 'catalog' | 'amend' | 'refresh' | 'newest' | 'showing' | 'repaint'> {
  readonly server: (serverId: string) => TeamServer | undefined;
  readonly models: () => KnownModels;
}

/** `agy` lists models of other vendors too. A Team server refuses those for antigravity (`VendorRouting.cs`), so they are not suggested. */
const OWN_ON_AGY = /^(gemini|gpt-?oss)(-|\.|\d|$)/i;

const isOwn = (runtime: string, model: string): boolean => runtime !== 'antigravity' || OWN_ON_AGY.test(model);

/** The names this PC knows for one CLI, to tick in place of typing. */
export function knownModels(runtime: string, { codex, agy, claude }: KnownModels): readonly string[] {
  const named = RUNTIMES.find((one): one is Runtime => one === runtime);

  return named === undefined ? [] : modelsFor(named, codex, '', undefined, agy, [], claude).map((one) => one.id).filter((model) => isOwn(runtime, model));
}

const NOT_SIGNED_IN = { ok: false, status: 401, contract: undefined, message: 'this side is not signed in there' } as const;

/** {@link TeamServerManage} with the real requests: each reads the token this side holds at the moment of the press. */
export function teamServerManage(ports: ManagePorts): TeamServerManage {
  const withToken = async <T>(serverId: string, send: (url: string, token: string) => Promise<ServerResult<T>>): Promise<ServerResult<T>> => {
    const server = ports.server(serverId);
    const token = server === undefined ? '' : await readToken(coaiDataDir(), server.url);

    return server === undefined || token.length === 0 ? NOT_SIGNED_IN : send(server.url, token);
  };

  return new TeamServerManage({
    ...ports,
    save: (serverId, save) => withToken(serverId, (url, token) => saveModels(url, token, save)),
    change: (serverId, runtime, change) => withToken(serverId, (url, token) => changeCli(url, token, runtime, change)),
    known: (runtime) => knownModels(runtime, ports.models()),
    timers: REAL_TIMERS,
    now: () => Date.now(),
  });
}
