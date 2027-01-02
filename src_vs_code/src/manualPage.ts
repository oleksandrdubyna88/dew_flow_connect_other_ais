/**
 * The page of one round of manual tests (issue #1264): step 0 says which build it is, then one step for each test, with its answer. The host draws it with the answers that were kept, so a page
 * that is written again loses nothing. Everything that the agent or the person wrote is escaped; no script but the page's own runs in it.
 */
import { escapeHtml } from './escapeHtml';
import { gateWhen } from './gatePanelWords';
import { bigPicture } from './gateNotePage';
import { MANUAL_SCRIPT } from './manualPageScript';
import { MANUAL_STYLE } from './manualPageStyle';
import { type ManualDraft, NO_ANSWER } from './manualDraft';
import { endsTheRound, MANUAL_ANSWERS, type ManualEarlier, type ManualPage, type ManualPicture, type ManualTest } from './manualTests';
import { type ManualWords, manualWords } from './manualWords';

export interface ManualPageInput {
  readonly nonce: string;
  readonly page: ManualPage;
  /** What was answered here and not sent. */
  readonly draft: ManualDraft;
  /** The side of the round when it is not this window's own. */
  readonly side?: string | undefined;
  /** The terminal session of the agent that asks; absent when it is not known. */
  readonly session?: string | undefined;
  readonly wide: boolean;
  /** Why this side takes no pictures, when it can never take one. */
  readonly noPictures?: string | undefined;
}

interface Drawn extends ManualPageInput {
  readonly words: ManualWords;
  readonly waits: boolean;
}

/** An answer as the page shows it: what is being written, or what was sent. */
interface Shown {
  readonly answer: string;
  readonly words: string;
  readonly pictures: readonly ManualPicture[];
}

/** Where a picture of another round goes on the page. */
export const earlierSlot = (earlier: ManualEarlier, n: number): string => `${earlier.fileId}/${n}`;

const shownAnswer = ({ page, draft }: Drawn, test: ManualTest): Shown => {
  const sent = page.answers.find((one) => one.id === test.id);

  return sent === undefined ? draft[test.id] ?? NO_ANSWER : { answer: sent.answer === 'open' ? '' : sent.answer, words: sent.words, pictures: sent.images };
};

const part = (title: string, body: string, style = ''): string => (body === '' ? '' : `<h3>${escapeHtml(title)}</h3><div class="said ${style}">${escapeHtml(body)}</div>`);
const boxed = (style: string, inside: string): string => (inside === '' ? '' : `<div class="${style}">${inside}</div>`);

const stateOf = (words: ManualWords, answer: string): string => (words as unknown as Readonly<Record<string, string>>)[answer === '' ? 'noAnswer' : answer] ?? answer;

// ---- the header

const kindPill = ({ page, words }: Drawn): string =>
  `<span class="pill ${page.kind}">${words[page.kind]}${page.version === '' ? '' : ` · ${escapeHtml(page.version)}`}</span>`;

const chips = (at: Drawn): string => at.page.tests.map((test, i) => `<span class="chip" data-of-test="${i + 1}" data-is="${escapeHtml(shownAnswer(at, test).answer)}" title="${escapeHtml(test.title)}">${i + 1}</span>`).join('');

/** Send, or what became of the round. */
function sending({ page, words }: Drawn): string {
  if (page.state === 'waiting') {
    return `<button type="button" id="send" disabled>${words.gate.send}</button>
  <button type="button" class="secondary" id="clear" title="${escapeHtml(words.clearTip)}">${words.clear}</button> <span id="said" class="small" role="status"></span>`;
  }

  return page.state === 'answered' ? `<span class="small" id="state" role="status">✓ ${words.sentBy} ${escapeHtml(gateWhen(page.sent, page.language))}</span>` : '';
}

