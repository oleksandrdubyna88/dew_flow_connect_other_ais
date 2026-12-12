import { expect, test } from 'claude-code/testing'

import { bandRows } from '../hooks/band'
import { clean, consultationLine, cut, failureTitle, isEmpty, isSafePhrase, isUsablePath, judge, KILLER, launchArgv, parseBand, phraseLabel, SUPERVISOR } from '../hooks/coai'
import { BAND as fixture } from './fixtures/band'

const ESC = '\u001b'
const BEL = '\u0007'
const run = (exitCode: number, stdout = '', isTruncated = false) => ({ kind: 'ran' as const, exitCode, stdout, isTruncated })

test('the fixture reads as 2 phrases, 1 cons, 1 consask and 2 failures', async () => {
  const band = parseBand(JSON.stringify(fixture))
  expect(band?.phrases.length).toBe(2)
  expect(band?.consultations.map(c => c.kind)).toEqual(['cons', 'consask'])
  expect(band?.failures.length).toBe(2)
})

test('three empty lists are an empty band, and the rows are none', async () => {
  const band = parseBand('{"phrases":[],"consultations":[],"failures":[]}')
  expect(isEmpty(band ?? null)).toBe(true)
  expect(bandRows(band ?? null, null)).toEqual([])
})

test('an answer that is not the band object is refused, and a wrong field is empty not a crash', async () => {
  for (const bad of ['', 'not json', '[]', '42', 'null', '"text"']) expect(parseBand(bad)).toBeUndefined()
  const odd = parseBand('{"phrases":"x","consultations":[1,null,{"id":5,"kind":"consask"}],"failures":[{"title":7}]}')
  expect(odd?.phrases).toEqual([])
  expect(odd?.consultations.length).toBe(1)
  expect(odd?.failures[0]?.title).toBe('')
  expect(parseBand(' '.repeat(2 * 1024 * 1024))).toBeUndefined()
})

test('clean removes escape sequences, every break, and the invisible controls', async () => {
  expect(clean(`a${ESC}[31mred${ESC}[0m b`)).toBe('ared b')
  expect(clean(`x${ESC}]0;title${BEL}y`)).toBe('xy')
  expect(clean(`x${ESC}]8;;http://evil${ESC}\\link`)).toBe('xlink')
  expect(clean('one\ntwo\r\nthree\tfour five\u0085six')).toBe('one two three four five six')
  expect(clean('a\u0000b\u0007c\u007fd\u202ee\u200bf')).toBe('abcdef')
  expect(clean('\u009b31mC1 csi \u009d0;t\u009c ok')).toBe('31mC1 csi ok')
  expect(clean(`${ESC}`)).toBe('')
})

test('cut counts characters, not units, and ends in an ellipsis inside the limit', async () => {
  expect(cut('abc', 3)).toBe('abc')
  expect(cut('abcd', 3)).toBe('ab…')
  const emoji = '🙂'.repeat(5)
  expect(cut(emoji, 5)).toBe(emoji)
  expect(Array.from(cut('🙂'.repeat(6), 5)).length).toBe(5)
})

test('the label of a phrase button is its first clean line cut to 40 characters', async () => {
  expect(phraseLabel('Check the diff first,\n\tthen run the tests.\nNo shortcuts.')).toBe('Check the diff first,')
  expect(phraseLabel('\n\n  second\nthird')).toBe('second')
  expect(phraseLabel(`${ESC}[1mbold${ESC}[0m line`)).toBe('bold line')
  const label = phraseLabel('x'.repeat(100))
  expect(Array.from(label).length).toBe(40)
  expect(phraseLabel(' \n \t ')).toBe('…')
})

test('a failure title is clean and at most 120 characters', async () => {
  const f = { utc: '', code: 'C', detail: '', cure: '', title: `a${ESC}[31mb${ESC}[0m\nc ${'y'.repeat(200)}` }
  const title = failureTitle(f)
  expect(Array.from(title).length).toBe(120)
  expect(title.startsWith('ab c yyy')).toBe(true)
  expect(failureTitle({ ...f, title: '' })).toBe('C')
})

