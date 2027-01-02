#!/usr/bin/env node
// feature-reviews.mjs — which features go out with this release without a review of the whole feature? (issue #1295)
//
//   node .github/scripts/feature-reviews.mjs [--repo <dir>]
//
// It only WARNS and always exits 0, also when GitHub does not answer: a missing review must not hold a release (owner
// 2027-01-02). A feature is one issue. Its pull requests are the merged ones whose text says `Refs`, `Fixes`, `Closes`,
// `Resolves` or `Part of` with that issue's number; any other mention is not membership.
//
// WHY: `review_feature` was not called for a month and nothing on the way to a release said so. coai itself has no GitHub
// sign-in, so the session that ran the review leaves ONE line as a comment on the issue, and this reads it back.
//
// WHAT IT CANNOT SEE: stories. A feature of one or two pull requests may still be large by its stories; it is listed in the
// summary without a warning.

import { execFileSync } from 'node:child_process';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { resolved } from './lib/resolved.mjs';

/**
 * The server's own default of COAI_FEATURE_MIN_PRS. Nothing here can read the numbers a person chose; the server says in its line when
 * those numbers leave the feature out.
 */
const LARGE = 3;
const BY_SETTINGS = 'skipped by the settings';
const GIT_TIMEOUT_MS = 60_000;
const REQUEST_TIMEOUT_MS = 20_000;
/** Below the four minutes of the workflow's step: what was not read by then is said, and what was read is not lost. */
const ALL_TIME = AbortSignal.timeout(180_000);
const AT_ONCE = 6;
/** Whose comment counts: a stranger can write on an issue of a public repository too. */
const TRUSTED = new Set(['OWNER', 'MEMBER', 'COLLABORATOR']);
const API = process.env.GITHUB_API_URL ?? 'https://api.github.com';
const REPOSITORY = process.env.GITHUB_REPOSITORY ?? '';

function git(repo, args) {
  return execFileSync(resolved('git'), args,
    { cwd: repo, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], timeout: GIT_TIMEOUT_MS, killSignal: 'SIGKILL' }).trim();
}

