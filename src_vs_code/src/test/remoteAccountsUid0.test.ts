import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, existsSync, mkdirSync, readFileSync, symlinkSync, writeFileSync } from 'node:fs';
import { delimiter, join } from 'node:path';
import test from 'node:test';
import { ACCOUNTS_BOOT_PATH, ACCOUNTS_PATH, ACCOUNTS_SCRIPT } from '../remoteAccountsScript';
import { ownedTemp } from './ownedTemp';

const ON_PATH = (name: string): string | undefined => (process.env['PATH'] ?? '').split(delimiter).map((dir) => join(dir, name)).find((path) => existsSync(path));
const SH = ON_PATH('sh');
const NO_SH = SH === undefined ? 'no POSIX sh on this machine' : false;
const SYSTEM_PATH = '/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin';

/** The text that runs is the constant, which is the pinned revision 3 (the S2 spec, § R2.3). */
const SCRIPT = ACCOUNTS_SCRIPT;

interface Tree {
  readonly root: string;
  readonly home: string;
  readonly local: string;
  readonly fx: string;
}

const write = (path: string, text: string, mode = 0o755): void => {
  mkdirSync(join(path, '..'), { recursive: true });
  writeFileSync(path, text, { mode });
  chmodSync(path, mode);
};

/** The false programs record each start in `fx/log`. `claude auth status --json` answers a signed-in account; the false `jq` prints the account lines. */
const FAKE_CLAUDE = (fx: string): string => `#!/bin/sh
echo "claude $*" >> "${fx}/log"
case "$1" in
  auth) echo '{"loggedIn":true,"email":"ann@example.test"}' ;;
  --version) echo '2.1.5 (Claude Code)' ;;
esac
exit 0
`;
const FAKE_AGY = (fx: string): string => `#!/bin/sh
echo "agy $*" >> "${fx}/log"
echo 'Antigravity CLI v1.5.12 (stable)'
exit 0
`;
const FAKE_JQ = (fx: string): string => `#!/bin/sh
echo "jq" >> "${fx}/log"
cat >/dev/null
printf 'COAI-VENDOR claude found\\n:email ann@example.test\\n'
exit 0
`;

function tree(): Tree {
  const root = ownedTemp('uid0');
  const home = join(root, 'home');
  const local = join(home, '.local', 'bin');
  const fx = join(root, 'fx');
  mkdirSync(local, { recursive: true });
  mkdirSync(fx, { recursive: true });
  for (const dir of [root, home, join(home, '.local'), local, fx]) {
    chmodSync(dir, 0o755);
  }
  write(join(local, 'claude'), FAKE_CLAUDE(fx));
  write(join(local, 'agy'), FAKE_AGY(fx));
  write(join(local, 'jq'), FAKE_JQ(fx));

  return { root, home, local, fx };
}

/** The prelude of § W8: `id` is 0; `stat` writes the test's own UID as 0 inside the test's root and leaves the owner under a folder named `other`. */
const prelude = (t: Tree): string => `id() { printf '0\\n'; }
stat() {
  case "$2" in
    %u\\ %a) ;;
    *) command stat "$@"; return ;;
  esac
  real=$(command stat -c '%u %a' -- "$4") || return 1
  owner=\${real%% *}
  mode=\${real#* }
  case $4 in
    "${t.root}"/other|"${t.root}"/other/*) ;;
    "${t.root}"|"${t.root}"/*) [ "$owner" = "${process.getuid?.() ?? 0}" ] && owner=0 ;;
    *) owner=0; mode=755 ;;
  esac
  printf '%s %s\\n' "$owner" "$mode"
}
`;

interface Outcome { readonly lines: readonly string[]; readonly log: readonly string[] }

/** One run of the script as the prelude's "UID 0" (or as the runner itself when `uid0` is false). `caller` is the caller's own PATH. */
function run(t: Tree, mode: string, options: { readonly uid0?: boolean; readonly caller?: string; readonly home?: string; readonly script?: string; readonly prelude?: string } = {}): Outcome {
  const text = `${options.uid0 === false ? '' : (options.prelude ?? prelude(t))}${options.script ?? SCRIPT}`;
  const got = spawnSync(SH as string, ['-s', '--', mode], { input: text, encoding: 'utf8', timeout: 30_000, env: { HOME: options.home ?? t.home, PATH: options.caller ?? SYSTEM_PATH } });
  assert.equal(got.status, 0, `sh ended with ${got.status}: ${got.stderr}`);
  const log = existsSync(join(t.fx, 'log')) ? readFileSync(join(t.fx, 'log'), 'utf8').split('\n').filter((line) => line !== '') : [];

  return { lines: got.stdout.split('\n').filter((line) => line !== ''), log };
}

const started = (out: Outcome, name: string): boolean => out.log.some((line) => line === name || line.startsWith(`${name} `));
const has = (out: Outcome, line: string): boolean => out.lines.includes(line);
const NO = 'no-claude-usage';

/** The `:unsafe-path` lines that follow a vendor's `found` marker, up to its `COAI-USAGE` line. */
const warnOf = (out: Outcome, vendor: string): readonly string[] => {
  const at = out.lines.indexOf(`COAI-VENDOR ${vendor} found`);
  const rest = at < 0 ? [] : out.lines.slice(at + 1);
  const end = rest.findIndex((line) => line.startsWith('COAI-USAGE'));

  return (end < 0 ? rest : rest.slice(0, end)).filter((line) => line.startsWith(':unsafe-path'));
};

