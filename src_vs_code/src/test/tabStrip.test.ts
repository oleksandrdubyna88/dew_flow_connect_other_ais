import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import test from 'node:test';

import { tabStrip } from '../tabStrip';

test('a label out of the database cannot close an attribute or open a tag', () => {
  // The whole reason this is a widening and not a move: these labels are repository directory names
  // and language names read from SQLite, and the copies this replaces never escaped anything.
  const html = tabStrip(
    [{ key: 'c#', label: '<script>&"x"', title: 'd:/rsd/"odd"' }],
    'c#',
    { tab: 't-', panel: 'p-', label: 'Which project' },
  );

  assert.ok(!html.includes('<script>'), 'a label built a tag');
  assert.match(html, /&lt;script&gt;&amp;&quot;x&quot;/u);
  assert.match(html, /title="d:\/rsd\/&quot;odd&quot;"/u);
  assert.ok(!/data-tab="c#"[^>]*\slang/u.test(html));
});
