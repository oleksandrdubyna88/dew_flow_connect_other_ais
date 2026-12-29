import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import {
  Asked,
  oneAnswerFrom,
  promptsFrom,
  projectDirName,
  sessionFileIn,
  sessionFileOf,
} from '../claudeSessions';
import { ownedTemp } from './ownedTemp';

/**
 * What the PERSON wrote, read back off the session file.
 *
 * <p>A chat window four hours old has lost the thing it is about — the question scrolled away and
 * the operator ends up asking Claude what it is working on. The words never went anywhere: Claude
 * Code writes every one of them to its own session file. These tests fix the two halves of getting
 * them back — which rows count as a person speaking, and which session belongs to this tab.</p>
 */

/** The two halves, composed exactly as the host composes them: find the file, then read it. */
const promptsInSession = async (
  home: string,
  cwd: string,
  caseBlind: boolean,
  looking: string,
): Promise<Asked> => {
  const found = await sessionFileIn(home, cwd, caseBlind, looking);

  return found.kind === 'one' ? await promptsFrom(found.file) : found;
};

const said = (text: string, extra: Record<string, unknown> = {}): string => JSON.stringify({
  type: 'user',
  origin: { kind: 'human' },
  message: { content: [{ type: 'text', text }] },
  ...extra,
});

const titled = (name: string): string => JSON.stringify({ type: 'ai-title', aiTitle: name, sessionId: 's' });

test('a tab whose title names no session reads nothing, rather than the newest', async () => {
  // The same rule the waiting question follows: delivering the wrong conversation silently is worse
  // than saying there is nothing here.
  const home = ownedTemp('coai-asked');
  try {
    const dir = join(home, '.claude', 'projects', 'D--work-app');
    mkdirSync(dir, { recursive: true });
    writeFileSync(join(dir, 'one.jsonl'), `${titled('One conversation')}\n${said('not for you')}\n`, 'utf8');

    const missed = await promptsInSession(home, 'D:\\work\\app', true, 'Something else');
    assert.strictEqual(missed.kind, 'none');
    assert.match(
      missed.kind === 'none' ? missed.refusal : '',
      /Something else/,
      'the refusal does not name the title it looked for',
    );

    // And a tab with no name at all — a chat opened from a file — never even looks.
    const unnamed = await promptsInSession(home, 'D:\\work\\app', true, '');
    assert.strictEqual(unnamed.kind, 'none');
    assert.match(unnamed.kind === 'none' ? unnamed.refusal : '', /not named after/);
  } finally {
    rmSync(home, { recursive: true, force: true });
  }
});

test('two sessions sharing a title are REFUSED, never picked between', async () => {
  // It picked the first the directory listed until the plan round said so, from two vendors at once.
  // The whole reason the title join exists is that handing over somebody else's conversation
  // silently is the worst thing this can do — and choosing between namesakes is that, with steps.
  const home = ownedTemp('coai-asked');
  try {
    const dir = join(home, '.claude', 'projects', 'D--work-app');
    mkdirSync(dir, { recursive: true });
    writeFileSync(join(dir, 'one.jsonl'), `${titled('Same name')}\n${said('the first')}\n`, 'utf8');
    writeFileSync(join(dir, 'two.jsonl'), `${titled('Same name')}\n${said('the second')}\n`, 'utf8');

    const answer = await promptsInSession(home, 'D:\\work\\app', true, 'Same name');

    assert.strictEqual(answer.kind, 'several', 'a namesake session was shown as though it were this one');
    assert.match(answer.kind === 'several' ? answer.refusal : '', /2 sessions/, 'the refusal does not say how many');
  } finally {
    rmSync(home, { recursive: true, force: true });
  }
});

test('one folder of several answers; two of them is a refusal, never a pick', () => {
  // FIRST-MATCH-WINS was the bug: a workspace with two roots, each holding a session called Build,
  // showed whichever root VS Code listed first. Five reviewers across two vendors, one round.
  const found = (said: string): Asked => ({ kind: 'said', said: [said] });
  const nothing: Asked = { kind: 'none', refusal: 'nothing in this one' };

  assert.deepStrictEqual(oneAnswerFrom([nothing, found('mine'), nothing]), found('mine'));

  const both = oneAnswerFrom([found('one root'), found('the other root')]);
  assert.strictEqual(both.kind, 'several', 'a tab was handed one of two folders at random');
  assert.match(both.kind === 'several' ? both.refusal : '', /2 of the folders/);
});

test('an ambiguity in ONE root is an ambiguity, even when another root has a single match', () => {
  // One match here and two namesakes there is three candidates, not one — and answering with the
  // single match picks between three while looking as though it picked between none. (codex, the
  // second code round.)
  const found: Asked = { kind: 'said', said: ['from the tidy root'] };
  const ambiguous: Asked = { kind: 'several', refusal: '2 sessions in this folder share the name' };

  assert.deepStrictEqual(oneAnswerFrom([found, ambiguous]), ambiguous);
  assert.deepStrictEqual(oneAnswerFrom([ambiguous, found]), ambiguous);
});

