import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { TITLE_PREFIX } from '../credsSessionContract';
import { openPlaces } from '../gateRoadServers';
import { type GateRoad, type GateSide, sideCommand, type SideRun } from '../gateSides';
import { isLeftBehind, isOwnToken, OWN, RoundStores, type StorePorts, whileOwn } from '../roundStores';
import type { StoreRun } from '../roundStoreRead';

/** One database behind a `coai-mcp`: what it answers, and what it was asked. */
class Folder {
  readonly asked: string[][] = [];
  readonly inputs: string[] = [];
  id = 'a1';
  /** Held answers: each call waits until it is let go. */
  gate: Promise<void> | undefined;
  answer: SideRun | undefined;

  constructor(readonly dir: string, public newest: string, public client: 'claude' | 'none' = 'claude') {}

  run: StoreRun = async (args, call) => {
    this.asked.push([...args]);
    this.inputs.push(call.input ?? '');
    await this.gate;
    const bound = args.indexOf('--store');
    if (this.answer !== undefined) {
      return this.answer;
    }
    if (bound >= 0 && args[bound + 1] !== this.id) {
      return { code: 75, output: '', stderrTail: 'the data folder changed since the rounds were listed; list them again' };
    }

    return { code: 0, output: this.said(args) };
  };

  private said(args: readonly string[]): string {
    if (args[0] === '--findings-many') {
      const keys = JSON.parse(this.inputs.at(-1)!) as { sessionId: string; stage: string; number: number }[];

      return JSON.stringify({ rounds: keys.map((key) => ({ ...key, known: true, findings: [{ ordinal: 1, title: `of ${this.dir}` }] })) });
    }
    if (args[0] === '--findings') {
      return JSON.stringify({ findings: [{ ordinal: 1, title: `of ${this.dir}` }] });
    }

    return JSON.stringify({
      paged: true,
      rounds: this.newest === '' ? [] : [{
        sessionId: `s-${this.dir}`, repoPath: '/w/repo', branch: 'main', stage: 'CodeReview', number: 1, startedUtc: this.newest, accepted: 1, rejected: 0, foundCount: 1, cursor: 'c', resolvedUtc: '',
        row: { subject: `round of ${this.dir}`, status: 'done', verdict: 'proceed', gating: 0, completedUtc: this.newest, tokensIn: 0, tokensOut: 0, reviewers: [
          { provider: 'codex', role: 'Architecture', status: 'done', findings: 1, seconds: 5, note: '' }, { provider: 'gemini', role: 'Architecture', status: 'timeout', findings: 0, seconds: 9, note: '' }] },
      }],
      blindSpots: [], defended: [], totals: { rounds: 1, findings: 1, accepted: 1, rejected: 0, gating: 0, tokensIn: 0, tokensOut: 0, costUsd: 0 },
      store: { id: this.id, dataDir: this.dir, client: this.client, ...(this.newest === '' ? {} : { newestRound: this.newest }) },
    });
  }
}

const DAY = (day: string, time = '10:00'): string => `2026-12-${day}T${time}:00.000Z`;
const side = (label: string, folder: Folder): GateSide => ({ key: `wsl:${label}`, label: `WSL: ${label}`, run: folder.run });
const road = (...sides: GateSide[]): GateRoad => ({ name: { key: 'wsl', label: 'WSL' }, sides: () => Promise.resolve(sides) });

function stores(own: Folder, claude: Folder, more: Partial<StorePorts> = {}): { stores: RoundStores; landed: () => number } {
  let landed = 0;
  const all = new RoundStores({
    here: 'Windows', ownFolder: () => own.dir, claude: claude.run, inFolder: () => own.run, samePlace: (one, other) => Promise.resolve(one === other),
    roads: [], servers: { open: () => [], road: road() }, seen: () => [], kept: () => [], since: () => '', ...more,
  }, () => { landed += 1; });

  return { stores: all, landed: () => landed };
}

const KEY = { sessionId: 's', stage: 'CodeReview', number: 1 };

