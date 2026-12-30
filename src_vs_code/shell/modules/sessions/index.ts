// The `sessions` module (v2 epoch 4 E2, story s2): the view of the SAVED sessions, read through the creds MCP.
// `../../measure` FIRST: this bundle's own copy of the recorder evaluates before anything else here, and that moment is `moduleEval:sessions`.
//
// The shell loads this module when the view `coai.sessions` first asks for its rows or one of its commands runs, and never at activation. It makes the
// window's one creds MCP client and one controller on first use; opening the view is one `creds_folders` call and one `creds_list` call and no ssh connection.
// The client's child (the creds MCP and its tree) ends in `deactivate`. This bundle holds no once-per-host state (`forbidInputs` of its bundle).
import { mark } from '../../measure';
import { createHash, randomUUID } from 'node:crypto';
import { homedir, hostname, userInfo } from 'node:os';
import * as vscode from 'vscode';
import { CredsMcpClient } from '../../../src/credsMcpClient';
import { realClock } from '../../../src/credsMcpSession';
import { factsWithRoad, findCredsRoad, hostRoadPorts, type RoadAnswer } from '../../../src/credsRoad';
import { GREET_FIELD, NAMED_START_FIELDS, NO_CLAUDE_ID_SENTENCE, updateCredsNamedSentence } from '../../../src/credsSessionContract';
import { SPIKE_FACTS } from '../../../src/credsSpikeFacts';
import { notify, notifyAndAsk, notifyThen } from '../../../src/notify';
import { hostPicks, hostsForNew, nameBoxProblem, resumeBoxProblem, type HostsAnswer } from '../../../src/sessionAsk';
import { attachSession, createSession, noTargetSentence, reconnectAttach, removeAfterEnd, removeSession, resumeSession, rowIdOf, type CommandResult, type CreateInput, type PendingSaves, type SessionTarget } from '../../../src/sessionCommands';
import { endSession, endThenRemove, isGone, type EndResult } from '../../../src/sessionEnd';
import { batchSummary, LANE_BUSY_SENTENCE, laneKeyOf, resumeAllPlan, runBatch, SessionsLane, type BatchItem, type BatchOutcome } from '../../../src/sessionsLane';
import { armAfterRefresh, ProvisionalRecords, type Confirmed } from '../../../src/sessionRecordConfirm';
import { keepRecordsInSync, SavedRecords, type SavedRecord } from '../../../src/sessionRecords';
import { SessionsController, type HostChoice } from '../../../src/sessionsController';
import { createBusySentence, LateOpens } from '../../../src/sessionsLate';
import { SessionsReconnector, type SayWhy } from '../../../src/sessionsReconnector';
import { LOCAL_DISTRO_CLASS, isLocalId } from '../../../src/sessionLocalId';
import { keepLocalUser, LocalPort, localChoices, localUserOf, openableHere, realLocalExec, runningSessions, type LocalChoice, type LocalHere, type LocalLaunch, type LocalWindow, type RunningSessions } from '../../../src/sessionsLocal';
import { system32 } from '../../../src/processLauncher';
import type { SessionLeaf } from '../../../src/sessionsTree';
import { waitingCallOf, type ViewItem } from '../../../src/sessionsView';
import type { SessionsModule } from '../../lazy';
import { pasteImage } from './pasteImage';

mark('sessionsBody');

interface Window {
  readonly client: CredsMcpClient;
  /** Whether the road to the creds MCP was found when this window was made; a window without one is made again when the view is read again (the person may have installed creds meanwhile). */
  readonly roadFound: boolean;
  readonly controller: SessionsController;
  /** The saved records, in coai's own storage (`globalState`): the sessions that were made from the view. */
  readonly records: SavedRecords;
  readonly reconnector: SessionsReconnector;
  /** The records of new sessions, kept provisional until their terminal has proved itself (re-review finding 4). */
  readonly provisional: ProvisionalRecords;
  /** What is done with an "opened" that creds answers after coai stopped waiting (re-review finding 5). */
  readonly late: LateOpens;
  /** The one lane of the person's session calls: one at a time, one per session (issue #1141). */
  readonly lane: SessionsLane;
  /** The local road (issue #1167): the sessions of a WSL distro or of this machine, with no creds. */
  readonly local: LocalPort;
  readonly here: LocalHere;
  readonly subscriptions: readonly vscode.Disposable[];
}

let window: Window | undefined;
/** The provider's own "read again" (set by `children`): the controller and the client's waiting list reach the view only through it. */
let fire: () => void = () => undefined;

/** Where the creds MCP is for this host (`credsRoad.ts`): the Windows storage folder of the creds extension, or the Linux half of a Remote-WSL host. */
const roadOf = (context: vscode.ExtensionContext): RoadAnswer => findCredsRoad(hostRoadPorts(context.globalStorageUri.fsPath, homedir()));

/** A record of a new session was written: the view is drawn again, and when its terminal is still open the reconnect is armed for the row (re-review round 2, finding 0). */
function confirmedRecord(info: Confirmed): Promise<void> {
  const open = window;
  if (open === undefined) {
    return Promise.resolve();
  }
  open.controller.recordsChanged();
  const rowKey = (record: SavedRecord): string => open.controller.rowKeyOf(record.hostEntryId, record.sessionName) ?? `record:${record.hostEntryId}/${record.sessionName}`;

  return armAfterRefresh(info, open.controller.items(), rowKey, (key, session, terminal, started) => { open.reconnector.attached(key, session, terminal, started); }, () => window === open);
}

/** The label of the button of the one message of a stopped reconnect. */
const ATTACH_AGAIN = 'Attach again';

