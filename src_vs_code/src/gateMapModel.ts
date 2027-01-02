/**
 * What a stop of the map of the gates says of THIS person's settings (issue #1274): who is asked there, who is switched on and never is, and the
 * limits. The stops themselves are `shared/gate-map.json`. No import of `vscode`.
 */
import { rowName } from './catalogPicks';
import { CALLER_KINDS } from './consultSettings';
import { reviewsFeatures } from './featureGate';
import { GATE_MAP } from './gateMap.generated';
import type { StopKey } from './gateMapWords';
import { ARCHITECTURE_GATE_CODE, DESIGN_GATE_CODE, FEATURE_CODE, PLAN_CODE, RESULT_CODE, RESULT_DOCUMENT, type RoleBucket, TESTS_CODE } from './roles';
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

export interface StopFacts {
  readonly asked: readonly Asked[];
  readonly roles: readonly string[];
  /** Rows that are switched on and that this stop never asks. */
  readonly leftOut: readonly string[];
  /** Its role or its switch is off. */
  readonly off: boolean;
  readonly picker?: 'person' | 'models';
  /** How many rounds at most, and with how many open findings a role passes. */
  readonly rounds?: { readonly most: number; readonly open: number };
  readonly turns?: number;
  readonly questions?: number;
}

interface Serving {
  readonly roles: RoleBucket;
  readonly serves: (row: Vendor) => boolean;
}

const here = (row: Vendor): boolean => row.runtime !== 'remote';

/** Who serves each stage: `ProviderSettings.Reviews` of the server, said once more for the page. A Team server never reads tests, drawings or a feature. */
const SERVING: Readonly<Record<Exclude<StopKey, 'cons' | 'consask'>, Serving>> = {
  PlanReview: { roles: PLAN_CODE, serves: (row) => row.plan },
  ArchitectureGate: { roles: ARCHITECTURE_GATE_CODE, serves: (row) => row.plan && here(row) },
  DesignGate: { roles: DESIGN_GATE_CODE, serves: (row) => row.plan && here(row) },
  CodeReview: { roles: RESULT_CODE, serves: (row) => row.code },
  TestsReview: { roles: TESTS_CODE, serves: (row) => row.code && here(row) },
  FeatureReview: { roles: FEATURE_CODE, serves: reviewsFeatures },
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
  const { roles: bucket, serves } = SERVING[key];
  const roles = rolesOn(settings.roles, bucket, settings.roleEnabled);

  return {
    asked: [{ names: rows.filter(serves).map(rowName) }],
    roles: roles.map((role) => role.name ?? role.id),
    leftOut: rows.filter((row) => !here(row) && !serves(row)).map(rowName),
    off: roles.length === 0,
    ...pickerOf(key, settings),
    ...(ONE_ROUND.includes(key) ? {} : limitsOf(key, roles.map((role) => role.id), settings)),
  };
}

function pickerOf(key: StopKey, settings: CoaiSettings): Pick<StopFacts, 'picker'> {
  switch (key) {
    case 'ArchitectureGate': return { picker: settings.architectureGatePicker };
    case 'DesignGate': return { picker: settings.designGatePicker };
    default: return {};
  }
}

/** The widest of its roles: a stage goes on while one of them has a round left. */
function limitsOf(key: StopKey, roles: readonly string[], settings: CoaiSettings): Pick<StopFacts, 'rounds'> {
  const widest = (of: Readonly<Record<string, number>>): number => Math.max(0, ...roles.map((role) => of[role] ?? 0));
  const rounds = widest(settings.rounds);

  return roles.length === 0 ? {} : { rounds: { most: key === 'FeatureReview' ? Math.min(rounds, FEATURE_ROUNDS) : rounds, open: widest(settings.thresholds) } };
}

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
