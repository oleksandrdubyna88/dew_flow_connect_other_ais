/**
 * The settings as a typed value, and how they travel to `coai-mcp`.
 *
 * <p>Pure and `vscode`-free: the extension half reads VS Code configuration into a plain object;
 * everything below decides what that MEANS — the defaults (one test per default, so drift from
 * the master plan's table is a red test) and the environment block the server actually reads.</p>
 *
 * <p><b>Settings reach the server as environment variables in the `mcpServers` block.</b> The MCP
 * client owns the server's process and its config file is static — so the copyable block is where
 * configuration crosses over, regenerated whenever the person copies it again.</p>
 */

import { BACKUP_SCHEDULE_DEFAULT, backupFolderHere } from './backupSettings';
import { DEFAULT_CONVENTIONS_SOURCE } from './conventionsDefault';
import { rowsOnTheWire } from './catalogRules';
import { catalogRowOnTheWire, consultantsEnv } from './consultantsWire';
import { DEFAULT_VENDORS, Vendor } from './vendors';
import { RowPriceLookup, vendorsEnv } from './vendorsWire';
import { RESULT_CODE, rolesFrom, type RoleRow } from './roles';
import { rolesOn } from './rolesSwitch';
import {
  ConsultSettings,
  DEFAULT_CONSULT,
  consultSettingsFrom,
  CONSULT_SETTINGS,
} from './consultSettings';
import { DEFAULT_QCONSULT, QCONSULT_SETTINGS, QconsultSettings, qconsultEnv, qconsultSettingsFrom } from './qconsultSettings';
import { ON_EXHAUSTED_CHOICES, type OnExhausted } from './onExhaustedPanel';
import { onExhaustedEnv } from './onExhaustedWire';
import { asFeatureReview, type FeatureReviewWhen, featureSizeOf, MOST } from './featureSize';
import { GATE_LANGUAGE_KEY, type GateLanguage, gateLanguageOf } from './gateLanguage';
import { GATE_PICKER_KEYS, type GatePicker, gatePickerOf } from './gatePicker';

export type { OnExhausted };

/** The five languages a person may be asked in. */
export type LanguageCode = 'en' | 'es' | 'de' | 'ru' | 'uk';

export const LANGUAGES: readonly { code: LanguageCode; label: string }[] = [
  { code: 'en', label: 'English' },
  { code: 'es', label: 'Español' },
  { code: 'de', label: 'Deutsch' },
  { code: 'ru', label: 'Русский' },
  { code: 'uk', label: 'Українська' },
];

/** Who does the translating when the AI did not write in that language. */
export const TRANSLATORS: readonly { id: string; label: string }[] = [
  { id: 'gemini', label: 'Gemini Flash (CLI)' },
  { id: 'claude', label: 'Claude, a small model (CLI)' },
  { id: 'codex', label: 'Codex, a mini model (CLI)' },
  { id: 'none', label: 'Nobody — always show the original' },
];

export interface TranslatorChoice {
  readonly provider: string;
  readonly model: string;
}

export interface CoaiSettings {
  /**
   * The plan stage's budget. Separate from the code stage's because a plan is a document and a
   * diff is not: two findings still open is a lot of doubt about a page of text, while three open
   * on a diff of a dozen files is an ordinary Tuesday. One number for both made the plan gate
   * strict and the code gate a permanent `call_human`.
   */
  /**
   * Rounds and threshold per ROLE, keyed by role id.
   *
   * <p>Per stage before this, and one number for both before that. Each step was the same
   * discovery: a budget shared by things that are not alike forces the cheapest of them to pay for
   * the most expensive. Architecture may be worth two passes with different lenses while
   * performance is worth one.</p>
   */
  readonly rounds: Readonly<Record<string, number>>;
  readonly thresholds: Readonly<Record<string, number>>;
  /**
   * Whether each CODE role takes part at all, keyed by role id.
   *
   * <p>Asked for on 2026-09-08: a checkbox on each of the four code-review boxes, and unticking one
   * means the role does not take part in the round — not a reviewer that runs and is then ignored.
   * Until this existed a role could only be kept out by lying to a control that means something
   * else, which also lost the number the person wants back when they turn it on again.</p>
   *
   * <p>Code roles only. `PlanCritique` is absent from this record and from the panel, because a
   * switch whose only setting turns the whole plan stage off is a different feature.</p>
   */
  readonly roleEnabled: Readonly<Record<string, boolean>>;

