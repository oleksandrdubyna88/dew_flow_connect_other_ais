import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  cell  ,
} from '../roundsCsv';

test('a comma, a quote and a newline survive a round trip through a cell', () => {
  const awkward = 'he said "yes, probably",\r\nthen left';

  assert.equal(cell(awkward), '"he said ""yes, probably"",\r\nthen left"');
});

test('each of the characters a spreadsheet treats as a formula is neutralised', () => {
  for (const lead of ['=', '+', '-', '@', '\t', '\r']) {
    const written = cell(`${lead}danger`);
    assert.equal(
      written.startsWith("'") || written.startsWith('"\''), true,
      `a cell beginning ${JSON.stringify(lead)} must be quoted as text, got ${written}`);
  }
});

test('a formula hiding behind LEADING WHITESPACE is still neutralised', () => {
  // Excel trims a cell before deciding whether it is a formula, so a guard reading only the first
  // character sees a space and lets it through — two vendors raised it on the plan round. A leading
  // newline is the same trick.
  for (const lead of [' ', '\t', '\n', '\r', '  \t ', ' ']) {
    const written = cell(lead + "=cmd|' /c calc'!A1");
    assert.equal(
      written.startsWith("'") || written.startsWith('"\''), true,
      `a cell beginning ${JSON.stringify(lead)} then = must be written as text, got ${JSON.stringify(written)}`);
  }
});

// ---------- the findings, and the honesty rule about a read that failed ----------
