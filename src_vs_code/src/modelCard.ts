import { apiSettingsFields } from './apiSettingsView';
import { type BinarySays, confirmButton, describedBy, type FirstSeen, newTag, skew } from './catalogShell';
import { escapeHtml } from './escapeHtml';
import { effortField, fastField, maxPromptField, streamField, systemPromptField, thinkingLine, timeoutField, usesBoxes } from './modelCardFields';
import { rowHasFastTier } from './fastTier';
import {
  type CheckFacts, checkButton, cliBadge, contractNote, healthBadge, kimiMarkerNote, kimiNetworkSignInField, offMachineNote, verdictBadge, versionWarningNote, worldButtons,
} from './modelCardWorld';
import type { TeamServerState } from './teamServerView';
import { asksAnEndpoint, type RowEndpoint } from './endpointModels';
import { type ModelChoice, modelsFor, modelsProvenance } from './models';
import {
  type CardContext, cannotRun, dialectField, endpointField, featureBox, modelOptions, modelWords, priceFields, runtimeFields, stageBox,
} from './panelView';
import { vaultKeyOf } from './vaultKey';
import { executableFor } from './vendorTerminal';
import { reviewsDocuments, type Vendor } from './vendors';

/**
 * One card of the Models tab (the "one model catalog" plan E3.2): what the row is, what it is used for, how it
 * answers, and how it is reached — drawn from the same facts and controls the old page's reviewer card had
 * (`cardContextFor`, `stageBox`, `priceFields` …), so a row migrated from it is stored the same way.
 *
 * <p>Four parts, each one row of the grid's subgrid, so two cards side by side line their parts up and end together.</p>
 */

/** What a card needs beyond its row and the shared context. */
export interface ModelCardFacts {
  readonly context: CardContext;
  /** What refers to this row — sentences the remove dialog lists, and the line under the card. */
  readonly references: readonly string[];
  /** The review stages this row is the only switched-on model for: it can then be neither switched off nor removed. */
  readonly lastFor: readonly string[];
  readonly binary: BinarySays;
  /** The row's last ✓ Check, from its durable record (`modelCardWorld.ts`). */
  readonly check: CheckFacts;
  /** The installed coai-mcp's version — empty when it is not known — which a ✓ Check on a runtime it cannot consult on yet is held by. */
  readonly serverVersion: string;
  /** The Team servers this side knows — what a remote row's contract note reads. */
  readonly teamServers: readonly TeamServerState[];
  /** When each new control was first seen, and the clock its "new" mark is measured against. */
  readonly firstSeen: FirstSeen;
  readonly now: number;
  /**
   * `7 days: 214 rounds · 31 consult turns · 5 h: 12` — from the CACHED round counts, never a read per render (story 2.4
   * of the "every round is counted" plan, `cardRoundsLine`); empty before the first read, and then nothing is drawn.
   */
  readonly roundsLine?: string;
  /**
   * `quota out — resets in 89 h (Wed 04:49)` — the reset the row's last refusal stated, from the same cached snapshot
   * (`cardResetLine`); empty when none is ahead, and then nothing is drawn.
   */
  readonly resetLine?: string;
  /**
   * The vendor's own gauge, a line per reported window — a Team server's reading for a row that runs there, or why this
   * machine reads none (`cardGaugeLines`); none drawn when empty.
   */
  readonly gaugeLines?: readonly string[];
}

interface Access {
  readonly key: string;
  readonly label: string;
}

const CLI_ACCESS: Access = { key: 'cli', label: 'a CLI on this machine' };

const ACCESS: Partial<Readonly<Record<Vendor['runtime'], Access>>> = {
  local: { key: 'local', label: 'this machine’s GPU' },
  api: { key: 'api', label: 'an API key' },
  remote: { key: 'remote', label: 'a Team server' },
};