  /**
   * Which consultant each kind of CALLER gets when it is stuck, and the caps around a consultation.
   *
   * <p>Its own module (`consultSettings.ts`) rather than fields here, because the panel section and
   * the env block must read it through ONE function — the chat's four settings carry the same note
   * and the same reason. What differs is that these DO cross to the server: it decides which vendor
   * answers and it enforces the caps.</p>
   */
  readonly consult: ConsultSettings;

  /**
   * The question consultant — the models a question is put to before the person is asked
   * (S4). Its own module (`qconsultSettings.ts`) for the reason the two
   * above have one.
   */
  readonly qconsult: QconsultSettings;

  /**
   * Which local model a ranking pass over the collected corpus would use.
   *
   * <p>A SETTING rather than a field on the panel, for the reason the panel's own header gives:
   * settings are written to VS Code configuration, not to a place of our own, so a person who
   * prefers the Settings UI gets the same value and it survives a reload. It was a private field
   * for one commit, which meant the picker wrote to configuration and the panel read from a field
   * nothing assigned — so choosing a model did nothing at all. (Code round, four reviewers.)</p>
   */
  readonly bugzModel: string;

  /** Where collected pairs would be sent. Asked for in a dialog; stored here like any other. */
  readonly bugzServer: string;

  /**
   * The folder coai keeps Mistral Vibe's homes under (`coai-vh`, `coai-vibe`) — `COAI_CONSULTANT_HOMES` on the wire; empty is the
   * server's own default, the local application data. Short, local, made by the person, private to them (D8 of
   * the "vibe live round fixes" plan).
   */
  readonly vibeHomesDirectory: string;

  /**
   * How often the data folder is backed up — `COAI_BACKUP_SCHEDULE` on the wire: `off`, `daily` (the first check after 05:00) or
   * `every12h`. Kept as the WORD the person saved, whatever it is: the server refuses an unknown word and says so (the page shows its sentence), so an unknown one is carried and never read as `daily`.
   * Written only when it is not `daily`, the server's own default.
   */
  readonly backupSchedule: string;

  /**
   * The folder the backup goes to — `COAI_BACKUP_DIR` on the wire. Empty means no backup is made, whatever the schedule says. Always kept per side (`ALWAYS_PER_SIDE`): the same NAS is `V:\\` in a Windows
   * window and `/mnt/v` in a WSL one, and each side has its own data and so its own backup home.
   */
  readonly backupDirectory: string;

  /**
   * Whether a Kimi sign-in folder on network storage (nfs, cifs, sshfs …) may be used — `COAI_KIMI_ALLOW_NETWORK_SIGNIN` on the wire (DL6 and Q7 of
   * the "kimi and vibe on linux" plan). OFF by default: a Kimi on another machine that shares the folder can refresh the same rotating sign-in
   * and sign this one out, and coai cannot see it. Only a stored boolean `true` turns it on. Written only when ON, like every switch here.
   */
  readonly kimiAllowNetworkSignIn: boolean;

  /**
   * Where coai takes the shared conventions from — `COAI_CONVENTIONS_SOURCE` on the wire: a git URL (the latest `main`,
   * never a pin), an absolute local folder read as it is, or `off`. The server keeps a local copy in its data folder and
   * names it to agents (the `conventions` tool) and reviewers; the snippet's copy command fills the URL in. Written only
   * when it differs from the default public repository; an empty box is the default.
   */
  readonly conventionsSource: string;

  /**
   * Which finished features are reviewed as a whole (issue #1295): the large ones, every one or none, and for the large ones how many merged pull
   * requests or stories make one, each with its own tick. `featureSizeOf` turns the five into the server's two numbers.
   */
  readonly featureReview: FeatureReviewWhen;
  readonly featureCountPullRequests: boolean;
  readonly featureCountStories: boolean;
  readonly featureMinPullRequests: number;
  readonly featureMinStories: number;

  readonly onExhausted: OnExhausted;
  readonly maxConcurrency: number;
  readonly maxPerProvider: number;
  readonly reviewerTimeoutMinutes: number;
  /**
   * How long a whole ROUND may take, or 0 to derive it from the round's own shape.
   *
   * <p>Zero is the default and it is not laziness: a round runs `vendors × roles` reviewers through
   * the machine's cap, so it takes as many WAVES as that division needs and each wave can
   * legitimately last a whole reviewer timeout. Three vendors, four code roles and a cap of three
   * is four waves — forty minutes of entirely healthy work. A fixed number shipped in its place
   * would cancel real rounds on any machine with more vendors than whoever chose it.</p>
   */
  readonly roundTimeoutMinutes: number;
  readonly credsKey: string;
  /**
   * What a code reviewer is launched in: `none` (Fast — the diff alone) or `worktree` (Full).
   *
   * <p>Fast is the default because it was measured, not preferred: without a checkout every hosted
   * model found MORE useful defects at a fraction of the tokens, and three real defects surfaced
   * that no run with one reached.</p>
   */
  readonly codeWorkspace: string;
  /**
   * Who chooses at each gate (issue #1174): `person` (default, "Wait for me") or `models` ("Let the models pick"). The words are
   * `shared/gate-picker-vectors.json`'s, which the server reads too.
   */
  readonly designGatePicker: GatePicker;
  readonly architectureGatePicker: GatePicker;
  /** The language of the gate texts (issue #1248): the words of the pages, and what the agent writes in a variants file. */
  readonly gateLanguage: GateLanguage;

