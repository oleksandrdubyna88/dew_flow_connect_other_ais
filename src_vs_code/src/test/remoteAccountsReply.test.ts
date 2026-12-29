import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';
import { safeText, VENDOR_KEY_SHAPE } from '../notifications';
import {
  ACCOUNTS_GRAMMAR, AccountsRead,
  credentialShaped, readAccounts,
} from '../remoteAccountsReply';
import { AccountsMode } from '../remoteAccountsScript';
import {
  GOOD, GOOD_LINES, LINES, NOW, frame, ok, readOf,
} from './accountsFrames';

/**
 * The accounts parser (E1.S2, spec § A2.11.4): the closed vocabulary, each fault by its own word, no secret-shaped value, absent is
 * not zero, one arm for each outcome, the mode and the `COAI-JQ` line. `GOOD` is asserted ONCE to be read, so every negative row
 * changes one thing of a reply the parser accepts.
 */

const MODE: AccountsMode = 'no-claude-usage';
const USAGE_MODE: AccountsMode = 'claude-usage';
const run = (stdout: string, mode: AccountsMode = MODE): AccountsRead => readAccounts(ok(stdout), mode, NOW);
const text = (...lines: readonly string[]): string => frame(...lines);

/** The unreadable words the tests of this file reached: the last test compares it to `ACCOUNTS_UNREADABLE_SAID`. */
const reached = new Set<string>();

const goodRead = (): Extract<AccountsRead, { kind: 'read' }> => readOf(run(GOOD));

// ───────────────── the frame built from the grammar: every marker, every key ─────────────────

const SAMPLE: Readonly<Record<string, string>> = {
  version: '2.1.326',
  email: 'someone@example.com',
  org: 'Example Org',
  plan: 'team',
  turns: '0',
  line: LINES[0] as string,
  unmatched: '0',
  'sign-in-file': 'present',
  window: '14 10080 1795518850',
  quota: 'gemini 5h 92 1795100400',
  account: 'someone@example.test',
  path: '/home/a/.local/bin',
  'unsafe-path': '/home/a/.local/bin',
};

const TEXT_KEYS = ['email', 'org', 'plan', 'version', 'line', 'account'];

const sampleOf = (key: string): string => {
  const sample = SAMPLE[key];
  assert.ok(sample !== undefined, `the grammar has a key "${key}" and this test has no sample for it`);

  return sample;
};

/** What an agy that is found says when `jq` is missing: it asked for no quota. */
const AGY_NO_JQ: readonly string[] = ['COAI-VENDOR agy found', ':version 1.5.12', ':sign-in-file present', 'COAI-USAGE agy failed no-jq'];

interface Parts { jq: readonly string[]; claude: readonly string[]; codex: readonly string[]; agy: readonly string[] }
const DEFAULT: Parts = { jq: GOOD_LINES.slice(0, 1), claude: GOOD_LINES.slice(1, 7), codex: GOOD_LINES.slice(7, 13), agy: GOOD_LINES.slice(13) };
const USAGE_AFTER: Readonly<Record<string, readonly string[]>> = {
  claude: ['COAI-USAGE claude skipped'],
  codex: GOOD_LINES.slice(11, 13),
  agy: ['COAI-USAGE agy skipped'],
};
/** The rows of the usage mode: a reply with the Claude part and nothing else. */
const USAGE_ROWS = ['COAI-USAGE claude read', 'COAI-USAGE claude failed timeout', 'COAI-USAGE claude failed error', 'COAI-USAGE claude skipped account-changed'];
const FOUND_DATA: Readonly<Record<string, readonly string[]>> = { claude: [], codex: [':sign-in-file present'], agy: [':sign-in-file present'] };

const frameOf = (parts: Parts): string => text(...parts.jq, ...parts.claude, ...parts.codex, ...parts.agy);
const required = (row: string): readonly string[] => Object.entries(ACCOUNTS_GRAMMAR[row] ?? {}).filter(([, [min]]) => min > 0).map(([key]) => `:${key} ${sampleOf(key)}`);

/** The parts of a reply in which the marker line `row` stands in its place, with these data lines under it. */
function placed(row: string, data: readonly string[]): { readonly parts: Parts; readonly mode: AccountsMode } {
  const [kind, vendor = '', state = ''] = row.split(' ');
  if (kind === 'COAI-JQ') {
    const missing = vendor === 'missing';
    return { parts: { ...DEFAULT, jq: [row], claude: missing ? ['COAI-VENDOR claude absent'] : DEFAULT.claude, codex: missing ? ['COAI-VENDOR codex absent'] : DEFAULT.codex, agy: missing ? AGY_NO_JQ : DEFAULT.agy }, mode: MODE };
  }
  if (kind === 'COAI-BAD') {
    return { parts: { jq: [row, ...data], claude: [], codex: [], agy: [] }, mode: MODE };
  }
  if (USAGE_ROWS.includes(row)) {
    return { parts: { ...DEFAULT, claude: [...GOOD_LINES.slice(1, 6), row, ...data], codex: [], agy: [] }, mode: USAGE_MODE };
  }
  const block = kind === 'COAI-VENDOR'
    ? [row, ...data, ...(state === 'found' ? USAGE_AFTER[vendor] ?? [] : [])]
    : [`COAI-VENDOR ${vendor} found`, ...(FOUND_DATA[vendor] ?? []), row, ...data];

  // A vendor that could not run `jq` goes with a `COAI-JQ missing` line, and then the other vendor of the two that need it is absent.
  const noJq = row.endsWith('no-jq') ? { jq: ['COAI-JQ missing apt-get'], claude: ['COAI-VENDOR claude absent'], codex: ['COAI-VENDOR codex absent'], agy: AGY_NO_JQ } : {};

  return { parts: { ...DEFAULT, ...noJq, [vendor]: block }, mode: MODE };
}

