import * as vscode from 'vscode';
import { ConfigReader, keptPerSide } from './settingsShape';
import { declaresSetting, refusalNotice, settingRefusal, type RefusalSentences, type SettingRefusal } from './settingRefused';
import { readOverlay, sideConfigReader, writeOverlay, writeOverlayValues } from './sideSettings';
import { asText } from './asText';
import { dataDirNamedBy, type StorageChoice, storageChoiceFrom, useStorageSettings } from './dataDir';
import { sideKey } from './coaiInstall';
import { thisSide } from './installer';
import { notify, notifyThen } from './notify';
import { copyWouldReplace, ignoredWorkspaceValues, IgnoredValue, userLayerReader } from './modelKeys';
import { MIGRATION_TRIGGERS, scheduleCatalogMigration } from './catalogMigrationHost';
import { Notice } from './notice';

/**
 * The ONE construction of this side's settings reader.
 *
 * <p><b>Why a module of four lines.</b> `sideSettings.ts` holds the decision and is deliberately free
 * of `vscode` so it can be tested at all; but WHICH side is running can only be answered with
 * `vscode.env.remoteName`, so the side and the store have to be assembled somewhere that imports the
 * host. That assembly was written out twice — once in the chat and once beside the server settings
 * file — and a reviewer named the obvious consequence: two copies of a four-argument call drift, and
 * the argument that drifts is the one nobody can see is wrong.</p>
 *
 * <p><b>It is also what makes "this side" an invariant rather than a habit.</b> `sideConfigReader`
 * takes any `Side` at all, so a caller holding a cached or unrelated one would read another side's
 * `vendors` — the wrong `executablePath`, the wrong CLI, and no type error anywhere. Nobody outside
 * this function passes a `Side` now: the only door takes the CONTEXT and derives the side from it.
 * (codex and gemini, the code round.)</p>
 */
export function readerFor(
  context: vscode.ExtensionContext,
  config: vscode.WorkspaceConfiguration,
): ConfigReader {
  return sideConfigReader(
    userLayer(config),
    config.get<boolean>('perSideSettings') === true,
    context.globalState,
    thisSide(context.globalStorageUri),
  );
}

/**
 * The shared settings as this side may read them: a model-bearing key from the person's own layer
 * only, never from a workspace or folder (`modelKeys.ts`, the "one model catalog" plan E1.1). The only
 * door to those keys — {@link readerFor} builds on it, and a setting no side overlays (the chat's model
 * presets) is read through it directly.
 */
export function userLayer(config: vscode.WorkspaceConfiguration): ConfigReader {
  return userLayerReader((section) => config.get(section), (section) => config.inspect(section));
}

type OverlayWrite = 'setting' | 'data-folder';
const listeners = new Set<(what: OverlayWrite) => void>();

/** What was saved is saved: a listener that throws is written down and never read as a save that was refused. */
function overlayWritten(what: OverlayWrite): void {
  for (const run of listeners) {
    try {
      run(what);
    } catch (error) {
      console.error('ConnectOtherAIs: the settings are saved, and what follows a save failed', error);
    }
  }
}

/** What runs after something was saved into this side's own settings; the activation writes the server's settings file again. */
export function onOverlayWritten(run: (what: OverlayWrite) => void): vscode.Disposable {
  listeners.add(run);

  return { dispose: () => { listeners.delete(run); } };
}

/**
 * Saves the data folder of this side and the name of its part in it, as one write: half of the pair would name a folder nobody chose. Both are always per side
 * (`ALWAYS_PER_SIDE`). Once they are kept, this window reads the new folder, and the server's settings file goes into it. A refusal throws, and nothing has changed.
 */
export async function saveDataFolder(context: vscode.ExtensionContext, directory: string, side: string): Promise<void> {
  await writeOverlayValues(context.globalState, thisSide(context.globalStorageUri), { dataDirectory: directory, dataSide: side });
  storageReadsThisSide(context);
  overlayWritten('data-folder');
}

/**
 * An overlay write raises no configuration event, so a definition saved into this side's own settings is handed
 * to the catalog migration here (the "one model catalog" plan E1.3); a user-layer write is heard by the activation's
 * listener instead.
 */
