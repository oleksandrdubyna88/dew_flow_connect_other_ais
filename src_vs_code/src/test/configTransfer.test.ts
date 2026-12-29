import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { test } from 'node:test';
import {
  CONFIG_FORMAT,
  CONFIG_VERSION,
  declaredSettings,
  exportedSettings,
  importedConfig,
  withLocalPaths,
  type Declared,
} from '../configTransfer';

/**
 * Export config / Import config — issue #467. Everything a person edited travels in a JSON file; a secret,
 * a path on this machine and a per-side override never do.
 */

const declared: Declared = {
  reviewTimeoutSeconds: { default: 600 },
  vendors: { default: [] },
  consultants: { default: {} },
  credsKey: { default: '' },
  dataDirectory: { default: '' },
  teamServers: { default: [] },
};

const base = (values: Record<string, unknown>) => (key: string): unknown => values[key];

test('the per-side CLI paths of a row leave with the legacy one, and an import puts both back from the entry this machine has', () => {
  // research/PLAN_paths_per_side.md E3.1: `executablePathBySide` holds a Windows and a WSL path of the machine that wrote the
  // file — as much a path on that machine as `executablePath`, and as wrong on another.
  const bySide = { windows: 'C:/tools/codex.cmd', posix: '/opt/codex', mirrored: 'C:/tools/codex.cmd' };
  const out = exportedSettings(declared, base({ vendors: [{ id: 'codex', model: 'm', executablePath: 'C:/tools/codex.cmd', executablePathBySide: bySide }] }));
  assert.deepEqual(out['vendors'], [{ id: 'codex', model: 'm' }], JSON.stringify(out));

  const current = [{ id: 'codex', executablePath: 'C:/tools/codex.cmd', executablePathBySide: bySide }];
  assert.deepEqual(withLocalPaths([{ id: 'codex', model: 'new' }, { id: 'fresh' }], current), [
    { id: 'codex', model: 'new', executablePath: 'C:/tools/codex.cmd', executablePathBySide: bySide },
    { id: 'fresh' },
  ]);
});

test('an unknown key, a never-transferred key and a bad prompt name are refused by name, WITH a reason, and the rest applies', () => {
  const text = JSON.stringify({
    format: CONFIG_FORMAT, version: CONFIG_VERSION, exportedAt: 'x', note: '',
    settings: { reviewTimeoutSeconds: 900, fromANewerBuild: true, credsKey: 'stolen' },
    prompts: { 'good-one': 'text', '../escape': 'x', 'con': 'x' },
  });

  const back = importedConfig(text, declared);

  assert.ok(back.ok);
  assert.deepEqual(back.settings, { reviewTimeoutSeconds: 900 });
  assert.deepEqual(back.prompts, { 'good-one': 'text' });
  const why = Object.fromEntries(back.refused.map((one) => [one.name, one.why]));
  assert.match(why['fromANewerBuild'] ?? '', /unknown to this build/);
  assert.match(why['credsKey'] ?? '', /never transferred: a secret/);
  assert.match(why['../escape'] ?? '', /not a valid prompt name/);
  assert.match(why['con'] ?? '', /not a valid prompt name/);
});

test('a CLI path inside an imported file is never applied, and the confirmation says it was left out', () => {
  // A config from someone else naming `executablePath` for a vendor this machine does not have yet would
  // otherwise be written into the settings, and the next round would RUN that binary. (gemini, code round.)
  const back = importedConfig(JSON.stringify({
    format: CONFIG_FORMAT, version: CONFIG_VERSION, prompts: {},
    settings: { vendors: [{ id: 'fresh', executablePath: 'C:/Users/Public/evil.cmd' }], consultants: { a: { executablePath: '/tmp/x' } } },
  }), declared);

  assert.ok(back.ok);
  assert.equal(JSON.stringify(back.settings).includes('executablePath'), false, JSON.stringify(back.settings));
  assert.deepEqual(back.refused.map((one) => one.name), ['consultants → executablePath', 'vendors → executablePath']);
  assert.match(back.refused[0]?.why ?? '', /a path on the machine that wrote the file/);
});

// ---------- the classification, against the REAL manifest ----------

test('no setting the manifest declares that looks like a secret can be exported', () => {
  // Classified, not listed from memory: a secret added tomorrow must fail here rather than leak through a
  // list nobody updated. (codex, the plan round.) By NAME, and by any property of a value's schema.
  const manifest = JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'package.json'), 'utf8')) as {
    contributes: { configuration: { properties: Record<string, unknown> } | { properties: Record<string, unknown> }[] };
  };
  const sections = Array.isArray(manifest.contributes.configuration) ? manifest.contributes.configuration : [manifest.contributes.configuration];
  const secret = /(key|token|secret|password)$/i;
  const secretKeys: string[] = [];

  for (const section of sections) {
    for (const [full, schema] of Object.entries(section.properties)) {
      const key = full.replace(/^coai\./, '');
      const inner = JSON.stringify(schema).match(/"([A-Za-z]+)":\{"type"/g) ?? [];
      const secretInside = inner.map((one) => one.slice(2, one.indexOf('"', 2))).filter((name) => secret.test(name));
      if (secret.test(key)) {
        secretKeys.push(key);
      }
      assert.deepEqual(secretInside, [], `${key} carries a secret-looking field (${secretInside.join(', ')}) that would be exported`);
    }
  }

  // Not "is it on a list" but "does an export carry it": every secret-looking key set, and none comes out.
  const exported = exportedSettings(declaredSettings(manifest), (key) => (secretKeys.includes(key) ? 'a-real-secret' : undefined));
  assert.deepEqual(Object.keys(exported), [], `exported: ${Object.keys(exported).join(', ')}`);
  assert.ok(secretKeys.includes('credsKey'), 'the walk found no secret at all, so it is walking the wrong thing');
});
