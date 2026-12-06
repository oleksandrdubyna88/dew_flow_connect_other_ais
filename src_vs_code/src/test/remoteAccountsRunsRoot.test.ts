import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { chmodSync, mkdirSync, readFileSync, rmSync, symlinkSync } from 'node:fs';
import { join } from 'node:path';
import { readAccounts } from '../remoteAccountsReply';
import { NOW } from './accountsFrames';
import {
  onPath, JQ, jqTest, Tree, ACCOUNT, CLAUDE, AGY, write, tree, AGY_MAIL, codexOut, agyLog, put, claudeFixtures, Outcome, run, logLines, calls, lines, read,
  readUsage, codexWith, agyLinesOf,
} from './accountsRunsHarness';

/**
 * The REAL accounts script, run by a real shell (the harness is `accountsRunsHarness.ts`): as UID 0 — a program another user can write is refused, a vendor program that is writable
 * keeps its warning — and the review of CodeRabbit on PR #1066.
 */
// ───────────────── the UID-0 runs (E3S1-T20 … T26, spec E3.S1 § W8 and § W14): tests of THIS text ─────────────────

/**
 * The prelude that makes a run that is not root stand for UID 0 (spec E3.S1, § W8): `id` prints 0; `stat` answers the real owner and mode with the test's own UID
 * written as 0, answers `0 755` for the folders ABOVE the test's root (a runner's temporary folder is open to all) and for the system tools, and leaves the owner as it
 * is under a folder the test names `other`. The script keeps what `command -v stat` answered, so `command` answers the function's name for `stat`. `relative` makes
 * `command -v` answer a name with no path for those programs. The pinned text is unchanged and is what runs; this prelude is not combined with `hiding`.
 */
