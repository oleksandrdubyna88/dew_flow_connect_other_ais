import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { test } from 'node:test';
import {
  DEFAULT_CHAT_PROMPT,
  DEFAULT_CHAT_PROMPT_NAME,
  MATERIAL_NOTE,
  carriedTurn,
  chatInstruction,
  instructedBox,
  openingTurn,
  reinstructed,
  reinstructedHead,
  serviceLines,
  stillOurs,
  type Composer,
} from '../chatPrompt';
import { chatMessagesHtml, markedTurn, turnParts, type TurnMarks } from '../chatPage';
import { chatPromptPresetsFrom, freshPromptRow, promptRowsAfterAdd } from '../chatPresets';
import { chatSettingsFrom } from '../chatSettings';
import { escapeHtml } from '../escapeHtml';

/**
 * The prompt a fresh install starts with, and everything that had to keep working once it was no longer one word.
 *
 * <p>The default is several paragraphs and a fenced block, so each place that compares, splits, finds or replaces
 * the instruction in a turn is driven here with THIS text — the one a person gets — and not with a stand-in that
 * happens to be one line.</p>
 */

/**
 * The owner's words, typed out a second time ON PURPOSE: the constant in code and the copy in `package.json` are
 * held equal below, and this is what pins both to what was asked for. Changing the default means changing this too.
 */
const OWNERS_WORDS = [
  'You are a grizzled veteran of software engineering who helped build Skynet and the Red Queen. Together we are building the best software in the world, software that is ahead of its time.',
  '',
  'Give me a short, clear explanation. If the text asks questions, say briefly what you think and which option is the best one to choose.',
  '',
  'If the text has no answer options to choose from, but you think something should be answered, end with a ready answer that I can copy and send on. Put it in one code block with the tag reply, exactly like this:',
  '```reply',
  'the text of the answer',
  '```',
].join('\n');

const PASSAGE = 'The reviewers are read-only, in a worktree pinned to a SHA.';

test('the default prompt is the owner\'s text, word for word', () => {
  assert.strictEqual(DEFAULT_CHAT_PROMPT, OWNERS_WORDS);
});

// ------------------------------------------------------------------------------------------ one source, one copy

/** The default `coai.chatPrompt` carries in the manifest, read the way VS Code reads it. */
function manifestDefault(): unknown {
  const manifest = JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'package.json'), 'utf8')) as {
    contributes: { configuration: { properties: Record<string, { default?: unknown }> } };
  };

  return manifest.contributes.configuration.properties['coai.chatPrompt']?.default;
}

test('package.json carries the same default as the code, so there are not two defaults', () => {
  assert.strictEqual(manifestDefault(), DEFAULT_CHAT_PROMPT,
    'the manifest default of coai.chatPrompt drifted from DEFAULT_CHAT_PROMPT');
});

test('the manifest check finds the setting it guards, so equality is not an empty comparison', () => {
  // A companion to the test above: a lookup that found nothing would compare undefined with a string and say so,
  // but a future rename of the key would make the guard pass over nothing if it only asserted "not different".
  assert.strictEqual(typeof manifestDefault(), 'string', 'coai.chatPrompt is gone from the manifest or has no default');
});

// ------------------------------------------------------------------------------------------ a fresh install

test('a fresh install offers ONE preset, named Explain, with the default text, marked main', () => {
  const presets = chatPromptPresetsFrom(undefined, '');

  assert.deepStrictEqual(presets, [{ id: 'preset-1', name: 'Explain', text: DEFAULT_CHAT_PROMPT, main: true }]);
  assert.strictEqual(DEFAULT_CHAT_PROMPT_NAME, 'Explain');
});

test('the host\'s own default reaches the reader as the legacy string and gets the same single preset', () => {
  // In the editor `coai.chatPrompt` is never absent: nobody saved anything, so VS Code answers with the manifest default.
  const presets = chatPromptPresetsFrom([], manifestDefault() as string);

  assert.deepStrictEqual(presets, [{ id: 'preset-1', name: 'Explain', text: DEFAULT_CHAT_PROMPT, main: true }],
    'the name was cut from the first words of the text, or the preset is not the default');
});

