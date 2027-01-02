/** A place of the Review rounds page that another page leads to (issue #1274): a tab, a stage of the rounds, and the database to show. No import of `vscode`. */
import { STOPS } from './gateMapModel';
import { asRecord } from './catalogLaunch';
import { stageName } from './rounds';

export interface LogPlace {
  readonly tab: string;
  /** As the page names it: `code review`. */
  readonly stage?: string;
  readonly store?: string;
}

const TABS: readonly string[] = STOPS.map((stop) => stop.log.tab);
const STAGES: readonly string[] = STOPS.map((stop) => stop.key);

/** What `coai.showRounds` was called with. It can be called with anything, so what names no place is no place and the page opens as always. */
export function logPlaceOf(asked: unknown): LogPlace | undefined {
  const { tab, stage, store } = asRecord(asked);
  const [knownTab] = TABS.filter((one) => one === tab);
  const [knownStage] = STAGES.filter((one) => one === stage);

  return knownTab === undefined ? undefined : { tab: knownTab, ...(knownStage === undefined ? {} : { stage: stageName(knownStage) }), ...(typeof store === 'string' ? { store } : {}) };
}
