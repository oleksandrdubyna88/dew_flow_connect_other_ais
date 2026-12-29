import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const LIMIT = 256 * 1024;
export const SOURCE = 'shared/gate-rules/coai-review-gate.md';

/**
 * The DOCUMENT gate, which is a second file rather than a section of the first.
 *
 * <p>Each half stays a file of its own, with its own marker, so a paste made before a half existed is recognised as older.</p>
 */
export const DOCUMENT_SOURCE = 'shared/gate-rules/coai-document-gate.md';

/**
 * The CALLER rule — say which model you are when you open the gate.
 *
 * <p>A third file for the same reason as the second: each half carries its own marker.</p>
 */
export const CALLER_SOURCE = 'shared/gate-rules/coai-caller-model.md';
export const OUTPUT = 'src_vs_code/src/generated/gateRule.ts';

/**
 * The consultant half — a rule file like the other three, held to its marker the way they are.
 *
 * <p>It keeps an output of its own, `generated/consultantRule.ts`, rather than a fourth export in
 * `gateRule.ts`: that is the module `claudeSnippet.ts` already imports, and nothing is gained by moving
 * a constant whose readers do not care where it was generated.</p>
 */
export const CONSULTANT_SOURCE = 'shared/gate-rules/coai-consultant.md';
export const CONSULTANT_OUTPUT = 'src_vs_code/src/generated/consultantRule.ts';

/**
 * The FEATURE half, held to its marker and heading the way the other halves are.
 *
 * <p>Generated rather than written as a TypeScript literal for the reason that cost this repository
 * three broken builds: a backtick inside a template literal ends it, and this text is full of code
 * spans. Prose stays prose; the generator turns it into a JSON string.</p>
 */
export const FEATURE_SOURCE = 'shared/gate-rules/coai-feature-gate.md';
export const FEATURE_OUTPUT = 'src_vs_code/src/generated/featureRule.ts';

/** The feature half's marker and heading, so a truncated or foreign file fails the build. */
const FEATURE_MARKER = /^<!-- coai-feature v\d+ -->\n## Reviewing the whole FEATURE before release/;

/** The feature rule: frontmatter and leading `owns:` lines stripped, held to its marker and heading. */
export function featureBody(source) {
  return ruleBody(source, FEATURE_SOURCE, FEATURE_MARKER);
}

/**
 * The QUESTION half — ask the consultants before the person. A sixth rule file for the reason there is a fourth and a
 * fifth: each half carries its own marker, so a paste made before it existed is recognised as older.
 */
export const QUESTION_SOURCE = 'shared/gate-rules/coai-question-consultant.md';
export const QUESTION_OUTPUT = 'src_vs_code/src/generated/questionRule.ts';

/** The question half's marker and heading. */
const QUESTION_MARKER = /^<!-- coai-question v\d+ -->\n## Before you ask the person, ask the consultants/;

/** The question rule, stripped and held the same way. */
export function questionBody(source) {
  return ruleBody(source, QUESTION_SOURCE, QUESTION_MARKER);
}

/** The marker this file is recognised by, so a truncated or wrong file fails the build. */
const CONSULTANT_MARKER = /^<!-- coai-consultant v\d+ -->\n## When you are stuck, ask another vendor/;