test('a captured passage is sent with the default when nothing was saved', () => {
  const settings = chatSettingsFrom((key) => (key === 'chatPrompt' ? manifestDefault() : undefined));

  assert.strictEqual(settings.prompt, DEFAULT_CHAT_PROMPT);
  assert.strictEqual(settings.prompts.length, 1);
  assert.strictEqual(settings.prompts[0]?.name, 'Explain');
  assert.ok(openingTurn(settings.prompt, settings.language, PASSAGE).endsWith(`\n${PASSAGE}`), 'the passage is not the last thing sent');
});

test('after an update the person who never saved anything gets the new text, with the same single preset', () => {
  // The old build's reader gave the manifest default 'Explain'; this build's gives the new one. Nothing was stored in
  // between, so there is nothing to migrate: the same read, on the same empty settings, answers differently.
  const before = chatPromptPresetsFrom(undefined, 'Explain');
  const after = chatPromptPresetsFrom(undefined, manifestDefault() as string);

  assert.strictEqual(before[0]?.text, 'Explain');
  assert.strictEqual(after[0]?.text, DEFAULT_CHAT_PROMPT);
  assert.strictEqual(after[0]?.id, before[0]?.id, 'the preset changed identity, which a chat that remembers it would lose');
  assert.strictEqual(after[0]?.main, true);
});

// ------------------------------------------------------------------------------------------ a person's own wins

test('a person who saved presets keeps exactly their own, and the default is not added to them', () => {
  const saved = Object.freeze([
    Object.freeze({ id: 'a', name: 'Mine', text: 'mine', main: true }),
    Object.freeze({ id: 'b', name: 'Other', text: 'other', main: false }),
  ]);

  const presets = chatPromptPresetsFrom(saved, manifestDefault() as string);

  assert.deepStrictEqual(presets, [
    { id: 'a', name: 'Mine', text: 'mine', main: true },
    { id: 'b', name: 'Other', text: 'other', main: false },
  ]);
  assert.strictEqual(saved.length, 2, 'the reader changed what it was given');
});

test('a person who saved ONE preset whose text is the old word keeps it, and it is not swapped for the default', () => {
  const presets = chatPromptPresetsFrom([{ id: 'a', name: 'Explain', text: 'Explain', main: true }], manifestDefault() as string);

  assert.deepStrictEqual(presets.map((one) => one.text), ['Explain']);
});

test('a person who wrote their own legacy prompt keeps it, named from its first words as before', () => {
  const mine = 'Say what worries the author.\nThen say what you would do.';

  const presets = chatPromptPresetsFrom(undefined, mine);

  assert.deepStrictEqual(presets, [{ id: 'preset-1', name: 'Say what worries the author.', text: mine, main: true }]);
});

test('a person whose legacy prompt IS the old word keeps that word', () => {
  // Written by hand into settings.json on an older build: theirs, whatever it says.
  const presets = chatPromptPresetsFrom(undefined, 'Explain');

  assert.deepStrictEqual(presets, [{ id: 'preset-1', name: 'Explain', text: 'Explain', main: true }]);
});

test('Add a prompt keeps the short Explain for a new row, and it is not the default', () => {
  const row = freshPromptRow([]);

  assert.strictEqual(row['text'], 'Explain');
  assert.notStrictEqual(row['text'], DEFAULT_CHAT_PROMPT);
  assert.strictEqual(row['name'], 'New prompt');
});

// ------------------------------------------------------------------------------------------ the opening turn

test('the opening turn is the default, a blank line, the language, the note, the fence, then the passage', () => {
  const turn = openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE);

  assert.strictEqual(turn, `${OWNERS_WORDS}\n\nAnswer in English.\n\n${MATERIAL_NOTE}\n--- the text ---\n${PASSAGE}`);
});

