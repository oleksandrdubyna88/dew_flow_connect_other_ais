// node scripts/run-lib-tests.mjs scripts/feature-reviews.test.mjs — the release road's look at feature reviews (#1295).
//
// The script only warns, so nothing else would fail if it went blind: a page that is not read, a stranger's comment that
// counts or a tag that is not cut yet all end in a quiet, green "nothing to say". These cases run the real script over a
// throwaway repository and a GitHub made here, and read what it prints.
import '../src_vs_code/scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { execFileSync, spawn } from 'node:child_process';
import { mkdirSync, mkdtempSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { after, before, test } from 'node:test';
import { fileURLToPath } from 'node:url';

const SCRIPT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '.github', 'scripts', 'feature-reviews.mjs');
const GIT = ['-c', 'user.name=test', '-c', 'user.email=test@example.invalid', '-c', 'commit.gpgsign=false', '-c', 'tag.gpgsign=false'];
const REPO = 'somebody/something';
const LINE = (verdict, pulls) => `Done.\n\ncoai feature review · #7 · ${verdict} · PRs ${pulls} · head 1a2b3c4d5e6f`;
const merged = (number, body, more = {}) => ({
  event: 'cross-referenced',
  source: { issue: { number, title: `feat: ${number}`, body, pull_request: { merged_at: '2027-01-01T00:00:00Z' }, repository: { full_name: REPO }, ...more } },
});

/** What GitHub knows in the ordinary case: #12 waits for the release, #10 and #11 of the same issue went out before. */
function github({ timeline = [merged(10, 'Refs #7'), merged(11, 'Part of #7')], comments = [], pull = 'Refs #7', status = 200, brokenAfter } = {}) {
  return { status, brokenAfter, lists: { timeline, comments }, pulls: { 12: pull } };
}

let server;
let world;
let repo;

before(async () => {
  server = createServer((request, response) => {
    const url = new URL(request.url, 'http://x');
    const [, route, number, part] = /^\/repos\/somebody\/something\/(issues|pulls)\/(\d+)(?:\/(\w+))?$/.exec(url.pathname) ?? [];
    const page = Number(url.searchParams.get('page') ?? 1);
    // One item on a page: whoever reads only the first page sees only the first item.
    const items = part && (number === '7' ? world.lists[part] : []);
    if (items && page < items.length) {
      response.setHeader('link', `<http://${request.headers.host}${url.pathname}?page=${page + 1}>; rel="next"`);
    }
    response.statusCode = part === 'timeline' && page > (world.brokenAfter ?? Infinity) ? 502 : world.status;
    response.end(JSON.stringify(items ? items.slice(page - 1, page) : route === 'pulls' ? { body: world.pulls[number] } : { number: Number(number) }));
  });
  await new Promise((ready) => server.listen(0, '127.0.0.1', ready));
  repo = mkdtempSync(join(tmpdir(), 'feature-reviews-'));
  const git = (...args) => execFileSync('git', [...GIT, ...args], { cwd: repo, stdio: 'pipe' });
  const commit = (file, subject) => {
    mkdirSync(dirname(join(repo, file)), { recursive: true });
    writeFileSync(join(repo, file), subject);
    git('add', '-A');
    git('commit', '-q', '-m', subject);
  };
  git('init', '-q', '-b', 'main');
  writeFileSync(join(repo, 'release-please-config.json'), JSON.stringify({ packages: { a: { component: 'alpha' }, b: { component: 'beta' } } }));
  // The manifest already names 1.1.0, which is not cut: the newest tag that stands is 1.0.0.
  writeFileSync(join(repo, '.release-please-manifest.json'), JSON.stringify({ a: '1.1.0' }));
  commit('a/one.txt', 'feat: earlier (#9)');
  git('tag', 'alpha-v1.0.0');
  commit('a/two.txt', 'feat: the last part (#12)');
  commit('docs/readme.md', 'docs: outside every line (#13)');
  commit('a/three.txt', 'chore(main): release alpha 1.1.0 (#14)');
});

after(() => server.close());

async function run(given) {
  world = given;
  const child = spawn(process.execPath, [SCRIPT, '--repo', repo], {
    env: { ...process.env, GITHUB_API_URL: `http://127.0.0.1:${server.address().port}`, GITHUB_REPOSITORY: REPO, GITHUB_TOKEN: 'made-up', GITHUB_STEP_SUMMARY: '' },
    stdio: ['ignore', 'pipe', 'inherit'],
  });
  let said = '';
  child.stdout.on('data', (data) => { said += data; });
  const code = await new Promise((done) => { child.on('close', done); });
  assert.equal(code, 0, 'a look at reviews never stops a release');
  const [first, ...rest] = said.trim().split('\n');
  assert.match(first, /^beta has no release tag yet/, 'a line without its first release is not passed over in silence');
  return rest.join('\n');
}

const comment = (body, who = 'OWNER') => ({ body, author_association: who });
const WARNS = /^::warning title=Feature review::Feature #7 \(#10 #11 #12\): no review/;

const CASES = [
  ['three pull requests and no line', github(), WARNS],
  ['a line on the second page that names all three',
    github({ comments: [comment('hello'), comment(LINE('proceed', '#10 #11 #12'))] }), /^Feature #7 \(#10 #11 #12\): reviewed as a whole\.$/],
  ['a round nobody answered is recorded, and that is enough',
    github({ comments: [comment(LINE('not_reviewed', '#10 #11 #12'))] }), /^Feature #7 \(#10 #11 #12\): a review of the whole feature ran and no reviewer answered/],
  ['a line from before the last pull request', github({ comments: [comment(LINE('proceed', '#10 #11'))] }), /^::warning .*did not read all.*again: true/],
  ['a line that says skipped', github({ comments: [comment(LINE('skipped', '#10 #11 #12'))] }), WARNS],
  ['a line that says the settings leave it out',
    github({ comments: [comment(LINE('skipped by the settings', '#10 #11 #12'))] }), /^Feature #7 \(#10 #11 #12\): not reviewed as a whole, because your settings leave it out\.$/],
  ['a line that a stranger wrote', github({ comments: [comment(LINE('proceed', '#10 #11 #12'), 'NONE')] }), WARNS],
  ['a mere mention, another repository and an open pull request are not parts of it',
    github({ timeline: [merged(10, 'See #7'), merged(11, 'Refs #7', { repository: { full_name: 'x/y' } }), merged(15, 'Refs #7', { pull_request: { merged_at: null } })] }),
    /^Feature #7 \(#12\): no review of the whole feature\. That is normal/],
  ['a pull request that belongs to no issue', github({ pull: '<!-- Refs #7 -->\nSmall repair, see #7.' }), /^$/],
  ['the other words that make a pull request a part of it', github({ pull: 'Fixes #7', timeline: [merged(10, 'Closes #7'), merged(11, 'Resolves #7')] }), WARNS],
  ['a second page of the timeline that cannot be read does not make the feature small',
    github({ brokenAfter: 1 }), /^::warning title=Feature review::Issue #7 could not be read whole/],
  ['GitHub does not answer', github({ status: 502 }), /^::warning title=Feature review::Pull request #12 could not be read whole/],
];

for (const [name, given, expected] of CASES) {
  test(name, async () => assert.match(await run(given), expected));
}
