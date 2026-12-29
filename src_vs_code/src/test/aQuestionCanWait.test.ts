import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { chatWaitingHtml } from '../chatPage';

test('a waiting question that is markup is escaped, not rendered', () => {
  // A waiting row is text a person PASTED, and the webview holds a privileged message bridge.
  // `.agents/conventions/common/security.md` names this exact anti-pattern by example.
  const html = chatWaitingHtml([{ id: 'w1', text: '<img src=x onerror=alert(1)>' }]);

  assert.ok(!html.includes('<img src=x'), 'the question reached the page as markup');
  assert.ok(html.includes('&lt;img src=x'), 'the question was not escaped');
});