const numbers = (text) => [...text.matchAll(/#(\d+)/g)].map((m) => Number(m[1]));

/** The issues a pull request says it belongs to. A comment of the template is matched first and names none. */
function belongsTo(body) {
  const member = /<!--[\s\S]*?-->|\b(?:refs?|fix(?:es|ed)?|closes?|closed|resolves?|resolved|part of):?\s+(#\d+(?:(?:\s*,\s*|\s+and\s+)#\d+)*)/gi;

  return new Set([...(body ?? '').matchAll(member)].flatMap((m) => numbers(m[1] ?? '')));
}

/** release-please's own pull request repeats the texts of others. */
const isRelease = (title) => /^chore\(main\): release\b/.test(title ?? '');

/**
 * The pull requests since the newest tag of each line that STANDS on main; the manifest may name one that is not cut yet. A line that
 * was never released has no such tag, and is named: where its first release begins cannot be known here.
 */
function pullsWaiting(repo) {
  const config = JSON.parse(fs.readFileSync(path.join(repo, 'release-please-config.json'), 'utf8'));
  const [found, unreleased] = [new Set(), []];
  for (const [folder, { component }] of Object.entries(config.packages ?? {})) {
    const [tag] = git(repo, ['tag', '--list', `${component}-v[0-9]*`, '--merged', 'HEAD', '--sort=-v:refname']).split('\n');
    if (!tag) {
      unreleased.push(component);
    }
    const subjects = tag ? git(repo, ['log', '--first-parent', '--format=%s', `refs/tags/${tag}..HEAD`, '--', `${folder}/`]).split('\n') : [];
    for (const subject of subjects) {
      const number = /\(#(\d+)\)$/.exec(subject)?.[1];
      if (number && !isRelease(subject)) {
        found.add(Number(number));
      }
    }
  }

  return { waiting: [...found], unreleased };
}

/** One answer of GitHub and the address of its next page. The token goes to the API's own origin only. */
async function ask(url) {
  if (new URL(url).origin !== new URL(API).origin) {
    throw new Error('a next page at another address');
  }
  const token = process.env.GITHUB_TOKEN;
  const answer = await fetch(url, {
    headers: { accept: 'application/vnd.github+json', ...(token ? { authorization: `Bearer ${token}` } : {}) },
    signal: AbortSignal.any([ALL_TIME, AbortSignal.timeout(REQUEST_TIMEOUT_MS)]),
  });
  if (!answer.ok) {
    throw new Error(`GitHub answered ${answer.status}`);
  }

  return { value: await answer.json(), next: /<([^>]+)>;\s*rel="next"/.exec(answer.headers.get('link') ?? '')?.[1] };
}

const one = async (route) => (await ask(`${API}/repos/${REPOSITORY}/${route}`)).value;

/** EVERY page: a list read in part would make a large feature look small. */
async function all(route) {
  const items = [];
  for (let url = `${API}/repos/${REPOSITORY}/${route}?per_page=100`; url;) {
    const page = await ask(url);
    items.push(...page.value);
    url = page.next;
  }

  return items;
}

/** Runs a few at a time, the next as soon as one ends, and keeps what failed beside what answered. */
async function each(items, work) {
  const done = [];
  const left = items.entries();
  await Promise.all(Array.from({ length: AT_ONCE }, async () => {
    for (const [at, item] of left) {
      done[at] = await work(item).then((value) => ({ item, value }), (failed) => ({ item, failed }));
    }
  }));

  return done;
}

/** The pull requests of an issue that are merged, from the other side: who refers to it. */
function mergedFor(issue, timeline) {
  return timeline
    .filter((event) => event.event === 'cross-referenced' && event.source?.issue?.pull_request?.merged_at)
    .map((event) => event.source.issue)
    .filter((pull) => pull.repository?.full_name === REPOSITORY && !isRelease(pull.title) && belongsTo(pull.body).has(issue))
    .map((pull) => pull.number);
}

/** The pull requests that a finished review of this issue named, one list for each line that counts. */
function reviewsIn(issue, comments) {
  const line = new RegExp(`^\`?coai feature review · #${issue} · (proceed|good_enough|not_reviewed|skipped by the settings) · PRs ((?:#\\d+ )+)· head [0-9a-f]+\`?\\s*$`, 'gm');

  return comments
    .filter((comment) => TRUSTED.has(comment.author_association))
    .flatMap((comment) => [...(comment.body ?? '').matchAll(line)].map((m) => ({ verdict: m[1], named: new Set(numbers(m[2])) })));
}

/** One issue: its pull requests and whether a review read all of them. Undefined for a number that is a pull request. */
async function feature(issue, waiting) {
  if ((await one(`issues/${issue}`)).pull_request) {
    return undefined;
  }
  const [timeline, comments] = await Promise.all([all(`issues/${issue}/timeline`), all(`issues/${issue}/comments`)]);
  const pulls = [...new Set([...waiting, ...mergedFor(issue, timeline)])].sort((a, b) => a - b);
  const reviews = reviewsIn(issue, comments);

  // The newest line that names all of them: the person's numbers may have changed since an older one.
  const whole = reviews.filter(({ named }) => pulls.every((pull) => named.has(pull))).at(-1);

  return { issue, pulls, seen: reviews.length > 0, verdict: whole?.verdict };
}

const list = (pulls) => pulls.map((pull) => `#${pull}`).join(' ');

/** What a line says about the whole feature, by its verdict. */
const SAID = {
  [BY_SETTINGS]: 'not reviewed as a whole, because your settings leave it out.',
  not_reviewed: 'a review of the whole feature ran and no reviewer answered. That is on record, and the review can be asked for again.',
};

function verdictOn({ issue, pulls, seen, verdict }) {
  const said = `Feature #${issue} (${list(pulls)})`;
  if (verdict) {
    return { said: `${said}: ${SAID[verdict] ?? 'reviewed as a whole.'}` };
  }
  if (pulls.length < LARGE) {
    return { said: `${said}: no review of the whole feature. That is normal below ${LARGE} pull requests, unless it has ${LARGE} stories or your settings ask for less.` };
  }

  return { warns: true, said: seen
    ? `${said}: its review did not read all of these pull requests. If the feature is finished, call review_feature with all of them and again: true, then put the new line on the issue.`
    : `${said}: no review of the whole feature. If it is finished, call review_feature with these pull requests and put its line on the issue.` };
}

const unread = (what, error) => ({ warns: true, said: `${what} could not be read whole (${error.message}), so a missing feature review may not be named here.` });

async function look(repo) {
  const { waiting, unreleased } = pullsWaiting(repo);
  const pulls = await each(waiting, (number) => one(`pulls/${number}`));
  const issues = new Map();
  for (const { item, value } of pulls) {
    for (const issue of belongsTo(value?.body)) {
      issues.set(issue, [...(issues.get(issue) ?? []), item]);
    }
  }
  const features = await each([...issues.keys()].sort((a, b) => a - b), (issue) => feature(issue, issues.get(issue)));

  return [
    ...unreleased.map((component) => ({ said: `${component} has no release tag yet, so nobody looked for its features. Check before its first release that each large one was reviewed.` })),
    ...pulls.filter((pull) => pull.failed).map((pull) => unread(`Pull request #${pull.item}`, pull.failed)),
    ...features.filter((one) => one.failed || one.value).map((one) => (one.failed ? unread(`Issue #${one.item}`, one.failed) : verdictOn(one.value))),
  ];
}

function say(lines) {
  for (const { warns, said } of lines) {
    console.log(warns ? `::warning title=Feature review::${said.replaceAll('%', '%25').replaceAll(/\s+/g, ' ')}` : said);
  }
  if (process.env.GITHUB_STEP_SUMMARY) {
    const text = lines.map(({ warns, said }) => `- ${warns ? '**Warning.** ' : ''}${said}\n`).join('');
    try {
      fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, `### Feature reviews\n${text || '- No feature waits for this release.\n'}`);
    } catch (error) {
      console.log(`The summary could not be written: ${error.message}`);
    }
  }
}

const argv = process.argv.slice(2);
try {
  say(await look(path.resolve(argv[0] === '--repo' && argv[1] ? argv[1] : process.cwd())));
} catch (error) {
  say([unread('The list of what waits for a release', error)]);
}
