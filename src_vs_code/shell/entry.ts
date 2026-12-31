// The extension's entry: `activate` REGISTERS, and sets ONE timer (`startStep`, issue #1221). It reads no file, process, network,
// memento or configuration; the timer's step reads one key of `workspaceState` (the remembered SSH sessions). Each command, view and panel loads its module when it is first used.
// The editor activates it after every window has started (`onStartupFinished`), so what it does there is paid by everybody:
// the timer's step ends at once in a window that remembers no SSH session. `src/test/entryPurity.test.ts` runs this file against
// a recording `vscode` and fails on any call that is not a `register*`, a `subscriptions.push` or that one timer; `scripts/entry-firewall.mjs` bounds what the bundle
// may contain (shell/entry.ts, lazy.ts, ids.ts, measure.ts) and its size (16 KiB).
// `./measure` FIRST: its first statement is the module-evaluation mark of the cold-start measurement.
import { mark, registerMeasure } from './measure';
import * as vscode from 'vscode';
import { COMMANDS, MODULE_CHAT, MODULE_INSTALL, MODULE_LEGACY, MODULE_PAGES, MODULE_SESSIONS, MODULE_SIDEBAR, moduleOf, PANEL_CHAT, PANEL_PAGE, remembersTabs, VIEW_PANEL, VIEW_SESSIONS } from './ids';
import { type ChatModule, type InstallModule, lazy, loadedModule, type PagesModule, type SessionsModule, sessionsProvider, type ShellModule, type SidebarModule } from './lazy';

/** What `activate` returns: doors for the test host, which starts the legacy module, the chat module and the install work on demand. */
export interface ShellExports {
  readonly legacy: () => Promise<unknown>;
  readonly chat: () => Promise<unknown>;
  readonly install: () => Promise<unknown>;
}

/** Every command the shell registers: a thunk that loads the module that owns it, and — after the FIRST command has answered — asks for the install work, once. */
function registerCommands(
  context: vscode.ExtensionContext,
  loaders: { readonly legacy: () => Promise<ShellModule>; readonly chat: () => Promise<ChatModule>; readonly install: () => Promise<InstallModule>; readonly sessions: () => Promise<SessionsModule> },
  startInstall: () => Promise<unknown>,
): vscode.Disposable[] {
  const moduleFor = (id: string) => {
    const load = new Map<string, () => Promise<ShellModule | ChatModule | InstallModule | SessionsModule>>([
      [MODULE_CHAT, loaders.chat], [MODULE_INSTALL, loaders.install], [MODULE_SESSIONS, loaders.sessions],
    ]);

    return (load.get(moduleOf(id)) ?? loaders.legacy)();
  };
  let installAsked = false;
  const afterFirstCommand = (): void => {
    if (!installAsked) {
      installAsked = true;
      startInstall().catch((error: unknown) => { console.error('ConnectOtherAIs: the work after the first command could not be started', error); });
    }
  };

  return COMMANDS.map((id) => vscode.commands.registerCommand(id, (...args: unknown[]) => {
    const done = moduleFor(id).then((module) => module.command(context, id, args));
    void done.then(afterFirstCommand, afterFirstCommand);

    return done;
  }));
}

/**
 * How long after `activate` the step of the window's start runs. Not zero, on purpose: when the sidebar is on screen at the start, the editor asks for it about 0.1 s AFTER `activate` (one launch of 1.151.1 on Linux), and a step
 * before that would load the sessions module and start CredsForDevs, on the same thread, in front of the sidebar's menu.
 */
const START_STEP_MS = 1_000;

/** How long after the step a sidebar that was on screen has had its turn: more than its own fallback (`modules/sidebar.ts`, 5 s). Then the sessions are asked for also when it was closed or failed; they are attached once, whoever asks. */
const AFTER_SIDEBAR_MS = 6_000;

/** The step of the window's start, dropped with the window. */
let startStep: vscode.Disposable | undefined;
/** `deactivate` was called: a module that finishes loading now may start nothing, because nobody would end it. */
let ended = false;

/**
 * The SSH sessions that were open in this window come back when the window starts, with nothing of this extension opened (issue #1221). Nothing remembered: nothing is loaded and no more timer is set. A sidebar that is on
 * screen goes first: it asks for the sessions itself once its menu is ready.
 */
function atWindowStart(context: vscode.ExtensionContext, startSessions: () => Promise<unknown>, sidebarAsked: () => boolean): vscode.Disposable {
  const attach = (): void => { startSessions().catch((error: unknown) => { console.error('ConnectOtherAIs: the SSH sessions of this window could not be attached again', error); }); };
  const step = (): void => {
    mark('startStep');
    if (remembersTabs(context.workspaceState)) {
      if (sidebarAsked()) {
        timer = setTimeout(attach, AFTER_SIDEBAR_MS);
      } else {
        attach();
      }
    }
  };
  let timer = setTimeout(step, START_STEP_MS);

  return { dispose: () => { clearTimeout(timer); } };
}

