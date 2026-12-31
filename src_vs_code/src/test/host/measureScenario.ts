import * as assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';

/**
 * ONE cold-start sample, run inside a real extension host (v2 extension.md § 2 "Measurement"; epic E2, story S2).
 *
 * <p>`scripts/run-host.mjs measure` launches a separate editor for each sample, with a user-data directory, an extensions
 * directory and a data directory of that sample's own, so nothing a previous sample left (restored view state, a warm cache
 * in the profile) can have loaded anything of the extension before the clock. This file is what runs in that editor:</p>
 * <ol>
 *   <li>wait for the step of the window's start (`startStep`, issue #1221): the editor activates the extension after the start of every window, and what that step loads must be there before the clock, where
 *       `scripts/coldstart-lib.mjs` refuses it. (The v1 baseline, `COAI_MEASURE_RECORD_ONLY=1`, has no such step; whether it was active is recorded.)</li>
 *   <li>start the clock — here, in the driver, just before the command is dispatched — and run
 *       `workbench.view.extension.coai`, which opens the sidebar;</li>
 *   <li>wait for a FRESH `menuReady`: the moment the sidebar shows its REAL menu (every section header, none inert) and says so, marked at or after the
 *       clock started; fail if none comes. (The v1 baseline, `COAI_MEASURE_RECORD_ONLY=1`, has no such mark and waits for its `ready`, as before 2026-11-23.)</li>
 *   <li>read the marks through `coai.__measure` (registered because the launch sets COAI_MEASURE=1) and write the raw record
 *       to the file the launcher named. What M1/M2/M3 are, and whether the sample passes, is decided by the launcher
 *       (`scripts/coldstart-lib.mjs`), from that record.</li>
 * </ol>
 *
 * <p>The clock is `performance.timeOrigin + performance.now()`, the same as the marks, in the same process: the driver
 * and the extension share one extension host.</p>
 */

const EXTENSION = 'remsoftdev.connect-other-ais';
const OPEN_SIDEBAR = 'workbench.view.extension.coai';
const MEASURE = 'coai.__measure';

interface Report {
  readonly schema: 1;
  readonly marks: readonly { readonly name: string; readonly at: number }[];
  readonly host: Record<string, unknown>;
}

const clock = (): number => performance.timeOrigin + performance.now();

/** The marks, or `undefined` while the command is not there yet (the extension has not activated) or the call failed. */
async function marksNow(): Promise<Report | undefined> {
  try {
    return await vscode.commands.executeCommand<Report>(MEASURE);
  } catch {
    return undefined;
  }
}

/** Waits for the mark `name` at or after `t0`; polling does not affect the numbers, which come from the marks' own times. */
async function freshMark(name: string, t0: number, ms: number): Promise<Report | undefined> {
  const deadline = Date.now() + ms;
  let last: Report | undefined;
  while (Date.now() < deadline) {
    last = (await marksNow()) ?? last;
    if (last?.marks.some((one) => one.name === name && one.at >= t0) === true) {
      return last;
    }
    // Polling on purpose: each probe must finish before the next one starts.
    await new Promise((wake) => setTimeout(wake, 25)); // NOSONAR
  }

  return last;
}

export async function run(): Promise<void> {
  const out = process.env['COAI_MEASURE_OUT'];
  assert.ok(out !== undefined && out !== '', 'COAI_MEASURE_OUT names no file: the launcher did not say where this sample goes');
  assert.equal(process.env['COAI_MEASURE'], '1', 'COAI_MEASURE is not 1 in this host, so coai.__measure is not registered and nothing can be read');
  const recordOnly = process.env['COAI_MEASURE_RECORD_ONLY'] === '1';
  const extension = vscode.extensions.getExtension(EXTENSION);
  assert.ok(extension !== undefined, 'the extension under test is not installed in this host, so nothing below is about it');

  if (!recordOnly) {
    const started = await freshMark('startStep', 0, 20_000);
    assert.ok(started?.marks.some((one) => one.name === 'startStep') === true, 'the step of the window\'s start did not run within 20 s: the extension is not activated by the start of a window (onStartupFinished), or its timer is gone');
  }
  const startedActive = extension.isActive;

  const t0 = clock();
  await vscode.commands.executeCommand(OPEN_SIDEBAR);
  // The end of M2: the real menu works. The v1 baseline has no such mark, and its end is its `ready`.
  const endMark = recordOnly ? 'ready' : 'menuReady';
  const report = await freshMark(endMark, t0, 20_000);
  assert.ok(report !== undefined, `${MEASURE} never answered: the extension did not register it (COAI_MEASURE=1 must reach it) or never activated`);
  const fresh = report.marks.some((one) => one.name === endMark && one.at >= t0);

  fs.mkdirSync(path.dirname(out), { recursive: true });
  fs.writeFileSync(out, `${JSON.stringify({
    schema: 1,
    sample: Number(process.env['COAI_MEASURE_SAMPLE'] ?? '0'),
    t0,
    startedActive,
    marks: report.marks,
    host: report.host,
  }, null, 2)}\n`);

  assert.ok(fresh, `no fresh ${endMark} from the sidebar within 20 s of the command: the webview never showed its real menu`);
}
