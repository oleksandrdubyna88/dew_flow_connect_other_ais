import '../../scripts/inRunFolder.cjs';
import * as assert from 'node:assert';
import { test } from 'node:test';
import {
  documentSetting, reviewsDocuments, Vendor,
} from '../vendors';

/**
 * The third stage box: whether this reviewer reads documents, and — on a Team server — whether the
 * document leaves this machine at all.
 *
 * <p>Until plan 5 there were two boxes and three stages, so a document round rode the PLAN tick:
 * "this vendor is good at prose" was the nearest thing to a switch there was. That reading is fair
 * for a reviewer this machine launches and stops being fair for one that runs on a shared company
 * box, because the same tick then decides whether a file somebody was handed crosses the network.</p>
 *
 * <p>So an absent value answers differently on either side of that line, and the panel draws the
 * answer rather than the stored field — a box drawn from a field that can be absent would be
 * unticked while the round runs anyway, or ticked while it does not.</p>
 */

const LOCAL: Vendor = {
  id: 'local',
  runtime: 'local',
  model: 'qwen',
  enabled: true,
  plan: true,
  code: true,
  baseUrl: '',
  executablePath: '',
  pricePerMillionIn: 0,
  pricePerMillionOut: 0,
};

const REMOTE: Vendor = {
  ...LOCAL,
  id: 'remsoft-dev-codex',
  runtime: 'remote',
  remoteVendor: 'codex',
  baseUrl: 'https://coai.example.com',
};

test('a Team server with no document switch does NOT take documents', () => {
  // The consent rule. Ticking `plan` never meant "this file may go to the shared box", and every
  // configuration written before documents existed has that tick.
  assert.equal(reviewsDocuments(REMOTE), false);
  assert.equal(reviewsDocuments({ ...REMOTE, plan: true }), false, 'the plan tick does not grant it');
});

/**
 * The three states have names, because the interesting one is the absence.
 *
 * <p>`coai-mcp` carries them as `DocumentReviews.Unspecified | Yes | No` — a routing rule reading a
 * null is what its doctrine forbids. The stored field here stays `boolean | undefined` because that
 * is the wire format `coai.vendors` holds and the settings block sends verbatim; the name is for
 * reading and for saying which state a test is about.</p>
 */
test('the three states are named, and the absent one is not "no"', () => {
  assert.equal(documentSetting(LOCAL), 'unspecified');
  assert.equal(documentSetting({ ...LOCAL, document: true }), 'yes');
  assert.equal(documentSetting({ ...LOCAL, document: false }), 'no');
  assert.notEqual(documentSetting(REMOTE), 'no', 'a Team server nobody asked was never told no');
  assert.equal(reviewsDocuments(REMOTE), false, 'it is read AS no, which is a different statement');
});
