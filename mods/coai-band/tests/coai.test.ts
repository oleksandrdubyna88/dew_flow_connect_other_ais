import { expect, test } from 'claude-code/testing'

import { clean } from '../hooks/coai'

const ESC = '\u001b'
const BEL = '\u0007'

test('clean removes escape sequences, every break, and the invisible controls', async () => {
  expect(clean(`a${ESC}[31mred${ESC}[0m b`)).toBe('ared b')
  expect(clean(`x${ESC}]0;title${BEL}y`)).toBe('xy')
  expect(clean(`x${ESC}]8;;http://evil${ESC}\\link`)).toBe('xlink')
  expect(clean('one\ntwo\r\nthree\tfour five\u0085six')).toBe('one two three four five six')
  expect(clean('a\u0000b\u0007c\u007fd\u202ee\u200bf')).toBe('abcdef')
  expect(clean('\u009b31mC1 csi \u009d0;t\u009c ok')).toBe('31mC1 csi ok')
  expect(clean(`${ESC}`)).toBe('')
})