/**
 * A conversation Claude Code names TWICE — and this build could only read one of the names.
 *
 * <p>The operator, with the session open in the editor group beside the refusal: *«сесия точно
 * есть»*. It was. Claude Code writes `{"type":"custom-title","customTitle":"…"}` as well as
 * `ai-title`, and `custom-title` is what a hand-renamed tab wears; the word appeared nowhere in this
 * repository. Measured on their own machine the same evening, over 101 sessions and 1.2 GB: four
 * carry a custom title and no ai-title at all, five carry both and the last of each disagree, and
 * not one of 162 distinct titles is claimed by two sessions.</p>
 *
 * <p>The second half is theirs too — *«я переименовал вручную, оно изменило, а потом через пару
 * минут вернуло старые названия»*. Their file says so: the rename at line 1281 spells `sessionId`
 * before `customTitle` and the rows around it spell it after, so a second writer re-asserts the old
 * title minutes later. A conversation must therefore answer to the name it wears now AND the ones it
 * used to — with the CURRENT name winning, or a session that used to be called something outranks
 * the one called that today. (gemini, the plan round.)</p>
 */

/** A row that carries the working directory a session was written in — what a folder is asked for. */
const saidIn = (cwd: string): string => JSON.stringify({ type: 'user', cwd, message: { content: [] } });

test('a stored id that does not look like one never becomes a path', async () => {
  // A record is a file a person or another program can edit, and this turns a stored string back
  // into a path. `..\outside.jsonl` joined to the project directory is a file OUTSIDE it, and an
  // access check would confirm it exists quite happily. (codex, the plan round, as a security
  // finding.) The shape is asked before the disk is touched, and containment after.
  const home = ownedTemp('coai-asked');
  try {
    const dir = join(home, '.claude', 'projects', 'D--work-app');
    const elsewhere = join(home, '.claude', 'projects', 'D--somebody-else');
    mkdirSync(dir, { recursive: true });
    mkdirSync(elsewhere, { recursive: true });
    writeFileSync(join(elsewhere, 'outside.jsonl'), `${said('another person’s conversation')}\n`, 'utf8');

    const refused = [
      '../D--somebody-else/outside',
      '..\\D--somebody-else\\outside',
      'D--somebody-else/outside',
      '11111111-2222-3333-4444-555555555555/../../D--somebody-else/outside',
      '',
      'outside',
    ];
    for (const id of refused) {
      const answer = await sessionFileOf(home, 'D:\\work\\app', true, id);

      assert.strictEqual(answer.kind, 'none', `an id of another shape became a path: ${id}`);
      assert.doesNotMatch(
        answer.kind === 'none' ? answer.refusal : '',
        /somebody-else/,
        'the refusal repeated a path outside the project directory back at the caller',
      );
    }
  } finally {
    rmSync(home, { recursive: true, force: true });
  }
});

test('each character the rule touches is pinned on its own, not as one happy path', () => {
  // A table rather than a sentence, because "84 of 84 pairs" is an inspection that happened once and
  // this is the thing that runs. Every character the measurement saw changing gets its own line, and
  // the three the old rule already handled get theirs, so a later edit that fixes one and breaks
  // another cannot pass. (codex, the plan round.)
  const cases: readonly (readonly [string, string])[] = [
    ['a_b', 'a-b'],
    ['a.b', 'a-b'],
    ['a\\b', 'a-b'],
    ['a/b', 'a-b'],
    ['a:b', 'a-b'],
    ['a b', 'a-b'],
    ['a-b', 'a-b'],
    ['abc123', 'abc123'],
    // No collapsing: a drive letter really does become TWO dashes, measured on this machine.
    ['D:\\rsd', 'D--rsd'],
  ];
  for (const [path, expected] of cases) {
    assert.strictEqual(projectDirName(path), expected, `“${path}” is not spelled the way Claude Code spells it`);
  }
});

test('a folder is this project’s because a transcript in it SAYS so, not because it has one', async () => {
  // `D:\rsd\foo_bar` and `D:\rsd\foo-bar` are two checkouts with ONE folder name between them.
  // Taking the first candidate that holds any transcript hands over the other project's
  // conversations — the silent cross-project hand-over this module exists to refuse. (codex, the
  // code round.)
  const home = ownedTemp('coai-asked');
  try {
    const root = join(home, '.claude', 'projects');

    // The preferred spelling for BOTH paths, holding the OTHER checkout's session.
    const shared = join(root, 'D--rsd-foo-bar');
    mkdirSync(shared, { recursive: true });
    writeFileSync(join(shared, 'theirs.jsonl'),
      `${saidIn('D:\\rsd\\foo-bar')}
${titled('Shared name')}
${said('not your conversation')}
`, 'utf8');

    // The older spelling, holding the one actually asked for.
    const mine = join(root, 'D--rsd-foo_bar');
    mkdirSync(mine, { recursive: true });
    writeFileSync(join(mine, 'mine.jsonl'),
      `${saidIn('D:\\rsd\\foo_bar')}
${titled('Shared name')}
${said('your conversation')}
`, 'utf8');

    const found = await sessionFileIn(home, 'D:\\rsd\\foo_bar', true, 'Shared name');
    assert.strictEqual(found.kind, 'one', 'the session of this checkout was not found at all');

    const read = await promptsFrom(found.kind === 'one' ? found.file : '');
    assert.deepStrictEqual(read.kind === 'said' ? read.said : [], ['your conversation'],
      'another checkout’s conversation was handed over, because its folder was listed first');
  } finally {
    rmSync(home, { recursive: true, force: true });
  }
});