function asker({ page, words, session }: Drawn): string {
  const { gate } = words;
  const [label, tip, off] = session === undefined ? [gate.noTerminal, gate.noTerminalTip, ' disabled'] : [`${gate.goTo} ${session}`, `${gate.goToTip}: ${session}`, ''];

  return `<button type="button" class="secondary" id="number" title="${escapeHtml(gate.number)}" aria-label="${escapeHtml(`${gate.number}: ${page.fileId}`)}">${escapeHtml(page.fileId)} ⧉</button>
  <button type="button" id="go" title="${escapeHtml(tip)}"${off}>&gt;_ ${escapeHtml(label)}</button>`;
}

const header = (at: Drawn): string => `<header class="bar">
  <h1 title="${escapeHtml(at.page.title)}">${escapeHtml(at.page.title)}</h1><span class="pill">${at.words.gate.manual}</span>${kindPill(at)}
  <span class="small">${at.words.answers}</span><span>${chips(at)}</span>
  ${sending(at)}
  <span class="gap"></span>${asker(at)}
</header>`;

/** The rounds of the work, and the ones after a release under their own name. */
function tabs({ page, words }: Drawn): string {
  const name = ({ kind, round }: ManualPage['rounds'][number]): string => (kind === 'after' ? `${words.after} · ${round}` : `${words.round} ${round}`);

  return page.rounds.map((one) => `<button type="button" class="tab" data-round="${escapeHtml(one.fileId)}"${one.fileId === page.fileId ? ' aria-current="true"' : ''}>${escapeHtml(name(one))}</button>`).join('');
}

/** The repository by its name; the folder of the checkout is only in the tooltip. */
function place({ page, words, side }: Drawn): string {
  const issue = page.issue === '' ? '' : ` · <a href="${escapeHtml(page.issue)}">issue #${escapeHtml(page.issue.slice(page.issue.lastIndexOf('/') + 1))}</a>`;

  return `<span class="small" id="place" title="${escapeHtml(page.repo)}">${escapeHtml([...(side === undefined ? [] : [side]), page.repoName].join(' · '))} · ${words.branch} ${escapeHtml(page.branch)}${issue}</span>`;
}

const width = ({ words, wide }: Drawn): string => `<span class="pair">${(['narrow', 'wide'] as const)
  .map((one) => `<button type="button" class="secondary" data-width="${one}" aria-pressed="${(one === 'wide') === wide}">${words[one]}</button>`).join('')}</span>`;

const NOTICES: Readonly<Record<string, 'replaced' | 'closed'>> = { replaced: 'replaced', closed: 'closed' };

function notice({ page, words }: Drawn): string {
  const said = NOTICES[page.state];
  const newer = page.replacedBy === '' ? '' : ` <button type="button" id="newer">${words.openNewer}</button>`;

  return said === undefined ? '' : `<div class="notice" role="status">${words[said]}${newer}</div>`;
}

// ---- the steps

const railButton = (step: number, title: string, mark: string): string => `<button type="button" data-to="${step}">${escapeHtml(title)}${mark}</button>`;

const firstStep = ({ page, words }: Drawn): string => (page.kind === 'after' ? words.findVersion : words.openBuild);

const folded = (title: string, rows: readonly string[]): string => (rows.length === 0 ? '' : `<details><summary class="small">${escapeHtml(title)}: ${rows.length}</summary>${rows.map((one) => `<div class="small">${escapeHtml(one)}</div>`).join('')}</details>`);

function rail(at: Drawn): string {
  const { page, words } = at;
  const tests = page.tests.map((test, i) => {
    const { answer } = shownAnswer(at, test);

    return railButton(i + 1, `${i + 1} · ${test.title}`, `<span class="small" data-of-test="${i + 1}" data-is="${escapeHtml(answer)}">${escapeHtml(stateOf(words, answer))}</span>`);
  });

  return `<nav class="rail">${railButton(0, firstStep(at), `<span class="small">${words.startHere}</span>`)}${tests.join('')}
${folded(words.alreadyDone, page.done.map((one) => `${one.title}: ${stateOf(words, one.answer)}`))}${folded(words.laterChecks, page.later)}</nav>`;
}

