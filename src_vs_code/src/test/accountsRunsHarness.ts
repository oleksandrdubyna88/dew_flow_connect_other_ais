import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { ChildProcess, spawn } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, readdirSync, rmSync, symlinkSync, utimesSync, writeFileSync } from 'node:fs';
import { delimiter, join } from 'node:path';
import test, { TestContext } from 'node:test';
import { createHash } from 'node:crypto';
import { AccountsRead, readAccounts } from '../remoteAccountsReply';
import { ACCOUNTS_SCRIPT, AccountsMode } from '../remoteAccountsScript';
import { LINES, NOW } from './accountsFrames';
import { ownedTemp } from './ownedTemp';

/**
 * The REAL accounts script (revision 3, E3.S2 and the owner's change of 2026-11-27), run by a real `sh -s` (and by `bash --posix`), against a temporary HOME with false `claude`, `codex` and
 * `agy` programs and, where the machine has one, the REAL `jq` (E1.S2, spec § A2.11.5; E3.S2, spec § R2.11). Its stdout is then read by the real parser.
 *
 * <p><b>The harness is the shape of `remoteScriptRuns.test.ts`</b> (a shell found once by its absolute path, one test for each shell, the child gets `HOME` and
 * `PATH` and nothing else). <b>The script no longer reads the inherited `PATH`</b>: it sets its own, the six system folders, and `$HOME/.local/bin` first. So a false
 * program stands in `$HOME/.local/bin` (the false `claude`, `agy`, `codex`, and a link to the real `jq`), and the caller's `PATH` of the child is a folder of decoys
 * that must never be started. <b>A tool is hidden by a prelude</b>, sent before the pinned text: a shell function `command` that answers `command -v <name>` with
 * "not there" for the names the test hides and walks the `PATH` for every other. The pinned text is unchanged and is what runs.</p>
 *
 * <p>Each false program appends ONE line to `fx/log` — its name, its pid, every argument in brackets, its folder, what its stdin is and its `TZ` — and writes
 * its whole environment to `fx/env.<pid>`.</p>
 *
 * <p>Rows marked jq need the real `jq` and are skipped on a machine that has none, with the reason `no jq on this machine`; on the Linux runner of CI a missing
 * `sh` or `jq` FAILS (A2-T23). <b>What a fake cannot prove</b> is in the specs: the real `claude` and `agy` programs, GNU `timeout` on a real VM, a real UID 0.</p>
 */

export const SHELL_ARGS = ['-s', '--'] as const;
export const NO_SH = 'no POSIX sh on this machine';
export const NO_JQ = 'no jq on this machine';

/** A file of the PATH of this test run, or nothing. */
export function onPath(name: string): string | undefined {
  return (process.env['PATH'] ?? '').split(delimiter).map((dir) => join(dir, name)).find((path) => existsSync(path));
}

export interface Shell { readonly label: string; readonly path: string; readonly args: readonly string[] }

