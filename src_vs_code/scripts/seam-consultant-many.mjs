/**
 * The several-consultants leg of the settings seam (todo/PLAN_cons_asks_several_consultants.md, E2.S2).
 *
 * <p>A caller's entry carries `also` — its further consultants — only to a binary that lists `consultantsMany`. The two halves have
 * to agree on the shape: the file is written through the extension's own writer with an `also`, and the REAL binary's
 * `--consultants` must still read the setting and ask the FIRST consultant (a server that could not parse the `also` would refuse
 * every cons by name). A binary without the feature must not be handed the member, which an older server skips without a word.</p>
 */
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const { serverSettingsJsonWith } = await import('../out/serverSettingsFile.js');
const { settingsFrom } = await import('../out/settingsShape.js');
const { vendorsFrom } = await import('../out/vendors.js');
const { FEATURES } = await import('../out/binaryFeatures.js');

const ROWS = [
  { id: 'codex', runtime: 'codex', model: 'gpt-x', enabled: true },
  { id: 'consult-a', runtime: 'claude', model: 'opus', enabled: false, uses: ['consultant'], vaultKeyName: 'claude' },
  { id: 'consult-b', runtime: 'codex', model: 'gpt-y', enabled: false, uses: ['consultant'] },
];

const FEATURES_ASKED = [FEATURES.consultantRow, FEATURES.consultantsMany];

/** @returns {Promise<{ also: number }>} what the leg saw, for its line */
export async function consultantManySeam({ binary, fail, timeoutMs }) {
  const sent = await writtenAndAsked(binary, FEATURES_ASKED, timeoutMs);
  if (sent.also !== 1) {
    fail(`the settings file did not carry the further consultant to a binary that lists consultantsMany (also: ${sent.also})`);
  }
  if (sent.first?.available !== true || sent.first?.consultant !== 'consult-a') {
    fail(`the server could not take an entry with an also — the claude caller's consultant is ${JSON.stringify(sent.first)}`);
  }
  const held = await writtenAndAsked(binary, FEATURES_ASKED.filter((one) => one !== FEATURES.consultantsMany), timeoutMs);
  if (held.also !== 0) {
    fail('a binary without consultantsMany was handed the also anyway');
  }

  return { also: sent.also };
}

async function writtenAndAsked(binary, features, timeoutMs) {
  // testsToDelete-exempt: raw-temp — a library; every importer is an entry with the wrap or a test under the runner, pinned by runnerScripts E9
  const dir = mkdtempSync(join(tmpdir(), 'coai-seam-consultant-many-'));
  try {
    const stored = { vendors: ROWS, consultants: { claude: { vendor: 'consult-a', also: [{ vendor: 'consult-b' }] } } };
    const read = (key) => stored[key];
    const write = { writtenBy: '9.9.9', installedServerVersion: '', priceOf: () => undefined, features, featuresSettled: false };
    writeFileSync(join(dir, 'settings.json'), serverSettingsJsonWith(settingsFrom(read), vendorsFrom(ROWS), write), 'utf8');
    // The env values are JSON written INTO the settings file as strings: parse twice, never search the text.
    const consultants = JSON.parse(JSON.parse(readFileSync(join(dir, 'settings.json'), 'utf8'))['COAI_CONSULTANTS'] ?? '{}');
    const answer = await consultantsIn(binary, dir, timeoutMs);

    return { also: (consultants['claude']?.['also'] ?? []).length, first: (answer.consultants ?? []).find((one) => one.callerKind === 'claude') };
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

function consultantsIn(binary, dataDir, timeoutMs) {
  return new Promise((done, broke) => {
    const child = spawn('dotnet', [binary, '--consultants'], {
      env: { ...process.env, COAI_DATA_DIR: dataDir, COAI_VENDORS: '', COAI_PROVIDERS: '', COAI_CONSULTANTS: '' },
      stdio: ['ignore', 'pipe', 'pipe'],
    });
    let out = '';
    let err = '';
    const deadline = setTimeout(() => {
      child.kill('SIGKILL');
      broke(new Error(`--consultants did not answer within ${timeoutMs} ms`));
    }, timeoutMs);
    child.stdout.on('data', (b) => { out += String(b); });
    child.stderr.on('data', (b) => { err += String(b); });
    child.on('error', (e) => { clearTimeout(deadline); broke(e); });
    child.on('close', (code) => {
      clearTimeout(deadline);
      if (code !== 0) {
        broke(new Error(`--consultants exited ${code}\n${err}`));
        return;
      }
      done(JSON.parse(out));
    });
  });
}