/** The feet of a step: one back, one on. The steps are the numbers from 0 to `last`. */
function foot({ words, waits }: Drawn, step: number, last: number): string {
  const back = step === 0 ? '' : `<button type="button" class="secondary" data-to="${step - 1}">◂ ${words.back}</button>`;
  const end = waits ? `<span class="small">${words.lastStep}</span>` : '';

  return `<div class="foot">${back}${step < last ? `<button type="button" data-to="${step + 1}">${words.next} ▸</button>` : end}</div>`;
}

const stepHtml = (at: Drawn, step: number, title: string, inside: string): string =>
  `<section class="step" data-step="${step}" hidden><div class="inside"><h2>${escapeHtml(title)}</h2>${inside}</div>${foot(at, step, at.page.tests.length)}</section>`;

/** Step 0: what the work is about, and the one build to look at. */
function buildStep(at: Drawn): string {
  const { page, words } = at;
  const command = page.build.prepare === '' ? '' : `<h3>${words.prepare}</h3><code>${escapeHtml(page.build.prepare)}</code><button type="button" class="secondary" id="copy">${words.copy}</button> <span id="copied" class="small" role="status"></span>`;

  return stepHtml(at, 0, firstStep(at), `${part(words.problem, page.problem)}${part(words.noIssue, page.noIssue)}${part(words.overLimit, page.overLimit)}
<div class="build ${page.kind}" style="margin-top:12px"><h3>${words.whichBuild}</h3><div class="said">${escapeHtml(page.build.where)}</div>${command}${part(words.verify, page.build.verify)}${part('', page.releaseNote)}
<div class="small">${escapeHtml(page.version === '' ? page.commit.slice(0, 9) : page.version)}</div></div>`);
}

function earlierBox({ words }: Drawn, earlier: ManualEarlier | undefined): string {
  if (earlier === undefined) {
    return '';
  }
  const pictures = earlier.images.map((one) => `<div class="picture"><div data-slot="${escapeHtml(earlierSlot(earlier, one.n))}">${words.gate.readingPicture}</div><div class="said small">${escapeHtml(one.text)}</div></div>`);

  return `<div class="was"><h3>${words.youWrote} ${earlier.round}</h3><div class="said">${escapeHtml(earlier.words)}</div>${pictures.join('')}</div>`;
}

function task(at: Drawn, test: ManualTest): string {
  const { words } = at;
  const remark = test.remark === undefined ? '' : `${part(words.reviewerDoubts, test.remark.reviewer)}${part(words.agentSays, test.remark.agent)}`;

  return `<div>${earlierBox(at, test.earlier)}${boxed('fixed', part(words.changed, test.changed))}${boxed('was', part(words.again, test.again))}
${boxed('whyafter', `${part(words.whyNotBefore, test.whyNotBefore)}${remark}`)}${part(words.affects, test.affects)}${part(words.where, test.where)}
<h3>${words.steps}</h3><ol>${test.steps.map((one) => `<li>${escapeHtml(one)}</li>`).join('')}</ol>
${part(words.expect, test.expect, 'good')}${part(words.failure, test.failure, 'bad')}${part(words.whyYou, test.whyHuman)}</div>`;
}

/** Under the buttons: what happens next with this answer. */
function nextLines({ page, words }: Drawn, answer: string): string {
  const says: Readonly<Record<string, string>> = { '': words.chooseOne, passed: words.saysPassed, failed: page.kind === 'after' ? words.saysFailedAfter : words.saysFailed, skipped: words.saysSkipped,
    cannot_run: words.saysCannotRun, automate: words.saysAutomate };

  return Object.entries(says).map(([one, line]) => `<div class="small" data-says="${one}"${one === answer ? '' : ' hidden'}>${escapeHtml(line)}</div>`).join('');
}

const writing = ({ words, noPictures }: Drawn): string => (noPictures === undefined
  ? `<button type="button" class="secondary shot">${words.addShot}</button><input type="file" accept="image/png,image/jpeg,image/gif,image/webp" multiple hidden>`
  : `<button type="button" class="secondary shot" hidden></button><input type="file" hidden><div class="small">${escapeHtml(noPictures)}</div>`);

const hintOf = ({ words, noPictures }: Drawn): string => escapeHtml(noPictures === undefined ? `${words.wordsHere} ${words.gate.addPicture}` : words.wordsHere);

