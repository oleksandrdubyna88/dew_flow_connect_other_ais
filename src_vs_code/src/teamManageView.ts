import { parseCliVersion, updateAvailable } from './cliVersions';
import { escapeHtml as escape } from './escapeHtml';
import { type ModelRow, rowsOf } from './teamModelDraft';
import type { Catalog, CatalogVendor, CliHealth, CliOperation, Manage } from './teamServerApi';
import { clock, isRunning, type ListShown, type ManageShown, type Newest, targetOf } from './teamServerManage';

/**
 * The part of a Team server's card that says which CLIs it runs and which models it offers, and lets an admin change both (issue #1292). Pure markup.
 *
 * <p>The server says what this caller may change (`catalog.manage`), and no control is drawn that it would refuse: what cannot be changed from here is a
 * sentence with the server's own reason. Every word that came from a server is escaped.</p>
 */

/** The CLIs a Team server runs, in the order they are drawn: one line for each kind, whatever the vendors that use it are called. */
interface Kind {
  readonly runtime: string;
  readonly label: string;
  /** What a person types on the server's own machine. */
  readonly command: string;
}

const KINDS: readonly Kind[] = [
  { runtime: 'claude', label: 'claude', command: 'claude update' },
  { runtime: 'codex', label: 'codex (GPT)', command: 'codex update' },
  { runtime: 'antigravity', label: 'antigravity', command: 'agy update' },
];

/** The command that a Copy button with this id puts on the clipboard; empty when it names none of the three CLIs. */
export const commandFor = (id: string | undefined): string => KINDS.find((one) => one.runtime === targetOf(id)[1])?.command ?? '';

export const WHAT_RUNS_HERE = 'A Team server runs claude, codex and antigravity. "GPT" models run in codex. Grok works from your own PC with its API key, so it is not here.';

const idOf = (...parts: readonly string[]): string => escape(JSON.stringify(parts));

const hint = (text: string, tone = ''): string => `<div class="hint${tone}">${text}</div>`;

/** ` name` when it applies, nothing otherwise: an attribute or a class. */
const when = (applies: boolean, name: string): string => (applies ? ` ${name}` : '');

const button = (command: string, id: string, label: string, off = false): string =>
  `<button type="button" class="run" data-command="${command}" data-id="${id}"${when(off, 'disabled')}>${escape(label)}</button>`;

/** The press that a part of the card is there for. */
const mainButton = (command: string, id: string, label: string, off: boolean): string => button(command, id, label, off).replace('class="run"', 'class="run primary"');

// ---------------------------------------------------------------- the versions

/** One CLI of this server. */
interface Cli extends Kind {
  /** The bare version number, or empty when it is not known. */
  readonly version: string;
  /** What is said of it: the number, or why there is none. */
  readonly said: string;
  readonly newest: Newest;
}

const NOT_ASKED: Newest = { version: '', reading: true };

function clisOf(catalog: Catalog, shown: ManageShown): readonly Cli[] {
  return KINDS.flatMap((kind): Cli[] => {
    const of = catalog.vendors.filter((one) => one.runtime === kind.runtime);
    const health = of.map((one) => one.health).find((one) => one !== undefined);

    return of.length === 0 ? [] : [{ ...kind, ...versionSaid(health), newest: shown.newest[kind.runtime] ?? NOT_ASKED }];
  });
}

function versionSaid(health: CliHealth | undefined): { readonly version: string; readonly said: string } {
  if (health === undefined) {
    return { version: '', said: 'not reported by this server' };
  }
  if (!health.cliFound) {
    return { version: '', said: `not found${noteOf(health)}` };
  }
  const version = parseCliVersion(health.version);

  return { version, said: version || `not known${noteOf(health)}` };
}

const noteOf = ({ note }: CliHealth): string => (note.length > 0 ? ` (${note})` : '');

const isBehind = (cli: Cli): boolean => updateAvailable(cli.version, cli.newest.version);

function newestSaid(cli: Cli): string {
  if (cli.newest.version.length === 0) {
    return cli.newest.reading ? 'Reading…' : 'not known';
  }

  return isBehind(cli) ? `<span class="ts-behind">⬆ ${escape(cli.newest.version)}</span>` : newestOrJust(cli);
}

const newestOrJust = (cli: Cli): string => (cli.version.length > 0 ? '<span class="ts-good">newest</span>' : escape(cli.newest.version));

/** `claude 2.1.358 · codex (GPT) 0.180.0 ⬆ 0.181.0`, for a card on which nothing can be pressed. */
function versionLine(clis: readonly Cli[]): string {
  const one = (cli: Cli): string => `${escape(cli.label)} ${escape(cli.said)}${isBehind(cli) ? ` ${newestSaid(cli)}` : ''}`;

  return clis.length === 0 ? '' : `<div class="ts-versions">${clis.map(one).join(' · ')}</div>`;
}