test('a failure title loses the Arabic letter mark and the Unicode tag characters too, the same set a phrase is refused for (E3S-9)', async () => {
  const f = { utc: '', code: 'C', detail: '', cure: '', title: 'bad\u061c\u{e0041}\u{e0000}\u{e007f} title' }
  expect(failureTitle(f)).toBe('bad title')
  expect(clean('x\u061cy\u{e0041}z')).toBe('xyz')
  expect(clean('edge \u{e0080} kept')).toBe('edge \u{e0080} kept')
})

test('a consultation line holds the kind, status, folder@branch and the model, every part clean', async () => {
  const line = consultationLine({ id: 'x', kind: 'cons', status: `ask${ESC}[0ming`, repo: '/work/alpha/', branch: 'feat/x\ny', vendor: 'codex', model: 'gpt-x' })
  expect(line).toBe('cons · asking · alpha@feat/x y · codex gpt-x')
})

test('the rows are in order: fault, phrases, failures, consultations (a failure is never hidden behind consultations); and a long list ends in one "+N more" row', async () => {
  const band = parseBand(JSON.stringify(fixture))
  const rows = bandRows(band ?? null, { kind: 'old', line: 'coai band: old' })
  expect(rows.map(r => r.kind)).toEqual(['fault', 'phrases', 'failure', 'failure', 'consultation', 'consultation'])
  const short = bandRows(band ?? null, null, 4)
  expect(short.length).toBe(4)
  expect(short[3]).toEqual({ kind: 'more', line: '+2 more' })
  expect(short.slice(2, 3).map(r => r.kind)).toEqual(['failure'])
})

test('every exit and refusal gives its one line, and exit 0 with the band gives the data', async () => {
  const path = '/opt/coai/coai-mcp'
  const kinds = (o: Parameters<typeof judge>[0]) => {
    const j = judge(o, path)
    return 'fault' in j ? j.fault.kind : 'data'
  }
  expect(kinds(run(64))).toBe('old')
  expect(kinds(run(124))).toBe('timeout')
  expect(kinds(run(127))).toBe('missing')
  expect(kinds(run(126))).toBe('missing')
  expect(kinds(run(125))).toBe('missing')
  const noSetsid = judge(run(125), path)
  expect('fault' in noSetsid && noSetsid.fault.line.includes('setsid is missing') && !noSetsid.fault.line.includes('cannot run at')).toBe(true)
  expect(kinds(run(1))).toBe('failed')
  expect(kinds(run(0, 'garbage'))).toBe('unreadable')
  expect(kinds(run(0, '{"phrases":[],"consultations":[],"failures":[]}', true))).toBe('unreadable')
  expect(kinds(run(0, '{"phrases":[],"consultations":[],"failures":[]}'))).toBe('data')
  expect(kinds({ kind: 'refused', reason: 'timeout after 6000 ms' })).toBe('timeout')
  expect(kinds({ kind: 'refused', reason: 'spawn ENOENT' })).toBe('missing')
  for (const code of [64, 124, 127, 1]) {
    const j = judge(run(code), path)
    expect('fault' in j && j.fault.line.includes('\n')).toBe(false)
  }
})

test('the call is a program with an argument list: the supervisor is fixed text, the path is an argument', async () => {
  const argv = launchArgv('/opt/a b/coai-mcp')
  expect(argv[0]).toBe('/bin/sh')
  expect(argv[2]).toBe(SUPERVISOR)
  expect(argv.slice(4)).toEqual(['3', '', '/opt/a b/coai-mcp', '--band-json'])
  expect(launchArgv('/opt/a b/coai-mcp', 3, '/d/call.pid').slice(4)).toEqual(['3', '/d/call.pid', '/opt/a b/coai-mcp', '--band-json'])
  expect(SUPERVISOR.includes('/opt')).toBe(false)
  expect(SUPERVISOR.includes('setsid')).toBe(true)
})

test('only an absolute path with no control character is a usable path; a name is never looked up', async () => {
  expect(isUsablePath('/opt/coai/coai-mcp')).toBe(true)
  expect(isUsablePath('/opt/a b/c')).toBe(true)
  for (const bad of ['coai-mcp', './coai-mcp', '', '~/coai-mcp', '/a\nb', '/a\u0000b', undefined, 5]) expect(isUsablePath(bad)).toBe(false)
})