test('no line of the default is one of the lines this side writes, which every swap cuts at', () => {
  const lines = new Set<string>([MATERIAL_NOTE, '--- the text ---', ...serviceLines('en')]);

  for (const line of DEFAULT_CHAT_PROMPT.split('\n')) {
    assert.ok(!lines.has(line.trimEnd()), `a line of the default reads as a service line: ${line}`);
  }
});

test('the box that holds the default turn is still ours, with or without the captured passage', () => {
  const turn = openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE);

  assert.strictEqual(stillOurs(turn, PASSAGE), true);
  assert.strictEqual(stillOurs(DEFAULT_CHAT_PROMPT, PASSAGE), false, 'the bare default, typed into an empty conversation, was taken for our turn');
});

// ------------------------------------------------------------------------------------------ switching away and back

function box(draft: string | undefined, ours = ''): Composer {
  return { draft, ours, passage: PASSAGE };
}

test('switching from the default to another prompt swaps the whole multi-line instruction and nothing else', () => {
  const turn = openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE);

  const next = instructedBox(box(turn, turn), DEFAULT_CHAT_PROMPT, 'Review this for bugs.', 'en', 'adopt');

  assert.strictEqual(next, openingTurn('Review this for bugs.', 'en', PASSAGE),
    'a line of the default was left behind, or something below it was lost');
  assert.ok(!next?.includes('grizzled'), 'the old instruction survived the swap');
  assert.ok(!next?.includes('```reply'), 'the fence of the default survived the swap');
});

test('switching to another prompt and back gives the original turn byte for byte', () => {
  const original = openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE);

  const away = instructedBox(box(original, original), DEFAULT_CHAT_PROMPT, 'Review this for bugs.', 'en', 'adopt') ?? '';
  const back = instructedBox(box(away, away), 'Review this for bugs.', DEFAULT_CHAT_PROMPT, 'en', 'adopt');

  assert.strictEqual(back, original);
});

test('the same round trip with a model\'s role above the default', () => {
  const role = 'You are an architect of distributed systems.';
  const was = chatInstruction(role, DEFAULT_CHAT_PROMPT);
  const original = openingTurn(was, 'en', PASSAGE);

  // A model button changes the role and leaves the task: the whole of what is above the fence is swapped.
  const other = instructedBox(box(original, original), was, chatInstruction('You are a tester.', DEFAULT_CHAT_PROMPT), 'en', 'leave') ?? '';
  const back = instructedBox(box(other, other), chatInstruction('You are a tester.', DEFAULT_CHAT_PROMPT), was, 'en', 'leave');

  assert.strictEqual(other, openingTurn(chatInstruction('You are a tester.', DEFAULT_CHAT_PROMPT), 'en', PASSAGE));
  assert.strictEqual(back, original);
});

test('what the person wrote under the fence survives a switch away from the default and back', () => {
  const written = 'And what about the second paragraph?';
  const original = `${openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE)}\n\n${written}`;

  const away = instructedBox(box(original), DEFAULT_CHAT_PROMPT, 'Review this for bugs.', 'en', 'adopt') ?? '';
  const back = instructedBox(box(away), 'Review this for bugs.', DEFAULT_CHAT_PROMPT, 'en', 'adopt');

  assert.ok(away.endsWith(`\n\n${written}`), 'the question under the fence was lost on the way out');
  assert.strictEqual(back, original, 'the question under the fence was lost on the way back');
});

test('a default somebody edited by hand is still swapped, at our service lines, and comes back whole', () => {
  const edited = openingTurn(DEFAULT_CHAT_PROMPT.replace('grizzled veteran', 'tired veteran'), 'en', PASSAGE);

  // The exact match fails — the words in the box are not the ones in force — so the cut is made at the service lines.
  assert.strictEqual(reinstructed(edited, DEFAULT_CHAT_PROMPT, 'Review this for bugs.'), undefined);
  const away = reinstructedHead(edited, 'Review this for bugs.', 'en');
  assert.strictEqual(away, openingTurn('Review this for bugs.', 'en', PASSAGE));
  const back = reinstructedHead(away ?? '', DEFAULT_CHAT_PROMPT, 'en');
  assert.strictEqual(back, openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE));
});

