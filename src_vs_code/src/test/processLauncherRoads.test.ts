import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { join, relative } from 'node:path';
import test from 'node:test';
import { endIfOursPosix } from '../chatOrphans';
import { launch } from '../processLauncher';
import { endVerifiedTree } from '../processTermination';
import { interop } from '../wslNetwork';
import { ownedTemp } from './ownedTemp';
import { GONE_WITHIN_MS, SKIP, alive, goneWithin, pidPrinted, reap } from './treeHelpers';

/**
 * Every road a process is started or ended on goes through the shared launcher (`common/security.md`, External processes: one launcher type, so
 * the escaping and the kill path exist once) — and the one WSL fact the launcher's own `detached` must not break.
 */

// ---------- no other road in ----------

const EXTENSION = join(__dirname, '..', '..');

/** Every `.ts` file of the extension's own code (not its tests): `src`, `shell` and `pages`, recursively. */
function sourceFiles(dir: string): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap((one) => {
    const path = join(dir, one.name);
    if (one.isDirectory()) {
      return one.name === 'test' || one.name === 'generated' ? [] : sourceFiles(path);
    }

    return path.endsWith('.ts') ? [path] : [];
  });
}

/**
 * What an import of `child_process` looks like: `from '…'`, a bare `import '…'`, `require('…')`, and the DYNAMIC `import('…')` / `await import("…")`, with either quote
 * or a backtick, with or without `node:`, across whitespace. A guard that sees only the spelling everybody uses today stops seeing the first time somebody writes the other.
 */
