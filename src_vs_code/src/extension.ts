/* eslint-disable max-lines -- 1372 lines, over the 800 this package sets for NEW code.
   The limit is a boundary, not a rewrite mandate: splitting this file is a change with its own
   review. `reportUnusedDisableDirectives` turns this line into an error the day that happens. */
import { NotificationsPanel } from './notificationsPanel';
import { randomUUID } from 'node:crypto';
import * as fsp from 'node:fs/promises';
import { statSync } from 'node:fs';
import * as path from 'node:path';
import * as vscode from 'vscode';

import { usersPanel } from './bugsKeysPanel';
import { askForContributorKey, offerOldBugzKeys, settleOldBugzKeys } from './bugzKeyFlows';
import { bindChatPresets } from './chatPresetsHost';
import { askWhereDataLives, moveDataDirectory, vscodeJobReader } from './dataCommands';
import { deleteTheOldDataFolder } from './deleteOldFolder';
import { openPhrases } from './phrasesPanel';
import { bindRoles } from './rolesHost';
import { bindChatSide } from './chatConfig';
import { registerConfigTransfer } from './configTransferCommands';
import { chatReadsThisSide } from './chatConfig';
import { Choice, manageReviewTrees, TreesDeps } from './reviewTreesCommand';
import { readTrees, removeTree } from './reviewTreeRead';
import { openTreeFolder } from './revisionOpen';
import { coaiDataDir, DATA_TO_MOVE, serverEnv } from './dataDir';
import { finishedJobs, ROLE_JOBS } from './roleJobsMove';
import { onDataRootBack, onFindings, refuseUnderMissingRootOnceSettled } from './findingsBoard';
import { startPathWatch } from './pathWatchHost';
import { startCliPathKeep } from './cliPathKeepHost';
import { fileAt, useFileProbe } from './pathFamily';
import { copySnippet, updateSnippet } from './snippetInWorkspace';
import { mcpServerBlock } from './mcpBlock';
import { knownServerVersion, serverExists, serverPath, thisSide } from './installer';
import { onServerInstalled } from './serverInstalled';
import { gateLogHtml } from './gateLog';
import { qconsultLogHtml } from './qconsultLog';
import { PanelProvider } from './panelProvider';
import { gateMapStoreChanged, showGateMap } from './gateMapPanel';
import { gateMapHost } from './gateMapHost';
import { showHelp } from './helpPanel';
import { type LogPlace, logPlaceOf } from './logPlace';
import { openSettings } from './settingsPanel';
import { editorRedirects } from './editorRedirects';
import { parseSession, SessionFile } from './rounds';
import { blindSpotsHtml, chatRows, LogRow, mergedRows, rowsFrom } from './roundsLog';
import { ASK_ABOVE, ExportOutcome, ExportPorts, oneAtATime, readAndExport } from './roundsExport';
import { ExportableRow } from './roundsCsv';
import { asText } from './asText';
import { renameWithRetry, writeFileAtomically } from './atomicFile';
import { makeDataDirectory, refusalError } from './dataDirMaker';
import { notify, notifyAndAsk, notifyResolved, notifyThen } from './notify';
import { DbLog } from './roundsDb';
import { readLog, serverRun, serverRunAt } from './roundsDbRead';
import { type FindingsReader, isOwnToken, type ShownStore, whileOwn } from './roundStores';
import { storesHtml } from './roundStoresHtml';
import { BACKUP_PLACE } from './backupProbe';
import { FEATURES, FeaturesCache, hasFeature } from './binaryFeatures';
import { FIRST_SEEN_KEY, NEW_CONTROLS, seenNow } from './newTags';
import { sideHereOf, sidesIn, stampThisSide, type SeenSide } from './sidesSeen';
import { type TerminalAccountsTestDoor } from './remoteAccountsHost';
import { type RemoteSessionsTestDoor } from './remoteSessionHost';
import { type SkipShellTestDoor } from './skipShellHost';
import { backupOfferOf, StorageFingerprint } from './dataMove';
import { flushChatUsage } from './chatUsageFile';
import { RoundsLogPanel, type StoresPush } from './roundsLogPanel';
import { NO_TEAM_PUSH, TeamPush } from './teamServerTab';
import { regionOr } from './logRegions';
import { PRICE_BOOK } from './priceBook';
import { ExistingFile, ServerSettingsSync, SyncOutcome } from './serverSettingsSync';
import { lockIsStale } from './settingsLock';
import { ATTEMPTS, MirrorSchedule, Retryable } from './mirrorSchedule';
import { RoleDeletions, STOOD_DOWN } from './roleDeletion';
import { forgetTheDeletions, roleDeletions } from './roleDeletionsHost';
import { ConfigReader, settingsFrom } from './settingsShape';
import { bugzServerThisSide, noticeIgnoredWorkspaceModels, onOverlayWritten, readerFor, storageReadsThisSide } from './sideConfig';
import { MIGRATION_TRIGGERS, restoreFromBeforeTheCatalog, scheduleCatalogMigration, startCatalogMigration } from './catalogMigrationHost';
import { ON_EXHAUSTED_MIGRATION_KEY } from './onExhaustedMigration';
import { startOnExhaustedMigration } from './onExhaustedMigrationHost';
import { vendorsFrom } from './vendors';
import { askPerson } from './personWait';
import { measureMark } from './measureMarks';
import { killLiveGroupsAndSay } from './processLauncher';
import * as bridge from './shellBridge';
import { type ChatModuleDoor, hostRuntime, loadShellModule, MODULE_CHAT } from './hostRuntime';

/**
 * What activation hands back. Read-only, and read by the `test:host` scenarios — a host cannot reach this extension's
 * `globalState` any other way (the "paths per side" plan E2.4: activation leaves a `coai.sideSeen@` record).
 */
export interface CoaiExports {
  /** The sides this profile has been used on, as Setup › This side lists them. */
  readonly sidesSeen: () => readonly SeenSide[];
  /**
   * The BOUND road to a terminal's remote Claude session, for a host scenario (S3-H1). Present ONLY when the extension runs in test mode: in production
   * it is absent, so no other extension can write a consent into this profile or replace the ssh call. `remoteExportGuard.test.ts` holds that.
   */
  readonly remoteSessions?: RemoteSessionsTestDoor;
  /**
   * The accounts round of the open ssh hosts, for a host scenario (E1.S3, A3-H1): replace the call, run a round, ask what is armed. Present ONLY in test
   * mode, for the same reason: in production no other extension can start a round or replace the ssh call. Built by the chat module (`shell/modules/chat/index.ts`); `remoteExportGuard.test.ts` holds that.
   */
  readonly terminalAccounts?: TerminalAccountsTestDoor;
  /**
   * The BOUND skip-shell check, for a host scenario (E3.S3): replace the offer, run the check, save and restore the memory. Present ONLY in test
   * mode, for the same reason: in production no other extension can answer the offer or write this profile's memory. `skipShellWiring.test.ts` holds that.
   */
  readonly skipShell?: SkipShellTestDoor;
  /**
   * What the one-time reset of When the rounds run out keeps in this profile's `globalState`, for a host scenario (E2.S2, T31) — a host
   * has no other way into this extension's `globalState`. Present ONLY in test mode, as `remoteSessions` is.
   */
  readonly onExhaustedMigration?: () => unknown;
}

/** The settings the Claude band's phrase file follows: the phrases themselves, and where the data directory is. */
const PHRASES_FILE_TRIGGERS = ['coai.phrases', 'coai.dataDirectory', 'coai.dataSide'] as const;

/**
 * ConnectOtherAIs — the human surface: commands, pages and no port. The review itself lives in
 * `coai-mcp`, which an MCP client owns and starts.
 *
 * <p>The restraint is deliberate and inherited from CredsForDevs: the config block is OFFERED on
 * the clipboard, never written into another program's file; the binary goes into extension
 * storage, never onto the `PATH`. (The escalation, consultation and question watchers are gone with the
 * held gates they watched — v2 E4, story s6-dead-v1-out — so nothing here polls a directory for a question.)</p>
 */
