// Every id the shell registers, as constants. This file imports nothing: the entry firewall
// (scripts/entry-firewall.mjs) allows the entry bundle five files (entry, lazy, ids, measure, startMarks) and no others.

/** The module a command, view or panel belongs to when no other module has taken it: the old code (`moduleOf` says which commands have gone). */
export const MODULE_LEGACY = 'legacy';

/** The module that draws the sidebar's real menu before the legacy module has loaded, then hands the view to the legacy one (v2 E4). */
export const MODULE_SIDEBAR = 'sidebar';

/**
 * The chat (v2 E4, story s4-chat-carried): every chat command and the `coaiChat` serializer load this module, never the legacy one. It starts
 * what chat needs of the old activation (data root, side models, remote sessions, presets, the chat store and its housekeeping) on its first load.
 */
export const MODULE_CHAT = 'chat';

/**
 * The binary install and update, and `coai-mcp --setup-clients` (v2 E4, story s5-install-module): the module the shell loads only AFTER the first `menuReady`
 * of the sidebar or the first command, never inside the cold start's M2 window. `coai.installServer` is its one command.
 */
export const MODULE_INSTALL = 'install';

/**
 * The view of the SAVED sessions, read through the creds MCP (epoch 4 E2, story s2): the module is loaded when the view first asks for its rows and
 * never at activation. It owns the commands in {@link SESSIONS_COMMANDS}.
 */
export const MODULE_SESSIONS = 'sessions';

/** What a window does about the workspace that comes back when VS Code starts (issue #1260): a window with a workspace keeps it in the list of the last ones, the first empty window of a start opens the chosen one. */
export const MODULE_START = 'start';

/**
 * The pages built on the UI kit (v2 epoch 4 E4 s1): `coai.openPage` and the `coaiPage` serializer load this module, never the legacy one. It is loaded on the first open
 * of a page or the first restored page tab — never at activation — and a page's own bundle is read by its webview.
 */
export const MODULE_PAGES = 'pages';

/**
 * The state that must exist once per host (notify suppressor, the notification ledger's gap, the data root, the findings board): one module the
 * loader memoises and hands to every bundle by reference, so no bundle carries a copy (`src/runtimeState.ts`).
 */
export const MODULE_RUNTIME = 'runtime';

/** The `Symbol.for` key of the handle the loader publishes on `globalThis`; `src/hostRuntime.ts` reads it by the same name (a test holds the two together). */
export const SHELL_KEY_NAME = 'coai.shell';

/** The sidebar view (`contributes.views`). */
export const VIEW_PANEL = 'coai.panel';

/** The saved-sessions view (`contributes.views`); a tree, registered by the entry with a provider that loads `MODULE_SESSIONS` on its first call. */
export const VIEW_SESSIONS = 'coai.sessions';

/** The key of `workspaceState` that holds the SSH sessions open in a tab of this window (`src/openTabs.ts`): the shell looks at it before it loads the sessions module at the start of a window (issue #1221). */
export const OPEN_TABS_KEY = 'coai.sessions.openTabs';

/** The key of `workspaceState` that says that a saved LOCAL session had a terminal in this window (issue #1233): the editor revives that terminal itself, and the module must follow which conversation runs in it. */
export const LOCAL_OPEN_KEY = 'coai.sessions.localOpen';

/** The key of `globalState` with the workspace that comes back when VS Code starts (`{uri}`, issue #1260); absent when nothing is chosen. */
export const START_WORKSPACE_KEY = 'coai.startWorkspace';

/** The key of `globalState` with the last start of VS Code whose first window has started: the name of its log folder (`shell/startMarks.ts`). */
export const START_USED_KEY = 'coai.startUsed';

/** The key of `globalState` with the time of the last start of a remote window (WSL, SSH, a container). */
export const REMOTE_WINDOW_KEY = 'coai.remoteWindowAt';

/** The key of `globalState` that is `true` while the log folder of a local window has another shape than the one that tells a start. */
export const START_UNKNOWN_KEY = 'coai.startUnknown';

/** Whether this window had saved sessions open, so that the sessions module is needed at its start. */
export const remembersTabs = (state: { readonly get: (key: string) => unknown }): boolean => {
  const tabs = state.get(OPEN_TABS_KEY);

  return state.get(LOCAL_OPEN_KEY) === true || (Array.isArray(tabs) && tabs.length > 0);
};

/** The chat tab's webview type, restored after a reload by a serializer. */
export const PANEL_CHAT = 'coaiChat';

/** The webview type of every page built on the kit (one panel for each page id), restored after a reload by a serializer. */
export const PANEL_PAGE = 'coaiPage';