  /**
   * The review roles this person configured, as the rows `COAI_ROLES` carries.
   *
   * <p>Stored as the WIRE FORMAT rather than a panel-shaped model, so `envBlock` is a
   * `JSON.stringify` and nothing translates between the two halves — the arrangement
   * the "review roles become data" plan spent eight stories arriving at. Empty is the normal state
   * and emits no key at all: an installation that adds no role of its own runs the shipped five, in
   * the shipped order, with the shipped budgets.</p>
   */
  readonly roles: readonly RoleRow[];
}

// How a changed control is routed lives in its own module; re-exported so every importer keeps its path.
export { settingMessageFrom, settingWrite, type ControlKind, type SettingMessage, type SettingWrite } from './settingRoute';

/**
 * One role's entry changed inside a role-keyed record, with every other role kept.
 *
 * <p>A record, MERGED rather than replaced. Replacing it would drop the three roles the person did
 * not touch, and the symptom would be the one this shape was introduced to fix — a number that will
 * not stick — for three roles instead of one.</p>
 */
export function roleRecordUpdate(
  current: Readonly<Record<string, unknown>>,
  role: string,
  value: unknown,
): Record<string, unknown> {
  return { ...current, [role]: value };
}

/** The defaults, matching the master plan's configuration table — pinned by tests. */
export const DEFAULTS: CoaiSettings = {
  // The operator's own settings, after a day of running the gate on this repository's real work
  // (2026-09-07). One plan round rather than three: the second and third rounds re-raise what the
  // first found rather than finding more, which the round records show. Architecture keeps two
  // because its first round is the conventions pass and its second is the broad question — two
  // different questions, not the same one twice. The thresholds went UP because they had been set
  // where a real change could not pass: a plan round that regularly produces six findings and a
  // code role that produces five are not failures, and a gate that says they are gets ignored,
  // which is the one failure mode a gate cannot survive.
  // The two document roles take the same shipped numbers as a code role, because the server's
  // fallback does: `ShippedFor` asks whether the role's STAGE is the plan stage, and a document
  // role's stage is `result`. A different number here would be a panel showing one budget while
  // the server ran another, which is the whole thing this object exists to prevent.
  // The feature role takes `PanelConfig.FeatureDefault` — two rounds since S3.4, a CAP rather than a
  // promise: the server runs the second only for a reviewer failure, a blocking finding or the person's
  // request (D23). `panelServerDefaultsAgreement` reads that line of the C# rather than trusting this comment.
  // The tests role (issue #1136) takes the code default, as the server's fallback gives it.
  // The gates' roles (issue #1174) take the code default too: one round per variants file.
  rounds: { PlanCritique: 1, Conventions: 1, Architecture: 1, SecurityReliability: 1, UxDxPerformance: 1,
    DocumentReview: 1, DocumentSummary: 1, FeatureReview: 2, TestsReview: 1, ArchitectureVariants: 1, DesignVariants: 1 },
  thresholds: { PlanCritique: 6, Conventions: 5, Architecture: 5, SecurityReliability: 5, UxDxPerformance: 5,
    DocumentReview: 5, DocumentSummary: 5, FeatureReview: 5, TestsReview: 5, ArchitectureVariants: 5, DesignVariants: 5 },
  // Every code, document and feature role on. These keys are also what the reader iterates, so this
  // object is the list of roles that HAVE a switch — the plan role is absent from it deliberately.
  // The feature role's switch IS the feature gate's switch: there is no second setting (§4.2).
  roleEnabled: { Conventions: true, Architecture: true, SecurityReliability: true, UxDxPerformance: true,
    DocumentReview: true, DocumentSummary: true, FeatureReview: true, TestsReview: true, ArchitectureVariants: true, DesignVariants: true },
  bugzModel: '',
  bugzServer: '',
  vibeHomesDirectory: '',
  backupSchedule: BACKUP_SCHEDULE_DEFAULT,
  backupDirectory: '',
  kimiAllowNetworkSignIn: false,
  conventionsSource: DEFAULT_CONVENTIONS_SOURCE,
  onExhausted: 'auto',
  maxConcurrency: 3,
  maxPerProvider: 2,
  featureReview: 'large',
  featureCountPullRequests: true,
  featureCountStories: true,
  featureMinPullRequests: 3,
  featureMinStories: 3,
  reviewerTimeoutMinutes: 10,
  roundTimeoutMinutes: 0,
  credsKey: '',
  codeWorkspace: 'none',
  designGatePicker: 'person',
  architectureGatePicker: 'person',
  gateLanguage: 'en',
  roles: [],
  consult: DEFAULT_CONSULT,
  qconsult: DEFAULT_QCONSULT,
};

