/**
 * The manual tests (issue #1264): the checks that only a person can do, in rounds. This module holds what `coai-mcp` says of them: the rows of the listing, one round
 * (`--manual-tests-json`), and the words of the three calls. It draws nothing and runs nothing.
 */
import { GATE_LANGUAGES, type GateLanguage } from './gateLanguage';

export type ManualKind = 'before' | 'after';

/** What the person can answer. `open` is no answer. */
export const MANUAL_ANSWERS = ['passed', 'failed', 'skipped', 'cannot_run', 'automate'] as const;
export type ManualAnswerWord = (typeof MANUAL_ANSWERS)[number];

/** With one of these a round may be sent while other tests are open: the work goes back to the agent. */
const ENDS: readonly string[] = ['failed', 'cannot_run', 'automate'];
export const endsTheRound = (answer: string): boolean => ENDS.includes(answer);

/** What a row of the listing says more when its gate is `manual`. */
export interface ManualRowPart {
  readonly record: string;
  readonly kind: ManualKind;
  readonly round: number;
  readonly tests: number;
  readonly version?: string;
  /** How many tests got each answer, of a sent round. */
  readonly answers?: Readonly<Record<string, number>>;
  readonly replaceReason?: string;
}

/** Work with checks that stand in no round: for after a release, or left open when the agent closed it. */
export interface ManualFeature {
  readonly record: string;
  readonly repoName: string;
  readonly branch: string;
  readonly later: readonly string[];
  readonly open: readonly string[];
  readonly closed?: string;
  readonly closedAt?: string;
}

export interface ManualPicture {
  readonly n: number;
  readonly text: string;
}

export interface ManualEarlier {
  readonly fileId: string;
  readonly round: number;
  readonly words: string;
  readonly images: readonly ManualPicture[];
}

export interface ManualTest {
  readonly id: string;
  readonly title: string;
  readonly affects: string;
  readonly where: string;
  readonly steps: readonly string[];
  readonly expect: string;
  readonly failure: string;
  readonly whyHuman: string;
  readonly whyNotBefore: string;
  readonly changed: string;
  readonly again: string;
  readonly earlier?: ManualEarlier;
  /** A reviewer's objection that the agent declined, and its reason. */
  readonly remark?: { readonly reviewer: string; readonly agent: string };
}

export interface ManualAnswer {
  readonly id: string;
  readonly answer: string;
  readonly words: string;
  readonly images: readonly ManualPicture[];
}

export interface ManualRoundName {
  readonly fileId: string;
  readonly round: number;
  readonly kind: ManualKind;
}

/** One round as the page needs it. */
export interface ManualPage {
  readonly fileId: string;
  readonly sha256: string;
  /** `waiting` | `answered` | `replaced` | `closed`. */
  readonly state: string;
  readonly kind: ManualKind;
  readonly round: number;
  readonly language: GateLanguage;
  readonly repoName: string;
  readonly repo: string;
  readonly branch: string;
  readonly title: string;
  readonly problem: string;
  /** The address of the issue; empty without one. */
  readonly issue: string;
  readonly noIssue: string;
  readonly build: { readonly where: string; readonly verify: string; readonly prepare: string };
  readonly commit: string;
  readonly version: string;
  readonly releaseNote: string;
  readonly overLimit: string;
  readonly tests: readonly ManualTest[];
  readonly done: readonly { readonly title: string; readonly answer: string }[];
  readonly later: readonly string[];
  readonly rounds: readonly ManualRoundName[];
  readonly sent: string;
  readonly answers: readonly ManualAnswer[];
  readonly replacedBy: string;
}

type Raw = Readonly<Record<string, unknown>>;
const isRecord = (value: unknown): value is Raw => typeof value === 'object' && value !== null && !Array.isArray(value);
const rec = (value: unknown): Raw => (isRecord(value) ? value : {});
const text = (value: unknown): string => (typeof value === 'string' ? value : '');
const list = (value: unknown): readonly unknown[] => (Array.isArray(value) ? value : []);
const texts = (value: unknown): readonly string[] => list(value).filter((one): one is string => typeof one === 'string');
const count = (value: unknown): number => (Number.isInteger(value) ? Number(value) : 0);
const kindOf = (value: unknown): ManualKind => (value === 'after' ? 'after' : 'before');
/** An optional text: there only when the server wrote one. */
const maybe = <K extends string>(key: K, value: unknown): Partial<Record<K, string>> => (text(value) === '' ? {} : { [key]: value } as Record<K, string>);

const SHA = /^[0-9a-f]{64}$/;
const ISSUE = /^https:\/\/[A-Za-z0-9.-]+(?:\/[A-Za-z0-9._-]+)+\/issues\/\d+$/;

