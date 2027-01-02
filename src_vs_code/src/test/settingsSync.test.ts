import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ExistingFile, ServerSettingsSync } from '../serverSettingsSync';
import { CoaiSettings, DEFAULTS } from '../settingsShape';
import { DEFAULT_VENDORS, Vendor } from '../vendors';

/**
 * Settings reach the server whether or not anybody has opened the panel.
 *
 * <p><b>The report.</b> A colleague on macOS set `coai.onExhausted` to `good_enough` in VS Code
 * settings, restarted, and the server launched by Claude Code still answered `call_human` an hour
 * later — ten third rounds in a row. The mechanism that was supposed to carry it exists and has
 * since `mcp-v0.3.1`: the extension writes `<dataDir>/settings.json` and the server reads it under
 * the environment. It simply never ran.</p>
 *
 * <p><b>Why it never ran.</b> The write lived in `PanelProvider.render()`, behind
 * `if (this.view === undefined) return;`, and `this.view` is set in `resolveWebviewView` — which
 * VS Code calls LAZILY, only when the view is first made visible. The `onDidChangeConfiguration`
 * subscription was registered inside that same method. So in a window where nobody had opened the
 * ConnectOtherAIs panel, nothing watched the settings and nothing mirrored them; the server kept
 * running on whatever `env` block had been pasted into a client config months earlier.</p>
 *
 * <p>The fix is not a bigger guard. It is that mirroring settings to the server was never the
 * PANEL's job: the server needs them whether a person is looking at a webview or not, so the sync
 * belongs to the extension and takes no view at all. These tests are what makes that structural,
 * rather than a comment somebody later moves back.</p>
 */

/**
 * A configuration the compiler checks, rather than one cast past it.
 *
 * <p>These fixtures were written with `as never` on both halves, which turns off exactly the check
 * that would catch a settings shape drifting out from under them. Two reviewers named it on the same
 * round, and the rule they cited says what to do instead: a typed factory with real defaults and
 * typed overrides. It was copied from the fixture next to it, which is the specific thing
 * reuse-first forbids — do not imitate a pattern you can see is wrong because everything here does
 * it that way.</p>
 */
function configuration(over: Partial<CoaiSettings> = {}): { settings: CoaiSettings; vendors: readonly Vendor[] } {
  return { settings: { ...DEFAULTS, ...over }, vendors: DEFAULT_VENDORS };
}

test('a write that fails does not stop the next one from trying', async () => {
  // The disk being unwritable is not worth interrupting anyone over — but it must not leave the
  // sync believing it already wrote what it did not.
  let attempts = 0;
  const it = new ServerSettingsSync(
    () => ({ settings: DEFAULTS, vendors: DEFAULT_VENDORS }),
    async () => {
      attempts += 1;
      throw new Error('read-only volume');
    },
  );

  await it.sync();
  await it.sync();

  assert.equal(attempts, 2, 'a failed write must be retried, not remembered as done');
});

/**
 * The file every window shares records which build wrote it, and an older build stands down.
 *
 * <p><b>The report, 2026-09-07.</b> A Team-server reviewer was added in one VS Code window and
 * vanished from every round. VS Code's own `coai.vendors` held it correctly — `runtime: "remote"`,
 * `remoteVendor: "claude"` — and `<dataDir>/settings.json` held it as `runtime: "codex"`, written
 * 0.4 seconds later. Two extension hosts, one file. One of the windows had been open since before
 * the update and was running 0.31.0, whose `RUNTIMES` has no `remote`; `vendorsFrom` rewrites an
 * unknown runtime to `codex` so the row still launches something, and `ServerSettingsSync` then
 * wrote that coerced value out. A rendering fallback became a persisted fact.</p>
 *
 * <p>The guard cannot be retroactive — 0.31.0 has already shipped and has no guard in it — so it
 * stops the NEXT pair, and today's machine is unstuck by reloading the stale window. That limit is
 * stated rather than implied.</p>
 */
/** A file with these contents, or — for the empty string — no file at all. */
function asFile(existing: string): ExistingFile {
  return existing.length === 0 ? { kind: 'absent' } : { kind: 'contents', text: existing };
}

function stamped(existing: string, version = '0.31.3') {
  const written: string[] = [];
  const refusals: string[] = [];
  const it = new ServerSettingsSync(
    () => configuration({ onExhausted: 'good_enough' }),
    async (json: string) => {
      written.push(json);
    },
    version,
    async () => asFile(existing),
    (theirs: string) => refusals.push(theirs),
  );
  return { it, written, refusals };
}

test('the file says which build wrote it', async () => {
  const { it, written } = stamped('');

  await it.sync();

  assert.equal(
    (JSON.parse(written[0]!) as Record<string, string>)['COAI_WRITTEN_BY'],
    '0.31.3',
    'without a stamp no build can tell whether it is about to overwrite a newer one',
  );
});

test('an older build does not overwrite what a newer one wrote', async () => {
  const { it, written, refusals } = stamped('{"COAI_WRITTEN_BY":"0.31.9"}', '0.31.3');

  await it.sync();

  assert.equal(written.length, 0, 'this is the write that reverted a reviewer nobody could see');
  assert.deepEqual(refusals, ['0.31.9'], 'a silent stand-down is the same defect from the other side');
});

test('the read, the comparison and the write happen inside the section, not around it', async () => {
  // A guard that reads a stamp and then overwrites it is a time-of-check-to-time-of-use race: two
  // guard-aware hosts can both read a stamp they are allowed to overwrite, and the second to finish
  // wins with a payload decided before the first one's write existed. Raised three times on this
  // plan's own round. The order below is what makes the guard mean anything.
  const order: string[] = [];
  const it = new ServerSettingsSync(
    () => configuration({ onExhausted: 'good_enough' }),
    async () => {
      order.push('write');
    },
    '0.31.3',
    async () => {
      order.push('read');
      return { kind: 'absent' };
    },
    () => {},
    async (work) => {
      order.push('lock');
      await work();
      order.push('unlock');

      return true;
    },
  );

  assert.equal(await it.sync(), 'written');
  assert.deepEqual(order, ['lock', 'read', 'write', 'unlock']);
});

/** Waits for a write to begin, and says which one never did. */
async function until(begun: () => boolean, what: string): Promise<void> {
  const ends = Date.now() + 5_000;
  while (!begun()) {
    assert.ok(Date.now() < ends, `${what} never began`);
    await new Promise((resolve) => { setImmediate(resolve); });
  }
}

test('after the data folder changed, the same settings are written again, also when a write into the old folder was still running', async () => {
  let written = 0;
  let finish = (): void => undefined;
  const it = new ServerSettingsSync(
    () => configuration(),
    () => {
      written += 1;

      return new Promise((resolve) => { finish = resolve; });
    },
  );

  const old = it.sync();
  await until(() => written === 1, 'the first write');
  it.forget();
  finish();
  await old;
  const now = it.sync();
  await until(() => written === 2, 'the second write');
  finish();

  assert.deepEqual([await now, written], ['written', 2]);
  assert.equal(await it.sync(), 'unchanged');
});
