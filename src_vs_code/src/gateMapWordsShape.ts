/** What the words of the map of the gates are (issue #1274): {@link MapWords}, which every language has whole. */
import type { GATE_MAP } from './gateMap.generated';

export type StopKey = (typeof GATE_MAP)['stops'][number]['key'];

/** What a stop can end in, in the order of its card. Not all of them are verdicts: a person chooses, a model answers. */
export const ENDINGS = ['proceed', 'answered', 'chosen', 'passed', 'revise', 'neither', 'failed', 'cannot_run', 'automate', 'good_enough', 'not_reviewed', 'skipped', 'silent'] as const;
export type Ending = (typeof ENDINGS)[number];

export interface StopWords {
  readonly name: string;
  readonly when: string;
  readonly sees: string;
  readonly steps: readonly string[];
  readonly next: Partial<Readonly<Record<Ending, string>>>;
  /** A rule of this stop that no setting changes. */
  readonly rule?: string;
}

export interface MapWords {
  readonly title: string;
  readonly onward: string;
  readonly unapproved: string;
  readonly back: string;
  readonly skip: string;
  readonly you: string;
  readonly waitsForYou: string;
  readonly models: string;
  readonly theyChoose: string;
  readonly aside: string;
  readonly writing: string;
  readonly pullRequest: string;
  readonly release: string;
  readonly backTo: Partial<Readonly<Record<StopKey, string>>>;
  readonly codeAgain: string;
  /** A test of the person failed. */
  readonly manualAgain: string;
  readonly noArchitecture: string;
  readonly noDesign: string;
  readonly noFeature: string;
  /** No check needs the person. */
  readonly noManual: string;
  readonly who: string;
  readonly whatTheySee: string;
  readonly steps: string;
  readonly next: string;
  readonly limits: string;
  readonly use: string;
  readonly nobody: string;
  readonly leftOut: string;
  readonly off: string;
  readonly settings: string;
  readonly log: string;
  /** {0} rounds, {1} open findings. */
  readonly roundsNow: string;
  readonly turnsNow: string;
  readonly questionsNow: string;
  /** {0} times. */
  readonly times: string;
  readonly noRecord: string;
  readonly notTracked: string;
  readonly last: string;
  readonly skipped: string;
  readonly noCounts: string;
  readonly counting: string;
  /** {0} the database, {1} its folder. */
  readonly counted: string;
  readonly recount: string;
  readonly noServer: string;
  readonly oldServer: string;
  readonly late: string;
  readonly unread: string;
  readonly install: string;
  readonly stops: Readonly<Record<StopKey, StopWords>>;
}