const commandWithCopy = (server: string, cli: Cli): string => `<code>${cli.command}</code> ${button('copyTeamCliCommand', idOf(server, cli.runtime), 'Copy')}`;

// ---------------------------------------------------------------- the update

const STEPS: Readonly<Record<string, string>> = { waiting: 'Waiting', downloading: 'Downloading', checking: 'Checking', trying: 'Trying one review', switching: 'Switching' };
const STEPS_BACK: readonly string[] = ['waiting', 'switching'];

/** How long the end of a change stays on the card. */
const SAID_FOR_MS = 24 * 60 * 60 * 1000;

function chips(operation: CliOperation): string {
  const steps = operation.kind === 'back' ? STEPS_BACK : Object.keys(STEPS);
  const at = steps.indexOf(operation.step);
  const mark = (place: number): string => (place < at ? 'past' : place === at ? 'now' : 'next');

  return `<ol class="ts-steps">${steps.map((step, place) => `<li class="${mark(place)}"${place === at ? ' aria-current="step"' : ''}>${STEPS[step]}</li>`).join('')}</ol>`;
}

const inUse = (operation: CliOperation): string => (operation.from.length > 0 ? ` Reviews go on with ${escape(operation.from)}.` : '');

const running = (operation: CliOperation, now: number): string =>
  `<div class="hint" role="status">Started by ${escape(operation.by)} at ${clock(Date.parse(operation.startedUtc), now)}.${inUse(operation)}</div>${chips(operation)}`;

/** What a finished change came to. */
function ended(operation: CliOperation, at: number, now: number): string {
  const when = clock(at, now);
  if (operation.step === 'failed') {
    const stays = operation.from.length > 0 ? ` ${escape(operation.from)} stays in use.` : '';

    return hint(`${operation.kind === 'back' ? 'Not changed' : 'Not updated'} (${when}). ${escape(operation.reason)}${stays}`, ' ts-bad');
  }

  return hint(doneSaid(operation, when), ' ts-good');
}

function doneSaid(operation: CliOperation, when: string): string {
  if (operation.kind === 'back') {
    return `Back to ${escape(operation.to)} since ${when}.`;
  }

  return operation.to === operation.from ? `Looked at ${when}: ${escape(operation.to)} is still the newest. Nothing was changed.` : `Updated at ${when}. One review was tried with it.`;
}

function operationSaid(operation: CliOperation, now: number): string {
  if (isRunning(operation)) {
    return running(operation, now);
  }
  const at = Date.parse(operation.endedUtc ?? '');

  return now - at < SAID_FOR_MS ? ended(operation, at, now) : '';
}

/** What the table of one card is drawn from. */
interface Board {
  readonly server: string;
  readonly manage: Manage;
  readonly shown: ManageShown;
}

/** Only one change runs on a server at a time. */
const isTaken = ({ manage, shown }: Board): boolean => shown.asking.length > 0 || isRunning(manage.operation);

/** An update is worth a press when there is a newer version, and when nobody can say whether there is one. */
const isWorthAsking = (cli: Cli): boolean => cli.version.length === 0 || isBehind(cli) || (cli.newest.version.length === 0 && !cli.newest.reading);

const failedHere = ({ manage }: Board, cli: Cli): boolean => manage.operation?.step === 'failed' && manage.operation.kind === 'update' && manage.operation.runtime === cli.runtime;

function updatePress(board: Board, cli: Cli): string {
  const words = board.shown.asking === cli.runtime ? 'Asking…' : failedHere(board, cli) ? 'Try again' : 'Update';

  return isWorthAsking(cli) ? mainButton('updateTeamCli', idOf(board.server, cli.runtime), words, isTaken(board)) : '';
}

function backPress(board: Board, cli: Cli): string {
  const previous = board.manage.previous?.[cli.runtime];

  return previous === undefined ? '' : button('backTeamCli', idOf(board.server, cli.runtime), `Go back to ${previous}`, isTaken(board));
}

/** What can be done about one CLI: here, or else on the server's own machine when there is something to do. */
function presses(board: Board, cli: Cli): string {
  if (board.manage.clis) {
    return `${updatePress(board, cli)}${backPress(board, cli)}`;
  }

  return isBehind(cli) ? commandWithCopy(board.server, cli) : '';
}

/** The line under the CLI that is being changed, or was. */
function saidOf({ manage, shown }: Board, cli: Cli): string {
  const { operation } = manage;
  const said = operation?.runtime === cli.runtime ? operationSaid(operation, shown.now) : '';

  return said.length > 0 ? `<tr class="ts-said"><td colspan="4">${said}</td></tr>` : '';
}