function uid0Prelude(t: Tree, relative: readonly string[] = [], claimed: Readonly<Record<string, string>> = {}): string {
  const realStat = onPath('stat');
  assert.ok(realStat !== undefined, 'no stat on this machine');
  assert.ok(/^[A-Za-z0-9._/-]+$/u.test(t.root), `the root ${t.root} holds a character the prelude's patterns cannot carry`);
  const other = join(t.root, 'other');
  const uid = process.getuid?.() ?? 0;

  return `id() { printf '0\\n'; }
stat() {
  if [ "$2" != '%u %a' ]; then ${realStat} "$@"; return; fi
  case $4 in
    ${t.root}|${t.root}/*)
      coai_so=$(${realStat} "$@") || return 1
      coai_ow=\${coai_so%% *}
      coai_md=\${coai_so#* }
      case $4 in
        ${other}|${other}/*) ;;
        *) if [ "$coai_ow" = ${uid} ]; then coai_ow=0; fi ;;
      esac
      printf '%s %s\\n' "$coai_ow" "$coai_md"
      ;;
    *) printf '0 755\\n' ;;
  esac
}
command() {
  [ "$1" = -v ] || return 127
  case $2 in stat|id) printf '%s\\n' "$2"; return 0 ;; esac
  case " ${relative.join(' ')} " in *" $2 "*) printf '%s\\n' "$2"; return 0 ;; esac
${Object.entries(claimed).map(([name, path]) => `  case $2 in ${name}) printf '%s\\n' ${path}; return 0 ;; esac`).join('\n')}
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

/** A tree that stands for UID 0 with everything closed: the account, the false programs in the home folder. Its `sleep` is the real one: a UID 0 run refuses a shell function there. */
function rootTree(relative: readonly string[] = []): Tree {
  const t = tree({ jq: true });
  claudeFixtures(t);
  t.prelude = uid0Prelude(t, relative);

  return t;
}

jqTest('E3S1-T20: as UID 0, all closed — the three parts, and claude and agy each record a start', async (shell) => {
  const t = rootTree();
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.claude.state === 'found' && got.codex.state === 'found' && got.agy.state === 'found', JSON.stringify(got));
  assert.ok(calls(t, 'claude').length >= 2, 'claude was not started');
  assert.equal(calls(t, 'agy').length, 2, 'agy was not started twice (version, quota)');
  assert.equal(calls(t, 'codex').length, 1, 'codex was not started');
  assert.ok(!outcome.stdout.includes(':path'), 'a :path line in a read that was whole');
  // the usage mode as UID 0 too
  const usage = await readUsage(shell, t);
  assert.ok(usage.got.claude.state === 'found' && usage.got.claude.usage.state === 'read', JSON.stringify(usage.got));
});

const warnLines = (outcome: Outcome): readonly string[] => lines(outcome).filter((line) => line.startsWith(':unsafe-path '));

jqTest('E3S1-T21: as UID 0, root\'s ~/.local/bin writable by its group (the owner\'s decision of 2026-11-27) — claude, codex and agy are read and started, each with one :unsafe-path line of that folder, and nothing is refused', async (shell) => {
  const t = rootTree();
  chmodSync(t.local, 0o775);
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.claude.state === 'found' && got.codex.state === 'found' && got.agy.state === 'found', outcome.stdout);
  assert.deepEqual(warnLines(outcome), [`:unsafe-path ${t.local}`, `:unsafe-path ${t.local}`, `:unsafe-path ${t.local}`]);
  assert.ok(got.claude.state === 'found' && got.claude.unsafePath === t.local && got.agy.state === 'found' && got.agy.unsafePath === t.local && got.codex.state === 'found' && got.codex.unsafePath === t.local);
  assert.ok(!outcome.stdout.includes('COAI-BAD') && !outcome.stdout.includes(':path ') && !outcome.stdout.includes(' unsafe'), 'something was refused');
  assert.ok(calls(t, 'claude').length >= 1 && calls(t, 'agy').length === 2 && calls(t, 'codex').length === 1, 'a vendor was not started');
  // the usage mode says it for Claude too, and the digest does not change
  const usage = await readUsage(shell, t);
  assert.ok(usage.got.claude.state === 'found' && usage.got.claude.unsafePath === t.local && usage.got.claude.usage.state === 'read', JSON.stringify(usage.got));
  // closed again: no warning at all
  chmodSync(t.local, 0o755);
  const closed = await read(shell, t, 'no-claude-usage');
  assert.deepEqual(warnLines(closed.outcome), []);
  assert.ok(closed.got.claude.state === 'found' && !('unsafePath' in closed.got.claude));
});

jqTest('E3S1-T21: as UID 0, a TOOL (sed) behind a link into a folder open to all is still refused — COAI-BAD unsafe with that folder, and no program of the place is started', async (shell) => {
  const t = rootTree();
  const open = join(t.root, 'open');
  mkdirSync(open, { recursive: true });
  chmodSync(open, 0o777);
  const sed = onPath('sed');
  assert.ok(sed !== undefined, 'no sed on this machine');
  symlinkSync(sed as string, join(open, 'sed-real'));
  symlinkSync(join(open, 'sed-real'), join(t.local, 'sed'));
  const outcome = await run(shell, t, ['no-claude-usage']);
  assert.deepEqual(lines(outcome), ['COAI-ACCOUNTS 1', 'COAI-BAD unsafe', `:path ${open}`, 'COAI-ACCOUNTS-END']);
  assert.deepEqual(readAccounts(outcome, 'no-claude-usage', NOW), { kind: 'unreadable', why: 'unsafe', path: open });
  assert.deepEqual(logLines(t), [], 'a program of the place was started');
});

jqTest('E3S1-T22: as UID 0, claude is a link whose target sits in a folder open to all — it is read and started with that folder in its warning; agy beside it has none', async (shell) => {
  const t = rootTree();
  const open = join(t.root, 'open');
  mkdirSync(open, { recursive: true });
  chmodSync(open, 0o777);
  write(join(open, 'claude-real'), CLAUDE(t.fx), 0o755);
  rmSync(join(t.local, 'claude'), { force: true });
  symlinkSync(join(open, 'claude-real'), join(t.local, 'claude'));
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.claude.state === 'found' && got.claude.unsafePath === open, outcome.stdout);
  assert.ok(calls(t, 'claude').length >= 1, 'claude was not started');
  assert.ok(got.agy.state === 'found' && !('unsafePath' in got.agy));
  assert.equal(calls(t, 'agy').length, 2, 'agy beside it was not read');
  assert.deepEqual(warnLines(outcome), [`:unsafe-path ${open}`]);
});

jqTest('E3S1-T23: as UID 0, agy is another owner\'s file behind an absolute link — it is read and started with that folder in its warning; claude beside it has none', async (shell) => {
  const t = rootTree();
  const other = join(t.root, 'other');
  mkdirSync(other, { recursive: true });
  write(join(other, 'agy-real'), AGY(t.fx), 0o755);
  rmSync(join(t.local, 'agy'), { force: true });
  symlinkSync(join(other, 'agy-real'), join(t.local, 'agy'));
  const { got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.agy.state === 'found' && got.agy.unsafePath === other, JSON.stringify(got.agy));
  assert.equal(calls(t, 'agy').length, 2, 'agy was not started');
  assert.ok(got.claude.state === 'found' && !('unsafePath' in got.claude));
  assert.ok(calls(t, 'claude').length >= 1, 'claude beside it was not read');
});

/** A false claude that starts with this first line (a script's `#!`), as UID 0: its interpreter is a wrapper that runs `sh` and stands in a folder open to all. */
function claudeBehind(t: Tree, first: (open: string) => string): string {
  const open = join(t.root, 'open');
  mkdirSync(open, { recursive: true });
  chmodSync(open, 0o777);
  write(join(open, 'interp-real'), '#!/bin/sh\nexec /bin/sh "$@"\n', 0o755);
  symlinkSync(join(open, 'interp-real'), join(t.local, 'fakenode'));
  write(join(t.local, 'claude'), CLAUDE(t.fx).replace('#!/bin/sh', first(open)), 0o755);

  return open;
}

