import { WAITING_SENTENCE, type WaitingCall } from './credsMcpWire';
import { type SessionLeaf, type TextLeaf, type TreeResult, type UserNode, type VmNode } from './sessionsTree';

/**
 * What the view of the saved sessions shows, as plain data (epoch 4 E2, story s2, tasks t2 and t3): the model of the tree, the
 * waiting calls and the problems become {@link ViewItem}s, and the module turns each into one `vscode.TreeItem`. No import of `vscode`.
 *
 * <p>The words of the view say what the tree is: the sessions SAVED in creds. A tmux session that was started in another way is not
 * listed, and nothing here claims to list every session.</p>
 */

/** The name of the view. */
export const VIEW_NAME = 'Saved sessions';

/** The line the view starts with: what it lists, and what it does not. */
export const VIEW_DESCRIPTION = 'Lists the sessions saved in creds, and the sessions made here, which coai keeps in its own storage. A tmux session started in another way is not listed.';

/** One row of the view. Every field is set; an empty string means "none". */
export interface ViewItem {
  readonly id: string;
  readonly label: string;
  readonly description: string;
  readonly tooltip: string;
  /** A codicon name, or an empty string. */
  readonly icon: string;
  /** A theme colour id for the icon (`disabledForeground` greys an excluded session out), or an empty string. */
  readonly iconColor?: string | undefined;
  readonly collapsible: 'none' | 'expanded' | 'collapsed';
  /** What a menu or a command tests: `coai.session`, `coai.text`, `coai.waiting` and so on. */
  readonly contextValue: string;
  /** The command that a press on the row runs, when it has one. */
  readonly command?: string;
  readonly children: readonly ViewItem[];
}

/** What the controller has read, and how it ended. */
export type Load =
  | { readonly kind: 'ready'; readonly tree: TreeResult; readonly foldersNote: string }
  /** The list could not be read: `sentence` is the one sentence, and `hint` the hint of a refusal ('' otherwise). */
  | { readonly kind: 'failed'; readonly sentence: string; readonly hint: string; /** The records of coai's own storage as a tree: shown under the problem, because a list that could not be read is no reason to hide them. */ readonly records?: TreeResult | undefined };

/** The prefix of the id of a row that shows a waiting call; the rest is the id of the call. */
const WAITING_ROW = 'waiting:';

/** The call that a waiting row shows (the row's button cancels that call only), or `undefined` for anything that is not a waiting row. */
export function waitingCallOf(row: unknown): number | undefined {
  const id = (row as { readonly id?: unknown } | undefined)?.id;
  const call = /^waiting:(\d{1,9})$/u.exec(String(id));

  return call === null ? undefined : Number(call[1]);
}

const leaf = (id: string, label: string, description: string, tooltip: string, icon: string, contextValue: string): ViewItem =>
  ({ id, label, description, tooltip, icon, collapsible: 'none', contextValue, children: [] });

const textItem = (node: TextLeaf): ViewItem => leaf(node.id, node.label, node.reason, `${node.label}: ${node.reason}`, 'warning', 'coai.text');

const STATE_WORDS: Readonly<Record<SessionLeaf['state'], string>> = { 'open-here': 'open in this window', 'not-known': 'state not known' };

const SAVED_WORDS: Readonly<Record<SessionLeaf['source'], (node: SessionLeaf) => string>> = {
  creds: (node) => `saved in the creds entry “${node.entryName}”`,
  coai: () => 'saved in coai (not in creds)',
  both: (node) => `saved in coai and in the creds entry “${node.entryName}”`,
};

/** What the row says beside its name: the state, or that its host entry is not on this machine (a synced record: Remove works, the open does not). */
export const HOST_MISSING_WORDS = 'host not found on this machine';

/** What an excluded row says beside its state. */
export const EXCLUDED_WORDS = 'excluded from resume all';

/** The row of a session: its state, and when the person took it out of "resume all", the words, a grey icon and its own context value (the menu offers the opposite). */
const rowWords = (node: SessionLeaf): string => {
  const state = node.hostMissing ? HOST_MISSING_WORDS : STATE_WORDS[node.state];

  return node.excluded === true ? `${EXCLUDED_WORDS} · ${state}` : state;
};

/** When the conversation of the session changed: how to open the one that coai keeps now, and each one before it, by hand (a terminal that came back with an older one may not find it). */
const earlierWords = (node: SessionLeaf): string =>
  (node.earlier === undefined ? '' : `\nClaude conversations of this session, the last one first: ${[node.claudeSessionId, ...node.earlier].map((id) => `claude --resume ${id}`).join(', ')}`);

