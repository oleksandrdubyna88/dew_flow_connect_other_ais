// The Prompts and Commands page (v2 epoch 4 E4 s3): the kit's Tabs with one DataTable in each tab, the facet chips and the text search above it, and the open row below. It is bundled to
// `dist/pages/prompts.js` (a row of `scripts/bundle-entries.json`) and shown by the `pages` module. The page owns no data: the host starts `coai-mcp --prompts-json` and
// `--commands-json`, adds the chat presets and posts the rows; a Save or a Restore is a message that the host checks again against what the server says is editable.
import { createTabs } from '@oleksandrdubyna88/vscode-webview-kit/components';
import { connect } from './connect';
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

function tellStatus(app: App, text: string): void {
  app.status.textContent = text;
  app.status.hidden = text === '';
}

/** New rows: both tabs are drawn again, and the open row is shown again with the text the server NOW uses, or closed when it is gone. */
function setData(app: App, data: Data): void {
  const open = app.detail.openKey();
  app.data = data;
  app.prompts.setRows(data.prompts, data.problems.prompts);
  app.commands.setRows(data.commands, data.problems.commands);
  tellStatus(app, '');
  app.detail.show([...data.prompts, ...data.commands].find((row) => keyOf(row) === open));
}

/** What the page does with each message of the host. */
const HANDLERS: Readonly<Record<string, (app: App, message: Record<string, unknown>) => void>> = {
  data: (app, message) => { setData(app, dataOf(message)); },
  note: (app, message) => { app.detail.say(typeof message.text === 'string' ? message.text : ''); },
  refused: (app, message) => { app.detail.say(typeof message.text === 'string' ? message.text : ''); },
  failed: (app, message) => { tellStatus(app, typeof message.text === 'string' ? message.text : 'This page could not finish that request.'); },
};

const typeOf = (raw: unknown): string => (isRecord(raw) && typeof raw.type === 'string' ? raw.type : '');

function hear(app: App, raw: unknown): void {
  const type = typeOf(raw);
  if (Object.hasOwn(HANDLERS, type)) {
    HANDLERS[type]?.(app, raw as Record<string, unknown>);
  }
}

function start(root: HTMLElement): void {
  const connection = connect(window, document);
  // The cap a Save is held to is the one the server stated in its LAST answer, asked at the moment of the press.
  const detail = createDetail(document, connection.post, () => app.data?.overrideCapBytes);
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
  detail.show(undefined);
  const app: App = { prompts, commands, detail, status, data: undefined };
  tellStatus(app, WAITING);
  connection.onMessage((message) => { hear(app, message); });
  connection.post({ type: 'ready' });
}

const root = document.getElementById('root');
if (root !== null) {
  start(root);
}
