import { atom, read, update } from 'claude-code'
import type { EngineInterface, Register, Timer } from 'claude-code'

import type { BandData, Fault } from '../types'
import { bandRows } from './band'
import type { BandRow } from './band'
import { BACKSTOP_MS, KILL_BACKSTOP_MS, folderOf, isUsablePath, judge, killArgv, launchArgv, TICK_MS, UNSET_FAULT } from './coai'
import type { DataFolder, Outcome } from './coai'

// The coai band (E3 s2 t2): phrase buttons, the consultations that run now and the failures that are open, drawn above the prompt from
// `coai-mcp --band-json`, which a timer runs every 5 seconds by the full path that the installer wrote into the mod config.
//
// Security (SPEC section C): the one program is coai-mcp, started through a FIXED supervisor script with the path as an argument (see
// SUPERVISOR in coai.ts), never a built shell line; its whole process group is killed on the 3 second limit; every text of its answer
// is cleaned before it is shown; the mod holds no secret and reads none.
//
// The session end (an unload raises one too) kills a call that is still running: the call writes its supervisor's pid into a file in the
// mod's data folder, and a second fixed script (KILLER in coai.ts) stops that supervisor, whose trap kills the whole process group of
// the program; the script waits until the supervisor is gone. And the tree does not depend on this module staying alive: the supervisor
// is its own process with its own watchdog, so a crash of the engine still ends with the group killed within the limit.

const data = atom({ plugin: 'coai-band', key: 'data' } as const, null)
const fault = atom({ plugin: 'coai-band', key: 'fault' } as const, null)

/**
 * The module's own state. The engine lets `$` be passed only to a function declared at the top of the file, so the timer works through
 * `refresh`, a thunk that holds the newest hook's `$`, as the agent-models mod does. `mode` is what the session start decided: `on`,
 * `off` (a `-p` run, or COAI_BAND=0) or `unknown` (a resume that draws before any session start).
 */
const loop: {
  mode: 'unknown' | 'on' | 'off'
  isRunning: boolean
  isEnded: boolean
  timer: Timer | undefined
  refresh: (() => Promise<void>) | undefined
  /** The name of this load's pid file inside the data folder: unique per load, so two sessions never touch each other's call. */
  fileName: string
  /** The pid file of the call that runs now; undefined when no call runs or the data folder is not usable. */
  pidFile: string | undefined
} = { mode: 'unknown', isRunning: false, isEnded: false, timer: undefined, refresh: undefined, fileName: '', pidFile: undefined }

const newFileName = (): string => `call-${Math.random().toString(36).slice(2, 12)}${Math.random().toString(36).slice(2, 12)}.pid`

/** The pid file for a call: in the mod's data folder, or '' (no file, the call still has its own 3 second limit) when the folder cannot be made. */
async function pidFileOf($: EngineInterface): Promise<string> {
  try {
    const folder = (await $.process.hookEnv()).CLAUDE_PLUGIN_DATA
    return isUsablePath(folder) ? `${folder.replace(/\/+$/, '')}/${loop.fileName}` : ''
  } catch {
    return ''
  }
}

const pathOf = (options: Readonly<Record<string, unknown>>): string | undefined => {
  const value = options.coaiPath
  return isUsablePath(value) ? value : undefined
}

/** One call of `--band-json`; never rejects. The engine's own timeout is a backstop beyond the supervisor's 3 seconds. */
async function callBand($: EngineInterface, path: string, folder: DataFolder | undefined): Promise<Outcome> {
  try {
    const pidFile = await pidFileOf($)
    if (loop.isEnded) return { kind: 'refused', reason: 'aborted: the session ended' } // the end came while the data folder was read: no call starts
    loop.pidFile = pidFile === '' ? undefined : pidFile
    const r = await $.process.run(launchArgv(path, undefined, pidFile, folder), { timeoutMs: BACKSTOP_MS })
    return { kind: 'ran', exitCode: r.exitCode, stdout: r.stdout, isTruncated: r.isStdoutTruncated }
  } catch (error) {
    return { kind: 'refused', reason: String(error) }
  } finally {
    loop.pidFile = undefined
  }
}

/** Ends the call that runs now, with its whole process group; never rejects. Within the session end's own short bound. */
async function endCall($: EngineInterface): Promise<void> {
  const pidFile = loop.pidFile
  if (pidFile === undefined) return
  try {
    await $.process.run(killArgv(pidFile), { timeoutMs: KILL_BACKSTOP_MS })
  } catch {
    // the supervisor's own watchdog still ends the call within its limit
  }
}

