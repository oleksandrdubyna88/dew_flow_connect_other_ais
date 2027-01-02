/**
 * What a stop of the map of the gates says of THIS person's settings (issue #1274): who is asked there, who is switched on and never is, and the
 * limits. The stops themselves are `shared/gate-map.json`. No import of `vscode`.
 */
import { rowName } from './catalogPicks';
import { CALLER_KINDS } from './consultSettings';
import { GATE_MAP } from './gateMap.generated';
import type { StopKey } from './gateMapWords';
import { ARCHITECTURE_GATE_CODE, DESIGN_GATE_CODE, FEATURE_CODE, PLAN_CODE, RESULT_CODE, RESULT_DOCUMENT, type RoleBucket, type RoleRow, TESTS_CODE } from './roles';
import { rolesOn } from './rolesSwitch';
import type { CoaiSettings } from './settingsShape';
import { reviewsDocuments, type Vendor } from './vendors';

export type Stop = (typeof GATE_MAP)['stops'][number];
export const STOPS: readonly Stop[] = GATE_MAP.stops;

/** The names that are asked: for `cons` one row for each kind of agent that asks, else one row. */
export interface Asked {
  readonly by?: string;
  readonly names: readonly string[];
}

export interface RoleLimits {
  readonly roles: readonly string[];
  readonly most: number;
  readonly open: number;
}

export interface StopFacts {
  readonly asked: readonly Asked[];
  readonly roles: readonly string[];
  /** Rows that are switched on for this kind of work, and that this stop never asks because they are on a Team server. */
  readonly leftOut: readonly string[];
  /** Its role or its switch is off. */
  readonly off: boolean;
  readonly picker?: 'person' | 'models';
  /** How many rounds at most, and with how many open findings a role passes: one entry for the roles that have the same. */
  readonly rounds?: readonly RoleLimits[];
  readonly turns?: number;
  readonly questions?: number;
}

interface Serving {
  readonly roles: RoleBucket;
  readonly serves: (row: Vendor) => boolean;
  /** A Team server never does this, whatever its row says. */
  readonly onlyHere?: true;
}

const here = (row: Vendor): boolean => row.runtime !== 'remote';

/** Who serves each stage: `ProviderSettings.Reviews` of the server, said once more for the page. A Team server never reads tests, drawings or a feature. */
const SERVING: Readonly<Record<Exclude<StopKey, 'cons' | 'consask'>, Serving>> = {
  PlanReview: { roles: PLAN_CODE, serves: (row) => row.plan },
  ArchitectureGate: { roles: ARCHITECTURE_GATE_CODE, serves: (row) => row.plan, onlyHere: true },
  DesignGate: { roles: DESIGN_GATE_CODE, serves: (row) => row.plan, onlyHere: true },
  CodeReview: { roles: RESULT_CODE, serves: (row) => row.code },
  TestsReview: { roles: TESTS_CODE, serves: (row) => row.code, onlyHere: true },
  FeatureReview: { roles: FEATURE_CODE, serves: (row) => row.feature === true, onlyHere: true },
  DocumentReview: { roles: RESULT_DOCUMENT, serves: reviewsDocuments },
};

/** A feature is read twice at most, whatever the setting says. */
const FEATURE_ROUNDS = 2;
const ONE_ROUND: readonly StopKey[] = ['ArchitectureGate', 'DesignGate'];

export interface MapSettings {
  readonly settings: CoaiSettings;
  readonly vendors: readonly Vendor[];
}

export function factsOf(key: StopKey, { settings, vendors }: MapSettings): StopFacts {
  switch (key) {
    case 'cons': return consultFacts(settings, vendors);
    case 'consask': return questionFacts(settings, vendors);
    default: return stageFacts(key, settings, vendors.filter((row) => row.enabled));
  }
}

function stageFacts(key: Exclude<StopKey, 'cons' | 'consask'>, settings: CoaiSettings, rows: readonly Vendor[]): StopFacts {
  const { roles: bucket, serves, onlyHere } = SERVING[key];
  const on = rows.filter(serves);
  const isAsked = (row: Vendor): boolean => onlyHere !== true || here(row);
  const roles = rolesOn(settings.roles, bucket, settings.roleEnabled);

  return {
    asked: [{ names: on.filter(isAsked).map(rowName) }],
    roles: roles.map((role) => role.name ?? role.id),
    leftOut: on.filter((row) => !isAsked(row)).map(rowName),
    off: roles.length === 0,
    ...pickerOf(key, settings),
    ...(ONE_ROUND.includes(key) ? {} : limitsOf(key, roles, settings)),
  };
}

function pickerOf(key: StopKey, settings: CoaiSettings): Pick<StopFacts, 'picker'> {
  switch (key) {
    case 'ArchitectureGate': return { picker: settings.architectureGatePicker };
    case 'DesignGate': return { picker: settings.designGatePicker };
    default: return {};
  }
}

/** Each role has limits of its own; roles with the same ones are said together. */
function limitsOf(key: StopKey, roles: readonly RoleRow[], settings: CoaiSettings): Pick<StopFacts, 'rounds'> {
  const same = new Map<string, RoleLimits>();
  for (const one of roles.map((role) => limitsOfRole(key, role, settings))) {
    const at = `${one.most} ${one.open}`;
    same.set(at, { ...one, roles: [...(same.get(at)?.roles ?? []), ...one.roles] });
  }

  return { rounds: [...same.values()] };
}

const limitsOfRole = (key: StopKey, { id, name }: RoleRow, { rounds, thresholds }: CoaiSettings): RoleLimits => {
  const cap = key === 'FeatureReview' ? FEATURE_ROUNDS : Number.POSITIVE_INFINITY;
  const [most, open] = [numberOf(rounds, id, 1), numberOf(thresholds, id, 0)];

  return { roles: [name ?? id], most: Math.min(most, cap), open };
};

/** A role that the settings say nothing of has one round, and every finding gates. */
const numberOf = (of: Readonly<Record<string, number>>, role: string, unsaid: number): number => of[role] ?? unsaid;

const nobody = { roles: [], leftOut: [] } as const;

/** A consultant names its row by id; a person knows the row by its name. */
const nameOf = (id: string, vendors: readonly Vendor[]): string => {
  const row = vendors.find((one) => one.id === id);

  return row === undefined ? id : rowName(row);
};

const consultFacts = ({ consult }: CoaiSettings, vendors: readonly Vendor[]): StopFacts => ({
  ...nobody,
  asked: CALLER_KINDS.map(({ id, label }) => ({ by: label, names: [...new Set((consult.byCaller[id] ?? []).map((one) => nameOf(one.vendor, vendors)))] })),
  off: !consult.enabled,
  turns: consult.turns,
});

const questionFacts = ({ qconsult }: CoaiSettings, vendors: readonly Vendor[]): StopFacts => ({
  ...nobody,
  asked: [{ names: qconsult.rows.filter((row) => row.enabled).map((row) => nameOf(row.vendor || row.id, vendors)) }],
  off: !qconsult.enabled,
  questions: qconsult.questionsPerSession,
});
