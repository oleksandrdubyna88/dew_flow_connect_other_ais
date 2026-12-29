import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { join } from 'node:path';
import { test } from 'node:test';
import { owned } from '../../scripts/owned.mjs';
import { homeEnvironment, sessionsFor } from '../../scripts/seam-session.mjs';

test('a child started with the leg environment sees the scratch home and not the developer own', async () => {
  // The REAL spawn path (sessionsFor), against a stand-in that answers every request with its own environment: what is asserted
  // is what the child received, even when the parent runs with a HOME and a CODEX_HOME of its own that would otherwise be inherited.
  const home = join(owned.tempRoot(), 'coai-seam-env-probe-home');
  const echo = 'process.stdin.on("data", (b) => { for (const l of String(b).split("\\n")) { if (!l.trim()) continue; const m = JSON.parse(l); '
    + 'if (m.id !== undefined) console.log(JSON.stringify({ id: m.id, result: { HOME: process.env.HOME, USERPROFILE: process.env.USERPROFILE, CODEX_HOME: process.env.CODEX_HOME } })); } });';
  const before = { HOME: process.env.HOME, USERPROFILE: process.env.USERPROFILE, CODEX_HOME: process.env.CODEX_HOME };
  process.env.HOME = join(owned.tempRoot(), 'the-developers-home');
  process.env.USERPROFILE = process.env.HOME;
  process.env.CODEX_HOME = join(process.env.HOME, '.codex');
  const session = sessionsFor({ command: process.execPath, args: ['-e', echo], dataDir: '', timeoutMs: 20_000 })(homeEnvironment(home));
  try {
    const seen = (await session.tools()).result;

    assert.deepEqual(seen, { HOME: home, USERPROFILE: home, CODEX_HOME: join(home, '.codex') });
  } finally {
    await session.close();
    for (const [name, value] of Object.entries(before)) {
      if (value === undefined) {
        delete process.env[name];
      } else {
        process.env[name] = value;
      }
    }
  }
});