/** A raw configuration reader: `get(section)` returns whatever the host stored, if anything. */
export type ConfigReader = (section: string) => unknown;

/** One side's own values, by setting name. Absent means "use the shared one". */
export type SettingsOverlay = Readonly<Record<string, unknown>>;

/**
 * Every `coai.*` setting a side can hold on its own.
 *
 * <p>Named rather than derived, because seeding an overlay has to copy a KNOWN set: a setting this
 * list forgets is one that silently stays shared, and a person who set a different proxy on one
 * side would not find out until a review ran against the wrong company's server.</p>
 */
export const OVERLAID_SETTINGS: readonly string[] = [
  'vendors', 'rounds', 'thresholds', 'roleEnabled', 'onExhausted', 'maxConcurrency', 'maxPerProvider',
  'featureReview', 'featureCountPullRequests', 'featureMinPullRequests', 'featureCountStories', 'featureMinStories',
  'reviewerTimeoutMinutes', 'roundTimeoutMinutes', 'credsKey',
  'codeWorkspace',
  'designGatePicker', 'architectureGatePicker', 'gateLanguage',
  // A person's own review roles belong to the WORK, which is what a side is — beside `rounds`,
  // `thresholds` and `roleEnabled`, which ask the same question about the roles this product ships.
  // The prompt BODIES do NOT: they live in one data directory, because a body is the text of a
  // question rather than a configuration, and two sides asking one question is right.
  'roles',
  // The Bugz pair, per side for the reason every row above is: a side is the WORK. Two sides of one
  // machine can face different companies, and the local engine that may read their findings — and
  // the server those pairs would be sent to — are not the same question on both.
  'bugzModel', 'bugzServer',
  // The Vibe homes folder is a path on THIS side (a Windows folder is not a WSL one), like the question consultant's roots.
  'vibeHomesDirectory',
  // Whether THIS side's home may hold a Kimi sign-in on network storage — the home is this side's (a WSL home is not a Windows one).
  'kimiAllowNetworkSignIn',
  // Where THIS side takes the shared conventions from: a local folder is a path on this side, like the Vibe homes folder.
  'conventionsSource',
  // The backup schedule is the work's (a side may back up on its own rhythm), and the folder is a path on THIS side — the same drive is 'V:\\' here and '/mnt/v' there.
  'backupSchedule', 'backupDirectory',
  // Which chat presets this side's catalog moved (E4.6a) — beside its `vendors`, which hold the rows they became.
  'chatPresetsMoved',
  // Which chat model this side opens on, and its model name (D8: chat models are per side) — they name this side's rows.
  'chatModel', 'chatModelName',
  // Which consultant answers is a property of the WORK, not of the person reading the panel — two
  // sides of one machine serving two companies want their own, like every other row above. Spread
  // rather than listed, so adding a sixth consult setting cannot leave it silently shared.
  ...CONSULT_SETTINGS,
  // Who the question consultant asks, and the folders a disk row may read, are the work's too.
  ...QCONSULT_SETTINGS,
];

/**
 * The settings a side keeps its own copy of WHATEVER the per-side switch says (issue #115).
 *
 * <p>Every entry of {@link OVERLAID_SETTINGS} is a fact about the WORK — which vendors review, which
 * roles run, which company's server they belong to — so sharing them across the sides of one machine
 * is a choice a person can reasonably make, and the switch is how they make it. These two are facts
 * about a side's FILESYSTEM. `Z:\coai` and `/mnt/z/coai` are one NAS and not one string, so a
 * Windows window and a WSL window pointed at the same mount need different values: a shared one is
 * wrong on at least one of them by construction rather than by preference.</p>
 *
 * <p>They are declared in the manifest all the same, so the shared value is what a side that has
 * never chosen falls back to, and so a person can read and edit them without opening a panel.</p>
 *
 * <p>Deliberately NOT part of {@link CoaiSettings}: `envBlock` turns that into the settings file the
 * server reads out of its data directory, and these two are the only settings that cannot live
 * there — the file is inside the directory they select.</p>
 */
