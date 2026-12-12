import { launch } from './processLauncher';
import { readFile, rename, unlink, writeFile } from 'node:fs/promises';
import { mountPathOf } from './wslConfig';

/**
 * The Windows side of a machine whose VS Code is attached to WSL.
 *
 * <p><b>Why this file exists.</b> Measured 2026-09-03: the same coai on both sides of one machine,
 * the same settings byte for byte, and every local round from WSL dies in zero seconds —
 * <c>Connection refused (127.0.0.1:11434)</c>, ten times. Two barriers, and fixing one is not
 * enough: Windows Ollama binds loopback only, and a WSL distro's own <c>127.0.0.1</c> is not the
 * Windows host's. The panel had the sentence for that already; what it did not have was any way to
 * tell "you have no engine" apart from "your engine is one hop away", or any way to act on it.</p>
 *
 * <p><b>What is deliberately NOT here: probing the network.</b> The first draft looked for the
 * engine at WSL's default gateway. Three gate reviewers refused it for three separate reasons, all
 * of them right — a panel-side discovery never reaches the server that runs the round; and
 * "the gateway is inside 172.16.0.0/12" is not a test for "this is the Windows host", it is a test
 * that names the office router on a corporate network in that range. So nothing here opens a socket
 * to any address. The only question asked of the outside is asked of THIS machine's Windows side,
 * through interop, and the answer is used to say a sentence rather than to send a review anywhere.</p>
 *
 * <p>Node only: it starts a process through the launcher and writes a file. The pure rules (the `.wslconfig` merge, the banner tests) are
 * `wslConfig.ts`, which a page bundle may import; this file must not be reachable from one (`pageBundlesStayOffTheLauncher.test.ts`).</p>
 */

// ---------- the ones that touch the world ----------

/**
 * What answers on the WINDOWS side of this machine, as a sentence, or nothing.
 *
 * <p>Asked through interop, so the request is made by a Windows process and its `127.0.0.1` is the
 * Windows loopback — which is exactly the address this side cannot reach. Nothing is sent anywhere:
 * the engine is asked its version, and the answer becomes a sentence in the panel.</p>
 *
 * <p>Empty for every failure, deliberately and identically: interop disabled in `/etc/wsl.conf`,
 * `/mnt/c` unmounted, no `curl.exe`, a timeout, a non-zero exit. "Not asked" and "nothing there"
 * lead to the same panel sentence, and a hang leads to neither — the child is killed on the
 * deadline.</p>
 */
export async function windowsSideEngine(timeoutMs = 2000): Promise<string> {
  // Both at once, and on a short deadline. Asked one after the other on a 4s budget this was up to
  // eight seconds of a frozen panel on a machine where nothing answers — which is exactly the
  // machine that reaches this code. Two loopback requests on the same box need none of it.
  //
  // Measured through real interop on 2026-09-03: launching `curl.exe` from a distro costs ~80ms,
  // the answering engine replies in ~100ms, and the DEAD candidate is what sets the pace — under
  // mirrored networking a port with nothing on it is dropped rather than refused, so that leg runs
  // to curl's own `-m 1` and the pair completes in ~1.05s. The deadline is 2s so that a loaded
  // machine has room: expiring here would report "nothing on the Windows side" and hide the very
  // button this exists to show.
  const asked = [
    { url: 'http://127.0.0.1:11434/api/version', engine: 'ollama' },
    { url: 'http://127.0.0.1:8000/v1/models', engine: 'vllm' },
  ];
  const answers = await Promise.all(asked.map(async (candidate) => {
    const version = versionIn(await interop('curl.exe', ['-s', '-m', '1', candidate.url], timeoutMs));

    return version.length > 0 ? `${candidate.engine} ${version}`.trim() : '';
  }));

  return answers.find((answer) => answer.length > 0) ?? '';
}

/** Where `.wslconfig` lives, as a path this side can open, or nothing when interop cannot say. */
export async function windowsWslconfigPath(timeoutMs = 4000): Promise<string> {
  // `cmd.exe` started from a Linux directory warns about UNC paths and lands in C:\Windows; run it
  // from a Windows-visible directory so the warning is not part of the answer.
  const profile = (await interop('cmd.exe', ['/c', 'echo', '%USERPROFILE%'], timeoutMs, '/mnt/c')).trim();
  const mounted = mountPathOf(profile);

  return mounted.length > 0 ? `${mounted}/.wslconfig` : '';
}