test('a phrase with a control or a bidi character is left out whole, and tab, line feed and CRLF stay (E3S-9)', async () => {
  const phrase = (text: string) => ({ id: 'p', text })
  const unsafe = [`a${ESC}[31mred`, `a${ESC}]0;t${BEL}b`, 'nul\u0000here', 'lone\rCR', 'del\u007fx', 'c1\u009bx', 'rlo\u202eevil', 'lri\u2066x\u2069', 'mark\u200fx', 'alm\u061cx', 'bell\u0007x', 'zwsp\u200bx', 'zwj\u200dx', 'wj\u2060x', 'inv\u2064x', 'bom\ufeffx', 'tag\u{e0041}x', 'tagcancel\u{e007f}x', 'tagbegin\u{e0000}x']
  const safe = ['plain text', 'tab\there', 'line one\nline two', 'windows\r\nbreaks', 'пример 你好 🙂', 'flag 🏴', 'edge \u2010 \u2065 \u{e0080}']
  const band = parseBand(JSON.stringify({ phrases: [...unsafe, ...safe].map(phrase), consultations: [], failures: [] }))
  expect(band?.phrases.map(one => one.text)).toEqual(safe)
})

test('the mod applies the 30 phrase and 2000 character limits again, by characters not UTF-16 units (E3S-9)', async () => {
  const rows = Array.from({ length: 35 }, (_, n) => ({ id: `p${n}`, text: `text ${n}` }))
  expect(parseBand(JSON.stringify({ phrases: rows }))?.phrases.length).toBe(30)
  const longest = '🙂'.repeat(2000)
  const band = parseBand(JSON.stringify({ phrases: [{ id: 'ok', text: longest }, { id: 'long', text: `${longest}🙂` }, { id: 'last', text: 'short' }] }))
  expect(band?.phrases.map(one => one.id)).toEqual(['ok', 'last'])
})

test('the supervisor fixes PATH first and sets its trap before the program starts (E3S-5, E3S-10)', async () => {
  const lines = SUPERVISOR.split('\n')
  expect(lines[0]).toBe('PATH=/usr/sbin:/usr/bin:/sbin:/bin; export PATH')
  expect(lines.findIndex(line => line.startsWith('trap '))).toBeLessThan(lines.findIndex(line => line.startsWith('setsid ')))
})

test('the supervisor reaps the program even when a signal comes right after the fork, and its trap stops the watchdog; the killer sends KILL only to a supervisor that still runs', async () => {
  const lines = SUPERVISOR.split('\n')
  const reap = lines.find(line => line.startsWith('reap() {')) ?? ''
  expect(reap.includes('[ -n "$pid" ] || pid=$!')).toBe(true)
  expect(reap.includes('kill -KILL $pid 2>/dev/null')).toBe(true)
  expect(lines.findIndex(line => line === 'dog=')).toBeLessThan(lines.findIndex(line => line.startsWith('trap ')))
  expect((lines.find(line => line.startsWith('trap ')) ?? '').includes('kill $dog')).toBe(true)
  expect(KILLER.split('\n').includes('kill -0 "$sup" 2>/dev/null && kill -KILL "$sup" 2>/dev/null')).toBe(true)
})

test('every control and format character goes from what is shown, and refuses a phrase: also those no list named (U+206A, U+FFF9)', async () => {
  expect(clean('a\u206ab\ufff9c')).toBe('abc')
  expect(isSafePhrase('a\u206ab')).toBe(false)
  expect(isSafePhrase('a\ufff9b')).toBe(false)
  expect(isSafePhrase('tab\tand\r\nlines')).toBe(true)
  expect(clean('x\u061cy\u{e0041}z\u{e0000}')).toBe('xyz')
})

test('a phrase with half of a surrogate pair standing alone is left out, a whole pair stays, and the label never shows such a half', async () => {
  const band = parseBand('{"phrases":[{"id":"a","text":"x\\ud800y"},{"id":"b","text":"x\\udc00y"},{"id":"c","text":"ok \\ud83d\\ude00"}],"consultations":[],"failures":[]}')
  expect(band?.phrases.map(p => p.id)).toEqual(['c'])
  expect(band?.phrases[0]?.text).toBe('ok \u{1f600}')
  expect(clean('a\ud800b')).toBe('ab')
})
