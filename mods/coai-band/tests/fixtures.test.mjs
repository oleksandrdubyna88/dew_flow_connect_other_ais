// fixtures/band.json (the file a person reads) and fixtures/band.ts (the code the engine's tests import) hold one object.
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import assert from 'node:assert/strict'

import { BAND } from './fixtures/band.ts'

test('fixtures/band.ts equals fixtures/band.json', () => {
  const json = JSON.parse(readFileSync(new URL('./fixtures/band.json', import.meta.url), 'utf8'))
  assert.deepEqual(BAND, json)
  assert.equal(json.phrases.length, 2)
  assert.equal(json.consultations.length, 2)
  assert.equal(json.failures.length, 2)
})