/** Where a row runs, as a person says it — the access badge, and the access filter's key. */
export function accessOf(runtime: Vendor['runtime']): Access {
  return ACCESS[runtime] ?? CLI_ACCESS;
}

/** The review stages a row takes, as the "Used for" filter names them. */
const STAGES: readonly (readonly [string, (vendor: Vendor) => boolean])[] = [
  ['plan', (vendor) => vendor.plan],
  ['code', (vendor) => vendor.code],
  ['document', reviewsDocuments],
];

/** The stages and uses a row has, as the "Used for" filter and its counts read them. */
export function usedFor(vendor: Vendor): readonly string[] {
  return [...STAGES.filter(([, takes]) => takes(vendor)).map(([stage]) => stage), ...(vendor.uses ?? [])];
}

function effortKey(vendor: Vendor): string {
  return (vendor.effort ?? '').length > 0 ? vendor.effort! : 'default';
}

/** The card's data — what the page's filters read, never what a write is keyed by. */
function filterAttributes(vendor: Vendor): string {
  const search = [vendor.id, vendor.name ?? '', vendor.model, vendor.runtime].join(' ').toLowerCase();

  return ` data-model-card="${escapeHtml(vendor.id)}" data-runtime="${escapeHtml(vendor.runtime)}"`
    + ` data-access="${accessOf(vendor.runtime).key}" data-uses="${escapeHtml(usedFor(vendor).join(' '))}"`
    + ` data-effort="${escapeHtml(effortKey(vendor))}" data-enabled="${String(vendor.enabled)}" data-search="${escapeHtml(search)}"`;
}

/** Why the row may not be switched off or removed now — '' when it may. */
function lockOf(facts: ModelCardFacts): string {
  return facts.lastFor.length > 0 ? `the only model switched on for ${facts.lastFor.join(' and ')} review` : '';
}

/** The id of the card's lock line, unescaped — `describedBy` escapes it where a refused control points at it. */
function lockLineId(vendor: Vendor): string {
  return `lock-${vendor.id}`;
}

/** What each locked stage is called where the lock line says what would free it. */
const STAGE_WORDS: Readonly<Record<string, string>> = { plan: 'plans', code: 'code' };

/**
 * The lock said ON the card, under its head (operator, 2026-10-10: the reason lived only in a hover title, and the
 * switch and ✕ looked broken). Information, not a failure — the quiet hint tone. The words are {@link lockOf}'s.
 */
function lockLine(vendor: Vendor, facts: ModelCardFacts, locked: string): string {
  const reviews = facts.lastFor.map((stage) => STAGE_WORDS[stage] ?? stage).join(' and ');

  return locked.length === 0 ? '' : `<p class="hint lock" id="${escapeHtml(lockLineId(vendor))}">Locked: ${escapeHtml(locked)} — `
    + `switch on or add another model that reviews ${escapeHtml(reviews)} first.</p>`;
}

function onSwitch(vendor: Vendor, id: string, locked: string): string {
  const refused = locked.length > 0 && vendor.enabled ? ` disabled title="${escapeHtml(locked)}"${describedBy(lockLineId(vendor))}` : '';

  return `<input type="checkbox" class="switch" id="on-${id}" data-setting="enabled" data-vendor="${id}"${vendor.enabled ? ' checked' : ''}`
    + `${refused} aria-label="${escapeHtml(`${vendor.id} switched on`)}">`;
}

function nameBlock(vendor: Vendor, id: string): string {
  return `<div><input type="text" class="name-edit" data-setting="name" data-vendor="${id}" value="${escapeHtml(vendor.name ?? '')}" placeholder="${id}" aria-label="Display name">`
    + `<div class="sub">${escapeHtml(accessOf(vendor.runtime).label)} · ${escapeHtml(vendor.runtime)} · id <code>${id}</code></div></div>`;
}

function removeBody(vendor: Vendor, references: readonly string[]): string {
  const left = references.length > 0 ? `\nIt is ${references.join('; ')} — each is left with nobody until you pick another.` : '';

  return `Its spending history stays in the log under ${vendor.id}.${left}`;
}

