// The pure half of the coai band (E3 s2 t2): how `coai-mcp --band-json` is started, how its answer is checked, and how every text
// from it is made safe to SHOW. No engine call here, and only syntax that can be erased (no enum, no namespace), so the plain Node
// test of the process tree (tests/process-tree.test.mjs) imports this file as it is.
import type { BandData, Consultation, Failure, Fault, Phrase } from '../types'

/** The timer's period, and how long one call may run before its whole process group is killed. */
export const TICK_MS = 5000
export const CALL_TIMEOUT_S = 3
/** The engine's own ceiling on the call: a backstop only, after the supervisor's kill has had time. */
export const BACKSTOP_MS = 6000
/** The killer's own ceiling: the session end has about 1.5 seconds for all of its hooks, and the killer waits one second at most. */
export const KILL_BACKSTOP_MS = 1300
/** The longest answer taken (the object is a strip: 20 rows of each list). */
export const MAX_OUTPUT = 1024 * 1024
export const LABEL_MAX = 40
export const TITLE_MAX = 120
/** The exit the supervisor answers when it had to kill the call (GNU `timeout`'s own number). */
export const EXIT_TIMEOUT = 124
/** The exit the supervisor answers when `setsid` is not found under its fixed PATH (the program never started). */
export const EXIT_NO_SETSID = 125
/** `--band-json` exits 64 only for a binary that does not know the mode (the rule of PROJECT.md). */
export const EXIT_OLD_BINARY = 64

/**
 * The supervisor: a FIXED script, never built from data. `$1` is the limit in seconds, the rest is the program and its arguments, so
 * the path of coai-mcp and `--band-json` reach the shell only as positional parameters, never as text of a command line.
 *
 * It starts the program in a session of its own (`setsid`, so the program is the leader of a process group and its children are in
 * it), arms a watchdog that kills that whole group after the limit, waits for the program, kills what the program left behind, and
 * answers the program's exit code, or 124 when the watchdog killed it. A TERM, HUP or INT to the supervisor kills the group too.
 * After the kill it waits up to half a second until no member of the group is left, killed AND reaped (the orphans are reaped by their
 * new parent, init or a subreaper). The call returns only after all of that: the tick waits for the supervisor's exit. Limit: a member
 * whose new parent does not reap it within that half second stays a zombie of that parent; it runs nothing and holds no resource but its pid.
 *
 * The mod can end a running call at once: a call with a pid file (`$2`) writes the supervisor's pid there, and KILLER (run on `session.end`,
 * which is also what an unload raises) sends it a TERM, so its trap kills the whole group and the supervisor exits; the killer waits until
 * the supervisor is gone. A killer that comes before the supervisor has written the file leaves a note, and the supervisor that finds the
 * note quits before it starts the program. Limit: a SIGKILL of the supervisor's own process group takes the watchdog with it and leaves a
 * program that hangs until it ends by itself. Residual race: the group id is the program's pid; a pid reused inside the limit would be
 * killed instead (Linux hands out pids in turn, up to `pid_max`, so it needs a wrap in under 3 seconds).
 */
export const SUPERVISOR = [
  // The first line fixes PATH: `setsid` and `sleep` are looked up in system folders only, never in the session's folder or in an entry of the person's PATH that is empty, relative or '.' (E3S-5).
  'PATH=/usr/sbin:/usr/bin:/sbin:/bin; export PATH',
  'secs=$1; pidfile=$2; shift 2',
  // Without setsid there is no process group to kill: the call does not start, and the exit says so (the program's own 127 means "cannot run").
  `command -v setsid >/dev/null 2>&1 || exit ${EXIT_NO_SETSID}`,
  'pid=',
  'dog=',
  // reap: kill the whole group, reap the program (our own child), then wait up to half a second until no member of the group is left, not even a zombie: the orphans are reaped by their new parent, and the call
  // must not return before that (SPEC C). Half a second keeps inside the killer's one second. A signal that comes right after the fork finds pid not yet set: $! names the child then; and a child that has not
  // run setsid yet has no group of its own, so it is also killed by its pid.
  'reap() { [ -n "$pid" ] || pid=$!; [ -n "$pid" ] || return 0; kill -KILL -$pid 2>/dev/null; kill -KILL $pid 2>/dev/null; wait $pid 2>/dev/null; i=0; while [ $i -lt 10 ] && kill -0 -$pid 2>/dev/null; do sleep 0.05; i=$((i+1)); done; }',
  // The trap is set BEFORE the program starts, so a signal in the first instants cannot leave it running (E3S-10). It stops the watchdog too, so no sleep outlives the call.
  "trap '[ -n \"$dog\" ] && kill $dog 2>/dev/null; reap; [ -n \"$pidfile\" ] && rm -f \"$pidfile\"; exit 143' TERM HUP INT",
  // The pid file: made by a hard link, so it appears whole or not at all, and an existing one (the note of a killer that came first) means: quit.
  'if [ -n "$pidfile" ]; then echo $$ >"$pidfile.$$" 2>/dev/null; ln "$pidfile.$$" "$pidfile" 2>/dev/null; got=$?; rm -f "$pidfile.$$"; [ $got -ne 0 ] && [ -e "$pidfile" ] && { rm -f "$pidfile"; exit 143; }; fi',
  'setsid "$@" & pid=$!',
  '( exec >/dev/null 2>&1 </dev/null; sleep "$secs" & sleeper=$!; trap \'kill $sleeper 2>/dev/null; exit 0\' TERM; wait $sleeper; kill -KILL -$pid 2>/dev/null ) & dog=$!',
  'wait $pid; rc=$?',
  'kill $dog 2>/dev/null',
  'reap',
  '[ -n "$pidfile" ] && rm -f "$pidfile"',
  `[ $rc -eq 137 ] && rc=${EXIT_TIMEOUT}`,
  'exit $rc',
].join('\n')

