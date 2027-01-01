import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test, type TestContext } from 'node:test';
import { mkdirSync, mkdtempSync, rmSync, symlinkSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { localRun, samePlace } from '../roundStoresHost';

const PRINT = ['-e', 'process.stdin.on("data", (t) => process.stdout.write(t)).on("end", () => process.stdout.write(`|${process.env.COAI_DATA_DIR ?? ""}|${process.env.COAI_DATA_SIDE ?? ""}`))'];
const CALL = { ms: 10_000, maxBytes: 1024, input: 'keys' };

test('the folder that is named is the only one the program hears of, and the keys come on stdin', async (context) => {
  const before = process.env['COAI_DATA_SIDE'];
  process.env['COAI_DATA_SIDE'] = 'windows';
  context.after(() => { if (before === undefined) { delete process.env['COAI_DATA_SIDE']; } else { process.env['COAI_DATA_SIDE'] = before; } });

  const answer = await localRun(() => process.execPath, '/home/ann/coai-data')(PRINT, CALL);

  assert.equal(answer.output, 'keys|/home/ann/coai-data|', 'a side is in the folder already, and must not be put there twice');
});

test('a call that is given up ends its program', async () => {
  const answer = await localRun(() => process.execPath, '/home/ann/coai-data')(['-e', 'setTimeout(() => {}, 60000)'], { ...CALL, ms: 50_000, stop: () => true });

  assert.equal(answer.ended, 'stopped');
});

test('without an installed coai-mcp the reason is said, and nothing is started', async () => {
  assert.match(String((await localRun(() => undefined)([], CALL)).why), /not installed/);
});

test('a folder under two names is one place', { skip: process.platform === 'win32' }, async (context: TestContext) => {
  const root = mkdtempSync(join(tmpdir(), 'coai-same-place-'));
  context.after(() => { rmSync(root, { recursive: true, force: true }); });
  mkdirSync(join(root, 'data'));
  symlinkSync(join(root, 'data'), join(root, 'other'));

  assert.equal(await samePlace(join(root, 'data'), join(root, 'other')), true);
  assert.equal(await samePlace(join(root, 'data'), root), false);
  assert.equal(await samePlace(join(root, 'not there'), join(root, 'data')), false);
});