test('the page opens on the database with the newest round, and says whose it is', async () => {
  const own = new Folder('D:\\old', DAY('11'), 'none');
  const claude = new Folder('D:\\data', DAY('20'));
  const wsl = new Folder('/home/ann/coai-data', DAY('31'));
  const { stores: all } = stores(own, claude, { roads: [road(side('Ubuntu', wsl))] });

  all.pageOpened();
  assert.equal(isOwnToken(all.shown().token), true, 'the window\'s own rounds are there at once');
  await all.look();

  const shown = all.shown();
  assert.equal(shown.store.label, 'WSL: Ubuntu');
  assert.equal(shown.store.folder, '/home/ann/coai-data');
  assert.equal(shown.read?.sessions[0]?.rounds[0]?.subject, 'round of /home/ann/coai-data');
  assert.equal(shown.read?.sessions[0]?.rounds[0]?.reviewers, '1 of 2 reviewers answered');
  assert.equal(shown.read?.sessions[0]?.rounds[0]?.tokensIn, undefined, 'nobody counted the tokens: that is no zero');
  assert.deepEqual(all.list().map((one) => [one.label, one.folder]), [['This window', 'D:\\old'], ['Windows', 'D:\\data'], ['WSL: Ubuntu', '/home/ann/coai-data']]);
  assert.equal(all.offer(), undefined);
});

test('one folder under the window and Claude Code is one database, and nothing warns of it', async () => {
  const both = new Folder('D:\\data', DAY('20'));
  const { stores: all } = stores(both, both);

  all.pageOpened();
  await all.look();

  assert.deepEqual(all.list().map((one) => [one.key, one.label, one.claude]), [[OWN, 'Windows', true]]);
  assert.equal(isOwnToken(all.shown().token), true);
  assert.equal(isLeftBehind(all.shown().store, all.list()), false);
});

test('after the person touched the page a newer round is only offered, and the press takes it', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const wsl = new Folder('/home/ann/coai-data', DAY('10'));
  const { stores: all } = stores(own, own, { roads: [road(side('Ubuntu', wsl))] });
  all.pageOpened();
  await all.look();
  assert.equal(isOwnToken(all.shown().token), true);

  all.touch();
  wsl.newest = DAY('21');
  await all.look();

  assert.equal(isOwnToken(all.shown().token), true, 'nothing changes under a person who reads');
  assert.equal(all.offer()?.label, 'WSL: Ubuntu');
  await all.choose(all.offer()!.key);
  assert.equal(all.shown().store.label, 'WSL: Ubuntu');
  assert.equal(all.offer(), undefined);
});

test('a database that does not answer leaves the one that is shown, and says why', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const wsl = new Folder('/home/ann/coai-data', DAY('10'));
  const { stores: all } = stores(own, own, { roads: [road(side('Ubuntu', wsl))] });
  all.pageOpened();
  await all.look();
  wsl.answer = { code: -1, output: '', ended: 'timeout' };

  await all.choose('wsl:Ubuntu');

  assert.equal(isOwnToken(all.shown().token), true);
  assert.deepEqual(all.problem(), { key: 'wsl:Ubuntu', label: 'WSL: Ubuntu', why: 'it did not answer in 8 seconds' });
  wsl.answer = undefined;
  await all.choose('wsl:Ubuntu');
  assert.equal(all.problem(), undefined);
  assert.equal(all.shown().store.label, 'WSL: Ubuntu');
});

test('the last press wins, whatever answers first', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const slow = new Folder('/home/ann/slow', DAY('10'));
  const quick = new Folder('/home/ann/quick', DAY('10'));
  const { stores: all } = stores(own, own, { roads: [road(side('Slow', slow), side('Quick', quick))] });
  all.pageOpened();
  await all.look();
  let go = (): void => undefined;
  slow.gate = new Promise((resolve) => { go = resolve; });

  const first = all.choose('wsl:Slow');
  await all.choose('wsl:Quick');
  go();
  await first;

  assert.equal(all.shown().store.label, 'WSL: Quick');
});

test('a look does not take the turn of a press that is being read', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const slow = new Folder('/home/ann/slow', DAY('10'));
  const other = new Folder('/home/ann/other', DAY('10'));
  const { stores: all } = stores(own, own, { roads: [road(side('Slow', slow), side('Other', other))] });
  all.pageOpened();
  await all.look();
  let go = (): void => undefined;
  slow.gate = new Promise((resolve) => { go = resolve; });
  const pressed = all.choose('wsl:Slow');
  other.newest = DAY('31');
  const looked = all.look();
  await new Promise((resolve) => { setTimeout(resolve, 5); });
  go();
  await Promise.all([pressed, looked]);

  assert.equal(all.shown().store.label, 'WSL: Slow');
  assert.equal(all.offer()?.label, 'WSL: Other');
});

