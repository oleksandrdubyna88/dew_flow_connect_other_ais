import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { ChildProcess, spawn } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import {
  existsSync, mkdirSync, readFileSync, readdirSync, rmSync, statSync, symlinkSync, writeFileSync,
} from 'node:fs';
import { delimiter, join } from 'node:path';
import test, { TestContext } from 'node:test';
import { projectDirNames } from '../claudeSessions';
import { RemoteRead, readRemote } from '../remoteFrame';
import { REMOTE_SCRIPT, REMOTE_TOOLS, RemoteCall } from '../remoteScript';

/**
 * The REAL script, run by a real `sh -s` (E2.S2): the same text that is sent, against a temporary HOME with a fake `tmux` and
 * a fake `ps` on a `PATH` that holds nothing else, and its stdout read by the real parser. The pure tests of `remoteFrame.test.ts`
 * say what each frame MEANS; these say what the script really PRINTS — an empty glob that ate the rest of the script, a tool that
 * read the script as its input, a closed reader that did not stop it.
 *
 * <p><b>What a fake cannot prove</b> (said in `research/module_tests.md`): the real `comm` of the Claude CLI, the real `ps --ppid`,
 * the real registry file's `procStart` and the real tmux (M-O5, M-O6). The fakes hold what was MEASURED on 2026-11-11: the
 * exact target `=<name>:` (anything else exits 2) and `comm` `claude`.</p>
 *
 * <p>Each test runs once for every shell that is there: `sh`, and `bash --posix`, which reads a script byte by byte where `dash`
 * reads it in blocks (M-S3). No `sh` → skipped with that reason, and on the Linux runner of CI a missing `sh` FAILS (S2-T44).</p>
 */

const S = 'small-tasks';
const ID = '0b2e6a52-1f6c-4d0e-8a43-1c9d1d5e7f10';
const ID2 = '7c1d44b0-2a9e-4c55-9b3e-5f0a8e2d6c21';
const CALL: RemoteCall = { kind: 'session', session: S };
const ID_CALL: RemoteCall = { kind: 'id', session: S, id: ID };
const KB = '/home/git/knowledge_base';
const PANE_PID = '99000001';

/** A file of the PATH of this test run, or nothing. */
function onPath(name: string): string | undefined {
  return (process.env['PATH'] ?? '').split(delimiter).map((dir) => join(dir, name)).find((path) => existsSync(path));
}

interface Shell {
  readonly label: string;
  /** An ABSOLUTE path: node looks a bare command up on the `PATH` of `env`, and that is `bin/`, which holds no shell. */
  readonly path: string;
  readonly args: readonly string[];
}

const SHELLS: readonly Shell[] = ((): readonly Shell[] => {
  const found: Shell[] = [];
  const sh = onPath('sh');
  const bash = onPath('bash');
  if (sh !== undefined) {
    found.push({ label: 'sh', path: sh, args: [] });
  }
  if (bash !== undefined) {
    found.push({ label: 'bash --posix', path: bash, args: ['--posix'] });
  }

  return found;
})();

const NO_SH = 'no POSIX sh on this machine';

/** One test for each shell that is there; with none, one skipped test that says why. */
function shellTest(name: string, body: (shell: Shell, context: TestContext) => Promise<void>): void {
  if (SHELLS.length === 0) {
    test(name, { skip: NO_SH }, () => undefined);

    return;
  }
  for (const shell of SHELLS) {
    test(`${name} [${shell.label}]`, (context) => body(shell, context));
  }
}

interface Tree {
  readonly root: string;
  readonly home: string;
  readonly bin: string;
  readonly fx: string;
}

const runFolder = (): string => {
  const folder = process.env['COAI_TEST_RUN_FOLDER'];
  assert.ok(folder !== undefined && folder.length > 0, 'the run folder is not set');

  return folder;
};

/** The two fakes. Their own `PATH` is the system's, so what the script under test sees is `bin/` alone. */
function fake(name: string, fx: string, body: string): string {
  return `#!/bin/sh
PATH=/usr/bin:/bin
echo "${name} $$ $* stdin=$(readlink /proc/$$/fd/0)" >> "${fx}/log"
[ -e "${fx}/eat" ] && cat >/dev/null
${body}
`;
}

