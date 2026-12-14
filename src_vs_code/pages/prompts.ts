// The Prompts and Commands page (v2 epoch 4 E4 s3): the kit's Tabs with one DataTable in each tab, the facet chips and the text search above it, and the open row below. It is bundled to
// `dist/pages/prompts.js` (a row of `scripts/bundle-entries.json`) and shown by the `pages` module. The page owns no data: the host starts `coai-mcp --prompts-json` and
// `--commands-json`, adds the chat presets and posts the rows; a Save or a Restore is a message that the host checks again against what the server says is editable. It is a tab of the Settings page:
// the bundle registers `mount` (`pages/connect.ts`) and the Settings page calls it when the tab is first shown, with the connection of that mount.
import { createTabs } from '@oleksandrdubyna88/vscode-webview-kit/components';
import { register, type Connection } from './connect';
import { createDetail, type Detail } from './promptDetail';
import { createList, type ListView } from './promptsList';
import { dataOf, isRecord, keyOf, type Data, type Row } from './promptsRows';

interface App {
  readonly prompts: ListView;
  readonly commands: ListView;
  readonly detail: Detail;
  readonly status: HTMLElement;
  data: Data | undefined;
}

const WAITING = 'Reading the list from the server…';
const DROPPED = 'The row you were editing is no longer in the list, so the text you had typed in it was dropped.';

function tellStatus(app: App, text: string): void {
  app.status.textContent = text;
  app.status.hidden = text === '';
}

/** New rows: both tabs are drawn again, and the open row is shown again with the text the server NOW uses, or closed when it is gone. */
function setData(app: App, data: Data): void {
  const open = app.detail.openKey();
  const drafted = app.detail.hasDraft();
  app.data = data;
  app.prompts.setRows(data.prompts, data.problems.prompts);
  app.commands.setRows(data.commands, data.problems.commands);
  tellStatus(app, '');
  showOpen(app, openRow(app, open), unread(data, open), drafted);
}

/** The open row is drawn again with the text of the box kept: a draft (typed here, or restored after a repaint) is NOT overwritten by what the server says now. */
function showOpen(app: App, row: Row | undefined, unreadList: boolean, drafted: boolean): void {
  if (isUnknown(row, unreadList)) {
    return;
  }
  app.detail.show(row);
  if (row === undefined) {
    tellDropped(app, drafted);
  }
}

/** The open row is not in the list, and the list could not be read: that is not the row being gone, so its draft and its key stay for the answer that can be read. */
const isUnknown = (row: Row | undefined, unreadList: boolean): boolean => row === undefined && unreadList;

function tellDropped(app: App, drafted: boolean): void {
  if (drafted) {
    tellStatus(app, DROPPED);
  }
}

/** Whether the list that the row with this key belongs to could not be read (the host sent a problem for it): then a missing row says nothing about the row. */
const unread = (data: Data, key: string): boolean => (key.startsWith('prompt:') && data.problems.prompts !== '') || (key.startsWith('command:') && data.problems.commands !== '');

/** The row with this key in the host's last data. */
const openRow = (app: App, key: string): Row | undefined => (app.data === undefined ? undefined : [...app.data.prompts, ...app.data.commands].find((row) => keyOf(row) === key));

/** The host confirmed a Save or a Restore (the `ref` it echoes names which): the draft of that row is dropped and the row is drawn again from what the server says, then the host's sentence is said. */
function confirmed(app: App, message: Record<string, unknown>): void {
  const text = typeof message.text === 'string' ? message.text : '';
  if (app.detail.confirmed(refOf(message))) {
    app.detail.show(openRow(app, app.detail.openKey()));
  }
  app.detail.say(text);
}

const refOf = (message: Record<string, unknown>): string => (typeof message.ref === 'string' ? message.ref : '');

/** The host refused a Save or a Restore: the draft stays, the submission is no longer waited for, and the host's sentence is said. */
function refused(app: App, message: Record<string, unknown>): void {
  app.detail.settled(refOf(message));
  app.detail.say(typeof message.text === 'string' ? message.text : '');
}

/** What the page does with each message of the host. */
const HANDLERS: Readonly<Record<string, (app: App, message: Record<string, unknown>) => void>> = {
  data: (app, message) => { setData(app, dataOf(message)); },
  note: confirmed,
  refused,
  failed: (app, message) => { tellStatus(app, typeof message.text === 'string' ? message.text : 'This page could not finish that request.'); },
};

const typeOf = (raw: unknown): string => (isRecord(raw) && typeof raw.type === 'string' ? raw.type : '');

function hear(app: App, raw: unknown): void {
  const type = typeOf(raw);
  if (Object.hasOwn(HANDLERS, type)) {
    HANDLERS[type]?.(app, raw as Record<string, unknown>);
  }
}

function mount(root: HTMLElement, connection: Connection, saved: unknown): void {
  // The cap a Save is held to is the one the server stated in its LAST answer, asked at the moment of the press.
  const detail = createDetail(document, connection.post, () => app.data?.overrideCapBytes, connection.save);
  detail.restore(saved);
  const open = (row: Row): void => { detail.show(row); };
  const prompts = createList(document, 'Prompts', open);
  const commands = createList(document, 'Commands', open);
  const status = document.createElement('p');
  status.className = 'coai-page__status';
  status.setAttribute('role', 'status');
  const tabs = createTabs(document, {
    idPrefix: 'prompts', label: 'Prompts and commands',
    tabs: [{ id: 'prompts', label: 'Prompts', content: prompts.root }, { id: 'commands', label: 'Commands', content: commands.root }],
  });
  for (const part of [status, tabs.root, detail.root]) {
    root.appendChild(part);
  }
  const app: App = { prompts, commands, detail, status, data: undefined };
  tellStatus(app, WAITING);
  connection.onMessage((message) => { hear(app, message); });
  connection.post({ type: 'ready' });
}

register(window, 'prompts', { mount });