test('what a round found is read from the database of its row, also when another one is shown by now', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const wsl = new Folder('/home/ann/coai-data', DAY('31'));
  const { stores: all } = stores(own, own, { roads: [road(side('Ubuntu', wsl))] });
  all.pageOpened();
  await all.look();
  const { token } = all.shown();
  await all.choose(OWN);
  assert.equal(isOwnToken(all.shown().token), true);

  const found = await all.findings(token, KEY);

  assert.equal(found.findings[0]?.title, 'of /home/ann/coai-data');
  assert.deepEqual(wsl.asked.at(-1)?.slice(-3), ['--claude-folder', '--store', 'a1']);
  assert.equal((await all.findings('nobody#1', KEY)).state, 'failed', 'a page of an earlier window names a database that nobody knows');
});

test('a folder that changed since its rounds were listed gives no findings of the new one, and the list is read again', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const wsl = new Folder('/home/ann/coai-data', DAY('31'));
  const { stores: all } = stores(own, own, { roads: [road(side('Ubuntu', wsl))] });
  all.pageOpened();
  await all.look();
  const { token } = all.shown();
  wsl.id = 'b2';

  const found = await all.findingsMany(token, [KEY, { ...KEY, number: 2 }]);

  assert.deepEqual(found.map((one) => one.found.state), ['failed', 'failed']);
  await all.look();
  assert.equal(all.shown().token, 'wsl:Ubuntu#b2');
});

test('the keys of an export travel on stdin, in parts for a server', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const plants = new Folder('/srv/coai', DAY('12'));
  let listed = 0;
  const servers: StorePorts['servers'] = {
    open: () => [{ key: 'title:plants', label: 'plants' }],
    road: { name: { key: 'servers', label: 'servers' }, onRequest: true, sides: () => { listed += 1; return Promise.resolve([{ key: 'x', label: 'plants', run: plants.run, server: { names: ['plants'], title: 'plants' } }]); } },
  };
  const { stores: all } = stores(own, own, { servers });
  all.pageOpened();
  await all.look();
  assert.equal(listed, 0, 'a server is asked only at a press');
  assert.equal(all.list().at(-1)?.state, 'ask');

  await all.choose('server:title:plants');
  const keys = Array.from({ length: 50 }, (_, number) => ({ ...KEY, number }));
  const found = await all.findingsMany(all.shown().token, keys);

  assert.equal(listed, 1);
  assert.equal(found.length, 50);
  assert.ok(found.every((one) => one.found.state === 'loaded'));
  const many = plants.asked.filter((args) => args[0] === '--findings-many');
  assert.deepEqual(many.map((args) => args[2]), ['-', '-']);
  await all.look();
  assert.equal(plants.asked.filter((args) => args[0] === '--log').length, 1, 'no timer reads a server again');

  // Another folder between the first part and the second: an export of two folders is none.
  const { run } = plants;
  const { token } = all.shown();
  plants.run = async (args, call) => {
    const answer = await run(args, call);
    plants.id = 'b2';

    return answer;
  };
  await all.choose('server:title:plants');
  plants.id = 'a1';
  const torn = await all.findingsMany(token, keys);
  assert.ok(torn.every((one) => one.found.state === 'failed'));
});

test('Claude Code writes elsewhere: that is said only when it has a newer round there', async () => {
  const own = new Folder('D:\\old', DAY('11'), 'none');
  const claude = new Folder('D:\\data', DAY('10'));
  const { stores: all } = stores(own, claude);
  await all.look();
  assert.equal(isLeftBehind(all.shown().store, all.list()), false);

  claude.newest = DAY('12');
  await all.look();
  assert.equal(isLeftBehind(all.shown().store, all.list()), true);
  assert.equal(isLeftBehind({ ...all.shown().store, claude: true }, all.list()), false, 'two sides of Claude Code are no mistake');
  assert.equal(isOwnToken(all.shown().token), true, 'with the page closed nothing is opened');
  assert.ok(claude.asked.every((args) => args.includes('1')), 'and no whole log is read');
});