export const SHELLS: readonly Shell[] = ((): readonly Shell[] => {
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

export const JQ = onPath('jq');
let jqRows = 0;

/** How many rows are marked jq in the file that uses this harness (the CI gate counts them), and the way a row that is not made by `jqTest` joins them. */
export const jqRowCount = (): number => jqRows;
export const countJqRow = (): void => { jqRows += 1; };

/** One test for each shell that is there; with none, one skipped test that says why. */
export function shellTest(name: string, body: (shell: Shell, context: TestContext) => Promise<void>, options: { readonly skip?: string; readonly timeout?: number } = {}): void {
  if (SHELLS.length === 0) {
    test(name, { skip: NO_SH }, () => undefined);

    return;
  }
  for (const shell of SHELLS) {
    const settings = { timeout: options.timeout ?? 20_000, ...(options.skip === undefined ? {} : { skip: options.skip }) };
    test(`${name} [${shell.label}]`, settings, (context) => body(shell, context));
  }
}

/** A row that needs the real `jq`: skipped here, run on CI. */
export function jqTest(name: string, body: (shell: Shell, context: TestContext) => Promise<void>, options: { readonly timeout?: number } = {}): void {
  jqRows += 1;
  shellTest(name, body, { ...options, ...(JQ === undefined ? { skip: NO_JQ } : {}) });
}

// ───────────────── the tree and the false programs ─────────────────

/** `bin`: the folder of the CALLER's `PATH` — decoys the script must never start. `local`: `$HOME/.local/bin`, first on the script's own list. */
export interface Tree { readonly root: string; readonly home: string; readonly local: string; readonly bin: string; readonly fx: string; readonly hide: readonly string[]; prelude: string }

export const ACCOUNT = {
  loggedIn: true, authMethod: 'claude.ai', apiProvider: 'firstParty', analyticsDisabled: false, projectsDirectory: '/x', configDirectory: '/y',
  loginExpiresAt: null, forcedLoginMethod: null, email: 'someone@example.com', orgId: 'ORG-ID-MARK', orgName: 'Example Org',
  subscriptionType: 'team', storedClaudeAiLogin: true, planTier: 'other',
};

/** The common start of a false program: its own PATH, and ONE log line. */
export const logged = (name: string, fx: string): string => `#!/bin/sh
PATH=/usr/bin:/bin
args=''
for a in "$@"; do args="$args[$a]"; done
echo "${name} $$ $args cwd=$(pwd) stdin=$(readlink /proc/$$/fd/0) tz=\${TZ-unset}" >> "${fx}/log"
env > "${fx}/env.$$"
`;

export const CLAUDE = (fx: string): string => `${logged('claude', fx)}case "$1" in
  auth) part=auth ;;
  --version) part=version ;;
  -p) part=usage ;;
  *) part=other ;;
esac
[ -e "${fx}/hang-$part" ] && exec sleep 100
[ -e "${fx}/deaf-$part" ] && { trap '' TERM; while :; do sleep 1 >/dev/null 2>&1; done; }
if [ -e "${fx}/slow-$part" ]; then
  delay=$(cat "${fx}/slow-$part")
  sleep "\${delay:-0.3}"
fi
if [ -e "${fx}/child-$part" ]; then
  sleep 100 &
  echo $! >> "${fx}/children"
  wait
fi
[ -f "${fx}/claude.$part" ] && cat "${fx}/claude.$part"
code=0
[ -f "${fx}/claude.$part.code" ] && code=$(cat "${fx}/claude.$part.code")
exit $code
`;

export const AGY = (fx: string): string => `${logged('agy', fx)}case "$1" in
  --version) part=version ;;
  -p) part=quota ;;
  *) part=other ;;
esac
[ -e "${fx}/hang-agy" ] && exec sleep 100
[ -e "${fx}/hang-$part" ] && exec sleep 100
[ -e "${fx}/deaf-agy" ] && { trap '' TERM; while :; do sleep 1 >/dev/null 2>&1; done; }
[ -e "${fx}/deaf-$part" ] && { trap '' TERM; while :; do sleep 1 >/dev/null 2>&1; done; }
[ -f "${fx}/agy.$part" ] && cat "${fx}/agy.$part"
code=0
[ -f "${fx}/agy.$part.code" ] && code=$(cat "${fx}/agy.$part.code")
exit $code
`;

/** The false `codex app-server`: it prints the lines of `fx/codex.out` and exits; it reads nothing, as the script's own `sleep` keeps the pipe open. */
export const CODEX = (fx: string): string => `${logged('codex', fx)}[ -e "${fx}/hang-codex" ] && exec sleep 100
[ -e "${fx}/deaf-codex" ] && { trap '' TERM; while :; do sleep 1 >/dev/null 2>&1; done; }
[ -f "${fx}/codex.out" ] && cat "${fx}/codex.out"
code=0
[ -f "${fx}/codex.code" ] && code=$(cat "${fx}/codex.code")
exit $code
`;

/** Writes a file. A link of that name is removed first, so a write never goes THROUGH it to the real tool. */
export function write(path: string, text: string, mode = 0o644): void {
  mkdirSync(join(path, '..'), { recursive: true });
  rmSync(path, { force: true });
  writeFileSync(path, text, { mode });
}

export interface TreeOptions {
  /** A link to the real `jq` stands in `$HOME/.local/bin`; without it `jq` is hidden by the prelude, whatever the machine holds. */
  readonly jq?: boolean;
  /** Names the prelude answers "not there" for, beside `jq` when `jq` is not wanted. */
  readonly hide?: readonly string[];
}

/** A shell function `command` for the names to hide: `command -v <name>` says "not there" for them and walks the `PATH` for every other. */
export function hiding(names: readonly string[]): string {
  if (names.length === 0) {
    return '';
  }

  return `command() {
  [ "$1" = -v ] || return 127
  case " ${names.join(' ')} " in *" $2 "*) return 1 ;; esac
  coai_pre_path=$PATH
  while [ -n "$coai_pre_path" ]; do
    coai_pre_dir=\${coai_pre_path%%:*}
    case $coai_pre_path in *:*) coai_pre_path=\${coai_pre_path#*:} ;; *) coai_pre_path= ;; esac
    if [ -f "$coai_pre_dir/$2" ] && [ -x "$coai_pre_dir/$2" ]; then
      printf '%s\\n' "$coai_pre_dir/$2"
      return 0
    fi
  done
  return 1
}
`;
}

/** A HOME with `.local/bin` (the false programs), a decoy folder for the caller's PATH, and the fakes' own folder. */
export function tree(options: TreeOptions = {}): Tree {
  // a short name: a path whose one segment is 40 characters of letters and digits is shaped like a credential, and the parser shows it as `-` (§ R2.7)
  const root = ownedTemp('acc');
  const hide = [...(options.hide ?? []), ...(options.jq === true ? [] : ['jq'])];
  const t: Tree = { root, home: join(root, 'home'), local: join(root, 'home', '.local', 'bin'), bin: join(root, 'bin'), fx: join(root, 'fx'), hide, prelude: `${hiding(hide)}${FAST_SLEEP}` };
  for (const dir of [t.local, t.bin, t.fx]) {
    mkdirSync(dir, { recursive: true });
  }
  if (options.jq === true && JQ !== undefined) {
    symlinkSync(JQ, join(t.local, 'jq'));
  }
  write(join(t.local, 'claude'), CLAUDE(t.fx), 0o755);
  write(join(t.local, 'agy'), AGY(t.fx), 0o755);
  write(join(t.local, 'codex'), CODEX(t.fx), 0o755);
  write(join(t.fx, 'agy.version'), 'Antigravity CLI v1.5.12 (stable)\n');
  write(join(t.fx, 'agy.quota'), quotaJson());
  write(join(t.fx, 'codex.out'), codexOut());
  agyLog(t, AGY_MAIL);

  return t;
}

export const AGY_MAIL = 'agy@example.test';
export const CODEX_MAIL = 'cox@example.test';

/** What `codex app-server` printed in the measurement: two replies and a notification between them; the fields no pattern names carry marks. */
export const codexOut = (over: { readonly email?: unknown; readonly primary?: unknown; readonly secondary?: unknown; readonly plan?: unknown; readonly rateLimits?: unknown; readonly account?: unknown; readonly userAgent?: unknown } = {}): string => [
  { id: 1, result: { userAgent: 'userAgent' in over ? over.userAgent : 'coai/0.171.0 (Ubuntu 24.4.0; x86_64) coai', codexHome: '/x', platformFamily: 'unix', platformOs: 'linux' } },
  { method: 'remoteControl/status/changed', params: { status: 'disabled', installationId: 'INSTALLATION-MARK' } },
  { id: 3, result: { ordinaryUsageAllowed: true, rateLimits: over.rateLimits ?? { limitId: 'codex', primary: over.primary ?? { usedPercent: 19, windowDurationMins: 10080, resetsAt: 1796123826 }, secondary: over.secondary ?? null, planType: over.plan ?? 'prolite' }, rateLimitResetCredits: { credits: [{ id: 'RESET-CREDIT-MARK' }] } } },
  { method: 'account/updated', params: { authMode: 'chatgpt', planType: 'prolite' } },
  { id: 2, result: { account: over.account ?? { type: 'chatgpt', email: 'email' in over ? over.email : CODEX_MAIL, planType: 'prolite', workspaceName: null }, userId: 'USER-ID-MARK', workspaceRouting: { chatgptAccountId: 'ACCOUNT-ID-MARK' } } },
].map((one) => JSON.stringify(one)).join('\n') + '\n';

/** The measured output of `agy -p /quota --output-format json`: two groups of two buckets; the third-party ones are full (the epoch is "not started"). */
export const quotaJson = (over: Readonly<Record<string, unknown>> = {}, buckets?: readonly unknown[]): string => JSON.stringify({
  conversation_id: '', status: 'SUCCESS', response: 'RESPONSE-MARK', duration_seconds: 0, num_turns: 0,
  usage: { input_tokens: 0, output_tokens: 0, total_tokens: 0 },
  command: {
    name: 'usage',
    data: {
      description: 'DESCRIPTION-MARK',
      groups: [{ name: 'Gemini Models', description: 'GROUP-MARK', buckets: buckets ?? [
        { id: 'gemini-weekly', name: 'Weekly Limit Remaining', window: 'weekly', remaining_fraction: 0.5998565554618835, reset_time: '2026-12-03T07:42:14Z' },
        { id: 'gemini-5h', name: 'Five Hour Limit Remaining', window: '5h', remaining_fraction: 0.920835018157959, reset_time: '2026-11-27T21:00:41Z' },
      ] }, { name: 'Claude and GPT models', buckets: [
        { id: '3p-weekly', window: 'weekly', remaining_fraction: 1, reset_time: '1970-01-01T00:00:00Z' },
        { id: '3p-5h', window: '5h', remaining_fraction: 1, reset_time: '1970-01-01T00:00:00Z' },
      ] }],
    },
  },
  ...over,
}) + '\n';

/** agy's log: the real file is in `log/` and `cli.log` is a link to it. The lines are agy's own; the secret mark is not an account. */
export function agyLog(t: Tree, email: string, extra: readonly string[] = []): void {
  const folder = join(t.home, '.gemini', 'antigravity-cli');
  write(join(folder, 'log', 'cli-1.log'), [`I1127 17:23:21.000000 1 server.go:1] started LOG-SECRET-MARK`, `I1127 17:23:22.016270 1 server_oauth.go:221] applyAuthResult: email=${email}, authMethod=consumer, quotaProject=`, ...extra, ''].join('\n'));
  rmSync(join(folder, 'cli.log'), { force: true });
  symlinkSync('log/cli-1.log', join(folder, 'cli.log'));
}

/** The shell function that makes the script's `sleep 2` instant: the false programs need no input, and a run is two seconds shorter. A run that measures time does not have it. */
export const FAST_SLEEP = 'sleep() { :; }\n';

export const put = (t: Tree, name: string, text: string): void => write(join(t.fx, name), text);

export const USAGE_TEXT = (extra = ''): string => `You are currently using your subscription to power your Claude Code usage\n\n${LINES.join('\n')}\n\nWhat's contributing to your usage?\n${extra}`;
export const usageJson = (result: string, over: Readonly<Record<string, unknown>> = {}): string => JSON.stringify({
  type: 'result', subtype: 'success', is_error: false, num_turns: 0, total_cost_usd: 0, duration_api_ms: 0, result, ...over,
});

/** The measured fixtures of Claude Code: the 14 keys of the account JSON, the usage JSON, the version line. */
export function claudeFixtures(t: Tree, over: { readonly auth?: string; readonly usage?: string } = {}): void {
  put(t, 'claude.auth', over.auth ?? JSON.stringify(ACCOUNT));
  put(t, 'claude.version', '2.1.326 (Claude Code)\n');
  put(t, 'claude.usage', over.usage ?? usageJson(USAGE_TEXT('Requests in the last 24 hours: 3\n')));
}

/**
 * The digest the first reply of a place with this account makes (§ R2.2, D5): the sha256 of the account lines as the script prints them. Made here from the fixture, so a
 * test of the usage mode does not need the first mode to have run (it would start `claude` once more and move every count).
 */
export function digestOf(t: Tree): string {
  const path = join(t.fx, 'claude.auth');
  const account = ((): Record<string, unknown> | undefined => {
    try {
      return existsSync(path) ? JSON.parse(readFileSync(path, 'utf8')) as Record<string, unknown> : undefined;
    } catch {
      return undefined;
    }
  })();
  if (account === undefined || account['loggedIn'] !== true) {
    return '0'.repeat(64);
  }
  const key = (name: string, value: unknown): readonly string[] => (typeof value === 'string' && value !== '' ? [`:${name} ${value}`] : []);
  const lines = ['COAI-VENDOR claude found', ...key('email', account['email']), ...key('org', account['orgName']), ...key('plan', account['subscriptionType'])];

  return createHash('sha256').update(`${lines.join('\n')}\n`).digest('hex');
}

/** The operands of a call: the mode, and for the usage mode the digest of the place's fixture. */
export const operandsOf = (t: Tree, mode: AccountsMode): readonly string[] => (mode === 'claude-usage' ? [mode, digestOf(t)] : [mode]);

export interface Outcome { readonly code: number; readonly stdout: string; readonly stderr: string }

export function started(shell: Shell, t: Tree, operands: readonly string[]): ChildProcess {
  return spawn(shell.path, [...shell.args, ...SHELL_ARGS, ...operands], { cwd: t.root, env: { HOME: t.home, PATH: t.bin }, stdio: ['pipe', 'pipe', 'pipe'] });
}

/** Run a script by `<shell> -s -- <operands>` on stdin; the environment holds NOTHING but HOME and PATH (the caller's PATH is a folder of decoys). The pinned text gets the tree's prelude first. */
export function run(shell: Shell, t: Tree, operands: readonly string[], script: string = ACCOUNTS_SCRIPT, limit = 25_000): Promise<Outcome> {
  const sent = script === ACCOUNTS_SCRIPT ? `${t.prelude}${script}` : script;

  return new Promise((resolve, reject) => {
    const child = started(shell, t, operands);
    let stdout = '';
    let stderr = '';
    child.stdout?.setEncoding('utf8');
    child.stdout?.on('data', (text: string) => {
      stdout += text;
    });
    child.stderr?.setEncoding('utf8');
    child.stderr?.on('data', (text: string) => {
      stderr += text;
    });
    const timer = setTimeout(() => {
      child.kill('SIGKILL');
      reject(new Error(`the script did not end within ${limit / 1000} s: ${stdout.slice(-300)}`));
    }, limit);
    child.on('error', (error) => {
      clearTimeout(timer);
      reject(new Error(`the shell could not be started: ${error.message}`));
    });
    child.on('close', (code) => {
      clearTimeout(timer);
      resolve({ code: code ?? -1, stdout, stderr });
    });
    child.stdin?.on('error', () => undefined);
    child.stdin?.end(sent);
  });
}

export const logLines = (t: Tree): readonly string[] => (existsSync(join(t.fx, 'log')) ? readFileSync(join(t.fx, 'log'), 'utf8').split('\n').filter((line) => line.length > 0) : []);
export const calls = (t: Tree, name: string): readonly string[] => logLines(t).filter((line) => line.startsWith(`${name} `));
export const argsOf = (line: string): string => line.split(' ')[2] ?? '';
export const envFiles = (t: Tree): readonly string[] => readdirSync(t.fx).filter((name) => name.startsWith('env.')).map((name) => readFileSync(join(t.fx, name), 'utf8'));
export const lines = (outcome: Outcome): readonly string[] => outcome.stdout.split('\n').filter((line) => line.length > 0);

export type FirstRead = Extract<AccountsRead, { kind: 'read' }>;
export type UsageRead = Extract<AccountsRead, { kind: 'claude-only' }>;

/** The first mode, run and read: always the `read` arm. */
export async function read(shell: Shell, t: Tree, mode: 'no-claude-usage'): Promise<{ readonly outcome: Outcome; readonly got: FirstRead }> {
  const outcome = await run(shell, t, operandsOf(t, mode));
  const got = readAccounts(outcome, mode, NOW);
  assert.equal(got.kind, 'read', `the reply is not read (${JSON.stringify(got)}): ${outcome.stdout.slice(0, 400)}`);

  return { outcome, got: got as FirstRead };
}

/** The usage mode, run and read: always the `claude-only` arm. */
export async function readUsage(shell: Shell, t: Tree): Promise<{ readonly outcome: Outcome; readonly got: UsageRead }> {
  const outcome = await run(shell, t, operandsOf(t, 'claude-usage'));
  const got = readAccounts(outcome, 'claude-usage', NOW);
  assert.equal(got.kind, 'claude-only', `the reply is not read (${JSON.stringify(got)}): ${outcome.stdout.slice(0, 400)}`);

  return { outcome, got: got as UsageRead };
}

export const whole = (outcome: Outcome): void => {
  assert.ok(outcome.stdout.startsWith('COAI-ACCOUNTS 1\n') && outcome.stdout.endsWith('COAI-ACCOUNTS-END\n'), `the frame is not whole: ${JSON.stringify(outcome.stdout.slice(-200))}`);
  assert.equal(outcome.code, 0);
};

export const MODES: readonly AccountsMode[] = ['claude-usage', 'no-claude-usage'];

/** A folder that holds `dev/null` (an empty file) and nothing else. */
export function scratch(): string {
  const folder = ownedTemp('accounts-dev');
  assert.ok(!/[\s'"\\$`]/u.test(folder), `the scratch folder ${folder} holds a character the derived text cannot carry`);
  write(join(folder, 'dev', 'null'), '');

  return folder;
}
export const AUTH_ARGS = '[auth][status][--json]';
export const VERSION_ARGS = '[--version]';
export const QUOTA_ARGS = '[-p][/quota][--output-format][json]';
export const APP_SERVER_ARGS = '[app-server]';
export const USAGE_ARGS = '[-p][/usage][--output-format][json][--no-session-persistence][--strict-mcp-config][--setting-sources][]';
export const CREDENTIAL_FILES = ['.claude/.credentials.json', '.claude.json', '.codex/auth.json', '.gemini/antigravity-cli/antigravity-oauth-token'];
export const SECRET_JSON = '{"accessToken":"sk-ant-oat01-SECRET-MARK-0123456789abcdef"}\n';
export const YEAR_2001 = 978_307_200;

export function plantCredentials(t: Tree): readonly string[] {
  const files = CREDENTIAL_FILES.map((name) => join(t.home, name));
  for (const file of files) {
    write(file, SECRET_JSON, 0o600);
    utimesSync(file, YEAR_2001, YEAR_2001);
  }
  // agy's own log is read, for one line: its other lines hold a secret that must not leave
  agyLog(t, AGY_MAIL, ['I1127 17:23:23.000000 1 auth.go:1] token=sk-ant-oat01-SECRET-MARK-0123456789abcdef']);

  return files;
}
/** The seconds a run took, and the outcome. */
export async function timed(shell: Shell, t: Tree, mode: AccountsMode): Promise<{ readonly seconds: number; readonly outcome: Outcome }> {
  const began = Date.now();
  const outcome = await run(shell, t, operandsOf(t, mode), ACCOUNTS_SCRIPT, 30_000);

  return { seconds: (Date.now() - began) / 1000, outcome };
}

export function pidsOf(t: Tree): readonly number[] {
  const logged2 = logLines(t).map((line) => Number(line.split(' ')[1]));
  const children = existsSync(join(t.fx, 'children')) ? readFileSync(join(t.fx, 'children'), 'utf8').split('\n').filter((line) => line !== '').map(Number) : [];

  return [...logged2, ...children].filter((pid) => Number.isInteger(pid) && pid > 1);
}

export const alive = (pid: number): boolean => {
  try {
    process.kill(pid, 0);

    return true;
  } catch {
    return false;
  }
};

export async function noneAlive(t: Tree): Promise<void> {
  for (let tries = 0; tries < 20 && pidsOf(t).some(alive); tries += 1) {
    await new Promise((resolve) => setTimeout(resolve, 100));
  }
  assert.deepEqual(pidsOf(t).filter(alive), [], 'a program of a hang case is still alive');
}
/** The lines of Codex's part: those before agy's. */
export const codexLinesOf = (outcome: Outcome): readonly string[] => {
  const all = lines(outcome);
  const end = all.findIndex((line) => line.startsWith('COAI-VENDOR agy '));

  return (end < 0 ? all : all.slice(0, end)).filter((line) => line.startsWith(':window ') || line.startsWith(':plan ') || line.startsWith(':account ') || line.startsWith(':version ') || line.startsWith('COAI-USAGE codex'));
};

export async function codexWith(shell: Shell, out: string): Promise<readonly string[]> {
  const t = tree({ jq: true });
  put(t, 'codex.out', out);

  return codexLinesOf((await read(shell, t, 'no-claude-usage')).outcome);
}
/** The lines of agy's part: from its marker to the end line. */
export const agyLinesOf = (outcome: Outcome): readonly string[] => {
  const all = lines(outcome);
  const at = all.findIndex((line) => line.startsWith('COAI-VENDOR agy '));

  return at < 0 ? [] : all.slice(at).filter((line) => line.startsWith(':quota ') || line.startsWith(':account ') || line.startsWith('COAI-USAGE agy') || line.startsWith('COAI-VENDOR agy'));
};

export async function agyWith(shell: Shell, text: string, code?: string): Promise<readonly string[]> {
  const t = tree({ jq: true });
  put(t, 'agy.quota', text);
  if (code !== undefined) {
    put(t, 'agy.quota.code', code);
  }

  return agyLinesOf((await read(shell, t, 'no-claude-usage')).outcome);
}