/**
 * The killer: a FIXED script like the supervisor, `$1` the pid file. No file yet: it leaves a note and the supervisor will quit at its start.
 * A file: its number must be a pid above 1 of a live process that is a supervisor (its command line holds `coai-band`), or nothing happens. It sends
 * TERM (the supervisor's trap kills the whole group of the program), waits up to one second until the supervisor is gone, then KILL.
 */
export const KILLER = [
  'PATH=/usr/sbin:/usr/bin:/sbin:/bin; export PATH',
  'f=$1',
  'echo stop >"$f.k$$" 2>/dev/null; ln "$f.k$$" "$f" 2>/dev/null; got=$?; rm -f "$f.k$$"',
  '[ $got -eq 0 ] && exit 0',
  'read sup <"$f" 2>/dev/null',
  'case $sup in \'\'|*[!0-9]*) exit 0;; esac',
  '[ "$sup" -gt 1 ] || exit 0',
  'case $(tr "\\0" " " <"/proc/$sup/cmdline" 2>/dev/null) in *" coai-band "*) ;; *) exit 0;; esac',
  'kill -TERM "$sup" 2>/dev/null',
  'i=0; while [ $i -lt 20 ] && kill -0 "$sup" 2>/dev/null; do sleep 0.05; i=$((i+1)); done',
  // Only a supervisor that is still there gets the KILL: one that ended in the wait leaves its pid free for another process.
  'kill -0 "$sup" 2>/dev/null && kill -KILL "$sup" 2>/dev/null',
  'exit 0',
].join('\n')

/** The data folder the person chose, as the installer wrote it into the mod config. */
export type DataFolder = { dir: string; side: string }

/**
 * Starts a program with the data folder in its environment: a FIXED script like the supervisor, `$1` the folder, `$2` the side (may be empty,
 * and then it also covers an inherited one), the rest the program and its arguments. The engine gives a call the session's environment, which has no
 * folder of coai. (Not `env NAME=value program`: a program path that holds `=` would be read as one more variable.)
 */
export const IN_FOLDER = 'COAI_DATA_DIR=$1 COAI_DATA_SIDE=$2; export COAI_DATA_DIR COAI_DATA_SIDE; shift 2; exec "$@"'

/** The argument vector of one call: the supervisor with the program by its full path, the data folder when there is one, and the pid file ('' for none). No name is looked up in the current folder. */
export function launchArgv(coaiPath: string, seconds: number = CALL_TIMEOUT_S, pidFile = '', folder?: DataFolder): string[] {
  const program = [coaiPath, '--band-json']
  const started = folder === undefined ? program : ['/bin/sh', '-c', IN_FOLDER, 'coai-band-folder', folder.dir, folder.side, ...program]
  return ['/bin/sh', '-c', SUPERVISOR, 'coai-band', String(seconds), pidFile, ...started]
}

/** The argument vector that ends the call that holds this pid file. */
export const killArgv = (pidFile: string): string[] => ['/bin/sh', '-c', KILLER, 'coai-band-kill', pidFile]

/** Whether the mod config holds a path the call may use: an absolute path with no control character. A name is never looked up. */
export function isUsablePath(value: unknown): value is string {
  return typeof value === 'string' && /^\/[^\u0000-\u001f\u007f]+$/.test(value)
}