jqTest('R3-S3: as UID 0, the interpreter of a vendor script is checked too — `#!/usr/bin/env fakenode` with fakenode in a folder open to all: claude is read and started, and the warning names that folder', async (shell) => {
  const t = rootTree();
  const open = claudeBehind(t, () => '#!/usr/bin/env fakenode');
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.claude.state === 'found' && got.claude.unsafePath === open, outcome.stdout);
  assert.ok(calls(t, 'claude').length >= 1, 'claude was not started');
  assert.deepEqual(warnLines(outcome), [`:unsafe-path ${open}`]);
  assert.ok(got.agy.state === 'found' && !('unsafePath' in got.agy) && got.codex.state === 'found' && !('unsafePath' in got.codex), 'a warning of another vendor');
});

jqTest('R3-S3: …an absolute interpreter, `env -S` with a variable before the name, and the vendor\'s own path keeps the first warning; a closed interpreter warns of nothing', async (shell) => {
  const absolute = rootTree();
  const open = claudeBehind(absolute, (folder) => `#!${folder}/interp-real`);
  const a = await read(shell, absolute, 'no-claude-usage');
  assert.ok(a.got.claude.state === 'found' && a.got.claude.unsafePath === open, a.outcome.stdout);
  const withOptions = rootTree();
  const folder = claudeBehind(withOptions, () => '#!/usr/bin/env -S FOO=bar fakenode');
  const b = await read(shell, withOptions, 'no-claude-usage');
  assert.ok(b.got.claude.state === 'found' && b.got.claude.unsafePath === folder, b.outcome.stdout);
  const closed = rootTree();
  write(join(closed.local, 'claude'), CLAUDE(closed.fx).replace('#!/bin/sh', '#!/usr/bin/env sh'), 0o755);
  const c = await read(shell, closed, 'no-claude-usage');
  assert.ok(c.got.claude.state === 'found' && !('unsafePath' in c.got.claude), c.outcome.stdout);
  assert.deepEqual(warnLines(c.outcome), []);
  // the vendor's own folder fails first: the warning names it, and the interpreter's is not added
  const both = rootTree();
  chmodSync(both.local, 0o775);
  claudeBehind(both, () => '#!/usr/bin/env fakenode');
  const d = await read(shell, both, 'no-claude-usage');
  assert.ok(d.got.claude.state === 'found' && d.got.claude.unsafePath === both.local, d.outcome.stdout);
});

