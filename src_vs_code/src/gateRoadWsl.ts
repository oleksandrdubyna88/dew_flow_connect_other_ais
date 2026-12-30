/**
 * The road of the gate files to the running WSL distros of this PC (issue #1217), for a Windows window: `<System32>\wsl.exe -d <distro> --cd ~ --exec /bin/sh …`, as `sessionsLocal.ts` and `remoteWsl.ts` do it.
 *
 * <p>Only a distro of `--list --running`, read right before the call, is asked: `wsl.exe -d` would start a stopped one. The names and the words pass their classes, no shell of Windows reads the line, the whole
 * tree ends at the time limit, and `WSLENV` and `HOME` stay out of the distro.</p>
 */
import { win32 } from 'node:path';
import { type GateRoad, type GateSide, type SideCall, sideCommand, type SideRun, whyNot } from './gateSides';
import type { GateSideName } from './gatesList';
import { system32 } from './processLauncher';
import { wslNames } from './remotePlaces';
import { capture } from './versionProbe';

/** Runs `wsl.exe`. The seam of the tests. */
export type WslExec = (args: readonly string[], call: SideCall) => Promise<SideRun>;

const realExec: WslExec = (args, call) =>
  capture(win32.join(system32(), 'wsl.exe'), args, false, call.ms, undefined, undefined, call.input ?? '', { maxStdoutBytes: call.maxBytes, killTree: true, withoutEnv: ['WSLENV', 'HOME'] });

const WSL: GateSideName = { key: 'wsl', label: 'WSL' };
const RUNNING: SideCall = { ms: 15_000, maxBytes: 64 * 1024 };

function sideOf(distro: string, exec: WslExec): GateSide {
  return {
    key: `${WSL.key}:${distro}`,
    label: `WSL: ${distro}`,
    run: (args, call) => {
      const command = sideCommand(args);

      return command === undefined
        ? Promise.resolve({ code: -1, output: '', ended: 'refused' })
        : exec(['-d', distro, '--cd', '~', '--exec', ...command], call);
    },
  };
}

function listedSides(output: string, exec: WslExec): readonly GateSide[] | { readonly why: string } {
  const names = wslNames(output);

  return names === 'undecodable' ? { why: 'the list of running distros could not be read' } : names.names.map((distro) => sideOf(distro, exec));
}

/** `wsl.exe` that is not there, and its own "nothing runs" (a non-zero exit), are both a PC with no other side now. One that hangs is a side nobody could ask. */
const noList = (run: SideRun): readonly GateSide[] | { readonly why: string } =>
  (run.ended === undefined || run.ended === 'not-started' ? [] : { why: whyNot(run, RUNNING) });

export function wslRoad(exec: WslExec = realExec): GateRoad {
  return {
    name: WSL,
    sides: async () => {
      const run = await exec(['--list', '--running', '--quiet'], RUNNING).catch((): SideRun => ({ code: -1, output: '', ended: 'not-started' }));

      return run.code === 0 ? listedSides(run.output, exec) : noList(run);
    },
  };
}