export function activate(context: vscode.ExtensionContext): CoaiExports {
  measureMark('oldActivateStart');
  // One per window, kept for the window's life: the page is cheap to redraw and expensive to
  // rebuild, and `retainContextWhenHidden` means a reopened tab keeps its scroll and its tab.
  const notifications = new NotificationsPanel();
  measureMark('oldNotifications');

  // BEFORE even that: WHERE this window keeps its data. Every line below that resolves a path — the
  // chat store, the panel, the path watch — asks `dataDir.ts`, and until this has run it answers the
  // DEFAULT directory. A window that read the choice late would read the wrong directory and write
  // a Team-server token where nothing reads it.
  storageReadsThisSide(context);
  // And how this host asks the disk whether a CLI path of the other OS's spelling is a file HERE (paths per side, E1.2):
  // before this every such path is "unknown" and kept. Installed, not imported, because the page's modules may not reach node:fs.
  useFileProbe(fileAt(statSync));
  measureMark('oldStorageSide');
  // The paths of THIS side, asked of the disk and said when missing (paths per side, E5.3) — started here, before the
  // settings mirror below writes the data directory, because the mirror and every ledger ask the watch's answer first
  // (E5.0): a named data root that is missing is never created by them.
  // ONE watch per host: the chat module starts it too (its writers ask the same findings board), whichever loads first wins (`hostRuntime().once`).
  const pathWatch = hostRuntime().once('pathWatch', () => startPathWatch(context));
  // A per-side CLI path a save by an extension that does not know it dropped is said, and offered back on a click — never
  // restored on its own (paths per side, E3 as built). Looked at now and on every settings change below.
  const cliPathKeep = startCliPathKeep(context);
  measureMark('oldPathWatch');
  // The review roles know this window's side from the start: the Settings page edits them as well as the Review
  // roles tab, and either can be the first (the "one model catalog" plan E4.3).
  bindRoles(context);
  // The chat reads this side's catalog rows (E4.6a).
  bindChatSide(context);
  // The road to a terminal's remote Claude session and the skip-list check moved with the chat (`shell/modules/chat/register.ts`, v2 E4).
  // A model-bearing setting a workspace or folder tried to set is not applied (`modelKeys.ts`); say so
  // once per window, so a team setup in `.vscode/settings.json` is not lost without a word.
  noticeIgnoredWorkspaceModels(context, vscode.workspace.getConfiguration('coai'));
  // FIRST, before anything is constructed and long before a command can be invoked: the side whose
  // settings the chat reads. Its reader falls back to the shared configuration while unbound, which
  // is the behaviour this branch exists to end — so the window in which that fallback could be
  // reached is closed by ordering rather than argued about. Four reviewers raised it in one round,
  // and `chatWiring.test.ts` now fails if this line ever drifts below a `registerCommand`.
  chatReadsThisSide(context);
  bindChatPresets(context);
  measureMark('oldBindings');

  // Exports run one at a time: two dialogs answered with the same path would otherwise race,
  // and the file would hold whichever write finished last while both reported success.
  const exportQueue = oneAtATime();
  // Declared before the panel so the hooks can reach it; assigned right after.
  let panelRef: PanelProvider;
  const roundsLog = new RoundsLogPanel({
    // The spending tab's two commands go to the sidebar's provider, which owns the window choice,
    // the price cache and the "forget" marks — one owner, whichever surface shows the numbers.
    // A window press re-asks the Team servers too: their figures are cached per window, and the new one's are not
    // fresh (1.1).
    onUsageWindow: async (window) => {
      panelRef.setUsageWindow(window);
      await askTheTeamServers(roundsLog, panelRef);
    },
    // *What it keeps missing*'s period: the server counts it, so the log is read again over it.
    onSpotsPeriod: async (period) => {
      panelRef.setSpotsPeriod(period);
      await panelRef.roundStores.recount();
      await refreshRoundsLog(roundsLog, panelRef, true);
    },
    // The Consultations tab: a server that counts them is asked again; with an older one the page itself hides the rows.
    onConsultPeriod: async (period) => {
      panelRef.consults.setPeriod(period);
      await refreshRoundsLog(roundsLog, panelRef, true);
    },
    onConsultChoice: async (choice, store) => {
      panelRef.consults.choose(choice, store);
      await refreshRoundsLog(roundsLog, panelRef, true);
    },
    // The three presses that WRITE change the database of this window only. A press brings the name of the database that
    // the page showed when it was made: another one, or a folder that this window left, and nothing is written.
    onForget: async (provider, store) => {
      if (panelRef.roundStores.isOwnNow(store)) {
        await panelRef.forgetUsage(provider);
        await refreshRoundsLog(roundsLog, panelRef, true);
      }
    },
    // The log is where every consultation is, including the ones that have lapsed out of the
    // sidebar — so this is the only surface from which the state the issue describes can be ended.
    onCloseConsultation: async (id, store) => {
      if (panelRef.roundStores.isOwnNow(store)) {
        await panelRef.closeConsultation(id);
        await refreshRoundsLog(roundsLog, panelRef, true);
      }
    },
    // The databases above the table (issue #1256). What a press came to arrives through `landed`, like every look.
    onStore: (key) => panelRef.roundStores.choose(key),
    onTouched: () => {
      panelRef.roundStores.touch();

      return Promise.resolve();
    },
    onWhereTheDataIs: async () => { await vscode.commands.executeCommand('coai.openSettings', BACKUP_PLACE); },
    // The Gates tab: the same two presses as in the sidebar, answered by its provider, which holds the listings.
    onOpenGate: (key) => panelRef.openGate(key),
    onRefreshGates: () => panelRef.refreshGates(),
    onForgetChat: async (provider, model, store) => {
      if (panelRef.roundStores.isOwnNow(store)) {
        await panelRef.forgetChatUsage(provider, model);
        await refreshRoundsLog(roundsLog, panelRef, true);
      }
    },
    // A row was opened. The list no longer carries findings — 3.78 MB of a 3.83 MB payload, for
    // rounds nobody had opened — so this is the read that replaces them, for the one round clicked.
    // The round's identity arrives WITH the request rather than being looked up in state the host
    // happens to be holding, which is what three reviewers of the code round asked for.
    // The file the person asked for. Everything that DECIDES anything is in `roundsExport`, which
    // imports no `vscode` and is therefore reachable from a test; this supplies the three things
    // that genuinely need the editor — the dialog, the write, and the two ways of saying what
    // happened. The in-flight state is the notification itself, so there is nothing to leave stuck.
    onExport: async (rows, store) => {
      // The whole job — the reads AND the write — runs inside the queue. It used to read first and
      // queue afterwards, so a hundred quick clicks started a hundred batches of four and stepped
      // straight around the cap that exists to protect the machine. (Code round, three reviewers.)
      // ONE round needs no progress bar and no cancel button — the save dialog is the whole of the
      // interaction. A SELECTION is a job: it spawns a process per round, takes seconds, and a
      // person who started it by ticking the header box must be able to stop it.
      const asJob = rows.length > 1;
      // ASKED BEFORE the progress notification exists. Raising a progress bar and then a modal the
      // person may decline means tearing the bar down again, which inverts the order of a
      // pre-condition and the job it guards. (Code round, gemini.)
      if (rows.length > ASK_ABOVE && await notifyAndAsk({
        as: 'warning',
        class: 'confirmation',
        source: 'roundsExport',
        code: 'export-many-rounds',
        modal: true,
        title: `Export ${rows.length} rounds? Each one is read separately, so this will take a while.`,
        action: 'Export',
      }) !== 'Export') {
        return;
      }
      // withProgress answers a Thenable, and the queue takes a Promise; awaiting it inside the
      // callback is what makes the two agree without a cast.
      await exportQueue(async () => (asJob
        ? vscode.window.withProgress({
          location: vscode.ProgressLocation.Notification,
          title: `Exporting ${rows.length} rounds…`,
          cancellable: true,
        }, (progress, token) => {
          // `increment` is a DELTA, so it has to be the distance travelled since the last report —
          // not one round's share. The batch read reports once, with every round done at once, and a
          // flat `100 / total` moved the bar 0.2% for a selection of five hundred and left it there
          // until the file was written. (CodeRabbit, on the pull request.)
          let reported = 0;

          return runExport(rows, {
            progress: (done, total) => {
              const step = ((done - reported) * 100) / total;
              reported = done;
              progress.report({ message: `read ${done} of ${total}`, increment: step });
            },
            cancelled: () => token.isCancellationRequested,
          }, findingsOf(panelRef, store));
        })
        : runExport(rows, {}, findingsOf(panelRef, store))));
    },
    onFindings: async (key, round, store) => {
      try {
        const found = await findingsOf(panelRef, store).one(round);
        await roundsLog.tell(key, store, found.state, found.findings, found.orders);
      } catch (reason: unknown) {
        // The row is already showing "Reading…" and only this call can move it off. A rejection
        // here — the binary gone between the list read and the click — would otherwise leave it
        // spinning for ever, which is the state this whole change exists to end.
        console.error('ConnectOtherAIs: a round\'s findings could not be read', reason);
        await roundsLog.tell(key, store, 'failed', []);
      }
    },
    // The Team server tab (1.3): each of these changes what the host asks for,
    // pushes the tab at once — "Asking <server>…" — and asks; the answer pushes it again when it lands.
    onTeamWindow: async (id) => {
      panelRef.setTeamWindow(id);
      await askTheTeamServers(roundsLog, panelRef);
    },
    onTeamRefresh: async (server) => {
      await askTheTeamServers(roundsLog, panelRef, server);
    },
    onTeamServer: async (server) => {
      panelRef.setTeamServer(server);
      await askTheTeamServers(roundsLog, panelRef);
    },
    // In front again: whatever went stale while it was behind is asked now rather than on the next minute.
    onVisible: (visible) => {
      panelRef.teamPageVisible(visible);
      panelRef.gatesPageVisible(visible);
      panelRef.roundStoresVisible(visible);
      if (visible) {
        void panelRef.refreshTeamUsage();
      }
    },
    onTeamTab: async (shown) => {
      panelRef.setTeamTabShown(shown);
      if (shown) {
        await askTheTeamServers(roundsLog, panelRef);
      }
    },
  });
  measureMark('oldRoundsLog');
  // The page draws what the watch publishes, and repaints when it changes; the server's answer about the roots reaches
  // the watch through the panel's probe (paths per side, E5.3 / E5.6).
  // A folder that was gone, or is back, is read again too.
  onFindings(() => { void panelRef.renderAfresh(); });
  const startedWith = dataDir().fsPath;
  const panel = panelRef = new PanelProvider(context, dataDir(), (chat) => loadShellModule<ChatModuleDoor>(MODULE_CHAT).then((chatModule) => chatModule.chooseFromBug(context, chat)).catch((reason: unknown) => {
    // CAUGHT, as `takeTheQuestion` is below: the review page starts this with `void`, and a throw nobody
    // catches is a press that does nothing and explains nothing. (Our own code reviewer, issue #487.)
    console.error('CoAI: choose on a bug failed', reason);
    void notify({
      as: 'warning',
      class: 'failure',
      source: 'bugz',
      code: 'bug-not-chosen',
      title: 'The bug could not be put into a chat.',
      detail: asText(reason),
    });
  }),
  // New price tables → the settings file again, since an api row's price rides in it (S3.7).
  () => {
    if (mirroring !== undefined) {
      mirrorSettings(mirroring);
    }
  });
  measureMark('oldPanelBuilt');
  // What coai-mcp said about its settings by kind reaches the path watch through the panel's probe (paths per side, E5.6).
  panel.onServerProblems = (problems) => { pathWatch.serverSaid(problems); };
  // Whatever a page is still waiting on is settled as not done when the window goes away (inFlight.ts).
  context.subscriptions.push({ dispose: () => { panel.dispose(); } });
  // A Team-server answer landing repaints the rounds log too, not only the sidebar — the page is where the company
  // figures are, and it may be open with the sidebar closed (1.1).
  // A gate listing landed: only its own tab is drawn. The rest of the page is a read of the database, and one press of ⟳ lands a listing per side.
  panel.onGatesChanged = () => { void showGates(roundsLog, panel); };
  panel.onRoundStoresChanged = () => {
    void storesLanded(roundsLog, panel);
    if (roundsLog.isOpen) {
      gateMapStoreChanged(panel.roundStores.shown().token);
    }
  };
  panel.onTeamUsageChanged = () => { void refreshRoundsLog(roundsLog, panel); };
  // The Rounds page draws from the cached store reach and does not wait for the probe; when the probe changes the cache it repaints.
  // `refreshRoundsLog` returns at once when the page is closed, so a probe landing late never paints a disposed webview.
  panel.onStoreReachChanged = () => { void refreshRoundsLog(roundsLog, panel); };

  // A Models card offers a dropped per-side CLI path back with Restore, and repaints when the keeper's list changes (E4.1).
  panel.cliPathKeep = cliPathKeep;
  const stopKeepTelling = cliPathKeep.onChanged(() => { void panel.render(); });
  context.subscriptions.push({ dispose: stopKeepTelling });

  // The settings the server reads, mirrored from activation — never from the panel.
  //
  // This was the defect a colleague hit on macOS: the write lived in `PanelProvider.render()`
  // behind its view guard, and the configuration listener was registered inside
  // `resolveWebviewView`. VS Code resolves a webview view LAZILY, so in a window where nobody had
  // opened the ConnectOtherAIs panel, nothing watched `coai.*` and nothing wrote the file. They
  // set `onExhausted` to `good_enough`, restarted, and the server went on answering `call_human`
  // from an `env` block pasted months earlier — ten third rounds in a row.
  //
  // And it stamps what it writes, because this file has more than one writer: every open window
  // has its own extension host, they all hear `onDidChangeConfiguration`, and a host loaded before
  // the last update is still running the build it started with. One of those reverted a
  // Team-server reviewer on 2026-09-07 by rewriting a runtime it did not know. An older build now
  // stands down and says so, once.
  // What the installed coai-mcp accepts (`--features`, the "one model catalog" plan E2) — one cache for the window: the
  // settings file reads its last settled answer without spawning, and the catalog migration asks it per run. Every
  // settled answer writes the file again — the first one this session, and an updated binary's.
  // A settled answer means a binary answered — after an install, an update, a restart — and the file is written again:
  // the page's root answers are dropped with it.
  const features = new FeaturesCache(() => {
    panel.forgetQconsultRootAnswers();
    mirrorSettings(settingsSync);
  });
  // The sidebar asks THIS cache too — a page that meets an updated binary re-asks the one the file is written from.
  panel.useFeatures(features);
  measureMark('oldFeaturesCache');
  const askFeatures = (): ReturnType<FeaturesCache['of']> => features.of(serverPath(context.globalStorageUri)?.fsPath, serverRun);
  const settingsSync = new ServerSettingsSync(
    () => readCoaiConfiguration(context),
    (json) => writeSettingsFile(json),
    extensionVersion(context),
    readSettingsFile,
    reportStandDown,
    underSettingsLock,
    // Read at every sync, never spawned: the last `--version` answer the panel's probe cached for
    // this side's binary, else the install record. It gates an `api` row out of the file of a
    // server too old to know the runtime.
    () => knownServerVersion(context.globalStorageUri, context.globalState),
    // An api row's price crosses with the row (the "feature review" plan S3.7): the window's shared book,
    // asking the row's own provider first when its endpoint names one.
    () => (vendor) => PRICE_BOOK.priceOf(vendor.model, vendor.baseUrl),
    // A catalog field crosses only when the binary lists it; what it last settled on, never a spawn per write.
    () => features.settled(),
    // Never written into a NAMED data root that is missing (E5.7): the watch's answer, waited for (bounded).
    () => pathWatch.dataRootMissing(),
  );
  measureMark('oldSettingsSync');
  mirrorSettings(settingsSync);
  measureMark('oldMirrorStarted');
  // Every saved choice of When the rounds run out is reset to Auto once, per profile and for the user settings once for every
  // machine Settings Sync reaches — from activation, never from the panel (onExhaustedMigrationHost.ts). The overlay clear fires
  // no configuration event, so its `after` mirrors and redraws the panel, as the catalog migration's does.
  void startOnExhaustedMigration(context, extensionVersion(context), () => {
    mirrorSettings(settingsSync);
    void panel.render();
  }, { settled: () => features.settled(), ask: askFeatures });
  // The named data root came back — made again, or its drive mounted — and a probe CONFIRMED it: the mirror, which stood
  // aside (`no-data-root`), writes now, with no settings edit (E5.7, risk item F).
  onDataRootBack(() => { mirrorSettings(settingsSync); });
  // When each new control of the Settings page was first seen here, so its "new" mark lasts a week (newTags.ts).
  void context.globalState.update(FIRST_SEEN_KEY, seenNow(context.globalState.get(FIRST_SEEN_KEY), NEW_CONTROLS, Date.now()));
  // The sides this profile has been used on (the "paths per side" plan E2.2): this side stamped at most once a day,
  // the sides gone for 90 days pruned — never awaited, so a slow store never delays a window's start.
  // A refusal is logged to the extension host, never a toast: the side is tried again at the next start.
  void stampThisSide(context.globalState, sideHereOf(thisSide(context.globalStorageUri), process.platform), Date.now(), (error) => {
    console.error('ConnectOtherAIs: this side could not be recorded in the side registry; it is tried again at the next start', error);
  });
  // Ask once now: the settled answer writes the file again (above) — so a system prompt crosses this session.
  void askFeatures();
  // Every consultant and question-consultant model DEFINITION moves into the catalog once, per settings layer
  // (the "one model catalog" plan E1.3). The env block it leads to is the one written above, byte for byte, so the
  // mirror after it is a no-op unless something was left; the panel is redrawn so a section reads the new rows.
  // The Bugz model moves into the catalog only for a binary that ranks by the row's runtime (E2.1).
  void startCatalogMigration(context, () => {
    mirrorSettings(settingsSync);
    void panel.render();
  }, async () => hasFeature(await askFeatures(), FEATURES.bugzRuntime));
  // Old Bugz keys waiting to be adopted or discarded: offered once per window, never filed by guessing.
  void offerOldBugzKeys(context.secrets, () => bugzServerThisSide(context)).catch((error: unknown) => {
    console.error('ConnectOtherAIs: the old Bugz keys could not be read', error);
  });
  // The lists are fetched here only when an api reviewer needs pricing — the one row whose cost the
  // SERVER works out — and the file is written again once they land. Nobody else pays for a download.
  if (readCoaiConfiguration(context).vendors.some((vendor) => vendor.enabled && vendor.runtime === 'api')) {
    void PRICE_BOOK.refresh().then(
      (fetched) => (fetched ? mirrorSettings(settingsSync) : undefined),
      (reason: unknown) => console.error('ConnectOtherAIs: the price lists could not be fetched', reason),
    );
  }
  // Every deletion a crashed or reloaded window left half-done: step 2 again, idempotent, and then
  // it waits for the mirror like every other one. Nothing FINISHES here, because nothing has been
  // carried yet — `tellTheDeletions` is where that happens.
  theDeletions = roleDeletions(context);
  void theDeletions.sweep().catch((reason: unknown) => {
    console.error('ConnectOtherAIs: the sweep of unfinished role deletions failed', reason);
  });

  measureMark('oldMigrationsKicked');

  context.subscriptions.push(
    {
      // The mirror's pending attempt. Dropped rather than left ticking against a host that is going
      // away — and nothing is persisted, because the next activation runs `sync()` and re-derives
      // every condition from the file itself.
      //
      // FORGOTTEN, not merely cancelled: a cancelled schedule left in the module variable is reused
      // by the next activation, which then runs against the PREVIOUS activation's sync and carries
      // its suppression, so a condition the new window has never reported is already silenced.
      // (Three reviewers, the code round.)
      dispose: forgetTheMirror,
    },
    onOverlayWritten((what) => {
      if (what === 'data-folder') {
        pathWatch.forget();
        settingsSync.forget();
      }
      mirrorSettings(settingsSync);
    }),
    vscode.workspace.onDidChangeConfiguration((e) => {
      if (e.affectsConfiguration('coai')) {
        // The settings are mirrored to the server: what the page says about the question consultant's roots is asked
        // of the disk again on the next paint, not kept from before (the fourth code round).
        panel.forgetQconsultRootAnswers();
        // Re-read WHERE first: `mirrorSettings` writes the settings file into the data directory, so
        // a changed `coai.dataDirectory` has to be in effect before that write chooses its path.
        storageReadsThisSide(context);
        if (PHRASES_FILE_TRIGGERS.some((key) => e.affectsConfiguration(key))) {
          // The Claude band's phrase file follows the phrases AND the data directory, so it is asked after the new directory is in effect.
          void panel.phrasesChanged(); // its write is its own unit and never rejects
        }
        // And the paths are asked of the disk again, the data root among them, before the mirror decides (E5.3).
        pathWatch.forget();
        void cliPathKeep.check();
        mirrorSettings(settingsSync);
        void panel.render();
      }
      // A definition written by hand, or by a page that still writes them, moves into the catalog too.
      if (MIGRATION_TRIGGERS.some((key) => e.affectsConfiguration(`coai.${key}`))) {
        void scheduleCatalogMigration(context);
      }
    }),
    bridge.registerCommand('coai.restoreCatalogBackup', () => restoreFromBeforeTheCatalog(context)),
    bridge.registerWebviewViewProvider(PanelProvider.viewType, panel),
    // The key is typed HERE or in the tab, and stored in the editor's secret storage either way.
    // A command as well as a button because the tab cannot be opened usefully without a key, and a
    // door that only exists behind the thing it unlocks is not a door.
    bridge.registerCommand('coai.setBugsAdminKey', async () => {
      // The SAME panel the section button opens, so a key set here redraws a tab that is already
      // open instead of leaving it on the face it had before the key existed.
      await usersPanel(context.secrets, () => bugzServerThisSide(context)).askForKey();
    }),
    // The CONTRIBUTOR key — what this machine sends its own pairs with, and a different credential
    // from the admin one: one issues and revokes, the other uploads, and a person who holds both
    // must be able to remove either. A command as well as a button for the reason the admin key has
    // one: a door that exists only behind the thing it unlocks is not a door.
    // Bugz keys saved before they were filed per server: the way back to them is this command, which the toast below
    // only opens — nothing is filed by guessing which server issued them.
    bridge.registerCommand('coai.settleOldBugzKeys', () => settleOldBugzKeys(context.secrets, () => bugzServerThisSide(context))),
    bridge.registerCommand('coai.setBugsContributorKey', async () => {
      await askForContributorKey(context.secrets, bugzServerThisSide(context));
      await panel.render();
    }),
    // The three tabs these opened are gone (the "one model catalog" plan E5.1 step 4): each command opens the Settings
    // page at the place that holds its editor now, for one more release.
    ...editorRedirects((command, run) => bridge.registerCommand(command, run), (place) => { openSettings(panel, place); }),
    bridge.registerCommand('coai.editPhrases', () => { openPhrases(context); }),
    // The page every notification has been going into since S1. One panel for the window, so a
    // second press reveals the one already open rather than stacking another over it.
    bridge.registerCommand('coai.showNotifications', () => { void notifications.show(); }),

    // Story 3.2b: seeing what review checkouts this machine holds, and giving one back. A PICKER
    // rather than a block on the review page, and the reason is in `reviewTreesCommand.ts` — chiefly
    // that "one at a time" becomes true by construction when the control returns one item.
    bridge.registerCommand('coai.reviewTrees', () => {
      void manageReviewTrees(reviewTreeDeps(context));
    }),
    // The same question the first install on a side asks, reachable afterwards. One flow: two ways
    // of asking it would be two ways of answering it differently.
    bridge.registerCommand('coai.changeDataDirectory', async () => {
      await askWhereDataLives(context);
      void panel.phrasesChanged(); // an overlay answer raises no configuration event; the band's phrase file follows the new directory
      await panel.renderAfresh();
    }),
    bridge.registerCommand('coai.moveDataDirectory', async () => {
      // The counter is passed IN rather than reached for, because it is the one part of a move that
      // needs a process: rounds are counted in SQL by the server binary, and counting them at the
      // DESTINATION means running that binary against a directory this window is not pointed at yet.
      await moveDataDirectory(context, (directory) => countStorage(context, directory));
      void panel.phrasesChanged(); // the directory moved: the band's phrase file is written into the new one
      await panel.renderAfresh();
    }),
    bridge.registerCommand('coai.useOneFolder', () => panel.useOneFolder()),
    bridge.registerCommand('coai.deleteOldDataFolder', async () => {
      // The same counter the move used: the old folder is read ONE more time, right before it is
      // deleted, and compared with what the move recorded. It is the only thing standing between a
      // round written after the copy and a directory that is gone.
      await deleteTheOldDataFolder(context, (directory) => countStorage(context, directory), startedWith);
      await panel.renderAfresh();
    }),
    // The data folder's backup: each press is the panel's own flow, so the palette and the Backup block are one road.
    bridge.registerCommand('coai.backupNow', () => panel.backupNow()),
    // The argument is the move's own (`backupOfferAfterMove`), never a person's: a palette press has none and asks with the picker.
    bridge.registerCommand('coai.changeBackupDirectory', (offer?: unknown) => panel.changeBackupDirectory(backupOfferOf(offer))),
    bridge.registerCommand('coai.restoreBackup', () => panel.restoreBackup()),
    bridge.registerCommand('coai.help', () => showHelp(context.extensionUri)),
    // The gear in the panel's title bar: everything configured once, in an editor tab of its own, painted by
    // the same provider as the sidebar. The argument, when there is one, is a
    // tab id; the title bar and the palette pass none, and anything that is not a tab changes nothing.
    bridge.registerCommand('coai.openSettings', (tab?: unknown) => { openSettings(panel, tab); }),
    // `coai.installServer` is the install module's (v2 E4, s5-install-module). Both doors still repaint: the module announces a (re)installed server, and this
    // listener — the panel's own button used to be the only path that repainted — makes the MCP server tab show the version that was just installed.
    { dispose: onServerInstalled(() => {
      // A (re)installed server reads the roots afresh on its start; the page asks the disk afresh too.
      void panel.serverChanged();
    }) },
    bridge.registerCommand('coai.copyConfigBlock', () => copyConfigBlock(context)),
    bridge.registerCommand('coai.copyClaudeSnippet', () => copyClaudeSnippet(context)),
    bridge.registerCommand('coai.updateClaudeSnippet', () => updateClaudeSnippet(context, panel)),
    ...registerConfigTransfer(context, () => panel.vaultKeyNames()),
    // The argument, when there is one, is a place of the page: the map of the gates gives it.
    bridge.registerCommand('coai.showRounds', (place?: unknown) => showRoundsAt(roundsLog, panel, logPlaceOf(place))),
    bridge.registerCommand('coai.showGateMap', () => { showGateMap(gateMapHost(context, panel, () => readCoaiConfiguration(context))); }),
  );

  measureMark('oldCommandsRegistered');
  measureMark('oldActivateEnd');

  return {
    sidesSeen: () => sidesIn(context.globalState, Date.now()),
    // The test doors of the remote sessions and the skip-list check are the chat module's now (`shell/modules/chat/index.ts`).
    ...(context.extensionMode === vscode.ExtensionMode.Test ? { onExhaustedMigration: () => context.globalState.get(ON_EXHAUSTED_MIGRATION_KEY) } : {}),
  };
}

