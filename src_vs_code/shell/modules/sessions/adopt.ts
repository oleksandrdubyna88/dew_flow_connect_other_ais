// Adopt (issues #1167 and #1233), and the reader of the window that it needs: a tmux session that runs already on a local target is saved in coai, with the conversation and the folder of the Claude that really runs in it.
import * as vscode from 'vscode';
import { realClock } from '../../../src/credsMcpSession';
import { LocalClaudes, type Claude } from '../../../src/localClaude';
import { resumeBoxProblem } from '../../../src/sessionAsk';
import type { CommandResult } from '../../../src/sessionCommands';
import type { SavedRecords } from '../../../src/sessionRecords';
import type { HostChoice } from '../../../src/sessionsController';
import { realLocalExec, type LocalHere, type RunningSessions } from '../../../src/sessionsLocal';
import { LOCAL_OPEN_KEY } from '../../ids';

/** The reader of this window: which Claude runs in its open local sessions. */
export const claudesOf = (context: vscode.ExtensionContext, records: SavedRecords, here: LocalHere, live: () => boolean, changed: () => void): LocalClaudes => new LocalClaudes({
  here, records, live, changed, exec: realLocalExec, clock: realClock,
  titles: () => vscode.window.terminals.filter((one) => one.exitStatus === undefined).map((one) => one.name),
  remember: (open) => {
    if ((context.workspaceState.get(LOCAL_OPEN_KEY) === true) !== open) {
      void context.workspaceState.update(LOCAL_OPEN_KEY, open ? true : undefined);
    }
  },
});

/** A row of the second question of a local target: a new tmux session, or a running one to adopt. */
type LocalPick = vscode.QuickPickItem & { readonly adopt?: string };

/** The rows of the second question: a new session first, then the running ones (a saved one says that adopting it again sets its id). */
export function localPicks(records: SavedRecords, id: string, running: RunningSessions): readonly LocalPick[] {
  const saved = new Set(records.list().filter((one) => one.hostEntryId === id).map((one) => one.sessionName));
  const names = running.kind === 'names' ? running.names : [];

  return [
    { label: '$(add) New tmux session…' },
    ...names.map((name): LocalPick => ({ label: name, description: saved.has(name) ? 'running · saved already (adopting sets its Claude id)' : 'running · adopt it', adopt: name })),
  ];
}

/** The Claude of the session as coai reads it; only when it cannot be read the person may paste its id (an empty box: not known). `undefined` when they cancelled. */
async function claudeToAdopt(claudes: LocalClaudes, id: string, name: string): Promise<Partial<Claude> | undefined> {
  const { claude } = await claudes.look(id, name);
  if (claude !== undefined) {
    return claude;
  }
  const typed = await vscode.window.showInputBox({ prompt: `The id of the Claude session that runs in “${name}”, so that Resume continues it (leave empty when it is not known)`, validateInput: resumeBoxProblem });

  return typed === undefined ? undefined : typedClaude(typed);
}

const typedClaude = (id: string): Partial<Claude> => (id === '' ? {} : { id });

/** Saves the running session; nothing is started, and Attach or Resume on its row opens it. `undefined` when the person cancelled. */
export async function adoptSession(open: { readonly claudes: LocalClaudes; readonly records: SavedRecords }, host: HostChoice, name: string): Promise<CommandResult | undefined> {
  const claude = await claudeToAdopt(open.claudes, host.id, name);
  if (claude === undefined) {
    return undefined;
  }
  const added = await open.records.add({ hostEntryId: host.id, sessionName: name, hostName: host.name, user: host.user, claudeSessionId: claude.id, folder: claude.folder });

  return added ? adoptedResult(host, name, claude.id) : { sentence: `“${name}” could not be saved in coai.`, changed: false };
}

/** What an adopt that was saved says: nothing started, and the id that Resume continues when there is one. */
const adoptedResult = (host: HostChoice, name: string, id: string | undefined): CommandResult => ({
  sentence: `“${name}” on ${host.name} is saved in coai. Nothing was started: Attach or Resume on its row opens it.${id === undefined ? '' : ` Resume continues the Claude session ${id.toLowerCase()}.`}`,
  changed: true,
});