const TMUX = (fx: string): string => fake('tmux', fx, `case "$1" in
  list-panes)
    case "$4" in
      =*:) name=\${4#=}; name=\${name%:}; [ -f "${fx}/$name.panes" ] || exit 1; cat "${fx}/$name.panes" ;;
      *) exit 2 ;;
    esac ;;
  display-message)
    case "$4" in
      # A session target shows its ACTIVE pane, which is the first row; a pane target shows that pane's folder.
      =*:) name=\${4#=}; name=\${name%:}; [ -f "${fx}/$name.panes" ] || exit 1; head -n 1 "${fx}/$name.panes" ;;
      *) n=\${4#%}; [ -f "${fx}/$n.cwd" ] || exit 1; cat "${fx}/$n.cwd" ;;
    esac ;;
  *) exit 2 ;;
esac`);

const PS = (fx: string): string => fake('ps', fx, `[ -e "${fx}/slow" ] && sleep 0.1
case "$3" in
  -p) awk -v p="$4" '$1 == p { print $3 }' "${fx}/ps.txt" ;;
  --ppid) awk -v p="$4" '$2 == p { print $1 }' "${fx}/ps.txt" ;;
  *) exit 2 ;;
esac`);

/** The tree of one test: a HOME, a `bin/` with the fakes and a link to each other tool, and the fakes' own folder. */
function tree(): Tree {
  const root = join(runFolder(), `remote-${randomUUID()}`);
  const home = join(root, 'home');
  const bin = join(root, 'bin');
  const fx = join(root, 'fx');
  for (const dir of [join(home, '.claude', 'sessions'), join(home, '.claude', 'projects'), bin, fx]) {
    mkdirSync(dir, { recursive: true });
  }
  for (const [name, text] of [['tmux', TMUX(fx)], ['ps', PS(fx)]] as const) {
    writeFileSync(join(bin, name), text, { mode: 0o755 });
  }
  writeFileSync(join(fx, 'ps.txt'), '');
  for (const name of [...REMOTE_TOOLS.filter((tool) => tool !== 'tmux' && tool !== 'ps'), 'stat']) {
    const real = onPath(name);
    assert.ok(real !== undefined, `the tool ${name} is not on this machine's PATH`);
    symlinkSync(real, join(bin, name));
  }

  return { root, home, bin, fx };
}

/** A tree for the length of `body`, removed after it whatever happens. */
async function withTree(body: (t: Tree) => Promise<void>): Promise<void> {
  const t = tree();
  try {
    await body(t);
  } finally {
    rmSync(t.root, { recursive: true, force: true });
  }
}

const panes = (t: Tree, session: string, ...rows: readonly string[]): void => writeFileSync(join(t.fx, `${session}.panes`), `${rows.join('\n')}\n`);
const processes = (t: Tree, ...rows: readonly string[]): void => writeFileSync(join(t.fx, 'ps.txt'), `${rows.join('\n')}\n`);
const paneCwd = (t: Tree, n: number, cwd: string): void => writeFileSync(join(t.fx, `${n}.cwd`), `${cwd}\n`);

function registry(t: Tree, pid: number | string, over: Readonly<Record<string, unknown>> = {}): void {
  const file = { pid: Number(pid), sessionId: ID, cwd: KB, name: 'kb', ...over };
  writeFileSync(join(t.home, '.claude', 'sessions', `${pid}.json`), JSON.stringify(file));
}

function transcript(t: Tree, folder: string, id: string, text: string): string {
  const dir = join(t.home, '.claude', 'projects', folder);
  mkdirSync(dir, { recursive: true });
  const file = join(dir, `${id}.jsonl`);
  writeFileSync(file, text);

  return file;
}

const folderOf = (cwd: string): string => projectDirNames(cwd)[0];

/** One pane running bash that runs claude, with its registry file and its transcript: the registry road, ready. */
function registryRoad(t: Tree, lines: readonly string[] = ['{"a":1}', '{"b":2}']): void {
  panes(t, S, `0.0 %1 ${PANE_PID}`);
  processes(t, `${PANE_PID} 1 bash`, `99000002 ${PANE_PID} claude`);
  registry(t, 99000002);
  transcript(t, folderOf(KB), ID, `${lines.join('\n')}\n`);
}

interface Outcome {
  readonly code: number;
  readonly stdout: string;
}