test('a coai-mcp that does not know the folder of Claude Code shows nothing of another folder, and this window goes on as before', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  own.answer = { code: 64, output: 'usage' };
  const wsl = new Folder('/home/ann/coai-data', DAY('31'));
  wsl.answer = { code: 0, output: JSON.stringify({ paged: true, rounds: [], blindSpots: [], defended: [], totals: {} }) };
  const none = new Folder('/', DAY('31'));
  none.answer = { code: 127, output: 'coai-mcp-not-found' };
  const { stores: all } = stores(own, own, { roads: [road(side('Ubuntu', wsl), side('docker', none))] });
  all.pageOpened();
  await all.look();

  assert.deepEqual(all.list().map((one) => [one.label, one.state]), [['Windows', 'old'], ['WSL: Ubuntu', 'old']]);
  assert.equal(isOwnToken(all.shown().token), true);
  assert.equal(isLeftBehind(all.shown().store, all.list()), false);
});

test('the window\'s own rows belong to the folder that it uses now: after "Use one folder" a press and a read from the old page do nothing', async () => {
  const own = new Folder('D:\\old', DAY('20'));
  let folder = 'D:\\old';
  const { stores: all } = stores(own, own, { ownFolder: () => folder });
  const { token } = all.shown();
  const reads = whileOwn(() => all.isOwnNow(token), {
    one: () => Promise.resolve({ state: 'loaded' as const, findings: [] }),
    many: (keys) => { folder = 'D:\\data'; return Promise.resolve(keys.map((key) => ({ key, found: { state: 'loaded' as const, findings: [] } }))); },
  });
  assert.equal(all.isOwnNow(token), true);
  assert.equal(all.isOwnNow('wsl:Ubuntu#a1'), false);
  assert.equal((await reads.one(KEY)).state, 'loaded');

  assert.equal((await reads.many([KEY]))[0]?.found.state, 'failed', 'the folder changed while it was read');

  assert.equal(all.isOwnNow(token), false);
  assert.equal((await reads.one(KEY)).state, 'failed');
  assert.notEqual(all.shown().token, token, 'the page has to draw its rows again');
});

test('an answer about a database that is not shown changes the cards, not the rows', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const old = new Folder('/home/ann/old', DAY('10'));
  const { stores: all, landed } = stores(own, own, { roads: [road(side('Old', old))] });
  all.pageOpened();
  const before = all.shown();

  await all.look();

  assert.ok(landed() > 0);
  assert.deepEqual([all.shown().token, all.shown().version], [before.token, before.version]);
});

test('a look that brought nothing new draws nothing', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const { stores: all, landed } = stores(own, own);
  await all.look();
  const after = landed();

  await all.look();

  assert.equal(landed(), after);
});

test('a moment may travel to another side, and no word that a shell gives a meaning to', () => {
  assert.ok(sideCommand(['--log', '--since', '2026-12-31T22:00:00.000Z']) !== undefined);
  for (const word of ['a b', '$(x)', 'a;b', '`x`', "'", '', '*', '/etc']) {
    assert.equal(sideCommand([word]), undefined, word);
  }
});

test('the servers of the open terminals are named without a call', () => {
  const terminal = (name: string, ended = false): { name: string; ended: boolean; creationOptions: object } => ({ name, ended, creationOptions: {} });

  assert.deepEqual(openPlaces([terminal(`${TITLE_PREFIX}plants [main]`), terminal(`${TITLE_PREFIX}plants [other]`), terminal(`${TITLE_PREFIX}gone`, true), terminal('bash')]), [{ key: 'title:plants', label: 'plants' }]);
});

test('two servers of one name are two cards, and each press asks its own', async () => {
  const terminal = (host: string): { name: string; ended: boolean; creationOptions: object } =>
    ({ name: `${TITLE_PREFIX}plants`, ended: false, creationOptions: { shellPath: '/usr/bin/ssh', shellArgs: ['--', `ann@${host}`, 'tmux'] } });
  const open = [...openPlaces([terminal('one.example'), terminal('two.example'), terminal('two.example')])];
  assert.deepEqual(open, [{ key: 'ann@one.example:22', label: 'plants (ann@one.example:22)' }, { key: 'ann@two.example:22', label: 'plants (ann@two.example:22)' }]);

  const own = new Folder('D:\\data', DAY('20'));
  const [first, second] = [new Folder('/srv/one', DAY('12')), new Folder('/srv/two', DAY('12'))];
  const sideAt = (host: string, folder: Folder): GateSide => ({ key: `server:${host}`, label: 'plants', run: folder.run, server: { names: ['plants'], place: `ann@${host}:22` } });
  const { stores: all } = stores(own, own, { servers: { open: () => open, road: road(sideAt('one.example', first), sideAt('two.example', second)) } });
  all.pageOpened();
  await all.look();

  await all.choose('server:ann@two.example:22');
  assert.equal(all.shown().store.folder, '/srv/two');
  assert.equal(first.asked.length, 0, 'the other server was not asked');
  await all.choose('server:ann@one.example:22');
  assert.equal(all.shown().store.folder, '/srv/one');

  // A third terminal of that name does not say where it goes: the card of it is no way to the other two.
  open.push({ key: 'title:plants', label: 'plants' }, { key: 'title:undefined', label: 'undefined' });
  const asked = first.asked.length + second.asked.length;
  await all.choose('server:title:undefined');
  await all.choose('server:title:plants');
  assert.equal(all.shown().store.folder, '/srv/one');
  assert.match(String(all.problem()?.why), /does not say for certain/);
  assert.equal(first.asked.length + second.asked.length, asked);
  open.splice(0);
  await all.choose('server:title:plants');
  assert.match(String(all.problem()?.why), /no open terminal leads there now/);
});

