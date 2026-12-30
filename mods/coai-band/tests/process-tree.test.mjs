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

import { EXIT_TIMEOUT, folderOf, killArgv, launchArgv } from '../hooks/coai.ts'

const root = owned.ownedDir({ after }, 'band-tree')

/** A stand-in for coai-mcp: its behaviour is chosen by BAND_MODE; it writes the pids it makes into BAND_DIR. */
const STAND_IN = `#!/bin/sh
echo $$ > "$BAND_DIR/prog.pid"
case "$BAND_MODE" in
  json) printf '%s' '{"phrases":[],"consultations":[],"failures":[]}' ;;
  folder) printf '%s|%s|%s' "$COAI_DATA_DIR" "$COAI_DATA_SIDE" "$*" ;;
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

test('the program gets the data folder of the mod config, and a side that the session has does not come with it', async () => {
  const { dir, program } = standIn('folder=x')
  const session = { BAND_DIR: dir, BAND_MODE: 'folder', COAI_DATA_DIR: '/of/the/session', COAI_DATA_SIDE: 'stale' }
  const folder = join(dir, 'my data; $(touch injected)')
  assert.equal((await run(launchArgv(program, 2, '', folderOf(folder, 'side-a')), session)).stdout, `${folder}|side-a|--band-json`)
  assert.equal((await run(launchArgv(program, 2, '', folderOf(folder, undefined)), session)).stdout, `${folder}||--band-json`)
  assert.equal((await run(launchArgv(program, 2, '', folderOf('', '')), session)).stdout, '/of/the/session|stale|--band-json', 'no folder in the config: the call is as before')
})

test('after the timeout the program, its child and its grandchild are gone — even when all of them ignore TERM — when the call returns', async () => {
  const { dir, program } = standIn('tree')
  const r = await run(launchArgv(program, 1), { BAND_DIR: dir, BAND_MODE: 'tree' })
  assert.equal(r.code, EXIT_TIMEOUT)
  const pids = ['prog.pid', 'child.pid', 'grand.pid', 'own.pid'].map(file => pidOf(dir, file))
  assert.equal(new Set(pids).size, 4, 'four different processes were made')
  for (const pid of pids) assert.equal(isGone(pid), true, `process ${pid} is gone at the moment the call returned`)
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
