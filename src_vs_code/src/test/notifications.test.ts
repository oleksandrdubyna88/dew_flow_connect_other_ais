import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  DETAIL_LIMIT,
  NotificationRecord,
  notificationLine,
  parseNotificationLine,
  safeText,
} from '../notifications';

/**
 * The record shape, the line it becomes, and the line read back.
 *
 * <p>The first test is the one that matters and it is deliberately written NOT to name the fields
 * it covers: it reads them off the record. A test that listed `title`, `detail`, `cure` would
 * repeat a list the code also holds and would not notice the field added next year — which is the
 * defect the plan round found in this plan's own first draft, where the redaction covered `detail`
 * and left eight other strings composed from the same exception text.</p>
 */

/** A secret no redactor may let through, in a shape all of them recognise. */
const SECRET = 'Bearer abcdefghijklmnopqrstuvwxyz0123456789';

/** Every string field this record type has, filled — so the sweep below has something to sweep. */
function everyFieldFilled(value: string): NotificationRecord {
  return {
    utc: '2026-09-16T17:05:39.812Z',
    class: 'stand-down',
    source: value,
    code: value,
    subject: value,
    title: value,
    detail: value,
    cure: value,
    action: value,
    answer: value,
    run: value,
    repo: value,
    branch: value,
    session: value,
    provider: value,
    role: value,
    pid: 37308,
    seq: 10,
  };
}

test('no string field of a record reaches the line carrying a secret', () => {
  const record = everyFieldFilled(`something went wrong: ${SECRET}`);

  const line = notificationLine(record);

  assert.ok(!line.includes('abcdefghijklmnopqrstuvwxyz0123456789'), line);
  assert.ok(line.includes('[redacted]'));

  // And the sweep really did visit every string: read the fields back off the record rather than
  // naming them, so a field added later is covered by this test the day it is added.
  const strings = Object.entries(record).filter(([, v]) => typeof v === 'string');
  assert.ok(strings.length >= 15, `expected the record to have string fields to sweep, got ${strings.length}`);
  const read = parseNotificationLine(line.trim());
  assert.ok(read !== undefined);
  const back = read as unknown as Record<string, unknown>;
  for (const [field] of strings) {
    const after: unknown = back[field];
    if (typeof after === 'string') {
      assert.ok(
        !after.includes('abcdefghijklmnopqrstuvwxyz0123456789'),
        `${field} kept the secret: ${after}`,
      );
    }
  }
});

test('a url carrying its own credentials loses them and keeps its host', () => {
  const safe = safeText('failed against https://someone:hunter2@coai.remsoft.dev/api', DETAIL_LIMIT);

  assert.ok(!safe.includes('hunter2'), safe);
  assert.ok(safe.includes('coai.remsoft.dev'), safe);
});

test('vendor key shapes are recognised on sight', () => {
  for (const key of ['sk-abcdefghijklmnop', 'ghp_abcdefghijklmnop', 'xoxb-abcdefghijklmnop']) {
    const safe = safeText(`the cli said: ${key}`, DETAIL_LIMIT);
    assert.ok(!safe.includes('abcdefghijklmnop'), `${key} survived as ${safe}`);
  }
});

test('a credential NAMED and given in ordinary text is taken out, not only one in a URL', () => {
  // The redaction covered URL parameters, URL userinfo, Authorization-style prefixes and vendor key
  // shapes — and nothing at all for the shape these records actually carry most often, because they
  // are built from text nobody chose and a server that refuses a request quotes what it was given
  // back at you. (codex, the code round.)
  const line = notificationLine({
    utc: '2026-09-16T17:05:39.812Z',
    class: 'failure',
    source: 'coai-mcp',
    code: 'server-refused',
    title: 'the gateway said password=letmein was wrong',
    detail: 'api_key: abc123def456 and {"client_secret": "s3cr3t-value"} and PASSWORD = hunter2',
  });

  assert.ok(!line.includes('letmein'), line);
  assert.ok(!line.includes('abc123def456'), line);
  assert.ok(!line.includes('s3cr3t-value'), line);
  assert.ok(!line.includes('hunter2'), line);
  assert.ok(line.includes('[redacted]'));
});