jqTest('R3-S5: as UID 0, agy\'s log is checked before it is read — a folder of its path open to others: no :account line, and agy is still read; a closed path gives it', async (shell) => {
  const t = rootTree();
  const log = join(t.home, '.gemini', 'antigravity-cli', 'log');
  chmodSync(log, 0o775);
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.agy.state === 'found' && got.agy.email === '' && got.agy.usage.state === 'read', outcome.stdout);
  assert.ok(!outcome.stdout.includes(':account agy@') && !outcome.stdout.includes(AGY_MAIL), 'the account of an agy log that others can write was sent');
  assert.ok(!outcome.stdout.includes('COAI-BAD') && !outcome.stdout.includes(' unsafe'), 'a refusal');
  chmodSync(log, 0o755);
  const closed = await read(shell, t, 'no-claude-usage');
  assert.ok(closed.got.agy.state === 'found' && closed.got.agy.email === AGY_MAIL, closed.outcome.stdout);
  // the link cli.log leads to a file in a folder open to all: the same
  const t2 = rootTree();
  const open = join(t2.root, 'open');
  mkdirSync(open, { recursive: true });
  chmodSync(open, 0o777);
  rmSync(join(t2.home, '.gemini', 'antigravity-cli', 'cli.log'), { force: true });
  write(join(open, 'cli-x.log'), 'I1127 17:23:22.016270 1 server_oauth.go:221] applyAuthResult: email=agy@example.test, authMethod=consumer\n');
  symlinkSync(join(open, 'cli-x.log'), join(t2.home, '.gemini', 'antigravity-cli', 'cli.log'));
  const second = await read(shell, t2, 'no-claude-usage');
  assert.ok(second.got.agy.state === 'found' && second.got.agy.email === '', second.outcome.stdout);
});

// ───────────────── the review of CodeRabbit on PR #1066 ─────────────────

// the cap is the 254 of RFC 5321 (the feature review, 2026-12-01); it was 120
const LONG_VALID = `${'a'.repeat(60)}@${'b'.repeat(190)}.test`;
const AT_CAP = `${'a'.repeat(64)}@${'b'.repeat(184)}.test`;

jqTest('R3-CR7: an email is judged whole, and one longer than the 254 that are sent is not sent at all — never cut into another address that looks valid; the cap itself is sent', async (shell) => {
  assert.equal(LONG_VALID.length > 254 && AT_CAP.length === 254, true, 'the fixtures are not at their sizes');
  // Codex
  assert.deepEqual((await codexWith(shell, codexOut({ email: LONG_VALID }))).filter((line) => line.startsWith(':account')), [], 'Codex: an address of 256 characters');
  assert.deepEqual((await codexWith(shell, codexOut({ email: AT_CAP }))).filter((line) => line.startsWith(':account')), [`:account ${AT_CAP}`], 'Codex: 254 characters are sent whole');
  // Claude: the account is then not known, the rest of the answer stays
  for (const [email, expected] of [[LONG_VALID, []], [AT_CAP, [`:email ${AT_CAP}`]]] as const) {
    const t = tree({ jq: true });
    claudeFixtures(t, { auth: JSON.stringify({ ...ACCOUNT, email }) });
    const { outcome } = await read(shell, t, 'no-claude-usage');
    assert.deepEqual(lines(outcome).filter((line) => line.startsWith(':email ')), expected, `Claude ${email.length}`);
    assert.ok(lines(outcome).includes('COAI-VENDOR claude found') && lines(outcome).includes(':org Example Org'));
  }
  // agy's log
  for (const [email, expected] of [[LONG_VALID, []], [AT_CAP, [`:account ${AT_CAP}`]]] as const) {
    const t = tree({ jq: true });
    agyLog(t, email);
    assert.deepEqual(agyLinesOf((await read(shell, t, 'no-claude-usage')).outcome).filter((line) => line.startsWith(':account ')), expected, `agy ${email.length}`);
  }
});

jqTest('R3-CR7 (the review of PR #1072): the domain bound follows the 254 in all — a one character local part with a 252 character domain is sent whole, and 255 in all is not', async (shell) => {
  const domain = `${['b'.repeat(60), 'b'.repeat(60), 'b'.repeat(60), 'b'.repeat(60)].join('.')}.testcase`;
  const fits = `a@${domain}`;
  const over = `ab@${domain}`;
  assert.deepEqual([domain.length, fits.length, over.length], [252, 254, 255]);
  assert.deepEqual((await codexWith(shell, codexOut({ email: fits }))).filter((line) => line.startsWith(':account')), [`:account ${fits}`], 'Codex');
  assert.deepEqual((await codexWith(shell, codexOut({ email: over }))).filter((line) => line.startsWith(':account')), [], 'Codex, 255');
  for (const [email, expected] of [[fits, [`:email ${fits}`]], [over, []]] as const) {
    const t = tree({ jq: true });
    claudeFixtures(t, { auth: JSON.stringify({ ...ACCOUNT, email }) });
    assert.deepEqual(lines((await read(shell, t, 'no-claude-usage')).outcome).filter((line) => line.startsWith(':email ')), expected, `Claude ${email.length}`);
  }
  for (const [email, expected] of [[fits, [`:account ${fits}`]], [over, []]] as const) {
    const t = tree({ jq: true });
    agyLog(t, email);
    assert.deepEqual(agyLinesOf((await read(shell, t, 'no-claude-usage')).outcome).filter((line) => line.startsWith(':account ')), expected, `agy ${email.length}`);
  }
});

