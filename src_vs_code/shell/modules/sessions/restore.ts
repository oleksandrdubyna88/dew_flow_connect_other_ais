// The SSH sessions that were open in this window come back after a reload or a restart (issue #1221): the ports of `src/restoreTabs.ts` and `src/openTabs.ts` over the real window. The rules are in those two files.
import { existsSync } from 'node:fs';
import { dirname, join } from 'node:path';
import * as vscode from 'vscode';
import type { CredsMcpClient } from '../../../src/credsMcpClient';
import { realClock } from '../../../src/credsMcpSession';
import { CREDS_EXTENSION_FOLDER } from '../../../src/credsRoad';
import { uniqueTitleMatch } from '../../../src/credsSessionContract';
import { notify } from '../../../src/notify';
import { OpenTabs, type OpenTab } from '../../../src/openTabs';
import { RestoreTabs, type Look, type Where } from '../../../src/restoreTabs';
import { attachSession, reconnectAttach, type CommandResult } from '../../../src/sessionCommands';
import { isLocalId } from '../../../src/sessionLocalId';
import type { ProvisionalRecords } from '../../../src/sessionRecordConfirm';
import type { SessionsController, TitledSession } from '../../../src/sessionsController';
import type { LocalPort } from '../../../src/sessionsLocal';
import { laneKeyOf, type SessionsLane } from '../../../src/sessionsLane';
import type { AttachAnswer, SessionsReconnector, TabKeeper } from '../../../src/sessionsReconnector';
import { OPEN_TABS_KEY } from '../../ids';

/** What this file needs of the window's parts; the window of `index.ts` extends it. */
export interface RestoreParts {
  readonly client: CredsMcpClient;
  readonly controller: SessionsController;
  /** The one lane of the person's session calls: one at a time, one per session (issue #1141). */
  readonly lane: SessionsLane;
  readonly reconnector: SessionsReconnector;
  /** The records of new sessions, kept provisional until their terminal has proved itself (re-review finding 4). */
  readonly provisional: ProvisionalRecords;
  /** The SSH sessions that are open in a tab of this window (issue #1221). */
  readonly tabs: OpenTabs;
  /** Whether this is still the window of the module. */
  readonly live: () => boolean;
}

/** How long the start of the creds extension is waited for in one look; it goes on by itself meanwhile. */
const ACTIVATE_MS = 20_000;

const NOT_INSTALLED = 'the CredsForDevs extension is not active in this editor';
const NOT_ANNOUNCED = 'CredsForDevs did not open its door for agents in this window';
const NO_HOSTS = 'creds lists no host entry';

/** The saved session that a title names, when it names exactly one. */
const named = (controller: SessionsController, title: string): TitledSession | undefined => uniqueTitleMatch(title, controller.titledSessions(), controller.hostChoices());

/** The saved sessions that have a terminal in this window now. */
const openHere = (controller: SessionsController): readonly TitledSession[] => vscode.window.terminals.filter((one) => one.exitStatus === undefined).flatMap((one) => named(controller, one.name) ?? []);

const hasTab = (controller: SessionsController, tab: OpenTab): boolean => openHere(controller).some((one) => one.hostEntryId === tab.hostEntryId && one.session === tab.sessionName);

export const openTabsOf = (context: vscode.ExtensionContext): OpenTabs => new OpenTabs(context.workspaceState, OPEN_TABS_KEY, realClock);

/** The keeper of the reconnector: a tab that creds opened in ANOTHER window of the editor is not one of this window's. */
export const keeperOf = (tabs: OpenTabs, controller: SessionsController): TabKeeper => ({
  opened: (tab) => { if (hasTab(controller, tab)) { tabs.opened(tab); } },
  forget: (tab) => { tabs.forget(tab); },
  forgetSoon: (tab) => { tabs.forgetSoon(tab); },
});

/**
 * Arms the reconnect of every saved session whose terminal is open in this window and has none: the terminals that the editor revived by itself after a reload (this PC, a WSL distro), and all of them after a restart
 * of the extension host. Nothing is opened. A new session that is still being confirmed is left to its confirmation.
 */
export function trackOpen(parts: RestoreParts): void {
  for (const one of openHere(parts.controller).filter((each) => isFree(parts, each))) {
    parts.reconnector.attached(rowOf(parts, one), one.session, one.terminal);
  }
}

/** The row of an open session (it has one: its title was matched with the rows). */
const rowOf = (parts: RestoreParts, one: TitledSession): string => parts.controller.rowKeyOf(one.hostEntryId ?? '', one.session) ?? '';

/** Whether nothing follows the session yet. */
const isFree = (parts: RestoreParts, one: TitledSession): boolean => rowOf(parts, one) !== '' && parts.reconnector.stateOf(rowOf(parts, one)) === undefined && !parts.provisional.proving(one.hostEntryId ?? '', one.session, one.terminal);

/** Waits for `work`, at most `ms`. */
async function atMost(work: Promise<unknown>, ms: number): Promise<void> {
  let timer: NodeJS.Timeout | undefined;
  await Promise.race([work, new Promise((resolve) => { timer = setTimeout(resolve, ms); })]);
  clearTimeout(timer);
}

