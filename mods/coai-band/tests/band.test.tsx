import { expect, mock, test } from 'claude-code/testing'
import type { On } from 'claude-code'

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

test('the call names the data folder the installer wrote into the mod config', { options: { coaiPath: PATH, dataDir: '/data/mine', dataSide: 'side-a' } }, async ($, on) => {
  const e = engine(on, {}, () => json(FIXTURE))
  await start($)
  await e.clock.advance(0)
  expect(e.calls[0]?.slice(-4)).toEqual(['/data/mine', 'side-a', PATH, '--band-json'])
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