export const ALWAYS_PER_SIDE: readonly string[] = ['dataDirectory', 'dataSide', 'backupDirectory'];

/**
 * Whether a key is saved into THIS side's own settings rather than the shared layer — the decision `sideConfig.saveSetting`
 * writes by (`writesTheOverlay`), here without `vscode` so the Settings page can ask it too: a value this side saves
 * there is one the other side never reads, so the page draws no box for the other side's value of such a key
 * (E4's own review, item 1).
 *
 * @param perSide `coai.perSideSettings`
 */
export function keptPerSide(perSide: boolean, key: string): boolean {
  return (perSide && OVERLAID_SETTINGS.includes(key)) || ALWAYS_PER_SIDE.includes(key);
}

/**
 * A reader that answers from this side's overlay first, and from the shared settings otherwise.
 *
 * <p>The fallback is what keeps a forked side working after an update: a setting added by a new
 * version is not in an overlay written by the old one, and reading `undefined` for it would turn a
 * new feature off on exactly the machines that had customised anything.</p>
 *
 * <p>`uiScale` and `helpLanguage` are deliberately NOT overlaid — they are about the person reading
 * the panel, not about the company the work belongs to, and a person who sets a text size wants it
 * in every window.</p>
 */
export function overlaidReader(shared: ConfigReader, overlay: SettingsOverlay): ConfigReader {
  return (section) =>
    Object.prototype.hasOwnProperty.call(overlay, section) ? overlay[section] : shared(section);
}

/**
 * The overlay a side starts with when the switch is turned on: exactly what it reads today.
 *
 * <p>So enabling the switch changes NOTHING until something is edited. The alternative — an empty
 * overlay that falls through to the shared values — looks identical until the first shared edit on
 * another side silently changes this one, which is the surprise this feature exists to remove.</p>
 */
export function seedOverlay(shared: ConfigReader): SettingsOverlay {
  const seeded: Record<string, unknown> = {};
  for (const section of OVERLAID_SETTINGS) {
    const value = shared(section);
    if (value !== undefined) {
      seeded[section] = value;
    }
  }

  return seeded;
}

/** VS Code config → a validated `CoaiSettings`; anything malformed falls back to the default. */
export function settingsFrom(read: ConfigReader): CoaiSettings {
  return {
    rounds: asRoleNumbers(read('rounds'), DEFAULTS.rounds, asPositive),
    thresholds: asRoleNumbers(read('thresholds'), DEFAULTS.thresholds, asCount),
    roleEnabled: asRoleFlags(read('roleEnabled'), DEFAULTS.roleEnabled),
    onExhausted: asOnExhausted(read('onExhausted')),
    maxConcurrency: asPositive(read('maxConcurrency'), DEFAULTS.maxConcurrency),
    maxPerProvider: asPositive(read('maxPerProvider'), DEFAULTS.maxPerProvider),
    featureReview: asFeatureReview(read('featureReview')),
    featureCountPullRequests: read('featureCountPullRequests') !== false,
    featureCountStories: read('featureCountStories') !== false,
    featureMinPullRequests: Math.min(MOST, asPositive(read('featureMinPullRequests'), DEFAULTS.featureMinPullRequests)),
    featureMinStories: Math.min(MOST, asPositive(read('featureMinStories'), DEFAULTS.featureMinStories)),
    reviewerTimeoutMinutes: asPositive(read('reviewerTimeoutMinutes'), DEFAULTS.reviewerTimeoutMinutes),
    // `asCount`, not `asPositive`: zero is the meaningful value here — it means "derive it".
    roundTimeoutMinutes: asCount(read('roundTimeoutMinutes'), DEFAULTS.roundTimeoutMinutes),
    credsKey: asString(read('credsKey')),
    bugzModel: asString(read('bugzModel')),
    bugzServer: asString(read('bugzServer')),
    vibeHomesDirectory: asString(read('vibeHomesDirectory')).trim(),
    backupSchedule: asString(read('backupSchedule')) || BACKUP_SCHEDULE_DEFAULT,
    backupDirectory: backupFolderHere(asString(read('backupDirectory')), process.platform === 'win32'),
    kimiAllowNetworkSignIn: read('kimiAllowNetworkSignIn') === true,
    conventionsSource: asString(read('conventionsSource')) || DEFAULT_CONVENTIONS_SOURCE,

    codeWorkspace: read('codeWorkspace') === 'worktree' ? 'worktree' : 'none',
    designGatePicker: gatePickerOf(read('designGatePicker')),
    architectureGatePicker: gatePickerOf(read('architectureGatePicker')),
    gateLanguage: gateLanguageOf(read('gateLanguage')),
    roles: rolesFrom(read('roles')),
    consult: consultSettingsFrom(read),
    qconsult: qconsultSettingsFrom(read),
  };
}

