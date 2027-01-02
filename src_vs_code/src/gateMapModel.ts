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

const here = (row: Vendor): boolean => row.runtime !== 'remote';

/** The switch of a row that lets it do a stage's work; which one a stage reads is in the shared map, and the server's own test compares it. */
const SWITCH = {
  plan: (row: Vendor): boolean => row.plan,
  code: (row: Vendor): boolean => row.code,
  document: reviewsDocuments,
  feature: (row: Vendor): boolean => row.feature === true,
} as const;

type StageStop = Extract<Stop, { readonly kind: 'stage' }>;

const ROLES_OF: Readonly<Record<StageStop['key'], RoleBucket>> = {
  PlanReview: PLAN_CODE, ArchitectureGate: ARCHITECTURE_GATE_CODE, DesignGate: DESIGN_GATE_CODE, CodeReview: RESULT_CODE, TestsReview: TESTS_CODE, FeatureReview: FEATURE_CODE,
  DocumentReview: RESULT_DOCUMENT,
};

/** A feature is read twice at most, whatever the setting says. */
const FEATURE_ROUNDS = 2;
const ONE_ROUND: readonly StopKey[] = ['ArchitectureGate', 'DesignGate'];

export interface MapSettings {
  readonly settings: CoaiSettings;
  readonly vendors: readonly Vendor[];
}

export function factsOf(stop: Stop, { settings, vendors }: MapSettings): StopFacts {
  switch (stop.key) {
    case 'cons': return consultFacts(settings, vendors);
    case 'consask': return questionFacts(settings, vendors);
    case 'ManualTests': return ONLY_THE_PERSON;
    default: return stageFacts(stop, settings, vendors.filter((row) => row.enabled && SWITCH[stop.row](row)));
  }
}

function stageFacts(stop: StageStop, settings: CoaiSettings, on: readonly Vendor[]): StopFacts {
  const roles = rolesOn(settings.roles, ROLES_OF[stop.key], settings.roleEnabled);
  const isAsked = (row: Vendor): boolean => !('onlyHere' in stop) || here(row);

  return {
    asked: [{ names: on.filter(isAsked).map(rowName) }],
    roles: roles.map((role) => role.name ?? role.id),
    leftOut: on.filter((row) => !isAsked(row)).map(rowName),
    off: roles.length === 0,
    ...pickerOf(stop.key, settings),
    ...(ONE_ROUND.includes(stop.key) ? {} : limitsOf(stop.key, roles, settings)),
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
  const shipped = SHIPPED[key] ?? { most: 1, open: 5 };
  const [most, open] = [numberOf(rounds, id, shipped.most), numberOf(thresholds, id, shipped.open)];

  return { roles: [name ?? id], most: Math.min(most, cap), open };
};

/** What the server gives a role that the settings say nothing of, as one of the person's own: `SessionState.cs`, `ShippedDefault`. */
const SHIPPED: Partial<Record<StopKey, { readonly most: number; readonly open: number }>> = {
  PlanReview: { most: 1, open: 6 }, FeatureReview: { most: FEATURE_ROUNDS, open: 5 },
};
const numberOf = (of: Readonly<Record<string, number>>, role: string, unsaid: number): number => of[role] ?? unsaid;

const nobody = { roles: [], leftOut: [] } as const;

/** No model is asked, and no setting lets one: what an agent can check itself never comes here. */
const ONLY_THE_PERSON: StopFacts = { ...nobody, asked: [], off: false, picker: 'person' };

/** A consultant names its row by id; a person knows the row by its name. The resolved settings name the key of the row instead, which two rows can share. */
const nameOf = (id: string, vendors: readonly Vendor[]): string => {
  const row = vendors.find((one) => one.id === id);

  return row === undefined ? id : rowName(row);
};

const consultFacts = ({ consult }: CoaiSettings, vendors: readonly Vendor[]): StopFacts => ({
  ...nobody,
  asked: CALLER_KINDS.map(({ id, label }) => ({ by: label, names: [...new Set((consult.stored[id] ?? []).map((one) => nameOf(one.vendor, vendors)))] })),
  off: !consult.enabled,
  turns: consult.turns,
});

const questionFacts = ({ qconsult }: CoaiSettings, vendors: readonly Vendor[]): StopFacts => ({
  ...nobody,
  asked: [{ names: qconsult.rows.filter((row) => row.enabled).map((row) => nameOf(qconsult.catalogRows[row.id] ?? (row.vendor || row.id), vendors)) }],
  off: !qconsult.enabled,
  questions: qconsult.questionsPerSession,
});
