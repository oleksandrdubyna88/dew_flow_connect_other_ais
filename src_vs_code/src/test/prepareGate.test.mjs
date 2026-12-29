import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath, pathToFileURL } from 'node:url';
import {
  consultantBody, featureBody, gateBody, prepareGate, questionBody, CONSULTANT_OUTPUT, CONSULTANT_SOURCE, FEATURE_OUTPUT, FEATURE_SOURCE,
  OUTPUT, QUESTION_OUTPUT, QUESTION_SOURCE, SOURCE,
} from '../../scripts/prepare-gate.mjs';
import { owned } from '../../scripts/owned.mjs';

test('only leading metadata is removed and a later delimiter remains in the gate body', () => {
  const body = '<!-- coai-snippet v5 -->\n## Multi-model review gate (ConnectOtherAIs)\n\nFirst.\n---\nSecond.\n';
  assert.equal(gateBody('---\nid: common.gate\n---\n' + body), body);
  assert.equal(gateBody(('---\nid: common.gate\n---\n' + body).replaceAll('\n', '\r\n')), body);
  assert.throws(() => gateBody('---\nmissing closing delimiter'), /unterminated/);
  assert.throws(() => gateBody('---\nid: common.gate\n---\nempty'), /missing canonical/);
});

test('the ownership markers a rule carries are metadata too, and never reach the paste', () => {
  // The conventions release of 2026-09-15 armed an ownership check, and its `owns:` lines sit
  // between the frontmatter and the snippet marker. They are delivery metadata exactly as the
  // frontmatter is — they say which product names a shared rule is allowed to use — and pasting
  // them into somebody's CLAUDE.md would ship a lint annotation as an instruction. Until this they
  // were not stripped, so the body no longer STARTED with the marker and the whole build stopped
  // with `missing canonical marker`.
  const body = '<!-- coai-snippet v5 -->\n## Multi-model review gate (ConnectOtherAIs)\n\nFirst.\n';
  const owns = "<!-- owns: coai — the MCP server's own name -->\n<!-- owns: ConnectOtherAIs — the product -->\n";
  const commentary = '<!-- A token is matched EXACTLY, so one name does not cover another. -->\n';

  assert.equal(gateBody('---\nid: common.gate\n---\n' + owns + body), body);
  assert.equal(gateBody('---\nid: common.gate\n---\n' + commentary + owns + body), body);
  assert.equal(gateBody(('---\nid: common.gate\n---\n' + owns + body).replaceAll('\n', '\r\n')), body);

  // A comment INSIDE the instruction body is the author's and stays: only what precedes the marker
  // is metadata, so this must not become a licence to strip comments generally.
  const withInner = '<!-- coai-snippet v5 -->\n## Multi-model review gate (ConnectOtherAIs)\n\n<!-- keep me -->\nFirst.\n';
  assert.equal(gateBody('---\nid: common.gate\n---\n' + withInner), withInner);

  // And leading comments that never reach a marker are still a refused file, not an empty body.
  assert.throws(() => gateBody('---\nid: common.gate\n---\n' + owns + 'empty'), /missing canonical/);
});

/** A repository holding copies of this one's gate rules and nothing else: all the generator reads. */
function rulesFixture(t, what) {
  const root = owned.ownedDir(t, what);
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const sourceRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
  fs.cpSync(path.join(sourceRoot, 'shared', 'gate-rules'), path.join(root, 'shared', 'gate-rules'), { recursive: true });
  return root;
}

test('every half is generated from its own rule file, and an interrupted build is recovered', async t => {
  const root = rulesFixture(t, 'coai-gate-build');
  const output = path.join(root, OUTPUT);
  const consultantOutput = path.join(root, CONSULTANT_OUTPUT);
  const featureOutput = path.join(root, FEATURE_OUTPUT);
  const questionOutput = path.join(root, QUESTION_OUTPUT);
  const body = prepareGate(root);
  assert.equal(await exported(featureOutput, 'FEATURE_RULE'),
    featureBody(fs.readFileSync(path.join(root, FEATURE_SOURCE), 'utf8')),
    'the generated feature module exports the block');
  assert.equal(await exported(questionOutput, 'QUESTION_RULE'),
    questionBody(fs.readFileSync(path.join(root, QUESTION_SOURCE), 'utf8')),
    'the generated question module exports the block');
  // EXECUTED, not string-matched: generated code that is only searched for a substring can be
  // syntactically broken and still pass. Both files are ES modules whose TypeScript is also valid
  // JavaScript, so importing a copy runs exactly what the build emitted.
  assert.equal(await exported(consultantOutput, 'CONSULTANT_RULE'),
    consultantBody(fs.readFileSync(path.join(root, CONSULTANT_SOURCE), 'utf8')),
    'the generated consultant module exports the block');
  assert.equal(await exported(output, 'GATE_RULE'), body, 'the generated gate module exports the canonical body');
  fs.writeFileSync(output + '.tmp', 'interrupted generation');
  assert.equal(prepareGate(root), body, 'the next build recovers after interruption');
  assert.equal(fs.existsSync(output + '.tmp'), false);
});

/**
 * The value a generated module actually exports, by running it.
 *
 * <p>Copied to a `.mjs` beside it first: the emitted file is `.ts` by name, and Node will not import
 * that — but its contents are a plain ES module (`export const X = "…";`) with no TypeScript syntax
 * in them, which is the property this copy relies on and the reason it is worth asserting.</p>
 */
async function exported(file, name) {
  const asModule = file.replace(/\.ts$/, `.${Date.now()}.mjs`);
  fs.copyFileSync(file, asModule);
  try {
    return (await import(pathToFileURL(asModule).href))[name];
  } finally {
    fs.rmSync(asModule, { force: true });
  }
}

test('a missing rule file fails preparation and invalidates previous generated policy', t => {
  const root = rulesFixture(t, 'coai-prepare-gate');
  const output = path.join(root, OUTPUT);
  fs.mkdirSync(path.dirname(output), { recursive: true });
  fs.writeFileSync(output, 'previous generated policy');
  fs.rmSync(path.join(root, SOURCE));
  assert.throws(() => prepareGate(root), /coai-review-gate\.md/);
  assert.equal(fs.existsSync(output), false);
});

test('a missing half other than the gate says which half it is', t => {
  const root = rulesFixture(t, 'coai-prepare-half');
  fs.rmSync(path.join(root, QUESTION_SOURCE));
  assert.throws(() => prepareGate(root), /coai-question-consultant\.md is missing. It is the question half/);
});
