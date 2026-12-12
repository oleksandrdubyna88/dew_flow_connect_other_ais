import { expect, mock, test } from 'claude-code/testing'
import type { On } from 'claude-code'

import { KILLER } from '../hooks/coai'
import { BAND as FIXTURE } from './fixtures/band'

const BAND_VIEW = {
  plugin: 'coai-band',
  component: 'AbovePrompt',
  requestId: 'band',
  props: {
    hasSurvey: false,
    isCollapsed: false,
    isWorking: false,
    maxRows: 12,
    bodyColumns: 80,
    scroll: { offset: 0, bodyRows: 11 },
    view: {},
  },
} as const

const SURFACES = ['terminal', 'desktop'] as const
const PATH = '/opt/coai/coai-mcp'
const DATA = '/data/coai-band'
const OPTIONS = { options: { coaiPath: PATH } }
const EMPTY = { phrases: [], consultations: [], failures: [] }

type Answer = { exitCode: number; stdout: string }
const json = (value: unknown): Answer => ({ exitCode: 0, stdout: JSON.stringify(value) })

/** Stands for the engine beneath the mod: the environment, the clock, the prompt box and the process call. `answer` is asked at each call. */
function engine(on: On, env: Record<string, string>, answer: (n: number, argv: readonly string[]) => Promise<Answer> | Answer) {
  const clock = mock.clock(on)
  mock.env(on, env)
  const calls: (readonly string[])[] = []
  const filled: { text: string; mode?: string }[] = []
  const submitted: string[] = []
  on('session.start', (_, e) => ({ cwd: e.cwd }))
  on('process.hookEnv', () => ({ value: { CLAUDE_PLUGIN_DATA: DATA } }))
  on('process.run', async (_, e) => {
    calls.push(e.argv)
    const r = await answer(calls.length, e.argv)
    return { value: { exitCode: r.exitCode, stdout: r.stdout, stderr: '', isStdoutTruncated: false, isStderrTruncated: false } }
  })
  on('prompt.fill', (_, e) => {
    filled.push({ text: e.text, mode: e.mode })
    return { isFilled: true, text: e.text, cursor: e.text.length }
  })
  on('prompt.submit', (_, e) => {
    submitted.push(e.text)
    return { drop: 'test' }
  })
  return { clock, calls, filled, submitted }
}

const start = ($: any, isInteractive = true) => $.session.start({ cwd: '/', surface: 'terminal', isInteractive })
const texts = async (ui: any) => (await ui.findAll({ type: 'Text' })).map((t: { text: string }) => t.text)

test('the band shows 2 phrases, the cons, the consask and 2 failures; the first call is made at the first tick', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  await start($)
  await e.clock.advance(0)
  for (const surface of SURFACES) {
    const ui = await $.ui.mount({ ...BAND_VIEW, surface })
    const all = await texts(ui)
    expect(all.some((t: string) => t.startsWith('cons · asking · alpha@feat/x'))).toBe(true)
    expect(all.some((t: string) => t.startsWith('consask · consulting · beta@main'))).toBe(true)
    expect(all).toContain('Disk is full')
    expect(await ui.find({ type: 'Button', text: 'Check the diff first,' })).toBeDefined()
    expect(await ui.find({ type: 'Button', text: 'Short one' })).toBeDefined()
    await ui.unmount()
  }
  expect(e.calls.length).toBe(1)
  expect(e.calls[0]?.slice(4, 5)).toEqual(['3'])
  expect(e.calls[0]?.[5]).toMatch(/^\/data\/coai-band\/call-[0-9a-z]+\.pid$/)
  expect(e.calls[0]?.slice(6)).toEqual([PATH, '--band-json'])
})

test('three empty lists draw nothing', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(EMPTY))
  on('ui.render', ($$, ev) => $$.ui.resolve(ev).Text({ children: 'engine' }) as never)
  await start($)
  await e.clock.advance(0)
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  expect(await texts(ui)).toEqual(['engine'])
  await ui.unmount()
})