function cliRow(board: Board, cli: Cli): string {
  const how = presses(board, cli);
  const below = saidOf(board, cli);

  return `<tr${when(below.length > 0, 'class="ts-open"')}><th scope="row">${escape(cli.label)}</th><td>${escape(cli.said)}</td><td>${newestSaid(cli)}</td><td>${how}</td></tr>${below}`;
}

function clisTable(board: Board, clis: readonly Cli[]): string {
  const { manage, shown } = board;
  const why = manage.clis || manage.clisNote === manage.modelsNote ? '' : hint(escape(manage.clisNote));
  const refusal = shown.refusal.length > 0 ? `<div class="hint ts-bad" role="alert">${escape(shown.refusal)}</div>` : '';

  return `<h3>CLIs on this server</h3>
<table class="map ts-clis"><thead><tr><th scope="col">CLI</th><th scope="col">On the server</th><th scope="col">Newest</th><th scope="col">Update</th></tr></thead>
<tbody>${clis.map((cli) => cliRow(board, cli)).join('\n')}</tbody></table>${refusal}${why}`;
}

// ---------------------------------------------------------------- the models

const kindLabel = (runtime: string): string => KINDS.find((one) => one.runtime === runtime)?.label ?? runtime;

const labelOf = ({ id, runtime }: CatalogVendor): string => (id === runtime ? kindLabel(runtime) : `${id} (${kindLabel(runtime)})`);

function modelRow(server: string, vendor: string, row: ModelRow, saving: boolean): string {
  const id = idOf(server, vendor, row.model);
  const other = row.ticked ? button('defaultTeamModel', id, 'Make default', saving) : '';

  return `<tr><td><label><input type="checkbox" data-command="tickTeamModel" data-id="${id}"${when(row.ticked, 'checked')}${when(saving || row.last, 'disabled')}> ${escape(row.model)}</label></td>`
    + `<td>${row.isDefault ? '<span class="ts-good">default</span>' : other}</td><td class="hint">${row.where}</td></tr>`;
}

const AT_LEAST_ONE = 'At least one model stays ticked. The default is used when a person adds this model row, and for the trial review of each update.';
const CLAUDE_NAMES = ' A wrong claude name is not refused: Claude answers with its own default model.';

const TONES: Readonly<Record<string, string>> = { ok: ' ts-good', warn: ' ts-moved', bad: ' ts-bad' };

const noteSaid = ({ note }: ListShown): string => (note === undefined ? '' : `<div class="hint${TONES[note.tone]}" role="status">${escape(note.text)}</div>`);

const saveButton = (server: string, vendor: string, { saving, changed }: ListShown): string =>
  mainButton('saveTeamModels', idOf(server, vendor), saving ? 'Saving…' : `Save the ${vendor} list`, saving || !changed);

/** An open list. The box has an id, so the page knows it while a person types in it; `place` keeps a server's words out of that id. */
function openList(server: string, vendor: CatalogVendor, list: ListShown, place: string): string {
  const { saving, draft } = list;
  const rows = rowsOf(draft, vendor.models, list.known).map((row) => modelRow(server, vendor.id, row, saving)).join('\n');
  const off = when(saving, 'disabled');

  return `<div class="ts-list">${noteSaid(list)}
<table class="ts-models"><tbody>${rows}</tbody></table>
<div class="ts-add"><input type="text" id="${place}" data-team-name="${idOf(server, vendor.id)}" placeholder="Another model name" aria-label="Another model name"${off}>
<button type="button" class="run" data-team-add="${place}"${off}>Add</button></div>
${hint(`${AT_LEAST_ONE}${vendor.runtime === 'claude' ? CLAUDE_NAMES : ''}`)}
${saveButton(server, vendor.id, list)}</div>`;
}

function modelsList(server: string, vendor: CatalogVendor, list: ListShown, place: string): string {
  const words = `${list.open ? '▾' : '▸'} ${labelOf(vendor)}: ${vendor.models.length} offered`;
  const fold = `<button type="button" class="link ts-fold" aria-expanded="${list.open}" data-command="foldTeamModels" data-id="${idOf(server, vendor.id)}">${escape(words)}</button>`;

  return `<div>${fold}${list.open ? openList(server, vendor, list, place) : ''}</div>`;
}

const readOnly = (vendor: CatalogVendor): string => `<div>${escape(labelOf(vendor))}: ${vendor.models.map(escape).join(', ')}</div>`;