test('a later press, a closed page and a look have their place beside a server that is still looked for', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const claude = new Folder('D:\\other', DAY('19'));
  const plants = new Folder('/srv/coai', DAY('12'));
  const waiting: (() => void)[] = [];
  const servers: StorePorts['servers'] = {
    open: () => [{ key: 'title:plants', label: 'plants' }],
    road: { name: { key: 'servers', label: 'servers' }, onRequest: true, sides: () => new Promise((found) => { waiting.push(() => { found([{ key: 'x', label: 'plants', run: plants.run, server: { names: ['plants'], title: 'plants' } }]); }); }) },
  };
  const { stores: all } = stores(own, claude, { servers });
  const isLookedFor = async (calls: number): Promise<void> => { while (waiting.length < calls) { await new Promise((next) => { setImmediate(next); }); } };
  all.pageOpened();
  await all.look();

  const left = all.choose('server:title:plants');
  await isLookedFor(1);
  await all.choose('claude');
  waiting[0]!();
  await left;
  assert.equal(all.shown().store.folder, 'D:\\other', 'the last press wins');

  const wanted = all.choose('server:title:plants');
  await isLookedFor(2);
  claude.newest = DAY('21');
  await all.look();
  waiting[1]!();
  await wanted;
  assert.equal(all.shown().store.folder, '/srv/coai', 'a look takes no turn of a press');

  await all.choose('claude');
  const before = plants.asked.length;
  const closed = all.choose('server:title:plants');
  await isLookedFor(3);
  all.pageClosed();
  waiting[2]!();
  await closed;
  assert.equal(plants.asked.length, before, 'a server is not asked for a page that is gone');
});

test('the card over the rows names the folder that they were read from, until the rows of a new one are here', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const wsl = new Folder('/home/ann/coai-data', DAY('21'));
  let now = wsl.run;
  const { stores: all } = stores(own, own, { roads: [road({ ...side('Ubuntu', wsl), run: (args, call) => now(args, call) })] });
  all.pageOpened();
  await all.look();
  const moved = new Folder('/srv/new', DAY('22'));
  moved.id = 'b2';
  const { token } = all.shown();
  let whole = (): void => undefined;
  const held = new Promise<void>((go) => { whole = go; });
  // The short look answers of the new folder; the whole log of it is held.
  now = async (args, call) => {
    const answer = await moved.run(args, call);
    if (!args.includes('1')) { await held; }

    return answer;
  };

  const look = all.look();
  while (moved.asked.length < 2) { await new Promise((next) => { setImmediate(next); }); }
  assert.equal(all.shown().token, token);
  assert.equal(all.shown().store.folder, '/home/ann/coai-data');
  assert.equal(all.cards().find((one) => one.key === 'wsl:Ubuntu')?.folder, '/home/ann/coai-data');
  assert.equal(all.list().find((one) => one.key === 'wsl:Ubuntu')?.folder, '/srv/new', 'Setup says what is there now');

  whole();
  await look;
  assert.equal(all.shown().store.folder, '/srv/new');
  assert.equal(all.cards().find((one) => one.key === 'wsl:Ubuntu')?.folder, '/srv/new');
});