/** Strip delivery metadata only; separators in the instruction body remain verbatim. */
export function gateBody(source) {
  return ruleBody(source, SOURCE, /^<!-- coai-snippet v\d+ -->\n## Multi-model review gate \(ConnectOtherAIs\)/);
}

/** The same treatment for the document rule, held to its own marker. */
export function documentBody(source) {
  return ruleBody(source, DOCUMENT_SOURCE, /^<!-- coai-document v\d+ -->\n## Reviewing a DOCUMENT/);
}

/** And for the caller rule. */
export function callerBody(source) {
  return ruleBody(source, CALLER_SOURCE, /^<!-- coai-caller v\d+ -->\n## Say which model you are/);
}

function ruleBody(source, name, marker) {
  const text = source.replaceAll('\r\n', '\n');
  if (!text.startsWith('---\n')) { throw new Error(`${name}: leading metadata is required`); }
  const end = text.indexOf('\n---\n', 4);
  if (end < 0) { throw new Error(`${name}: unterminated leading metadata`); }
  const body = withoutLeadingComments(text.slice(end + 5), marker);
  if (!marker.test(body)) { throw new Error(`${name}: missing canonical marker`); }
  return body;
}

/**
 * Delivery metadata written as HTML comments, dropped the way the frontmatter is.
 *
 * <p>The rule files carry `owns:` lines between the frontmatter and the snippet marker: delivery metadata a person pasting
 * this into their CLAUDE.md wants none of.</p>
 *
 * <p>Only what comes BEFORE the marker is taken, and the marker itself is never eaten — it is an
 * HTML comment too. A comment inside the instruction body is the rule author's, means something to
 * the reader, and stays verbatim; this is the same line the file already draws for a `---` that
 * appears legitimately in the prose.</p>
 */
function withoutLeadingComments(body, marker) {
  let rest = body;
  while (rest.startsWith('<!--') && !marker.test(rest)) {
    const closed = rest.indexOf('-->');
    if (closed < 0) { break; }
    const next = rest.slice(closed + 3).replace(/^[ \t]*\n/, '');
    if (next.length === rest.length) { break; }
    rest = next;
  }

  return rest;
}

/** And for the consultant rule: frontmatter and `owns:` lines stripped, held to its marker and heading. */
export function consultantBody(source) {
  return ruleBody(source, CONSULTANT_SOURCE, CONSULTANT_MARKER);
}

function removeOutput(file) {
  try { fs.unlinkSync(file); } catch (error) { if (error.code !== 'ENOENT') { throw error; } }
}

function boundedSource(file) {
  // Named in the error, because there are two sources now and "exceeds 256 KiB" about an unnamed
  // one is a message somebody has to grep the script to act on.
  const descriptor = fs.openSync(file, 'r');
  try {
    const buffer = Buffer.alloc(LIMIT + 1);
    let length = 0;
    for (;;) {
      const read = fs.readSync(descriptor, buffer, length, buffer.length - length, null);
      length += read;
      if (length > LIMIT) { throw new Error(`${file}: exceeds 256 KiB`); }
      if (!read) { return buffer.subarray(0, length).toString('utf8'); }
    }
  } finally { fs.closeSync(descriptor); }
}

/** Every build invalidates its previous output before reading the canonical source. */
export function prepareGate(repo) {
  const output = path.join(repo, OUTPUT);
  const temporary = output + '.tmp';
  removeOutput(output);
  removeOutput(temporary);
  const body = gateBody(boundedSource(path.join(repo, SOURCE)));
  const documents = documentBody(boundedSource(path.join(repo, DOCUMENT_SOURCE)));
  const caller = callerBody(boundedSource(path.join(repo, CALLER_SOURCE)));
  fs.mkdirSync(path.dirname(output), { recursive: true });
  try {
    fs.writeFileSync(temporary, '// Generated from shared/gate-rules; do not edit.\n'
      + 'export const GATE_RULE = ' + JSON.stringify(body) + ';\n'
      + 'export const DOCUMENT_RULE = ' + JSON.stringify(documents) + ';\n'
      + 'export const CALLER_RULE = ' + JSON.stringify(caller) + ';\n', { flag: 'wx' });
    fs.renameSync(temporary, output);
  } finally { removeOutput(temporary); }

  // The consultant, feature and question halves, each into an output of its own.
  prepareHalf(repo, { source: CONSULTANT_SOURCE, output: CONSULTANT_OUTPUT, constant: 'CONSULTANT_RULE',
    half: 'the consultant half', body: consultantBody });
  prepareHalf(repo, { source: FEATURE_SOURCE, output: FEATURE_OUTPUT, constant: 'FEATURE_RULE',
    half: 'the feature half', body: featureBody });
  prepareHalf(repo, { source: QUESTION_SOURCE, output: QUESTION_OUTPUT, constant: 'QUESTION_RULE',
    half: 'the question half', body: questionBody });

  return body;
}

/**
 * One half from its rule file into its own generated module — invalidate, verify, then write, so a
 * build never compiles against a constant the previous one left behind.
 */
function prepareHalf(repo, { source, output, constant, half, body }) {
  const file = path.join(repo, output);
  const temporary = file + '.tmp';
  removeOutput(file);
  removeOutput(temporary);
  const sourceFile = path.join(repo, source);
  if (!fs.existsSync(sourceFile)) {
    // Named, because a bare ENOENT would not say which half.
    throw new Error(`${source} is missing. It is ${half} of the pasted snippet.`);
  }
  const text = body(boundedSource(sourceFile));
  try {
    fs.writeFileSync(temporary, '// Generated from shared/gate-rules; do not edit.\n'
      + `export const ${constant} = ` + JSON.stringify(text) + ';\n', { flag: 'wx' });
    fs.renameSync(temporary, file);
  } finally { removeOutput(temporary); }
}

const here = fileURLToPath(import.meta.url);
if (process.argv[1] && path.resolve(process.argv[1]) === here) {
  try {
    prepareGate(path.resolve(path.dirname(here), '../..'));
  } catch (error) {
    console.error(`prepare-gate: ${error.message}`);
    process.exitCode = 1;
  }
}
