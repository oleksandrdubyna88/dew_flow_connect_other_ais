import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { mkdtempSync, readdirSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { after, test } from 'node:test';
import type { GateRow } from '../gatesList';
import { ManualWorld } from './manualPanelWorld';

/**
 * The page of the manual tests (issue #1264), run with its host and its drafts. A miss here costs the person a day of checking: answers that are gone when the panel is closed, answers that were not sent and look
 * sent, or a round that somebody replaced and that still seems to take them.
 */

const PNG = 'data:image/png;base64,iVBORw0KGgoBAgM=';
const ID = 'abc-m1.manual-1';
const folders: string[] = [];
const folder = (): string => { const made = mkdtempSync(join(tmpdir(), 'coai-manual-')); folders.push(made); return made; };
after(() => { folders.forEach((one) => { rmSync(one, { recursive: true, force: true }); }); });

const row = (over: Partial<GateRow> = {}): GateRow => ({
  fileId: ID, gate: 'manual', repo: '/work/wt-watering', repoName: 'garden', branch: 'feat/watering', title: 'Watering', created: '2026-12-31T10:00:00Z', state: 'waiting', path: '/data/round-1', sha256: 'a'.repeat(64),
  pageScriptHash: '', frameScriptHash: '', cards: [], recommended: '', manual: { record: 'abc-m1', kind: 'before', round: 1, tests: 2 }, ...over,
});
const check = (id: string, title: string): object => ({ check: { id, title, when: 'before', affects: 'a', where: 'w', steps: ['one'], expect: 'e', failure: 'f', whyHuman: { kind: 'looks', text: 'h' } } });

/** A round as `coai-mcp` prints it, and a server that records the answers of it once. */
class Server {
  state = 'waiting';
  answers: object[] | undefined;
  replacedBy: string | undefined;
  /** What Send ends with. */
  exit = 0;

  constructor(private readonly tests: object[] = [check('button', 'The button'), check('sound', 'The sound')]) {}

  readonly run = (args: readonly string[], input: string | undefined): { code: number; output: string } => {
    if (args[0] === '--manual-tests-image') {
      return { code: 0, output: JSON.stringify({ type: 'image/png', base64: 'iVBORw0KGgoBAgM=' }) };
    }
    if (args[0] === '--manual-tests-answer') {
      if (this.exit === 0) {
        this.state = 'answered';
        this.answers = (JSON.parse(input!) as { answers: { images: { n: number; text: string }[] }[] }).answers.map((one) => ({ ...one, images: one.images.map(({ n, text }) => ({ n, text })) }));
      }
      return { code: this.exit, output: this.exit === 65 ? '{"sentence":"Nothing was recorded: no."}' : '' };
    }
    const second = args[2] !== ID;
    return { code: 0, output: JSON.stringify({
      file: { fileId: args[2], kind: 'before', round: second ? 2 : 1, language: 'en', repo: '/work/wt-watering', branch: 'feat/watering', title: 'Watering <b>', problem: 'p <script>alert(1)</script>', issue: 'https://example.org/a/b/issues/12',
        build: { where: 'here', verify: 'v', prepare: 'open "it"' }, commit: 'c0ffee000', tests: this.tests, done: [], later: [] },
      sha256: 'a'.repeat(64), state: second ? 'waiting' : this.state, repoName: 'garden', rounds: [{ fileId: ID, round: 1, kind: 'before' }, ...(this.replacedBy === undefined ? [] : [{ fileId: this.replacedBy, round: 2, kind: 'before' }])],
      ...(second ? {} : { answers: this.answers, sent: this.answers && '2026-12-31T12:00:00Z', replacedBy: this.replacedBy }),
    }) };
  };
}

test('what is answered stays when the panel is closed, goes once and whole, and then the round only shows it', async () => {
  const server = new Server();
  const kept = folder();
  const world = new ManualWorld(kept, server.run);
  await world.open(row());
  assert.match(world.one('#place').textContent, /^garden · branch feat\/watering · issue #12$/, 'the repository, not the folder of its worktree');
  assert.equal(world.doc.querySelectorAll('.inside script, .inside b').length, 0, 'the agent\'s text is text');
  assert.equal(world.step.getAttribute('data-step'), '0', 'first the build');

  await world.to(1);
  await world.answers('passed');
  assert.equal(world.one('#send').disabled, true, 'one test is open');
  await world.to(2);
  await world.answers('skipped');
  await world.paste({ size: 9, data: PNG });
  const field = world.step.querySelectorAll('.picture textarea')[0]!;
  field.value = 'here';
  world.doc.dispatch('input', field);
  await world.sends();
  assert.equal(world.one('#said').textContent, 'This answer needs words.', 'the reason goes into the issue, and no picture does');
  await world.answers('skipped', 'no time');
  world.close();

  const again = new ManualWorld(kept, server.run);
  await again.open(row());
  await again.to(2);
  assert.equal(again.step.querySelector('textarea')!.value, 'no time');
  assert.equal(again.step.querySelector('.picture img')!.getAttribute('src'), PNG);
  assert.equal(again.one('#send').disabled, false);
  await again.sends();

  const sent = again.asked.filter((one) => one.args[0] === '--manual-tests-answer');
  assert.equal(sent.length, 1);
  assert.deepEqual(sent[0]!.args.slice(1), ['--file', ID, '--sha256', 'a'.repeat(64), '--in', '-']);
  assert.deepEqual(JSON.parse(sent[0]!.input!), { answers: [
    { id: 'button', answer: 'passed', words: '', images: [] },
    { id: 'sound', answer: 'skipped', words: 'no time', images: [{ n: 1, type: 'image/png', base64: 'iVBORw0KGgoBAgM=', text: 'here' }] },
  ] });
  assert.equal(again.doc.getElementById('send'), null);
  assert.match(again.one('#state').textContent, /^✓ Sent by you/);
  await again.to(2);
  assert.equal(again.step.querySelector('.picture img')!.getAttribute('src'), PNG, 'the picture comes back from the server that keeps it');
  assert.equal(again.step.querySelector('[data-answer="passed"]')!.disabled, true);
  assert.deepEqual(readdirSync(kept), [], 'the draft is gone');
});

test('a failed test can go at once, but not without words; an answer that was not recorded stays on the page', async () => {
  const server = new Server();
  const world = new ManualWorld(folder(), server.run);
  await world.open(row());
  await world.to(1);
  await world.answers('failed');
  await world.to(2);
  assert.equal(world.one('#send').disabled, false, 'the other test is asked again');
  await world.sends();
  assert.equal(world.one('#said').textContent, 'This answer needs words.');
  assert.equal(world.step.getAttribute('data-step'), '1', 'the page goes to the test that needs them');
  assert.equal(world.asked.some((one) => one.args[0] === '--manual-tests-answer'), false);

  await world.answers('failed', 'it is cut off');
  for (const [exit, said] of [[65, 'Nothing was recorded: no.'], [64, 'Update coai-mcp on this side to send the answers. Nothing was sent.'], [-1, 'There was no answer, so it is not known whether your answers were recorded. Send again: they are not recorded twice.']] as const) {
    server.exit = exit;
    await world.sends();
    assert.equal(world.one('#said').textContent, said);
    assert.equal(world.step.querySelector('textarea')!.value, 'it is cut off');
    assert.equal(world.one('#send').disabled, false);
  }
  server.exit = 0;
  await world.sends();
  assert.deepEqual((JSON.parse(world.asked.filter((one) => one.args[0] === '--manual-tests-answer').at(-1)!.input!) as { answers: object[] }).answers[1], { id: 'sound', answer: 'open', words: '', images: [] });
});

test('a round that was replaced keeps what was written, takes nothing more and leads to the newer one; what an earlier round said stands in the new one', async () => {
  const earlier = { ...check('button', 'The button'), changed: 'wider', earlier: { fileId: 'abc-m1.manual-0', round: 7, answer: 'failed', words: 'cut off', images: [{ n: 4, text: 'the edge' }] } };
  const server = new Server([earlier]);
  const world = new ManualWorld(folder(), server.run);
  await world.open(row());
  await world.to(1);
  assert.match(world.step.querySelector('.was')!.textContent, /You wrote in round 7cut offthe edge/);
  assert.equal(world.step.querySelector('.was img')!.getAttribute('src'), PNG);
  await world.answers('failed', 'still cut off');

  server.state = 'replaced';
  server.replacedBy = 'abc-m1.manual-2';
  await world.listed([row({ state: 'replaced' }), row({ fileId: server.replacedBy, manual: { record: 'abc-m1', kind: 'before', round: 2, tests: 1 } })]);

  assert.equal(world.step.querySelector('.answer textarea')!.value, 'still cut off');
  assert.equal(world.step.querySelector('.answer textarea')!.disabled, true);
  assert.equal(world.doc.getElementById('send'), null);
  world.one('#newer').click();
  await world.settled();
  assert.equal(world.one('#send').disabled, true);
  assert.equal(world.one('.tab[aria-current="true"]').textContent, 'Round 2');
});
