/**
 * The road of the gate files to the running WSL distros of this PC (issue #1217), for a Windows window: `<System32>\wsl.exe -d <distro> --cd ~ --exec /bin/sh …`, as `sessionsLocal.ts` and `remoteWsl.ts` do it.
 *
 * <p>Only a distro of `--list --running`, read right before the call, is asked: `wsl.exe -d` would start a stopped one. The names and the words pass their classes, no shell of Windows reads the line, the whole
 * tree ends at the time limit, and `WSLENV` and `HOME` stay out of the distro.</p>
 */
import { win32 } from 'node:path';
import { type GateRoad, type GateSide, type NotListed, type SideCall, sideCommand, type SideRun, whyNot } from './gateSides';
import type { GateSideName } from './gatesList';
import { system32 } from './processLauncher';
import { wslNames } from './remotePlaces';
import { capture } from './versionProbe';

/** Runs `wsl.exe`. The seam of the tests. */
export type WslExec = (args: readonly string[], call: SideCall) => Promise<SideRun>;

const realExec: WslExec = (args, call) =>
  capture(win32.join(system32(), 'wsl.exe'), args, false, call.ms, call.stop, undefined, call.input ?? '', { maxStdoutBytes: call.maxBytes, killTree: true, withoutEnv: ['WSLENV', 'HOME'] });

const WSL: GateSideName = { key: 'wsl', label: 'WSL' };
const ALL: readonly string[] = ['--list', '--quiet'];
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

function listedSides(output: string, exec: WslExec): readonly GateSide[] | NotListed {
  const names = wslNames(output);

  return names === 'undecodable' ? { why: 'the list of running distros could not be read' } : names.names.map((distro) => sideOf(distro, exec));
}

/**
 * The running list gave no names. `wsl.exe` says "nothing runs" with a non-zero exit and a sentence in the person's language, so the list of ALL distros is asked (it starts none either): when that one answers, nothing
 * runs. An error of WSL itself carries its code (`Wsl/Service/…`) in every language, and then nobody knows what runs. When the second list fails too, WSL is not installed or does not work now, and only a window that knew its distros can tell the two apart.
 */
async function noList(run: SideRun, exec: WslExec): Promise<readonly GateSide[] | NotListed> {
  if (run.ended !== undefined) {
    // It did not end by itself. Not started is also a PC without `wsl.exe`; a hang or a cut answer is a WSL that is there.
    return { why: whyNot(run, RUNNING), ...(run.ended === 'not-started' ? { maybeNone: true } : {}) };
  }

  return await nothingRuns(run, exec) ? [] : { why: 'the list of running distros could not be read', maybeNone: true };
}

const nothingRuns = async (run: SideRun, exec: WslExec): Promise<boolean> => !wslError(run) && (await listCall(ALL, exec)).code === 0;

/** Written as UTF-16 for the most part, so the zero bytes go first. */
const wslError = (run: SideRun): boolean => `${run.output}${run.stderrTail ?? ''}`.replaceAll('\0', '').includes('Wsl/');

const listCall = (args: readonly string[], exec: WslExec): Promise<SideRun> => exec(args, RUNNING).catch((): SideRun => ({ code: -1, output: '', ended: 'not-started' }));

export function wslRoad(exec: WslExec = realExec): GateRoad {
  return {
    name: WSL,
    sides: async () => {
      const run = await listCall(['--list', '--running', '--quiet'], exec);

      return run.code === 0 ? listedSides(run.output, exec) : noList(run, exec);
    },
  };
}