function actions(vendor: Vendor, id: string, facts: ModelCardFacts, locked: string): string {
  const remove = confirmButton({
    label: '✕', command: 'removeModel', id: vendor.id, title: `Remove ${vendor.id}?`, action: 'Remove', danger: true,
    body: removeBody(vendor, facts.references), ...(locked.length > 0 ? { refused: locked, describedBy: lockLineId(vendor) } : {}),
  });

  return `<div class="actions">${checkButton(id, vendor.runtime, facts.check, facts.serverVersion)}<button type="button" class="link" data-command="duplicateModel" data-id="${id}" title="Add a copy with its own id">⧉ Duplicate</button>${remove}</div>`;
}

/** What this side's coai-mcp ignores on a row, asked through the one `skew` road — by capability (E3's plan round). */
const IGNORED: readonly { readonly feature: string; readonly what: string; readonly set: (vendor: Vendor) => boolean }[] = [
  { feature: 'systemPrompt', what: 'its system prompt', set: (vendor) => (vendor.systemPrompt ?? '').length > 0 },
  { feature: 'timeoutMinutes', what: 'its own time limit', set: (vendor) => vendor.runtime !== 'api' && vendor.timeoutMinutes !== undefined },
  { feature: 'maxPromptKib', what: 'its prompt cap', set: (vendor) => vendor.maxPromptKib !== undefined },
  { feature: 'cliEffort', what: 'its effort', set: (vendor) => vendor.runtime !== 'api' && (vendor.effort ?? '').length > 0 },
  { feature: 'apiStream', what: 'streaming the answer', set: (vendor) => vendor.runtime === 'api' && vendor.stream === true },
  // A consultation reads the row's settings only from a binary that takes the whole row (C2; the epics 4–5 consultation).
  { feature: 'consultantRow', what: 'its own settings when it consults', set: (vendor) => consults(vendor) && hasOwnSettings(vendor) },
  // Off is the default for every binary that reads it; only a state the person CHOSE is said ignored.
  { feature: 'fastMode', what: 'its fast mode', set: (vendor) => vendor.fast !== undefined },
];

/** Whether the row is ticked for a consultant or a question consultant. */
function consults(vendor: Vendor): boolean {
  return (vendor.uses ?? []).some((use) => use === 'consultant' || use === 'qconsult');
}

/** Whether the row sets anything a consultation would read from it beyond its five launch fields. */
function hasOwnSettings(vendor: Vendor): boolean {
  return [vendor.systemPrompt, vendor.effort].some((one) => (one ?? '').length > 0) || vendor.timeoutMinutes !== undefined;
}

/** The sentences a row's card says about what this side's coai-mcp ignores on it — a decision, tested as a value. */
export function ignoredSaid(vendor: Vendor, binary: BinarySays): readonly string[] {
  return [...new Set(IGNORED.filter((one) => one.set(vendor)).map((one) => skew(one.feature, one.what, binary)).filter((one) => one.length > 0))];
}

/**
 * Everything the card's one note says about this side's coai-mcp: a row whose runtime it cannot run at all (the old page's
 * note, kept — the epics 4–5 consultation, §7 parity), then what it ignores on the row.
 */
export function skewSaid(vendor: Vendor, binary: BinarySays, runtimeNote: string): readonly string[] {
  return [...(runtimeNote.length > 0 ? [runtimeNote] : []), ...ignoredSaid(vendor, binary)];
}

function ignoredNote(vendor: Vendor, binary: BinarySays, runtimeNote: string): string {
  const said = skewSaid(vendor, binary, runtimeNote);

  return said.length === 0 ? '' : `<p class="skew">${escapeHtml(said.join(' '))}</p>`;
}