/** What a write did — which is not the same question as whether it went perfectly. */
export interface WriteOutcome {
  /** Whether the file on disk was REPLACED. The rename is the moment this becomes true. */
  readonly written: boolean;
  /** Empty when there is nothing to tell the person. */
  readonly message: string;
}

/**
 * Writes the file, or says why it did not. Never leaves a half-written one behind.
 *
 * <p>A temporary file beside the target, then a rename, then the file is read BACK and compared:
 * `.wslconfig` is global to every distro, and a truncated one is a machine that may not start its
 * containers. Telling somebody to restart WSL on the strength of a write that failed is the
 * specific outcome this guards — raised by two of the three plan reviewers independently.</p>
 *
 * <p><b>`written` and "went perfectly" are separate answers, and conflating them was a real defect.</b>
 * The rename is atomic; the read-back that follows it is not part of it. A read-back that fails, or
 * that sees somebody else's concurrent edit, used to be reported as a failed write — so a person
 * whose file HAD been replaced was told it had not, and pressing the button again would then read
 * `mirrored` from disk and offer to undo it. Both code reviewers found this independently. After the
 * rename the answer is "written, and here is what could not be confirmed".</p>
 */
export async function writeWslconfig(path: string, text: string): Promise<WriteOutcome> {
  const temporary = `${path}.coai-${process.pid}.tmp`;
  try {
    await writeFile(temporary, text, 'utf8');
  } catch (error) {
    return { written: false, message: `${path} could not be written: ${reason(error)}${await sweep(temporary)}` };
  }

  try {
    await rename(temporary, path);
  } catch (error) {
    return {
      written: false,
      message: `${path} could not be replaced, so nothing was changed: ${reason(error)}${await sweep(temporary)}`,
    };
  }

  try {
    return (await readFile(path, 'utf8')) === text
      ? { written: true, message: '' }
      : {
        written: true,
        message: `${path} was replaced, but reading it back shows something else — check it before `
          + 'restarting WSL; another editor may have written it in the same moment.',
      };
  } catch (error) {
    return {
      written: true,
      message: `${path} was replaced, but could not be read back to confirm it: ${reason(error)}`,
    };
  }
}

// ---------- helpers ----------

function reason(error: unknown): string {
  return (error as Error).message;
}

/**
 * Removes the temporary file, and says so when it could not be.
 *
 * <p>Swallowed, this hides the one thing worth knowing about a failed write on Windows: a file left
 * behind because an antivirus or a permission held it. Named rather than logged, because the panel
 * is where the person already is.</p>
 */
async function sweep(temporary: string): Promise<string> {
  try {
    await unlink(temporary);

    return '';
  } catch (error) {
    return ` (and ${temporary} could not be cleaned up: ${reason(error)})`;
  }
}

/** The version out of an engine's answer, or empty when it did not answer like one. */
function versionIn(body: string): string {
  if (body.trim().length === 0) {
    return '';
  }
  try {
    const parsed = JSON.parse(body) as { version?: unknown; data?: unknown };
    if (typeof parsed.version === 'string') {
      return parsed.version;
    }

    // A vLLM answers `/v1/models` with a list and no version. It is still an engine.
    return Array.isArray(parsed.data) ? 'reachable' : '';
  } catch {
    return '';
  }
}

/**
 * One Windows process, bounded. Empty for every failure — see {@link windowsSideEngine}. Exported for its own test, which runs it against real programs.
 */
export async function interop(command: string, args: readonly string[], timeoutMs: number, cwd = '/mnt/c'): Promise<string> {
  return new Promise((resolve) => {
    // Through the ONE launcher (`common/security.md`): on the ceiling the LINUX side — the interop stub and the process group it leads — is ended, and the answer
    // waits for that. The Windows program behind the stub, and what it started, are NOT ended: from WSL the launcher has no Windows-side kill
    // (`todo/PLAN_the_wsl_interop_kill_reaches_the_windows_side.md`). It was a `spawn` of its own with `child.kill('SIGKILL')`, which reached the stub only.
    // stdin is closed at once, as it was.
    const child = launch(command, args, { cwd });
    let output = '';
    let settled = false;
    const finish = (value: string): void => {
      if (!settled) {
        settled = true;
        clearTimeout(timer);
        resolve(value);
      }
    };
    const timer = setTimeout(() => {
      settled = true;
      void child.terminate().then(() => resolve(''));
    }, timeoutMs);
    child.writeAndEnd('');
    child.onStdout((chunk) => {
      output += chunk;
    });
    child.onError(() => finish(''));
    child.onExit((code) => finish(code === 0 ? output : ''));
  });
}
