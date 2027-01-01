import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const LIMIT = 256 * 1024;

/**
 * The ONE source of the coai snippet (v23): the text a person pastes into a repository's `AGENTS.md`.
 *
 * <p>Six rule files ("halves") until v21, each with its own marker; the server's instructions and the tool
 * descriptions now say what most of them said, so what is left is one short block. The other five files are
 * gone, and a paste that still carries their markers reads as older (`claudeSnippet.ts`).</p>
 */
export const SOURCE = 'shared/gate-rules/coai-review-gate.md';
export const OUTPUT = 'src_vs_code/src/generated/gateRule.ts';

/**
 * Outputs of the retired halves. Removed by every build, so a checkout that built before v21 does not keep compiling
 * a constant nothing reads.
 */
const RETIRED_OUTPUTS = [
  'src_vs_code/src/generated/consultantRule.ts',
  'src_vs_code/src/generated/featureRule.ts',
  'src_vs_code/src/generated/questionRule.ts',
];

/** The marker and heading the source must open with, so a truncated or foreign file fails the build. */
const MARKER = /^<!-- coai-snippet v\d+ -->\n## Multi-model review gate \(ConnectOtherAIs\)/;

/** The closing marker the in-place update replaces up to. */
export const END_MARKER = '<!-- /coai-snippet -->';

/**
 * The two phrases the copy command fills in (`claudeSnippet.ts`, `renderSnippet`). Checked here, so a reworded
 * template fails the build instead of putting `{{source}}` on somebody's clipboard.
 */
export const FILL_PHRASES = ["coai's local copy of {{source}}; works offline)", 'Without coai, read {{source}}.'];

/** The template: frontmatter and leading delivery comments stripped, held to its marker, its fill-ins and its end. */
export function gateBody(source) {
  const body = ruleBody(source, SOURCE, MARKER);
  for (const phrase of FILL_PHRASES) {
    if (body.split(phrase).length !== 2) { throw new Error(`${SOURCE}: must contain "${phrase}" exactly once`); }
  }
  if (body.split('{{source}}').length !== FILL_PHRASES.length + 1) {
    throw new Error(`${SOURCE}: {{source}} may appear only in the fill-in phrases`);
  }
  if (!body.trimEnd().endsWith(END_MARKER)) { throw new Error(`${SOURCE}: must end with ${END_MARKER}`); }

  return body;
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
 * Delivery metadata written as HTML comments before the marker, dropped the way the frontmatter is. The marker itself
 * is never eaten — it is an HTML comment too — and a comment inside the body stays verbatim.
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

function removeOutput(file) {
  try { fs.unlinkSync(file); } catch (error) { if (error.code !== 'ENOENT') { throw error; } }
}

function boundedSource(file) {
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
  for (const retired of RETIRED_OUTPUTS) {
    removeOutput(path.join(repo, retired));
  }
  const body = gateBody(boundedSource(path.join(repo, SOURCE)));
  fs.mkdirSync(path.dirname(output), { recursive: true });
  try {
    fs.writeFileSync(temporary, '// Generated from shared/gate-rules; do not edit.\n'
      + 'export const GATE_RULE = ' + JSON.stringify(body) + ';\n', { flag: 'wx' });
    fs.renameSync(temporary, output);
  } finally { removeOutput(temporary); }

  return body;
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