/**
 * The data folder of the mod config, or undefined: then the call is started as before, with the session's own environment, as an MCP server without a
 * folder in its entry is. The side goes on as it is written: coai-mcp judges the name, and refuses one it cannot use.
 */
export function folderOf(dir: unknown, side: unknown): DataFolder | undefined {
  return isUsablePath(dir) ? { dir, side: typeof side === 'string' ? side : '' } : undefined
}

const OSC = new RegExp('\\u001b\\][^\\u0007\\u001b]*(?:\\u0007|\\u001b\\\\)?', 'g')
const CSI = new RegExp('\\u001b\\[[0-?]*[ -/]*[@-~]?', 'g')
const ESC_TWO = new RegExp('\\u001b[@-Z\\\\-_]?', 'g')
const C1_STRING = new RegExp('[\\u0090\\u0098\\u009d\\u009e\\u009f][^\\u009c]*\\u009c?', 'g')
const SPACES = new RegExp('[\\t\\n\\r\\u000b\\u000c\\u0085\\u2028\\u2029]+', 'g')
// Every control (Cc) and format (Cf) character: the bidirectional marks, embeddings, overrides and isolates, the invisible ones, the Arabic letter mark, U+206A..U+206F, U+FFF9..U+FFFB;
// a half of a surrogate pair that stands alone (Cs: with `u` a whole pair is one character and never matches); and the whole tag block U+E0000..U+E007F (Cf, or not yet assigned). The same rule a phrase is refused by (UNSAFE_PHRASE below) and the server applies (BandJsonMode).
const CONTROLS = new RegExp('[\\p{Cc}\\p{Cf}\\p{Cs}\\u{e0000}-\\u{e007f}]', 'gu')

/**
 * A text from the JSON, made safe to SHOW: escape sequences (CSI, OSC, the two-character ones, the C1 string forms) are cut out
 * whole, every kind of line break and tab becomes one space, and every other control or format character goes (Unicode Cc and Cf: the
 * bidirectional and invisible ones among them), and the tag characters U+E0000..U+E007F.
 * What comes back has no byte that a terminal would act on. It is for the screen only; a phrase's payload never goes through it.
 */
export function clean(text: string): string {
  return text
    .replace(OSC, '')
    .replace(CSI, '')
    .replace(C1_STRING, '')
    .replace(ESC_TWO, '')
    .replace(SPACES, ' ')
    .replace(CONTROLS, '')
    .replace(/ {2,}/g, ' ')
    .trim()
}

/** At most `max` characters (code points, not UTF-16 units); a longer text ends in `…` inside the limit. */
export function cut(text: string, max: number): string {
  const characters = Array.from(text)
  return characters.length <= max ? text : `${characters.slice(0, max - 1).join('').trimEnd()}…`
}

/** The label of a phrase's button: its first line that is not blank, cleaned, cut to 40 characters. The payload is never this. */
export function phraseLabel(text: string): string {
  const first = text.split(/\r\n|[\n\r\u2028\u2029]/).map(clean).find(line => line !== '')
  return cut(first ?? '…', LABEL_MAX)
}

/** The title of an open failure as drawn: cleaned, cut to 120 characters. */
export function failureTitle(failure: Failure): string {
  const title = clean(failure.title)
  return cut(title === '' ? clean(failure.code) || 'a failure with no title' : title, TITLE_MAX)
}

/** One line for a running consultation: its kind, status, folder@branch and the model, every part cleaned. */
export function consultationLine(c: Consultation): string {
  const folder = clean(c.repo.split(/[\\/]/).filter(Boolean).pop() ?? '')
  const where = [folder, clean(c.branch)].filter(Boolean).join('@')
  const who = [clean(c.vendor), clean(c.model)].filter(Boolean).join(' ')
  return [c.kind, clean(c.status), where, who].filter(Boolean).join(' · ')
}

/** The same limits the server applies when it reads the phrase file (`BandJsonMode.cs`): the mod does not trust the answer to have kept them. */
export const MAX_PHRASES = 30
export const MAX_PHRASE_CHARACTERS = 2000
/**
 * A control character (Unicode Cc) other than tab, line feed and a CR that is part of CRLF, any format character (Unicode Cf: the bidirectional controls, the zero-width and
 * invisible ones, the byte order mark, U+206A..U+206F, U+FFF9..U+FFFB), a half of a surrogate pair that stands alone (not valid text), or a tag character U+E0000..U+E007F:
 * a phrase with one is left out whole (E3S-9).
 */