function afterOverlayWrite(context: vscode.ExtensionContext, key: string): void {
  overlayWritten('setting');
  if (MIGRATION_TRIGGERS.includes(key)) {
    void scheduleCatalogMigration(context);
  }
}

/**
 * Tell the person that a workspace or folder tried to set a model and was not applied — with the one
 * action that carries their intent over when their own layer holds nothing. Called once, on activation.
 */
export function noticeIgnoredWorkspaceModels(
  context: vscode.ExtensionContext,
  config: vscode.WorkspaceConfiguration,
): void {
  for (const ignored of ignoredWorkspaceValues((section) => config.inspect(section))) {
    void notifyThen(ignoredNotice(ignored, copyWouldReplace(ignored, copyTarget(context, config, ignored.key))), (choice) => {
      // Asked again at the click: the notice may have waited while the person set the key themselves.
      if (choice === COPY && !copyWouldReplace(ignored, copyTarget(context, config, ignored.key))) {
        saveSetting(context, config, ignored.key, ignored.value).catch((error: unknown) =>
          reportRefusal(context, ignored.key, error));
      }
    });
  }
}

/** This side's own settings when {@link saveSetting} would write the key there; nothing when it writes the user layer. */
function copyTarget(context: vscode.ExtensionContext, config: vscode.WorkspaceConfiguration, key: string): Readonly<Record<string, unknown>> | undefined {
  return writesTheOverlay(config, key) ? readOverlay(context.globalState, thisSide(context.globalStorageUri)) : undefined;
}

const COPY = 'Copy to my settings';

/** The sentence, and the copy offered only when it would not overwrite what the person set where it lands. */
function ignoredNotice(ignored: IgnoredValue, replaces: boolean): Notice {
  const where = ignored.layer === 'folder' ? 'a folder' : 'this workspace';

  return {
    as: 'warning',
    class: 'refusal',
    source: 'sideConfig',
    code: 'model-setting-from-workspace',
    subject: ignored.key,
    title: `coai.${ignored.key} in ${where}'s settings was not applied: the models a review runs are read `
      + 'from your own settings only, so a repository cannot choose a program for you to run.',
    cure: replaces
      ? `Your own coai.${ignored.key} is the one in use; remove the ${ignored.layer} value to stop this notice.`
      : 'Copy it to your own settings if you meant it.',
    ...(replaces ? {} : { action: COPY }),
  };
}

/**
 * This side's Bugz server — `bugzServer` is a per-side setting — for the two places that open the Bugz keys pages
 * (the sidebar's button and the *Set Bugz admin key* command), so both always ask the same server.
 */
export function bugzServerThisSide(context: vscode.ExtensionContext): string {
  const value = readerFor(context, vscode.workspace.getConfiguration('coai'))('bugzServer');

  return typeof value === 'string' ? value.trim() : '';
}

/** This side's backup folder (`backupDirectory` is always per side) — what the delete of an old data folder checks a backup home against (E4.S4). */
export function backupFolderThisSide(context: vscode.ExtensionContext): string {
  const value = readerFor(context, vscode.workspace.getConfiguration('coai'))('backupDirectory');

  return typeof value === 'string' ? value.trim() : '';
}

/**
 * Whether {@link saveSetting} writes this key into this side's own settings rather than the user layer. `ALWAYS_PER_SIDE`
 * ignores the switch on purpose — see its own remark. A data directory written to the shared layer would be handed to
 * the other side of this machine, where the same string names a path that does not exist.
 */
export function writesTheOverlay(config: vscode.WorkspaceConfiguration, key: string): boolean {
  return keptPerSide(config.get<boolean>('perSideSettings') === true, key);
}

