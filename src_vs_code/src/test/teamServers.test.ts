import '../../scripts/inRunFolder.cjs';
import * as assert from 'node:assert';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import {
  isSafeAdvertisedScope,
  isUsableVendorId,
  serverVendorOf,
  teamServerFingerprint,
} from '../teamServers';

/**
 * The vectors live outside both implementations and BOTH suites assert them.
 *
 * The extension writes the Team-server token file and the MCP shim reads it, each deriving the path
 * independently — TypeScript's `URL` here, .NET's `Uri` there. Isolated unit tests on each side
 * cannot catch a divergence, because each side is self-consistent; the failure appears only as a
 * person signing in successfully and being told they are not signed in one second later, signing in
 * again, and it happening again. Raised independently by two reviewers on the plan round of epic 3.
 */
interface Vector {
  readonly why: string;
  readonly inputs: readonly string[];
  readonly canonical: string;
  readonly fingerprint: string;
}

const VECTORS: readonly Vector[] = JSON.parse(
  readFileSync(join(__dirname, '..', '..', '..', 'shared', 'team-server-url-vectors.json'), 'utf8'),
).vectors;

test('every spelling fingerprints to the answer C# also produces', () => {
  for (const vector of VECTORS) {
    for (const input of vector.inputs) {
      assert.strictEqual(
        teamServerFingerprint(input),
        vector.fingerprint,
        `${JSON.stringify(input)} — ${vector.why}`,
      );
    }
  }
});

test('a row written before remoteVendor existed still names its vendor to the server', () => {
  // The signature of this defect is documented: a 400 saying `'<server>-<vendor>' is not a vendor
  // here`, zero tokens, seconds per round — and this repository shipped it in three releases before
  // `remoteVendor` existed. Falling back to the ROW id repeats it for every configuration saved
  // before that field, which is every configuration older than three releases. (codex, twice.)
  assert.strictEqual(serverVendorOf({ id: 'remsoft-dev-codex' }, 'remsoft-dev'), 'codex');
  // A recorded one is taken as it stands, whatever the row is called.
  assert.strictEqual(serverVendorOf({ id: 'anything', remoteVendor: 'gemini' }, 'remsoft-dev'), 'gemini');
  // A server id that is not this row's prefix cannot be stripped, and guessing would be worse than
  // sending what is there: the id is at least what a person can see in their settings.
  assert.strictEqual(serverVendorOf({ id: 'other-codex' }, 'remsoft-dev'), 'other-codex');
  // A hyphenated vendor keeps every hyphen it had — only the server's own prefix comes off.
  assert.strictEqual(serverVendorOf({ id: 'remsoft-dev-gpt-5-codex' }, 'remsoft-dev'), 'gpt-5-codex');
  // JSON a person edits: a blank or non-string field is an absent one, the same question
  // `panelView` asks of the same field, asked the same way.
  assert.strictEqual(serverVendorOf({ id: 'remsoft-dev-codex', remoteVendor: '  ' }, 'remsoft-dev'), 'codex');
});

test('a hostile server cannot name a scope that reads anybody’s mail', () => {
  // The plan round's most serious finding: a shape check is not a trust check. A person adds a
  // server by typing a URL; without this, a hostile one could advertise any scope and the extension
  // would mint a Microsoft token for it and post it straight back.
  for (const hostile of [
    'https://graph.microsoft.com/Mail.Read',
    'https://graph.microsoft.com/.default',
    'Mail.ReadWrite',
    'api://graph.microsoft.com/coai.access',
    // The right application shape, the WRONG permission — a different scope on the same app.
    'api://c0a1b2d3-1111-2222-3333-444455556666/Files.ReadWrite.All',
    'api://c0a1b2d3-1111-2222-3333-444455556666/coai.access extra',
    'api://not-a-guid/coai.access',
    '',
    undefined,
    42,
  ]) {
    assert.strictEqual(isSafeAdvertisedScope(hostile), false, `accepted ${String(hostile)}`);
  }
});

test('a vendor id a SERVER sent is checked before it becomes an id here', () => {
  // A catalog is a stranger's answer, and this id lands in a reviewer row id — which names that
  // row's spending history and its vault key — and on a command line as `--vendor`. Caught on the
  // code round.
  for (const good of ['codex', 'DeepSeek', 'gpt-oss', 'claude.opus', 'a', 'A1_b-c.d']) {
    assert.strictEqual(isUsableVendorId(good), true, `refused ${good}`);
  }

  for (const bad of [
    '../../other',
    '..',
    '/etc/passwd',
    'a/b',
    'a\b',
    'has space',
    '-leading-dash',
    '.leading-dot',
    '',
    'x'.repeat(65),
    undefined,
    42,
    null,
  ]) {
    assert.strictEqual(isUsableVendorId(bad), false, `accepted ${String(bad)}`);
  }
});