export async function deactivate(): Promise<void> {
  // A window that goes away leaves nothing it launched running: every live child's group and descendants end NOW, before anything is awaited
  // (`processLauncher.ts`; the process's own `exit` does the same for the end that has no deactivate).
  killLiveGroupsAndSay();
  // No server, no port — but the chat ledger's
  // writes are deliberately NOT awaited by the turn that made them (a person's answer must not wait
  // on a disk), so a host closed the instant a turn ends could take the record with it. VS Code
  // awaits what this returns, which is the one moment the queue can be drained for free.
  // (codex and the local reviewer, the code round.)
  //
  // The drain has a CEILING and can therefore give up, which is the right trade — a window that
  // will not close is answered by VS Code killing the host, and that loses more than the ceiling
  // gives up. What it must not do is give up in silence: the console is the only surface left at
  // this point in the lifecycle, since the panel and every webview are already gone, and a record
  // saying "records were lost" cannot be written to the ledger that is what failed.
  if (!await flushChatUsage()) {
    // What it says is exactly what is known, and no more. Giving up on the WAIT does not cancel the
    // writes — they are already queued and they land if the host lives long enough — so "records
    // were lost" would be an overstatement, and an alarm that overstates is one people learn to
    // ignore. What is true is that nobody confirmed them. (local reviewer, the code round.)
    console.error(
      'ConnectOtherAIs: the ledgers were still writing when this window closed, and the drain gave '
      + 'up waiting. The queued records are not cancelled and normally still land; if the host was '
      + 'killed first, they did not. The usual cause is a data directory on a drive that stopped '
      + 'answering.',
    );
  }
}