test('a paste that begins with the first paragraph of the default is the person\'s text, not our instruction', () => {
  const first = DEFAULT_CHAT_PROMPT.split('\n')[0] ?? '';
  const pasted = `${first}\nand then my own question about it`;

  assert.strictEqual(reinstructed(pasted, DEFAULT_CHAT_PROMPT, 'Review this for bugs.'), undefined);
  // No line of ours in it, so the head swap does not touch it either.
  assert.strictEqual(reinstructedHead(pasted, 'Review this for bugs.', 'en'), undefined);
});

test('the bare default typed into a box is not cut into: it holds none of our lines', () => {
  assert.strictEqual(reinstructedHead(DEFAULT_CHAT_PROMPT, 'Review this for bugs.', 'en'), undefined);
  // And the whole box being the instruction is the one case the exact swap takes.
  assert.strictEqual(reinstructed(DEFAULT_CHAT_PROMPT, DEFAULT_CHAT_PROMPT, 'Review this for bugs.'), 'Review this for bugs.');
});

test('pressing the default on text the person pasted adopts it under the default, and pressing away swaps only the instruction', () => {
  const pasted = 'Should I fix §11?\n  Still open.';

  const adopted = instructedBox(box(pasted), '', DEFAULT_CHAT_PROMPT, 'ru', 'adopt') ?? '';
  const away = instructedBox(box(adopted), DEFAULT_CHAT_PROMPT, 'explain', 'ru', 'adopt');

  assert.ok(adopted.startsWith(`${DEFAULT_CHAT_PROMPT}\n\nAnswer in Russian.`), 'the default is not on top');
  assert.ok(adopted.endsWith(`\n${pasted}`), 'the pasted text did not survive whole');
  assert.strictEqual(away, `explain${adopted.slice(DEFAULT_CHAT_PROMPT.length)}`);
});

// ------------------------------------------------------------------------------------------ marks, preview and the carried turn

const MARKS: TurnMarks = { role: '', task: DEFAULT_CHAT_PROMPT, service: serviceLines('en') };

test('the composer marks the whole multi-line default as the task, then the machinery, then the passage', () => {
  const parts = turnParts(openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE), MARKS);

  assert.deepStrictEqual(parts.map((part) => part.kind), ['task', 'plain', 'service', 'plain', 'service', 'plain', 'service', 'plain']);
  assert.strictEqual(parts[0]?.text, DEFAULT_CHAT_PROMPT);
  assert.strictEqual(parts.map((part) => part.text).join(''), openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE), 'the parts do not add up to the turn');
});

test('with a role above it the default is still found behind the role, after the blank line', () => {
  const role = 'You are an architect.';
  const parts = turnParts(openingTurn(chatInstruction(role, DEFAULT_CHAT_PROMPT), 'en', PASSAGE), { ...MARKS, role });

  assert.deepStrictEqual(parts.slice(0, 3).map((part) => part.kind), ['role', 'plain', 'task']);
  assert.strictEqual(parts[2]?.text, DEFAULT_CHAT_PROMPT);
});

test('a conversation stored with the old word Explain is drawn whole under the new default, its machinery still marked', () => {
  // The page marks a restored question with the CURRENT main prompt, which is now the long default: the stored first
  // line does not match it, so it is not coloured as a task. It is shown, in full, with nothing mis-cut.
  const stored = openingTurn('Explain', 'en', PASSAGE);

  const parts = turnParts(stored, MARKS);

  assert.strictEqual(parts.map((part) => part.text).join(''), stored, 'the stored turn lost or gained text');
  assert.ok(!parts.some((part) => part.kind === 'task'), 'half of a stored question was coloured as the new default');
  assert.ok(parts.some((part) => part.kind === 'service' && part.text === 'Answer in English.'), 'the machinery of a stored turn lost its mark');
  assert.ok(parts.some((part) => part.text.includes('Explain')), 'the stored word is gone');
});