/**
 * The `env` block for `mcpServers` — only what differs from the server's own defaults, so a
 * pristine configuration produces NO env at all and the block stays readable.
 */
export function envBlock(
  settings: CoaiSettings,
  vendors: readonly Vendor[] = DEFAULT_VENDORS,
  /**
   * The `coai-mcp` this side has, when known — it decides whether an `api` row may cross at all
   * (`vendorsEnv`). Empty means unknown, which is not old. Threaded from the writer rather than read
   * here, so this stays pure.
   */
  installedServerVersion = '',
  /** An `api` row's list price, so it can cross with the row (S3.7). Absent prices nothing. */
  priceOf: RowPriceLookup = () => undefined,
  /**
   * What the installed `coai-mcp` lists in `--features` (the "one model catalog" plan E2): a catalog field crosses only
   * when it is listed. Empty — nothing new — when it is not known yet.
   */
  features: readonly string[] = [],
  /** Whether `features` is the binary's SETTLED answer — empty then means an older binary, not "not asked yet". */
  featuresSettled = false,
): Record<string, string> {
  const env: Record<string, string> = {};
  // "Differs from the shipped list" is asked of what CROSSES — both lists as the server would read
  // them — not of a hand-kept subset of fields. The subset missed the plan / code / document boxes, the
  // CLI path and (until S3.3a) the feature tick, so a change to a shipped row never reached the server.
  // One road: a field the wire gains is compared the day it is added; a price, which never crosses, never counts.
  // Compared as CONFIGURED (no version gate), then written as the installed server may read it — so a list
  // whose only difference an older server cannot take (an api row, a feature tick) is still written, as before.
  // A catalog row that reviews nothing and serves only features that cross resolved stays off (`rowsOnTheWire`).
  const onTheWire = rowsOnTheWire(vendors);
  // The capabilities count in the comparison too, so a shipped row whose only change is a field the binary takes — a
  // system prompt — is still written; one the binary does not take still is not.
  if (vendorsEnv(onTheWire, '', undefined, features) !== vendorsEnv(DEFAULT_VENDORS, '', undefined, features)) {
    env['COAI_VENDORS'] = vendorsEnv(onTheWire, installedServerVersion, priceOf, features);
  }
  // The rows go out exactly as they are stored: this setting IS the wire format, so there is no
  // shape to translate and no second schema to keep level. Empty emits nothing, which is what makes
  // a server older than 0.19.0 a non-event for everybody who has added no role of their own.
  if (settings.roles.length > 0) {
    env['COAI_ROLES'] = JSON.stringify(settings.roles);
  }
  // A key per role, and only where it differs: the panel writes what is not the default so that
  // returning a control to its default REMOVES the key rather than pinning the old value.
  for (const [role, rounds] of Object.entries(settings.rounds)) {
    if (rounds !== DEFAULTS.rounds[role]) {
      env[`COAI_ROUNDS_${role.toUpperCase()}`] = String(rounds);
    }
  }
  if (settings.codeWorkspace !== DEFAULTS.codeWorkspace) {
    env['COAI_CODE_WORKSPACE'] = settings.codeWorkspace;
  }
  if (settings.designGatePicker !== DEFAULTS.designGatePicker) {
    env[GATE_PICKER_KEYS.design] = settings.designGatePicker;
  }
  if (settings.architectureGatePicker !== DEFAULTS.architectureGatePicker) {
    env[GATE_PICKER_KEYS.architecture] = settings.architectureGatePicker;
  }
  if (settings.gateLanguage !== DEFAULTS.gateLanguage) {
    env[GATE_LANGUAGE_KEY] = settings.gateLanguage;
  }

  for (const [role, threshold] of Object.entries(settings.thresholds)) {
    if (threshold !== DEFAULTS.thresholds[role]) {
      env[`COAI_THRESHOLD_${role.toUpperCase()}`] = String(threshold);
    }
  }
  // Only the roles that are OFF, because every role is on by default and this file carries only what
  // differs. The key is spelled from the role ID exactly as the two loops above spell theirs, which
  // is what keeps it the same string the server reads — `envKeysMatchTheServer.test.ts` asserts it.
  for (const [role, on] of Object.entries(settings.roleEnabled)) {
    if (!on) {
      env[`COAI_ENABLED_${role.toUpperCase()}`] = 'false';
    }
  }
  // What a binary is told about the policy depends on whether it can read Auto (onExhaustedWire.ts holds the table).
  Object.assign(env, onExhaustedEnv(settings.onExhausted, features, featuresSettled));
  // The consultant's key, only when a caller differs from its shipped pair (consultantsWire.ts holds the rule and its reasons).
  Object.assign(env, consultantsEnv(settings.consult, vendors, installedServerVersion, priceOf, features));
  if (settings.consult.turns !== DEFAULT_CONSULT.turns) {
    env['COAI_CONS_TURNS'] = String(settings.consult.turns);
  }
  if (settings.consult.callsPerSession !== DEFAULT_CONSULT.callsPerSession) {
    env['COAI_CONS_CALLS_PER_SESSION'] = String(settings.consult.callsPerSession);
  }
  if (settings.consult.idleMinutes !== DEFAULT_CONSULT.idleMinutes) {
    env['COAI_CONS_IDLE_MINUTES'] = String(settings.consult.idleMinutes);
  }
  // Written only when OFF, like every role switch: absent means on, and the server encodes that
  // structurally rather than by agreement.
  if (!settings.consult.enabled) {
    env['COAI_CONS_ENABLED'] = 'false';
  }
  // The same rule for the two of issue #1266: an older server does not know the keys and asks nobody by itself.
  if (!settings.consult.mandatory) {
    env['COAI_CONS_MANDATORY'] = '0';
  }
  if (settings.consult.helloMinutes !== DEFAULT_CONSULT.helloMinutes) {
    env['COAI_CONS_HELLO_MINUTES'] = String(settings.consult.helloMinutes);
  }
  // The question consultant's eight, each only when it differs — and none for a server known to be too old to
  // read them (`QCONSULT_SINCE`), which the section then says in a banner.
  Object.assign(env, qconsultEnv(settings.qconsult, installedServerVersion, catalogRowOnTheWire(vendors, installedServerVersion, priceOf, features)));
  if (settings.maxConcurrency !== DEFAULTS.maxConcurrency) {
    env['COAI_MAX_CONCURRENCY'] = String(settings.maxConcurrency);
  }
  if (settings.maxPerProvider !== DEFAULTS.maxPerProvider) {
    env['COAI_MAX_PER_PROVIDER'] = String(settings.maxPerProvider);
  }
  if (settings.reviewerTimeoutMinutes !== DEFAULTS.reviewerTimeoutMinutes) {
    env['COAI_REVIEWER_TIMEOUT_MINUTES'] = String(settings.reviewerTimeoutMinutes);
  }
  const size = featureSizeOf(settings);
  if (size.pullRequests !== DEFAULTS.featureMinPullRequests) {
    env['COAI_FEATURE_MIN_PRS'] = String(size.pullRequests);
  }
  if (size.stories !== DEFAULTS.featureMinStories) {
    env['COAI_FEATURE_MIN_STORIES'] = String(size.stories);
  }
  if (settings.roundTimeoutMinutes !== DEFAULTS.roundTimeoutMinutes) {
    env['COAI_ROUND_TIMEOUT_MINUTES'] = String(settings.roundTimeoutMinutes);
  }
  if (settings.credsKey) {
    env['COAI_CREDS_KEY'] = settings.credsKey;
  }
  // The Bugz server. NOT the Bugz model (the "one model catalog" plan T7, removed in E5.1): it was written here as
  // `COAI_BUGZ_MODEL` so a collect started from a terminal could find it, and nothing in coai-mcp ever read that key —
  // the collector takes the model as `--model`, which the panel passes when it starts a collect. A key nothing reads
  // is a setting that looks wired and is not; `settingsReach.test.ts` says why its walk skips `bugzModel`.
  if (settings.bugzServer) {
    env['COAI_BUGZ_SERVER'] = settings.bugzServer;
  }
  // Where Vibe's homes live; empty writes nothing, and the server uses the local application data. The server judges the value
  // (a full local path that exists, made private by coai) — the environment still wins over this key.
  if (settings.vibeHomesDirectory) {
    env['COAI_CONSULTANT_HOMES'] = settings.vibeHomesDirectory;
  }
  // The data folder backup: the schedule only when it is not the server's own default, the folder only when there is one. With no folder nothing is backed up.
  if (settings.backupSchedule !== BACKUP_SCHEDULE_DEFAULT) {
    env['COAI_BACKUP_SCHEDULE'] = settings.backupSchedule;
  }
  if (settings.backupDirectory) {
    env['COAI_BACKUP_DIR'] = settings.backupDirectory;
  }
  // Only when ON: off is the server's own default, and a file carries only what differs. The server reads it like every COAI_* switch
  // (`PanelSettings.KimiAllowNetworkSignIn`); a variable in the client's config wins over this file.
  if (settings.kimiAllowNetworkSignIn) {
    env['COAI_KIMI_ALLOW_NETWORK_SIGNIN'] = 'true';
  }
  // Only when it differs from the default public repository: `off`, a local folder or another URL. The server reads the
  // environment over this file, and an empty environment value falls through to the file.
  if (settings.conventionsSource !== DEFAULT_CONVENTIONS_SOURCE) {
    env['COAI_CONVENTIONS_SOURCE'] = settings.conventionsSource;
  }
  return env;
}