/**
 * The mirror's schedule, and there is at most one.
 *
 * <p>A window that finds another one writing the file stands aside — which is right, because nobody
 * waits for a settings mirror — and until 2026-09-18 nothing fired again on its own after one
 * deferred attempt. A configuration change that happened to land while another window was writing
 * sat unwritten until the person changed something else, and there may not be a next time.</p>
 *
 * <p>It is a LADDER now, of three attempts over about eight seconds, and it says so when it runs
 * out: the old comment here argued that one attempt suffices because by the time it runs no lock is
 * left that this window cannot take, which is an argument about contention and says nothing at all
 * about a directory that cannot be written. `mirrorSchedule.ts` holds the contract.</p>
 */
let schedule: MirrorSchedule | undefined;

/** Which sync the schedule above is bound to, so a different one REBUILDS it rather than being ignored. */
let mirroring: ServerSettingsSync | undefined;

function mirrorSettings(settingsSync: ServerSettingsSync): void {
  if (schedule === undefined || mirroring !== settingsSync) {
    // `??=` alone bound the schedule to the FIRST sync it was ever handed, for the life of the
    // module: a later activation, or a re-created sync, kept writing through the old one and no
    // surface could show it. (gemini, the code round.)
    schedule?.cancel();
    mirroring = settingsSync;
    schedule = new MirrorSchedule(
      () => settingsSync.sync(),
      { later: (work, ms) => setTimeout(work, ms), stop: (pending) => clearTimeout(pending as NodeJS.Timeout) },
      reportNotMirrored,
      reportMirroredAfterAll,
      tellTheDeletions,
    );
  }
  schedule.start();
}

/**
 * A role deletion waits for exactly this, and for nothing it could ask itself.
 *
 * <p>Writing `coai.roles` fires the configuration listener, which starts the schedule above — so a
 * deletion that called `sync()` itself would be answered `busy`, the listener's sync would then
 * succeed, and nothing would resume the cleanup. It is told here instead, on whatever the schedule
 * reaches. (codex, the deletion plan's round.)</p>
 */
/** This window's deletions, bound at activation so the mirror's callback can reach them. */
let theDeletions: RoleDeletions | undefined;