function top(vendor: Vendor, id: string, facts: ModelCardFacts): string {
  const locked = lockOf(facts);

  return `<div class="card-top"><div class="card-head">${onSwitch(vendor, id, locked)}${nameBlock(vendor, id)}${actions(vendor, id, facts, locked)}</div>`
    + lockLine(vendor, facts, locked)
    + `<div class="badges"><span class="badge access">${escapeHtml(accessOf(vendor.runtime).label)}</span>${verdictBadge(vendor.id, facts.context)}`
    + `${cannotRun(vendor.id, facts.context.reported)}${cliBadge(vendor, facts.context.cli)}${healthBadge(facts.check)}</div>`
    + `<div class="world">${worldButtons(vendor, id, facts.context)}</div>`
    + `${versionWarningNote(vendor.id, facts.context.reported)}${kimiMarkerNote(vendor, facts.context.reported)}${offMachineNote(vendor)}${contractNote(vendor, facts.teamServers)}`
    + `${ignoredNote(vendor, facts.binary, facts.context.runtimeNote)}</div>`;
}

function useFor(vendor: Vendor, id: string, facts: ModelCardFacts): string {
  // The held RUNTIME switches the boxes off — not any note: a host note (refused on native Linux) leaves the ticks alone.
  const on = vendor.enabled && !facts.context.runtimeHeld;
  const stage = (kind: 'plan' | 'code', text: string): string => stageBox(kind, id, vendor[kind], on && !facts.lastFor.includes(kind), text, '',
    facts.lastFor.includes(kind) ? lockLineId(vendor) : '');

  return `<div class="block"><h4 class="block-title">Use for</h4>`
    + `<div class="field stages">${stage('plan', 'reviews plans')}${stage('code', 'reviews code')}`
    + `${stageBox('document', id, reviewsDocuments(vendor), on, 'reviews documents')}${featureBox(vendor, id, on, facts.context.featureNote)}</div>`
    + `<div class="field">${usesBoxes(vendor, id)}</div></div>`;
}

/** The row's own model and nothing else, while the list it comes from is being read: a list not read yet cannot say what is offered or gone. */
const onlyItsOwn = (model: string): ModelChoice[] => (model.length === 0 ? [] : [{ id: model, label: model }]);

/** A row on somebody else's endpoint asks that endpoint (≡), never its CLI's list, so it does not wait for one. */
const listIsRead = (vendor: Vendor, context: CardContext): boolean => context.modelsReading !== true || asksAnEndpoint(vendor.runtime, vendor.baseUrl);

function modelsOffered(vendor: Vendor, context: CardContext, endpoint: RowEndpoint): { readonly models: readonly ModelChoice[]; readonly whence: string } {
  return {
    models: modelsFor(vendor.runtime, context.codexModels, vendor.model, context.localEngine, context.agyModels,
      context.allowedRemote.models, context.claudeProbe, executableFor(vendor), endpoint),
    whence: modelsProvenance(vendor.runtime, context.codexModels, {
      localEngine: context.localEngine, discoveredAgy: context.agyModels, remote: context.allowedRemote,
      claudeProbe: context.claudeProbe, askingClaude: context.askingClaude, endpoint,
    }),
  };
}

function modelField(vendor: Vendor, id: string, context: CardContext): string {
  const endpoint = { baseUrl: vendor.baseUrl, keyName: vaultKeyOf(vendor), listed: context.endpointListing, asking: context.askingEndpoint ?? false };
  const words = modelWords(vendor.runtime, vendor.baseUrl);
  const { models, whence } = listIsRead(vendor, context) ? modelsOffered(vendor, context, endpoint)
    : { models: onlyItsOwn(vendor.model), whence: 'Reading the list of models…' };

  return `<div class="field"><label for="model-${id}">Model</label>`
    + `<select id="model-${id}" data-setting="model" data-vendor="${id}" title="${escapeHtml(words.title)}">${modelOptions(models, vendor.model, words.empty)}</select>`
    + `<div class="hint">${escapeHtml(whence)}</div></div>`;
}