function asString(value: unknown): string {
  return typeof value === 'string' ? value.trim() : '';
}

function asPositive(value: unknown, fallback: number): number {
  return typeof value === 'number' && Number.isInteger(value) && value >= 1 ? value : fallback;
}

function asCount(value: unknown, fallback: number): number {
  return typeof value === 'number' && Number.isInteger(value) && value >= 0 ? value : fallback;
}



function asOnExhausted(value: unknown): OnExhausted {
  return ON_EXHAUSTED_CHOICES.some((choice) => choice.value === value) ? (value as OnExhausted) : DEFAULTS.onExhausted;
}


/**
 * A role -> number map from settings, with every role falling back to its default.
 *
 * <p>A stored map is whatever a person or a sync left there, so each entry is validated on its
 * own and a junk one takes the default rather than poisoning the map.</p>
 */
/**
 * Whether this role takes part in a code round.
 *
 * <p>The plan role has no entry and never will, so it answers true — a caller asking about it is
 * asking a question the feature does not have, and the safe answer is the one that changes nothing.
 * The same is true of a role id nobody recognises.</p>
 */
export function roleIsOn(settings: CoaiSettings, role: string): boolean {
  return settings.roleEnabled[role] !== false;
}

/**
 * The code roles that will actually run — what the panel counts when it predicts a round.
 *
 * <p>Derived from the settings rather than from {@link ROLES}, because the fan-out sentence and the
 * round-limit note are promises about what is about to happen. A panel that says "up to eight
 * reviewers" while two roles are switched off is not describing this round.</p>
 */