function tellTheDeletions(outcome: SyncOutcome): void {
  if (theDeletions === undefined) {
    return;
  }
  const carried = outcome === 'written' || outcome === 'unchanged';
  // The PAYLOAD the mirror actually carried, not the settings as they read now. A write that
  // landed may have carried one that still contained the role, and the local configuration moves
  // on underneath. (codex, the deletion code round.)
  const payload = carried ? mirroring?.carried() ?? '' : '';
  // `?? ''` because `noUncheckedIndexedAccess` is on, and an outcome this map has no row for is a
  // reason nobody wrote rather than a crash.
  const reason = carried ? '' : REASONS[outcome] ?? '';

  void theDeletions.settled(carried, payload, reason).catch((reason: unknown) => {
    console.error('ConnectOtherAIs: a role deletion could not be carried on with', reason);
  });
}

/** What a person is told, per outcome. `STOOD_DOWN` is shared, because a page decides on it. */
const REASONS: Readonly<Record<string, string>> = {
  'stood-down': STOOD_DOWN,
  'no-data-root': 'the data folder this window names does not exist, so nothing is written there until it does',
  busy: 'another window kept the settings file busy',
  failed: 'the settings file could not be written',
};

/** Deactivation: drop the timer, disown anything in flight, and keep nothing for the next window. */
function forgetTheMirror(): void {
  schedule?.cancel();
  schedule = undefined;
  mirroring = undefined;
  // The deletions go with it: a coordinator left behind is one bound to the PREVIOUS activation's
  // settings reader, and the next window would prune through a context that has gone.
  theDeletions = undefined;
  forgetTheDeletions();
}

/**
 * Says that the settings the server reads are not the settings this window has, and offers the one
 * thing that can be done about it.
 *
 * <p>Through the funnel, so it is on the notifications page and in the panel's count whether or not
 * anybody sees the toast — which is the whole reason this story exists, since the 2026-09-16
 * incident was a warning shown once and missed.</p>
 *
 * <p><b>Try again re-arms the schedule from the first attempt.</b> Without it somebody who fixes the
 * permission and then changes no setting leaves the server on stale settings until the next
 * activation: the schedule has stopped and nothing else fires on its own. (codex, the plan
 * round.)</p>
 */
function reportNotMirrored(outcome: Retryable): void {
  const held = outcome === 'busy';
  raising(notifyThen(
    {
      as: 'warning',
      class: 'stand-down',
      source: 'serverSettingsSync',
      code: held ? 'settings-mirror-busy' : 'settings-not-mirrored',
      subject: vscode.Uri.joinPath(dataDir(), 'settings.json').fsPath,
      title: held
        ? 'ConnectOtherAIs could not write the server settings: another window was writing them every '
          + `time it tried, ${ATTEMPTS} times over.`
        : 'ConnectOtherAIs could not write the server settings, so the server is running on older ones.',
      detail: `Tried ${ATTEMPTS} times over about eight seconds.`,
      cure: held
        ? 'Close the other window, or change a setting again to make this one try once more.'
        : 'Check that the data directory is writable. Changing a setting makes this window try again.',
      action: 'Try again',
    },
    (choice) => {
      if (choice === 'Try again' && schedule !== undefined) {
        schedule.start();
      }
    },
  ));
}

/**
 * The write landed after all — said only to somebody who was told it had not.
 *
 * <p>Somebody who presses *Try again* and is told nothing cannot tell a retry that worked from one
 * that never fired, and the same is true of the person who fixes a permission and changes a setting
 * to make this window try. The schedule keeps this silent until a condition has actually been
 * reported, so an ordinary write says nothing: announcing every one of them would be the churn the
 * run budget exists to stop. (gemini, the code round; the plan's own reason for reporting only on
 * exhaustion, applied to the other end of the same condition.)</p>
 */
function reportMirroredAfterAll(): void {
  const subject = vscode.Uri.joinPath(dataDir(), 'settings.json').fsPath;

  // Both, because the schedule does not say WHICH condition ended and either may have. Clearing a
  // code that was never raised costs nothing; leaving one raised makes its return look like a
  // repeat and silences it.
  notifyResolved('settings-mirror-busy', subject);
  notifyResolved('settings-not-mirrored', subject);
  raising(notify({
    as: 'information',
    class: 'outcome',
    source: 'serverSettingsSync',
    code: 'settings-mirrored-after-all',
    subject,
    title: 'ConnectOtherAIs wrote the server settings after all, so it is reading what this window has.',
  }));
}

/**
 * The funnel's promise, kept when the funnel itself cannot deliver.
 *
 * <p>These are started and not awaited on purpose — the mirror must not be held until somebody
 * presses a button. But `void` on a promise is not "ignore the result", it is "nobody will ever
 * hear about a rejection", and the console is the only surface left when the surface for saying
 * things is the thing that failed.</p>
 */
function raising(raised: Promise<unknown>): void {
  raised.catch((reason: unknown) => {
    console.error('ConnectOtherAIs: the settings mirror could not raise its own message', reason);
  });
}

/**
 * The `coai.*` settings as the sync wants them: one read, both halves, no VS Code type leaving.
 *
 * <p><b>Read as THIS SIDE has them.</b> The file this feeds is what `coai-mcp` reads, so it decides
 * which binaries the GATE's reviewers are launched from — and it used to be filled from the shared
 * configuration alone. With *Separate settings for each side* on, that ran a WSL window's rounds off
 * the vendor rows of another side: the widest blast radius of the same bypass the chat had, because
 * a review is what the product is for. The reader is the one in `sideSettings`, the same one the
 * panel and the chat go through.</p>
 */
function readCoaiConfiguration(context: vscode.ExtensionContext) {
  const config: ConfigReader = readerFor(context, vscode.workspace.getConfiguration('coai'));

  return {
    settings: settingsFrom(config),
    vendors: vendorsFrom(config('vendors')),
  };
}

/**
 * Writes the settings file the server reads out of its own data directory.
 *
 * <p>The directory is created first: on a machine where no review has ever run it does not exist
 * yet, and the settings are the one thing that has to be there BEFORE the first round rather than
 * after it.</p>
 */
async function writeSettingsFile(json: string): Promise<void> {
  await createDataDirectory();
  // Written beside it and renamed over it, the way an answered escalation already is. `writeFile`
  // truncates before it fills, so a host killed between the two leaves every other window — and the
  // server — reading a truncated file. That is worse than the revert this epic is about, and it
  // cannot be recovered from, because the original is gone. Raised on story 2.1's plan round.
  const target = vscode.Uri.joinPath(dataDir(), 'settings.json');
  const temp = vscode.Uri.joinPath(dataDir(), `settings.json.${process.pid}.tmp`);
  // Node's write and rename, never VS Code's: those make missing parent folders, so a named data root removed after
  // `createDataDirectory` asked for it was made again by the write (the "paths per side" plan E5.7, risk item F).
  await fsp.writeFile(temp.fsPath, json, 'utf8');

  // The last thing before the rename: are we still the holder? A process suspended past the stale
  // window — a laptop closing mid-write is the ordinary way — is broken as dead by another window,
  // and would otherwise wake up and land a payload decided before that window's write existed. This
  // narrows that to the microseconds between this check and the rename, which is as far as it can be
  // taken without a lease that renews. Raised on this story's plan round.
  if (held.length > 0 && !(await lockHolds(held))) {
    await fsp.rm(temp.fsPath, { force: true }).catch(() => undefined);
    throw new Error(
      'the settings lock was taken over while this write was in flight, so these settings are not on '
        + 'disk; another window is writing and an attempt is scheduled',
    );
  }

  await renameWithRetry(temp.fsPath, target.fsPath).catch(async (reason: unknown) => {
    await fsp.rm(temp.fsPath, { force: true }).catch(() => undefined);
    throw reason;
  });
}

/**
 * Runs the settings read, the version comparison and the write with nobody else in the file.
 *
 * <p>Every window on this machine writes this one path, so the guard that reads a stamp and then
 * overwrites it is a time-of-check-to-time-of-use race: two guard-aware hosts can both read a stamp
 * they are allowed to overwrite, and the second to finish wins with a payload decided before the
 * first one's write existed.</p>
 *
 * <p><b>The lock is an O_EXCL create, and the reason is worth keeping.</b> The first version claimed
 * exclusion from `vscode.workspace.fs.rename(…, { overwrite: false })` — and whether THAT is atomic
 * is not documented anywhere; the disk provider checks for existence and then renames, which is
 * check-then-act, so the whole guarantee rested on an implementation detail. `fs.open(path, 'wx')`
 * is O_EXCL on every platform this runs on, which is a promise the operating system makes.</p>
 *
 * <p>A lock that cannot be taken is not an error and nothing WAITS — but the caller is told, because
 * nothing else will fire on its own and the configuration would otherwise sit unwritten until the
 * person happened to change something else.</p>
 */
async function underSettingsLock(work: () => Promise<void>): Promise<boolean> {
  await createDataDirectory();
  const token = await takeLock();
  if (token === '') {
    return false;
  }

  held = token;
  try {
    await work();
  } finally {
    held = '';
    // ONLY while it is still ours. A window whose lock was broken as stale would otherwise delete
    // its SUCCESSOR's lock on the way out, and a third window would walk in while the second was
    // still writing — the race, produced by the release. Raised on this story's plan round.
    if (await lockHolds(token)) {
      await fsp.rm(lockPath()).catch(() => undefined);
    }
  }

  return true;
}

/**
 * The ONE road by which this file makes the data directory — for the settings file and for its lock.
 *
 * <p>It makes the default location, and a side folder inside a named root that exists; it REFUSES a named root that is
 * missing (the "paths per side" plan E5.7, decided with the operator as D3): creating `/mnt/z/coai` while the drive is
 * not mounted wrote the server's settings into a bare mount point, and hid the one condition the page and the notice
 * now report. The refusal is the finding's sentence; the mirror reads it as a write it must not retry
 * (`no-data-root`), and the person is told once per start by the notice, never twice for one folder.</p>
 */