test('giving up an export reaches the call that runs', async () => {
  const own = new Folder('D:\\data', DAY('11'), 'none');
  const claude = new Folder('D:\\other', DAY('20'));
  const { run } = claude;
  let stop: (() => boolean) | undefined;
  claude.run = (args, call) => { if (args[0] === '--findings-many') { stop = call.stop; } return run(args, call); };
  const { stores: all } = stores(own, claude);
  await all.look();
  await all.choose('claude');
  let given = false;

  await all.findingsMany(all.shown().token, [KEY], () => given);

  assert.equal(stop?.(), false);
  given = true;
  assert.equal(stop?.(), true);
});

test('a side that is not up is named and not started, and an old folder stays readable', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const { stores: all } = stores(own, own, { roads: [road()], seen: () => ['Windows', 'WSL: Ubuntu', 'macOS'], kept: () => ['D:\\old'] });
  await all.look();

  assert.deepEqual(all.list().map((one) => [one.label, one.state, one.kept ?? false]), [
    ['Windows', 'ready', false], ['The old folder', 'ready', true], ['WSL: Ubuntu', 'stopped', false], ['macOS', 'unreached', false]]);
});

test('the consultations of another side are read along its own road, by words that the road lets through, and never of another folder', async () => {
  const own = new Folder('D:\\data', DAY('20'));
  const wsl = new Folder('/home/ann/coai-data', DAY('31'));
  const { stores: all } = stores(own, own, { roads: [road(side('Ubuntu', wsl))] });
  all.pageOpened();
  await all.look();
  const { token } = all.shown();

  const read = await all.consultations(token, DAY('24'), ['--calls-work', '0123456789abcdef', '--calls-step', 'gate_design']);
  assert.equal(typeof read === 'string' ? read : read.read, true);
  const words = wsl.asked.at(-1)!;
  assert.deepEqual(words, ['--log', '--paged', '--limit', '1', '--since', DAY('24'), '--calls-work', '0123456789abcdef', '--calls-step', 'gate_design', '--claude-folder']);
  assert.ok(sideCommand(words) !== undefined, 'a word of the press is refused on the way to another side');

  wsl.id = 'b2';
  assert.equal(await all.consultations(token, '', []), 'that side uses another folder now');
  assert.equal(await all.consultations('wsl:Gone#1', '', []), 'its database is not shown any more');
});

test('the map of the gates counts the database that the log shows or would open with, and never asks a server (issue #1274)', async () => {
  const own = new Folder('D:\\old', DAY('11'), 'none');
  const wsl = new Folder('/home/ann/coai-data', DAY('31'));
  const server = new Folder('/srv/one', DAY('31', '23:00'));
  const sideOf: GateSide = { key: 'server:one.example', label: 'plants', run: server.run, server: { names: ['plants'], place: 'ann@one.example:22' } };
  const { stores: all } = stores(own, new Folder('D:\\data', DAY('20')), {
    roads: [road(side('Ubuntu', wsl))], servers: { open: () => [{ key: 'ann@one.example:22', label: 'plants' }], road: road(sideOf) },
  });
  const ask = async (): Promise<string> => {
    const { store } = await all.askForTheMap(['--gate-counts'], { ms: 1, maxBytes: 1 });
    const counted = (store.key === OWN ? own : wsl).asked.filter(([mode]) => mode === '--gate-counts');
    assert.match(counted.at(-1)![1]!, /^--(claude|given)-folder$/, 'the folder is named, or a server of another folder answers');
    return store.key;
  };

  assert.equal(await ask(), 'wsl:Ubuntu', 'the log is closed: the newest one');
  all.pageOpened();
  await all.choose(OWN);
  assert.equal(await ask(), OWN);
  await all.choose('wsl:Ubuntu');
  assert.equal(await ask(), 'wsl:Ubuntu');
  // The entry of Claude Code names another folder by now: the rows on the page are not of the one that would be counted.
  wsl.id = 'b2';
  wsl.newest = DAY('31', '22:00');
  const before = wsl.asked.length;
  await ask();
  assert.deepEqual(wsl.asked.slice(before).filter(([mode]) => mode === '--gate-counts').map((args) => args.at(-1)), ['a1', 'b2'], 'refused, looked at anew, and counted');
  assert.equal(all.shown().token, 'wsl:Ubuntu#b2', 'the page has the rows of the same folder');
  await all.choose('server:ann@one.example:22');
  assert.equal(all.shown().store.folder, '/srv/one');
  assert.equal(await ask(), OWN);
  assert.ok(server.asked.every(([mode]) => mode !== '--gate-counts'));
});