export function enabledCodeRoles(settings: CoaiSettings): readonly string[] {
  // The COMPOSED catalog, not the shipped four. Until a person could write `coai.roles` those were
  // the same list; now a role they added is a reviewer this round will launch, and a count taken
  // from the shipped names alone both under-promises the fan-out and miscounts "the last role
  // standing" — telling somebody they cannot untick Architecture while a role of their own is still
  // running. Off by EITHER switch: `roleEnabled` is the sidebar's tick, `active` the catalog's, and
  // the server reads both. By BUCKET, not "not the plan stage" (§9.8 of the feature-review plan): that
  // filter took every programming role outside the plan stage for code — the feature role included.
  // Through `rolesSwitch.rolesOn`, the ONE count the Settings page's block and the host's guard read too (E5.1b of
  // the "one model catalog" plan): the Settings page used to count `active` alone, and so disagreed with this one.
  return rolesOn(settings.roles, RESULT_CODE, settings.roleEnabled).map((role) => role.id);
}

/**
 * A role-keyed record of switches, read one KEY at a time and ON unless a key says otherwise.
 *
 * <p>Per key rather than per record, which is what makes a partial stored object safe: a
 * configuration written before this setting existed has no keys at all, and one written the moment
 * somebody unticked Architecture has exactly one. Reading the record as a whole would turn both into
 * "everything off" — three reviewers silently not reviewing, with nothing on screen saying so.</p>
 *
 * <p>Only an explicit `false` disables. A string, a number, a null left by a hand-edited
 * settings.json — all of them leave the role working, which is the same asymmetry the server's env
 * parser applies: a role wrongly on costs one extra pass, a role wrongly off is a review nobody
 * performed.</p>
 */
function asRoleFlags(
  value: unknown,
  defaults: Readonly<Record<string, boolean>>,
): Readonly<Record<string, boolean>> {
  const stored = typeof value === 'object' && value !== null ? (value as Record<string, unknown>) : {};
  const out: Record<string, boolean> = {};
  for (const role of Object.keys(defaults)) {
    out[role] = stored[role] !== false;
  }

  return out;
}

function asRoleNumbers(
  value: unknown,
  defaults: Readonly<Record<string, number>>,
  check: (value: unknown, fallback: number) => number,
): Readonly<Record<string, number>> {
  const stored = typeof value === 'object' && value !== null ? (value as Record<string, unknown>) : {};
  const out: Record<string, number> = {};
  for (const [role, fallback] of Object.entries(defaults)) {
    out[role] = check(stored[role], fallback);
  }

  return out;
}