jqTest('R3-CR7 (the feature review): the email of Claude is bounded in BYTES, so a reply line stays under 512 bytes — 254 bytes are sent whole, more are not, and no reply is too long for the parser', async (shell) => {
  const fits = `${'€'.repeat(80)}@example.test`; // 240 + 13 = 253 bytes
  const over = `${'€'.repeat(90)}@example.test`; // 270 + 13 = 283 bytes, 103 characters
  for (const [email, expected] of [[fits, [`:email ${fits}`]], [over, []]] as const) {
    const t = tree({ jq: true });
    claudeFixtures(t, { auth: JSON.stringify({ ...ACCOUNT, email }) });
    const { outcome } = await read(shell, t, 'no-claude-usage');
    assert.deepEqual(lines(outcome).filter((line) => line.startsWith(':email ')), expected, `Claude ${Buffer.byteLength(email)} bytes`);
    assert.ok(lines(outcome).every((line) => Buffer.byteLength(line) <= 512), 'a reply line is over 512 bytes');
  }
});

jqTest('R3-T6 (the feature review): the version of codex app-server is the token after the first "/" of the userAgent of its initialize reply — in the closed form only; no extra process', async (shell) => {
  const versions = async (userAgent: unknown): Promise<readonly string[]> => (await codexWith(shell, codexOut({ userAgent }))).filter((line) => line.startsWith(':version '));
  assert.deepEqual(await versions('coai/0.171.0 (Ubuntu 24.4.0; x86_64) coai'), [':version 0.171.0']);
  assert.deepEqual(await versions('coai/0.171.0'), [':version 0.171.0']);
  assert.deepEqual(await versions('a/b/1.2'), [], 'the token after the FIRST slash is the version: "b" is not');
  for (const bad of ['coai', 'coai/', 'coai/ 0.1', 'coai/v0.171.0', 'coai/0.171.0-beta', 'coai/0.1;id', `coai/${'1'.repeat(33)}`, 'coai/$(id)', 42, null, { x: 1 }, '']) {
    assert.deepEqual(await versions(bad), [], `${JSON.stringify(bad)} was sent as a version`);
  }
  const t = tree({ jq: true });
  put(t, 'codex.out', codexOut());
  await read(shell, t, 'no-claude-usage');
  assert.equal(calls(t, 'codex').length, 1, 'the version cost another start of codex');
  const missing = codexOut().split('\n').filter((line) => !line.includes('"id":1')).join('\n');
  assert.deepEqual((await codexWith(shell, missing)).filter((line) => line.startsWith(':version ')), [], 'no initialize reply, no version');
});

jqTest('R3-CR3: as UID 0, `#!/some/folder/env name` — the env program itself is checked first: in a folder open to all it warns with that folder, whatever the named interpreter is', async (shell) => {
  const t = rootTree();
  const open = join(t.root, 'open');
  mkdirSync(open, { recursive: true });
  chmodSync(open, 0o777);
  symlinkSync('/usr/bin/env', join(open, 'env'));
  write(join(t.local, 'fakenode'), '#!/bin/sh\nexec /bin/sh "$@"\n', 0o755);
  write(join(t.local, 'claude'), CLAUDE(t.fx).replace('#!/bin/sh', `#!${open}/env fakenode`), 0o755);
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.claude.state === 'found' && got.claude.unsafePath === open, outcome.stdout);
  assert.ok(calls(t, 'claude').length >= 1, 'claude was not started');
  assert.deepEqual(warnLines(outcome), [`:unsafe-path ${open}`], 'one warning, the first that failed');
});