/** What a round that waits has around the answer, and a sent one has not. */
const open = (at: Drawn, answer: string): { readonly off: string; readonly above: string; readonly hint: string; readonly below: string } => (at.waits
  ? { off: '', above: `${nextLines(at, answer)}<div class="small early" hidden>${at.words.sendNow}</div>`, hint: hintOf(at), below: writing(at) }
  : { off: ' disabled', above: '', hint: '', below: '' });

function answerBlock(at: Drawn, test: ManualTest, step: number): string {
  const { words } = at;
  const shown = shownAnswer(at, test);
  const { off, above, hint, below } = open(at, shown.answer);
  const buttons = MANUAL_ANSWERS.map((one) => `<button type="button" class="secondary" data-answer="${one}" aria-pressed="${one === shown.answer}"${off}>${words[one]}</button>`).join('');

  return `<div class="answer" data-test="${escapeHtml(test.id)}" data-of="${step}" data-is="${escapeHtml(shown.answer)}"><h3>${words.yourAnswer}</h3><div class="choices" role="group" aria-label="${words.yourAnswer}">${buttons}</div>
${above}<textarea rows="3" aria-label="${words.yourAnswer}" placeholder="${hint}"${off}>${escapeHtml(shown.words)}</textarea>${below}<div class="pictures"></div></div>`;
}

const testStep = (at: Drawn, test: ManualTest, step: number): string => stepHtml(at, step, `${step} · ${test.title}`, `<div class="two">${task(at, test)}${answerBlock(at, test, step)}</div>`);

// ---- the page

/** Whether the host has pictures to give this page: of its answers, or of what the person said in an earlier round. */
export const hasPictures = (at: Pick<ManualPageInput, 'page' | 'draft'>): boolean =>
  [...at.page.answers.flatMap((one) => one.images), ...at.page.tests.flatMap((one) => one.earlier?.images ?? []), ...Object.values(at.draft).flatMap((one) => one.pictures)].length > 0;

/** The words that the script writes itself. */
function scriptWords({ words, noPictures }: Drawn): string {
  const { picture, pictureWords, openPicture, pictureGone, readingPicture, notPicture, tooLarge, sending: sendingWord } = words.gate;
  const { takeAway, tooManyHere, needsWords, copied, notCopied, notKept } = words;
  const states = Object.fromEntries(['', ...MANUAL_ANSWERS].map((one) => [one, stateOf(words, one)]));

  return escapeHtml(JSON.stringify({ picture, pictureWords, openPicture, pictureGone, readingPicture, notPicture, tooLarge, sending: sendingWord, takeAway, tooManyHere, needsWords, copied, notCopied, notKept, noPictures, states }));
}

/** A round that is shown because its answers were sent opens on its first test; one that waits, on the build. */
const first = ({ waits }: Drawn): string => (waits ? '0' : '1');

export function manualPageHtml(input: ManualPageInput): string {
  const { page, nonce } = input;
  const at: Drawn = { ...input, words: manualWords(page.language), waits: page.state === 'waiting' };

  return `<!DOCTYPE html>
<html lang="${page.language}">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'nonce-${nonce}'; style-src 'unsafe-inline'; img-src data:;">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${escapeHtml(page.title)}</title>
<style>
${MANUAL_STYLE}</style>
</head>
<body class="${input.wide ? 'wide' : 'narrow'}" data-file="${escapeHtml(page.fileId)}" data-first="${first(at)}" data-words="${scriptWords(at)}" data-ends="${escapeHtml(JSON.stringify(MANUAL_ANSWERS.filter(endsTheRound)))}"${hasPictures(input) ? ' data-pictures' : ''}>
${header(at)}
<div><div class="bar">${tabs(at)}${place(at)}<span class="gap"></span>${width(at)}</div>${notice(at)}</div>
<div class="guide">${rail(at)}<main>${buildStep(at)}${page.tests.map((test, i) => testStep(at, test, i + 1)).join('')}${bigPicture(at.words.gate)}</main></div>
<script nonce="${nonce}">
${MANUAL_SCRIPT}</script>
</body>
</html>`;
}