function started(shell: Shell, t: Tree, operands: readonly string[]): ChildProcess {
  return spawn(shell.path, [...shell.args, '-s', '--', ...operands], { env: { HOME: t.home, PATH: t.bin }, stdio: ['pipe', 'pipe', 'ignore'] });
}

/** Run the real script by `<shell> -s -- <operands>` with the script on stdin; the environment holds NOTHING else. */
function run(shell: Shell, t: Tree, operands: readonly string[]): Promise<Outcome> {
  return new Promise((resolve, reject) => {
    const child = started(shell, t, operands);
    let stdout = '';
    child.stdout?.setEncoding('utf8');
    child.stdout?.on('data', (text: string) => {
      stdout += text;
    });
    const timer = setTimeout(() => {
      child.kill('SIGKILL');
      reject(new Error(`the script did not end within 20 s: ${stdout.slice(-300)}`));
    }, 20_000);
    child.on('close', (code) => {
      clearTimeout(timer);
      resolve({ code: code ?? -1, stdout });
    });
    child.stdin?.end(REMOTE_SCRIPT);
  });
}

const operandsOfCall = (call: RemoteCall): readonly string[] => {
  if (call.kind === 'session') {
    return [call.session];
  }

  return call.kind === 'id' ? [call.session, 'id', call.id] : [call.session, 'titles', ...call.folders];
};

async function read(shell: Shell, t: Tree, call: RemoteCall): Promise<{ readonly outcome: Outcome; readonly read: RemoteRead }> {
  const outcome = await run(shell, t, operandsOfCall(call));

  return { outcome, read: readRemote(outcome, call) };
}

const logLines = (t: Tree): readonly string[] => (existsSync(join(t.fx, 'log')) ? readFileSync(join(t.fx, 'log'), 'utf8').split('\n').filter((line) => line.length > 0) : []);
const calls = (t: Tree, name: string): readonly string[] => logLines(t).filter((line) => line.startsWith(`${name} `));
const marker = (outcome: Outcome, name: string): readonly string[] => outcome.stdout.split('\n').filter((line) => line.startsWith(`${name} `) || line === name);

const whole = (outcome: Outcome): void => {
  assert.ok(outcome.stdout.startsWith('COAI-BEGIN 1\n') && outcome.stdout.endsWith('COAI-END\n'), `the frame is not whole: ${JSON.stringify(outcome.stdout.slice(-200))}`);
  assert.equal(outcome.code, 0);
};

shellTest('S2-T34: the registry path, end to end, through the real parser', async (shell) => {
  await withTree(async (t) => {
    // The second line is the sentinel itself, and the last line has no line end: neither may move the frame.
    const lines = ['{"a":1}', 'COAI-BEGIN 1', 'COAI-END', '{"d":4}'];
    panes(t, S, `0.0 %1 ${PANE_PID}`);
    processes(t, `${PANE_PID} 1 bash`, `99000002 ${PANE_PID} claude`);
    registry(t, 99000002);
    transcript(t, folderOf(KB), ID, lines.join('\n'));

    const { outcome, read: got } = await read(shell, t, CALL);

    whole(outcome);
    assert.ok(got.kind === 'found' && got.via === 'registry', `not found by the registry: ${JSON.stringify(got)}`);
    assert.deepEqual(got.kind === 'found' ? got.lines : [], lines, 'the transcript lines are not the 4 lines of the file');
    assert.equal(got.kind === 'found' && got.cut, false);
    assert.equal(calls(t, 'tmux').length, 1, 'one tmux call');
    assert.equal(calls(t, 'ps').length, 3, 'three ps calls: the pane, its children, the claude');
  });
});