jqTest('R3-CR4: as UID 0, a vendor that stops early keeps its :unsafe-path warning — Claude signed out, Claude whose account command printed nothing, and the row shows it', async (shell) => {
  const signedOut = rootTree();
  chmodSync(signedOut.local, 0o775);
  claudeFixtures(signedOut, { auth: '{"loggedIn":false}' });
  put(signedOut, 'claude.auth.code', '1');
  const one = await read(shell, signedOut, 'no-claude-usage');
  assert.ok(lines(one.outcome).includes('COAI-VENDOR claude signed-out') && lines(one.outcome).includes(`:unsafe-path ${signedOut.local}`), one.outcome.stdout);
  assert.deepEqual(one.got.claude, { state: 'signed-out', unsafePath: signedOut.local });
  const noJson = rootTree();
  chmodSync(noJson.local, 0o775);
  claudeFixtures(noJson, { auth: 'this is not json' });
  const two = await read(shell, noJson, 'no-claude-usage');
  assert.deepEqual(two.got.claude, { state: 'unreadable', why: 'auth', unsafePath: noJson.local });
  const closed = rootTree();
  claudeFixtures(closed, { auth: '{"loggedIn":false}' });
  put(closed, 'claude.auth.code', '1');
  assert.deepEqual((await read(shell, closed, 'no-claude-usage')).got.claude, { state: 'signed-out' }, 'a closed path says no warning');
});

jqTest('E3S1-T24: as UID 0, a tool (jq) writable by others — COAI-BAD unsafe with its path, and NO program of that place records a start', async (shell) => {
  const t = rootTree();
  const copy = join(t.local, 'jq');
  rmSync(copy, { force: true });
  write(copy, readFileSync(JQ as string, 'utf8'), 0o777);
  chmodSync(copy, 0o777);
  const outcome = await run(shell, t, ['no-claude-usage']);
  assert.deepEqual(lines(outcome), ['COAI-ACCOUNTS 1', 'COAI-BAD unsafe', `:path ${copy}`, 'COAI-ACCOUNTS-END']);
  assert.deepEqual(readAccounts(outcome, 'no-claude-usage', NOW), { kind: 'unreadable', why: 'unsafe', path: copy });
  assert.deepEqual(logLines(t), [], 'a program of the place was started');
});

jqTest('E3S1-T25: as UID 0, 17 links in a row are warned and read; a link that points to itself is not found; a command -v answer that is not absolute is warned with a dash', async (shell) => {
  const t = rootTree();
  rmSync(join(t.local, 'claude'), { force: true });
  write(join(t.local, 'real-claude'), CLAUDE(t.fx), 0o755);
  // claude -> l1 -> l2 … -> l17 -> real-claude: 18 links
  let target = 'real-claude';
  for (let n = 17; n >= 1; n -= 1) {
    symlinkSync(target, join(t.local, `l${n}`));
    target = `l${n}`;
  }
  symlinkSync(target, join(t.local, 'claude'));
  rmSync(join(t.local, 'agy'), { force: true });
  // a link to itself is not found by `command -v` (the kernel says it loops), so the prelude claims its path: the walk is what refuses it, and agy is then asked to run by that path
  symlinkSync('agy', join(t.local, 'agy'));
  t.prelude = uid0Prelude(t, [], { agy: join(t.local, 'agy') });
  const { got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.claude.state === 'found' && got.claude.unsafePath !== undefined && got.claude.unsafePath !== null && got.claude.unsafePath.startsWith(t.local), JSON.stringify(got.claude));
  assert.ok(calls(t, 'claude').length >= 1, 'claude behind 18 links was not started');
  assert.ok(got.agy.state === 'found' && got.agy.unsafePath === join(t.local, 'agy'), JSON.stringify(got.agy));
  assert.deepEqual(calls(t, 'agy'), [], 'a link that loops cannot be started');
  // sixteen links are still followed, and need no warning for them
  const ok = rootTree();
  rmSync(join(ok.local, 'claude'), { force: true });
  write(join(ok.local, 'real-claude'), CLAUDE(ok.fx), 0o755);
  let to = 'real-claude';
  for (let n = 15; n >= 1; n -= 1) {
    symlinkSync(to, join(ok.local, `l${n}`));
    to = `l${n}`;
  }
  symlinkSync(to, join(ok.local, 'claude'));
  const sixteen = await read(shell, ok, 'no-claude-usage');
  assert.ok(sixteen.got.claude.state === 'found' && !('unsafePath' in sixteen.got.claude), '16 links are not followed');
  // a command -v answer with no path: claude is found by its name, runs, and the warning shows a dash
  const bare = rootTree(['claude']);
  const outcome = await run(shell, bare, ['no-claude-usage']);
  assert.ok(lines(outcome).includes('COAI-VENDOR claude found'), outcome.stdout);
  assert.ok(lines(outcome).includes(':unsafe-path -'), 'the relative answer is not shown');
  assert.ok(calls(bare, 'claude').length >= 1, 'claude was not started');
  const parsed = readAccounts(outcome, 'no-claude-usage', NOW);
  assert.ok(parsed.kind === 'read' && parsed.claude.state === 'found' && parsed.claude.unsafePath === null, JSON.stringify(parsed));
});

