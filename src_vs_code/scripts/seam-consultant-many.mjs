/**
 * The several-consultants leg of the settings seam (todo/PLAN_cons_asks_several_consultants.md, E2.S2).
 *
 * <p>A caller's entry carries `also` — its further consultants — only to a binary that lists `consultantsMany`. The two halves have
 * to agree on the shape: the file is written through the extension's own writer with an `also`, and the REAL binary's
 * `--consultants` must still read the setting and ask the FIRST consultant (a server that could not parse the `also` would refuse
 * every cons by name). A binary without the feature must not be handed the member, which an older server skips without a word.</p>
 */
import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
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

/** The second consultant's row id carries a colon and a pipe: unsafe in a file name on Windows, fine on this OS — both halves must still spell its key alike. */
const SECOND = 'seam:b|c';

/**
 * The health half of the several-consultants seam (E2.S4 of the cons plan): the REAL binary asks two consultants of one caller, and the
 * extension's own code finds and moves the files it wrote.
 *
 * <p>Every unit test of the extension's key and its move reads names the extension built; this leg runs the server that builds the same
 * names (`ConsultHealthKeys`) and holds the two level: the answer files of a `cons` call that asked two consultants are where
 * `healthPaths` and `healthKey` look; the survey's rows are placed by `rowKeys`; a check of the second consultant names the key it files
 * itself under; and `planHealthMoves` + `applyHealthPlan` — what removing the first consultant does — turn the second's files into the
 * caller's own, with the very bytes the server wrote.</p>
 *
 * @param {{ binary: string, fail: (why: string) => never, timeoutMs: number, dataDir: string, repoPath: string, cli: string,
 *   serverSession: (env?: Record<string, string>) => any, answerOf: (reply: unknown) => any }} on the leg's parts, from run-seam.mjs
 * @returns {Promise<{ files: string[], moved: string }>} what it saw, for its line
 */
export async function consultantManyHealthSeam({ binary, fail, timeoutMs, dataDir, repoPath, cli, serverSession, answerOf }) {
  const { healthKey, rowKeys } = await import('../out/consultantHealthKey.js');
  const { healthPaths } = await import('../out/consultantHealthRead.js');
  const { applyHealthPlan, planHealthMoves } = await import('../out/consultantHealthMove.js');
  const { parseConsultantsAnswer, parseCheckDocument } = await import('../out/consultantHealth.js');

  const row = (id, model) => ({ id, runtime: 'codex', model, enabled: false, plan: false, code: false, uses: ['consultant'], baseUrl: '', executablePath: cli, pricePerMillionIn: 0, pricePerMillionOut: 0 });
  const rows = [row('seam-a', 'seam-model-a'), row(SECOND, 'seam-model-b')];
  const stored = { vendors: rows, consultants: { other: { vendor: 'seam-a', also: [{ vendor: SECOND }] } } };
  const write = { writtenBy: '9.9.9', installedServerVersion: '', priceOf: () => undefined, features: FEATURES_ASKED, featuresSettled: false };
  writeFileSync(join(dataDir, 'settings.json'), serverSettingsJsonWith(settingsFrom((key) => stored[key]), vendorsFrom(rows), write), 'utf8');
  const fake = {
    FAKECLI_MODE: 'vendor',
    FAKECLI_STDOUT: `${JSON.stringify({ type: 'thread.started', thread_id: '0199-seam-many' })}\n`,
    FAKECLI_OUTFILE_TEXT: 'Print the token stream: your loop stops one short.',
  };

  const session = serverSession(fake);
  await session.ready;
  let reply;
  try {
    reply = answerOf(await session.consult(repoPath));
  } finally {
    await session.close();
  }
  if (reply.status !== 'complete' || (reply.consultants ?? []).length !== 2) {
    fail(`the real server did not ask both consultants of the caller: ${JSON.stringify(reply).slice(0, 500)}`);
  }

  const paths = healthPaths(dataDir);
  const first = paths.answer('other');
  const further = paths.answer(healthKey('other', 1, SECOND));
  if (!existsSync(first) || !existsSync(further)) {
    fail(`the answer files are not where the extension looks: ${first} (${existsSync(first)}), ${further} (${existsSync(further)})`);
  }

  // The survey: the first row of the caller keeps its place, the further one follows, and the extension files them under the keys the server used.
  const survey = parseConsultantsAnswer(0, await outputOf(binary, ['--consultants'], { ...fake, COAI_DATA_DIR: dataDir, COAI_VENDORS: '', COAI_PROVIDERS: '', COAI_CONSULTANTS: '' }, timeoutMs));
  const ours = survey.kind === 'answered' ? survey.report.consultants.filter((one) => one.callerKind === 'other') : [];
  if (ours.map((one) => one.consultant).join() !== `seam-a,${SECOND}` || rowKeys(ours).join() !== ['other', healthKey('other', 1, SECOND)].join()) {
    fail(`the survey does not place the two consultants as the extension keys them: ${JSON.stringify(ours.map((one) => one.consultant))}`);
  }

  // A check of the further consultant files itself under the key the extension would read.
  const checked = parseCheckDocument(await outputOf(binary, ['--check-consultant', '--caller', 'other', '--consultant', SECOND], { ...fake, COAI_DATA_DIR: dataDir, COAI_VENDORS: '', COAI_PROVIDERS: '', COAI_CONSULTANTS: '' }, timeoutMs));
  if (checked?.callerKind !== healthKey('other', 1, SECOND) || !existsSync(paths.check(healthKey('other', 1, SECOND)))) {
    fail(`the check of the second consultant is not filed under ${healthKey('other', 1, SECOND)}: ${JSON.stringify(checked).slice(0, 300)}`);
  }

  // Removing the first consultant: the second's files become the caller's, byte for byte, and nothing is left under the old key.
  const furtherBytes = readFileSync(further, 'utf8');
  const problems = await applyHealthPlan(dataDir, planHealthMoves('other', ['seam-a', SECOND], [SECOND]));
  const now = existsSync(first) ? readFileSync(first, 'utf8') : '';
  if (problems.length > 0 || now !== furtherBytes || existsSync(further) || existsSync(paths.check(healthKey('other', 1, SECOND)))) {
    fail(`the extension's move did not turn the second consultant's files into the caller's: ${JSON.stringify(problems)} same=${now === furtherBytes}`);
  }

  return { files: [first, further], moved: first };
}

/** One spawn of the binary's one-shot mode: stdout, or a failure naming the code. */
function outputOf(binary, args, env, timeoutMs) {
  return new Promise((done, broke) => {
    const child = spawn('dotnet', [binary, ...args], { env: { ...process.env, ...env }, stdio: ['ignore', 'pipe', 'pipe'] });
    let out = '';
    let err = '';
    const deadline = setTimeout(() => { child.kill('SIGKILL'); broke(new Error(`${args[0]} did not answer within ${timeoutMs} ms`)); }, timeoutMs);
    child.stdout.on('data', (b) => { out += String(b); });
    child.stderr.on('data', (b) => { err += String(b); });
    child.on('error', (e) => { clearTimeout(deadline); broke(e); });
    child.on('close', (code) => {
      clearTimeout(deadline);
      if (code === 0) {
        done(out);
      } else {
        broke(new Error(`${args[0]} exited ${code}\n${err}`));
      }
    });
  });
}
