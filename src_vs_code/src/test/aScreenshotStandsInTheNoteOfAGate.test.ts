import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { chmodSync, mkdirSync, mkdtempSync, readFileSync, symlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import type { GateLanguage } from '../gateLanguage';
import { filled, gateWords } from '../gatePanelWords';
import { dataUrl, type GatePicture, type GateSentPicture, MOST_PICTURE_BYTES, withPicture } from '../gatePictures';
import type { GateChooseResult } from '../gateChoose';
import { gateLogHtml } from '../gateLog';
import { storedPage } from '../gatePageShown';
import { type GateRow, readGates, rowsOf } from '../gatesList';
import { builtPage } from './gateKitWorld';
import { PanelWorld } from './gatePanelWorld';

/**
 * Issue #1255: screenshots in the note of a gate, each with a field for its own words. A miss is a picture that the person pasted and the agent never got, words
 * that stand under the wrong picture, or a choice that went without its pictures and nobody said so.
 */

const PNG = Buffer.concat([Buffer.from('89504e470d0a1a0a', 'hex'), Buffer.from('first')]).toString('base64');
const OTHER = Buffer.concat([Buffer.from('89504e470d0a1a0a', 'hex'), Buffer.from('second')]).toString('base64');
const url = (base64: string): string => dataUrl({ type: 'image/png', base64 });
const clip = (base64: string): { size: number; data: string } => ({ size: 20, data: url(base64) });
const POSIX = { skip: process.platform === 'win32' && 'the coai-mcp of this test is a /bin/sh script' };

function rowIn(folder: string, more: Partial<GateRow> = {}): GateRow {
  const page = join(folder, 'gate.html');
  writeFileSync(page, builtPage('gate-design.html'));

  return {
    fileId: 'abc123.design-1', gate: 'design', repo: '/work/garden', branch: 'feat/beds', title: 'Beds', created: '2026-12-29T10:00:00Z', state: 'waiting', path: page, sha256: 'a'.repeat(64),
    pageScriptHash: 'sha256-x', frameScriptHash: 'sha256-y', recommended: 'v1', takesPictures: true,
    cards: [{ id: 'v1', name: 'One', summary: 's', good: [], bad: [], effort: 'S', risk: 'Low' }], ...more,
  };
}
const folder = (): string => mkdtempSync(join(tmpdir(), 'coai-gate-pictures-'));

/** A `coai-mcp` that says what it was asked and what came on stdin. */
function server(body: string): { readonly exe: string; readonly args: () => string; readonly folder: () => string; readonly input: () => unknown; readonly becomes: (body: string) => void } {
  const home = folder();
  const exe = join(home, 'coai-mcp');
  const becomes = (script: string): void => { writeFileSync(exe, `#!/bin/sh\necho "$*" > '${home}/args'\n${script.replaceAll('STDIN', `'${home}/stdin'`)}\n`); chmodSync(exe, 0o755); };
  becomes(body);

  return { exe, becomes, folder: () => readFileSync(join(home, 'stdin.ls'), 'utf8').trim(), args: () => readFileSync(join(home, 'args'), 'utf8').trim(), input: () => JSON.parse(readFileSync(join(home, 'stdin'), 'utf8')) as unknown };
}
const RECORDS = `cat > STDIN; printf %s '{"sentence":"Recorded: One (v1)."}'`;

test('each pasted picture has its own words; taken away they go up into the note; a new page keeps all of it; and all of it is sent at once', POSIX, async () => {
  const mcp = server('exit 64');
  let language: GateLanguage = 'en';
  const world = new PanelWorld(rowIn(folder()), { executable: () => mcp.exe, language: () => language });
  await world.open();
  world.pick('v1');
  assert.equal(world.id('note-row').hidden, true);

  assert.equal(await world.paste([clip(PNG)]), true);
  assert.equal(world.id('note-row').hidden, false, 'the note opens with its first picture');
  assert.equal(world.doc.activeElement, world.words(0), 'the person writes about it at once');
  await world.paste([clip(OTHER), clip(PNG)]);
  ['the frame', 'this button', 'the list'].forEach((text, card) => { world.type(world.words(card), text); });
  world.type(world.id('note'), 'In general yes.');
  world.cards[0]!.querySelector('.remove')!.click();
  assert.equal(world.id('note').value, 'In general yes.\nthe frame');
  await world.settled();

  // Opened again in another language: the page is another one, and nothing that was added is lost.
  const before = world.written;
  language = 'de';
  await world.open();
  assert.equal(world.written, before + 1);
  assert.deepEqual(world.shown, [url(OTHER), url(PNG)]);
  assert.deepEqual([0, 1].map((card) => world.words(card).value), ['this button', 'the list']);
  assert.equal(world.send.disabled, false);

  // An older server records nothing, says so, and the pictures stay; it answers before it reads them.
  await world.sends();
  assert.equal(world.said, `${filled(gateWords('de').oldServer, gateWords('de').thisSide)} ${gateWords('de').nothingSent}`);
  assert.equal(world.shown.length, 2);

  mcp.becomes(RECORDS);
  await world.sends();
  assert.equal(mcp.args(), `--gate-choose-images --file ${world.row.fileId} --sha256 ${world.row.sha256} --choice v1 --in -`);
  assert.deepEqual(mcp.input(), {
    note: 'In general yes.\nthe frame',
    images: [{ n: 2, type: 'image/png', base64: OTHER, text: 'this button' }, { n: 3, type: 'image/png', base64: PNG, text: 'the list' }],
  }, 'a picture keeps its number when another one goes: the note may name it');
  assert.equal(world.doc.getElementById('send'), null);
  await world.opensNote();
  assert.deepEqual(world.shown, [url(OTHER), url(PNG)], 'the sent note shows its pictures');
  assert.ok(world.doc.querySelector('.count')!.textContent.endsWith(': 2'));
});

test('a picture that cannot go is refused when it is pasted, in the language of the panel, and a paste of words stays one', async () => {
  const words = gateWords('uk');
  const server1 = { key: 'server:rose', label: 'rose' };
  const at = async (more: Partial<GateRow>, latest?: Partial<GateRow>): Promise<PanelWorld> => {
    const row = rowIn(folder(), more);
    const world = new PanelWorld(row, { language: () => 'uk', latest: () => (latest === undefined ? undefined : { ...row, ...latest }) });
    await world.open();
    world.pick('v1');
    return world;
  };

  const creds = await at({ side: { ...server1, textOnly: true } });
  await creds.paste([{ size: MOST_PICTURE_BYTES + 1, data: url(PNG) }]);
  assert.equal(creds.said, filled(words.textOnly, 'rose'), 'a smaller one would not go either');
  assert.ok(!creds.id('note').getAttribute('placeholder')!.includes('Ctrl+V'));
  const old = await at({ side: server1, takesPictures: undefined as never });
  await old.paste([clip(PNG)]);
  assert.equal(old.said, filled(words.oldServer, 'rose'));
  assert.deepEqual([creds.cards.length, old.cards.length, creds.send.disabled], [0, 0, false], 'the note can still go in words');

  const world = await at({ takesPictures: undefined as never }, { takesPictures: true });
  assert.equal(await world.paste([clip(PNG)], 'a cell of a table'), false, 'the editor pastes the words');
  assert.equal(await world.paste([]), false);
  assert.equal(world.cards.length, 0);
  const asked = world.posted.length;
  await world.paste([{ size: MOST_PICTURE_BYTES + 1, data: url(PNG) }]);
  assert.equal(world.said, words.tooLarge);
  assert.equal(world.posted.length, asked, 'it is not even read');
  for (const data of ['data:image/svg+xml;base64,PHN2Zy8+', `data:image/jpeg;base64,${PNG}`, 'data:image/png;base64,']) {
    await world.paste([{ size: 20, data }]);
    assert.equal(world.said, words.notPicture, data);
  }
  await world.paste([{ ...clip(PNG), broken: true }]);
  assert.equal(world.said, words.notPicture);
  const before = world.posted.length;
  await world.paste([clip(PNG), { size: 20, data: url(Buffer.from('text').toString('base64')) }, ...Array.from({ length: 8 }, () => clip(PNG))]);
  assert.equal(world.posted.length - before, 5, 'what is over the limit is not read');
  assert.equal(world.cards.length, 4);
  assert.notEqual(world.said, '', 'a picture that came does not hide why another one did not');
  await world.paste([clip(PNG), clip(PNG)]);
  assert.equal(world.cards.length, 5, 'the newest listing says that this server was updated meanwhile');
  assert.equal(world.said, words.tooMany);
  assert.equal(world.send.disabled, false);
});

test('Send waits for a picture that is still being read; "Neither" takes words that stand only under a picture', async () => {
  const sent: GateSentPicture[][] = [];
  const answer: GateChooseResult = { type: 'result', done: false, sentence: 'x', say: 'notKnown' };
  const choose = (_row: GateRow, _choice: string, _note: string, images: readonly GateSentPicture[]): Promise<GateChooseResult> => { sent.push([...images]); return Promise.resolve(answer); };
  const row = rowIn(folder(), { side: { key: 'wsl:Garden', label: 'WSL: Garden' } });
  const world = new PanelWorld(row, { others: { page: (of) => Promise.resolve(storedPage(of, builtPage('gate-design.html'))), choose } });
  await world.open();
  world.pick('neither');
  let ready = (): void => undefined;
  await world.paste([{ ...clip(PNG), ready: new Promise((resolve) => { ready = resolve; }) }]);
  assert.equal(world.send.disabled, true, 'a choice without the picture would go');
  world.pick('v1');
  world.pick('neither');
  assert.equal(world.send.disabled, true);
  world.send.click();
  ready();
  await world.settled();
  assert.equal(world.send.disabled, false);

  world.send.click();
  await world.settled();
  assert.equal(world.said, gateWords('en').needsNote, 'a picture alone does not say what must change');
  assert.deepEqual(sent, []);
  world.type(world.words(0), 'closer to the name');
  await world.posts({ type: 'choose', fileId: row.fileId, sha256: row.sha256, choice: 'neither', note: 'n', pictures: [{ n: 1, text: '' }, { n: 2, text: 'lost' }] });
  assert.deepEqual(sent, [], 'a choice that names a picture this panel does not hold would go without it');
  await world.sends();
  assert.deepEqual(sent, [[{ n: 1, type: 'image/png', base64: PNG, text: 'closer to the name' }]]);
  assert.equal(world.said, gateWords('en').notKnown, 'no answer is not "nothing was sent"');
  assert.equal(world.words(0).disabled, false, 'the pictures stay, and it can be sent again');

  // It had been recorded after all: the listing says it, and where the pictures are.
  await world.listed({ ...row, state: 'redraw', chosen: 'neither', by: 'person', images: [{ n: 1, text: 'closer to the name', path: '/there/note-images/1.png' }] });
  assert.match(world.id('note-row').textContent, /image 1: closer to the name.*The pictures are on WSL: Garden\./);
  assert.deepEqual(world.shown, [], 'the draft of this panel is never shown as what was sent');
});

test('a decided file shows the pictures of its folder and nothing else, one large on a press, and says which is gone', async () => {
  const home = folder();
  mkdirSync(join(home, 'note-images'));
  writeFileSync(join(home, 'note-images', '1.png'), Buffer.from(PNG, 'base64'));
  writeFileSync(join(home, 'note-images', '3.png'), 'no picture');
  writeFileSync(join(home, 'secret.png'), Buffer.from(OTHER, 'base64'));
  const images = [['1.png', '<b>frame</b>'], ['2.png', 'gone'], ['3.png', ''], ['../secret.png', '']].map(([name, text], index) => ({ n: index + 1, text: text!, path: join(home, 'note-images', name!) }));
  if (process.platform !== 'win32') {
    symlinkSync(join(home, 'secret.png'), join(home, 'note-images', '5.png'));
    images.push({ n: 5, text: '', path: join(home, 'note-images', '5.png') });
  }
  const world = new PanelWorld(rowIn(home, { state: 'chosen', chosen: 'v1', by: 'person', images }), {});
  await world.open();
  assert.deepEqual(world.posted, [], 'the pictures are read when the note is opened');
  await world.opensNote();

  assert.deepEqual(world.shown, [url(PNG)]);
  const gone = images.length - 1;
  assert.equal(world.cards.filter((card) => card.textContent.includes(gateWords('en').pictureGone)).length, gone);
  assert.ok(world.cards[0]!.textContent.includes('<b>frame</b>'), 'the words are text');
  const big = world.id('big');
  assert.equal(big.hidden, true);
  world.doc.querySelector('.thumb')!.click();
  assert.deepEqual([big.hidden, big.querySelector('img')!.getAttribute('src')], [false, url(PNG)]);
  world.id('full').click();
  world.doc.dispatch('keydown', big, { key: 'Escape' });
  assert.deepEqual([big.hidden, world.doc.body!.classList.contains('full')], [true, true], 'Esc closes one thing at a time');
});

test('a file that is decided elsewhere while this note is on its way shows that choice, and none of the pictures of this note', async () => {
  let answered = (_said: GateChooseResult): void => undefined;
  const choose = (): Promise<GateChooseResult> => new Promise((resolve) => { answered = resolve; });
  const row = rowIn(folder(), { side: { key: 'wsl:Garden', label: 'WSL: Garden' } });
  const world = new PanelWorld(row, { others: { page: (of) => Promise.resolve(storedPage(of, builtPage('gate-design.html'))), choose } });
  await world.open();
  world.pick('v1');
  await world.paste([clip(PNG)]);
  const sent = world.sends();
  await world.settled();
  assert.equal(world.id('note').disabled, true, 'words written now would not go');
  await world.listed({ ...row, state: 'chosen', chosen: 'v1', by: 'person', note: 'from another window', images: [{ n: 1, text: 'theirs' }] });
  answered({ type: 'result', done: false, sentence: 'Already chosen' });
  await sent;
  await world.opensNote();
  assert.match(world.id('note-row').textContent, /from another window.*image 1: theirs/s);
  assert.deepEqual(world.shown, [], 'picture 1 of that choice is not picture 1 of this note');
});

test('no picture is read through a folder that is a link', POSIX, async () => {
  const [home, other] = [folder(), folder()];
  writeFileSync(join(other, '1.png'), Buffer.from(PNG, 'base64'));
  symlinkSync(other, join(home, 'note-images'));
  const world = new PanelWorld(rowIn(home, { state: 'chosen', chosen: 'v1', by: 'person', images: [{ n: 1, text: '', path: join(home, 'note-images', '1.png') }] }), {});
  await world.open();
  await world.opensNote();
  assert.deepEqual(world.shown, []);
});

test('a closed panel forgets its pictures', async () => {
  const world = new PanelWorld(rowIn(folder()), {});
  await world.open();
  await world.paste([clip(PNG)]);
  assert.equal(world.cards.length, 1);
  world.close();
  await world.open();
  assert.equal(world.cards.length, 0);
});

test('the limits are those of all pictures together, and a listing says what was sent and whether its server takes pictures', () => {
  const large = (type = '89504e470d0a1a0a'): string => Buffer.concat([Buffer.from(type, 'hex'), Buffer.alloc(MOST_PICTURE_BYTES - 8)]).toString('base64');
  let held: GatePicture[] = [];
  const add = (data: string): string | number => {
    const taken = withPicture(held, data);
    held = 'added' in taken ? [...held, taken.added] : held;
    return 'added' in taken ? taken.added.n : taken.problem;
  };
  assert.equal(add(url(large())), 1, 'exactly 5 MB is allowed');
  assert.equal(add(url(Buffer.concat([Buffer.from(large(), 'base64'), Buffer.from('1')]).toString('base64'))), 'tooLarge');
  assert.equal(add(url(large())), 2);
  assert.equal(add(url(large())), 'tooLargeTogether');
  held = [{ n: 99, type: 'image/png', base64: PNG }];
  assert.equal(add('data:image/webp;base64,' + Buffer.from('RIFF0000WEBPVP8 ').toString('base64')), 1, 'never a number over 99, which the server refuses');

  const row = { ...rowIn(folder(), { state: 'chosen', chosen: 'v1', note: 'yes' }), pageScriptHash: `sha256-${'A'.repeat(43)}=`, frameScriptHash: `sha256-${'B'.repeat(43)}=`, images: [{ n: 1, text: 'here', path: '/p/1.png' }, { n: 2, text: '' }, 'x'] };
  const { takesPictures: _own, ...listed } = row;
  const [now] = rowsOf(readGates(0, JSON.stringify({ noteImages: true, files: [listed] })));
  assert.deepEqual([now!.takesPictures, now!.images], [true, [{ n: 1, text: 'here', path: '/p/1.png' }, { n: 2, text: '' }]]);
  assert.equal(rowsOf(readGates(0, JSON.stringify({ files: [listed] })))[0]!.takesPictures, undefined);
  assert.match(gateLogHtml({ kind: 'rows', rows: [now!] }, []), /Note: yes\nimage 1: here\nimage 2: \(no words\)/);
});

test('no picture stands in a temporary folder on the way; a note without one goes as before', POSIX, async () => {
  const mcp = server(`ls "$TMPDIR" > STDIN.ls; ${RECORDS}`);
  const before = process.env['TMPDIR'];
  const homes = [rowIn(folder()), { ...rowIn(folder()), fileId: 'abc123.design-2' }];
  process.env['TMPDIR'] = folder();
  try {
    const seen: string[] = [];
    for (const [index, row] of homes.entries()) {
      const world = new PanelWorld(row, { executable: () => mcp.exe });
      await world.open();
      world.pick('v1');
      if (index === 0) {
        await world.paste([clip(PNG)]);
      }
      await world.sends();
      seen.push(`${mcp.args().split(' ')[0]} ${mcp.folder()}`);
    }
    assert.equal(seen[0], '--gate-choose-images ');
    assert.match(seen[1]!, /^--gate-choose coai-gate-note-/, 'the folder of a note in words is seen by this same look');
  } finally {
    if (before === undefined) { delete process.env['TMPDIR']; } else { process.env['TMPDIR'] = before; }
  }
});