test('a failure title with an escape sequence and a new line is shown clean, in red', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  await start($)
  await e.clock.advance(0)
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  const all = await texts(ui)
  expect(all).toContain('Bad red title with a second line and an osc')
  for (const line of all) expect(/[\u0000-\u001f\u007f-\u009f]/.test(line)).toBe(false)
  expect((await ui.find({ type: 'Text', text: 'Disk is full' }))?.props.color).toBe('red')
  await ui.unmount()
})

test('a phrase press fills the prompt with the exact text and sends nothing; the label is one clean line', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  await start($)
  await e.clock.advance(0)
  for (const surface of SURFACES) {
    const ui = await $.ui.mount({ ...BAND_VIEW, surface })
    expect(await ui.find({ type: 'Button', text: 'Check the diff first,' })).toBeDefined()
    expect((await ui.findAll({ type: 'Button' })).every((b: { text: string }) => !b.text.includes('\n') && !b.text.includes('\t'))).toBe(true)
    await ui.press({ key: 'phrase-0' })
    await ui.unmount()
  }
  expect(e.filled.length).toBe(SURFACES.length)
  for (const f of e.filled) {
    expect(f.text).toBe(FIXTURE.phrases[0]?.text)
    expect(f.text).toBe('Check the diff first,\n\tthen run the tests.\nNo shortcuts.')
    expect(f.mode).toBe('insert')
  }
  expect(e.submitted).toEqual([])
})

test('the timer ticks every 5 seconds and never stacks a call on a call that still runs', OPTIONS, async ($, on) => {
  let release: (() => void) | undefined
  const held = new Promise<void>(resolve => {
    release = resolve
  })
  const e = engine(on, {}, async n => {
    if (n === 1) await held
    return json(EMPTY)
  })
  await start($)
  await e.clock.advance(0)
  expect(e.calls.length).toBe(1)
  await e.clock.advance(5000)
  await e.clock.advance(5000)
  await e.clock.advance(5000)
  expect(e.calls.length).toBe(1) // the first call still runs: three ticks passed and none was stacked
  release?.()
  await e.clock.advance(0)
  expect(e.calls.length).toBe(1) // the next call waits for the next tick, never for the end of the one before
  await e.clock.advance(5000)
  expect(e.calls.length).toBe(2)
  await e.clock.advance(4999)
  expect(e.calls.length).toBe(2)
  await e.clock.advance(1)
  expect(e.calls.length).toBe(3)
})

test('exit 64, a missing binary and a timeout each show one short line one time, and the band stays', OPTIONS, async ($, on) => {
  const results: Answer[] = [json(FIXTURE), { exitCode: 64, stdout: '' }, { exitCode: 64, stdout: '' }, { exitCode: 127, stdout: '' }, { exitCode: 127, stdout: '' }, { exitCode: 124, stdout: '' }, { exitCode: 124, stdout: '' }]
  const e = engine(on, {}, n => results[n - 1] ?? json(FIXTURE))
  await start($)
  await e.clock.advance(0)
  const lines = async () => {
    const view = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
    const found = (await texts(view)).filter((t: string) => t.startsWith('coai band:'))
    await view.unmount()
    return found
  }
  expect(await lines()).toEqual([])
  const seen: string[][] = []
  for (let i = 0; i < 6; i++) {
    await e.clock.advance(5000)
    seen.push(await lines())
  }
  expect(seen[0]?.length).toBe(1)
  expect(seen[0]?.[0]).toContain('too old')
  expect(seen[1]).toEqual(seen[0]) // the same fault again: still one line, written one time
  expect(seen[2]?.length).toBe(1)
  expect(seen[2]?.[0]).toContain('cannot run')
  expect(seen[4]?.length).toBe(1)
  expect(seen[4]?.[0]).toContain('longer than 3 s')
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  expect(await ui.find({ type: 'Text', text: 'Disk is full' })).toBeDefined() // the band of the last good answer stays
  await ui.unmount()
  await e.clock.advance(5000)
  await e.clock.advance(5000)
  expect((await lines()).length).toBe(0) // a good answer takes the line away
})