/** How the operator of the machine allows it: said where nothing of a server can be changed from outside. */
const HOW_TO_ALLOW = 'On its machine: set <code>Coai__RemoteManagement=true</code> for the server and restart it. deploy/README.md says how, and what it allows the admins to do.';

function modelsPart({ server, manage, shown }: Board, catalog: Catalog, card: number): string {
  const list = (vendor: CatalogVendor, at: number): string => {
    const known = shown.lists[vendor.id];

    return manage.models && known !== undefined ? modelsList(server, vendor, known, `team-model-${card}-${at}`) : readOnly(vendor);
  };
  const why = manage.models ? '' : hint(escape(manage.modelsNote));
  const how = !manage.models && manage.clisNote === manage.modelsNote ? hint(HOW_TO_ALLOW) : '';

  return `<h3>Models that this server offers</h3>\n${catalog.vendors.map(list).join('\n')}${why}${how}`;
}

// ---------------------------------------------------------------- the whole part

const ADMINS_ONLY = 'Only an admin of this server can update a CLI or change the models.';

/** A server from before this page. Its version is not named: which one is enough is not known here. */
function tooOld(server: string, clis: readonly Cli[]): string {
  const behind = clis.filter(isBehind);
  const now = behind.length === 0 ? '' : ` To update a CLI now, run this on the server: ${behind.map((cli) => commandWithCopy(server, cli)).join(' ')}`;

  return `${versionLine(clis)}${hint(`This server is too old to be changed from here. Update the Team server first.${now}`)}`;
}

/**
 * @param card the place of the server on the page, for the ids of its boxes
 */
export function manageHtml(server: string, catalog: Catalog | undefined, shown: ManageShown | undefined, card: number): string {
  if (catalog === undefined || shown === undefined) {
    return '';
  }
  const clis = clisOf(catalog, shown);
  if (!catalog.isAdmin) {
    return `${versionLine(clis)}${hint(ADMINS_ONLY)}`;
  }

  return changeable({ server, shown }, catalog, clis, card);
}

function changeable(board: Omit<Board, 'manage'>, catalog: Catalog, clis: readonly Cli[], card: number): string {
  const { manage } = catalog;

  return manage === undefined ? tooOld(board.server, clis) : `${clisTable({ ...board, manage }, clis)}\n${modelsPart({ ...board, manage }, catalog, card)}`;
}

export const TEAM_MANAGE_CSS = `
  .catalog .ts-row { border: 1px solid var(--vscode-panel-border); border-radius: 4px; padding: 10px 14px; margin: 0 0 12px; }
  .ts-row h3 { margin: 12px 0 4px; font-size: 1em; }
  .ts-row .ts-clis { width: 100%; margin: 0; }
  .ts-row .ts-clis th[scope="row"] { font-weight: 600; }
  .ts-row .ts-clis tr.ts-open > * { border-bottom: none; }
  .ts-row .ts-clis button, .ts-row .ts-models button, .ts-row .ts-add button { width: auto; margin: 0 6px 0 0; }
  .ts-row .ts-good, .ts-row .hint.ts-good { color: var(--vscode-charts-green); opacity: 1; }
  .ts-row .ts-behind, .ts-row .hint.ts-moved { color: var(--vscode-charts-yellow); opacity: 1; }
  .ts-row .ts-bad, .ts-row .hint.ts-bad { color: var(--vscode-errorForeground); opacity: 1; }
  .catalog .ts-row button.run { background: var(--vscode-button-secondaryBackground); color: var(--vscode-button-secondaryForeground); }
  .catalog .ts-row button.run.primary { background: var(--vscode-button-background); color: var(--vscode-button-foreground); }
  .ts-row .ts-steps { display: flex; flex-wrap: wrap; gap: 6px; list-style: none; margin: 4px 0; padding: 0; }
  .ts-row .ts-steps li { border: 1px solid var(--vscode-panel-border); border-radius: 10px; padding: 1px 10px; }
  .ts-row .ts-steps .past { color: var(--vscode-charts-green); }
  .ts-row .ts-steps .now { border-color: var(--vscode-charts-blue); color: var(--vscode-charts-blue); font-weight: 600; }
  .ts-row .ts-steps .next { opacity: .6; }
  .ts-row .ts-fold { color: var(--vscode-foreground); padding: 2px 0; text-align: left; font-size: 1em; text-decoration: none; }
  .ts-row .ts-list { margin: 2px 0 10px 16px; }
  .ts-row .ts-models td { padding: 2px 16px 2px 0; }
  .ts-row .ts-add { display: flex; gap: 6px; margin: 6px 0; max-width: 28em; }
  .ts-row .ts-add input { flex: 1; min-width: 0; }
  .ts-row button:disabled { opacity: .5; cursor: default; }
`;