/**
 * The ONE write of a `coai.*` setting, and the mirror of {@link readerFor}.
 *
 * <p>Here for the same reason the reader is: a write that decides for itself which layer it belongs
 * in is a setting that silently goes to the wrong one. A side that keeps its own settings never
 * writes to `settings.json` — that file is the CLIENT's, and VS Code hands it to every extension
 * host, which is the whole reason the per-side switch exists.</p>
 *
 * <p>The roles page is why this is a function rather than a private method of the panel. It wrote
 * `roles` — a setting that IS in `OVERLAID_SETTINGS` — straight to the global target, so a role
 * added on one side appeared on every side and ran in reviews it was never meant for, while the page
 * itself said "saved for this side of the machine". Two copies of a rule is one copy of the rule.</p>
 *
 * <p><b>A refusal PROPAGATES; it is no longer caught here.</b> Swallowing it left every caller
 * believing the write had landed, and for a page driven by `settledWrites` that belief has a cost:
 * it repaints, and a repaint draws the rows the setting still holds — which are exactly the rows
 * without the words the person just typed. The roles page did that. Reporting is the CALLER's, which
 * is also the only place that knows whether the sentence belongs in a notification or in a banner
 * beside the box that still holds the text. {@link reportRefusal} is the notification half.</p>
 *
 * <p><b>That makes the rejection part of this function's contract, so here is every caller and what
 * each does with it.</b> A gate reviewer asked for the enumeration rather than the intention, and was
 * right to: an uncaught rejection out of a webview message handler is an unhandled rejection, which
 * is silence again by another route.</p>
 *
 * <ul>
 *   <li><b>`panelProvider.save`</b> — catches locally and reports. The panel has no banner, so the
 *       surface is a notification, and it continues rather than throwing out of a click handler.</li>
 *   <li><b>`rolesPanel.write`</b> — does NOT catch; it is called inside `settledWrites.apply`, whose
 *       chain has a `.catch` that calls its `report`. The repaint is in a `.then` BEFORE that catch,
 *       never a `finally`, so a rejected write skips the repaint — which is the whole repair.</li>
 *   <li><b>`phrasesPanel.apply`</b> — the same, reporting into the page's banner instead.</li>
 *   <li><b>`commandsPanel.store`</b> — the roles page's shape exactly (issue #467): inside
 *       `settledWrites.apply`, reported by `reportRefusal`.</li>
 *   <li><b>`extension.askWhereDataLives`</b> — the panel's shape, and it also RETURNS rather than
 *       continuing: the next thing that flow does is copy a client-entry block built from the
 *       choice, so a refusal walked past would hand somebody a directory this window is not
 *       using.</li>
 *   <li><b>`noticeIgnoredWorkspaceModels`</b> — the panel's shape: the copy a person asked for from a
 *       notification button is caught and reported, never thrown out of the button's callback.</li>
 *   <li><b>`startCliPathKeep`</b> — the same: the **Restore** a person pressed on a notification is caught
 *       and reported (paths per side, E3 as built).</li>
 * </ul>
 *
 * <p>An eighth caller must pick one of those two shapes — catch and report, or let a chain with its own `.catch`
 * report it. There is no third, and a caller that neither catches nor sits in such a chain is an unhandled rejection.</p>
 */
export async function saveSetting(
  context: vscode.ExtensionContext,
  config: vscode.WorkspaceConfiguration,
  key: string,
  value: unknown,
): Promise<void> {
  if (writesTheOverlay(config, key)) {
    await writeOverlay(context.globalState, thisSide(context.globalStorageUri), key, value);
    afterOverlayWrite(context, key);

    return;
  }

  await config.update(key, value, vscode.ConfigurationTarget.Global);
}

/**
 * Tell `dataDir.ts` what this window read, so every path it answers is this side's (issue #115).
 *
 * <p><b>Called FIRST in `activate`</b>, before anything resolves a path — the escalation watcher and
 * the chat store are both constructed from one — and again whenever the configuration changes. A
 * window that read the settings late would spend the first moments of its life reading the default
 * directory and writing a Team-server token into it.</p>
 *
 * <p>Both layers, separately, because the panel says which one answered: the overlay is what THIS
 * side chose and the configuration is what every side shares. Reading only the effective value would
 * lose exactly the distinction a person needs when a path from the other side of the machine turns
 * up in their window.</p>
 */
export function storageReadsThisSide(context: vscode.ExtensionContext): void {
  useStorageSettings(...storedChoices(context));
}

function storedChoices(context: vscode.ExtensionContext): [thisSide: StorageChoice, shared: StorageChoice] {
  const config = vscode.workspace.getConfiguration('coai');
  const overlay = readOverlay(context.globalState, thisSide(context.globalStorageUri));

  return [storageChoiceFrom((section) => overlay[section]), storageChoiceFrom((section) => config.get(section))];
}

/** The data folder that is stored for this side NOW. This window may still hold another one: a write of another window reaches it only with a reload. */
export const storedDataDir = (context: vscode.ExtensionContext): string => dataDirNamedBy(...storedChoices(context));