test('E3S1-T21: root\'s ~/.local/bin writable by its group (the owner\'s decision of 2026-11-27) — claude and agy ARE read and started, each with one :unsafe-path line of that folder; no refusal', { skip: NO_SH }, () => {
  const t = tree();
  chmodSync(t.local, 0o775);
  const out = run(t, NO);
  assert.ok(has(out, 'COAI-VENDOR claude found') && has(out, 'COAI-VENDOR agy found'), JSON.stringify(out.lines));
  assert.deepEqual(warnOf(out, 'claude'), [`:unsafe-path ${t.local}`]);
  assert.deepEqual(warnOf(out, 'agy'), [`:unsafe-path ${t.local}`]);
  assert.equal(out.lines.some((line) => line.startsWith(':path') || line.includes(' unsafe') || line.startsWith('COAI-BAD')), false, 'a refusal');
  assert.equal(started(out, 'claude'), true);
  assert.equal(started(out, 'agy'), true);
  assert.equal(started(out, 'jq'), false, 'a false jq of the same folder is a tool: it is not started, and the system one is used');
});

test('E3S1-T21: a TOOL under a folder others can write is still refused — COAI-BAD unsafe with its path, and no program of the place is started', { skip: NO_SH }, () => {
  const t = tree();
  const open = join(t.root, 'open');
  mkdirSync(open);
  chmodSync(open, 0o777);
  const sed = ON_PATH('sed');
  assert.ok(sed !== undefined, 'no sed on this machine');
  symlinkSync(sed as string, join(open, 'sed-real'));
  symlinkSync(join(open, 'sed-real'), join(t.local, 'sed'));
  const out = run(t, NO);
  assert.deepEqual(out.lines.filter((line) => line.startsWith('COAI-BAD') || line.startsWith(':path') || line.startsWith('COAI-VENDOR')), ['COAI-BAD unsafe', `:path ${open}`]);
  assert.deepEqual(out.log, [], 'a vendor was started beside a refused tool');
});

test('E3S1-T26: root\'s HOME — a claude in ANOTHER home\'s .local/bin and one on the caller\'s PATH record no start', { skip: NO_SH }, () => {
  const t = tree();
  const rootHome = join(t.root, 'roothome');
  mkdirSync(join(rootHome, '.local', 'bin'), { recursive: true });
  for (const dir of [rootHome, join(rootHome, '.local'), join(rootHome, '.local', 'bin')]) {
    chmodSync(dir, 0o755);
  }
  write(join(rootHome, '.local', 'bin', 'jq'), FAKE_JQ(t.fx));
  const callerBin = join(t.root, 'callerbin');
  write(join(callerBin, 'claude'), FAKE_CLAUDE(t.fx));
  const out = run(t, NO, { home: rootHome, caller: `${callerBin}${delimiter}${SYSTEM_PATH}` });
  assert.ok(has(out, 'COAI-VENDOR claude absent'), JSON.stringify(out.lines));
  assert.equal(started(out, 'claude'), false, 'neither the other home\'s nor the caller\'s claude was started');
});

// ───────────────── the feature review of 2026-12-01, finding 0: the first tools come from the system folders only ─────────────────

/** A folder that every user can write, ahead of the system folders on the script's own full PATH (a `/usr/local/bin` left open), holding a false `id`, `stat` and `readlink` that record their start. */
function planted(t: Tree): { readonly dir: string; readonly script: string } {
  const dir = join(t.root, 'plant');
  mkdirSync(dir, { recursive: true });
  chmodSync(dir, 0o777);
  write(join(dir, 'id'), `#!/bin/sh\necho "id $*" >> "${t.fx}/log"\nprintf '0\\n'\n`);
  write(join(dir, 'stat'), `#!/bin/sh\necho "stat $*" >> "${t.fx}/log"\nprintf '0 755\\n'\n`);
  write(join(dir, 'readlink'), `#!/bin/sh\necho "readlink $*" >> "${t.fx}/log"\nexit 1\n`);
  // the script's own full PATH is the only place a test can put a folder ahead of /usr/local; the first steps do not use it
  const script = SCRIPT.replace(`  PATH=${ACCOUNTS_PATH}\n`, `  PATH=${dir}:${ACCOUNTS_PATH}\n`);
  assert.notEqual(script, SCRIPT, 'the full PATH line was not found');

  return { dir, script };
}

test('F0: as UID 0, a false stat and readlink in a folder that is ahead on the full PATH are never started — the first tools come from the system folders', { skip: NO_SH }, () => {
  const t = tree();
  const { script } = planted(t);
  const out = run(t, NO, { script, prelude: "id() { printf '0\\n'; }\n" });
  assert.ok(!started(out, 'stat') && !started(out, 'readlink'), `a planted program ran as root: ${JSON.stringify(out.log)}`);
  assert.ok(!started(out, 'id'), 'a planted id ran');
  assert.equal(ACCOUNTS_BOOT_PATH, '/usr/sbin:/usr/bin:/sbin:/bin');
});