shellTest('S2-T14: several panes are a list, never a pick (change 1.1 point 2)', async (shell) => {
  const noPick = (outcome: Outcome): void => {
    for (const word of ['COAI-TRANSCRIPT', 'COAI-CWD', 'COAI-FOLDERS']) {
      assert.deepEqual(marker(outcome, word), [], `${word} was printed for a session with several panes: a pick was made`);
    }
  };
  await withTree(async (t) => {
    // Two panes in one window, and two windows.
    for (const second of ['0.1 %2 99000011', '1.0 %2 99000011']) {
      panes(t, S, `0.0 %1 ${PANE_PID}`, second);
      processes(t, `${PANE_PID} 1 bash`, '99000011 1 bash');
      const got = await read(shell, t, CALL);
      assert.ok(got.read.kind === 'ambiguous' && got.read.why === 'panes' && got.read.candidates.length === 0, `${second}: ${JSON.stringify(got.read)}`);
      noPick(got.outcome);
    }

    // One pane with two claude: every candidate that has a registry file.
    panes(t, S, `0.0 %1 ${PANE_PID}`);
    processes(t, `${PANE_PID} 1 bash`, `99000002 ${PANE_PID} claude`, `99000003 ${PANE_PID} claude`);
    registry(t, 99000002);
    registry(t, 99000003, { sessionId: ID2, cwd: '/home/git/b', name: 'B' });
    const twice = await read(shell, t, CALL);
    assert.ok(twice.read.kind === 'ambiguous' && twice.read.candidates.length === 2, JSON.stringify(twice.read));
    noPick(twice.outcome);

    // Two panes, ONE runs claude with a valid registry and a transcript: still a list with that one, and no transcript line.
    panes(t, S, `0.0 %1 ${PANE_PID}`, '0.1 %2 99000011');
    processes(t, `${PANE_PID} 1 bash`, `99000002 ${PANE_PID} claude`, '99000011 1 bash');
    transcript(t, folderOf(KB), ID, '{"a":1}\n');
    const one = await read(shell, t, CALL);
    assert.ok(one.read.kind === 'ambiguous' && one.read.candidates.length === 1, `a two-pane session was read without a choice: ${JSON.stringify(one.read)}`);
    noPick(one.outcome);

    // The companion: the same registry and transcript with ONE pane is found.
    panes(t, S, `0.0 %1 ${PANE_PID}`);
    processes(t, `${PANE_PID} 1 bash`, `99000002 ${PANE_PID} claude`);
    assert.equal((await read(shell, t, CALL)).read.kind, 'found');
  });
});

shellTest('S2-T36: the session name is exact', async (shell) => {
  await withTree(async (t) => {
    panes(t, 'small', '0.0 %1 99000001');
    panes(t, 'small-tasks', '0.0 %7 99000007', '0.1 %8 99000008');
    processes(t, '99000001 1 bash');
    paneCwd(t, 1, '/home/git/kb');

    const got = await read(shell, t, { kind: 'session', session: 'small' });

    assert.deepEqual(marker(got.outcome, 'COAI-PANE'), ['COAI-PANE 0.0 %1 99000001'], 'the session name was not exact: small read small-tasks');
    for (const line of calls(t, 'tmux').filter((entry) => entry.includes('list-panes'))) {
      assert.ok(line.includes('-t =small:'), `a tmux list-panes without the exact target =<name>: — ${line}`);
    }
    assert.equal(got.read.kind, 'fallback');
  });
});

/** A listing of a whole tree: path, size, mtime and mode of every entry but those in `skip` (the fakes' folder and their log, which the fakes write). */
function listing(root: string, skip: readonly string[]): readonly string[] {
  const out: string[] = [];
  const walk = (dir: string): void => {
    for (const name of readdirSync(dir).sort()) {
      const path = join(dir, name);
      const info = statSync(path);
      if (!skip.includes(path)) {
        out.push(`${path} ${info.size} ${info.mtimeMs} ${info.mode}`);
      }
      if (info.isDirectory()) {
        walk(path);
      }
    }
  };
  walk(root);

  return out;
}

shellTest('S2-T37: the script only reads', async (shell) => {
  await withTree(async (t) => {
    registryRoad(t);
    transcript(t, '-home-git-a', ID2, `${JSON.stringify({ type: 'ai-title', aiTitle: 'A' })}\n`);
    const skip = [t.fx, join(t.fx, 'log')];
    const before = listing(t.root, skip);
    for (const call of [CALL, ID_CALL, { kind: 'titles', session: S, folders: ['-home-git-a'] } as const]) {
      await run(shell, t, operandsOfCall(call));
    }

    assert.deepEqual(listing(t.root, skip), before, 'a run changed the tree: the script wrote something');
    assert.deepEqual(readdirSync(t.root).sort(), ['bin', 'fx', 'home'], 'a new entry appeared in the run folder');
  });
});