async function createDataDirectory(): Promise<void> {
  await refuseUnderMissingRootOnceSettled(dataDir().fsPath);
  const made = await makeDataDirectory(dataDir().fsPath);
  if (!made.made) {
    // The settings write's contract is to throw what it could not do; the mirror reads the refusal from there.
    throw refusalError(made);
  }
}

/** The token this window currently holds, or empty. Read by the write, just before it renames. */
let held = '';

function lockPath(): string {
  return path.join(coaiDataDir(), 'settings.lock');
}

/** Whether the lock on disk is still the one we took. */
async function lockHolds(token: string): Promise<boolean> {
  return await fsp.readFile(lockPath(), 'utf8').then((t) => t === token, () => false);
}

/**
 * Take the lock, or answer empty.
 *
 * <p>The token is this process and this moment, so a window can tell its OWN lock from the one that
 * replaced it. `wx` fails with `EEXIST` when the file is there, which is the whole mechanism.</p>
 */
async function takeLock(mayBreakAStaleOne = true): Promise<string> {
  // `randomUUID`, not `Math.random`: uniqueness is all this needs, but a pseudorandom generator in a
  // token is a shape worth not having — and an analyser is right to ask about one without reading
  // what the token is for. The crypto one is the same line and answers the question.
  const token = `${process.pid}:${Date.now()}:${randomUUID()}`;
  try {
    await fsp.writeFile(lockPath(), token, { encoding: 'utf8', flag: 'wx' });

    return token;
  } catch (e) {
    // Only EEXIST means somebody holds it. A permissions error or a dead volume is not contention,
    // and sending those into stale-breaking would have this window reading and deleting a lock it
    // had no business touching. Accepted finding, this story's code round.
    if (!isAlreadyThere(e)) {
      return '';
    }

    // ONE attempt at breaking a stale lock, never a loop: a lock somebody keeps re-taking between
    // our delete and our create would otherwise spin the extension host instead of skipping a write
    // nobody would have missed.
    return mayBreakAStaleOne ? breakIfStale() : '';
  }
}

function isAlreadyThere(e: unknown): boolean {
  return typeof e === 'object' && e !== null && (e as { code?: unknown }).code === 'EEXIST';
}

/**
 * A lock older than any write could take belonged to a window that died.
 *
 * <p>The token is read before and after the staleness decision, so a lock that was RELEASED and
 * re-taken while this looked at it is left alone rather than deleted out from under its new owner.
 * That narrows the window; it does not close it, and the limit is recorded honestly in
 * the extension module notes — deleting a file by path is check-then-act, and there is no
 * compare-and-unlink to be had.</p>
 */
async function breakIfStale(): Promise<string> {
  try {
    const before = await fsp.readFile(lockPath(), 'utf8');
    const onDisk = await fsp.stat(lockPath());
    if (!lockIsStale(onDisk.mtimeMs, Date.now())) {
      return '';
    }
    if ((await fsp.readFile(lockPath(), 'utf8')) !== before) {
      return '';
    }
    await fsp.rm(lockPath());
  } catch {
    return '';
  }

  // Deleted it; take it the ordinary way rather than assuming the gap is ours. Two windows can
  // reach this line together and only one of their exclusive creates can succeed, which is the point.
  return takeLock(false);
}

/**
 * The settings file as it is now, or which of the two ways it could not be read.
 *
 * <p><b>Absent and unreadable are different answers and the difference decides a write.</b> An
 * earlier draft answered `''` for both, so a file that is locked, or on a volume that blinked, was
 * indistinguishable from a file that is not there — and "not there" is permission to overwrite. That
 * is the exact revert this whole epic is about, reached through a different door. Three reviewers
 * found it independently on this story's code round.</p>
 *
 * <p>Only a confirmed `FileNotFound` is absent. Everything else — a permission error, a disconnected
 * volume, a provider that threw — stands the write down and is retried on the next change.</p>
 */
async function readSettingsFile(): Promise<ExistingFile> {
  try {
    return {
      kind: 'contents',
      text: new TextDecoder().decode(
        await vscode.workspace.fs.readFile(vscode.Uri.joinPath(dataDir(), 'settings.json')),
      ),
    };
  } catch (e) {
    return e instanceof vscode.FileSystemError && e.code === 'FileNotFound'
      ? { kind: 'absent' }
      : { kind: 'unreadable' };
  }
}

/**
 * This build's own version, from the manifest VS Code loaded it from.
 *
 * <p>`packageJSON` is `any`, so it is narrowed here rather than asserted: a manifest without a
 * version string yields an empty one, and an empty version makes the sync behave exactly as it did
 * before the stamp existed. Being unable to name yourself is a reason to stand aside from the
 * comparison, never a reason to guess at it.</p>
 */
function extensionVersion(context: vscode.ExtensionContext): string {
  const manifest: unknown = context.extension.packageJSON;
  if (typeof manifest !== 'object' || manifest === null) {
    return '';
  }
  const version = (manifest as Record<string, unknown>)['version'];

  return typeof version === 'string' ? version : '';
}

/**
 * Says that a newer build's settings were left alone, and offers the one action that fixes it.
 *
 * <p>Once per session, from the sync, which cannot import this module. A window running an older
 * build reverts settings SILENTLY today — that silence is the whole defect, seen from the other
 * side — and the cure is not a setting or a reinstall: it is reloading this window, which is what
 * makes VS Code pick up the extension it has already downloaded.</p>
 */
function reportStandDown(theirVersion: string): void {
  // Through the funnel, and through `notifyThen` rather than `notifyAndAsk`: this is raised from
  // inside `serverSettingsSync`'s critical section, so waiting here for somebody to press a button
  // would hold that section for as long as the toast sat on screen and turn every later sync into
  // a 'busy'. The record lands either way — which is the point, because on 2026-09-16 this exact
  // warning was shown once, missed, and the machine ran ninety minutes on stale settings.
  void notifyThen(
    {
      as: 'warning',
      class: 'stand-down',
      source: 'serverSettingsSync',
      code: 'settings-stood-down',
      title: `ConnectOtherAIs left the server settings alone: they were written by version ${theirVersion}, `
        + 'which is newer than the build this window is running. Reload the window to catch up.',
      cure: 'Reload this window — it picks up the extension VS Code has already downloaded.',
      action: 'Reload Window',
    },
    (choice) => {
      if (choice === 'Reload Window') {
        void vscode.commands.executeCommand('workbench.action.reloadWindow');
      }
    },
  );
}

/** The one answer, as the Uri the rest of this file wants. It lives in `dataDir.ts`. */
function dataDir(): vscode.Uri {
  return vscode.Uri.file(coaiDataDir());
}

async function copyConfigBlock(context: vscode.ExtensionContext): Promise<void> {
  const path = serverPath(context.globalStorageUri);
  if (path === undefined) {
    void notify({
      as: 'error',
      class: 'refusal',
      source: 'installServer',
      code: 'no-build-for-this-platform',
      subject: `${process.platform}-${process.arch}`,
      title: 'There is no published coai-mcp build for this platform yet.',
    });
    return;
  }
  // Whether it is there is a question about THIS side's disk. It used to be a question about a
  // remembered version shared by every window of the profile, so a WSL window handed out a path
  // that did not exist and called it installed. `stat` answers it; asking for the full status would
  // launch a `--version` process to learn something the stat already knew.
  const installed = await serverExists(context.globalStorageUri);
  // The same block the install flow copies, carrying the same two variables: a person who comes back
  // to the ⋯ menu after choosing a directory must not be handed an entry that ignores the choice.
  await vscode.env.clipboard.writeText(mcpServerBlock(path.fsPath, serverEnv()));
  void notify({
    as: 'information',
    class: 'outcome',
    source: 'installServer',
    code: 'mcp-block-copied',
    title: installed
      ? 'The MCP config block is on your clipboard — paste it into your client and restart it.'
      : 'The block is on your clipboard, but coai-mcp is not installed yet — run "Install the MCP Server…" first.',
  });
}

async function copyClaudeSnippet(context: vscode.ExtensionContext): Promise<void> {
  // The source is filled in from THIS side's Conventions git URL: the default without a question, any other URL only
  // after the person agrees to commit it, a local folder or `off` never (snippetInWorkspace.ts).
  const { status, message } = await copySnippet(readCoaiConfiguration(context).settings.conventionsSource);
  void notify({
    as: 'information',
    class: 'outcome',
    source: 'claudeSnippet',
    code: 'gate-snippet-copied',
    // The KIND, not the whole status: `current`, `older`, `ahead`, `absent` is the distinction worth counting, and a
    // version number in the key would mint one per release.
    subject: status.kind,
    title: message,
  });
}

/**
 * "Update the snippet": every outdated two-marker block in the workspace's instruction files replaced in place, in one
 * undoable edit left unsaved — then the panel repaints, so its line about the snippet says what is left.
 */
async function updateClaudeSnippet(context: vscode.ExtensionContext, panel: { snippetChanged(): Promise<void> }): Promise<void> {
  const message = await updateSnippet(readCoaiConfiguration(context).settings.conventionsSource);
  void notify({ as: 'information', class: 'outcome', source: 'claudeSnippet', code: 'gate-snippet-updated', title: message });
  void panel.snippetChanged();
}

/** The rounds log at a place: in the database that the map of the gates counted, and its tab and stage. */
async function showRoundsAt(log: RoundsLogPanel, panel: PanelProvider, place: LogPlace | undefined): Promise<void> {
  await showRoundsLog(log, panel);
  if (place === undefined) {
    return;
  }
  log.goTo(place);
  if (place.store !== undefined && place.store !== panel.roundStores.shown().store.key) {
    await panel.roundStores.choose(place.store);
  }
}

/**
 * The rounds log, opened — or brought forward, if it is already open.
 *
 * <p>It was a markdown FILE, `rounds.md` under the data directory, written and then opened as a
 * text document and rewritten every five seconds while its tab was open. Fifty-three lines of
 * tables nobody could sort, filter or search, and a rewrite that reloaded the editor on every tick.
 * The page keeps the same command and the same data; only the surface changed.</p>
 */
