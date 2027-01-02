import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import {
  DEFAULT_CONVENTIONS_SOURCE, applySnippetEdits, conventionsFill, snippetEdits, snippetStatus, snippetStatusOf,
  type SnippetFile,
} from '../claudeSnippet';

/**
 * When a repository carries an old coai snippet — the six-half paste every adopter has today, or a v21-style block with a
 * lower number — the panel could call it `current` or `ahead` (and tell the person to KEEP stale text), and the in-place
 * update could edit bytes outside coai's block. Either way agents keep obeying stale instructions, or a person's
 * AGENTS.md is damaged. These cases check the status kinds and that an update changes exactly the marked span (plan
 * test 3).
 *
 * <p>The six-half paste is the released artefact v20 exactly as extension 2.7.0 put it on the clipboard, recorded in
 * `fixtures/snippet-v20-six-halves.md` from the release's own rule files. The fresh block is read from the shipped
 * template (`shared/gate-rules/coai-review-gate.md`), not from the code under test.</p>
 */

const FIXTURES = join(process.cwd(), 'src', 'test', 'fixtures');
const SIX_HALVES = readFileSync(join(FIXTURES, 'snippet-v20-six-halves.md'), 'utf8');

/** The shipped template with the default source filled in, frontmatter dropped, closing marker last. */
const TEMPLATE = readFileSync(join(process.cwd(), '..', 'shared', 'gate-rules', 'coai-review-gate.md'), 'utf8').replaceAll('\r\n', '\n');
const FRESH = TEMPLATE.slice(TEMPLATE.indexOf('<!-- coai-snippet v')).split('{{source}}').join(DEFAULT_CONVENTIONS_SOURCE).trimEnd();

/** A two-marker block one version behind, with words that differ from the fresh ones. */
const STALE_BLOCK = FRESH.replace('<!-- coai-snippet v23 -->', '<!-- coai-snippet v21 -->').replace('then tests, ', 'then the old words, ');

const BEFORE = '# Project instructions\n\nRead RULES.md first.\r\n\n';
const AFTER = '\n\n## Our own section\n\nKeep this exactly — trailing spaces too.  \n';

const fill = conventionsFill(DEFAULT_CONVENTIONS_SOURCE);

for (const [name, pasted, kind] of [
  ['the released six-half paste (v20) is older, never ahead', SIX_HALVES, 'older'],
  ['the v23 block is current', `${BEFORE}${FRESH}${AFTER}`, 'current'],
  ['v23 beside a marker this build has never heard of is ahead', `${FRESH}\n<!-- coai-later v1 -->\n`, 'ahead'],
] as const) {
  test(name, () => {
    assert.equal(snippetStatus(pasted, fill).kind, kind);
  });
}

test('the update replaces exactly the marked span of a lower-numbered block', () => {
  const files: SnippetFile[] = [{ name: 'AGENTS.md', text: `${BEFORE}${STALE_BLOCK}${AFTER}` }];

  const edits = snippetEdits(files, fill, DEFAULT_CONVENTIONS_SOURCE);
  const updated = applySnippetEdits(files[0].text, edits);

  assert.equal(edits.length, 1);
  assert.equal(updated, `${BEFORE}${FRESH}${AFTER}`);
  assert.equal(snippetStatusOf([{ name: 'AGENTS.md', text: updated }], fill).kind, 'current');
});

test('a current AGENTS.md does not hide an older GEMINI.md, and the update reaches it', () => {
  const files: SnippetFile[] = [
    { name: 'CLAUDE.md', text: '@AGENTS.md\n' },
    { name: 'AGENTS.md', text: `${BEFORE}${FRESH}${AFTER}` },
    { name: 'GEMINI.md', text: `${STALE_BLOCK}${AFTER}` },
  ];

  const status = snippetStatusOf(files, fill);
  const edits = snippetEdits(files, fill, DEFAULT_CONVENTIONS_SOURCE);

  assert.equal(status.kind, 'older');
  assert.deepEqual(status.kind === 'older' ? status.behind : [], ['GEMINI.md']);
  assert.deepEqual(edits.map((edit) => edit.name), ['GEMINI.md']);
  assert.equal(applySnippetEdits(files[2].text, edits), `${FRESH}${AFTER}`);
});