export function activate(context: vscode.ExtensionContext): ShellExports {
  // M1 starts HERE, the first statement: the host's delay between evaluating this file and calling `activate` is `hostDelay`, not the entry's time.
  mark('activateStart');
  const legacy = () => lazy(MODULE_LEGACY);
  // Chat runs from its own module (v2 E4): its commands and its serializer never load the legacy one.
  const chat = () => lazy<ChatModule>(MODULE_CHAT);
  // The install work (v2 E4, s5-install-module) is never started here: the sidebar asks for it after its first `menuReady`, and the first command asks for it once
  // that command has answered. `start` is once per activation inside the module, so asking twice is one run.
  const install = () => lazy<InstallModule>(MODULE_INSTALL);
  const startInstall = () => install().then((module) => module.start(context));
  // The pages built on the kit (v2 epoch 4 E4 s1) are tabs of the Settings page now: the `coaiPage` serializer (a tab restored from an older window) loads this module on first use; the Settings page loads it
  // through the shell's loader when a tab sends its first message. It has no command and no `start`.
  const pages = () => lazy<PagesModule>(MODULE_PAGES);
  // The saved-sessions module (v2 epoch 4 E2) loads when its view first asks for rows, when one of its commands runs, or at the start of a window that remembers SSH sessions (below); the provider reads and starts nothing before.
  const sessions = () => lazy<SessionsModule>(MODULE_SESSIONS);
  // The SSH sessions that were open in this window (issue #1221): asked for at the start of the window, after the sidebar's menu and after the first command; the module attaches them once, and is not loaded when none is remembered.
  const startSessions = () => (remembersTabs(context.workspaceState) ? sessions().then((module) => (ended ? undefined : module.restore(context))) : Promise.resolve());
  let sidebarAsked = false;
  startStep = atWindowStart(context, startSessions, () => sidebarAsked);
  context.subscriptions.push(
    startStep,
    ...registerCommands(context, { legacy, chat, install, sessions }, () => Promise.all([startInstall(), startSessions()])),
    vscode.window.registerTreeDataProvider(VIEW_SESSIONS, sessionsProvider(context)),
    vscode.window.registerWebviewViewProvider(VIEW_PANEL, {
      resolveWebviewView: (view, resolveContext, token) => {
        mark('viewResolve');
        sidebarAsked = true;
        // The sidebar module (v2 E4) draws the sidebar's real menu NOW and, after the page says the menu is ready, loads the legacy module and hands it
        // this same view, and starts chat. If it cannot be loaded or throws, the legacy module resolves the view alone, as it did before it existed.
        return lazy<SidebarModule>(MODULE_SIDEBAR)
          .then((sidebar) => sidebar.resolveSidebar(context, view, resolveContext, token, legacy, () => chat().then((module) => module.start(context)), startInstall, startSessions))
          .catch(() => legacy().then((module) => module.resolveView(context, view, resolveContext, token)));
      },
    }),
    vscode.window.registerWebviewPanelSerializer(PANEL_CHAT, {
      deserializeWebviewPanel: (panel, state) => chat().then((module) => module.restorePanel(context, panel, state)),
    }),
    vscode.window.registerWebviewPanelSerializer(PANEL_PAGE, {
      deserializeWebviewPanel: (panel, state) => pages().then((module) => module.restorePanel(context, panel, state)),
    }),
    vscode.window.registerUriHandler({
      handleUri: (uri) => legacy().then((module) => module.handleUri(context, uri)),
    }),
    // Nothing at all unless COAI_MEASURE=1 (shell/measure.ts); then the command that answers the cold-start marks.
    ...registerMeasure(vscode, process.env),
  );
  mark('activateReturn');

  return { legacy: () => legacy().then((module) => module.start(context)), chat: () => chat().then((module) => module.start(context)), install: startInstall };
}

/** Every module that was loaded is told; one that was never loaded is not loaded to be told. Both answers are awaited, the chat drain included. */
export function deactivate(): Thenable<void> | undefined {
  // The editor disposes the subscriptions only after this has answered; the step must not start work in a window that ends.
  ended = true;
  startStep?.dispose();
  const pending = [loadedModule<ShellModule>(MODULE_LEGACY), loadedModule<ChatModule>(MODULE_CHAT), loadedModule<InstallModule>(MODULE_INSTALL), loadedModule<PagesModule>(MODULE_PAGES), loadedModule<SessionsModule>(MODULE_SESSIONS)].map((module) => module?.deactivate()).filter((one) => one !== undefined);

  return pending.length === 0 ? undefined : Promise.all(pending).then(() => undefined);
}
