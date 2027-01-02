/**
 * What the Consultations tab is of now: its period and the work or the step that was pressed (issue #1266).
 *
 * <p>coai-mcp counts, over the period, in its own database: the page holds the newest rows only, so it cannot count them itself. The period and the choice live here and not in the page, so a repaint keeps them. No import of
 * `vscode`.</p>
 */
import { type ConsultCall, type ConsultStats, OTHER_STEPS, WORK_STEPS } from './consultStats';
import { DEFAULT_PERIOD, type LogPeriod, sinceOf } from './logPeriod';
import type { DbLog } from './roundsDb';

/** The work and the step of the list; an empty word is any of them. */
export interface ConsultChoice {
  readonly work: string;
  readonly step: string;
}

export const ALL_CALLS: ConsultChoice = { work: '', step: '' };
const STEPS: readonly string[] = ['', ...[...WORK_STEPS, ...OTHER_STEPS].map((one) => one.id)];

/** A choice as a press carries it, `<work>|<step>`. */
export const choiceId = ({ work, step }: ConsultChoice): string => `${work}|${step}`;

/** The choice of a press, or nothing when it is not one: both words go into the command line of `coai-mcp`. */
export function choiceOf(id: string): ConsultChoice | undefined {
  if (id === choiceId(ALL_CALLS)) {
    return ALL_CALLS;
  }
  const words = /^([A-Za-z0-9]{0,64})\|([a-z_]*)$/.exec(id);

  return words !== null && STEPS.includes(words[2]!) ? { work: words[1]!, step: words[2]! } : undefined;
}

/** What the tab draws: the counted consultations, or why they could not be read. */
export type ConsultShown =
  | { readonly kind: 'stats'; readonly stats: ConsultStats; readonly period: LogPeriod; readonly choice: ConsultChoice }
  | { readonly kind: 'unread'; readonly why: string; readonly period: LogPeriod; readonly choice: ConsultChoice };

/** One more read of the log of a database: these words beside `--log --paged --limit 1`. */
export type ConsultRead = (token: string, since: string, words: readonly string[]) => Promise<DbLog | string>;

interface Asked {
  readonly log: DbLog;
  readonly token: string;
  readonly period: LogPeriod;
  readonly choice: ConsultChoice;
}

const SAME: readonly (keyof Asked)[] = ['log', 'token', 'period', 'choice'];
const flag = (name: string, value: string): readonly string[] => (value === '' ? [] : [name, value]);

export class ConsultTab {
  private period: LogPeriod = DEFAULT_PERIOD;
  private choice: ConsultChoice = ALL_CALLS;
  /** The database that the choice was made in. */
  private token = '';
  private last: { readonly asked: Asked; readonly shown: Promise<ConsultShown> } | undefined;
  private calls: readonly ConsultCall[] = [];

  constructor(private readonly read: ConsultRead, private readonly now: () => Date = () => new Date()) {}

  /** The page opened anew: it starts with today, and with nothing chosen. */
  reset(): void {
    this.setPeriod(DEFAULT_PERIOD);
    this.choice = ALL_CALLS;
  }

  setPeriod(period: LogPeriod): void {
    this.period = period;
  }

  /** A press on a work, a step or *Show all*, in the rows of the database `token`: a late press in the rows of another one is none. */
  choose(choice: ConsultChoice, token: string): void {
    if (token === this.token) {
      this.choice = choice;
    }
  }

  /** The calls that were drawn last: the press that records an outcome finds its consultation here. */
  drawnCalls(): readonly ConsultCall[] {
    return this.calls;
  }

  /**
   * What to draw for a log of the database `token`, or nothing for a server that does not count. `counted` is the period that the log itself was read over: with that one and no choice there is nothing more to read.
   */
  async shown(log: DbLog, token: string, counted: LogPeriod): Promise<ConsultShown | undefined> {
    this.choice = token === this.token ? this.choice : ALL_CALLS;
    this.token = token;
    if (log.consultStats === undefined) {
      this.calls = [];

      return undefined;
    }
    const asked: Asked = { log, token, period: this.period, choice: this.choice };
    const shown = await this.once(asked, log.consultStats, counted);
    if (this.movedOn(asked)) {
      return this.shown(log, token, counted); // another press came meanwhile: its answer is the one to draw
    }
    this.keepCalls(asked, shown);

    return shown;
  }

  private keepCalls({ token }: Asked, shown: ConsultShown): void {
    if (token === this.token) {
      this.calls = shown.kind === 'stats' ? shown.stats.calls : [];
    }
  }

  private movedOn({ token, period, choice }: Asked): boolean {
    return token === this.token && (period !== this.period || choice !== this.choice);
  }

  /** One read for one log: the page is drawn many times from the same one. What could not be read is asked again. */
  private once(asked: Asked, stats: ConsultStats, counted: LogPeriod): Promise<ConsultShown> {
    const { last } = this;
    if (last !== undefined && SAME.every((one) => last.asked[one] === asked[one])) {
      return last.shown;
    }
    const shown = this.ask(asked, stats, counted);
    this.last = { asked, shown };
    void shown.then(({ kind }) => { this.last = kind === 'unread' && this.last?.shown === shown ? undefined : this.last; });

    return shown;
  }

  private async ask({ token, period, choice }: Asked, stats: ConsultStats, counted: LogPeriod): Promise<ConsultShown> {
    if (period === counted && choice === ALL_CALLS) {
      return { kind: 'stats', stats, period, choice };
    }
    const answer = await this.read(token, sinceOf(period, this.now()), [...flag('--calls-work', choice.work), ...flag('--calls-step', choice.step)])
      .catch((error: unknown) => String(error));

    return { ...readOf(answer), period, choice };
  }
}

function readOf(answer: DbLog | string): { readonly kind: 'stats'; readonly stats: ConsultStats } | { readonly kind: 'unread'; readonly why: string } {
  if (typeof answer === 'string') {
    return { kind: 'unread', why: answer };
  }

  return answer.consultStats === undefined ? { kind: 'unread', why: 'its answer could not be read' } : { kind: 'stats', stats: answer.consultStats };
}
