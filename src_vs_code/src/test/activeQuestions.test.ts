import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { type QuestionConsult, type QuestionConsultRow } from '../questionConsults';
import { panelState, runPanel } from './panelPageHarness';
import { textOf } from './renderedText';

function row(rowId: string, overrides: Partial<QuestionConsultRow> = {}): QuestionConsultRow {
  return {
    rowId, vendor: 'claude', model: 'sonnet', runtime: 'claude', promptTitle: 'The best developer\'s opinion', capability: 'none',
    flag: '', status: 'consulting', reason: '', seconds: 0, advice: '', note: '', ...overrides,
  };
}

function record(overrides: Partial<QuestionConsult> = {}): QuestionConsult {
  return {
    id: 'q-1', repoPath: 'D:/repo', branch: 'feat/x', question: 'Which retry shape fits a flaky vendor?', status: 'consulting',
    outcome: '', escalationId: '', productionRisk: false, startedUtc: '2026-10-02T12:09:00.000Z', updatedUtc: '', endedUtc: '', heartbeatUtc: '',
    rows: [row('sonnet-disk'), row('astra-web', { vendor: 'codex', model: 'gpt-6-astra', flag: 'unconfined', promptTitle: 'The internet' })],
    alert: '', ...overrides,
  };
}

/** What a reader sees of escaped text. */
function decoded(text: string): string {
  return text.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&');
}

test('every word a model or the server wrote is escaped, never markup', () => {
  const page = runPanel(panelState('', {
    qconsults: [record({ id: 'q-9', question: '<script>q</script>', alert: '<img src=x onerror=1>', rows: [row('r', { vendor: '<img src=x onerror=1>', promptTitle: '</div><script>alert(1)</script>' })] })],
  }));
  const region = page.region('live-qconsults');

  assert.ok(!region.includes('<script>'), 'a question or a prompt title reached the page as markup');
  assert.ok(!region.includes('<img'), 'a vendor name or an alert reached the page as markup');
  assert.ok(decoded(textOf(region)).includes('<script>q</script>'), 'and the question reads as the words it was');
});