/** The one message of a reconnect that ended: it gave up after its tries, the session ended by itself, or an attach that no retry mends was stopped (with the button for the manual attach). */
function sayReconnect(message: string, why: SayWhy, key: string | undefined): void {
  if (why === 'stopped') {
    sayStopped(message, key);
  } else if (why === 'gave-up') {
    void notify({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-gave-up', title: 'A saved session dropped and was not attached again.', shown: message });
  } else {
    void notify({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-ended', title: 'A saved session ended and was not attached again.', shown: message });
  }
}

/** The message of an attach that no retry mends, with its button. The button may be pressed long after: the session is followed to the row that shows it then, which is not always the row of now. */
function sayStopped(message: string, key: string | undefined): void {
  const later = sessionLater(key);
  void notifyThen({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-reconnect-stopped', title: 'A saved session dropped and was not attached again.', shown: message, action: ATTACH_AGAIN }, (button) => {
    if (button === ATTACH_AGAIN) {
      void attachAgain(later());
    }
  });
}

/** Asked later: the session of the row `key` of this window, as the row shows it then; `undefined` when it is gone or this window ended. */
function sessionLater(key: string | undefined): () => SessionLeaf | undefined {
  const open = window;
  const follow = open === undefined || key === undefined ? undefined : open.controller.followRow(key);

  return () => (window === open ? rowSession(follow?.()) : undefined);
}

/** The session of the row `key` of the window now. */
const rowSession = (key: string | undefined): SessionLeaf | undefined => (key === undefined ? undefined : window?.controller.sessionOfRow(key));

/** The manual attach of the button of a stopped reconnect: the same attach as the node's, for the session that its row shows now. */
async function attachAgain(session: SessionLeaf | undefined): Promise<void> {
  if (window === undefined || session === undefined) {
    saySessionRowNeeded();

    return;
  }
  await runAndFinish(window, 'coai.attachSession', session);
}

/** Ends a window that has no road and no child: its listeners go and its client is disposed. */
function retire(old: Window): void {
  endListeners(old);
  old.client.dispose();
}

/** The window's listeners and timers end: the reconnect, the provisional records and the subscriptions. */
function endListeners(open: Window): void {
  open.reconnector.dispose();
  open.provisional.dispose();
  open.subscriptions.forEach((subscription) => { subscription.dispose(); });
}

/** A window that was made without a road is ended when the road is there now (the person installed creds meanwhile); its child never started, so nothing else ends with it. */
function retireWhenRoadAppeared(context: vscode.ExtensionContext): void {
  if (window !== undefined && !window.roadFound && roadOf(context).found) {
    retire(window);
    window = undefined;
  }
}

/** The window's one client and controller, made on first use. */
/** What becomes of an open that creds answers after coai stopped waiting. */
function lateOpensOf(client: CredsMcpClient, controller: SessionsController, reconnector: SessionsReconnector, provisional: ProvisionalRecords): LateOpens {
  return new LateOpens({
    provisional,
    rowKeyOf: (hostEntryId, session) => controller.rowKeyOf(hostEntryId, session),
    lingering: (hostEntryId, session) => lingers(client, hostEntryId, session),
    attached: (key, session, terminal, started) => { reconnector.attached(key, session, terminal, started); },
    say: (message) => { void notify({ as: 'information', class: 'outcome', source: 'sessions', code: 'sessions-opened-late', title: 'Saved sessions:', shown: message }); },
  });
}

/** Whether an earlier open of this host entry and session was given up and may still be answered. */
const lingers = (client: CredsMcpClient, hostEntryId: string, session: string): boolean => client.lingering('creds_open_terminal', { entry: hostEntryId, session });

/** What the window listens to: the client's waiting list and late answers, and the terminals that open and close. */
const subscriptionsOf = (client: CredsMcpClient, controller: SessionsController, late: LateOpens): readonly vscode.Disposable[] => [
  { dispose: client.onWaiting(() => { fire(); }) },
  { dispose: client.onLate((answer) => { late.answer(answer); }) },
  vscode.window.onDidOpenTerminal(() => { controller.terminalsChanged(); }),
  vscode.window.onDidCloseTerminal(() => { controller.terminalsChanged(); }),
];

function windowOf(context: vscode.ExtensionContext): Window {
  retireWhenRoadAppeared(context);
  if (window === undefined) {
    const road = roadOf(context);
    const client = new CredsMcpClient({ facts: factsWithRoad(SPIKE_FACTS, road) });
    // The key of the records follows the person to their other machines (Settings Sync); nothing but this key is registered.
    keepRecordsInSync(context.globalState);
    const records = new SavedRecords(context.globalState);
    const here = localHereOf();
    const local = new LocalPort({ here, terminals: editorTerminals, exec: realLocalExec });
    const controller = new SessionsController(client, { terminalNames: () => vscode.window.terminals.map((terminal) => terminal.name) }, () => { fire(); }, () => { window?.reconnector.sessionsChanged(); }, records, (id) => openableHere(id, here));
    // The reconnect of a dropped session: attach only, through the attach of the node (SPEC section F). The signal is the close of the session terminal with ssh's exit code (255 = lost
    // connection; `sessionReconnect.ts`); the attach asks for `attach-only`, so a reconnect never makes a session that the host no longer has.
    const reconnector = new SessionsReconnector({
      window: vscode.window,
      clock: realClock,
      isSaved: (key, session, hostEntryId) => controller.shows(key, session, hostEntryId),
      hostOf: (key) => controller.hostOfRow(key),
      rowKeyOf: (hostEntryId, session) => controller.rowKeyOf(hostEntryId, session),
      hosts: () => controller.hostChoices(),
      attach: (key) => { const target = controller.targetOf(key); return reconnectAttach(target !== undefined && isLocalId(target.hostEntryId) ? local : client, target); },
      say: (message, why, key) => { sayReconnect(message, why, key); },
    });
    const provisional = new ProvisionalRecords({
      window: vscode.window,
      clock: realClock,
      add: (record) => records.add(record),
      say: (message) => { void notify({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-record-dropped', title: 'A new session was not saved.', shown: message }); },
      confirmed: (info) => confirmedRecord(info),
      hosts: () => controller.hostChoices(),
      closedWhileConfirming: (terminal) => { reconnector.terminalClosed(terminal); },
    });
    const late = lateOpensOf(client, controller, reconnector, provisional);
    window = {
      client,
      roadFound: road.found,
      controller, records, reconnector, provisional,
      late, lane: new SessionsLane(realClock), local, here,
      subscriptions: subscriptionsOf(client, controller, late),
    };
  }

  return window;
}

/** 8 hex digits of a hash: what a local id keeps of the machine id and the host name (`sessionLocalId.ts`). */
const digest = (text: string): string => createHash('sha256').update(text).digest('hex').slice(0, 8);

/** The kind of this window: Windows, a WSL distro (its own `WSL_DISTRO_NAME`), or another Linux or macOS. */
function localWindowOf(): LocalWindow {
  if (process.platform === 'win32') {
    return { kind: 'windows', system32: system32() };
  }
  const distro = process.env['WSL_DISTRO_NAME'] ?? '';

  return LOCAL_DISTRO_CLASS.test(distro) ? { kind: 'wsl', distro } : { kind: 'unix' };
}

/** The OS user of this window, when it is not a Windows window (a WSL distro's user is not known from Windows). */
function ownUser(): string | undefined {
  try {
    return process.platform === 'win32' ? undefined : userInfo().username;
  } catch {
    return undefined;
  }
}

/** What this window is for the local road: the editor's machine id (the same in a Windows window and in a WSL window of that PC) and the host name, both hashed; the shown host name; the window; home; user. */
function localHereOf(): LocalHere {
  const full = hostname();
  const shown = (full.split('.')[0] ?? '').replace(/[^\w-]/gu, '').slice(0, 63);

  return { machine: digest(vscode.env.machineId), host: digest(full), hostLabel: shown === '' ? 'this PC' : shown, window: localWindowOf(), home: homedir(), user: ownUser() };
}

/** The editor's terminals for the local road: the one of a title is shown, or a new one starts and is shown. */
const editorTerminals = {
  show: (name: string): boolean => {
    const found = vscode.window.terminals.find((terminal) => terminal.name === name);
    found?.show();

    return found !== undefined;
  },
  open: (launch: LocalLaunch): void => {
    vscode.window.createTerminal({ name: launch.name, shellPath: launch.shellPath, shellArgs: [...launch.shellArgs], ...(launch.cwd === undefined ? {} : { cwd: launch.cwd }), ...(launch.env === undefined ? {} : { env: { ...launch.env } }) }).show();
  },
};

/** The port of a session's calls: the local road for a local id, creds for any other (a local id never reaches creds). */
const portOf = (open: Window, hostEntryId: string): CredsMcpClient | LocalPort => (isLocalId(hostEntryId) ? open.local : open.client);

const COLLAPSIBLE = {
  none: vscode.TreeItemCollapsibleState.None,
  expanded: vscode.TreeItemCollapsibleState.Expanded,
  collapsed: vscode.TreeItemCollapsibleState.Collapsed,
} as const;

/** The `TreeItem` of one row. */
function treeItem(row: ViewItem): vscode.TreeItem {
  const item = new vscode.TreeItem(row.label, COLLAPSIBLE[row.collapsible]);
  item.id = row.id;
  if (row.description !== '') {
    item.description = row.description;
  }
  item.tooltip = row.tooltip;
  item.contextValue = row.contextValue;
  if (row.icon !== '') {
    item.iconPath = new vscode.ThemeIcon(row.icon, row.iconColor === undefined ? undefined : new vscode.ThemeColor(row.iconColor));
  }

  return item;
}

/** How a command ended, for the notice: a creds older than the session road, something done (a terminal opened, or creds changed something), or a refusal. */
function endOf(result: CommandResult): 'update' | 'done' | 'refused' {
  if (result.update === true) {
    return 'update';
  }

  return result.changed || result.opened === true ? 'done' : 'refused';
}

/** Tells the person what a command came to, and reads the tree again when creds changed something. A refusal changes nothing and is shown in creds' own words; a creds that is older than the session road is a notice of its own ("update creds"), and a terminal that opened is an outcome, not a refusal. */
function report(result: CommandResult, open: Window): void {
  const end = endOf(result);
  if (end === 'update') {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-creds-update', title: 'Saved sessions need a newer creds:', shown: result.sentence });
  } else if (end === 'done') {
    void notify({ as: 'information', class: 'outcome', source: 'sessions', code: 'sessions-command-done', title: 'Saved sessions:', shown: result.sentence });
    refreshIfChanged(result.changed, open);
  } else {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-command-refused', title: 'Saved sessions, not done:', shown: result.sentence });
  }
}

/** A record was added or removed: the view is built again from what creds answered, which is not asked again. */
const refreshIfChanged = (changed: boolean, open: Window): void => {
  if (changed) {
    open.controller.recordsChanged();
  }
};

/** The name and the optional resume id of a new session. A cancel at either question ends it with nothing sent. */
async function askNameAndResume(host: HostChoice): Promise<CreateInput | undefined> {
  const name = await vscode.window.showInputBox({ prompt: 'The name of the tmux session', validateInput: nameBoxProblem });
  if (name === undefined) {
    return undefined;
  }
  const resume = await vscode.window.showInputBox({ prompt: 'The id of a Claude session to resume (leave empty for a new one)', validateInput: resumeBoxProblem });

  return resume === undefined ? undefined : { hostEntryId: host.id, sessionName: name, hostName: host.name, user: host.user, hostFolder: host.folder, resumeId: resume === '' ? undefined : resume };
}

/** Shows the loading state of the host list while it is read: a progress line in the status bar, which ends with the read. */
const showLoading = (work: Promise<unknown>): Promise<unknown> =>
  Promise.resolve(vscode.window.withProgress({ location: vscode.ProgressLocation.Window, title: 'Saved sessions: reading the host entries from creds…' }, () => work));

/** A row of the first question: a local target (issue #1167) or a creds host entry. */
type TargetPick = vscode.QuickPickItem & ({ readonly local: LocalChoice } | { readonly host: HostChoice });

/** The rows of the first question: the local targets first, then the creds host entries. */
function targetPicks(locals: readonly LocalChoice[], hosts: readonly HostChoice[]): readonly TargetPick[] {
  return [
    ...locals.map((one): TargetPick => ({ label: `$(terminal-linux) ${one.label}`, description: one.own ? 'this machine · local, no creds' : 'local, no creds', local: one })),
    ...hostPicks(hosts).map((one): TargetPick => ({ label: one.label, description: one.description, host: one })),
  ];
}

/** The questions of a new session: where (a local target or a creds host entry), then the name and an optional Claude session id; a local target may adopt a running tmux session instead. */
async function createCommand(open: Window): Promise<void> {
  const [locals, answer] = await Promise.all([localChoices(open.here, realLocalExec), hostsForNew(open.controller, showLoading)]);
  const picks = targetPicks(locals.choices, answer.kind === 'hosts' ? answer.hosts : []);
  const note = noteOf(locals.note, answer);
  if (picks.length === 0) {
    void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-host-entry', title: 'Saved sessions, not done:', shown: note });

    return;
  }
  await pickedTarget(open, await vscode.window.showQuickPick(picks, { placeHolder: note === '' ? 'Where the new session runs: a local target, or a host entry of creds' : `Where the new session runs. ${note}` }));
}

/** What is said above the targets: why the WSL distros or the creds host entries are not there. */
const noteOf = (localNote: string, answer: HostsAnswer): string => [localNote, answer.kind === 'none' ? answer.sentence : ''].filter((part) => part !== '').join(' ');

/** The picked target: a local one goes to its own question (new or adopt), a creds host entry to the name and the id. */
async function pickedTarget(open: Window, picked: TargetPick | undefined): Promise<void> {
  if (picked === undefined) {
    return;
  }
  await ('local' in picked ? localCommand(open, picked.local) : createIfAsked(open, await askNameAndResume(picked.host)));
}

/** Makes the session the person described; nothing when they cancelled a question. */
async function createIfAsked(open: Window, input: CreateInput | undefined): Promise<void> {
  if (input !== undefined) {
    await createWith(open, input);
  }
}

/** A row of the second question of a local target: a new tmux session, or a running one to adopt. */
type LocalPick = vscode.QuickPickItem & { readonly adopt?: string };

/** A local target: a new tmux session, or one that runs there already (adopt). */
async function localCommand(open: Window, choice: LocalChoice): Promise<void> {
  // The list starts a stopped distro, so the OS user (what the record shows) is read beside it.
  const [running, user] = await vscode.window.withProgress({ location: vscode.ProgressLocation.Window, title: `Saved sessions: listing the tmux sessions of ${choice.label}…` }, () => Promise.all([runningSessions(choice.id, open.here, realLocalExec), localUserOf(choice.id, open.here, realLocalExec)]));
  const placeHolder = `${choice.label}: a new tmux session, or adopt a running one${running.kind === 'failed' ? `. ${running.sentence}` : ''}`;
  const picked = await vscode.window.showQuickPick(localPicks(open, choice.id, running), { placeHolder });
  const host: HostChoice = { id: choice.id, name: choice.label, user, folder: '' };
  if (picked === undefined) {
    return;
  }
  await (picked.adopt === undefined ? createIfAsked(open, await askNameAndResume(host)) : adopt(open, host, picked.adopt));
}

/** The rows of the second question: a new session first, then the running ones (a saved one says that adopting it again sets its id). */
function localPicks(open: Window, id: string, running: RunningSessions): readonly LocalPick[] {
  const saved = new Set(open.records.list().filter((one) => one.hostEntryId === id).map((one) => one.sessionName));
  const names = running.kind === 'names' ? running.names : [];

  return [
    { label: '$(add) New tmux session…' },
    ...names.map((name): LocalPick => ({ label: name, description: saved.has(name) ? 'running · saved already (adopting sets its Claude id)' : 'running · adopt it', adopt: name })),
  ];
}

/** Adopt: the running tmux session is saved in coai with the Claude session id that the person pastes (or none); nothing is started, and Attach or Resume on its row opens it. */
async function adopt(open: Window, host: HostChoice, name: string): Promise<void> {
  const id = await vscode.window.showInputBox({ prompt: `The id of the Claude session that runs in “${name}”, so that Resume continues it (leave empty when it is not known)`, validateInput: resumeBoxProblem });
  if (id === undefined) {
    return;
  }
  const added = await open.records.add({ hostEntryId: host.id, sessionName: name, hostName: host.name, user: host.user, ...(id === '' ? {} : { claudeSessionId: id }) });
  report(added ? adoptedResult(host, name, id) : { sentence: `“${name}” could not be saved in coai.`, changed: false }, open);
}

/** What an adopt that was saved says: nothing started, and the id that Resume continues when one was given. */
const adoptedResult = (host: HostChoice, name: string, id: string): CommandResult => ({
  sentence: `“${name}” on ${host.name} is saved in coai. Nothing was started: Attach or Resume on its row opens it.${id === '' ? '' : ` Resume continues the Claude session ${id.toLowerCase()}.`}`,
  changed: true,
});

/**
 * A new session: the create is expected until it ends in time (a late answer is then reconciled, `sessionsLate.ts`); a terminal that opened starts a PROVISIONAL record, which is written when the terminal
 * has proved itself (`sessionRecordConfirm.ts`). The notice is the sentence of the command.
 */
async function createWith(open: Window, typed: CreateInput): Promise<void> {
  const local = isLocalId(typed.hostEntryId);
  // The local road always knows the named start; it never asks creds anything.
  const named = local ? LOCAL_NAMED : await namedOf(open);
  // The id is made BEFORE the call (only when creds knows the named start): the arguments of the call are the identity of a late answer. A session that coai already keeps an id for
  // (made again from the view) keeps that id, so its conversation is not replaced.
  const input = withMadeId(open, typed, named);
  // A local open answers at once (no dialog, no late answer); a creds open is expected until it ends in time.
  const run = (): Promise<CommandResult> => (local ? createSession(open.local, input) : open.late.expecting(input, () => createSession(open.client, input)).then((done) => done ?? { sentence: createBusySentence(input.sessionName), changed: false }));
  const result = await inLane(open, { hostEntryId: input.hostEntryId, name: input.sessionName, id: '' }, run);
  if (result.pending !== undefined && result.terminal !== undefined) {
    open.provisional.start(result.pending, result.terminal);
  }
  report(withNamedNote(result, named), open);
}

/** The create's input with the id it starts Claude with, when creds knows the named start: the id coai already keeps for this session, or a new one. */
const withMadeId = (open: Window, typed: CreateInput, named: NamedStart): CreateInput => (named.known ? { ...typed, madeId: keptId(open, typed) ?? randomUUID(), ...greetFor(named) } : typed);
/** `{greet: true}` when the creds MCP declares `greet` (creds-mcp 0.15.0): creds gives a NEW conversation its fixed first message, so Claude Code saves it before anybody types. */
const greetFor = (named: NamedStart): { readonly greet?: true } => (named.greet ? { greet: true } : {});
/** The Claude session id that coai's record of the same host entry and session already keeps, if any. */
const keptId = (open: Window, input: CreateInput): string | undefined => open.records.list().find((one) => one.hostEntryId === input.hostEntryId && one.sessionName === input.sessionName)?.claudeSessionId;

/** What the creds MCP child says of the named start: whether it knows it, the version it named (shown when it does not), and whether its tool list was read at all (a list that timed out says nothing). */
interface NamedStart {
  readonly known: boolean;
  /** True when the same child declares `greet` too. */
  readonly greet: boolean;
  readonly version: string | undefined;
  readonly unread: boolean;
}

/** The local road (a WSL distro or this machine) always knows the named start: coai starts Claude itself and never asks creds. */
const LOCAL_NAMED: NamedStart = { known: true, greet: false, version: undefined, unread: false };

/** Whether this creds knows the named start (`name`, `sessionId`, `resumeIfSaved` of creds-mcp 0.14.0), read from its `tools/list` before any session call, with the version of the same child. */
async function namedOf(open: Window): Promise<NamedStart> {
  const facts = await open.client.startFacts();

  return { known: NAMED_START_FIELDS.every((field) => facts.fields.has(field)), greet: facts.fields.has(GREET_FIELD), version: facts.version, unread: facts.listTimedOut };
}

/**
 * An opened create or resume on a creds MCP without the named start says which creds-mcp runs (the version it named), what to update, and what to do meanwhile. When the child gave no tool list in time, it is
 * not known to lack the named start: only the missing id (if any) is said, never an update.
 */
function withNamedNote(result: CommandResult, named: NamedStart): CommandResult {
  const note = result.opened !== true || named.known ? undefined : namedNote(named, result.noClaudeId === true);

  return note === undefined ? result : { ...result, sentence: `${result.sentence} ${note}` };
}

/** The note of an opened session on a creds MCP that did not show the named start: the full note, or with an unread list only the missing id (else nothing). */
const namedNote = (named: NamedStart, noClaudeId: boolean): string | undefined => (named.unread ? unreadNote(noClaudeId) : updateCredsNamedSentence(named.version, noClaudeId));

/** With an unread tool list: only the missing id, when the session has none. */
const unreadNote = (noClaudeId: boolean): string | undefined => (noClaudeId ? NO_CLAUDE_ID_SENTENCE : undefined);

/** Runs a person's call of a session in the lane: after the calls before it, and never beside another of the same session (that press is answered at once and sends nothing). */
function inLane<T extends CommandResult>(open: Window, session: { readonly hostEntryId: string; readonly name: string; readonly id: string }, call: () => Promise<T>): Promise<T | CommandResult> {
  const queued = open.lane.busyCount() > 0;
  let begin: () => void = () => undefined;
  const begun = new Promise<void>((resolve) => { begin = resolve; });
  const run = open.lane.run(laneKeyOf(session), call, () => { begin(); });
  if (run === undefined) {
    return Promise.resolve({ sentence: LANE_BUSY_SENTENCE(session.name), changed: false });
  }
  if (queued) {
    // A press while another session call runs (its creds dialog may be open) is not silent: the status bar says it waits, until its turn comes.
    void vscode.window.withProgress({ location: vscode.ProgressLocation.Window, title: `Saved sessions: “${session.name}” waits for the session call before it (a creds dialog may be open)` }, () => Promise.race([begun, run]));
  }

  return run;
}

/** The session of the row that a node's button was pressed on. */
const sessionOf = (open: Window, row: unknown): ReturnType<SessionsController['sessionOfRow']> => {
  const id = rowIdOf(row);

  return id === undefined ? undefined : open.controller.sessionOfRow(id);
};

/**
 * Resume's reader stage reads nothing, on purpose (owner's decision): creds cuts the output of `creds_exec` at 256 KB, so a read of a transcript would be cut, and every read opens a consent dialog; the resume road also refuses a
 * `Creds SSH:` title. The id is kept in the coai record instead (typed at create, or learned), and `resumeSession` takes it after the reader's: the record, then the saved command, else it attaches and says so.
 */
const readNoId = (): Promise<string | undefined> => Promise.resolve(undefined);

/** The target of a session row with what the start needs to know: whether this creds knows the named start. */
const namedTarget = (open: Window, session: SessionLeaf, named: NamedStart): SessionTarget | undefined => {
  const target = open.controller.targetOf(session.id);

  return target === undefined ? undefined : { ...target, named: named.known };
};

/** What the start of this session knows of the named start: the local road always knows it, else what creds said. */
const namedFor = (session: SessionLeaf, credsNamed: NamedStart): NamedStart => (isLocalId(session.hostEntryId) ? LOCAL_NAMED : credsNamed);

/** Runs the node's command for the session: a PERSON's attach makes the tmux session when the host has none (the reconnect never does). */
function runNode(open: Window, id: string, session: SessionLeaf, credsNamed: NamedStart): Promise<CommandResult> {
  const named = namedFor(session, credsNamed);
  const port = portOf(open, session.hostEntryId);
  const target = namedTarget(open, session, named);
  if (session.hostMissing) {
    return Promise.resolve({ sentence: noTargetSentence(session), changed: false });
  }
  if (id !== 'coai.attachSession') {
    return resumeSession(port, { target, readId: readNoId, newId: randomUUID }).then((result) => withNamedNote(result, named));
  }

  return target === undefined ? Promise.resolve({ sentence: noTargetSentence(session), changed: false }) : attachSession(port, target, 'create-or-attach');
}

async function nodeCommand(open: Window, id: string, row: unknown): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return;
  }
  await runAndFinish(open, id, session);
}

/** Runs the node's command and ends it. The row key of the session may change during the wait (a consent dialog): the row is asked again when the command has ended. */
async function runAndFinish(open: Window, id: string, session: SessionLeaf): Promise<void> {
  const follow = open.controller.followRow(session.id);
  const named = isLocalId(session.hostEntryId) ? LOCAL_NAMED : await namedOf(open);
  const result = await inLane(open, session, () => runNode(open, id, session, named));
  finishNode(open, session, result, window === open ? follow() : undefined);
}

/** The terminal that the command opened, or `undefined`. */
const openedTerminal = (result: CommandResult): string | undefined => (result.opened === true ? result.terminal : undefined);

/** A node's command ended: a terminal that opened is tracked by the reconnect under the row `key` that shows the session now (none when it was removed, or the window ended: nothing is tracked; none while the terminal is a new session's that is still being confirmed: the confirmation arms it), and the person is told. */
function finishNode(open: Window, session: SessionLeaf, result: CommandResult, key: string | undefined): void {
  afterNode(open, session, result, key);
  report(result, open);
}

/** What follows a node's command without a notice (also each session of "resume all"): the opened terminal is tracked by the reconnect, and a learned id and the OS user of a local session are kept. */
function afterNode(open: Window, session: SessionLeaf, result: CommandResult, key: string | undefined): void {
  const terminal = openedTerminal(result);
  if (terminal !== undefined && key !== undefined && !open.provisional.proving(session.hostEntryId, session.name, terminal)) {
    open.reconnector.attached(key, session.name, terminal, result.started === true);
  }
  void keepLearned(open, session, result);
  void keepLocalUser(session, result, { here: open.here, exec: realLocalExec, records: open.records }).then((changed) => { refreshIfChanged(changed, open); }, () => undefined);
}

/** A resume that read the Claude session id of a session that has a coai record: the record keeps the id, and the view is drawn again when it changed. */
async function keepLearned(open: Window, session: SessionLeaf, result: CommandResult): Promise<void> {
  if (result.learnedId !== undefined && session.source !== 'creds' && await open.records.learn(session.hostEntryId, session.name, result.learnedId)) {
    open.controller.recordsChanged();
  }
}

/** The one notice for a command that was not pressed on a session row. */
function saySessionRowNeeded(): void {
  void notify({ as: 'warning', class: 'refusal', source: 'sessions', code: 'sessions-no-session-row', title: 'Press the button on a session row of the view.' });
}

/** The label of the button of a confirmed remove. */
const REMOVE_BUTTON = 'Remove';

/** What a removal calls off: the save of a new session that still waits for the proof of its terminal, and the create whose late answer would make one. */
const pendingSavesOf = (open: Window): PendingSaves => ({
  cancel: (hostEntryId, sessionName) => {
    open.provisional.cancel(hostEntryId, sessionName);
    open.late.forgetCreate(hostEntryId, sessionName);
  },
});

/** The label of the button that removes the record without ending the tmux session. */
const REMOVE_ONLY_BUTTON = 'Remove from coai only';

/** The label of the button of the end of a tmux session. */
const END_BUTTON = 'End the tmux session';

/**
 * Remove (issue #1141, item 5). A row saved only in creds: unchanged, coai never deletes a creds entry. A row whose host entry is not here: its tmux session cannot be reached, so the one question offers
 * "Remove from coai only". Any other row: ONE question, then the tmux session is ended through creds, and the record is removed only when the session ended or was not there; otherwise the row stays and
 * the notice offers "Remove from coai only" (owner decision 2026-12-29: nothing is left running unnoticed).
 */
async function removeCommand(open: Window, row: unknown): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return;
  }
  if (session.source === 'creds') {
    report(await removeSession(open.records, session, pendingSavesOf(open)), open);

    return;
  }
  const target = endTargetOf(open, session);
  await (target === undefined ? removeOnlyAsked(open, session) : removeAndEnd(open, session, target));
}

/** The tmux session that Remove ends: none for a session that a creds entry also saves (it stays creds' own and loses coai's record only, after the question, as in E2), or whose host is not here. */
const endTargetOf = (open: Window, session: SessionLeaf): SessionTarget | undefined => (session.source === 'both' ? undefined : open.controller.targetOf(session.id));

/** Removes the record and leaves the tmux session as it is. */
async function removeOnly(open: Window, session: SessionLeaf): Promise<void> {
  report(await removeSession(open.records, session, pendingSavesOf(open)), open);
}

/** Why only coai's record goes: a creds entry also saves the session, or its host entry is not on this machine. */
const recordOnlyWhy = (session: SessionLeaf): string => (session.source === 'both'
  ? 'A creds entry also saves this session, so only coai\'s record is removed: its tmux session is not ended and the creds entry stays.'
  : 'Its host entry is not on this machine, so its tmux session cannot be reached from here and is not ended. The creds entries are not touched.');

/** A row whose tmux session coai does not end: the record can go, after the question. */
async function removeOnlyAsked(open: Window, session: SessionLeaf): Promise<void> {
  const sure = await notifyAndAsk({ as: 'warning', class: 'confirmation', source: 'sessions', code: 'sessions-remove-confirm', modal: true, title: `Remove “${session.name}” from coai's list?`, detail: recordOnlyWhy(session), actions: [REMOVE_ONLY_BUTTON] });
  if (sure === REMOVE_ONLY_BUTTON) {
    await removeOnly(open, session);
  }
}

async function removeAndEnd(open: Window, session: SessionLeaf, target: SessionTarget): Promise<void> {
  const sure = await notifyAndAsk({ as: 'warning', class: 'confirmation', source: 'sessions', code: 'sessions-remove-confirm', modal: true, title: `Remove “${session.name}” and end its tmux session?`, detail: `The tmux session on ${session.vm} is ended first: every program in it stops (Claude Code included) and unsaved work is lost. Then coai's record is removed. The creds entries are not touched.`, actions: [REMOVE_BUTTON] });
  if (sure !== REMOVE_BUTTON) {
    return;
  }
  const result = await endThenRemove(() => endQuietly(open, session, target), () => removeAfterEnd(open.records, session, pendingSavesOf(open)));
  if (result.kept === true) {
    void notifyThen({ as: 'warning', class: 'failure', source: 'sessions', code: 'sessions-remove-kept', title: 'The session was not removed:', shown: result.sentence, action: REMOVE_ONLY_BUTTON }, (button) => {
      if (button === REMOVE_ONLY_BUTTON && window === open) {
        void removeOnly(open, session);
      }
    });

    return;
  }
  report(result, open);
}

/** Ends the tmux session in the lane; while the call runs, a close of its terminal is the person's (no reconnect, no "ended" notice). */
async function endQuietly(open: Window, session: SessionLeaf, target: SessionTarget): Promise<EndResult> {
  // The mark is taken only when the lane accepts the call (a second press, answered at once, never touches the first one's mark).
  return inLane(open, session, () => endMarked(open, session, target));
}

/** The end call itself, with the row marked as the person's end while it runs; a close held meanwhile is read when it answers. */
async function endMarked(open: Window, session: SessionLeaf, target: SessionTarget): Promise<EndResult> {
  const done = open.reconnector.ending(session.id);
  let gone = false;
  try {
    const result = await endSession(portOf(open, target.hostEntryId), { hostEntryId: target.hostEntryId, session: target.session });
    gone = isGone(result.outcome);

    return result;
  } finally {
    done(gone);
  }
}

/** End the tmux session (issue #1141, item 4): one question, then the end through creds; the row stays. */
async function endCommand(open: Window, row: unknown): Promise<void> {
  const found = sessionAndTarget(open, row);
  if (found === undefined) {
    return;
  }
  const { session, target } = found;
  const sure = await notifyAndAsk({ as: 'warning', class: 'confirmation', source: 'sessions', code: 'sessions-end-confirm', modal: true, title: `End the tmux session “${session.name}” on ${session.vm}?`, detail: 'Every program in it stops (Claude Code included) and unsaved work is lost. The saved row stays: Attach or Resume makes a new session later.', actions: [END_BUTTON] });
  if (sure === END_BUTTON) {
    const result = await endQuietly(open, session, target);
    report(isGone(result.outcome) ? { ...result, changed: true } : result, open);
  }
}

/** The session of the row and its target, or `undefined` after the notice that says why there is none. */
function sessionAndTarget(open: Window, row: unknown): { readonly session: SessionLeaf; readonly target: SessionTarget } | undefined {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return undefined;
  }
  const target = open.controller.targetOf(session.id);
  if (target === undefined) {
    report({ sentence: noTargetSentence(session), changed: false }, open);
  }

  return target === undefined ? undefined : { session, target };
}

/** The minus and the plus (issue #1141, item 2): the session is taken out of "resume all" or put back; the record keeps the mark. */
async function markCommand(open: Window, row: unknown, excluded: boolean): Promise<void> {
  const session = sessionOf(open, row);
  if (session === undefined) {
    saySessionRowNeeded();

    return;
  }
  const marked = session.hostEntryId !== '' && await open.records.mark({ hostEntryId: session.hostEntryId, sessionName: session.name, hostName: session.vm }, excluded);
  report(marked ? { sentence: markedSentence(session.name, excluded), changed: true } : { sentence: `The mark of “${session.name}” could not be changed: coai keeps it with the session's host entry, and this row has none it can name. Refresh the view.`, changed: false }, open);
}

const markedSentence = (name: string, excluded: boolean): string => (excluded ? `“${name}” is excluded from resume all; Resume on its row still works.` : `“${name}” is in resume all again.`);

/** Resume all (issue #1141, item 1) on a VM row or a user row: the sessions under it, one after another through the lane, with a progress that can be cancelled and one summary. */
async function resumeAllCommand(open: Window, row: unknown): Promise<void> {
  const id = rowIdOf(row);
  if (id === undefined) {
    saySessionRowNeeded();

    return;
  }
  const plan = resumeAllPlan(open.controller.sessionsUnder(id), (session) => open.controller.targetOf(session.id) !== undefined);
  const label = open.controller.labelOf(id);
  const outcome = plan.resume.length === 0 ? NOTHING_RUN : await resumeAll(open, plan.resume, label);
  sayBatch(batchSummary(label, plan, outcome), outcome.failed.length === 0);
}

/** The one summary of "resume all": an outcome when every session it tried opened, else a warning. */
function sayBatch(summary: string, allOpened: boolean): void {
  void notify({ as: allOpened ? 'information' : 'warning', class: allOpened ? 'outcome' : 'failure', source: 'sessions', code: 'sessions-command-done', title: 'Saved sessions:', shown: summary });
}

const NOTHING_RUN: BatchOutcome = { opened: [], failed: [], notTried: [], stoppedBy: '' };

function resumeAll(open: Window, sessions: readonly SessionLeaf[], label: string): Promise<BatchOutcome> {
  return Promise.resolve(vscode.window.withProgress({ location: vscode.ProgressLocation.Notification, title: `Resume all on “${label}”`, cancellable: true }, async (progress, token) => {
    // creds is asked only when a creds session is among them: the local road never needs it, and has no dialog to warn of.
    const allLocal = sessions.every((one) => isLocalId(one.hostEntryId));
    const named = allLocal ? LOCAL_NAMED : await namedOf(open);
    const items = sessions.map((session): BatchItem => ({ key: laneKeyOf(session), name: session.name, run: () => resumeOne(open, session, named) }));
    const dialogs = allLocal ? '' : ' With “ask every time” in creds, its consent dialogs follow one after another.';
    const say = (place: number, name: string): void => { progress.report({ message: `${place} of ${items.length}: “${name}”.${dialogs}` }); };

    return runBatch(open.lane, items, say, () => token.isCancellationRequested);
  }));
}

/** One session of "resume all": the node's Resume, its terminal tracked and its id kept, without a notice of its own. */
async function resumeOne(open: Window, session: SessionLeaf, named: NamedStart): Promise<CommandResult> {
  const follow = open.controller.followRow(session.id);
  const result = await runNode(open, 'coai.resumeSession', session, named);
  afterNode(open, session, result, window === open ? follow() : undefined);

  return result;
}

/** What each command of the module does, by its id. A Map: an id like `constructor` is no command. */
const RUN = new Map<string, (open: Window, id: string, args: readonly unknown[]) => unknown>([
  ['coai.refreshSessions', (open) => { open.controller.refresh(); }],
  ['coai.cancelSessionsWait', (open, _id, args) => { open.client.cancelWaiting(waitingCallOf(args[0])); }],
  ['coai.createSession', (open) => createCommand(open)],
  ['coai.attachSession', (open, id, args) => nodeCommand(open, id, args[0])],
  ['coai.resumeSession', (open, id, args) => nodeCommand(open, id, args[0])],
  ['coai.removeSession', (open, _id, args) => removeCommand(open, args[0])],
  ['coai.endSession', (open, _id, args) => endCommand(open, args[0])],
  ['coai.excludeSession', (open, _id, args) => markCommand(open, args[0], true)],
  ['coai.includeSession', (open, _id, args) => markCommand(open, args[0], false)],
  ['coai.resumeAllSessions', (open, _id, args) => resumeAllCommand(open, args[0])],
  ['coai.pasteImage', (open) => pasteImage(open)],
]);

export const command: SessionsModule['command'] = (context, id, args) => {
  const run = RUN.get(id);
  if (run === undefined) {
    throw new Error(`ConnectOtherAIs: the command ${id} is registered by the shell for the sessions module, but the module does not run it`);
  }

  return run(windowOf(context), id, args);
};

export const children: SessionsModule['children'] = (element, changed, context) => {
  fire = changed;

  return element === undefined ? windowOf(context).controller.items().then((rows) => [...rows]) : Promise.resolve([...(element as ViewItem).children]);
};

export const credsCall: import('../../../src/hostRuntime').SessionsModuleDoor['credsCall'] = (context, tool, args) => windowOf(context).client.call(tool, args).result;

export const item: SessionsModule['item'] = (element) => treeItem(element as ViewItem);

/** The window ends: the subscriptions go, and the answer waits (a few seconds at most) until the child's tree has ended, SIGKILL included. */
export const deactivate: SessionsModule['deactivate'] = () => {
  const open = window;
  window = undefined;
  if (open === undefined) {
    return undefined;
  }
  endListeners(open);

  return open.client.stop();
};