/** The side whose own settings this window keeps, as a key of `globalState`. */
export const overlaySide = (context: vscode.ExtensionContext): string => sideKey(thisSide(context.globalStorageUri));

/** The label of the one action that cures a stale window, and the words VS Code knows it by. */
const RELOAD = 'Reload Window';

/**
 * Why a write was refused, judged against the manifest of the build that is actually running.
 *
 * <p>The ONE place that pairs the pure rule with the host fact it needs, so that no caller can reach
 * the first without the second. `context.extension.packageJSON` is this build's own manifest — the
 * question "does the extension running right now declare this key" is exactly what separates a window
 * that has not caught up from a key this build never shipped, and only one of those is cured by
 * reloading.</p>
 */
export function refusalFor(
  context: vscode.ExtensionContext,
  key: string,
  error: unknown,
): SettingRefusal {
  return settingRefusal(key, error, declaresSetting(context.extension.packageJSON, key));
}

/**
 * Whether this WINDOW has already been offered the reload.
 *
 * <p><b>The gate belongs here, not in one panel.</b> It began as a flag inside the phrases tab, and a
 * reviewer put the obvious question: the roles page and the sidebar call the same reporter, so two
 * failed role edits in a stale window raise two notifications and the "at most once" rule held for
 * exactly one caller. It is a property of the WINDOW in any case — one window is stale or it is not,
 * whatever is being saved in it.</p>
 *
 * <p>It is never reset, and that is the honest lifetime rather than a shortcut: the only thing that
 * clears the condition is a reload, which ends this window and everything in it. Somebody who
 * dismisses the notification still has the banner beside the box naming the command in words.</p>
 */
let reloadOffered = false;

/**
 * A refused write, said to the person — with the action that fixes it when there is one.
 *
 * <p>The sentence itself is decided in `settingRefused.ts`, which is pure and tested. What is here
 * is the part only a host can do: show it, and — for the one refusal that HAS a cure — offer the
 * click, once. The same shape `reportStandDown` uses for the other way a window falls behind the
 * build it is running.</p>
 *
 * <p><b>What is SHOWN and what carries the BUTTON are two questions, and conflating them was a
 * defect.</b> The first version gated the whole notification on `reloadOffered`, so a second refused
 * write in a stale window said nothing at all — and the sidebar and the roles tab have no banner to
 * fall back on, which makes that silence about a save that did not happen. The reason is said every
 * time; only the action is once per window. `refusalNotice` decides both, and is tested.</p>
 *
 * <p><b>`sentences` is the caller's own wording, and it has two slots for a reason.</b> A single
 * override that won everywhere let the roles page's "could not save that change to your roles"
 * replace the stale-window diagnosis, hiding the reason, the warning about unsaved text and the need
 * to redo the edit — a sentence that page cannot write for itself, because it does not know which
 * failure this is. So `ordinary` carries its position about errnos, and `recognised` exists only for
 * a caller whose BANNER is already showing the full reasoning and wants one short line here instead
 * of the same three again.</p>
 */
export function reportRefusal(
  context: vscode.ExtensionContext,
  key: string,
  error: unknown,
  sentences: RefusalSentences = {},
): void {
  const notice = refusalNotice(refusalFor(context, key, error), sentences, reloadOffered);
  console.error(`[coai] coai.${key} was not saved`, error);
  // The SETTING is the subject, not the code: one call site, one condition, many keys. Without it
  // a refusal to save `coai.roles` and a refusal to save `coai.vendors` would share a counter and
  // recovering one would clear the other.
  const common = {
    as: 'error',
    class: 'failure',
    source: 'settings',
    code: 'setting-not-saved',
    subject: key,
    detail: asText(error),
  } as const;

  if (!notice.withAction) {
    void notify({ ...common, title: notice.text });

    return;
  }

  reloadOffered = true;
  // `notifyThen`, not `notifyAndAsk`: a caller saving a setting must not be held until somebody
  // presses a button, and several of them are inside work that has to finish.
  void notifyThen(
    { ...common, title: notice.text, cure: 'Reload this window.', action: RELOAD },
    (choice) => {
      if (choice === RELOAD) {
        void vscode.commands.executeCommand('workbench.action.reloadWindow');
      }
    },
  );
}
