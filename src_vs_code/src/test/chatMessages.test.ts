import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { chatCommandOf } from '../chatMessages';

test('a link from an answer is opened only when it is http or https', () => {
  assert.deepStrictEqual(
    chatCommandOf({ type: 'command', command: 'openLink', url: 'https://example.com/a?b=1' }),
    { kind: 'openLink', url: 'https://example.com/a?b=1' },
  );
  // The page emits no href at all, so this is the boundary — and the boundary is where a scheme is
  // refused rather than where it is hoped nobody wrote one.
  for (const url of ['javascript:alert(1)', 'data:text/html,<script>x</script>', 'vbscript:x',
    'file:///etc/passwd', 'ftp://example.com', 'HTTPS:/broken', 'https://', '']) {
    assert.deepStrictEqual(chatCommandOf({ type: 'command', command: 'openLink', url }),
      { kind: 'ignore' }, `${url} was accepted as a link to open`);
  }
});
