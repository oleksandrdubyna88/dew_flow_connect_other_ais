import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import fs from 'node:fs';
import path from 'node:path';
import {
  DEFAULT_QCONSULT,
} from '../qconsultSettings';
import { DEFAULTS, envBlock } from '../settingsShape';

/**
 * The question consultant's eight settings (todo/PLAN_question_consultant.md, S4 acceptance 1).
 *
 * <p>The server half shipped in S2/S3 (`QuestionConsultSettings`, `QuestionConsultReader`, the
 * `COAI_CONSASK_*` keys). What these pin is the seam: the panel's defaults ARE the server's, read out of the
 * C# rather than transcribed, because `envBlock` writes a key only when it differs — and a panel default that
 * drifted from the server's would display a consultant nobody runs.</p>
 */

const mcp = (...parts: string[]): string => path.join(__dirname, '..', '..', '..', 'src_mcp', ...parts);
const settingsCs = fs.readFileSync(mcp('src', 'Server', 'QuestionConsult', 'QuestionConsultSettings.cs'), 'utf8');

/** Every `public const string X = "COAI_CONSASK_…";` of `QuestionConsultKeys`, in declaration order — derived, never retyped. */
function serverKeys(): readonly string[] {
  const block = /public static class QuestionConsultKeys\s*\{([^}]*)\}/.exec(settingsCs);
  assert.ok(block, 'QuestionConsultKeys is not in QuestionConsultSettings.cs in the shape this test reads');

  return [...(block[1] ?? '').matchAll(/"(COAI_CONSASK_[A-Z_]+)"/g)].map((m) => m[1]!);
}

/** Every setting changed on its own, and the key the panel must then write — the server's keys, in their order. */
const CHANGED: readonly (readonly [Partial<typeof DEFAULT_QCONSULT>, string, string])[] = [
  [{ enabled: false }, 'COAI_CONSASK_ENABLED', 'false'],
  [{ rows: [{ id: 'sonnet-disk', vendor: 'claude', runtime: 'claude', model: 'sonnet', baseUrl: '', executablePath: '', key: '', prompt: 'question-disk', enabled: true }] },
    'COAI_CONSASK_ROWS', '[{"id":"sonnet-disk","vendor":"claude","runtime":"claude","model":"sonnet","baseUrl":"","executablePath":"","key":"","prompt":"question-disk","enabled":true}]'],
  [{ prompts: [{ id: 'ask-the-docs', title: 'The docs', capability: 'web', text: 'Read the vendor docs.' }] },
    'COAI_CONSASK_PROMPTS', '[{"id":"ask-the-docs","title":"The docs","capability":"web","text":"Read the vendor docs."}]'],
  [{ roots: ['D:/projects'] }, 'COAI_CONSASK_ROOTS', '["D:/projects"]'],
  [{ rowMinutes: 3 }, 'COAI_CONSASK_ROW_MINUTES', '3'],
  [{ questionsPerSession: 4 }, 'COAI_CONSASK_QUESTIONS_PER_SESSION', '4'],
];

test('the panel writes exactly the keys the server reads — none more, none fewer', () => {
  assert.deepEqual(CHANGED.map(([, key]) => key), serverKeys(), 'a key the server reads that this panel never writes, or the reverse');
});

for (const [changed, key, value] of CHANGED) {
  test(`${key}, changed alone, reaches the server file and nothing else does`, () => {
    const env = envBlock({ ...DEFAULTS, qconsult: { ...DEFAULT_QCONSULT, ...changed } });

    assert.deepEqual(Object.entries(env).filter(([k]) => k.startsWith('COAI_CONSASK_')), [[key, value]]);
  });
}
