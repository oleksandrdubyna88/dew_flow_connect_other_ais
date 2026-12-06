// The process half of the band, on a REAL receiver (E3 s2 t3 d3 and d4): the supervisor of hooks/coai.ts runs under the real /bin/sh with
// stand-in programs for coai-mcp. `claude plugin test` has no process, so this file is a plain Node test: `node --test tests/`.
// Every file it makes is in a temp folder. The real coai-mcp, the real HOME and the network are never touched.
import { spawn } from 'node:child_process'
import { chmodSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { after, test } from 'node:test'
import assert from 'node:assert/strict'

// The temp folder is the shared rules' owned folder (the repository's one binding of the token); its removal is registered with the test file's own after().
import { owned } from '../../../src_vs_code/scripts/owned.mjs'

import { CALL_TIMEOUT_S, EXIT_NO_SETSID, EXIT_OLD_BINARY, EXIT_TIMEOUT, judge, killArgv, launchArgv, SUPERVISOR } from '../hooks/coai.ts'

const root = owned.ownedDir({ after }, 'band-tree')

/** A stand-in for coai-mcp: its behaviour is chosen by BAND_MODE; it writes the pids it makes into BAND_DIR. */
const STAND_IN = `#!/bin/sh
echo $$ > "$BAND_DIR/prog.pid"
case "$BAND_MODE" in
  json) printf '%s' '{"phrases":[],"consultations":[],"failures":[]}' ;;
  old) exit 64 ;;
  sleep10) sleep 10 ;;
  tree)
    # a program that ignores TERM, a child that ignores it too, and a grandchild: the worst case of the SPEC
    trap '' TERM HUP INT
    ( trap '' TERM HUP INT; sleep 30 & echo $! > "$BAND_DIR/grand.pid"; wait ) &
    echo $! > "$BAND_DIR/child.pid"
    sleep 30 &
    echo $! > "$BAND_DIR/own.pid"
    wait ;;
esac
`

function standIn(name) {
  const dir = join(root, name)
  mkdirSync(dir, { recursive: true })
  const program = join(dir, 'coai mcp; $(touch injected)')
  writeFileSync(program, STAND_IN)
  chmodSync(program, 0o755)
  return { dir, program }
}

/** Runs the supervisor as the engine would: argv with no shell text of ours. Resolves with the exit code and the time it took, after its stdout and stderr have closed (so the stdout is whole). */
function run(argv, env, cwd) {
  const started = Date.now()
  return new Promise(resolve => {
    const child = spawn(argv[0], argv.slice(1), { env: { PATH: process.env.PATH, ...env }, cwd, stdio: ['ignore', 'pipe', 'pipe'] })
    let stdout = ''
    child.stdout.on('data', chunk => (stdout += chunk))
    child.on('close', (code, signal) => resolve({ code: code ?? 128, signal, stdout, ms: Date.now() - started, child }))
  })
}

/** Gone: no such process at all. A zombie is NOT gone: the SPEC wants the tree killed AND reaped when the call returns, so a member left unreaped fails the test. */
function isGone(pid) {
  return !existsSync(`/proc/${pid}`)
}

const pidOf = (dir, file) => Number(readFileSync(join(dir, file), 'utf8').trim())

test('the stand-in path holds a space, a semicolon and a command substitution, and none of it is run as text', async () => {
  const { dir, program } = standIn('inject')
  const r = await run(launchArgv(program, 2), { BAND_DIR: dir, BAND_MODE: 'json' })
  assert.equal(r.code, 0)
  assert.equal(r.stdout, '{"phrases":[],"consultations":[],"failures":[]}')
  assert.equal(existsSync(join(dir, 'injected')), false, 'a file name is data: `$(touch injected)` never ran')
  assert.equal(existsSync(join(process.cwd(), 'injected')), false)
})

test('exit 64 reaches the mod as exit 64, and judge turns it into the one line "too old"', async () => {
  const { dir, program } = standIn('old')
  const r = await run(launchArgv(program, 2), { BAND_DIR: dir, BAND_MODE: 'old' })
  assert.equal(r.code, EXIT_OLD_BINARY)
  const judged = judge({ kind: 'ran', exitCode: r.code, stdout: r.stdout, isTruncated: false }, program)
  assert.equal(judged.fault.kind, 'old')
})

test('a program that is missing gives exit 127, and judge gives the line "cannot run"', async () => {
  const r = await run(launchArgv(join(root, 'does-not-exist'), 2), {})
  assert.equal(r.code, 127)
  assert.equal(judge({ kind: 'ran', exitCode: r.code, stdout: '', isTruncated: false }, '/x/y').fault.kind, 'missing')
})

test('a program that sleeps 10 seconds is cut at the limit: exit 124, and the call is back in about the limit', async () => {
  const { dir, program } = standIn('sleep10')
  const r = await run(launchArgv(program, 1), { BAND_DIR: dir, BAND_MODE: 'sleep10' })
  assert.equal(r.code, EXIT_TIMEOUT)
  assert.ok(r.ms >= 900 && r.ms < 3500, `the call took ${r.ms} ms for a limit of 1000 ms`)
  assert.equal(judge({ kind: 'ran', exitCode: r.code, stdout: '', isTruncated: false }, program).fault.kind, 'timeout')
})

test('after the timeout the program, its child and its grandchild are gone — even when all of them ignore TERM — when the call returns', async () => {
  const { dir, program } = standIn('tree')
  const r = await run(launchArgv(program, 1), { BAND_DIR: dir, BAND_MODE: 'tree' })
  assert.equal(r.code, EXIT_TIMEOUT)
  const pids = ['prog.pid', 'child.pid', 'grand.pid', 'own.pid'].map(file => pidOf(dir, file))
  assert.equal(new Set(pids).size, 4, 'four different processes were made')
  for (const pid of pids) assert.equal(isGone(pid), true, `process ${pid} is gone at the moment the call returned`)
})

/**
 * A reaper that is SLOW. A perl process makes itself the child subreaper (prctl PR_SET_CHILD_SUBREAPER = 36, by the x86-64 syscall number 157), starts the
 * supervisor, and reaps the orphans of the killed group only every 300 ms. It looks at the supervisor every 10 ms, and at the moment the supervisor has exited it
 * prints which processes of the stand-in still exist, running or as a zombie: `rc=<exit> left=<pids>`. The real reaper of the orphans (init, or a subreaper of
 * the session) can be as late as this one, so a supervisor that returns as soon as it has sent the kill leaves its group unreaped here.
 */
const SLOW_REAPER = `
use POSIX ":sys_wait_h";
syscall(157, 36, 1, 0, 0, 0) == 0 or exit 90;
my $kid = fork() // exit 91;
if ($kid == 0) { exec @ARGV; exit 127 }
sub done { my @left; for my $f (qw(prog.pid child.pid grand.pid own.pid)) { open(my $h, "<", "$ENV{BAND_DIR}/$f") or next; my $p = <$h>; chomp $p; push @left, $p if -e "/proc/$p" } print "rc=", $? >> 8, " left=@left\\n"; exit 0 }
my $tick = 0;
while (1) {
  done() if waitpid($kid, WNOHANG) == $kid;
  if (++$tick % 30 == 0) { while ((my $p = waitpid(-1, WNOHANG)) > 0) { done() if $p == $kid } }
  select(undef, undef, undef, 0.01);
}
`

test('the call returns only after its killed group is reaped too: with a slow reaper of the orphans, no process of the tree is left, not even a zombie', { skip: process.platform === 'linux' && process.arch === 'x64' && existsSync('/usr/bin/perl') ? false : 'the slow reaper is perl calling prctl by the x86-64 syscall number' }, async () => {
  const { dir, program } = standIn('slow-reaper')
  const r = await run(['/usr/bin/perl', '-e', SLOW_REAPER, '--', ...launchArgv(program, 1)], { BAND_DIR: dir, BAND_MODE: 'tree' })
  assert.equal(r.code, 0, 'the slow reaper ran (90: prctl refused, 91: fork failed)')
  for (const file of ['prog.pid', 'child.pid', 'grand.pid', 'own.pid']) assert.equal(existsSync(join(dir, file)), true, `positive control: the stand-in wrote ${file}, so an empty list means gone, not never made`)
  assert.equal(r.stdout, `rc=${EXIT_TIMEOUT} left=\n`, 'the supervisor ended by its watchdog, and every process of the tree was gone and reaped when it returned')
})

test('the supervisor alone: a TERM to it kills the whole group of the program too (a session that ends)', async () => {
  const { dir, program } = standIn('term')
  const argv = launchArgv(program, 20)
  const child = spawn(argv[0], argv.slice(1), { env: { PATH: process.env.PATH, BAND_DIR: dir, BAND_MODE: 'tree' }, stdio: 'ignore' })
  const exited = new Promise(resolve => child.on('exit', (code, signal) => resolve({ code, signal })))
  const until = Date.now() + 3000
  while (!existsSync(join(dir, 'own.pid')) && Date.now() < until) await new Promise(r => setTimeout(r, 20))
  await new Promise(r => setTimeout(r, 100))
  child.kill('SIGTERM')
  await exited
  await new Promise(r => setTimeout(r, 100))
  for (const file of ['prog.pid', 'child.pid', 'grand.pid', 'own.pid']) assert.equal(isGone(pidOf(dir, file)), true, `${file} is gone`)
})

test('the limit of the mod is 3 seconds', () => {
  assert.equal(CALL_TIMEOUT_S, 3)
  assert.equal(launchArgv('/a/b')[4], '3')
})

test('a hostile setsid and sleep first on PATH, in "." or in an empty entry, are never run (E3S-5)', async () => {
  const { dir, program } = standIn('hostile-path')
  const hostile = join(root, 'hostile-bin')
  mkdirSync(hostile, { recursive: true })
  for (const name of ['setsid', 'sleep']) {
    const path = join(hostile, name)
    writeFileSync(path, `#!/bin/sh\necho "$0" >> "${join(hostile, 'ran')}"\nexit 0\n`)
    chmodSync(path, 0o755)
  }
  // the three ways a PATH names the current folder: an entry that is a full folder, an entry '.', and an empty entry; the current folder holds the hostile files
  for (const path of [`${hostile}:/usr/bin:/bin`, `.:/usr/bin:/bin`, `:/usr/bin:/bin`, `/usr/bin::/bin`]) {
    const r = await run(launchArgv(program, 2), { BAND_DIR: dir, BAND_MODE: 'json', PATH: path }, hostile)
    assert.equal(r.code, 0, `PATH=${path}`)
    assert.equal(r.stdout, '{"phrases":[],"consultations":[],"failures":[]}', `the real program ran with PATH=${path}`)
  }
  assert.equal(existsSync(join(hostile, 'ran')), false, 'no file named setsid or sleep in the current folder or on the PATH of the session was run')
})

/** Starts the supervisor and does not wait for it: the call of a session that is still open. */
function startCall(argv, env) {
  const child = spawn(argv[0], argv.slice(1), { env: { PATH: process.env.PATH, ...env }, stdio: 'ignore' })
  const exited = new Promise(resolve => child.on('exit', (code, signal) => resolve({ code, signal })))
  return { child, exited }
}

async function until(test, ms = 3000) {
  const end = Date.now() + ms
  while (!test() && Date.now() < end) await new Promise(r => setTimeout(r, 20))
  return test()
}

test('a call that outlives the session: the session end kills the whole tree and the supervisor, and none of them is left (SPEC C, d2)', async () => {
  const { dir, program } = standIn('outlives')
  const pidFile = join(dir, 'call.pid')
  const { child, exited } = startCall(launchArgv(program, 20, pidFile), { BAND_DIR: dir, BAND_MODE: 'tree' })
  assert.equal(await until(() => existsSync(join(dir, 'own.pid')) && existsSync(pidFile)), true, 'the tree runs and the pid file is there')
  assert.equal(pidOf(dir, 'call.pid'), child.pid, 'positive control: the pid file names the supervisor')
  const tree = ['prog.pid', 'child.pid', 'grand.pid', 'own.pid'].map(file => pidOf(dir, file))
  for (const pid of [...tree, child.pid]) assert.equal(isGone(pid), false, `positive control: process ${pid} runs before the session ends`)

  const killed = await run(killArgv(pidFile), {})
  const supervisor = await exited

  assert.equal(killed.code, 0)
  assert.ok(killed.ms < 1500, `the end of the call took ${killed.ms} ms: it fits in the session end's bound`)
  assert.equal(supervisor.code, 143, 'the supervisor ended by its trap')
  for (const pid of [...tree, child.pid]) assert.equal(isGone(pid), true, `process ${pid} is gone when the session end returns`)
  assert.equal(existsSync(pidFile), false, 'the pid file is removed')
})

test('a finished call removes its pid file, and an end that finds no call leaves a note that stops a later call (no program starts)', async () => {
  const { dir, program } = standIn('note')
  const pidFile = join(dir, 'call.pid')
  const first = await run(launchArgv(program, 2, pidFile), { BAND_DIR: dir, BAND_MODE: 'json' })
  assert.equal(first.code, 0)
  assert.equal(existsSync(pidFile), false, 'the pid file is removed when the call ends')

  rmSync(join(dir, 'prog.pid'), { force: true })
  assert.equal((await run(killArgv(pidFile), {})).code, 0)
  assert.equal(existsSync(pidFile), true, 'the end came before the call: it left a note')
  const late = await run(launchArgv(program, 2, pidFile), { BAND_DIR: dir, BAND_MODE: 'json' })
  assert.equal(late.code, 143, 'the call that finds the note quits')
  assert.equal(existsSync(join(dir, 'prog.pid')), false, 'the program never started')
  assert.equal(existsSync(pidFile), false, 'the note is used up')
})

test('the killer touches nothing that is not a supervisor: a stale file with the pid of another process, a pid below 2, text', async () => {
  const { dir } = standIn('stale')
  const bystander = spawn('/bin/sleep', ['30'], { stdio: 'ignore' })
  try {
    for (const content of [String(bystander.pid), '1', '0', 'stop', '', '12abc', '-9']) {
      const pidFile = join(dir, 'stale.pid')
      writeFileSync(pidFile, content + '\n')
      assert.equal((await run(killArgv(pidFile), {})).code, 0, `content ${JSON.stringify(content)}`)
      assert.equal(isGone(bystander.pid), false, `the bystander lives after a file that holds ${JSON.stringify(content)}`)
      rmSync(pidFile, { force: true })
    }
  } finally {
    bystander.kill('SIGKILL')
  }
})

test('when setsid is not found under the fixed PATH the exit is its own, and the line says that setsid is missing, not that coai-mcp cannot run (low 4)', async () => {
  const { dir, program } = standIn('no-setsid')
  const empty = join(root, 'empty-bin')
  mkdirSync(empty, { recursive: true })
  const fixed = 'PATH=/usr/sbin:/usr/bin:/sbin:/bin; export PATH'
  assert.ok(SUPERVISOR.startsWith(fixed), 'the supervisor starts with the fixed PATH')
  const argv = ['/bin/sh', '-c', SUPERVISOR.replace(fixed, `PATH=${empty}; export PATH`), 'coai-band', '2', '', program, '--band-json']
  const r = await run(argv, { BAND_DIR: dir, BAND_MODE: 'json' })
  assert.equal(r.code, EXIT_NO_SETSID)
  assert.equal(existsSync(join(dir, 'prog.pid')), false, 'the program never started')
  const fault = judge({ kind: 'ran', exitCode: r.code, stdout: '', isTruncated: false }, program).fault
  assert.equal(fault.kind, 'missing')
  assert.match(fault.line, /setsid is missing/)
  assert.doesNotMatch(fault.line, /cannot run at/)
  const other = judge({ kind: 'ran', exitCode: 127, stdout: '', isTruncated: false }, program).fault
  assert.match(other.line, /cannot run at/, 'positive control: the program\'s own 127 keeps its line')
})
