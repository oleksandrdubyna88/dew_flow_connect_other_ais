import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { foldedCell } from '../consultationFold';

/**
 * The Consultations tab folds each long problem and advice (operator, 2026-09-25: "список
 * консультантов по умолчанию должен быть свернут. а то сильно много листать").
 *
 * <p>One consultation's problem was the whole screen on its own. A fold is the same native
 * `<details>` the page already uses for a round's orders: closed by default, opened by a click, no
 * script needed to open it — and the page's own script keeps an opened one open when a live push
 * replaces the table.</p>
 */

const LONG = 'A design fork I cannot settle by measurement, on a bug I have already root-caused. '.repeat(8).trim();

test('the text and the key are escaped on every road', () => {
  const plain = foldedCell('<img src=x onerror=alert(1)>', 'k');
  const folded = foldedCell(`<script>alert(1)</script>\n${LONG}`, 'a"b<c>:problem');

  assert.ok(!plain.includes('<img'), 'a short field with markup went into the page as markup');
  assert.ok(!folded.includes('<script>'), 'a long field with markup went into the page as markup');
  assert.ok(folded.includes('data-fold="a&quot;b&lt;c&gt;:problem"'), 'the key broke out of its attribute');
});