/**
 * One tick. It never rejects, and it never overlaps another: a tick that finds the call before it still running does nothing, and the
 * call returns only after the supervisor has killed and reaped what it had to, so the next tick starts after that. A fault keeps the
 * data of the last good answer (the band stays) and is written once: the same fault again changes nothing.
 */
async function tick($: EngineInterface, path: string | undefined, folder: DataFolder | undefined): Promise<void> {
  if (loop.isRunning || loop.isEnded) return
  loop.isRunning = true
  try {
    if (path === undefined) {
      await update($, fault, () => UNSET_FAULT)
      return
    }
    const judged = judge(await callBand($, path, folder), path)
    if (loop.isEnded) return
    if ('data' in judged) {
      await update($, data, () => judged.data)
      await update($, fault, () => null)
    } else {
      await update($, fault, (old: Fault | null) => (old !== null && old.kind === judged.fault.kind && old.line === judged.fault.line ? old : judged.fault))
    }
  } catch {
    // a failed state write leaves the band as it was; the next tick tries again
  } finally {
    loop.isRunning = false
  }
}

function startTimer($: EngineInterface, path: string | undefined, folder: DataFolder | undefined): void {
  loop.refresh = () => tick($, path, folder)
  if (loop.timer === undefined) {
    loop.timer = $.clock.every(TICK_MS, () => {
      void loop.refresh?.().catch(() => undefined)
    })
  }
}

/** A phrase button: the exact original text goes into the prompt box at the caret; nothing is sent. */
async function press($: EngineInterface, text: string): Promise<void> {
  try {
    const filled = await $.prompt.fill({ text, mode: 'insert' })
    if (!filled.isFilled) $.ui.toast('coai band: the prompt box did not take the phrase')
  } catch {
    $.ui.toast('coai band: the prompt box did not take the phrase')
  }
}

const rowKey = (row: BandRow, index: number): string => ('key' in row ? row.key : `${row.kind}-${index}`)

export const register: Register = (on, options) => {
  loop.mode = 'unknown'
  loop.isRunning = false
  loop.isEnded = false
  loop.timer = undefined
  loop.refresh = undefined
  loop.fileName = newFileName()
  loop.pidFile = undefined
  const path = pathOf(options)
  const folder = folderOf(options.dataDir, options.dataSide)

  on('session.start', async ($, e, next) => {
    const result = await next(e)
    loop.isEnded = false
    loop.mode = e.isInteractive && (await $.env.get('COAI_BAND')) !== '0' ? 'on' : 'off'
    if (loop.mode === 'on') {
      startTimer($, path, folder)
      void tick($, path, folder)
    }
    return result
  })

  on('session.end', async ($, e, next) => {
    loop.isEnded = true
    loop.timer?.cancel()
    loop.timer = undefined
    await endCall($)
    return next(e)
  })

  on('ui.render', { component: 'AbovePrompt' }, async ($, e, next) => {
    const below = await next(e)
    if (e.props.hasSurvey || loop.mode === 'off' || (await $.env.get('COAI_BAND')) === '0') return below
    if (loop.mode === 'unknown' && !loop.isEnded) {
      loop.mode = 'on' // a session that draws without a session start (a resume) still ticks
      startTimer($, path, folder)
    } else if (loop.mode === 'on') {
      loop.refresh = () => tick($, path, folder) // the timer always works with the newest hook's `$`
    }
    const [band, problem]: [BandData | null, Fault | null] = await Promise.all([read($, data), read($, fault)])
    const rows = bandRows(band, problem, e.props.maxRows)
    if (rows.length === 0) return below
    const { Box, Button, Text } = $.ui.resolve(e)
    return (
      <Box flexDirection="column">
        {rows.map((row, i) => {
          const key = rowKey(row, i)
          if (row.kind === 'phrases') {
            return (
              <Box key={key}>
                {row.buttons.map(b => (
                  <Button key={b.key} label={b.label} onPress={() => void press($, b.text)} />
                ))}
              </Box>
            )
          }
          if (row.kind === 'failure') return <Text key={key} color="red">{row.line}</Text>
          if (row.kind === 'consultation') return <Text key={key}>{row.line}</Text>
          return <Text key={key} dimColor>{row.line}</Text>
        })}
        {below ? below : null}
      </Box>
    )
  })
}