/**
 * The commands that belong to the chat module: each one is a way to open, find or leave a chat. `COMMANDS` below holds them too, in
 * `package.json` order; every other command id belongs to the legacy module (`moduleOf`).
 */
export const CHAT_COMMANDS: readonly string[] = [
  'coai.terminalHosts',
  'coai.terminalAccounts',
  'coai.chatWithOtherAi',
  'coai.askFromTerminal',
  'coai.takeTheQuestion',
  'coai.addTheQuestion',
  'coai.takeFromTerminal',
  'coai.addFromTerminal',
  'coai.chatNow',
  'coai.chatChoose',
  'coai.goToConversation',
  'coai.goToFromTerminal',
  'coai.backToSource',
  'coai.switchConversations',
  'coai.forgetPickedConversation',
];

/** The commands that belong to the install module: the one that puts the published `coai-mcp` on this side. `COMMANDS` holds it too, in `package.json` order. */
export const INSTALL_COMMANDS: readonly string[] = [
  'coai.installServer',
];

/**
 * `coai.openPage`, `coai.openPromptsPage` and `coai.showPlans` are registered by the shell like every command, but the legacy module runs them: each opens the Settings page on the
 * tab that holds the page (`src/editorRedirects.ts`, D6). The pages module has no command; it serves the tabs' messages (`shell/modules/pages/index.ts`).
 */

/** The commands that belong to the sessions module: the refresh of the saved-sessions view, and the cancel of a wait for creds. `COMMANDS` holds them too, in `package.json` order. */
export const SESSIONS_COMMANDS: readonly string[] = [
  'coai.refreshSessions',
  'coai.cancelSessionsWait',
  'coai.createSession',
  'coai.attachSession',
  'coai.resumeSession',
  'coai.removeSession',
  'coai.endSession',
  'coai.excludeSession',
  'coai.includeSession',
  'coai.resumeAllSessions',
  'coai.pasteImage',
  'coai.chooseStartWorkspace',
];

/** The module that runs a command: chat for the chat commands, install for the install command, sessions for the sessions commands, legacy for everything else. */
export const moduleOf = (command: string): string => OWNERS.find(([commands]) => commands.includes(command))?.[1] ?? MODULE_LEGACY;

/** Which module owns which commands, in the order they are asked; a command in none of them is the legacy module's. */
const OWNERS: readonly (readonly [readonly string[], string])[] = [
  [CHAT_COMMANDS, MODULE_CHAT],
  [INSTALL_COMMANDS, MODULE_INSTALL],
  [SESSIONS_COMMANDS, MODULE_SESSIONS],
];

/**
 * Every command `contributes.commands` lists, in that order. `shellIds.test.ts` fails when this list and
 * package.json drift apart, and when a command the old activation registers is missing here.
 */
export const COMMANDS: readonly string[] = [
  'coai.reviewTrees',
  'coai.setBugsAdminKey',
  'coai.settleOldBugzKeys',
  'coai.setBugsContributorKey',
  'coai.editChatPresets',
  'coai.showNotifications',
  'coai.editRoles',
  'coai.editPhrases',
  'coai.changeDataDirectory',
  'coai.moveDataDirectory',
  'coai.useOneFolder',
  'coai.deleteOldDataFolder',
  'coai.backupNow',
  'coai.changeBackupDirectory',
  'coai.restoreBackup',
  'coai.help',
  'coai.openSettings',
  'coai.installServer',
  'coai.copyConfigBlock',
  'coai.copyClaudeSnippet',
  'coai.updateClaudeSnippet',
  'coai.restoreCatalogBackup',
  'coai.exportConfig',
  'coai.importConfig',
  'coai.showRounds',
  'coai.showGateMap',
  'coai.chatWithOtherAi',
  'coai.askFromTerminal',
  'coai.takeTheQuestion',
  'coai.addTheQuestion',
  'coai.takeFromTerminal',
  'coai.addFromTerminal',
  'coai.terminalHosts',
  'coai.terminalAccounts',
  'coai.pasteImage',
  'coai.chatNow',
  'coai.chatChoose',
  'coai.goToConversation',
  'coai.goToFromTerminal',
  'coai.backToSource',
  'coai.switchConversations',
  'coai.forgetPickedConversation',
  'coai.refreshSessions',
  'coai.cancelSessionsWait',
  'coai.createSession',
  'coai.attachSession',
  'coai.resumeSession',
  'coai.removeSession',
  'coai.endSession',
  'coai.excludeSession',
  'coai.includeSession',
  'coai.resumeAllSessions',
  'coai.chooseStartWorkspace',
  'coai.openPage',
  'coai.openPromptsPage',
  'coai.showPlans',
];