async function showRoundsLog(log: RoundsLogPanel, panel: PanelProvider): Promise<void> {
  // The page FIRST, from the session files alone — everything it has ever shown comes from those, so
  // it is complete without the database. Reading the database spawns the server, and a person who
  // opened a log should not wait on a process to see it: the findings arrive in the next push, a
  // moment later. Raised by the gate as blocking the panel on an unannounced read.
  const first = await firstPaint(panel);
  log.show(first.rows, first.usage, undefined, undefined, undefined, undefined, first.stores);
  // The page's own clock for the Team-server figures: every minute while it is open, whether or not the sidebar is,
  // and stopped when it closes. Company figures only while the Team server tab is the one showing (teamTabSelection.ts).
  // The page's closing is what ends both — and tells the host the Team server tab is no longer showing, which no
  // message from a closing page ever could (teamTabHost.ts).
  // The gate files of the Gates tab are read on that same clock's terms: only while the page is open (issue #1228).
  log.whileOpen(() => {
    panel.consults.reset();
    const stops = [panel.teamPageOpened(), panel.gatesPageOpened(), panel.roundStoresOpened(), () => { gateMapStoreChanged(''); }];
    return () => { stops.forEach((stop) => { stop(); }); };
  });
  await refreshRoundsLog(log, panel, true);
}

/**
 * Push the page at once — the new window or server says "Asking <server>…" rather than showing the old answer — and
 * ask; the answer pushes again when it lands, through `onTeamUsageChanged`. `force` is a server whose figures are asked
 * again whatever is fresh: the Refresh button.
 */
async function askTheTeamServers(log: RoundsLogPanel, panel: PanelProvider, force = ''): Promise<void> {
  const asking = panel.refreshTeamUsage(force);
  await refreshRoundsLog(log, panel, true);
  await asking;
}

/** What a page opens with, all of one database: built again when another one was chosen meanwhile. */
async function firstPaint(panel: PanelProvider): Promise<{ readonly rows: readonly LogRow[]; readonly usage: string; readonly stores: StoresPush }> {
  const shown = panel.roundStores.shown();
  const rows = await logRows(panel, undefined, shown);
  const usage = await regionOr('spending', () => panel.usageTab());

  return isStillShown(panel, shown) ? { rows, usage, stores: storesPush(panel, panel.roundStores.shown()) } : firstPaint(panel);
}

/** The Gates tab of an OPEN log, from the listings the provider holds. */
async function showGates(log: RoundsLogPanel, panel: PanelProvider): Promise<void> {
  if (log.isOpen) {
    log.showGates(await regionOr('gates', () => gateLogHtml(...panel.gateListings())));
  }
}

/** Keeps an OPEN log current while a round runs. Nothing is read when nobody is looking. */
async function refreshRoundsLog(log: RoundsLogPanel, panel: PanelProvider, force = false): Promise<void> {
  if (!log.isOpen) {
    return;
  }
  // Everything below is of ONE database: the one that is shown now. Another one may be chosen while this is built.
  const shown = panel.roundStores.shown();
  const fresh = await logOf(panel, shown);
  // Each tab built on its own: one that throws becomes a sentence in its own place and the push still
  // runs. Built inline as arguments, an unpriced consultation's TypeError skipped this whole call, and
  // the date switch and *What it keeps missing* stopped answering with it (2026-09-23).
  const usage = await regionOr('spending', () => panel.usageTab());
  const spots = await regionOr('blind-spot', () => blindSpotsHtml(fresh, panel.spotsPeriod()));
  const consultations = await regionOr('consultations', () => panel.consultationsTab(fresh, shown.token));
  // The Questions tab: what `--log` carried of question_consults — none from an older server, which is an empty tab.
  const qconsults = await regionOr('questions', async () => qconsultLogHtml(fresh.questions ?? []));
  const team = teamRegion(panel);
  const rows = await logRows(panel, fresh, shown);
  // Last: a listing that landed while the rest was read has been pushed already, and must not be taken back.
  const gates = await regionOr('gates', () => gateLogHtml(...panel.gateListings()));
  if (!isStillShown(panel, shown)) {
    return; // the press or the look that changed it draws the page itself, and this one must not land after it
  }
  log.update(
    rows,
    usage,
    force,
    spots,
    fresh.totals,
    consultations,
    qconsults,
    team,
    gates,
    storesPush(panel, panel.roundStores.shown()));
}

/** An answer about the databases: the cards alone, unless the rows are other ones now. A page with ten databases is not built ten times. */
async function storesLanded(log: RoundsLogPanel, panel: PanelProvider): Promise<void> {
  if (!log.isOpen) {
    return;
  }
  const now = storesPush(panel, panel.roundStores.shown());
  if (log.holds(now)) {
    log.showStores(now);
  } else {
    await refreshRoundsLog(log, panel);
  }
}

const isStillShown = (panel: PanelProvider, { token, version }: ShownStore): boolean => {
  const now = panel.roundStores.shown();

  return now.token === token && now.version === version;
};

const storesPush = ({ roundStores }: PanelProvider, { token, version, store }: ShownStore): StoresPush =>
  ({ token, version, html: storesHtml({ stores: roundStores.cards(), shown: store, offer: roundStores.offer(), problem: roundStores.problem() }) });

const logOf = async (panel: PanelProvider, { read }: ShownStore): Promise<DbLog> => (read === undefined ? panel.roundsLog() : read.log);

/** The reads of a round go to the database that its row was drawn from. */
const findingsOf = (panel: PanelProvider, store: string): FindingsReader => (isOwnToken(store)
  ? whileOwn(() => panel.roundStores.isOwnNow(store), { one: (key) => panel.roundFindings(key.sessionId, key.stage, key.number), many: (keys, stop) => panel.roundFindingsMany(keys, stop) })
  : { one: (key) => panel.roundStores.findings(store, key), many: (keys, stop) => panel.roundStores.findingsMany(store, keys, stop) });

/** The Team server tab's push, or — when it cannot be built — no tab at all, said where errors are found. */
function teamRegion(panel: PanelProvider): TeamPush {
  try {
    return panel.teamTabPush();
  } catch (reason: unknown) {
    console.error('ConnectOtherAIs: the rounds log could not build its Team server tab', reason);

    return NO_TEAM_PUSH;
  }
}

/**
 * Every row the log shows: the review rounds and the conversations, in one table, newest first.
 *
 * <p>One function because there are two call sites — the first paint and every tick after it — and
 * they must not drift. The first paint used to pass `undefined` for the database and the tick a real
 * one, and that difference is the whole of what varies between them; everything else being written
 * out twice is how a column ends up on one of the two.</p>
 *
 * <p><b>The same {@link PanelProvider.modelPrice} prices both halves.</b> A conversation and a review
 * round on one model are then worked out by one rule, which is the point of merging them into one
 * table at all: the answer to "what did today cost" is a sum, and a sum of two differently-derived
 * numbers is not one.</p>
 */
async function logRows(panel: PanelProvider, database: DbLog | undefined, { read }: Pick<ShownStore, 'read'> = {}): Promise<LogRow[]> {
  const priceOf = await panel.modelPrice();

  return mergedRows(
    rowsFrom(
      // A database of another folder brings its rounds with it; the ledger here knows nothing of them.
      read === undefined ? await readSessions() : read.sessions, Date.now(), priceOf, read === undefined ? await panel.usageLines() : [], database, panel.vendorIds()),
    chatRows(await panel.chatLines(), priceOf),
  );
}

/**
 * The three fields the rounds database keys a round by, checked rather than asserted.
 *
 * <p>A type PREDICATE, not an `as`: the value came off a webview bridge, and a cast there tells the
 * compiler to stop checking exactly where checking is the point. (Code round, codex.)</p>
 */
/** The three fields a round is keyed by, as one string — so a Map can hold the whole tuple. */
function keyOf(key: { sessionId: string; stage: string; number: number }): string {
  return `${key.sessionId}\u0000${key.stage}\u0000${key.number}`;
}

function isRoundKey(value: unknown): value is { sessionId: string; stage: string; number: number } {
  if (typeof value !== 'object' || value === null) {
    return false;
  }
  const maybe = value as Record<string, unknown>;

  return typeof maybe['sessionId'] === 'string' && typeof maybe['stage'] === 'string'
    && typeof maybe['number'] === 'number';
}

/**
 * One export, with whatever progress and cancellation the caller can offer.
 *
 * <p>Outside `activate` so the wiring stays a wiring: this is the half that needs the editor — the
 * dialog, the atomic write, the two ways of speaking — and everything that decides anything is in
 * `roundsExport`, which imports no `vscode` at all.</p>
 */
