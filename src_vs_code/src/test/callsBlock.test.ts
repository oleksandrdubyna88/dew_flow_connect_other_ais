import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';

import { CallEnd, Calls } from '../callHierarchy';
import { callsBlock } from '../callsBlock';

/**
 * The markup a row shows about who calls its method.
 *
 * <p>Two things are load-bearing here and neither is decoration: the list is BOUNDED, because a
 * method with ten thousand callers would otherwise become ten thousand buttons in one `innerHTML`
 * assignment; and an entry is named by INDEX, because a page that carried file paths would be a page
 * that could be asked to open one.</p>
 */

const END = (name: string): CallEnd => ({ name, file: 'src/A.cs', line: 3, character: 4, detail: '' });

const answered = (ends: readonly CallEnd[]): Calls => ({
  findingId: 7, about: 'src/A.cs:3:counted', attempt: 'a1', prepared: 'ok',
  incoming: { asked: true, failed: false, ends },
  outgoing: { asked: false, failed: false, ends: [] },
});

test('a name a provider invented cannot become markup', () => {
  const html = callsBlock(7, { phase: 'answered', calls: answered([END('</button><img src=x onerror=alert(1)>')]) });

  assert.doesNotMatch(html, /<img/u, 'a language server answers with strings from somebody else\u2019s repository');
  assert.match(html, /&lt;img/u);
});