const sessionItem = (node: SessionLeaf): ViewItem => {
  const words = rowWords(node);
  const row = leaf(node.id, node.name, words, `tmux session “${node.name}” on ${node.vm}, ${SAVED_WORDS[node.source](node)}. ${words}.${earlierWords(node)}`, node.state === 'open-here' ? 'terminal' : 'circle-outline', 'coai.session');

  return node.excluded === true ? { ...row, icon: 'circle-slash', iconColor: 'disabledForeground', contextValue: 'coai.session.excluded' } : row;
};

/** What a user row says when the user is not known: of creds the entries do not say it, of a local target coai has not read it. */
const NO_USER = { description: 'the entries do not say the user', tooltip: 'No entry and no host entry says the OS user.' };
const NO_LOCAL_USER = { description: 'coai has not read the user yet', tooltip: 'coai looks for it once in each window, in the first minute after this view is shown and only if the distro runs. To read it now, attach or resume a session.' };

const userWords = (node: UserNode): typeof NO_USER => {
  const unknown = node.local ? NO_LOCAL_USER : NO_USER;

  return node.known ? { description: '', tooltip: `OS user ${node.label}` } : unknown;
};

const userItem = (node: UserNode): ViewItem => ({
  id: node.id, label: node.label, ...userWords(node),
  icon: 'account', collapsible: 'expanded', contextValue: 'coai.user', children: node.sessions.map((one) => (one.kind === 'session' ? sessionItem(one) : textItem(one))),
});

const vmItem = (node: VmNode): ViewItem => ({
  id: node.id, label: node.label, description: '', tooltip: `VM ${node.label}`, icon: 'server', collapsible: 'expanded', contextValue: 'coai.vm', children: node.users.map(userItem),
});

/** What creds answered when the tree is made of the records alone: one note row, or none. */
const noticeRows = (notice: string | undefined): readonly ViewItem[] => (notice === undefined ? [] : [leaf('note:creds', notice, '', notice, 'info', 'coai.note')]);

/** The rows of the records that are shown under a problem: none when there are none. */
const recordRows = (records: TreeResult | undefined): readonly ViewItem[] => (records === undefined ? [] : treeItems(records));

/** The rows of a tree result. */
function treeItems(tree: TreeResult): readonly ViewItem[] {
  if (tree.kind !== 'tree') {
    return [leaf(`note:${tree.kind}`, tree.sentence, '', tree.sentence, 'info', 'coai.note')];
  }
  const skipped = tree.unreadable === 0 ? [] : [leaf('note:unreadable', `${tree.unreadable} ${tree.unreadable === 1 ? 'entry' : 'entries'} could not be read`, '', 'creds answered an element without an id, a name or a kind. Update the CredsForDevs extension and coai.', 'warning', 'coai.text')];

  return [...noticeRows(tree.notice), ...tree.vms.map(vmItem), ...tree.noVm.map(textItem), ...skipped];
}

/** What the row of a waiting call says, by what it waits for. */
const WAITS: Readonly<Record<WaitingCall['phase'], { readonly label: (tool: string) => string; readonly why: string }>> = {
  consent: { label: () => WAITING_SENTENCE, why: WAITING_SENTENCE },
  queued: { label: (tool) => `Waiting for the call before it (${tool})`, why: 'The call waits for another call to end' },
  starting: { label: () => 'Waiting for creds to start', why: 'The creds MCP has not answered yet, and nothing was asked of you' },
};

/** The rows of the view: its line, the calls that wait, then what was read (or why nothing was). */
export function viewItems(waiting: readonly WaitingCall[], load: Load): readonly ViewItem[] {
  const note = leaf('note:view', 'Saved in creds and in coai', 'A tmux session started in another way is not listed.', VIEW_DESCRIPTION, 'info', 'coai.note');
  const waits = waiting.map((call) => leaf(`${WAITING_ROW}${call.id}`, WAITS[call.phase].label(call.tool), call.tool, `${WAITS[call.phase].why}: ${call.tool}. Cancel it with the button on this row.`, 'watch', 'coai.waiting'));
  if (load.kind === 'failed') {
    return [note, ...waits, leaf('problem:load', load.sentence, load.hint, load.hint === '' ? load.sentence : `${load.sentence} ${load.hint}`, 'error', 'coai.problem'), ...recordRows(load.records)];
  }
  const folders = load.foldersNote === '' ? [] : [leaf('problem:folders', load.foldersNote, '', load.foldersNote, 'warning', 'coai.text')];

  return [note, ...waits, ...treeItems(load.tree), ...folders];
}