const CHILD_PROCESS_IMPORT = /(?:from|import|require)\s*\(?\s*['"`](?:node:)?child_process['"`]/u;

/** The files that import `node:child_process`, by path under the extension — across lines, quotes of either kind, `require` too. */
function importersOfChildProcess(): string[] {
  return ['src', 'shell', 'pages']
    .flatMap((folder) => sourceFiles(join(EXTENSION, folder)))
    .filter((file) => CHILD_PROCESS_IMPORT.test(readFileSync(file, 'utf8')))
    .map((file) => relative(EXTENSION, file).replaceAll('\\', '/'))
    .sort();
}

test('the launcher is the ONLY file of the extension that imports child_process — no execFile, spawn or fork beside it', () => {
  assert.deepEqual(importersOfChildProcess(), ['src/processLauncher.ts'],
    'a second road starts processes: its timeout and its tree kill are whatever its author remembered (installer.ts and wslNetwork.ts were two)');
});

test('and the scan can find an importer: it names the launcher, and it matches the shapes a bypass would take', () => {
  assert.ok(importersOfChildProcess().includes('src/processLauncher.ts'), 'the scan matches nothing, so it would pass for ever');
  for (const bypass of [
    "import { execFile } from 'node:child_process';",
    'import * as cp from "child_process";',
    "const { fork } = require('node:child_process');",
    "const cp = await import('node:child_process');",
    'const { spawn } = await import("child_process");',
    "const cp = await import(\n  'node:child_process',\n);",
    'import("node:child_process").then((cp) => cp.fork);',
    "const cp = await import(`child_process`);",
    "import 'node:child_process';",
  ]) {
    assert.ok(CHILD_PROCESS_IMPORT.test(bypass), `the scan misses ${bypass}`);
  }
  for (const innocent of ["import { x } from './child_processes';", "// the child_process module", "import('node:child_processor')"]) {
    assert.ok(!CHILD_PROCESS_IMPORT.test(innocent), `the scan flags ${innocent}`);
  }
});

// ---------- who may end every live child ----------

/** The non-test files that CALL `killLiveGroups` or `killLiveGroupsAndSay`, comments removed. */
function callersOfKillLiveGroups(): string[] {
  const shape = /\bkillLiveGroups(?:AndSay)?\s*\(/u;

  return ['src', 'shell', 'pages']
    .flatMap((folder) => sourceFiles(join(EXTENSION, folder)))
    .filter((file) => shape.test(readFileSync(file, 'utf8').replace(/\/\*[\s\S]*?\*\//gu, '').replace(/^\s*\/\/.*$/gmu, '')))
    .map((file) => relative(EXTENSION, file).replaceAll('\\', '/'))
    .sort();
}

test('the process-wide kill of every live child is the extension\'s deactivate and the exit hook — never a module\'s deactivate (the chat module\'s is not process-wide)', () => {
  assert.deepEqual(callersOfKillLiveGroups(), ['src/extension.ts', 'src/processLauncher.ts'],
    'a module that ends every live child on its own deactivate ends the children of modules that are still running');
});

// ---------- the Windows interop helper, through the launcher ----------

test('interop answers what the program printed, and nothing for a program that failed', { skip: SKIP }, async () => {
  assert.equal(await interop('sh', ['-c', 'echo hello'], 10_000, '/'), 'hello\n');
  assert.equal(await interop('sh', ['-c', 'echo partial; exit 3'], 10_000, '/'), '', 'a failed program\'s output was believed');
  assert.equal(await interop('coai-no-such-program-4f1c', [], 10_000, '/'), '', 'a program that never started was not an empty answer');
});

test('interop on its ceiling ends the program\'s WHOLE tree, and answers only when it is gone', { skip: SKIP }, async () => {
  const pidFile = join(ownedTemp('coai-interop-tree'), 'grandchild.pid');
  let grandchild = 0;
  try {
    const answer = await interop('sh', ['-c', "trap '' TERM; sleep 300 & echo $! > \"$0.tmp\"; mv \"$0.tmp\" \"$0\"; wait", pidFile], 1_500, '/');
    assert.ok(existsSync(pidFile), 'the fixture is wrong: the shell never published the descendant\'s pid');
    grandchild = Number(readFileSync(pidFile, 'utf8'));

    assert.equal(answer, '');
    assert.equal(alive(grandchild), false, `interop answered while the program's descendant ${grandchild} still ran — it was a SIGKILL of the stub`);
  } finally {
    reap(grandchild);
  }
});

// ---------- the orphan sweep ----------

test('an orphan the previous host left is ended with its tree, descendants that left the group included', { skip: SKIP }, async () => {
  const child = launch('sh', ['-c', 'sleep 300 & echo $!; wait']);
  let grandchild = 0;
  try {
    grandchild = await pidPrinted(child, 'the orphaned vendor');

    const outcome = await endIfOursPosix({ pid: child.pid, image: 'sh', startedMs: Date.now() });

    assert.equal(outcome, 'killed');
    assert.ok(await goneWithin(grandchild, GONE_WITHIN_MS), `the orphan's descendant ${grandchild} was left running`);
  } finally {
    reap(grandchild, child.pid);
  }
});

test('endVerifiedTree on a process that is gone throws ESRCH, which the sweep reads as "gone"', { skip: SKIP }, async () => {
  const done = launch(process.execPath, ['-e', '']);
  await new Promise<void>((resolve) => done.onExit(() => resolve()));

  assert.throws(() => endVerifiedTree(done.pid, 1), { code: 'ESRCH' });
});

// ---------- WSL interop ----------

/** A real check, so it runs only where the kernel has the interop binfmt handler; elsewhere it says why it did not. */
const WSL = ['/proc/sys/fs/binfmt_misc/WSLInterop', '/proc/sys/fs/binfmt_misc/WSLInterop-late'].some((file) => existsSync(file))
  ? false
  : 'no /proc/sys/fs/binfmt_misc/WSLInterop: this is not WSL, so there is no Windows side to start a program on';

test('a launched (detached, own-group) Windows program through WSL interop returns its stdout and its exit code', { skip: WSL }, async () => {
  const ran = (args: string[]): Promise<{ code: number; out: string }> => new Promise((resolve, reject) => {
    const child = launch('cmd.exe', args, { cwd: '/mnt/c' });
    let out = '';
    const timer = setTimeout(() => {
      void child.terminate();
      reject(new Error(`cmd.exe ${args.join(' ')}: no answer within 30 s; stderr: ${child.stderrTail()}`));
    }, 30_000);
    child.onStdout((chunk) => {
      out += chunk;
    });
    child.onError((reason) => {
      clearTimeout(timer);
      reject(new Error(reason));
    });
    child.onExit((code) => {
      clearTimeout(timer);
      resolve({ code, out });
    });
  });

  const said = await ran(['/c', 'echo', 'interop-ok']);
  const failed = await ran(['/c', 'exit', '3']);

  assert.equal(said.code, 0);
  assert.match(said.out, /interop-ok/u, 'the Windows program\'s stdout never came back through the detached child');
  assert.equal(failed.code, 3, 'the Windows program\'s exit code was lost');
});