function countsOf(raw: unknown): { readonly answers?: Readonly<Record<string, number>> } {
  return isRecord(raw) ? { answers: Object.fromEntries(Object.entries(raw).map(([answer, n]) => [answer, count(n)])) } : {};
}

/** The part of a listing's row, or nothing when it is no row of manual tests. */
export function manualPartOf(raw: unknown): ManualRowPart | undefined {
  const said = rec(raw);

  return text(said['record']) === '' ? undefined : {
    record: text(said['record']), kind: kindOf(said['kind']), round: count(said['round']), tests: count(said['tests']),
    ...maybe('version', said['version']), ...maybe('replaceReason', said['replaceReason']), ...countsOf(said['answers']),
  };
}

/** The work of a listing that stands in no round. */
export const manualFeaturesOf = (raw: unknown): readonly ManualFeature[] => list(raw).filter(isRecord).map((one) => ({
  record: text(one['record']), repoName: text(one['repoName']), branch: text(one['branch']), later: texts(one['later']), open: texts(one['open']),
  ...maybe('closed', one['closed']), ...maybe('closedAt', one['closedAt']),
}));

const picturesOf = (raw: unknown): readonly ManualPicture[] => list(raw).map(rec).filter((one) => count(one['n']) > 0).map((one) => ({ n: count(one['n']), text: text(one['text']) }));

function earlierOf(raw: unknown): { readonly earlier?: ManualEarlier } {
  return isRecord(raw) ? { earlier: { fileId: text(raw['fileId']), round: count(raw['round']), words: text(raw['words']), images: picturesOf(raw['images']) } } : {};
}

const remarkOf = (raw: unknown): Pick<ManualTest, 'remark'> => (isRecord(raw) ? { remark: { reviewer: text(raw['reviewer']), agent: text(raw['agent']) } } : {});

function testOf(raw: Raw): ManualTest {
  const check = rec(raw['check']);

  return {
    id: text(check['id']), title: text(check['title']), affects: text(check['affects']), where: text(check['where']), steps: texts(check['steps']), expect: text(check['expect']),
    failure: text(check['failure']), whyHuman: text(rec(check['whyHuman'])['text']), whyNotBefore: text(check['whyNotBefore']), changed: text(raw['changed']), again: text(raw['again']),
    ...earlierOf(raw['earlier']), ...remarkOf(raw['remark']),
  };
}

const answerOf = (one: Raw): ManualAnswer => ({ id: text(one['id']), answer: text(one['answer']), words: text(one['words']), images: picturesOf(one['images']) });

function pageOf(said: Raw): ManualPage {
  const file = rec(said['file']);
  const [build, release] = [rec(file['build']), rec(file['release'])];

  return {
    fileId: text(file['fileId']), sha256: text(said['sha256']), state: text(said['state']), kind: kindOf(file['kind']), round: count(file['round']),
    language: GATE_LANGUAGES.find((one) => one === file['language']) ?? 'en', repoName: text(said['repoName']), repo: text(file['repo']), branch: text(file['branch']),
    title: text(file['title']), problem: text(file['problem']), issue: ISSUE.test(text(file['issue'])) ? text(file['issue']) : '', noIssue: text(file['noIssue']),
    build: { where: text(build['where']), verify: text(build['verify']), prepare: text(build['prepare']) }, commit: text(file['commit']), version: text(release['version']),
    releaseNote: text(release['note']), overLimit: text(file['overLimit']), tests: list(file['tests']).map((one) => testOf(rec(one))),
    done: list(file['done']).map(rec).map((one) => ({ title: text(one['title']), answer: text(one['answer']) })), later: texts(file['later']),
    rounds: list(said['rounds']).map(rec).map((one) => ({ fileId: text(one['fileId']), round: count(one['round']), kind: kindOf(one['kind']) })),
    sent: text(said['sent']), answers: list(said['answers']).map(rec).map(answerOf), replacedBy: text(said['replacedBy']),
  };
}

const isWhole = (page: ManualPage): boolean => page.fileId !== '' && SHA.test(page.sha256) && page.tests.length > 0 && page.tests.every((one) => one.id !== '');

/** What `--manual-tests-json` printed, or nothing when it is no round. */
export function readManualPage(output: string): ManualPage | undefined {
  try {
    const page = pageOf(rec(JSON.parse(output)));

    return isWhole(page) ? page : undefined;
  } catch {
    return undefined;
  }
}

export const manualPageArgs = (fileId: string): readonly string[] => ['--manual-tests-json', '--file', fileId];
export const manualAnswerArgs = (page: ManualPage): readonly string[] => ['--manual-tests-answer', '--file', page.fileId, '--sha256', page.sha256, '--in', '-'];
export const manualImageArgs = (fileId: string, n: number): readonly string[] => ['--manual-tests-image', '--file', fileId, '--image', String(n)];