// ───────────────── A2-T16: no secret-shaped value passes ─────────────────

const TOKENS: readonly string[] = [
  `sk-ant-oat01-${'MARK'.repeat(15)}`,
  'M4RK'.repeat(10),
  `eyJ${'a'.repeat(20)}.MARK.MARK`,
  `ya29.${'MARK'.repeat(5)}`,
];

/** The console calls a function makes, counted. */
function consoleCalls(body: () => void): number {
  const names = ['log', 'info', 'warn', 'error', 'debug'] as const;
  const originals = names.map((name) => console[name]);
  let calls = 0;
  for (const name of names) {
    console[name] = (): void => {
      calls += 1;
    };
  }
  try {
    body();
  } finally {
    names.forEach((name, index) => {
      console[name] = originals[index] as typeof console.log;
    });
  }

  return calls;
}

const leaks = (answer: AccountsRead): boolean => /MARK|M4RK/u.test(JSON.stringify(answer));
const vendorOf = (row: string): 'claude' | 'codex' | 'agy' => row.split(' ')[1] as 'claude' | 'codex' | 'agy';

test('A2-T16: the marker-token test — no token in any value of any marker reaches the typed result', () => {
  let cases = 0;
  for (const token of TOKENS) {
    for (const [row, spec] of Object.entries(ACCOUNTS_GRAMMAR)) {
      for (const key of Object.keys(spec)) {
        cases += 1;
        const data = [...required(row).filter((line) => !line.startsWith(`:${key} `)), `:${key} ${token}`];
        const { parts, mode } = placed(row, data);
        let answer: AccountsRead | undefined;
        assert.equal(consoleCalls(() => { answer = run(frameOf(parts), mode); }), 0, `${row} ${key}: the parser wrote to the console`);
        assert.ok(answer !== undefined && !leaks(answer), `${row} ${key}: a token is in the typed result`);
        if (TEXT_KEYS.includes(key)) {
          const got = answer as AccountsRead;
          const sides = got.kind === 'claude-only' ? { claude: got.claude } : readOf(got);
          assert.deepEqual((sides as Record<string, unknown>)[vendorOf(row)], { state: 'unreadable', why: 'credential-shape' }, `${row} ${key}: the vendor is unreadable`);
          for (const other of ['claude', 'codex', 'agy'] as const) {
            if (other !== vendorOf(row) && other in sides) {
              assert.deepEqual((sides as Record<string, unknown>)[other], goodRead()[other], `${row} ${key}: the ${other} side must stand`);
            }
          }
        } else {
          reached.add('value');
          assert.deepEqual(answer, { kind: 'unreadable', why: 'value' }, `${row} ${key}: a closed key holds a token`);
        }
      }
    }
  }
  assert.ok(cases >= 4 * 13, `the derived walk ran ${cases} cases`);
});

// ───────────────── A2-T17: absent is not zero ─────────────────

// ───────────────── A2-T20: one arm for each outcome, and the parser never throws ─────────────────

// ───────────────── A2-T28: the credential net knows every key shape the redactor knows ─────────────────

function alternatives(): readonly string[] {
  const group = /\\b\(([^)]*)\)/u.exec(VENDOR_KEY_SHAPE.source)?.[1] ?? '';

  return group.split('|');
}

test('A2-T28: every alternative of the redactor\'s vendor key shapes is a credential to the net and to the redactor', () => {
  const alts = alternatives();
  assert.ok(alts.length >= 7, `found ${alts.length} alternatives`);
  for (const alt of alts) {
    const sample = `${alt.replace('[baprs]', 'b')}${'A1b2'.repeat(4)}`;
    assert.equal(credentialShaped(sample), true, `the net does not know ${alt}`);
    // Twice in a row, BEFORE anything else touches the pattern: a shared `g` regex would start the second call at the end of the sample.
    assert.equal(credentialShaped(sample), true, `the same call twice in a row gives another answer for ${alt} (the g flag)`);
    assert.notEqual(safeText(sample, 400), sample, `the redactor does not change ${alt}, so the sample is no key to it`);
  }
});

// ───────────────── A2-T29: plainValue is one rule ─────────────────

// ───────────────── the feature review of 2026-12-01: findings 6 and 7 at the parser ─────────────────