const UNSAFE_PHRASE = new RegExp('(?![\\t\\n])[\\p{Cc}\\p{Cf}\\p{Cs}\\u{e0000}-\\u{e007f}]', 'u')

/** Whether a phrase may reach the prompt box: not blank, at most 2000 characters (code points), no unsafe character. */
export function isSafePhrase(value: string): boolean {
  if (value.trim() === '') return false
  let count = 0
  for (const _character of value) {
    count += 1
    if (count > MAX_PHRASE_CHARACTERS) return false
  }
  return !UNSAFE_PHRASE.test(value.replace(/\r\n/g, '\n'))
}

const text = (value: unknown): string => (typeof value === 'string' ? value : '')
const objects = (value: unknown): Record<string, unknown>[] =>
  Array.isArray(value) ? value.filter((one): one is Record<string, unknown> => typeof one === 'object' && one !== null && !Array.isArray(one)) : []

/**
 * The stdout of `--band-json` as a checked object: one JSON object with the three lists. A list of the wrong type is empty, a field
 * of the wrong type is an empty string, a row that is not an object is dropped. Anything that is not an object is `undefined`.
 */
export function parseBand(stdout: string): BandData | undefined {
  if (stdout.length > MAX_OUTPUT) return undefined
  let value: unknown
  try {
    value = JSON.parse(stdout)
  } catch {
    return undefined
  }
  if (typeof value !== 'object' || value === null || Array.isArray(value)) return undefined
  const root = value as Record<string, unknown>
  const phrases: Phrase[] = objects(root.phrases)
    .flatMap(row => (typeof row.text === 'string' && isSafePhrase(row.text) ? [{ id: text(row.id), text: row.text }] : []))
    .slice(0, MAX_PHRASES)
  const consultations: Consultation[] = objects(root.consultations).map(row => ({
    id: text(row.id),
    kind: row.kind === 'consask' ? 'consask' : 'cons',
    status: text(row.status),
    repo: text(row.repo),
    branch: text(row.branch),
    vendor: text(row.vendor),
    model: text(row.model),
  }))
  const failures: Failure[] = objects(root.failures).map(row => ({
    utc: text(row.utc),
    code: text(row.code),
    title: text(row.title),
    detail: text(row.detail),
    cure: text(row.cure),
  }))
  return { phrases, consultations, failures }
}

/** What one call came to, as the engine's `process.run` gave it (or its refusal to start). */
export type Outcome = { kind: 'ran'; exitCode: number; stdout: string; isTruncated: boolean } | { kind: 'refused'; reason: string }

const TOOK_TOO_LONG: Fault = { kind: 'timeout', line: `coai band: coai-mcp took longer than ${CALL_TIMEOUT_S} s` }

/** The band of an answer, or the one short line of why there is none. */
export function judge(outcome: Outcome, coaiPath: string): { data: BandData } | { fault: Fault } {
  if (outcome.kind === 'refused') {
    const isTimeout = /timeout|still running|aborted/i.test(outcome.reason)
    return { fault: isTimeout ? TOOK_TOO_LONG : { kind: 'missing', line: 'coai band: /bin/sh could not start the call' } }
  }
  if (outcome.exitCode === EXIT_OLD_BINARY) return { fault: { kind: 'old', line: 'coai band: this coai-mcp is too old for the band; update it (coai-mcp --setup-clients)' } }
  if (outcome.exitCode === EXIT_TIMEOUT) return { fault: TOOK_TOO_LONG }
  if (outcome.exitCode === EXIT_NO_SETSID) return { fault: { kind: 'missing', line: 'coai band: setsid is missing (install util-linux); the band cannot start coai-mcp without it' } }
  if (outcome.exitCode === 127 || outcome.exitCode === 126) return { fault: { kind: 'missing', line: `coai band: coai-mcp cannot run at ${cut(clean(coaiPath), 60)}` } }
  if (outcome.exitCode !== 0) return { fault: { kind: 'failed', line: `coai band: coai-mcp ended with ${outcome.exitCode}` } }
  const data = outcome.isTruncated ? undefined : parseBand(outcome.stdout)
  return data === undefined ? { fault: { kind: 'unreadable', line: 'coai band: coai-mcp answered with something that is not the band' } } : { data }
}

/** The fault when the mod config holds no usable path (the installer writes it). */
export const UNSET_FAULT: Fault = { kind: 'unset', line: 'coai band: no coai-mcp path in the mod config (run coai-mcp --setup-clients)' }

/** Whether the band has anything to draw. */
export const isEmpty = (data: BandData | null): boolean => data === null || (data.phrases.length === 0 && data.consultations.length === 0 && data.failures.length === 0)