test('a refused call (the engine rejects it) shows the timeout line, not a crash', OPTIONS, async ($, on) => {
  const clock = mock.clock(on)
  mock.env(on, {})
  on('session.start', (_, e) => ({ cwd: e.cwd }))
  on('process.hookEnv', () => ({ value: { CLAUDE_PLUGIN_DATA: DATA } }))
  on('process.run', () => ({ deny: 'timeout after 6000 ms' }))
  await start($)
  await clock.advance(0)
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  expect((await texts(ui)).some((t: string) => t.includes('longer than 3 s'))).toBe(true)
  await ui.unmount()
})

test('a mod with no path in its config calls nothing and says so one time', async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  await start($)
  await e.clock.advance(0)
  await e.clock.advance(5000)
  expect(e.calls.length).toBe(0)
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  expect((await texts(ui)).filter((t: string) => t.includes('no coai-mcp path')).length).toBe(1)
  await ui.unmount()
})

test('a -p run shows no band and starts no timer', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  await start($, false)
  await e.clock.advance(20000)
  expect(e.calls.length).toBe(0)
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  expect(await ui.find({ type: 'Button' })).toBeUndefined()
  expect(await texts(ui)).toEqual([])
  await ui.unmount()
})

test('COAI_BAND=0 shows no band and starts no timer, on a session start and on a draw alone', OPTIONS, async ($, on) => {
  const e = engine(on, { COAI_BAND: '0' }, () => json(FIXTURE))
  await start($)
  await e.clock.advance(20000)
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  await e.clock.advance(20000)
  expect(e.calls.length).toBe(0)
  expect(await texts(ui)).toEqual([])
  await ui.unmount()
})

test('a survey draws no band', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  await start($)
  await e.clock.advance(0)
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal', props: { ...BAND_VIEW.props, hasSurvey: true } })
  expect(await ui.find({ type: 'Button' })).toBeUndefined()
  await ui.unmount()
})

test('a session that draws before any session start (a resume) still ticks, and the end of the session stops the timer', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  on('session.end', (_, e) => ({ sessionId: e.sessionId }))
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  await e.clock.advance(5000)
  expect(e.calls.length).toBe(1)
  await $.session.end({ reason: 'unload', sessionId: 's1', resume: { id: 's1' } })
  await e.clock.advance(20000)
  expect(e.calls.length).toBe(1)
  await ui.unmount()
})

test('a session end while a call runs ends that call with the killer on the pid file of that call; an end with no call runs no killer (SPEC C, d2)', OPTIONS, async ($, on) => {
  let release: (() => void) | undefined
  const e = engine(on, {}, async n => {
    if (n === 1) await new Promise<void>(resolve => (release = resolve))
    return n === 2 ? { exitCode: 0, stdout: '' } : json(FIXTURE)
  })
  on('session.end', (_, ev) => ({ sessionId: ev.sessionId }))
  await start($)
  await e.clock.advance(0)
  expect(e.calls.length).toBe(1) // the call runs and does not return
  const pidFile = e.calls[0]?.[5]
  expect(pidFile).toMatch(/^\/data\/coai-band\/call-/)

  await $.session.end({ reason: 'unload', sessionId: 's1', resume: { id: 's1' } })

  expect(e.calls.length).toBe(2)
  expect(e.calls[1]?.slice(0, 3)).toEqual(['/bin/sh', '-c', KILLER])
  expect(e.calls[1]?.slice(4)).toEqual([pidFile]) // the same file the call was started with
  release?.()
  await e.clock.advance(0)
  await $.session.end({ reason: 'other', sessionId: 's1', resume: { id: 's1' } })
  expect(e.calls.length).toBe(2) // nothing runs now: no killer for a call that is over
})

test('every event is passed on: the session start still answers with its folder, and what is under the band is drawn', OPTIONS, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  on('ui.render', ($$, ev) => $$.ui.resolve(ev).Text({ children: 'engine' }) as never)
  const result = await start($)
  await e.clock.advance(0)
  expect(result).toEqual({ cwd: '/' })
  const ui = await $.ui.mount({ ...BAND_VIEW, surface: 'terminal' })
  expect((await texts(ui)).includes('engine')).toBe(true)
  await ui.unmount()
})