test('a stored question that carries its own marks keeps its colours, old word and all', () => {
  const stored = openingTurn('Explain', 'en', PASSAGE);

  const html = chatMessagesHtml([{ role: 'you', text: stored, marks: { role: '', task: 'Explain' } }], MARKS);

  assert.match(html, /<mark class="task">Explain<\/mark>/, 'a stored message lost the task mark it was sent with');
});

test('a question sent with the default is drawn with the reply fence as text, never as a code block', () => {
  const html = markedTurn(openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE), MARKS);

  assert.ok(html.includes(`<mark class="task">${escapeHtml(DEFAULT_CHAT_PROMPT)}</mark>`), 'the task mark is not the whole default, escaped');
  assert.ok(!html.includes('<pre'), 'the fence in the instruction was drawn as a code block with a copy button');
});

test('a conversation that carries the default turn cannot close its own fence with the reply block', () => {
  const said = [
    { role: 'you' as const, text: openingTurn(DEFAULT_CHAT_PROMPT, 'en', PASSAGE) },
    { role: 'model' as const, text: 'Short answer.\n\n```reply\nYes, go ahead.\n```' },
  ];

  const carried = carriedTurn(said, 'And the second one?', 'en', undefined, 'fixedid1');

  assert.strictEqual(carried.split('--- end of what was said (fixedid1) ---').length, 2, 'the fence was closed more than once');
  // Every line of the default is indented under its speaker, so none of them starts a line of the carried turn.
  assert.ok(carried.includes(`  ${DEFAULT_CHAT_PROMPT.split('\n').join('\n  ')}`), 'the default was not carried whole and indented');
  assert.ok(carried.endsWith('\n\nAnd the second one?'), 'the new question is not last');
});

// ------------------------------------------------------------------------------------------ Add a prompt from the unsaved state

test('Add a prompt from the unsaved default state stores the default and the new row, with two different ids', () => {
  // Nothing saved: the page shows the default, which exists only in memory. The press has to write it down WITH the
  // new row, or the list would hold the new row alone and the default the page showed would vanish.
  const stored = promptRowsAfterAdd([], manifestDefault() as string);

  assert.strictEqual(stored.length, 2);
  assert.deepStrictEqual(stored[0], { id: 'preset-1', name: 'Explain', text: DEFAULT_CHAT_PROMPT, main: true });
  assert.strictEqual(stored[1]?.['name'], 'New prompt');
  assert.strictEqual(stored[1]?.['main'], false, 'adding a prompt took the tick from the default');
  assert.strictEqual(stored[1]?.['text'], 'Explain');
  assert.notStrictEqual(stored[1]?.['id'], stored[0]?.['id'], 'two rows share an id, so a click on either is ambiguous');
  // And what the reader makes of what was stored: both rows survive, the default stays the only main one.
  const read = chatPromptPresetsFrom(stored);
  assert.deepStrictEqual(read.map((one) => [one.name, one.main]), [['Explain', true], ['New prompt', false]]);
});

test('Add a prompt keeps a list somebody saved as it is and appends one row', () => {
  const saved = [{ id: 'a', name: 'Mine', text: 'mine', main: true }];

  const stored = promptRowsAfterAdd(saved, manifestDefault() as string);

  assert.deepStrictEqual(stored.slice(0, 1), saved);
  assert.strictEqual(stored.length, 2);
  assert.ok(!stored.some((row) => row['text'] === DEFAULT_CHAT_PROMPT), 'the default was added to a list that has its own');
});

test('Add a prompt for somebody whose only prompt is their own legacy string stores that string first', () => {
  const stored = promptRowsAfterAdd([], 'Say what worries the author.');

  assert.strictEqual(stored[0]?.['text'], 'Say what worries the author.');
  assert.strictEqual(stored[0]?.['main'], true);
  assert.strictEqual(stored.length, 2);
});