/** The efforts the row's own probe reported — what a local engine is judged by. */
function probedOf(context: CardContext, id: string): readonly string[] {
  return context.reported[id]?.api?.capabilities.effortLevels ?? [];
}

/** By runtime: an api row's effort, thinking and limit come from its probe report; any other row's from its runtime. */
function tuning(vendor: Vendor, id: string, facts: ModelCardFacts): string {
  const context = facts.context;

  return vendor.runtime === 'api'
    ? apiSettingsFields(vendor, id, context.reported[vendor.id], context.serverVersion) + streamField(vendor, id, newTag('model.stream', facts.firstSeen, facts.now)) + maxPromptField(vendor, id)
    : effortField(vendor, id, probedOf(context, vendor.id), newTag('model.effort', facts.firstSeen, facts.now)) + thinkingLine(vendor) + timeoutField(vendor, id)
      + maxPromptField(vendor, id) + fastOf(vendor, id, facts);
}

/** The fast-mode select, for a row that has a tier.*/
function fastOf(vendor: Vendor, id: string, facts: ModelCardFacts): string {
  return rowHasFastTier(vendor) ? fastField(vendor, id, newTag('model.fast', facts.firstSeen, facts.now)) : '';
}

function answers(vendor: Vendor, id: string, facts: ModelCardFacts): string {
  return `<div class="block"><h4 class="block-title">How it answers</h4><div class="settings-grid">`
    + `${modelField(vendor, id, facts.context)}${tuning(vendor, id, facts)}${systemPromptField(vendor, id, newTag('model.systemPrompt', facts.firstSeen, facts.now))}</div></div>`;
}

/** How the row is reached: its endpoint, an api row's dialect, the CLI's path where there is a CLI here. */
function connectionOf(vendor: Vendor, id: string, cli: CardContext): string {
  const remote = vendor.runtime === 'remote';
  const api = vendor.runtime === 'api';

  return endpointField(vendor, id, vendor.runtime === 'local', remote, false) + (api ? dialectField(vendor, id, false) : '')
    + runtimeFields(vendor, remote || api, cli) + kimiNetworkSignInField(vendor, cli);
}

function usedLine(references: readonly string[]): string {
  return references.length > 0 ? `<div class="used-by">Used as ${escapeHtml(references.join('; '))}.</div>` : '';
}

function foot(vendor: Vendor, id: string, facts: ModelCardFacts): string {
  const prices = priceFields(vendor, id, vendor.runtime === 'local', vendor.runtime === 'remote', facts.context.price, '', '', false);

  return `<div class="card-foot">${footLine('reset-line', facts.resetLine)}${(facts.gaugeLines ?? []).map((line) => footLine('gauge-line', line)).join('')}`
    + `${footLine('rounds-line', facts.roundsLine)}`
    + `${details('Connection', connectionOf(vendor, id, facts.context))}${details('Price', prices)}${usedLine(facts.references)}</div>`;
}

/** One quiet line at the top of the card's foot — the stated reset, the round count — or nothing when it is empty. */
function footLine(kind: string, line: string | undefined): string {
  return line === undefined || line.length === 0 ? '' : `<div class="${kind}">${escapeHtml(line)}</div>`;
}

function details(title: string, body: string): string {
  return body.trim().length === 0 ? '' : `<details class="more"><summary><span class="what">${escapeHtml(title)}</span></summary>${body}</details>`;
}

/** One card. */
export function modelCard(vendor: Vendor, facts: ModelCardFacts): string {
  const id = escapeHtml(vendor.id);

  return `<article class="card${vendor.enabled ? '' : ' disabled'}" style="--vc:${escapeHtml(facts.context.colour)}"${filterAttributes(vendor)}>`
    + `${top(vendor, id, facts)}${useFor(vendor, id, facts)}${answers(vendor, id, facts)}${foot(vendor, id, facts)}</article>`;
}