jqTest('E3S1-T26: not UID 0 — the folders of T21 and T22 start the tools and print no :path line; and with root\'s HOME a claude in ANOTHER home and one on the caller\'s PATH record no start', async (shell) => {
  const t = tree({ jq: true });
  claudeFixtures(t);
  chmodSync(t.local, 0o775);
  const open = join(t.root, 'open');
  mkdirSync(open, { recursive: true });
  chmodSync(open, 0o777);
  write(join(open, 'claude-real'), CLAUDE(t.fx), 0o755);
  rmSync(join(t.local, 'claude'), { force: true });
  symlinkSync(join(open, 'claude-real'), join(t.local, 'claude'));
  const { outcome, got } = await read(shell, t, 'no-claude-usage');
  assert.ok(got.claude.state === 'found' && got.agy.state === 'found', JSON.stringify(got));
  assert.ok(!outcome.stdout.includes(':path') && !outcome.stdout.includes('unsafe'), 'a :path line for a run that is not UID 0');
  assert.ok(calls(t, 'claude').length >= 1 && calls(t, 'agy').length === 2);

  const other = tree({ jq: true });
  claudeFixtures(other);
  const another = join(other.root, 'another-home', '.local', 'bin');
  mkdirSync(another, { recursive: true });
  write(join(another, 'claude'), CLAUDE(other.fx), 0o755);
  write(join(other.bin, 'claude'), CLAUDE(other.fx), 0o755);
  rmSync(join(other.local, 'claude'), { force: true });
  other.prelude = uid0Prelude(other);
  const root = await run(shell, other, ['no-claude-usage']);
  assert.ok(lines(root).includes('COAI-VENDOR claude absent'), root.stdout);
  assert.deepEqual(calls(other, 'claude'), [], 'a claude of another home or of the caller\'s PATH was started');
});

jqTest('E3S2-T23: leak, the path — a run that does not stand for UID 0 never prints a :path or :unsafe-path line; a warned path that holds a space is printed as -', async (shell) => {
  const plain = tree({ jq: true });
  claudeFixtures(plain);
  chmodSync(plain.local, 0o777);
  const outcome = await run(shell, plain, ['no-claude-usage']);
  assert.ok(!outcome.stdout.includes(':path') && !outcome.stdout.includes(':unsafe-path'), outcome.stdout);
  // as UID 0, a link whose target folder has a space in its name
  const t = rootTree();
  const spaced = join(t.root, 'open dir');
  mkdirSync(spaced, { recursive: true });
  chmodSync(spaced, 0o777);
  write(join(spaced, 'claude-real'), CLAUDE(t.fx), 0o755);
  rmSync(join(t.local, 'claude'), { force: true });
  symlinkSync(join(spaced, 'claude-real'), join(t.local, 'claude'));
  const root = await run(shell, t, ['no-claude-usage']);
  assert.ok(lines(root).includes('COAI-VENDOR claude found'), root.stdout);
  assert.ok(lines(root).includes(':unsafe-path -'), `the path with a space was printed: ${root.stdout}`);
  assert.ok(!root.stdout.includes('open dir'), 'the folder name is in stdout');
  const got = readAccounts(root, 'no-claude-usage', NOW);
  assert.ok(got.kind === 'read' && got.claude.state === 'found' && got.claude.unsafePath === null, JSON.stringify(got));
});
