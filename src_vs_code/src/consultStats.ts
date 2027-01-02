/**
 * The consultations of a period as coai-mcp counted them (issue #1266): how many on each step, the works with what each step owed, who answered, and the calls themselves.
 *
 * <p>Read from `--log`'s `consultStats`. A server from before it sends none, and then there is none here: the page is as it was. A number that is not in the answer is not a zero, so the ones that may be missing are
 * `undefined`.</p>
 */

/** The steps of a work, in their order, as the table has its columns. */
export const WORK_STEPS: readonly { readonly id: string; readonly label: string }[] = [
  { id: 'before_plan', label: 'Before the plan' },
  { id: 'after_plan', label: 'After the plan' },
  { id: 'gate_architecture', label: 'Architecture gate' },
  { id: 'gate_design', label: 'Design gate' },
  { id: 'gate_manual', label: 'Manual test gate' },
  { id: 'code', label: 'Writing code' },
  { id: 'tests', label: 'Tests' },
];

/** What belongs to no step of a work. */
export const OTHER_STEPS: readonly { readonly id: string; readonly label: string }[] = [
  { id: 'other', label: 'Documents, features, no task' },
  { id: 'before_version', label: 'Before this version' },
];

/** The words for a step; one that this build does not know is shown as the server wrote it. */
export const stepSaid = (step: string): string => [...WORK_STEPS, ...OTHER_STEPS].find((one) => one.id === step)?.label ?? step.replace(/_/g, ' ');

export interface StepCount {
  readonly step: string;
  readonly cons: number;
  readonly mandatory: number;
  readonly partly: number;
  readonly nobody: number;
  /** Stopped or held back before anybody could answer. */
  readonly notCounted: number;
  readonly consask: number;
  /** What the step owed and got: `answered`, `partly`, `not_answered`, `not_yet`, `not_needed`, or nothing when coai cannot say. */
  readonly duty: string;
}

export interface ConsultWork {
  /** A short word for the repository and the branch: it can be sent to any side, and a path cannot. */
  readonly key: string;
  readonly repo: string;
  readonly repoPath: string;
  readonly branch: string;
  readonly cells: readonly StepCount[];
}

export interface ReasonCount {
  readonly why: string;
  readonly count: number;
}

export interface ConsultantCount {
  readonly consultant: string;
  readonly model: string;
  readonly asked: number;
  readonly answered: number;
  readonly refused: number;
  readonly refusedWhy: readonly ReasonCount[];
  readonly failed: number;
  readonly failedWhy: readonly ReasonCount[];
  readonly checks: number | undefined;
  readonly checksFailed: number | undefined;
}

export interface ConsultAnswer {
  readonly consultant: string;
  readonly model: string;
  readonly outcome: string;
  readonly reason: string;
  readonly sinceUtc: string;
  readonly resetUtc: string;
  readonly tokensIn: number | undefined;
  readonly tokensOut: number | undefined;
  readonly costUsd: number | undefined;
  readonly advice: string;
}

/** One call of `cons` or `consask`, with everybody it asked. */
export interface ConsultCall {
  readonly id: string;
  readonly tool: string;
  readonly step: string;
  readonly mandatory: boolean;
  readonly repoPath: string;
  readonly repo: string;
  readonly branch: string;
  readonly callerKind: string;
  readonly startedUtc: string;
  readonly endedUtc: string;
  readonly problem: string;
  readonly outcome: string;
  readonly outcomeBy: string;
  /** What `--close-consultation` takes; nothing for `consask`. */
  readonly consultationId: string;
  readonly turn: number | undefined;
  readonly kind: string;
  readonly plan: string;
  readonly epics: string;
  readonly consultants: readonly ConsultAnswer[];
}

export interface ConsultStats {
  readonly steps: readonly StepCount[];
  readonly works: readonly ConsultWork[];
  readonly worksTotal: number;
  readonly consultants: readonly ConsultantCount[];
  /** The newest of the period, or of the work and the step that were chosen. */
  readonly calls: readonly ConsultCall[];
  readonly callsTotal: number;
}

type Fields = Readonly<Record<string, unknown>>;

const fields = (value: unknown): Fields => (typeof value === 'object' && value !== null ? value as Fields : {});
const list = <T>(value: unknown, read: (one: Fields) => T): readonly T[] => (Array.isArray(value) ? value.map((one) => read(fields(one))) : []);
const text = (value: unknown): string => (typeof value === 'string' ? value : '');
const known = (value: unknown): number | undefined => (typeof value === 'number' && Number.isFinite(value) ? value : undefined);
const count = (value: unknown): number => known(value) ?? 0;

/** The object of a `--log` answer, or nothing when that server does not count. */
export function consultStatsOf(raw: unknown): ConsultStats | undefined {
  const one = fields(raw);

  return Array.isArray(one['steps']) && Array.isArray(one['works']) ? counted(one) : undefined;
}

function counted(one: Fields): ConsultStats {
  const works = list(one['works'], workOf);
  const calls = list(one['calls'], callOf);

  return {
    steps: list(one['steps'], stepOf),
    works,
    worksTotal: known(one['worksTotal']) ?? works.length,
    consultants: list(one['consultants'], consultantOf),
    calls,
    callsTotal: known(one['callsTotal']) ?? calls.length,
  };
}

const stepOf = (one: Fields): StepCount => ({
  step: text(one['step']), cons: count(one['cons']), mandatory: count(one['mandatory']), partly: count(one['partly']), nobody: count(one['nobody']), notCounted: count(one['notCounted']), consask: count(one['consask']), duty: text(one['duty']),
});

const workOf = (one: Fields): ConsultWork => ({
  key: text(one['key']), repo: text(one['repo']), repoPath: text(one['repoPath']), branch: text(one['branch']), cells: list(one['cells'], stepOf),
});

const reasonOf = (one: Fields): ReasonCount => ({ why: text(one['why']), count: count(one['count']) });

const consultantOf = (one: Fields): ConsultantCount => ({
  consultant: text(one['consultant']),
  model: text(one['model']),
  asked: count(one['asked']),
  answered: count(one['answered']),
  refused: count(one['refused']),
  refusedWhy: list(one['refusedWhy'], reasonOf),
  failed: count(one['failed']),
  failedWhy: list(one['failedWhy'], reasonOf),
  checks: known(one['checks']),
  checksFailed: known(one['checksFailed']),
});

const answerOf = (one: Fields): ConsultAnswer => ({
  consultant: text(one['consultant']),
  model: text(one['model']),
  outcome: text(one['outcome']),
  reason: text(one['reason']),
  sinceUtc: text(one['sinceUtc']),
  resetUtc: text(one['resetUtc']),
  tokensIn: known(one['tokensIn']),
  tokensOut: known(one['tokensOut']),
  costUsd: known(one['costUsd']),
  advice: text(one['advice']),
});

const callOf = (one: Fields): ConsultCall => ({
  id: text(one['id']),
  tool: text(one['tool']),
  step: text(one['step']),
  mandatory: one['mandatory'] === true,
  repoPath: text(one['repoPath']),
  repo: text(one['repo']),
  branch: text(one['branch']),
  callerKind: text(one['callerKind']),
  startedUtc: text(one['startedUtc']),
  endedUtc: text(one['endedUtc']),
  problem: text(one['problem']),
  outcome: text(one['outcome']),
  outcomeBy: text(one['outcomeBy']),
  consultationId: text(one['consultationId']),
  turn: known(one['turn']),
  kind: text(one['kind']),
  plan: text(one['plan']),
  epics: text(one['epics']),
  consultants: list(one['consultants'], answerOf),
});
