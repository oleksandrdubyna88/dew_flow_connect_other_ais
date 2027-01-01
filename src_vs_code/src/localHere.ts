// What this window is for the local road of the sessions (issue #1167): the sessions module and the gate panel ask it alike.
import { createHash } from 'node:crypto';
import { homedir, hostname, userInfo } from 'node:os';
import * as vscode from 'vscode';
import { system32 } from './processLauncher';
import { LOCAL_DISTRO_CLASS } from './sessionLocalId';
import type { LocalHere, LocalWindow } from './sessionsLocal';

/** 8 hex digits of a hash: what a local id keeps of the machine id and the host name (`sessionLocalId.ts`). */
const digest = (text: string): string => createHash('sha256').update(text).digest('hex').slice(0, 8);

/** The kind of this window: Windows, a WSL distro (its own `WSL_DISTRO_NAME`), or another Linux or macOS. */
function localWindowOf(): LocalWindow {
  if (process.platform === 'win32') {
    return { kind: 'windows', system32: system32() };
  }
  const distro = process.env['WSL_DISTRO_NAME'] ?? '';

  return LOCAL_DISTRO_CLASS.test(distro) ? { kind: 'wsl', distro } : { kind: 'unix' };
}

/** The OS user of this window, when it is not a Windows window (a WSL distro's user is not known from Windows). */
function ownUser(): string | undefined {
  try {
    return process.platform === 'win32' ? undefined : userInfo().username;
  } catch {
    return undefined;
  }
}

/** What this window is for the local road: the editor's machine id (the same in a Windows window and in a WSL window of that PC) and the host name, both hashed; the shown host name; the window; home; user. */
export function localHereOf(): LocalHere {
  const full = hostname();
  const shown = (full.split('.')[0] ?? '').replace(/[^\w-]/gu, '').slice(0, 63);

  return { machine: digest(vscode.env.machineId), host: digest(full), hostLabel: shown === '' ? 'this PC' : shown, window: localWindowOf(), home: homedir(), user: ownUser() };
}