/** Starts the creds extension in this window, as opening its view does: it does not start by itself. Whether it runs. Asked before the tabs come back and before a command of the person that needs creds (issue #1243). */
export async function credsRuns(): Promise<boolean> {
  const creds = vscode.extensions.getExtension(CREDS_EXTENSION_FOLDER);
  if (creds?.isActive === false) {
    await atMost(Promise.resolve(creds.activate()).catch(() => undefined), ACTIVATE_MS);
  }

  return creds?.isActive === true;
}

/** Whether creds has announced THIS window: the note by which creds-mcp finds a window. Without it creds-mcp asks another window, and the tab would open there. */
const announced = (context: vscode.ExtensionContext): boolean => existsSync(join(dirname(context.globalStorageUri.fsPath), CREDS_EXTENSION_FOLDER, 'endpoints', `window-${process.pid}.json`));

async function notReady(context: vscode.ExtensionContext, parts: RestoreParts): Promise<string | undefined> {
  if (!await credsRuns()) {
    return NOT_INSTALLED;
  }

  // The window may have ended while creds started: a read now would start a creds MCP child that nobody ends.
  return parts.live() && announced(context) ? unread(parts) : NOT_ANNOUNCED;
}

/** Reads the list of creds; the sentence of why it cannot be used. */
async function unread(parts: RestoreParts): Promise<string | undefined> {
  parts.controller.refresh();
  await parts.controller.items();
  const failure = parts.controller.readFailure();
  if (failure !== undefined) {
    return failure;
  }

  return parts.controller.hostChoices().length === 0 ? NO_HOSTS : undefined;
}

function lookAt(parts: RestoreParts, tab: OpenTab): Look {
  const key = keyOf(parts, tab);
  if (key === undefined) {
    return 'gone';
  }
  if (hasTab(parts.controller, tab)) {
    return 'open';
  }

  return parts.controller.targetOf(key) === undefined ? 'no-host' : 'attach';
}

const keyOf = (parts: RestoreParts, tab: OpenTab): string | undefined => parts.controller.rowKeyOf(tab.hostEntryId, tab.sessionName);

/** The attach of the reconnect (attach only: it never makes a session and starts nothing in one), in the window's one lane. */
async function attach(parts: RestoreParts, tab: OpenTab, turn: () => boolean, answered: (result: CommandResult) => void): Promise<CommandResult | undefined> {
  let sent = true;
  const call = (): Promise<CommandResult> => {
    const target = turn() ? parts.controller.targetOf(keyOf(parts, tab) ?? '') : undefined;
    sent = target !== undefined;

    return target === undefined ? Promise.resolve({ sentence: '', changed: false }) : attachSession(parts.client, target, 'attach-only').then((result) => { answered(result); return result; });
  };
  const result = await parts.lane.run(laneKeyOf({ hostEntryId: tab.hostEntryId, name: tab.sessionName, id: '' }), call);

  return sent ? result : undefined;
}

/** The attach of a reconnect, attach only. One of creds takes its turn in the lane, so tabs that lost their connections together ask creds one after another; when its turn comes and its session was attached or closed meanwhile, nothing is sent. */
export function reconnectInLane(open: Pick<RestoreParts, 'client' | 'controller' | 'lane' | 'reconnector'>, local: LocalPort, key: string): Promise<AttachAnswer> {
  const target = open.controller.targetOf(key);
  if (target === undefined || isLocalId(target.hostEntryId)) {
    return reconnectAttach(local, target);
  }
  const call = (): Promise<AttachAnswer & { readonly busy?: true }> => (open.reconnector.stateOf(key)?.phase === 'attaching' ? reconnectAttach(open.client, open.controller.targetOf(key)) : Promise.resolve({ kind: 'failed' }));

  return open.lane.run(laneKeyOf({ hostEntryId: target.hostEntryId, name: target.session, id: key }), call) ?? Promise.resolve({ kind: 'failed' });
}

/** Tracks the tab of the session as after a click, when it is in this window. */
function track(parts: RestoreParts, tab: OpenTab, result: CommandResult | undefined): Where {
  if (!hasTab(parts.controller, tab)) {
    return result?.windowPid === process.pid ? 'ended' : 'elsewhere';
  }
  // Every open terminal that nothing follows yet, this one included.
  trackOpen(parts);

  return 'here';
}

/** `“work” on vm1`: two hosts may each have a session of one name. */
function labelOf(parts: RestoreParts, tab: OpenTab): string {
  const vm = parts.controller.sessionOfRow(keyOf(parts, tab) ?? '')?.vm;

  return vm === undefined ? `“${tab.sessionName}”` : `“${tab.sessionName}” on ${vm}`;
}

const sayMissed = (message: string): void => {
  void notify({ as: 'warning', class: 'outcome', source: 'sessions', code: 'sessions-tabs-not-restored', title: 'SSH sessions that were open here and are not attached again:', shown: message });
};

/** The one pass of a window. */
export const restoreOf = (context: vscode.ExtensionContext, parts: RestoreParts): RestoreTabs => new RestoreTabs({
  tabs: parts.tabs,
  clock: realClock,
  notReady: () => notReady(context, parts),
  look: (tab) => lookAt(parts, tab),
  attach: (tab, turn, answered) => attach(parts, tab, turn, answered),
  track: (tab, result) => track(parts, tab, result),
  phase: (tab) => { const key = keyOf(parts, tab); return key === undefined ? undefined : parts.reconnector.stateOf(key)?.phase; },
  label: (tab) => labelOf(parts, tab),
  say: sayMissed,
  live: parts.live,
});