async function runExport(
  rows: readonly ExportableRow[],
  extra: Partial<ExportPorts>,
  reader: FindingsReader,
): Promise<ExportOutcome> {
  return readAndExport(rows, async (row) => {
    // A row we cannot build a database key from is FAILED, not `absent`. `absent` says the database
    // has no record of this round, which is a claim — and we have not asked it anything. Failing
    // closed is the rule this story is built on. (Code round, gemini.)
    const key = row['dbKey'];
    if (!isRoundKey(key)) {
      return { state: 'failed' as const, findings: [] };
    }
    const found = await reader.one(key);

    // Spread rather than cast: `DbFinding` is a closed type and the CSV writer takes the open shape
    // a bridge message has, so the copy is what makes the two agree honestly.
    return { state: found.state, findings: found.findings.map((one) => ({ ...one })) };
  }, {
    pickPath: async (name) => (await askPerson(() => vscode.window.showSaveDialog({
      defaultUri: vscode.Uri.file(name),
      filters: { 'Comma-separated values': ['csv'] },
      saveLabel: 'Export',
    })))?.fsPath,
    write: (path, text) => writeFileAtomically(path, text),
    report: (message) => void notify({
      as: 'information', class: 'outcome', source: 'roundsExport', code: 'rounds-exported', title: message,
    }),
    reportError: (message) => void notify({
      as: 'error', class: 'failure', source: 'roundsExport', code: 'rounds-not-exported', title: message,
    }),
    ...extra,
  }, new Date(), async (all) => {
    // ONE spawn for the whole selection — story C2, and the reason the per-round reader above is
    // now only the fallback inside `readManyFindings`.
    //
    // A row we cannot build a key from is never SENT: the server answers one entry per key it was
    // given, so asking about a row that has no key would shift every answer after it by one. It
    // keeps its slot here and is failed, exactly as it is above.
    const keys = all.map((row) => {
      const key: unknown = row['dbKey'];

      return isRoundKey(key) ? key : undefined;
    });
    // The token goes with it. `readAndExport` asks `cancelled` again when the read returns, but a
    // selection is ONE process now, so a cancel that did not reach the child would do nothing at all
    // until that process finished. (Plan round, three reviewers.)
    const found = await reader.many(
      keys.filter((key) => key !== undefined), extra.cancelled);

    // Matched by the WHOLE key, never by position. The reader answers in the order asked, so an
    // index would work today — and would go on working right up until something streamed, retried or
    // de-duplicated, at which point one round's findings would be written onto another round's row
    // and nothing would look wrong. Three reviewers of the code round asked for this. (Code round.)
    const byKey = new Map(found.map((one) => [keyOf(one.key), one.found]));

    // Each answer travels back attached to the ROW it is about, so the coordinator never has to
    // pair by position either — the same objection, one boundary further out. (Code round, codex.)
    return all.map((row, at) => {
      const key = keys[at];
      const one = key === undefined ? undefined : byKey.get(keyOf(key));

      return {
        row,
        found: one === undefined
          ? { state: 'failed' as const, findings: [] }
          : { state: one.state, findings: one.findings.map((finding) => ({ ...finding })) },
      };
    });
  });
}

/**
 * What a data directory holds, counted — the before and after of a move.
 *
 * <p>Three counts, because they fail differently: the database is one file and nearly always
 * arrives whole, the sessions are a hundred small ones and are exactly what a partial copy loses,
 * and the ledger is a single growing file. `verificationFailure` compares them; this only counts.</p>
 *
 * <p>The rounds are counted by the SERVER, in SQL, because there is no SQLite in this extension —
 * which is also why this needs the binary and a directory to point it at. The other two are files,
 * and are read wherever they are.</p>
 */
async function countStorage(
  context: vscode.ExtensionContext,
  resolvedDirectory: string,
): Promise<StorageFingerprint> {
  const server = serverPath(context.globalStorageUri);
  const root = vscode.Uri.file(resolvedDirectory);

  // `limit: 1` because only the TOTALS are wanted, and they are counted in SQL rather than over the
  // page that comes back — asking for two hundred rounds to count them would be reading a history
  // to learn how long it is.
  const log = server === undefined
    ? undefined
    : await readLog(server.fsPath, { limit: 1 }, serverRunAt(server.fsPath, resolvedDirectory));

  return {
    // `log.read` is the server saying it ANSWERED, as opposed to `readLog` turning a spawn that
    // failed into an empty log. Without carrying it, a source and a destination that both failed to
    // read produce identical all-zero counts, verify each other, and offer a delete for a directory
    // nothing ever read. (CodeRabbit, Major.)
    read: log?.read === true,
    rounds: log?.totals.rounds ?? 0,
    sessions: await countIn(vscode.Uri.joinPath(root, 'sessions'), '.json'),
    usageLines: await countLines(vscode.Uri.joinPath(root, 'usage.jsonl')),
    // Every moved DIRECTORY, so an edited prompt, a new picture or an audit record is seen — three
    // counts covered the database, the sessions and the ledger, and the inventory moves sixteen
    // things. (codex, code round.) What this still cannot see is a file edited in place without
    // changing the count; hashing every byte of a copy that is on a network drive by definition is
    // the price of that last increment, and it is not taken.
    entries: await countEach(root),
  };
}

/** How many entries each moved directory holds, by name. Absent directories are not named at all. */
async function countEach(root: vscode.Uri): Promise<Record<string, number>> {
  const counted: Record<string, number> = {};
  for (const entry of DATA_TO_MOVE.filter((name) => name.endsWith('/'))) {
    // The finished jobs only: a live job is not copied, so counting it would read as a copy that lost it.
    const held = entry === ROLE_JOBS
      ? (await finishedJobs(vscodeJobReader, root.fsPath)).length
      : await countIn(vscode.Uri.joinPath(root, entry.replace(/\/$/u, '')), '');
    if (held > 0) {
      counted[entry] = held;
    }
  }

  return counted;
}

/**
 * How many entries of a kind a directory holds. A directory that is not there holds none.
 *
 * <p>An empty `extension` counts everything, including subdirectories: for `chat-conversations/` or
 * `consultations/` what matters is that the count moves when something is added, not what it is.</p>
 */
async function countIn(directory: vscode.Uri, extension: string): Promise<number> {
  try {
    const entries = await vscode.workspace.fs.readDirectory(directory);

    return extension.length === 0
      ? entries.length
      : entries.filter(([name, kind]) => kind === vscode.FileType.File && name.endsWith(extension)).length;
  } catch {
    return 0;
  }
}

/**
 * How many non-empty lines a file holds. A file that is not there holds none.
 *
 * <p>Counted over the BYTES. Decoding the ledger into a string and splitting it allocated three
 * full-size copies of a file that grows for ever — a gigabyte of it froze the flow before the
 * progress notification existed to say anything. (codex, code round.) A newline is one byte in
 * UTF-8 and cannot appear inside a multi-byte sequence, so counting them needs no decoder.</p>
 */
async function countLines(file: vscode.Uri): Promise<number> {
  const NEWLINE = 0x0a;
  try {
    const bytes = await vscode.workspace.fs.readFile(file);
    let lines = 0;
    let started = false;
    for (const byte of bytes) {
      if (byte === NEWLINE) {
        lines += started ? 1 : 0;
        started = false;
      } else if (byte !== 0x0d && byte !== 0x20 && byte !== 0x09) {
        started = true;
      }
    }

    return lines + (started ? 1 : 0);
  } catch {
    return 0;
  }
}

/**
 * The server's own session files, from the ONE place that knows where they are.
 *
 * <p>It used to resolve the directory here, for a third time in this product and differently from
 * both of the others: it read `COAI_DATA_DIR` raw, ignored `COAI_DATA_SIDE` entirely, and did not
 * trim. On a side-partitioned installation that read `<root>/sessions` while everything else wrote
 * `<root>/<side>/sessions`, so the rounds-log page listed somebody else's sessions or none.</p>
 *
 * <p>The settings layer made it worse rather than exposing it: a directory chosen in the panel lives
 * in a setting, which a `process.env` read cannot see at all — so this would have gone on reading
 * `%LOCALAPPDATA%` for every person who used the new feature. One rule, asked once.</p>
 */
async function readSessions(): Promise<SessionFile[]> {
  const sessionsDir = vscode.Uri.joinPath(dataDir(), 'sessions');
  const sessions: SessionFile[] = [];
  try {
    for (const [name, kind] of await vscode.workspace.fs.readDirectory(sessionsDir)) {
      if (kind !== vscode.FileType.File || !name.endsWith('.json')) {
        continue;
      }
      const bytes = await vscode.workspace.fs.readFile(vscode.Uri.joinPath(sessionsDir, name));
      const session = parseSession(new TextDecoder().decode(bytes));
      if (session !== undefined) {
        sessions.push(session);
      }
    }
  } catch {
    // No data dir yet — an empty view says so honestly.
  }
  return sessions;
}

/**
 * The world the review-tree picker reaches through — one place, so the flow itself is a unit test.
 *
 * <p>The opener is story 3.2a's, not a second one: a checkout opens the same way whether a person
 * reached it from a review row or from this list.</p>
 */
function reviewTreeDeps(context: vscode.ExtensionContext): TreesDeps {
  const server = serverPath(context.globalStorageUri);
  const missing = 'the server binary is not installed yet, so this machine cannot be asked what it holds';

  return {
    // Both spawn a process that asks git about every repository a checkout came from, and a removal
    // may wait on a multi-gigabyte delete. Minutes of a picker that has not opened, with nothing on
    // screen, reads as a command that did nothing. (Code round, three findings.)
    list: async () => (server === undefined
      ? { ok: false, tooOld: false, why: missing }
      : whileBusy('Reading the review checkouts on this machine…', () => readTrees(server.fsPath))),
    remove: async (name, withIgnored) => (server === undefined
      ? { ok: false, tooOld: false, why: missing }
      : whileBusy('Giving the checkout back…', () => removeTree(server.fsPath, name, withIgnored))),
    open: (path) => openTreeFolder(path),
    pick: async (choices, title) => askPerson(() => vscode.window.showQuickPick(
      choices.map((one) => ({ ...one })),
      { title, matchOnDetail: true, ignoreFocusOut: true })) as Promise<Choice | undefined>,
    // Through the one funnel, never `showInformationMessage` directly: this extension counts
    // every place it speaks to a person, and the count only ever falls. The `code` is a literal
    // here because a scan enforces that; the SUBJECT is what makes two trees two counters.
    say: (said, about) => {
      void notify({
        as: about.failed ? 'warning' : 'information',
        class: about.failed ? 'refusal' : 'outcome',
        source: 'reviewTrees',
        code: 'review-trees-said',
        subject: about.subject,
        title: said,
      });
    },
  };
}

/** A notification-area spinner for the two calls that can take minutes. */
function whileBusy<T>(title: string, doing: () => Promise<T>): Promise<T> {
  return Promise.resolve(vscode.window.withProgress(
    { location: vscode.ProgressLocation.Notification, title },
    async () => doing()));
}
