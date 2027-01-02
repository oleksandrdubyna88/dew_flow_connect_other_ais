/* eslint-disable max-lines -- 3752 lines, over the 800 this package sets for NEW code.
   The limit is a boundary, not a rewrite mandate: splitting this file is a change with its own
   review. `reportUnusedDisableDirectives` turns this line into an error the day that happens. */
import { GLANCE_CEILING_MS, LedgerGlance, NOT_LOOKED, UNREADABLE_GLANCE } from './notificationsCount';
import { glanceAtLedgers } from './notificationsGlance';
import { withinTheClock } from './withinTheClock';
import { measureMark, type OldMark } from './measureMarks';
import { readFile } from 'node:fs/promises';
import * as vscode from 'vscode';
import { DISCOVERY_KEY } from './chatDiscovery';
import { chatSettingsFrom, clearedByWriting } from './chatSettings';
import { userChatPresets } from './modelKeys';
import { phrasesFrom, type Phrase } from './phrases';
import { PhrasesFile, userLevelSetting } from './phrasesFile';
import { writeFileAtomically } from './atomicFile';
import { chatForgetKey, rememberedChat } from './chatSpendRows';
import { phraseCopier } from './phraseCopy';
import { chatModelPresetsFrom, vendorOfPreset, type ModelPreset } from './chatPresets';
import { savedModels } from './chatConfig';
import { anyHeld, paintEach, SurfaceSlot } from './surfaceSlot';
import { filledSidebarState, paintSidebarInStages, sidebarState, type SidebarReads } from './firstPaint';
import type { SettingsHost } from './settingsPanel';
import { heldSettingsTab, moveSettingsTo } from './settingsPlace';
import { moduleOfPlace } from './catalogPlaces';
import { EmbeddedPages, type EmbeddedDoor } from './embeddedPages';
import { loadShellModule, MODULE_PAGES, MODULE_SESSIONS, type SessionsModuleDoor } from './hostRuntime';
import { catalogHtml, catalogKey, type EmbeddedSource } from './catalogPage';
import { FIRST_SEEN_KEY } from './newTags';
import { gateViewFrom, type GateView } from './gateView';
import { forgetSide, pathFieldsModeOf, sideHereOf, sidesIn, type SideHere } from './sidesSeen';
import { appliedTextControl } from './textControlsHost';
import { currentTextTone } from './textToneHost';
import { currentUiScale } from './uiScaleHost';
import { pastedSnippetStatus } from './snippetInWorkspace';
import { LocalEngine, openAiBaseOf, probeEngine } from './localEngines';
import { discoverEngine } from './localEngineDiscovery';
import { ModelChoice, parseAgyModels, parseCodexModels } from './models';
import {
  isPanelCommand,
  PanelState,
  liveRegions,
  OPEN_BY_DEFAULT,
  panelHtml,
  staticKey,
  VSCODE_COMMAND_FOR,
  type ChatLedgers,
} from './panelView';
import { parseSession, SessionFile } from './rounds';
import { PriceOfModel, usageTabHtml } from './roundsLog';
import { parseUsage, priceOfLine, UsageEntry, Window } from './usage';
import { stat } from 'node:fs/promises';
import { ChatTurnRecord } from './chatUsage';
import { chatUsagePath, readChatUsage } from './chatUsageFile';
import {
  badEndpoint,
  endpointAnswer,
  endpointConflict,
} from './consultantWrite';
import { ChatDoorRecord } from './chatDoors';
import { chatDoorsPath, readChatDoors } from './chatDoorsFile';
import {
  CliStatus,
  latestCliVersion,
  unquoted,
  versionProbeCandidates,
  versionSourceFor,
} from './cliVersions';
import { rememberCliStatus } from './cliVersionMemory';
import { askVersion, capture } from './versionProbe';
import { ConsultantHealthPanel } from './consultantHealthPanel';
import { BackupPanel } from './backupPanel';
import type { BackupOffer } from './dataMove';
import { backupBlockShowing } from './backupProbe';
import { consultantTabShowing } from './consultantHealthWatcher';
import { ClaudeProbeCache } from './claudeProbeCache';
import { ConsultPromptFile } from './consultPromptFile';
import { QconsultHost, isQconsultCallerKey, type QconsultWriteHooks } from './qconsultHost';
import { isQconsultCommand } from './qconsultWrite';
import { RoundsLogCache } from './roundsLogCache';
import { finishedRounds, RoundCountsCache } from './roundCountsCache';
import { PLAN_PRICES_SETTING, type PlanPriceRefusal, planPricesFrom, savePlanPrice } from './planPrice';
import { roundsLoader } from './roundCountsRead';
import { refreshCountsAndReach, refreshCountsThenReach, StoreReach } from './storeReach';
import { PROBE_USAGE_FILE, probeUsagePath } from './probeUsageFile';
import { ranOnOf, roundsBlock } from './roundsBlock';
import { chatLedgerLines } from './roundMoney';
import { readOverlay, seedIfEmpty } from './sideSettings';
import { workspacePolicyOf } from './onExhaustedPanel';
import { bugzServerThisSide, readerFor, reportRefusal, saveSetting, userLayer, writesTheOverlay } from './sideConfig';
import { foldedWrite } from './catalogEdit';
import { asRecord } from './catalogLaunch';
import { ALSO_MEMORY_KEY, type AlsoMemory, memoryFrom, rememberedFrom } from './consultantAlsoMemory';
import { furtherConsultants } from './consultantFurther';
import { type PressPorts, pressConsultant, pressFor } from './consultantManyHost';
import { clientFilesFor, ClientReader } from './mcpClientsRead';
import { MOVE_RECORD } from './dataCommands';
import type { MoveRecord } from './dataMove';
import * as os from 'node:os';
import { inCatalogTurn, MIGRATION_TRIGGERS } from './catalogMigrationHost';
import { isReviewerRow } from './catalogRules';
import { hostExecutableSide, hostFamily, hostKind, type HostKind, hostPlatform, Platform } from './hostSide';
import { cliBoxFamily, cliPathRefusal, vendorFieldWrite } from './cliPathSave';
import type { DroppedValue } from './cliPathKeep';
import { otherSideDataDirectories } from './otherSideValues';
import { NO_REFUSALS, cliBoxKey, withRefusal, withoutRefusal, type TypedRefusals } from './typedRefusals';
import { currentFindings } from './findingsBoard';
import { executableOf, otherSideClis } from './pathFamily';
import { thisSide } from './installer';
import { knownServerVersion, latestServerVersion, latestTeamServerVersion, serverOnThisSide, serverPath } from './installer';
import { DbLog } from './roundsDb';
import { LogPeriod, sinceOf } from './logPeriod';
import { thisSideLabel } from './consultantSides';
import { keptFolders, sayResult, useOneFolder } from './oneFolderCommand';
import { roundStoresOf } from './roundStoresHost';
import type { OneFolderResult } from './roundStoresHtml';
import { NO_NOTES, ProviderNotes, ProvidersAnswer, type SettingProblem, withoutCovered } from './providers';
import { readProviders } from './providersProbe';
import { presetEndpoint, VAULT_KEY_MARK, VaultKeyItem, vaultKeyItems, vaultKeyRow } from './apiKeyVendors';
import { askedOrRefused, asksAnEndpoint, type EndpointListing, listingOf } from './endpointModels';
import { vaultKeyOf } from './vaultKey';
import { isApiSettingKey, resetTarget, withApiSetting, withoutApiSetting } from './apiSettings';
import { modelsForKey } from './apiModelsProbe';
import { NOT_INSTALLED, pressClearMarker } from './kimiMarker';
import { Found, FoundRound, keysFileIn, readBugs, readFileAt, readPairs, readRealMethod, RoundKey, serverRun, uploadRun, writeDecisions } from './roundsDbRead';
import { type GateGoPorts, type GateSession, gateSession, goToGateSession, numberCopy } from './gateSession';
import { localHereOf } from './localHere';
import { allRows, type GateAsker, type GateRow, gatesArgs, type GatesRead, gateKey, keepsLastList, type OtherGates, readGates } from './gatesList';
import { GateSides, isOther } from './gateSides';
import { type OpenTerminal, serversRoad, terminalPlace } from './gateRoadServers';
import { wslRoad } from './gateRoadWsl';
import { type GatePanelHost, gatePanelsOpen, openGatePanel, refreshGatePanels } from './gatePanel';
import { ManualDrafts } from './manualDraft';
import { manualPanelsOpen, type ManualRun, openManualPanel, refreshManualPanels } from './manualPanel';
import { textCopier } from './copyText';
import { type SavedRecord, SavedRecords } from './sessionRecords';
import type { LocalHere } from './sessionsLocal';
import { BinaryFeatures, FEATURES, FeaturesCache, hasFeature, settledFeatures } from './binaryFeatures';
import { collectWithPick } from './bugzCollect';
import { bugzInputsOf, type BugzInputs } from './bugzPick';
import { readTreeAt } from './reviewTreeRead';
import { openTreeFolder, RevisionDocuments, showCurrentFile, workspaceFolderPaths } from './revisionOpen';
import { currentFileIn, folderHolding } from './openAtRevision';
import { askCalls } from './callHierarchyAsk';
import { callHierarchyEditor } from './callHierarchyVsCode';
import { contributorCredentialsFor } from './bugsAdminKey';
import { mayStart, outcomeOf } from './bugsSend';
import { BugCorpus, EMPTY_CORPUS } from './roundsDb';
import { usersPanel } from './bugsKeysPanel';
import { askForContributorKey } from './bugzKeyFlows';
import { BugzReviewPanel } from './bugzReviewPanel';
import { BugChat } from './reviewChoose';
import { ServerStatus, sideKey, sideLabel } from './coaiInstall';
import { DeferredRender, renderFresh } from './freshRender';
import { paintDecision, WriteCount, type PaintDecision } from './writeCount';
import { countRoleWrites, flushRoleEdits, onRolesRedraw, queueRoleEdit, roleRows, rolesEmbedState, settleRoleEdits } from './rolesHost';
import { readRoleModels, ROLES_ARGS, type RoleModelsRead } from './roleModels';
import { countPhraseWrites, settlePhraseEdits } from './phrasesPanel';
import { roleEdit } from './rolesMessages';
import { roleSwitchFollows } from './rolesSwitch';
import { countChatPresetWrites, flushChatPresetEdits, onChatPresetsRedraw, pruneDeadModelRows, queueChatPresetEdit, settleChatPresetEdits } from './chatPresetsHost';
import { snapBackAfter, TypedWrites } from './typedWrite';
import { presetEdit } from './chatPresetsMessages';
import { ModelPrice, PriceTable, priceFor } from './modelPrices';
import { billedRoute, cardPrices, PRICE_BOOK } from './priceBook';
import {
  ConfigReader,
  roleRecordUpdate,
  SettingMessage,
  CoaiSettings,
  type OnExhausted,
  settingMessageFrom,
  type SettingWrite,
  settingsFrom,
  settingWrite,
} from './settingsShape';
import { afterTheWrite, saveOrSnapBack, writePlain } from './refusedWrite';
import { WriteQueue } from './writeQueue';
import { RenderTracker } from './renderTracker';
import { askOf, InFlight, settleAfterWrite, settleEverything, tracked } from './inFlight';
import { mirroredLines, NetworkingMode, networkingModeOf, previewOf, wslconfigWith } from './wslConfig';
import { windowsSideEngine, windowsWslconfigPath, writeWslconfig } from './wslNetwork';
import {
  normaliseId,
  pinnedDocument,
  presetsOffered,
  reviewerPickItems,
  Vendor,
  VENDOR_PRESETS,
  vendorsFrom,
} from './vendors';
import { Catalog, fetchClientConfig, fetchPeople, fetchUsage } from './teamServerApi';
import { Prepared, TeamUsageCache, USAGE_FRESH_MS, UsageTarget } from './teamUsageCache';
import { TeamTabHost } from './teamTabHost';
import { listPriceFrom } from './teamCost';
import { TeamPush, teamTabPush } from './teamServerTab';
import { vendorPalette } from './vendorColour';
import { webviewNonce } from './webviewNonce';
import { addRefusal, rowWriteRefusal } from './catalogWriteRules';
import { duplicated, removedRow, type RowsChange, savedInOrder, toggledUse } from './catalogCommands';
import { groupOf, grouped, NO_TEAM_SERVER } from './addModelGroups';
import { checkInputOf } from './modelCheckInput';

/**
 * The panel's window names, as the server's `/api/usage` spells them.
 *
 * <p>The server's windows are trailing and half-open rather than calendar ones, so `week` is the
 * last seven days. The names differ because the panel's own `day` predates the server entirely.</p>
 */
const WINDOW_ON_THE_WIRE: Readonly<Record<Window, string>> = {
  day: 'today',
  week: 'week',
  month: 'month',
  year: 'year',
};
import {
  AuthHost,
  SignedIn,
  TokenFact,
  catalogOf,
  intentScopeOf,
  plannedAction,
  readToken,
  reconcile,
  revokedKey,
  signIn,
  signOut,
  signedInKey,
  tokenFactKey,
} from './teamServerAuth';
import {
  TeamServer,
  canonicalTeamServerUrl,
  isUsableVendorId,
  newTeamServerId,
  remoteVendorRowId,
  teamServersFrom,
  rowBelongsTo,
} from './teamServers';
import { TeamServerState, slotSentence } from './teamServerView';
import { access } from 'node:fs/promises';
import { join, relative } from 'node:path';
import { asText } from './asText';
import { notify, notifyAndAsk, notifyOnce } from './notify';
import { chosenRoot, coaiDataDir, dataSideName, whereData, type DataLocation } from './dataDir';
import { alsoWatchDataDirectories } from './alsoWatch';
import { usableDirs, watchedDirs, type WatchedDir } from './escalationDirs';
import { consultationsHtml } from './roundsLog';
import { CLOSE_CHOICES, refusalIn, SERVER_TOO_OLD } from './consultations';
import { closeTarget } from './consultKind';
import { consultStatsHtml } from './consultStatsHtml';
import { ConsultTab } from './consultTab';
import { isOwnToken } from './roundStores';
import { CALLER_KINDS, ConsultSettings, ResolvedConsultant } from './consultSettings';
import {
  executableFor,
  VendorInstall,
  vendorInstall,
  updateFor,
  vendorTerminal,
} from './vendorTerminal';
import { askPerson } from './personWait';

/**
 * The panel: what is happening now in the sidebar, and what is configured once in the Settings tab —
 * two surfaces painted from one state, through one dispatcher and one write queue (`surfaceSlot.ts`).
 *
 * <p>The markup is next door in `panelView.ts`, pure and tested. This half is the wiring — reading
 * VS Code configuration, writing it back, and re-rendering when anything changes. The server's own
 * actions (install, copy the config block, copy the snippet) live in the view's ⋯ menu, where
 * VS Code puts commands, rather than as buttons competing with the settings.</p>
 *
 * <p><b>Settings are written to VS Code configuration</b>, not to a file of our own: a person who
 * prefers the Settings UI gets the same values, and this panel is a face on them rather than a
 * second source of truth.</p>
 */

/**
 * How long a FAILED silent sign-in is left alone before it is tried again.
 *
 * <p>Ten minutes against the sixty seconds of the refresh above, because the two are answering
 * different questions. An identity provider that will not answer here — no cached Microsoft session
 * in this WSL distro, a network that is down — would otherwise be asked once a minute for as long as
 * the window is open. Pressing <i>Sign in</i> is always immediate; this only paces the attempts
 * nobody asked for. Raised on the plan round.</p>
 */
const MINT_BACKOFF_MS = 10 * 60 * 1000;

/**
 * How long a written setting's busy mark waits for the configuration listener's render before starting one of its own.
 *
 * <p>The listener's render arrives a turn or two after the write; without the wait, each write cost two full renders
 * (final E3 round, gemini). Long enough for that, short enough that a write which changed nothing — no event, so no
 * listener render — still settles well inside the half second before its mark would show.</p>
 */
const SETTLE_GRACE_MS = 250;

/** What the panel answers before `extension.ts` has handed it the window's feature cache: no claim about the binary. */
const NO_CACHE_YET: BinaryFeatures = { features: [], why: 'the window has not handed the panel its feature cache', settled: false };

/** Is this caller's consultant a DEFINITION on that runtime? An unplaceable entry is on none. */
function onRuntime(one: ResolvedConsultant | undefined, runtime: string): boolean {
  return one !== undefined && one.kind === 'definition' && one.runtime === runtime;
}


/** What a panel page posts. Loose on purpose: every field is checked where it is read. */
interface PanelMessage {
  readonly type: string;
  readonly key?: string;
  readonly value?: unknown;
  readonly vendor?: string;
  readonly command?: string;
  readonly id?: string;
  readonly open?: boolean;
  readonly role?: string;
  readonly caller?: string;
  readonly round?: number;
  readonly editing?: boolean;
  readonly start?: number;
  readonly end?: number;
  /** A `focus` or `typing` message's selection direction and a text area's scroll (`surfaceSlot.ts`). */
  readonly direction?: string;
  readonly scroll?: number;
  /** A `repaintAnswer`: the number of the question it answers, and whether a key is being pressed on the page (`repaintQuestion.ts`). */
  readonly n?: number;
  readonly busy?: boolean;
  /** A `roles` message's edit — the Review roles tab's own message, read by `roleEdit` (the "one model catalog" plan E4.3).*/
  readonly edit?: unknown;
  /** The page's own number for a setting, prompt or command, which the host settles it under (`inFlight.ts`). */
  readonly seq?: number;
  /** The document that numbered it — echoed in `settled`, so a predecessor's number cannot clear this one's mark. */
  readonly doc?: string;
  /** An `embedded` message's page (the id of a tab's page) and what that page posted, which the pages module checks (`embeddedPages.ts`). */
  readonly page?: unknown;
  readonly message?: unknown;
}

/** This side, as every table names it. */
const HERE = thisSideLabel(vscode.env.remoteName, process.env['WSL_DISTRO_NAME'] ?? '', hostPlatform());

/** Whether the answers to manual tests stand beside them, as the person left it. */
const MANUAL_WIDE = 'coai.manualTestsWide';

const anyGatePanel = (): boolean => gatePanelsOpen() || manualPanelsOpen();

/** One call of the manual tests to this window's own `coai-mcp`. */
const manualHere = (executable: string, args: readonly string[], ms: number, input?: string): Promise<ManualRun> => (executable.length === 0
  ? Promise.resolve({ code: -1, output: '', why: 'No coai-mcp is installed on this side.' })
  : serverRun(executable, undefined, input)([...args], ms).catch(() => ({ code: -1, output: '' })));

const openTerminals = (): readonly OpenTerminal[] => vscode.window.terminals.map((one) => ({ name: one.name, ended: one.exitStatus !== undefined, creationOptions: one.creationOptions }));

/** How the person likes a gate page, as the settings of this window say it now. */
const gateViewKept = (): GateView => gateViewFrom((setting) => vscode.workspace.getConfiguration('coai').get(setting));

export class PanelProvider implements vscode.WebviewViewProvider, SettingsHost {
  public static readonly viewType = 'coai.panel';

  /**
   * The sidebar, as one of the webviews this panel paints (`surfaceSlot.ts`).
   *
   * <p>It used to be a bare `vscode.WebviewView?` assigned in `resolveWebviewView` and never
   * cleared, while both sibling panels (`helpPanel`, `roundsLogPanel`) subscribed to
   * `onDidDispose` and nulled theirs. VS Code disposes a view when it is HIDDEN, so on
   * 2026-09-08 a person who opened the rounds log to answer a question the gate had asked them
   * got `Webview is disposed` — the escalation watcher had gone on painting into it every five
   * seconds. Its painted key and its edit hold live in the slot too, beside the view they belong to
   * (F2 and F3).</p>
   */
  private readonly sidebar = new SurfaceSlot<vscode.WebviewView>(Date.now, { onCleared: () => { void this.render(); } });

  /**
   * The Settings editor tab (`settingsPanel.ts`): the sections configured once, drawn by the same
   * builders from the same state, and written through the same queue.
   */
  private readonly settingsTab = new SurfaceSlot<vscode.WebviewPanel>(Date.now, { onCleared: () => { void this.render(); } });

  /** Every webview this panel paints. A render builds one state and paints each of them. */
  private readonly slots: readonly SurfaceSlot[] = [this.sidebar, this.settingsTab];

  /**
   * What this machine knows about the Claude CLI's models, and how it finds out again.
   *
   * <p>Seven fields and five methods LEFT this class on 2026-09-18, the first extraction of the
   * split the "panel provider is too big" plan plans. Nothing outside the cluster touched
   * its state, and its only reach into this class was the data directory, the repaint and "has the
   * view gone" — which are the three it is handed below.</p>
   */
  private readonly claudeProbes: ClaudeProbeCache;

  /** The Consultant tab's health blocks — probe, watcher, Check and Copy — composed in `consultantHealthPanel.ts`. */
  private readonly consultantHealth: ConsultantHealthPanel;

  /** The Backup block of Setup › MCP server — probe, last answer and the presses — composed in `backupPanel.ts`.*/
  private readonly backup: BackupPanel;

  private readonly consultPrompt: ConsultPromptFile;
  /** The Question consultant tab's host half — its buttons, its writes, its prompt files (S4).*/
  /**
   * The per-side CLI-path keeper (`cliPathKeepHost.ts`), handed in by `extension.ts` the same way: what each Models card
   * offers back with **Restore**, and the restore a press runs — the keeper's own, which re-reads the row at the click
   * (the "paths per side" plan E4.1). Absent draws no Restore.
   */
  public cliPathKeep: { dropped(): readonly DroppedValue[]; restore(offer: DroppedValue): Promise<void> } | undefined;
  /** Text typed into an other side's box and refused, by box — drawn beside the box on the next paint (E4.1, E4.2). */
  private typedRefusals: TypedRefusals = NO_REFUSALS;
  /** The last plan price refused at its card on Setup › Team servers (story 6.2) — drawn beside the box, never saved. */
  private planPriceRefusal: PlanPriceRefusal | undefined;
  private readonly qconsult: QconsultHost;

  /** `coai.qconsultRoots` changed: the next paint asks the disk again about the roots spelled for the other OS. */
  forgetQconsultRootAnswers(): void {
    this.qconsult.forgetRootAnswers();
  }

  /**
   * The phrase file the Claude mod's band reads (`phrasesFile.ts`): written when `coai.phrases` or the data directory changes, and once after the sidebar's
   * `menuReady`, never during activation. Built with no write; the ports are read at the moment of a write.
   */
  private readonly phrasesFile = new PhrasesFile({
    // The USER-level value only: the file is the person's, read by every Claude session, so a value in a repository's `.vscode/settings.json` must never reach it (E3S-2).
    phrases: () => phrasesFrom(userLevelSetting(vscode.workspace.getConfiguration('coai').inspect('phrases'))),
    dataDir: () => coaiDataDir(),
    write: writeFileAtomically,
    log: (message, error) => { console.error(message, error); },
  });

  /** `coai.phrases` changed: the phrase file follows. Never rejects. */
  phrasesChanged(): Promise<void> {
    return this.phrasesFile.changed();
  }
  private readonly roundsLog_: RoundsLogCache;

  /**
   * `--round-counts` and the ledger's last seven days, read at most once a minute and sooner when something ended (story
   * 2.2 of the "every round is counted" plan) — what the Models cards' line and the Rounds block draw from.
   */
  private readonly roundCounts: RoundCountsCache;

  /**
   * Whether the other installations' stores are there (E6.S4) — a CACHED answer the render reads, refreshed off the loop by the
   * panel's own `reachable` probe and raced against a deadline, so a share that is down never blocks a draw.
   */
  private readonly storeReach = new StoreReach(reachable);

  private codexModels: ModelChoice[] = [];
  /**
   * What `agy models` last listed, and when it was asked.
   *
   * <p>Asked rather than remembered, because the remembered list went a model generation stale in
   * silence — the operator found Gemini 3.8 Flash missing from the dropdown while the CLI had been
   * listing it. Asked at most once an hour, because it is a process and a network call, and a
   * subscription does not gain models between two repaints.</p>
   */
  private agyModels: ModelChoice[] = [];
  private agyCheckedAt = 0;
  /** Engines probed for CONSULTANT endpoints, keyed by the endpoint the row stores. */
  private consultEngines: Record<string, LocalEngine> = {};
  private consultEngineAt: Record<string, number> = {};
  /** One nonce per panel instance: the CSP admits our one script, and a repaint reuses it. */
  private readonly nonce = webviewNonce();
  /** Which sections the person has open — kept HERE because the panel repaints on every
      change, and a section that snapped shut mid-edit would be worse than none. */
  private openSections: string[] = [...OPEN_BY_DEFAULT];
  /** Which window the spending chart shows. A view preference, so it lives here, not in config. */
  private usageWindow: Window = 'day';

  /**
   * What each Team server says has been spent on it — `vscode`-free, in `teamUsageCache.ts`, so the rules about when it
   * is asked and what an answer may overwrite are tests rather than hopes (1.1).
   */
  private readonly teamUsage = new TeamUsageCache({
    now: () => Date.now(),
    fetchUsage: (url, token, window, scope) => fetchUsage(url, token, window, scope),
    fetchPeople: (url, token) => fetchPeople(url, token),
    // EVERY surface showing the figures is told, not only the sidebar: a refresh used to end with `this.render()`,
    // which repaints the sidebar alone and returns early when none is held, so the page never heard (1.1).
    changed: () => {
      void this.render();
      this.onTeamUsageChanged();
    },
  });

  /**
   * Told when a background reach probe changed what the Rounds block names (a store found, lost, or not answering). The Review
   * rounds page wires its repaint here; that repaint is a no-op once the page is closed, so a late probe cannot paint a disposed webview.
   */
  onStoreReachChanged: () => void = () => undefined;

  /** Told when a Team-server answer lands. The Review rounds page wires its repaint here. */
  onTeamUsageChanged: () => void = () => undefined;

  /**
   * The Review rounds page as the usage cache sees it — open, in front, showing the Team server tab — and its clock
   * (teamTabHost.ts): what the host asks the servers for, whoever triggers the refresh.
   */
  private readonly teamPage = new TeamTabHost({ refresh: () => this.refreshTeamUsage() });

  /**
   * What each server's last catalog refresh learned, and when — so a refresh that only wants a usage figure does not
   * renew, re-read the token and re-ask the catalog more than once a minute — and the refresh in flight per server, so
   * two surfaces asking at once share one.
   */
  private prepared: Readonly<Record<string, { readonly at: number; readonly value: Prepared }>> = {};
  private readonly catalogFlight = new Map<string, Promise<Prepared>>();

  /** What each server is in the middle of, so the row can say so and its buttons can stop. */
  private busy: Readonly<Record<string, string>> = {};

  /**
   * The last silent sign-in that failed, per server: when, and what it said.
   *
   * <p>In memory rather than in `globalState`, deliberately — reloading the window is a person
   * saying "try again", and a backoff that survived that would be a backoff they cannot clear.</p>
   */
  private mintFailure: Readonly<Record<string, { readonly at: number; readonly message: string }>> = {};

  /** The last catalog each server managed to answer with, and what has gone wrong since. */
  private catalogs: Record<string, {
    catalog?: Catalog | undefined;
    problem: string;
    stale: boolean;
    contract?: number | undefined;
  }> = {};
  /** The newest published server version, and when GitHub last answered. */
  private latestServer = '';
  /** The newest published Team-server version, shown to admins only. Read-only: it is deployed. */
  private latestTeamServer = '';
  private latestCheckedAt = 0;
  /**
   * What this window runs on — Windows, WSL2, WSL1, a native Linux host or a Mac — asked of the kernel ONCE, when the panel is
   * made, and never rejecting (`hostKind`). The Models cards read it through the state (a Vibe card on a native Linux host
   * says it is refused, never "update coai-mcp"), and ⤓ / ⟳ read it for their note.
   */
  private readonly hostKindHere: Promise<HostKind> = hostKind();
  /** Each vendor's installed and published CLI version, and when they were last read. */
  private cliStatus: Record<string, CliStatus> = {};
  private cliCheckedAt = 0;
  /**
   * The local engine as last probed, for WHICH endpoint, and when.
   *
   * <p>The endpoint is part of the key, not a detail. Without it a probe still in flight for
   * endpoint A can land after the person has typed endpoint B and populate B's row with A's models
   * — raised by this product's own gate on the plan for this feature.</p>
   *
   * <p><b>And so is the vendor id.</b> These were three scalars, one engine for the whole panel,
   * looked up with `vendors.find(v => v.runtime === 'local')` — so a second local reviewer showed
   * the first one's models. Found by Claude Sonnet 5, 2026-09-02.</p>
   */
  private localEngines: Record<string, LocalEngine> = {};
  /**
   * What an endpoint row's ≡ last brought back, per row id — kept in memory only, and used by the card
   * only while the row still has the base URL and key it was asked with (`listingFor`). At most one
   * entry per reviewer row; a reload forgets them all.
   */
  private endpointListings: Record<string, EndpointListing> = {};
  /**
   * Rows whose ≡ ask is in flight. ONE ask per row at a time: a second press is ignored rather than started
   * beside the first, so there is never an older answer that could land after a newer one. (A sequence
   * number did that job too, and the code round showed it could never fire behind this guard.)
   */
  private readonly askingEndpoints = new Set<string>();
  private localProbedEndpoints: Record<string, string> = {};
  private localCheckedAt: Record<string, number> = {};
  /** The discovery payload last written, so an unchanged one is not written again. */
  private discoveryWritten = '';
  /** Whether the failure below has already been said. Once a session, never once a render. */
  private discoveryWarned = false;
  /**
   * Every write, in the order the page asked for it.
   *
   * <p>`onDidReceiveMessage` used to fire `void this.write(...)` per message, so two writes raced
   * and a render could read a configuration a write had not finished applying. They queue now, and
   * `render` awaits the queue.</p>
   */
  /** The writes queued on every queue THIS provider's render waits for: its own, the roles', the chat presets' and the phrases'. */
  private readonly writeCount = new WriteCount();
  private readonly writes = new WriteQueue(this.writeCount);
  /** What stops those queues telling this provider's count, when it is disposed. */
  private readonly unbindCounts: readonly (() => void)[];

  /**
   * The renders, numbered, so a write knows when one has carried it (`renderTracker.ts`). They still run side by side.
   * A write's settle waits up to {@link SETTLE_GRACE_MS} for the configuration listener's render before starting one.
   */
  private readonly renders = new RenderTracker((number) => this.renderNow(number), SETTLE_GRACE_MS);

  /** What the pages posted and the host has not finished — what their busy marks are drawn from (`inFlight.ts`). */
  private readonly inFlight = new InFlight<SurfaceSlot>(() => Date.now());

  constructor(
    private readonly context: vscode.ExtensionContext,
    private readonly dataDir: vscode.Uri,
    /**
     * A bug from the review page, into a chat — the row's *CoAI: choose* (issue #487). The chat
     * registry is the extension's, not this panel's, so it is handed in; optional, and a build
     * without it simply does nothing on a press.
     */
    private readonly chooseInChat?: (chat: BugChat) => Promise<void>,
    /**
     * Told when the shared price book fetched new tables — the extension rewrites the settings file
     * then, because an `api` row's price crosses to the server in it (S3.7). Optional like the two above.
     */
    private readonly pricesRefreshed?: () => void,
  ) {
    // BUILT HERE rather than beside its declaration: a field initialiser runs before the constructor
    // parameters are assigned, so `this.dataDir` is undefined at that point and `tsc` says so
    // (TS2729). `dataDir` is a readonly parameter and never changes, so the snapshot is the value.
    this.unbindCounts = [countRoleWrites, countChatPresetWrites, countPhraseWrites].map((bind) => bind(this.writeCount));
    this.consultPrompt = new ConsultPromptFile(dataDir);
    this.qconsult = new QconsultHost(dataDir);
    this.roundsLog_ = new RoundsLogCache(context);
    this.roundCounts = this.roundCountsOf(dataDir);
    this.claudeProbes = new ClaudeProbeCache({
      dataDir,
      render: () => this.render(),
      watched: () => anyHeld(this.slots),
    });
    this.consultantHealth = this.healthPanel(dataDir);
    this.backup = new BackupPanel({
      context: this.context,
      storage: this.context.globalStorageUri,
      render: () => { void this.render(); },
      currentFolder: () => settingsFrom(this.read(vscode.workspace.getConfiguration('coai'))).backupDirectory,
    });
  }

  /**
   * The round counts' cache: this side's `coai-mcp --round-counts`, and `usage.jsonl` read from its end (story 2.2) —
   * with the extension's probe ledger beside it, so a billed model probe is spending the Rounds block shows (3.3).
   */
  private roundCountsOf(dataDir: vscode.Uri): RoundCountsCache {
    return new RoundCountsCache(roundsLoader(
      () => serverPath(this.context.globalStorageUri)?.fsPath ?? '', join(dataDir.fsPath, 'usage.jsonl'), undefined,
      [probeUsagePath(dataDir.fsPath)],
      // The other installations this window was told about (E6): their snapshots go to the merged call and their ledger tails
      // are read beside this side's — an append-only file, never their coai.db.
      () => otherDirectories(dataDir.fsPath)));
  }

  /** The consultant and model checks' host: the caller kinds' checks, and each catalog row's (the "one model catalog" plan E3.3).*/
  private healthPanel(dataDir: vscode.Uri): ConsultantHealthPanel {
    return new ConsultantHealthPanel({
      dataDir, storage: this.context.globalStorageUri, render: () => { void this.render(); },
      modelRows: () => this.vendorsHere(),
      // The further consultants the stored setting names now: their check files are watched and a press of their Check is placed against them (E2.S4).
      furtherConsultants: () => furtherConsultants(asRecord(this.read(vscode.workspace.getConfiguration('coai'))('consultants'))),
      // The row exactly as coai-mcp reads it — through the settings file's own wire, switched on for the check.
      rowInput: (row) => checkInputOf(row, knownServerVersion(this.context.globalStorageUri, this.context.globalState), this.features?.known() ?? []),
    });
  }

  /**
   * The sections a person opened and closed on the shell's own menu before this code had loaded (v2 E4, `shell/modules/sidebar.ts`): the page this
   * code paints next draws them as they left them. A section they did not touch keeps what this panel already remembered.
   */
  seedOpenSections(opened: readonly string[], closed: readonly string[]): void {
    this.openSections = [...new Set([...this.openSections, ...opened])].filter((id) => !closed.includes(id));
  }

  /**
   * @param view a view the shell's sidebar module may ALREADY have resolved (v2 E4): it holds the shell's own menu, with options set and its own
   *        message listener removed. Nothing here assumes an empty document — the slot forgets what was painted, so the first render writes the page
   *        again, with live data, over the menu.
   */
  resolveWebviewView(view: vscode.WebviewView): void {
    measureMark('sidebarResolve');
    // A new document: nothing in it is painted or focused yet, whatever the last one left behind. The
    // slot lets go of a view only when it is still the one held: VS Code re-creates a hidden view when
    // it is shown again, so a late callback from a replaced view must not blank the live one.
    this.sidebar.attach(view);
    // A new document has nothing in it: the render that finds it paints it first from what is known (`paintSidebarFirst`).
    view.onDidDispose(() => { this.sidebar.detach(view); });
    // Shown again: a paint a hidden document somebody typed in was refused is wanted now, and comes through the normal question.
    view.onDidChangeVisibility(() => { if (view.visible) { void this.render(); void this.otherGates.look(); } });
    // The gate lists: read now and every five seconds while the sidebar is on screen (issue #1174). The other sides wait for the first tick, so that no window start pays for `wsl.exe` (issue #1217).
    this.readGates();
    if (this.otherGates.state() !== 'reading') {
      void this.otherGates.look(); // a view that VS Code made again: it was read before, so this is no start
    }
    // Also while a gate panel is open with the sidebar hidden: a panel whose file the models are picking gains its buttons.
    this.gatesView = view;
    this.gatesTimer ??= setInterval(() => { this.gatesTick(); }, PanelProvider.GATES_EVERY_MS);
    view.onDidDispose(() => { this.gatesView = this.gatesView === view ? undefined : this.gatesView; });
    view.webview.options = { enableScripts: true };
    view.webview.onDidReceiveMessage((m: PanelMessage) => { this.receive(this.sidebar, m); });

    // The configuration listener used to be registered HERE, and that was the defect: VS Code
     // resolves a webview view lazily, so in a window where nobody opened this panel there was
     // nothing watching the settings and nothing mirroring them to the server. It now lives in
     // `activate`, which runs whether or not anyone looks at a webview. Registering it here also
     // added a second listener every time the view was disposed and resolved again.
    void this.render();
  }

  /**
   * What a MODEL costs per million tokens, for the log page's Cost column.
   *
   * <p>By model id rather than by vendor: a round is priced from the usage ledger, and every line
   * there names the model that actually answered — so a finished round keeps the cost it had when
   * it ran, however the vendor is configured today. The same two public price lists the spending
   * section reads; nothing new is fetched.</p>
   */
  async modelPrice(): Promise<PriceOfModel> {
    await this.refreshPriceTables();
    const [open, lite] = [PRICE_BOOK.openRouter, PRICE_BOOK.liteLlm];
    // What the OPERATOR typed, per vendor, wins over any list — through the same priceOf the
    // spending tab uses rather than a second copy of the rule. It is the only thing that can price
    // a local engine at all: no public list has ever heard of one, so its rounds read as a floor
    // until somebody says what it costs them.
    const vendors = this.vendorsHere();
    // Looked up once per DISTINCT model and remembered, rather than re-derived inside the loop that
    // prices a hundred rounds — the gate's performance finding, and it costs nothing to honour.
    // The whole price list is searched, not only the models the vendors are set to now, because a
    // finished round is priced by the model that answered it.
    const seen = new Map<string, { inPerMillion: number; outPerMillion: number } | undefined>();

    return (model, provider) => {
      const key = provider + '|' + model;
      if (!seen.has(key)) {
        // The row's typed rate, or the list price of the model that ANSWERED when the row is gone.
        // The rule and the reason are in `priceOfLine`; it is pure and tested there rather than
        // written out here, where nothing could reach it. (codex, the second code round.)
        const rate = priceOfLine(provider, model, vendors, (id) => published(id, open, lite));
        seen.set(key, rate === undefined ? undefined : { inPerMillion: rate.in, outPerMillion: rate.out });
      }

      return seen.get(key);
    };

    function published(id: string, openRouter: PriceTable, liteLlm: PriceTable) {
      const price = priceFor(id, openRouter, liteLlm);

      return price === undefined ? undefined : { inPerMillion: price.inPerMillion, outPerMillion: price.outPerMillion };
    }
  }

  /**
   * The rounds database, as the installed server reads it.
   *
   * <p>Through the server rather than through SQLite of our own: it owns the schema, it already has
   * the file, and the alternative was a WebAssembly build in the VSIX. A server too old for the flag
   * answers nothing, which is the same to the page as a machine that has run no rounds — it goes on
   * showing everything it builds from the session files.</p>
   */
  // THE ROUNDS LOG reads and remembers itself, in `roundsLogCache.ts`. These four stay as
  // delegations rather than moving out of the class's surface because `extension.ts` calls them by
  // name; what left is the caching, the process spawning and the reasons for both.
  forgetRoundsLog(): void {
    this.roundsLog_.forgetRoundsLog();
  }

  /** A consultation or a question ended: the round counts and their ledger are read again on the next refresh. */
  forgetRoundCounts(): void {
    this.roundCounts.forget();
  }

  /** Read the round counts if due — never per render, see `roundCountsCache.ts` — and repaint when a read landed. */
  private async refreshRoundCounts(): Promise<void> {
    // The reach probe runs beside the counts, off the render: a dead share costs one bounded check and a repaint, never a stall.
    if (await refreshCountsAndReach(this.roundCounts, this.storeReach, otherDirectories(this.dataDir.fsPath))) {
      void this.render();
    }
  }

  /**
   * The Rounds block for the Spending tab (story 2.3): the cached counts, the ledger's seven days, the chat ledger, every
   * model they name priced by `priceOfLine`, and the store — this side's, plus any other installation's store this window
   * was told about, named from the CACHED reach (`storeReach.ts`): a probe of the store file's existence run off the loop,
   * never while drawing, so a share that is down reads *not answering* and cannot stall the host.
   */
  private async roundsBlockHtml(vendors: readonly Vendor[]): Promise<string> {
    const snapshot = this.roundCounts.current();
    const chat = chatLedgerLines(await this.chatLines(), vendorOfPreset(chatModelsAndPresets()));
    const prices = await this.modelPrices(vendors, [...(snapshot?.ledger ?? []), ...chat].map((line) => line.model));
    const reach = this.storeReach.current(otherDirectories(this.dataDir.fsPath));

    return roundsBlock({
      snapshot,
      chat,
      rateOf: (provider, model) => priceOfLine(provider, model, vendors, (id) => prices[id]),
      // A line from another store is never priced at this side's typed override: the list rate, with no vendor row (E6.S2).
      listRateOf: (provider, model) => priceOfLine(provider, model, [], (id) => prices[id]),
      ranOn: ranOnOf(vendors),
      store: {
        side: sideLabel(vscode.env.remoteName, process.env['WSL_DISTRO_NAME']),
        directory: this.dataDir.fsPath,
        others: reach.filter((one) => one.reach === 'here').map((one) => one.directory),
        notAnswering: reach.filter((one) => one.reach === 'not-answering').map((one) => one.directory),
      },
    });
  }

  async roundsLog(): Promise<DbLog> {
    return this.roundsLog_.roundsLog();
  }

  /** The period *What it keeps missing* is counted over. */
  spotsPeriod(): LogPeriod {
    return this.roundsLog_.spotsPeriod();
  }

  setSpotsPeriod(period: LogPeriod): void {
    this.roundsLog_.setSpotsPeriod(period);
  }

  async roundFindings(sessionId: string, stage: string, number: number): Promise<Found> {
    return this.roundsLog_.roundFindings(sessionId, stage, number);
  }

  async roundFindingsMany(keys: readonly RoundKey[], stop?: () => boolean): Promise<readonly FoundRound[]> {
    return this.roundsLog_.roundFindingsMany(keys, stop);
  }

  /**
   * The ledger, whole, for pricing rounds.
   *
   * <p>Not the `remembered` subset the spending tab shows: forgetting a vendor's spending is a
   * decision about the SPENDING VIEW, and it must not silently empty the Cost column of rounds that
   * really did cost money.</p>
   */
  async usageLines(): Promise<readonly UsageEntry[]> {
    return this.readUsage();
  }

  /**
   * The chat ledger — what conversations cost, as opposed to review rounds.
   *
   * <p>A second file and a second read, because the two ledgers have two different writers: the
   * server appends to `usage.jsonl` while it runs a round, and the extension appends to
   * `chat-usage.jsonl` when a turn ends. They are merged into one table on the page rather than into
   * one file on disk, so neither half has to know the other's format or ship on the other's day.</p>
   *
   * <p>Whole, like {@link usageLines} and for the same reason: forgetting a vendor's spending is a
   * decision about the spending VIEW, not a reason to empty a row that really did cost money.</p>
   */
  /**
   * The parsed ledger, and what the file looked like when it was parsed.
   *
   * <p>An empty stamp is "not known", which never matches and therefore never serves a stale answer.
   * The records are held rather than the text: parsing is the expensive half.</p>
   */
  private chatLedger: { stamp: string; records: readonly ChatTurnRecord[] } = { stamp: '', records: [] };

  /** The same, for the ledger of INVOCATIONS - how often the chat was reached for. */
  private doorLedger: { stamp: string; records: readonly ChatDoorRecord[] } = { stamp: '', records: [] };

  /**
   * Every door ever opened, on the same stamped cache as the turns.
   *
   * <p>Its own file, and the reason is measured against the other one's parser: `parseChatUsageLine`
   * requires a non-empty `utc` and nothing else, so a door line living in `chat-usage.jsonl` reads as
   * a turn that cost nothing to every caller that already reads it - a phantom conversation row in
   * the table on this very page. (codex and gemini, the plan round, independently.)</p>
   */
  async doorLines(): Promise<readonly ChatDoorRecord[]> {
    const stamp = await this.ledgerStamp(chatDoorsPath(this.dataDir.fsPath));
    if (stamp !== '' && stamp === this.doorLedger.stamp) {
      return this.doorLedger.records;
    }
    const records = await readChatDoors(this.dataDir.fsPath);
    this.doorLedger = { stamp, records };

    return records;
  }

  async chatLines(): Promise<readonly ChatTurnRecord[]> {
    const path = chatUsagePath(this.dataDir.fsPath);
    // The log page ticks every five seconds while it is open, and it used to re-read and re-parse the
    // WHOLE ledger on each one — thousands of allocations on the extension host's main thread for a
    // file that had not changed. `stat` is one syscall; a parse of a year's records is not. The size
    // AND the mtime together, because an append-only file always grows but a file replaced by hand
    // may not. (gemini and codex, the code round, independently.)
    const stamp = await this.ledgerStamp(path);
    if (stamp !== '' && stamp === this.chatLedger.stamp) {
      return this.chatLedger.records;
    }
    const records = await readChatUsage(this.dataDir.fsPath);
    this.chatLedger = { stamp, records };

    return records;
  }

  /** The file's identity as a string, or empty when it cannot be stat-ed — which never caches. */
  private async ledgerStamp(path: string): Promise<string> {
    try {
      const found = await stat(path);

      return `${found.size}:${found.mtimeMs}`;
    } catch {
      return '';
    }
  }

  /** The Team server tab's window chip: `<serverId>|<window>`. */
  setTeamWindow(id: string): void {
    this.teamPage.chooseWindow(id);
  }

  /** The Team server tab's server picker. */
  setTeamServer(id: string): void {
    this.teamPage.chooseServer(id);
  }

  /** Whether the Team server tab is the one showing — company figures are asked only meanwhile. */
  setTeamTabShown(shown: boolean): void {
    this.teamPage.tabShown(shown);
  }

  /** The Review rounds page opened: its clock starts. Returns what the page's closing calls. */
  teamPageOpened(): () => void {
    return this.teamPage.opened();
  }

  /** The Review rounds page came to the front, or went behind another editor tab. */
  teamPageVisible(visible: boolean): void {
    this.teamPage.visible(visible);
  }

  /** What the Team server tab is told: the admin flag, the toolbar's state and the figures held (teamServerTab.ts). */
  teamTabPush(): TeamPush {
    return teamTabPush({
      states: this.teamServerStates(vscode.workspace.getConfiguration('coai')),
      selection: this.teamPage.selection,
      cell: (serverId, window) => this.teamUsage.cell(serverId, 'company', window),
      asking: (serverId, window) => this.teamUsage.isAsking(serverId, 'company', window),
      palette: vendorPalette(this.vendorIds()),
      // Who is signed in (`GET /api/people`, 3.1), asked by the same cache while the tab is in front.
      people: (serverId) => this.teamUsage.cell(serverId, 'people', ''),
      peopleAsking: (serverId) => this.teamUsage.isAsking(serverId, 'people', ''),
      // Each model at ITS public list price (3.2, D4) — the window's price book; never this person's typed row rates.
      price: listPriceFrom(PRICE_BOOK),
      now: Date.now(),
      // The plan prices typed on Setup › Team servers — the share beside a figure.
      planPrices: planPricesFrom(vscode.workspace.getConfiguration('coai').get(PLAN_PRICES_SETTING)),
    });
  }

  /** The spending window the page shows. Today by default — since midnight, by the operator's ruling. */
  setUsageWindow(window: string): void {
    if ((['day', 'week', 'month', 'year'] as readonly string[]).includes(window)) {
      this.usageWindow = window as Window;
    }
  }

  /**
   * The consultations tab of the rounds log page, priced.
   *
   * <p>Beside {@link usageTab} and for the same reason: the rates live HERE — a person's typed
   * per-vendor price and the published lists this panel fetches — so the page asks for the rendered
   * tab rather than being handed a table and a bag of inputs. The first version of this change let
   * the page build the table itself with no rates at all, and the column went on showing the dash
   * the change exists to remove while every unit test passed. (issue #309.)</p>
   */
  async consultationsTab(log: DbLog, token: string): Promise<string> {
    const vendors = this.vendorsHere();
    const counted = await this.consults.shown(log, token, this.spotsPeriod());
    if (counted !== undefined) {
      const rates = await this.modelPrices(vendors, this.consults.drawnCalls().flatMap((call) => call.consultants.map((one) => one.model)));

      return consultStatsHtml(counted, { vendors, listed: (model) => rates[model] });
    }
    // Each consultation is priced at the model that answered it (`priceOfLine`), so those models are looked up too.
    const prices = await this.modelPrices(vendors, log.consultations.map((one) => one.model));

    return consultationsHtml(log, vendors, (model: string) => prices[model]);
  }

  /**
   * The spending tab of the rounds log page: the ledger, the forget marks, the prices and the window
   * — everything the sidebar section used to show, rendered by the same function, for the page.
   */
  async usageTab(): Promise<string> {
    const vendors = this.vendorsHere();
    const usage = this.remembered(await this.readUsage());
    // The page's own tick: a read when due (at most once a minute, sooner after an ending), never per tick. The reach of the other
    // stores is refreshed beside the counts — `refreshRoundCounts` runs only while Settings is open, and this page must not draw an
    // empty cache — but NOT awaited: a store on a dead share would hold the page back for the probe's 2 s deadline. The page draws
    // from the cache as it stands and `onStoreReachChanged` repaints it when the probe changes that cache.
    await refreshCountsThenReach(this.roundCounts, this.storeReach, otherDirectories(this.dataDir.fsPath), () => { this.onStoreReachChanged(); });
    const rounds = await this.roundsBlockHtml(vendors);

    return usageTabHtml(
      usage,
      this.usageWindow,
      vendors,
      // Every model the LEDGER names, not only the ones the rows are set to now: a line is priced at the model that
      // answered it, and a row that changed model has history at
      // the old one, which a map of today's models would leave unpriced.
      await this.modelPrices(vendors, usage.map((line) => line.model)),
      {
      // What each Team server says was spent ON IT. This machine's ledger has no line for a
      // review that ran there, so the two are shown beside each other rather than summed into
      // a number neither of them holds.
      teamServers: this.teamServerStates(vscode.workspace.getConfiguration('coai')),
      // THE SECOND LEDGER, which this page has never counted: what the chat cost, and how often it
      // was reached for. Read on the same stamped caches as everything else here.
      //
      // `vendorOf` turns the id a chat recorded - the model PRESET in force - into the vendor whose
      // row it belongs in, so both halves of the page name the same three vendors the same way.
      // Resolved on the way OUT rather than on the way in, which names every line already on disk.
      chat: await this.chatLedgers(),
      // The tab's FIRST block (story 2.3): rounds per vendor row over 5 h / 24 h / 7 d, with tokens and money beside.
      rounds,
      },
    );
  }

  /** The last answer from `--providers`, when it was taken, and which binary gave it. */
  private providersCache: ProvidersAnswer = { reported: {}, asked: false, answered: false, notes: NO_NOTES };

  private providersAt = 0;

  /**
   * Write down what the server said about ITSELF, which nothing has ever read.
   *
   * <p>`--providers` has always answered `unrecognised` — the settings it could not understand,
   * each already a sentence meant to be acted on — and a `vaultNote`. The panel's parser took
   * `{provider, auth, note}` off each row and dropped the rest, so a malformed `COAI_ROLES` or a
   * role row the server refused was visible only in a log file nobody opens. Three lines of parser
   * and this; the notifications plan calls it the cheapest honest improvement in the inventory.</p>
   *
   * <p>It would NOT have caught the 2026-09-16 incident — that role was accepted rather than
   * dropped, and its complaint came at round time — and saying so is the point: this closes a real
   * gap, not the one that prompted the work.</p>
   */
  private sayWhatTheServerSaid(answer: ProvidersAnswer): void {
    // Never two toasts for one folder (paths per side, E5.3): a sentence the server also named structurally — a missing
    // root, by key and value — is the missing-path notice's to say, with its place and its button; this toast keeps the rest.
    const said = withoutCovered(answer.notes.unrecognised, answer.notes.settingProblems);
    if (said.length === 0) {
      return;
    }
    // ONE notice for the whole answer, not one per sentence. The first version looped, and the code
    // round was right about where that ends: `unrecognised` is free text the SERVER composes, with
    // no bound on how many entries a malformed settings file produces, so each sentence being its
    // own subject meant each was its own key — ten thousand toasts and ten thousand serialised
    // appends, on a chain a later record then waits behind. An unbounded input reaching an unbounded
    // number of notifications is the shape this whole feature exists to bound. (codex.)
    //
    // The subject is the whole set joined, so a DIFFERENT complaint is still news — which was the
    // reason the loop keyed on the sentence — while the same set arriving on every ten-second probe
    // stays one key. `notifyOnce` shows it once per run and records every arrival.
    void notifyOnce({
      as: 'warning',
      class: 'failure',
      source: 'coai-mcp',
      code: 'server-did-not-understand-a-setting',
      subject: said.join(' · '),
      title: said.length === 1
        ? (said[0] ?? '')
        : `The server could not understand ${said.length} of its settings, starting with: ${said[0] ?? ''}`,
      // Every sentence, on the record, bounded by DETAIL_LIMIT at the serialiser rather than by a
      // number chosen here — so the ledger keeps what the toast has no room for.
      detail: said.join('\n'),
      cure: 'The server is running without those settings. Fix them in ConnectOtherAIs Settings and reload the window.',
    });
  }

  /**
   * Told what coai-mcp said about its settings by KIND after every probe — `undefined` from a server that has not answered
   * or predates `settingProblems`. Bound by activation to the path watch, which cannot be constructed here.
   */
  public onServerProblems: ((problems: readonly SettingProblem[] | undefined) => void) | undefined = undefined;

  /**
   * The path watch prefers the server's answer about the roots to its own probe — from a server that answered and lists
   * the capability; anything else leaves the window's own findings (paths per side, E5.6).
   */
  private async tellTheWatch(answer: ProvidersAnswer): Promise<void> {
    const trusted = answer.answered && hasFeature(await this.binaryFeatures(), FEATURES.settingProblems);
    this.onServerProblems?.(trusted ? answer.notes.settingProblems : undefined);
  }

  /** Keyed on the executable too: a reinstall inside the window must not serve the old one's answer. */
  private providersFrom = '';

  private providersInFlight = false;

  /** What the last look at the notification ledgers found. Rendered; never awaited by a render. */
  private notificationsGlance: LedgerGlance = NOT_LOOKED;

  /**
   * The gate files `--gates-json` listed last (issue #1174): read every five seconds while the sidebar is visible, never awaited by a render;
   * a read that changes what the lists say repaints. An older server (exit 64) is not asked again until the window reloads or the person presses ⟳.
   */
  private gates: GatesRead | undefined;
  /** The read that runs now, ended when its answer landed. */
  private gatesReading: Promise<void> | undefined;
  /** The sidebar the gate reads are for; none once it was disposed. */
  private gatesView: vscode.WebviewView | undefined;
  /** A read asked for while one ran (a click just recorded a choice): it runs once that one ends, so the answer is fresh. */
  private gatesAgain = false;
  private gatesTimer: ReturnType<typeof setInterval> | undefined;

  /** Whether the Review rounds page is open: its Gates tab shows the finished files too, so the reads ask for the long lists. */
  private gatesPageOpen = false;
  /** Whether it is in front: behind another editor tab nobody looks at it, and nothing is read for it. */
  private gatesPageShown = false;
  /** What a gate listing brought is news for the page's tab too. */
  onGatesChanged: () => void = () => undefined;

  /** The Review rounds page opened: this side and the WSL sides are read now, and as long as it is open. A server never is, but on a press. What it returns ends that. */
  gatesPageOpened(): () => void {
    this.gatesPageOpen = true;
    this.gatesPageVisible(true);

    return () => {
      this.gatesPageOpen = false;
      this.gatesPageShown = false;
    };
  }

  /** The page came to the front, or went behind another editor tab. */
  gatesPageVisible(visible: boolean): void {
    this.gatesPageShown = visible;
    if (visible) {
      this.readGates();
      void this.otherGates.look();
      this.gatesTimer ??= setInterval(() => { this.gatesTick(); }, PanelProvider.GATES_EVERY_MS);
    }
  }

  /** What the Gates tab is drawn from: this side's last listing and the others'. */
  gateListings(): readonly [GatesRead | undefined, OtherGates] {
    return [this.gates, this.otherGates.state()];
  }

  /** Reads while somebody looks: the sidebar, the Review rounds page, or an open gate panel, also after the sidebar was disposed. With none of them, the timer ends. */
  private gatesTick(): void {
    if (this.gatesWatched()) {
      this.readGates();
      this.otherGates.lookIfDue(PanelProvider.OTHER_GATES_EVERY_MS);
    } else if (this.gatesView === undefined) {
      clearInterval(this.gatesTimer);
      this.gatesTimer = undefined;
    }
  }

  private readonly gatesWatched = (): boolean => this.gatesView?.visible === true || this.gatesPageShown || anyGatePanel();

  /** One read of the gate files, unless one is running or the server is too old. */
  private readGates(): void {
    this.gatesAgain = this.gatesReading !== undefined;
    if (this.gatesReading !== undefined || this.gates?.kind === 'old') {
      return;
    }
    this.readGatesWith(this.serverExecutable());
  }

  private readGatesWith(executable: string): void {
    if (executable.length === 0) {
      this.landGates({ kind: 'none', why: 'No coai server is installed on this side yet.' });
      return;
    }
    const long = this.gatesPageOpen;
    this.gatesReading = serverRun(executable)(gatesArgs(long), PanelProvider.GATES_CAP_MS)
      .then((run) => readGates(run.code, run.output))
      .catch(() => readGates(-1, ''))
      .then((read) => { this.landUnlessShort(read, long); })
      .finally(() => { this.gatesReading = undefined; this.readAgainIfAsked(); });
  }

  private readAgainIfAsked(): void {
    if (this.gatesAgain) {
      this.gatesAgain = false;
      this.readGates();
    }
  }

  /** A short list that ends after the log page opened is dropped: the page has asked for the long one already (`gatesAgain`). */
  private landUnlessShort(read: GatesRead, long: boolean): void {
    if (long || !this.gatesPageOpen) {
      this.landGates(read);
    }
  }

  private landGates(read: GatesRead): void {
    if (keepsLastList(read, this.gates) || JSON.stringify(read) === JSON.stringify(this.gates)) {
      return;
    }
    this.gates = read;
    if (read.kind === 'rows') {
      refreshGatePanels(read.rows);
      refreshManualPanels(read.rows);
    }
    this.gatesLanded();
  }

  private gatesLanded(): void {
    void this.render();
    this.onGatesChanged();
  }

  /** The servers that are open in this window's terminals (issue #1218). The module with the creds client is loaded only when a press needs it. */
  private readonly serversRoad = serversRoad({
    terminals: openTerminals,
    creds: (...call) => loadShellModule<SessionsModuleDoor>(MODULE_SESSIONS).then((sessions) => sessions.credsCall(this.context, ...call)),
  });

  /** The databases of rounds that this window can show, and the one that the Review rounds page shows (issue #1256). Setup names the same ones. */
  readonly roundStores = roundStoresOf({
    here: HERE,
    executable: () => this.serverExecutable(),
    ownFolder: coaiDataDir,
    roads: hostPlatform() === 'win32' ? [wslRoad()] : [],
    terminals: openTerminals,
    servers: this.serversRoad,
    seen: () => sidesIn(this.context.globalState, Date.now()).map((side) => side.label),
    kept: () => keptFolders(this.context),
    since: () => sinceOf(this.spotsPeriod(), new Date()),
  }, () => { this.storesChanged(); });
  onRoundStoresChanged: () => void = () => undefined;

  /** The Consultations tab of the Review rounds page: its period and what was pressed on it (issue #1266). The window's own database is read as ever, another one along its road. */
  readonly consults = new ConsultTab((token, since, words) => (isOwnToken(token) ? this.roundsLog_.consultations(since, words) : this.roundStores.consultations(token, since, words)));

  private storesChanged(): void {
    this.onRoundStoresChanged();
    if (this.placesAreShowing()) {
      void this.render();
    }
  }
  private static readonly STORES_EVERY_MS = 30_000;
  private roundStoresSeen = false;

  /** The Review rounds page opened: the databases are looked at now, and every half a minute while it is in front. What it returns ends that. */
  roundStoresOpened(): () => void {
    this.roundStoresSeen = true;
    this.roundStores.pageOpened();
    const timer = setInterval(() => {
      if (this.roundStoresSeen) {
        this.roundStores.lookIfDue(PanelProvider.STORES_EVERY_MS / 2);
      }
    }, PanelProvider.STORES_EVERY_MS);

    return () => { clearInterval(timer); this.roundStores.pageClosed(); };
  }

  roundStoresVisible(visible: boolean): void {
    this.roundStoresSeen = visible;
    if (visible) {
      this.roundStores.lookIfDue(PanelProvider.STORES_EVERY_MS);
    }
  }

  /** What the last press of "Use one folder" came to: it stays under the table of Setup. */
  private oneFolder: OneFolderResult | undefined;

  async useOneFolder(): Promise<void> {
    const result = await useOneFolder(this.context, () => this.roundStores.claudeHere());
    this.oneFolder = result ?? this.oneFolder;
    this.sayOneFolder(result);
    void this.phrasesChanged(); // the phrase file is written into the folder of now
    this.forgetRoundsLog();
    await this.roundStores.look();
    await this.render();
  }

  /** The table of Setup says it; while that is not on the screen, a message does. */
  private sayOneFolder(result: OneFolderResult | undefined): void {
    if (result !== undefined && !this.placesAreShowing()) {
      sayResult(result);
    }
  }

  private placesAreShowing(): boolean {
    return backupBlockShowing(this.settingsTab.view?.visible === true, heldSettingsTab());
  }

  /** The places of the data, read only while Setup › MCP server shows. */
  private placesShowing(): Pick<PanelState, 'places'> {
    if (!this.placesAreShowing()) {
      return {};
    }
    this.roundStores.lookIfDue(PanelProvider.STORES_EVERY_MS);

    return { places: { here: HERE, stores: this.roundStores.list(), ...(this.oneFolder === undefined ? {} : { result: this.oneFolder }) } };
  }

  /** The gate files of the other sides: the running WSL distros of a Windows window (issue #1217), and the servers of the last press of ⟳. */
  private readonly otherGates = new GateSides([...(hostPlatform() === 'win32' ? [wslRoad()] : []), this.serversRoad], (one) => {
    if (one !== undefined && one.unread === undefined) {
      refreshGatePanels(one.rows, one.side.key);
      refreshManualPanels(one.rows, one.side.key);
    }
    this.gatesLanded();
  }, () => this.gatesPageOpen);

  /** ⟳: every side now, also an older server of this side, which the timer leaves alone, and the servers in the terminals, which nothing else reads. The press stays pending until each of them has answered. */
  async refreshGates(): Promise<void> {
    if (this.gates?.kind === 'old') {
      this.gates = undefined;
    }
    this.readGates();
    await Promise.all([this.gatesReading, this.otherGates.look(), this.otherGates.request()]);
  }

  /** Opens one gate file's panel from the last listing; a click reads the files again. */
  async openGate(key: string): Promise<void> {
    const row = this.gateRow(key);
    if (row === undefined) {
      return;
    }
    if (row.gate === 'manual') {
      await this.openManualTests(row);
      return;
    }
    await openGatePanel(row, { executable: () => this.serverExecutable(), onChoice: (chosen) => { this.readGatesOf(chosen); }, latest: (one) => this.gateRow(one),
      language: () => this.settings().gateLanguage, others: this.otherGates, ...this.gateWays,
      view: gateViewKept,
      keepView: (change) => this.save(vscode.workspace.getConfiguration('coai'), change.setting, change.value) });
  }

  /** The answers to manual tests that were not sent yet, on this PC's disk. */
  private manualDrafts: ManualDrafts | undefined;

  /** Opens the manual tests of a piece of work at one of its rounds (issue #1264). */
  private openManualTests(row: GateRow): Promise<void> {
    this.manualDrafts ??= new ManualDrafts(join(this.context.globalStorageUri.fsPath, 'manual-drafts'));

    return openManualPanel(row, {
      run: (of, args, ms, input) => (isOther(of) ? this.otherGates.manual(of, args, ms, input) : manualHere(this.serverExecutable(), args, ms, input)),
      drafts: this.manualDrafts,
      latest: (of) => this.gateRow(gateKey(of)),
      ...this.gateWays,
      onSent: (sent) => { this.readGatesOf(sent); },
      wide: () => this.context.globalState.get(MANUAL_WIDE, true),
      keepWide: (wide) => { void this.context.globalState.update(MANUAL_WIDE, wide); },
    });
  }

  /** What this window is for the sessions: asked once, it does not change. */
  private hereForGates: LocalHere | undefined;

  /** The terminal session that asks at a gate file (issue #1254), from the saved sessions as they are now. */
  private gateSessionOf(row: GateRow, records = (): readonly SavedRecord[] => new SavedRecords(this.context.globalState).list()): GateSession | undefined {
    this.hereForGates ??= localHereOf();

    return gateSession(row, records, this.hereForGates);
  }

  /** The names for one paint: the saved sessions are read once for all its files. */
  private gateAsker(): GateAsker {
    const records = new SavedRecords(this.context.globalState).list();

    return (row) => this.gateSessionOf(row, () => records)?.name;
  }

  /** The saved sessions that “Go to …” opens now: a second press meanwhile is the same one. */
  private readonly attaching = new Set<string>();

  /** Attaches a saved session. The status bar says so, because its host may take a while and its row may have to be read first. */
  private async attachForGate({ hostEntryId, sessionName }: SavedRecord): Promise<void> {
    const key = `${hostEntryId}/${sessionName}`;
    if (this.attaching.has(key)) {
      return;
    }
    this.attaching.add(key);
    try {
      await vscode.window.withProgress({ location: vscode.ProgressLocation.Window, title: `Saved sessions: opening “${sessionName}”` },
        () => vscode.commands.executeCommand('coai.attachSession', { hostEntryId, sessionName }));
    } catch {
      this.gateGo.say(`“${sessionName}” could not be opened. Open it in Saved Sessions.`);
    } finally {
      this.attaching.delete(key);
    }
  }

  private readonly gateGo: GateGoPorts = {
    copier: textCopier({
      writeText: (text) => Promise.resolve(vscode.env.clipboard.writeText(text)),
      say: (message, forMs) => vscode.window.setStatusBarMessage(message, forMs),
    }),
    terminals: () => vscode.window.terminals.filter((one) => one.exitStatus === undefined).map((one) => ({ name: one.name, place: terminalPlace(one.creationOptions), show: () => { one.show(); } })),
    attach: (saved) => { void this.attachForGate(saved); },
    say: (sentence) => { void vscode.window.showInformationMessage(`ConnectOtherAIs: ${sentence}`); },
  };

  /** What the number and “Go to …” of an opened file do. */
  private readonly gateWays: Pick<GatePanelHost, 'session' | 'copyNumber' | 'goTo'> = {
    session: (row) => this.gateSessionOf(row),
    copyNumber: (fileId) => { void this.gateGo.copier.copy(() => numberCopy(fileId)); },
    goTo: (fileId, session) => { void goToGateSession(fileId, session, this.gateGo); },
  };

  private gateRow(key: string): GateRow | undefined {
    return allRows(this.gates, this.otherGates.state()).find((one) => gateKey(one) === key);
  }

  private readGatesOf(row: GateRow): void {
    if (isOther(row)) {
      void this.otherGates.again(row);
    } else {
      this.readGates();
    }
  }

  /** One read in flight at a time, and which one it is. */
  private glanceInFlight = false;

  /**
   * Which look this is.
   *
   * <p><b>Single-flight with a generation, because "coalesced" was not enough.</b> The escalation
   * watcher ticks every 5000 ms and a read from a NAS can take longer than that, so reads overlap —
   * and an older completion landing after a newer one would overwrite the count with a staler
   * number, silently, most likely under exactly the load this feature exists to show. A completion
   * whose generation is no longer current is discarded rather than rendered. (codex, the S5 plan
   * round.)</p>
   */
  private glanceGeneration = 0;

  /**
   * Look at the ledgers, and repaint if what they say has changed.
   *
   * <p><b>Started by a render and never awaited by one</b>, on `refreshTeamServers`' precedent: this
   * touches two files and a watermark, and awaiting it inside `render` would hold the whole panel
   * for as long as a slow disk takes. It repaints when the answer lands, and the freshness check is
   * what stops the loop — the render it triggers starts nothing.</p>
   *
   * <p>It is also never called from `notify`'s own stack: `panelProvider` already raises warnings
   * from the render path, so render → notify → render is a loop that exists today and would close
   * the moment a count read from the ledger triggered a render.</p>
   */
  private lookAtNotifications(): void {
    if (this.glanceInFlight) {
      return;
    }
    this.glanceInFlight = true;
    this.glanceGeneration += 1;
    const mine = this.glanceGeneration;

    const look = glanceAtLedgers(coaiDataDir());
    // IN FLIGHT until the disk answers, not until we stop waiting for it. Nothing cancels a
    // filesystem read, so a share that has stopped responding leaves this one pending — and
    // starting another every five seconds would fill Node's four-thread filesystem pool and stall
    // every other read the extension makes. The ceiling below decides what to SHOW; this decides
    // when it is safe to ask again, and they are not the same question.
    const done = (): void => {
      this.glanceInFlight = false;
    };
    void look.then(done, done);

    void withinTheClock(look, GLANCE_CEILING_MS).then(async (raced) => {
      // A stale completion is DROPPED, not rendered: it is an older answer to a question that has
      // already been asked again.
      if (mine !== this.glanceGeneration) {
        return;
      }
      // A directory that did not answer in two ticks is SAID, not left showing the last number it
      // gave: a count that quietly stops moving is a count somebody trusts while it is wrong.
      // (local, the second S5 code round — the only path without a ceiling.)
      const found = raced.inTime ? raced.value : UNREADABLE_GLANCE;
      if (JSON.stringify(found) !== JSON.stringify(this.notificationsGlance)) {
        this.notificationsGlance = found;
        await this.render();
      }
    }, (reason: unknown) => {
      console.error('ConnectOtherAIs: the notification ledgers could not be counted', reason);
    });
  }

  /**
   * What the SERVER says it can run — the last answer, never a wait.
   *
   * <p><b>Started by a render and never awaited by one.</b> `refreshTeamServers` already has this
   * shape and it is here for the same reason: this is a process spawn with an 8 s cap, and awaiting
   * it inside `render` holds the whole panel for as long as a cold or hanging binary takes. The
   * probe repaints when it lands, and the freshness check is what stops the loop — the render it
   * triggers finds the answer fresh and starts nothing.</p>
   *
   * <p>An empty answer is not "everything is fine": `availabilityOf` reads a missing row as UNKNOWN,
   * and the card then shows what it always showed.</p>
   */
  private providerHealth(): ProvidersAnswer {
    const AGE_MS = 10_000;
    const server = serverPath(this.context.globalStorageUri);
    const executable = server?.fsPath ?? '';

    // The path is part of the key. Reinstalling or repointing the server inside the window would
    // otherwise serve the previous binary's verdict — which can badge a reviewer the new one runs.
    if (executable !== this.providersFrom || Date.now() - this.providersAt >= AGE_MS) {
      void this.refreshProviders(executable);
    }

    return this.providersCache;
  }

  /**
   * What the Claude CLI last answered about the families it reaches — the last answer, never a wait.
   *
   * <p>Shaped exactly like {@link providerHealth} above, and for the same reason: this costs four
   * billed requests and tens of seconds, so a render starts it and never awaits it. The freshness
   * check is what stops the loop — the repaint this triggers finds the answer good and starts
   * nothing.</p>
   *
   * <p>Only when something on this machine would actually USE a Claude model. Probing for a runtime
   * nobody has configured would be this extension spending a person's allowance on a dropdown they
   * are never going to open.</p>
   */
  /**
   * The engines behind the CONSULTANT rows, keyed by the endpoint each row stores.
   *
   * <p>Not `localEngines` above, and the key is the difference: that map is per reviewer ROW, and
   * since story C5 the consultant section holds no reviewer rows at all. Two callers pointing at one
   * engine share its answer; one pointing elsewhere gets its own, which is the defect the reviewer
   * map was itself split to fix one surface over.</p>
   *
   * <p>No in-flight endpoint check is needed here, unlike the reviewer path: the key IS the
   * endpoint, so an answer for one a person has since retyped is simply never looked up.</p>
   */
  private consultEnginesAnswer(consult: ConsultSettings): Record<string, LocalEngine> {
    if (!this.consultEnginesInFlight) {
      this.consultEnginesInFlight = true;
      this.probeConsultEngines(consult).then(
        (probed) => {
          const changed = JSON.stringify(probed) !== JSON.stringify(this.consultEnginesShown);
          this.consultEnginesShown = probed;
          this.consultEnginesInFlight = false;

          return changed ? this.render() : undefined;
        },
        (error: unknown) => {
          this.consultEnginesInFlight = false;
          console.error('ConnectOtherAIs: a consultant endpoint could not be probed', error);
        },
      );
    }

    return this.consultEnginesShown;
  }

  /** What the last consultant probe found, so a render draws it without waiting for the next one. */
  private consultEnginesShown: Record<string, LocalEngine> = {};
  private consultEnginesInFlight = false;

  private async probeConsultEngines(consult: ConsultSettings): Promise<Record<string, LocalEngine>> {
    const A_MINUTE = 60 * 1000;
    const wanted = [...new Set(
      // Every consultant: a local engine behind a further one is probed too, or its picker would say "not reachable" for ever.
      CALLER_KINDS
        .flatMap(({ id }) => consult.byCaller[id] ?? [])
        .filter((one) => onRuntime(one, 'local'))
        .map((one) => (one as Extract<ResolvedConsultant, { kind: 'definition' }>).baseUrl),
    )];
    // ITS OWN memo, not the reviewer pass's. This pass is detached — a render starts it and does
    // not await it — so clearing one shared field at its start and end reaches into a reviewer pass
    // sitting between two rows, and the next `windowsSideOnce()` there launches the interop again.
    // (CodeRabbit, PR #335.)
    let windowsSide: Promise<string> | undefined = undefined;
    const windowsSideHere = (): Promise<string> => (windowsSide ??= windowsSideEngine());
    for (const endpoint of wanted) {
      const cached = this.consultEngines[endpoint];
      // An answer that found NOTHING is not kept, exactly as the reviewer probe does not keep one:
      // somebody who starts Ollama after opening the panel must not wait out a TTL to be believed.
      const fresh = Date.now() - (this.consultEngineAt[endpoint] ?? 0) < A_MINUTE && (cached?.reachable ?? false);
      if (!fresh) {
        this.consultEngineAt[endpoint] = Date.now();
         
        this.consultEngines[endpoint] = endpoint.length > 0
          ? await probeEngine(openAiBaseOf(endpoint))
          : await discoverEngine(undefined, undefined, windowsSideHere);
      }
    }

    return Object.fromEntries(wanted.flatMap((e) => {
      const engine = this.consultEngines[e];

      return engine === undefined ? [] : [[e, engine] as const];
    }));
  }

  /** One probe at a time, and a repaint when it lands rather than a wait while it runs. */
  private async refreshProviders(executable: string): Promise<void> {
    if (this.providersInFlight) {
      return;
    }
    this.providersInFlight = true;
    try {
      const answer: ProvidersAnswer = executable.length === 0
        ? { reported: {}, asked: false, answered: false, notes: NO_NOTES }
        : await readProviders(executable);
      this.sayWhatTheServerSaid(answer);
      const changed = JSON.stringify(answer) !== JSON.stringify(this.providersCache);
      this.providersCache = answer;
      this.providersAt = Date.now();
      this.providersFrom = executable;
      await this.tellTheWatch(answer);
      if (changed) {
        await this.render();
      }
    } finally {
      this.providersInFlight = false;
    }
  }

  /** The pages of the Settings tab's Prompts & Commands and Plans tabs: of the open panel, made with it and ended with it (`embeddedPages.ts`). */
  private embedded: EmbeddedPages | undefined;

  /** The folder of the extension the Settings webview reads the pages' files from (`settingsPanel.ts`). */
  settingsResourceRoot(): vscode.Uri {
    return vscode.Uri.joinPath(this.context.extensionUri, 'dist', 'pages');
  }

  /** Where the pages' files are served from in the Settings webview, and its `cspSource`; none until the panel exists. */
  private embeddedSource(): EmbeddedSource | undefined {
    const webview = this.settingsTab.view?.webview;

    return webview === undefined ? undefined : { base: webview.asWebviewUri(this.settingsResourceRoot()).toString(), cspSource: webview.cspSource };
  }

  /** A page in a tab of the Settings page talking to its host; only that page asks (the sidebar has no such tab). */
  private pageSaid(from: SurfaceSlot, m: PanelMessage): void {
    if (from === this.settingsTab) {
      void this.embedded?.hear(m.page, m.message);
    }
  }

  /** Back up now (`coai.backupNow`): the answer of `--backup --detach`, kept in the Backup block. */
  backupNow(): Promise<void> {
    return this.backup.backupNow();
  }

  /** Choose… (`coai.changeBackupDirectory`): pick a folder, save it for this side, start the series and the first backup. */
  changeBackupDirectory(offer?: BackupOffer): Promise<void> {
    return this.backup.chooseFolder(offer);
  }

  /** Restore a backup… (`coai.restoreBackup`): into an empty folder, never into live data. */
  restoreBackup(): Promise<void> {
    return this.backup.restore();
  }

  /** The Settings tab was opened: it is painted like the sidebar, and heard like it. */
  attachSettings(panel: vscode.WebviewPanel): void {
    this.settingsTab.attach(panel);
    const embedded = new EmbeddedPages({
      load: () => loadShellModule<{ readonly embedded: (context: vscode.ExtensionContext) => EmbeddedDoor }>(MODULE_PAGES).then((module) => module.embedded(this.context)),
      post: (message) => { this.settingsTab.post(message); },
      active: () => (panel.visible ? moduleOfPlace(heldSettingsTab()) : undefined),
      log: (message, error) => { console.error(`ConnectOtherAIs: ${message}`, error); },
    });
    this.embedded = embedded;
    // The Consultant tab's watcher pauses with the tab: nobody is reading its stores (epic 5's review). What was still
    // settling in an editor on it is written now, as each editing tab did on its own close (E5.1c's code round).
    panel.onDidDispose(() => {
      embedded.dispose();
      if (this.embedded === embedded) {
        this.embedded = undefined;
      }
      this.settingsTab.detach(panel);
      this.consultantHealth.pause();
      this.backup.pause();
      void Promise.all([flushRoleEdits(), flushChatPresetEdits()]);
    });
    // Hidden behind another editor tab: nobody is reading the Consultant tab, so its watcher pauses; shown again, a render
    // decides whether it resumes (the whole-branch review, N2).
    panel.onDidChangeViewState(() => {
      embedded.changed();
      if (panel.visible) { void this.render(); } else { this.consultantHealth.pause(); this.backup.pause(); void this.settleEdits(); }
    });
    panel.webview.onDidReceiveMessage((m: PanelMessage) => { this.receive(this.settingsTab, m); });
    // The litter rows an older build wrote are cleared when the page that lists the chat's models opens, as the presets
    // tab cleared them (E5.1c's code round) — awaited before the first paint, so it never draws a row being removed. A
    // cleanup that cannot run is said, and the tab paints anyway.
    void pruneDeadModelRows()
      .catch((error: unknown) => { console.error('ConnectOtherAIs: the unusable model presets could not be cleared', error); })
      .then(() => this.render());
  }

  /** A place was chosen on the open Settings page, by a press on it or by a command that names one (`settingsPlace.ts`). */
  showPlace(requested: unknown): void {
    moveSettingsTo(requested, {
      visible: () => this.settingsTab.view?.visible === true,
      show: (id) => {
        this.settingsTab.post({ type: 'showTab', id });
        this.embedded?.changed();
      },
      render: () => { void this.render(); },
    });
  }

  /**
   * What a page asked for, and WHICH page asked — bound when the listener was attached, never sent by
   * the page, so it cannot be claimed. A reply (`copied`, a snap-back) goes to that page alone.
   */
  private receive(from: SurfaceSlot, m: PanelMessage): void {
    // A press on a text control (the Settings tab's header) is the person's setting: it goes straight to
    // the configuration, whose change pushes the new value to every page — never through the write queue.
    if (appliedTextControl(m, 'settings')) {
      return;
    }
    if (m.type === 'menuReady') { this.markSidebarMenuReady(from); return; }
    if (m.type === 'embedded') { this.pageSaid(from, m); return; }
    if (m.type === 'section' && m.id !== undefined) {
      this.openSections = m.open === true
        ? [...new Set([...this.openSections, m.id])]
        : this.openSections.filter((s) => s !== m.id);
    } else if (m.type === 'setting') {
      this.enqueue(() => this.write(settingMessageFrom(m), from));
      this.settleQueued(from, m);
    } else if (m.type === 'focus' || m.type === 'typing' || m.type === 'repaintAnswer') {
      this.typingSaid(from, m);
    } else if (m.type === 'roles') {
      this.track(from, m, () => this.roleEdited(m.edit));
    } else if (m.type === 'chatPresets') {
      // An edit from the Settings page's Chat (E4.6b), into the one queue its own tab uses too.
      this.track(from, m, () => queueChatPresetEdit(presetEdit(m.edit)));
    } else if (m.type === 'command') {
      this.track(from, m, () => this.run(m.command, m.id, from));
    } else if (m.type === 'ready') {
      // A document that has just loaded asks what is running: anything announced while it was being replaced
      // reached the document it replaced.
      from.post({ type: 'busy', ...this.inFlight.snapshot() });
      this.markSidebarReady(from);
    } else if (m.type === 'tab') {
      // Held by the host, never drawn into the markup (D6), and answered with the tab now held: a page
      // that was repainted while the press was on its way shows the tab the person chose, and a page
      // that already shows it re-selects it, which changes nothing.
      this.showPlace(m.id);
    }
  }

  /** What a page says about the box a person is in: focus gained or lost, a key, the answer to `mayRepaint` (typingScript.ts). */
  private typingSaid(from: SurfaceSlot, m: PanelMessage): void {
    if (m.type === 'typing') {
      from.typed(m.id ?? '', Number(m.start), Number(m.end), { direction: m.direction, scroll: m.scroll });

      return;
    }
    if (m.type === 'repaintAnswer') {
      from.answered(Number(m.n), m.busy !== false);

      return;
    }
    this.focusSaid(from, m);
  }

  /** Focus gained or lost. When editing ENDED, the paint that was held may land. */
  private focusSaid(from: SurfaceSlot, m: PanelMessage): void {
    if (from.edited(m.editing === true, m.id ?? '', Number(m.start), Number(m.end), { direction: m.direction, scroll: m.scroll })) {
      // The render settles what is still settling before it reads the settings (`settleEdits`), so no list of queues is kept here.
      void this.render();
    }
  }

  /** The sidebar's `ready` acknowledgement: recorded, not judged (shell/measure.ts; a no-op outside the shell). */
  private markSidebarReady(from: SurfaceSlot): void {
    if (from === this.sidebar) {
      measureMark('ready');
    }
  }

  /** The page says the real menu is on screen and works: this is where the cold-start measurement ends M2 (a no-op outside the shell). */
  private markSidebarMenuReady(from: SurfaceSlot): void {
    if (from === this.sidebar) {
      measureMark('menuReady');
      void this.phrasesFile.ready(); // the band's phrase file: once, after the first menu is on screen (never during activation)
    }
  }

  /** What a slot paints on, and the page it paints — the page built only if the key says it is due. */
  private pageFor(slot: SurfaceSlot, state: PanelState): { key: string; html: () => string } {
    // What is in flight rides with the caret: read when BUILT, never in the key (busyMark.ts).
    const withCaret = (): PanelState => ({ ...state, focus: slot.focus(), busy: this.inFlight.snapshot() });
    if (slot === this.settingsTab) {
      // The Settings page (the only one since E5.1 step 5): every write through the one path
      // below. The body IS the key: built once, and handed to the document rather than built a second time (epic 3's
      // code round). The size and tone are read when the page is BUILT, not with the state: a render awaits a dozen
      // probes after gathering it, and a press in between would otherwise be drawn over by the old value — with the same
      // paint key, so nothing would ever repaint it.
      const body = catalogKey(state);

      return {
        key: body,
        html: () => catalogHtml({ ...withCaret(), uiScale: currentUiScale(), textTone: currentTextTone() }, this.nonce, heldSettingsTab(), body, this.embeddedSource()),
      };
    }

    return { key: staticKey(state), html: () => panelHtml(withCaret(), this.nonce) };
  }

  /**
   * A write the page numbered, already queued as every write is: tracked until the queue has written it AND a render
   * that started after it was queued has finished.
   *
   * <p>Beside the queue, never inside it: work in the queue that waited on a render would be the self-wait
   * `afterTheWrite` exists to avoid. The mark is taken in the same turn the write was queued, so any render numbered
   * after it awaits the queue before it reads the configuration — which is how the configuration listener's own render
   * is shared rather than followed by a second one. The queue swallows a failed write (and its refusal is already said
   * by `reportRefusal`), so a write settles `ok` once it is done either way; only a failed render settles `ok: false`.</p>
   */
  private settleQueued(from: SurfaceSlot, m: PanelMessage): void {
    this.track(from, m, settleAfterWrite(this.writes, this.renders), false);
  }

  /**
   * Runs what a page posted under the in-flight record when the page numbered it (`askOf`). Unnumbered — a page from
   * before the busy mark — it runs plainly when `plainly` says the work must happen anyway (a command), and not at all
   * when the work is only the settling of something already done (a queued write).
   */
  private track(from: SurfaceSlot, m: PanelMessage, work: () => Promise<void>, plainly = true): void {
    const ask = askOf(m);
    if (ask !== undefined) {
      void tracked(this.inFlight, this.slots, from, ask, work);
    } else if (plainly) {
      void work();
    }
  }

  /** What the roles and the presets are still settling, written now — before a paint reads them, or when the page goes out of sight. */
  private settleEdits(): Promise<unknown> {
    return Promise.all([settleRoleEdits(), settleChatPresetEdits(), settlePhraseEdits()]);
  }

  /** The panel is going away: whatever is still in flight is settled as not done, so no page is left marked busy. */
  dispose(): void {
    settleEverything(this.inFlight);
    this.consultantHealth.dispose();
    this.backup.dispose();
    this.rolesRedraw.dispose();
    this.chatPresetsRedraw.dispose();
    this.laterRender.dispose();
    this.unbindCounts.forEach((unbind) => { unbind(); });
  }

  /**
   * Re-read everything and repaint — counted (`renderTracker.ts`), so a write's busy mark can settle on a render that
   * carried it. Renders still run side by side: one stalled on a slow fetch must not hold up the next paint.
   */
  render(): Promise<void> {
    return this.renders.run();
  }

  /** The render that is measured: the first one that finds a view. Its number is kept; any other render's `step` marks nothing. */
  private measuredRender = 0;

  private measureStep(number: number): (name: OldMark) => void {
    this.measuredRender ||= number;

    return this.measuredRender === number ? (name) => { measureMark(name); } : () => undefined;
  }

  /**
   * The sidebar's first paint and the fill of its slow cards (`firstPaint.ts`), before the render reads anything else.
   *
   * <p>The M2 of the cold-start measurement ends at the sidebar's `ready`, and a document comes only with the first paint — which used to wait for
   * every read of the whole state. The sidebar draws almost none of them, so it is painted from what is known, and the Settings page (not painted
   * from this) and the rest of the state come after, in the render that follows. Only the FIRST render of a document does this; a document already
   * painted is repainted by the ordinary path alone.</p>
   *
   * @returns what the fill read, for the render's state to reuse; `undefined` when the sidebar needed no first paint
   */
  private async paintSidebarFirst(
    number: number, settings: CoaiSettings, vendors: readonly Vendor[], step: (name: OldMark) => void, fillFresh: () => boolean,
  ): Promise<{ readonly bugz: BugCorpus; readonly localEngines: Record<string, LocalEngine> } | undefined> {
    if (this.sidebar.hasPainted() || this.sidebar.view === undefined) {
      return undefined;
    }
    let kept: { readonly bugz: BugCorpus; readonly localEngines: Record<string, LocalEngine> } | undefined;
    await paintSidebarInStages({
      first: async () => {
        const state = sidebarState(await this.sidebarKnown(settings, vendors));
        step('renderSessions');

        return state;
      },
      paintFirst: (state) => {
        if (!this.sidebar.hasPainted()) {
          this.paintSidebarOnly(state);
          measureMark('firstPaint');
        }
      },
      fill: async (first) => {
        const { bugz, localEngines } = kept = await this.sidebarSlow(vendors, step);

        return filledSidebarState(first, {
          bugz, localEngines, rankByRuntime: await this.rankByRuntime(),
        });
      },
      paintFill: (state) => {
        if (!this.renders.superseded(number) && fillFresh()) {
          this.paintSidebarOnly(state);
          measureMark('firstData');
        }
      },
    });

    return kept;
  }

  /** What the sidebar is drawn from without waiting for anything slow: the settings, the rows, the sessions (local files) and the caches. */
  private async sidebarKnown(settings: CoaiSettings, vendors: readonly Vendor[]): Promise<SidebarReads> {
    const sessions = await this.readSessions();

    return {
      ...this.sidebarCaches(),
      settings,
      vendors: vendors.filter(isReviewerRow),
      catalogRows: vendors,
      sessions,
      rankByRuntime: this.rankByRuntimeKnown(),
      hostKind: await this.hostKindHere,
      bugz: undefined,
    };
  }

  /** The live regions' own caches and the rest of what the host already holds in memory — read, never asked. */
  private sidebarCaches(): Pick<SidebarReads, 'openSections' | 'notifications' | 'gates' | 'otherGates' | 'gateAsker' | 'phrases' | 'localEngines'> {
    return {
      openSections: this.openSections,
      notifications: this.notificationsGlance,
      gates: this.gates,
      otherGates: this.otherGates.state(),
      gateAsker: this.gateAsker(),
      phrases: this.phrases(),
      localEngines: this.localEngines,
    };
  }

  /** The reads only the sidebar's cards wait for: the corpus (a spawn) and the local engines (probes of ports). */
  private async sidebarSlow(vendors: readonly Vendor[], step: (name: OldMark) => void): Promise<{ readonly bugz: BugCorpus; readonly localEngines: Record<string, LocalEngine> }> {
    const bugz = await this.bugz();
    step('renderBugz');
    const localEngines = await this.probeLocalEngines(vendors);
    step('renderLocalEngines');

    return { bugz, localEngines };
  }

  /** Whether the installed server ranks by runtime, asking the binary for its feature list (a spawn the first time). */
  private async rankByRuntime(): Promise<boolean> {
    return hasFeature(await this.binaryFeatures(), FEATURES.bugzRuntime);
  }

  /** The same, from what the binary last settled on saying — never a spawn, so the first paint may ask it. */
  private rankByRuntimeKnown(): boolean {
    return hasFeature({ features: this.features?.known() ?? [], why: '', settled: false }, FEATURES.bugzRuntime);
  }

  /** Paints the sidebar alone, from a state that never carries what the Settings page draws, and marks the document painted. */
  private paintSidebarOnly(state: PanelState): void {
    paintEach([this.sidebar], (slot) => this.pageFor(slot, state), { type: 'live', ...liveRegions(state) });
  }

  /**
   * The render itself: wait for the queues, then attempt it — and attempt it again while a write queued during the reads makes them old, and
   * leave it to a later render when the retries are spent (`freshRender.ts`).
   */
  private async renderNow(number: number): Promise<void> {
    if (!anyHeld(this.slots)) {
      return;
    }
    const step = this.measureStep(number);
    step('renderStart');
    await renderFresh(this.writeCount, {
      waits: [() => this.writes.settled(), () => this.settleEdits()],
      attempt: (noted, left) => this.renderAttempt(number, step, noted, left),
    }, this.laterRender);
  }

  /** The render deferred when steady writes made every read old: ONE timer, kept while pending, dropped with the panel. */
  private readonly laterRender = new DeferredRender(() => { void this.render(); });

  /** One attempt of the render: the configuration, the sessions, the ledger and the probes, then the paint — or the decision not to paint yet. */
  private async renderAttempt(number: number, step: (name: OldMark) => void, noted: number, retries: number): Promise<PaintDecision> {
    // Never render from a configuration this panel has not finished writing. Blur fires `change`
    // and then `focusout`, and the render the release asks for would otherwise overtake the write
    // it followed and re-stamp the box with the value being replaced — the symptom, reintroduced by
    // the fix. `queued` never stays rejected; see `enqueue`.
    //
    // Awaited until it is STABLE and bounded — see `WriteQueue.settled`. Never awaited FROM a write:
    // that is a wait on itself (`afterTheWrite`).
    // EVERY paint waits for what a person typed and the host is still settling (the roles and the presets, 300 ms after a pause),
    // so the settings read below are not behind the box — and a blur inside that window rolls nothing back. All the queues are waited for
    // TOGETHER and the count of writes is noted: a write queued from here to the paint (while the slow reads below ran) is seen by `fresh`.
    // (`renderFresh` has waited, and passes the count noted then.)
    const decide = (): PaintDecision => paintDecision(this.writeCount, noted, retries, this.anyPainted());
    step('renderWrites');
    // The per-step table of the cold-start measurement: the FIRST render that finds a view marks each awaited read of the state (a cheap push, nothing else).
    const after = <T>(name: OldMark, value: T): T => {
      step(name);

      return value;
    };
    const config = vscode.workspace.getConfiguration('coai');
    // THIS side's settings, like the vendors on the next line: a side that keeps its own settings runs with its
    // overlay, and a page drawn from the shared layer showed values it does not run with.
    const settings = settingsFrom(this.read(config));
    const vendors = vendorsFrom(this.read(config)('vendors'));
    // The sidebar is painted BEFORE the slow reads below, and filled when its own slow cards land (`firstPaint.ts`); what it read is kept for the state.
    const staged = await this.paintSidebarFirst(number, settings, vendors, step, () => decide() === 'paint');
    if (decide() === 'again') {
      return 'again';
    }
    this.codexModels = await this.readCodexModels();
    this.agyModels = await this.readAgyModels(vendors);
    step('renderCliModels');
    // The published version is read FIRST because the server's status is stated against it — and
    // both belong to the side this extension host is running on, never to "the machine".
    const published = await this.publishedVersion();
    step('renderPublished');
    const sessions = await this.readSessions();
    step('renderSessions');
    // A round that stopped running since the last paint brings the round count forward; the read itself is not awaited
    // here — the cards draw the cached count, and a read that lands repaints (story 2.4, never a spawn per render).
    // Only while the Settings page is open: its Models cards are the one surface here that draws the count, and the
    // Review rounds page refreshes on its own tick — a sidebar-only render need not spawn anything (CodeRabbit, #750).
    this.roundCounts.noteFinishedRounds(finishedRounds(sessions));
    if (this.settingsTab.view !== undefined) {
      void this.refreshRoundCounts();
    }
    // Display only (the "one model catalog" plan E1.4): a row that exists for its catalog uses alone is not a reviewer. Every
    // write reads the rows afresh, so a hidden row is never dropped by one. The Models cards are priced per ROW from every
    // row (`cardPrices`), so this list no longer decides prices.
    const shown = vendors.filter(isReviewerRow);
    // Once for the state: two awaits could each see a different answer if one landed in between (epic 3's code round).
    const features = await this.binaryFeatures();
    const server = await serverOnThisSide(this.context.globalStorageUri, this.context.globalState, published);
    step('renderFeatures');
    const state = {
      settings,
      vendors: shown,
      // The Settings page draws every row (the "one model catalog" plan E4): `vendors` above is the reviewers only.
      catalogRows: vendors,
      ...after('renderNewPageReads', await this.newPageReads(server)),
      // The data folder's last move (E4.5), which survives a reload so the delete can be offered — a read of memory.
      lastDataMove: this.context.globalState.get<MoveRecord>(MOVE_RECORD),
      codexModels: this.codexModels,
      agyModels: this.agyModels,
      // Never awaited. The probe is four real requests to a real CLI; a render that waited for one
      // would be a panel that hangs for half a minute the first time it is opened on a new machine.
      claudeProbe: this.claudeProbes.answer(vendors, settings.consult),
      askingClaude: this.claudeProbes.looking,
      server,
      hostKind: after('renderHostKind', await this.hostKindHere),
      side: sideLabel(vscode.env.remoteName, process.env['WSL_DISTRO_NAME']),
      perSide: this.perSide(config),
      // Read from globalState on EVERY render (E2.2): a side another window stamped appears at the next repaint.
      sides: { here: this.sideHere(), seen: sidesIn(this.context.globalState, Date.now()), mode: pathFieldsModeOf(config.get('pathFieldsPerSide')), now: Date.now() },
      gateView: gateViewFrom((setting) => config.get(setting)),
      openSections: this.openSections,
      sessions,
      // Never awaited: the probe and the watcher land on their own and repaint (epic 5 of the consultant plan). Only while
      // the Consultant tab is SHOWING — --consultants asks every CLI its version — and paused otherwise (the review, N2).
      consultantHealth: this.consultantHealth.stateWhile(consultantTabShowing(this.settingsTab.view?.visible === true, heldSettingsTab())),
      // Never awaited, like the line above: the probe lands on its own and repaints; only while Setup › MCP server is SHOWING, paused otherwise (E4.S2).
      backup: this.backup.stateWhile(backupBlockShowing(this.settingsTab.view?.visible === true, heldSettingsTab()), settledFeatures(features), settings.backupSchedule, settings.backupDirectory),
      consultAlsoMemory: this.alsoMemory(asRecord(this.read(config)('consultants'))),
      usage: this.remembered(after('renderUsage', await this.readUsage())),
      usageWindow: this.usageWindow,
      latestServerVersion: published,
      latestTeamServerVersion: this.latestTeamServer,
      storage: after('renderStorage', await whereThisWindowKeepsItsData()),
      cliStatus: after('renderCliStatus', await this.vendorCliStatus(vendors)),
      cardPrices: after('renderCardPrices', await this.cardPrices(vendors)),
      roundsSnapshot: this.roundCounts.current(),
      // Story 6.2 of the "every round is counted" plan: the plan prices as stored, and the last one refused at its card.
      planPrices: planPricesFrom(config.get(PLAN_PRICES_SETTING)),
      planPriceRefusal: this.planPriceRefusal,
      snippetStatus: after('renderSnippet', await pastedSnippetStatus(settings.conventionsSource)),
      consultPrompt: await this.consultPrompt.readConsultPrompt(),
      qconsultPromptOverrides: after('renderPrompts', await this.qconsult.overrides()),
      qconsultPlaces: after('renderPlaces', await this.qconsult.places(settings.qconsult.roots)),
      // Which rows' CLI paths this side skips as the other side's — asked of the disk HERE (paths per side, E1.5).
      otherSideClis: otherSideClis(vendors, hostExecutableSide()),
      // The paths of this side that are missing or unanswerable, as the watch last published them (E5.4): the marks
      // beside the values and the counts on the tabs. Read, never asked here — the watch asks the disk.
      pathFindings: currentFindings(),
      // What each Models card offers back with Restore, and what was refused beside an other side's box (E4.1).
      droppedCliPaths: this.cliPathKeep?.dropped() ?? [],
      typedRefusals: this.typedRefusals,
      // The other side's data directory, read-only, from that side's overlay through the registry (E4.3, D2) — never stat'ed.
      ...this.placesShowing(),
      otherSideData: otherSideDataDirectories(this.context.globalState, this.sideHere(), Date.now()),
      // Read from the cache and NEVER awaited here; the look is started below, after the html
      // has gone out, so a slow disk delays the count and not the panel.
      notifications: this.notificationsGlance,
      gates: this.gates,
      otherGates: this.otherGates.state(),
      gateAsker: this.gateAsker(),
      localEngines: after('renderLocalEngines', staged?.localEngines ?? await this.probeLocalEngines(vendors)),
      rankByRuntime: hasFeature(features, FEATURES.bugzRuntime),
      // The Settings page (the "one model catalog" plan E3): what the binary takes once it has said, when each new
      // control was first seen, and the clock its "new" marks are measured against.
      serverFeatures: settledFeatures(features),
      // A workspace's own When-the-rounds-run-out, which wins over the choice shown (`onExhaustedPanel.ts`, the gate section).
      workspacePolicy: this.workspacePolicy(config),
      firstSeen: this.context.globalState.get<Record<string, number>>(FIRST_SEEN_KEY) ?? {},
      now: Date.now(),
      // Only what ≡ brought back — never asked here, on a repaint.
      endpointListings: this.endpointListings,
      askingEndpoints: [...this.askingEndpoints],
      // The consultant's own engines, keyed by ENDPOINT: since story C5 the section holds no
      // reviewer rows, so there is none to borrow one from, and a row whose endpoint nobody probed
      // had its saved model labelled gone by something that had never looked.
      //
      // NOT awaited, unlike the reviewer rows' probe beside it. Ten consultant endpoints that refuse
      // are ten sequential connection waits, and a refused endpoint is deliberately re-asked rather
      // than cached — so awaiting this would put that whole cost on every repaint. It repaints when
      // it lands. (codex and gemini UxDxPerformance, this round.)
      enginesByEndpoint: this.consultEnginesAnswer(settings.consult),
      // The corpus and the last run, cached for a few seconds: this is a process spawn and a
      // repaint is frequent. It is what puts a running collect on the screen without a poller.
      bugz: after('renderBugz', staged?.bugz ?? await this.bugz()),
      teamServers: this.teamServerStates(config),
      providers: this.providerHealth(),
      // From the person's own settings, exactly as the COMMAND reads it — not through the per-side
      // reader beside it. These are person-level by design (`chatSettings.ts` says so, and none of
      // them is in `OVERLAID_SETTINGS`), so routing them through an overlay that will never hold them
      // would only invite somebody to add them to it one day and split the one reader in two. The
      // door, not `config.get`: `chatModel` and `chatModelPresets` are model keys, which a
      // workspace may not set (`modelKeys.ts`).
      // This side's: the chat model and its name are per side (E4.6a, D8). The presets as the MOVE reads them, so Chat
      // raises only a conflict the move recorded and a choice can settle (R7's code round, finding 6).
      chat: chatSettingsFrom(this.read(config), userChatPresets(config)),
      // Straight from the configuration for the same reason, and read HERE rather than inside the
      // section, so the markup the paint key is built from changes with it.
      phrases: this.phrases(),
    };

    // What this panel DISCOVERED, left where the chat command can read it. Three of the four model
    // sources are fetched — the codex and agy CLIs' own lists and a Team server's allowlist — and
    // every fetch happens here. The command cannot repeat them to open a tab, so without this it
    // builds its catalog empty and a model chosen in the section above resolves to nothing, opening
    // the conversation on the row's own model instead. Written on every render, so it is as fresh as
    // the panel is.
    await this.rememberDiscovery(state);
    step('renderDiscovery');

    // Two update paths, and which one runs is the whole fix for the pickers.
    //
    // Assigning `webview.html` RELOADS the webview, and a reload closes any open dropdown. The
    // escalation watcher ticks every five seconds, and a round in flight rewrites its session
    // file constantly — so the old unconditional assignment shut every `<select>` in this panel
    // two or three seconds after it was opened.
    //
    // So a change to the CONTROLS repaints (rare, and always the person's own doing), while the
    // live regions — the round in flight, a question waiting on an answer — are posted as HTML
    // and patched into place, touching nothing else.
    // Re-read AFTER the awaits above: every `await` is a place the event loop can run `onDidDispose`,
    // so the check at the top of this method proves nothing by the time we get here. Each slot answers
    // for its own view from here on, disposal included.
    if (!anyHeld(this.slots)) {
      return 'paint';
    }

    // Started here rather than inside the state assembly: it is two files and a watermark, and a
    // render that waited for them would be a panel that hangs on a NAS. It repaints itself when
    // the answer lands and only if the answer changed, which is what stops the loop.
    this.lookAtNotifications();

    // A third answer, between the two: WITHHOLD. Assigning the html rebuilds the document, and a
    // document rebuilt under a focused control takes the caret and anything typed since the last
    // write with it — which is how `поясни` was lost, five times a minute, to probes and version
    // checks nobody asked for. The hold lasts while the last key is younger than two quiet seconds, and a page with a focused
    // text control is asked before it is painted over (surfaceSlot.ts). What remains
    // unprotected is a key pressed in the milliseconds of the swap itself, after two quiet seconds: that key can be lost.
    // Each slot decides for its own page, with its own caret: a caret recorded on one page is never put back into another.
    // And a fourth: SKIP. Renders run side by side, so a slow one that read the state early can finish after a newer
    // one has painted; painting it now would put the older state back (renderTracker.ts, the final E3 round).
    if (this.renders.superseded(number)) {
      return 'paint';
    }
    const live = { type: 'live', ...liveRegions(state) };
    // A write was queued while the slow reads ran: the settings in this state are older than it, and painting them over a page somebody may
    // have typed in would give the old text back. Only a document NEVER painted is painted anyway (nobody can have typed in it, so it is
    // not left blank); the rest is read again, or left to a later render (`writeCount.ts`, `freshRender.ts`).
    const decision = decide();
    if (decision !== 'paint') {
      paintEach(this.slots.filter((slot) => !slot.hasPainted()), (slot) => this.pageFor(slot, state), live);
      return decision;
    }
    paintEach(this.slots, (slot) => this.pageFor(slot, state), live);
    // The first state with its data handed to the webview, which is where M3 (command -> first data) ends. The sidebar's own cards may have been filled earlier.
    measureMark('firstData');

    // Never awaited: the section draws from what is already known, and this repaints when it
    // lands. A render that waited on a Team server would be a panel that hangs when one is slow.
    void this.refreshTeamServers();

    return 'paint';
  }

  /** Whether any document this render would paint has been painted before — somebody may have typed in it. */
  private anyPainted(): boolean {
    return this.slots.some((slot) => slot.hasPainted());
  }

  /**
   * The local model engine, probed only when a local reviewer is actually configured.
   *
   * <p>Only then, and that is deliberate: probing two ports on every repaint of every panel would
   * be this extension knocking on a developer's own machine for a feature they are not using.</p>
   *
   * <p>Cached for a minute rather than half an hour, unlike the CLI versions: somebody who has just
   * started Ollama, or just pulled a model, expects the list to notice. A minute is short enough to
   * feel live and long enough that a repaint storm costs one probe.</p>
   *
   * <p>An endpoint somebody TYPED is asked directly and nothing else is probed — they have said
   * where it is, and looking elsewhere would be second-guessing them.</p>
   */
  private async probeLocalEngines(vendors: readonly Vendor[]): Promise<Record<string, LocalEngine>> {
    // One Windows-side question per PASS, shared by every local row. It used to be asked once per
    // row: ten local reviewers on a machine where nothing answers meant ten interop launches, all
    // asking the same box the same thing. Held for the pass and dropped at the end of it, because
    // caching a failed answer is what the row-level cache deliberately does not do either.
    this.windowsSideThisPass = undefined;
    const probed: Record<string, LocalEngine> = {};
    for (const vendor of vendors.filter((v) => v.runtime === 'local')) {
      const engine = await this.probeLocalEngine(vendor);
      if (engine !== undefined) {
        probed[vendor.id] = engine;
      }
    }
    this.windowsSideThisPass = undefined;

    return probed;
  }

  /** The Windows-side answer for THIS pass, asked at most once and never kept beyond it. */
  private windowsSideThisPass: Promise<string> | undefined = undefined;

  private windowsSideOnce(): Promise<string> {
    this.windowsSideThisPass ??= windowsSideEngine();

    return this.windowsSideThisPass;
  }

  private async probeLocalEngine(vendor: Vendor): Promise<LocalEngine | undefined> {
    const A_MINUTE = 60 * 1000;
    const wanted = vendor.baseUrl.length > 0 ? openAiBaseOf(vendor.baseUrl) : '';
    const cached = this.localEngines[vendor.id];
    // A probe that found NOTHING is not cached, and that is the fix for the other half of the
    // finding: somebody opens the panel, sees "no local engine answered", starts Ollama, and would
    // otherwise wait out the TTL staring at a stale sentence. Two connection refusals cost
    // nothing, so the empty answer is simply re-asked. A successful probe is cached, because
    // listing models on every repaint is what the cache is for.
    const fresh = Date.now() - (this.localCheckedAt[vendor.id] ?? 0) < A_MINUTE && (cached?.reachable ?? false);
    if (cached !== undefined && fresh && this.localProbedEndpoints[vendor.id] === wanted) {
      return cached;
    }

    this.localCheckedAt[vendor.id] = Date.now();
    this.localProbedEndpoints[vendor.id] = wanted;
    const engine = wanted.length > 0
      ? await probeEngine(wanted)
      : await discoverEngine(undefined, undefined, () => this.windowsSideOnce());
    // The endpoint may have changed WHILE this probe was in flight; the answer then belongs to a
    // configuration nobody is looking at any more, and showing it would be worse than showing
    // nothing. The next repaint probes the current one.
    const current = this.vendorsHere()
      .find((v) => v.id === vendor.id);
    const currentWanted = current === undefined ? ''
      : current.baseUrl.length > 0 ? openAiBaseOf(current.baseUrl) : '';
    if (currentWanted !== wanted) {
      this.localCheckedAt[vendor.id] = 0;

      return cached;
    }
    this.localEngines[vendor.id] = engine;

    return engine;
  }

  /**
   * How old the snippet pasted into this workspace is.
   *
   * <p>The same four instruction files the SERVER reads for its conventions pass — a person pastes
   * into whichever one their AI reads, and there is no reason for the two halves of this product to
   * disagree about which those are.</p>
   *
   * <p>Only the workspace ROOT, and only files that exist. Walking a repository for a pasted block
   * would be a filesystem crawl on every repaint to answer a question about one paragraph.</p>
   */


  /**
   * The published list price of every model the vendors are currently set to.
   *
   * <p>Once a day: a price list does not move faster than that, and the two files are large —
   * OpenRouter answered with 419 models and LiteLLM with 3408 entries when this was written. Only
   * the models actually in use are kept, so the panel carries a handful of numbers rather than a
   * catalogue.</p>
   *
   * <p>Both fail silently to an empty table. A machine with no network shows the same panel it
   * always showed, with dashes where the prices would be — which is exactly what it showed before
   * this existed.</p>
   */
  /**
   * The two public lists, fetched at most once a day — the window's shared book (`priceBook.ts`), so the
   * settings file an `api` row's price crosses in reads the same tables. A fetch that brought new tables
   * is passed on, so that file is rewritten with the prices it could not carry before.
   */
  private async refreshPriceTables(): Promise<void> {
    if (await PRICE_BOOK.refresh()) {
      this.pricesRefreshed?.();
    }
  }

  /** The Models cards' prices, from the price service, after the same refresh the tabs' prices wait for. */
  private async cardPrices(rows: readonly Vendor[]): Promise<Readonly<Record<string, ModelPrice>>> {
    await this.refreshPriceTables();

    return cardPrices(rows, (model, baseUrl) => PRICE_BOOK.priceOf(model, baseUrl));
  }

  private async modelPrices(vendors: readonly Vendor[], ledger: readonly string[] = []): Promise<Record<string, ModelPrice>> {
    await this.refreshPriceTables();

    // THE MODELS OF BOTH HALVES OF THE PAGE. A reviewer row selects one; a chat is switched between
    // model PRESETS, which select their own - and this map used to hold only the first kind, so a
    // chat card read "no rate set for this model" for a model the published table prices perfectly
    // well. The two lists are asked the same question and answered from the same table.
    // (CodeRabbit, PR #209.) And the models a ledger names, each once, for a tab that prices each line by its own.
    const presets = chatModelsAndPresets();
    const wanted = [...new Set([...vendors.map((one) => one.model), ...presets.map((one) => one.model), ...ledger])];
    // An empty model is "the CLI's default" — we do not know which model that is, so the book does not
    // guess and answers nothing for it.
    const priced = (model: string, baseUrl = ''): (readonly [string, ModelPrice])[] => {
      const price = PRICE_BOOK.priceOf(model, baseUrl);

      return price === undefined ? [] : [[model, price]];
    };

    return {
      ...Object.fromEntries(wanted.flatMap((model) => priced(model))),
      // An `api` row is billed by the endpoint it names, so ITS model is priced on that route (S3.7b) —
      // xAI's own rate for grok on api.x.ai, not OpenRouter's resale price. Spread last, so the routed
      // price is the one its card shows.
      ...Object.fromEntries(vendors.filter((one) => billedRoute(one).length > 0).flatMap((one) => priced(one.model, billedRoute(one)))),
    };
  }

  /**
   * Clear one vendor's recorded runs from the spending chart, after asking.
   *
   * <p><b>A watermark, never a rewrite of the ledger.</b> The server appends to `usage.jsonl` while
   * this panel is open, so filtering that file and writing it back would race a round finishing
   * mid-write — and a spending record is exactly the kind of file that must not lose rows to a UI
   * action. What is stored here is "ignore anything this vendor recorded at or before this instant".
   * Nothing is destroyed, the ledger stays the server's, and the row returns the next time the
   * vendor runs because that entry's timestamp is later.</p>
   *
   * <p>Modal, because it is not reversible from the panel and the number it clears is the only
   * record of what a month cost.</p>
   */
  async forgetUsage(provider: string): Promise<void> {
    const forget = 'Forget';
    const answer = await notifyAndAsk({
      as: 'warning',
      class: 'confirmation',
      source: 'spending',
      code: 'forget-vendor-spending',
      subject: provider,
      modal: true,
      title: `Clear ${provider}'s recorded runs from the spending chart?`,
      detail: 'The chart stops counting what this vendor has recorded so far. Nothing is deleted from '
        + 'the ledger on disk, and the row comes back the next time this vendor runs.',
      action: forget,
    });
    if (answer !== forget) {
      return;
    }

    const marks = { ...this.forgottenBefore(), [provider]: new Date().toISOString() };
    await this.context.globalState.update('coai.usageForgottenBefore', marks);
    await this.render();
  }

  /**
   * The ledger minus what has been forgotten.
   *
   * <p>Applied on READ so the file is never touched: an entry recorded at or before a vendor's
   * watermark is not counted, and everything after it is. That is what makes the row come back on
   * its own — there is no state to reset, only a timestamp the next run is later than.</p>
   */
  private remembered(entries: readonly UsageEntry[]): UsageEntry[] {
    const marks = this.forgottenBefore();

    return entries.filter((e) => {
      const mark = marks[e.provider];

      return mark === undefined || e.utc > mark;
    });
  }

  /** Per vendor, the instant before which its recorded runs are not counted. */
  private forgottenBefore(): Record<string, string> {
    return this.context.globalState.get<Record<string, string>>('coai.usageForgottenBefore') ?? {};
  }

  /**
   * Clear one CHAT row from the spending chart, after asking.
   *
   * <p>The reviewers' watermark, keyed differently because the row is: a chat row is a vendor AND a
   * model (`ChatSpendRow`), so forgetting <em>codex · gpt-5.4</em> must leave <em>codex · gpt-5.5</em>
   * alone — they are two rows on the page and a person pressing ✕ is pointing at one of them.</p>
   *
   * <p>A SECOND map beside `coai.usageForgottenBefore`, never a change to it: the two halves of the
   * page are two ledgers, and nothing about one makes a state of the other wrong.</p>
   */
  async forgetChatUsage(provider: string, model: string): Promise<void> {
    const named = model.length > 0 ? `${provider} · ${model}` : provider;
    const forget = 'Forget';
    const answer = await notifyAndAsk({
      as: 'warning',
      class: 'confirmation',
      source: 'spending',
      code: 'forget-chat-spending',
      subject: named,
      modal: true,
      title: `Clear ${named}'s recorded chat from the spending chart?`,
      detail: 'The chart stops counting what this model has recorded so far. Nothing is deleted from '
        + 'the ledger on disk, and the row comes back the next time this model answers.',
      action: forget,
    });
    if (answer !== forget) {
      return;
    }

    const marks = { ...this.chatForgottenBefore(), [chatForgetKey(provider, model)]: new Date().toISOString() };
    await this.context.globalState.update('coai.chatUsageForgottenBefore', marks);
    await this.render();
  }

  /** Per vendor-and-model pair, the instant before which its recorded chat is not counted. */
  private chatForgottenBefore(): Record<string, string> {
    return this.context.globalState.get<Record<string, string>>('coai.chatUsageForgottenBefore') ?? {};
  }

  /**
   * Both chat ledgers, minus what has been forgotten.
   *
   * <p>The filter is applied HERE, on the way out, for the reason `remembered()` gives about the
   * reviewers' one: the writer appends while this panel is open, so filtering a file and writing it
   * back would race a turn finishing mid-write. The caches below hold what the FILE said; what is
   * forgotten is a question about the marks, and it is asked on every render — so a mark written a
   * moment ago takes effect on the next paint whether or not the lines came from a cache.</p>
   */
  private async chatLedgers(): Promise<ChatLedgers> {
    const marks = this.chatForgottenBefore();
    // An old line names a PRESET id, a line written since the move names a ROW id (E4.6a): both resolve to their vendor.
    const vendorOf = vendorOfPreset(chatModelsAndPresets());

    return {
      turns: rememberedChat(await this.chatLines(), marks, vendorOf),
      doors: rememberedChat(await this.doorLines(), marks, vendorOf),
      vendorOf,
    };
  }

  /**
   * What each reviewer's CLI is, and what its vendor publishes.
   *
   * <p>Cached for half an hour, like the server's own update check and for the same reason: the
   * panel repaints whenever anything changes, and an uncached read would spawn one process and open
   * one connection PER VENDOR every time. Pressing the button clears the cache, so "I just
   * updated it" is answered immediately rather than in twenty minutes.</p>
   *
   * <p>Nothing here can fail loudly. A CLI that is not installed, a machine with no network, a
   * vendor with no official version source — each leaves its entry empty, and an empty entry is a
   * grey button. Guessing would be worse: a button that lights up because a fetch failed is a
   * button that lies.</p>
   */
  private async vendorCliStatus(vendors: readonly Vendor[]): Promise<Record<string, CliStatus>> {
    const HALF_AN_HOUR = 30 * 60 * 1000;
    if (Date.now() - this.cliCheckedAt < HALF_AN_HOUR) {
      return this.cliStatus;
    }
    this.cliCheckedAt = Date.now();

    const entries = await Promise.all(vendors.map(async (vendor) => [vendor.id, await this.oneCliStatus(vendor)] as const));
    this.cliStatus = Object.fromEntries(entries);
    // What the chat ledger names as the version a turn ran under — this answer, remembered, so a turn never spawns one.
    rememberCliStatus(this.cliStatus);

    return this.cliStatus;
  }

  private async oneCliStatus(vendor: Vendor): Promise<CliStatus> {
    const source = versionSourceFor(vendor.runtime, hostPlatform(), process.arch === 'arm64' ? 'arm64' : 'x64');

    const [installed, latest] = await Promise.all([
      this.installedCliVersion(vendor),
      source === undefined ? Promise.resolve('') : latestCliVersion(source),
    ]);

    return { installed, latest };
  }

  /**
   * What the binary on this machine says when asked.
   *
   * <p>The vendor's CLI path wins over the bare name, exactly as the ▶ and ⤓ buttons do: the whole
   * point of that field is that PATH could not answer, and asking the wrong binary its version
   * would report a number for software the reviews do not run.</p>
   */
  private async installedCliVersion(vendor: Vendor): Promise<string> {
    const executable = executableFor(vendor);
    if (executable.length === 0) {
      return '';
    }

    // On Windows the answer is usually `codex.cmd`, so the candidates are tried in order and the
    // first that ANSWERS wins. A name that does not exist fails immediately with ENOENT, so this
    // costs nothing when the first one is right.
    for (const candidate of versionProbeCandidates(executable, hostPlatform())) {
      const version = await askVersion(candidate);
      if (version.length > 0) {
        return version;
      }
    }

    return '';
  }

  /**
   * A vendor's own CLI, in a terminal, with its usage command typed and waiting.
   *
   * <p>Typed rather than sent: pressing Enter is the person's decision, and a slash command
   * pushed into a TUI that has not finished starting is a line of stray text. This is also where
   * a CLI gets signed in — the gemini reviewer that failed every round on this machine failed
   * because its CLI had never authenticated headlessly, and the panel offered nowhere to fix
   * that.</p>
   */
  private async runVendor(id: string): Promise<void> {
    const vendor = this.vendorsHere().find((v) => v.id === id);
    if (vendor === undefined) {
      return;
    }

    // `env` is how a CLI with no model flag gets the row's model — Vibe reads it from VIBE_ACTIVE_MODEL (D10). Set on
    // the terminal rather than typed, because the shell may be PowerShell, cmd or bash and each spells it differently.
    const { command, usageCommand, note, env } = vendorTerminal(vendor);
    const terminal = vscode.window.createTerminal({ name: `coai · ${vendor.id}`, env: { ...env } });
    terminal.show();
    if (note.length > 0) {
      void notify({
        as: 'information',
        class: 'outcome',
        source: 'vendorTerminal',
        code: 'vendor-terminal-note',
        subject: vendor.id,
        title: note,
      });
    }
    terminal.sendText(command, true);
    if (usageCommand.length > 0) {
      terminal.sendText(usageCommand, false);
    }
  }

  /**
   * The CLI a reviewer needs, in a terminal with the command typed and waiting.
   *
   * <p>Typed rather than sent, for the same reason the ▶ button does it: installing something
   * globally is the person's decision, and a command pushed into a shell that has not finished
   * starting is a line of stray text.</p>
   *
   * <p>The shell decides which prerequisite is shown, because that is the only part where
   * PowerShell and bash differ — `npm install -g` is identical in both. A CLI that npm does not
   * publish gets its documentation opened instead of a command that would fail.</p>
   */
  private async installVendorCli(id: string): Promise<void> {
    await this.openCliTerminal(id, 'install', vendorInstall);
  }

  /**
   * The vendor's own update command, in a terminal, typed and waiting.
   *
   * <p>Not always the install command: `claude update`, `agy update` and — from codex 0.126.0 —
   * `codex update` update themselves, while gemini and an older codex are installed again. Which is
   * which is in `vendorUpdate`, verified per vendor: `agy update` and `codex update` were both
   * written down as not existing because a help listing seemed to say so, and both exist. The
   * version comes from the same probe the ⟳ colour was drawn from ({@link updateFor}).</p>
   */
  private async updateVendorCli(id: string): Promise<void> {
    await this.openCliTerminal(id, 'update', updateFor(this.cliStatus));
  }

  private async openCliTerminal(
    id: string,
    verb: 'install' | 'update',
    commandFor: (vendor: Vendor, platform: Platform, host: HostKind) => VendorInstall,
  ): Promise<void> {
    const vendor = this.vendorsHere().find((v) => v.id === id);
    if (vendor === undefined) {
      return;
    }

    // The extension HOST's platform, which is the one that matters here: the terminal this opens
    // runs on this side, so a WSL window wants the linux instructions. `hostSide.ts` is where that
    // doctrine and its narrowing now live, in one place — this used to be one of three copies.
    // WSL is a Linux host to the extension, and Vibe's note differs between WSL2, WSL1 and a native Linux box (DL1 of
    // the "kimi and vibe on linux" plan): the host kind is asked of this window once (`hostKindHere`) and `commandFor`
    // REQUIRES it, so a dropped argument is a compile error rather than the native-Linux note shown on WSL.
    const install = commandFor(vendor, hostPlatform(), await this.hostKindHere);
    if (install.command.length === 0) {
      const open = 'Open the instructions';
      const choice = await notifyAndAsk({
        as: 'information',
        class: 'offer',
        source: 'vendorInstall',
        code: 'no-install-command-for-this-vendor',
        subject: vendor.id,
        title: install.note,
        action: open,
      });
      if (choice === open) {
        await vscode.env.openExternal(vscode.Uri.parse(install.docs));
      }
      return;
    }

    const terminal = vscode.window.createTerminal({ name: `coai · ${verb} ${vendor.id}` });
    terminal.show();
    if (install.note.length > 0) {
      void notify({
        as: 'information',
        class: 'outcome',
        source: 'vendorInstall',
        code: 'vendor-install-note',
        subject: vendor.id,
        title: install.note,
      });
    }

    // Both lines are typed, newest last, so the prompt holds the install command itself: a machine
    // that already has node needs only that one, and a machine that does not can scroll up one.
    if (install.prerequisite.length > 0) {
      terminal.sendText(`# first time on this machine? ${install.prerequisite}`, false);
      terminal.sendText('', true);
    }

    terminal.sendText(install.command, false);
  }

  /**
   * One setting, written globally.
   * <p>Global rather than workspace: the vendors you review with and the language you read in are
   * properties of YOU, not of one checkout — and a workspace write would surprise anyone whose
   * `.vscode/settings.json` is in git.</p>
   */
  /**
   * One changed control, written where it is kept.
   *
   * <p>The routing is {@link settingWrite}, decided without `vscode` so it can be tested; this
   * method is the three writes it names. Nothing here may fall through: a role-keyed setting once
   * travelled in the vendor slot, so the provider hunted for a vendor called `Architecture`, wrote
   * the vendor list back unchanged, and `coai.rounds` was never written at all — which read, from
   * the panel, as a number that would not stick.</p>
   */
  /**
   * Put one write on the queue, and keep the queue usable whatever it does.
   *
   * <p>The work runs on both settle paths of the promise before it, and its own rejection is
   * swallowed here — a chain left rejected would never write another setting and would take
   * `render`'s `await` down with it, so a single failed update would freeze the panel for the life
   * of the window. A failure has already been reported to the person by {@link save}, which is the
   * only place that knows what could not be written.</p>
   */
  private enqueue(work: () => Promise<void>): void {
    this.writes.enqueue(work);
  }

  /**
   * The page reporting that a control gained or lost focus.
   *
   * <p>Losing it renders at once: a paint withheld while the person was typing has been waiting for
   * exactly this, and `render` awaits the write queue first, so the paint it produces carries what
   * was typed rather than what it replaced.</p>
   */
  /**
   * What this panel DISCOVERED, left where the chat command can read it.
   *
   * <p>Three of the four model sources are fetched — the `codex` and `agy` CLIs' own lists and a
   * Team server's allowlist — and every fetch happens here. The command cannot repeat them to open a
   * tab, so without this it builds its catalog empty and a model chosen in the chat section resolves
   * to nothing, opening the conversation on the row's own model instead.</p>
   *
   * <p><b>Written only when it CHANGED.</b> A render happens for reasons that have nothing to do
   * with discovery — a usage tick, a question arriving, any setting written in any window — and
   * awaiting a serialisation of every discovered model and every Team catalog before each repaint is
   * disk churn in front of the paint. Compared as text, which is what is stored anyway. (gemini and
   * codex, the code round.)</p>
   *
   * <p>And it never takes the panel down with it: a store that cannot be written is a chat that
   * resolves models the older way, not a sidebar that fails to render.</p>
   */
  private async rememberDiscovery(state: PanelState): Promise<void> {
    const discovered = {
      codex: state.codexModels,
      agy: state.agyModels,
      // The chat resolves its Claude list from this snapshot, so the probe rides in it. Without it
      // the picker offered every curated alias as though each had been confirmed, one surface away
      // from the panel saying which had.
      claude: state.claudeProbe,
      catalogs: Object.fromEntries(
        (state.teamServers ?? []).flatMap((one) =>
          (one.catalog === undefined ? [] : [[one.server.id, { ...one.catalog, url: one.server.url }]])),
      ),
    };
    const written = JSON.stringify(discovered);
    if (written === this.discoveryWritten) {
      return;
    }
    try {
      await this.context.globalState.update(DISCOVERY_KEY, discovered);
      this.discoveryWritten = written;
    } catch (error) {
      // SAID once, not swallowed and not repeated. Nobody can act on the write itself, but the
      // consequence is worth a sentence: the section goes on offering models the chat command will
      // not find, so a conversation can open on a different model from the one on screen. Once per
      // session, because a render happens every few seconds and a warning per render is a warning
      // nobody reads. Retrying continues — the next render tries again. (CodeRabbit, PR #196.)
      console.error('coai: the discovered model lists could not be stored', error);
      if (!this.discoveryWarned) {
        this.discoveryWarned = true;
        void notify({
          as: 'warning',
          class: 'failure',
          source: 'modelDiscovery',
          code: 'discovered-models-not-stored',
          title: 'ConnectOtherAIs could not store the discovered model lists, so a chat may open on the model'
            + ' its reviewer row is set to rather than the one chosen in Settings.',
          detail: asText(error),
        });
      }
    }
  }

  /** The typed write being stored, which a refusal of it reads (`snapBack`) — `typedWrite.ts`. */
  private readonly typedWrites = new TypedWrites<SurfaceSlot>();

  private write(message: SettingMessage, from: SurfaceSlot): Promise<void> {
    return this.typedWrites.run(message, from, () => this.store(message, from));
  }

  private async store(message: SettingMessage, from: SurfaceSlot): Promise<void> {
    const write = settingWrite(message);
    if (write === undefined) {
      return;
    }

    // The consultant's prompt is a FILE, not a setting — see `saveConsultPrompt`. Intercepted here
    // rather than inside the plain case, because everything below this line is about configuration.
    if (write.kind === 'plain' && write.key === 'consultPrompt') {
      await this.consultPrompt.saveConsultPrompt(write.value);
      return;
    }

    const config = vscode.workspace.getConfiguration('coai');
    // The Question consultant's rows and prompt boxes ride the CALLER slot (a row id, a prompt id) and are not
    // consultants: handed to their own host before the case below would merge them into `consultants`.
    if (write.kind === 'caller' && isQconsultCallerKey(write.key)) {
      await this.qconsult.write(write.key, write.caller, write.value, this.qconsultHooks(config, (key, value) => this.saveWrite(config, key, value, write, from), from));
      return;
    }
    switch (write.kind) {
      case 'vendor': {
        // Text typed into the OTHER side's CLI-path box and spelled for this side's OS — or any, while this side keeps its
        // own settings: refused beside the box (E4.1; E4's own review, item 1).
        if (await this.refusedBesideTheBox(write, from, config)) {
          return;
        }
        // Refused BEFORE it is saved: a prompt past 8 KiB, an effort the runtime refuses, the last
        // model of a review stage switched off (catalogWriteRules.ts; the "one model catalog" plan E3.2). The control
        // snaps back and the person is told why.
        const refused = rowWriteRefusal(this.vendorsHere(), write.vendor, write.key, write.value,
          this.providersCache.reported[write.vendor]?.api?.capabilities.effortLevels ?? []);
        if (refused.length > 0) {
          reportRefusal(this.context, 'vendors', new Error(refused));
          await afterTheWrite(() => this.snapBack(from))();
          return;
        }
        if (isApiSettingKey(write.key)) {
          await this.writeApiSetting(config, write, from);
          return;
        }
        // `pinnedDocument` FIRST, so the spread below can still override it: changing the document
        // box writes that box, and changing the PLAN box also records what the document switch was
        // silently meaning until now. Otherwise unticking `plan` on a local reviewer would take its
        // document rounds away as an invisible side effect — and ticking it would hand them over.
        // (Ux finding, plan 5's plan round.)
        const vendors = vendorsFrom(this.read(config)('vendors')).map((v) =>
          v.id === write.vendor
            // A CLI-path box is saved per side: this side's mirrored (the "paths per side" plan E3.2), the other side's
            // box (`executablePath.<family>`, E4.1) into that side's member alone.
            ? { ...v, ...pinnedDocument(v, write.key), ...vendorFieldWrite(v, write.key, write.value, hostFamily()) }
            : v,
        );
        await this.saveWrite(config, 'vendors', vendors, write, from);
        return;
      }
      case 'role': {
        // A record, merged rather than replaced: writing one role's number must not drop the other
        // three, and the stored object is what every other role reads on the next repaint.
        const current = config.get<Record<string, unknown>>(write.key) ?? {};
        await this.saveWrite(config, write.key, roleRecordUpdate(current, write.role, write.value), write, from);
        return;
      }
      case 'caller': {
        // A caller's pick of a catalog row is the one consultant control a page draws (`consultantPicks.ts`); a key
        // no page posts writes nothing.
        if (write.key === 'consultantRow') {
          await saveOrSnapBack(() => this.savePick(write.caller, String(write.value ?? ''), write.position ?? 0), afterTheWrite(() => this.snapBack(from)), write.value, write.control);
        }
        return;
      }
      case 'plain': {
        // A setting that INVALIDATES another is cleared BEFORE it, not after. One case today, and it
        // is the chat pair: `chatModelName` names one of `chatModel`'s models, so choosing a
        // different provider leaves it holding the previous one's — a value the panel would strand
        // in its select while the conversation quietly opened on the row's own model instead. The
        // order matters for the crash in between: cleared first, an extension host killed mid-write
        // leaves a provider with no model, which is a state the pair has a meaning for. Written
        // first, it would leave the NEW provider paired with the OLD provider's model. (codex.)
        // A refused box or dropdown snaps back and stops there — `writePlain` holds that order, run by its tests.
        await writePlain(write.key, write.value, clearedByWriting(write.key), {
          save: (key, value) => this.save(config, key, value),
          repaint: afterTheWrite(() => this.snapBack(from)),
          follow: () => this.followPlain(config, write.key, write.value),
        }, write.control);
        return;
      }
      default: {
        // Every kind is handled, and the compiler is what says so.
        const unhandled: never = write;
        return unhandled;
      }
    }
  }

  /**
   * Carry the Team-server sign-ins across the switch, so neither direction signs anybody out.
   *
   * <p>Symmetric, and the same idea as {@link seedIfEmpty} one layer over: turning the switch ON
   * copies the shared record into this side's, so this side keeps the session it had and only
   * DIVERGES when somebody signs in again; turning it OFF promotes this side's record to the shared
   * one when there is none, so the side that merged the sides is the one whose account they share.
   * Never overwrites — a record that already exists is a decision somebody made.</p>
   *
   * <p>The other sides need nothing here. Their tokens now disagree with the intent that applies to
   * them, and `reconcile` re-mints them as the shared account on their next refresh — which is what
   * stops a WSL window from quietly going on reviewing as the account it happened to hold. Both
   * directions were raised on the plan round.</p>
   */
  private async carryTeamLogins(perSide: boolean): Promise<void> {
    const side = this.sideKeyHere();
    const state = this.context.globalState;
    for (const server of this.teamServers(vscode.workspace.getConfiguration('coai'))) {
      const from = signedInKey(server.id, perSide ? '' : side);
      const to = signedInKey(server.id, perSide ? side : '');
      const carried = state.get<SignedIn>(from);
      // Turning sharing ON (perSide false) OVERWRITES the shared record. Guarding it the way the
      // other direction is guarded was a defect: the shared record is never cleared, so it almost
      // always holds an older account — the promotion would be skipped, that stale account would
      // become everybody's intent, and this side would then have its live session replaced by one
      // it had left behind. Caught on the code round. The other direction keeps its guard: seeding
      // a side that already has a record would discard a decision somebody made.
      if (carried !== undefined && (!perSide || state.get<SignedIn>(to) === undefined)) {
        await state.update(to, carried);
      }

      // The SIGN-OUT travels with the sign-in, and forgetting it was a hole: sign out with the sides
      // shared, separate them before another side has refreshed, and that side finds a token, no
      // intent — and no revocation in its new scope. So it keeps a session the person ended. An
      // intent that was NOT carried is exactly the case where this matters. Raised on the second
      // code round.
      const stamped = state.get<number>(revokedKey(server.id, perSide ? '' : side));
      if (stamped !== undefined && state.get<number>(revokedKey(server.id, perSide ? side : '')) === undefined) {
        await state.update(revokedKey(server.id, perSide ? side : ''), stamped);
      }
    }
  }

  /**
   * What removing a Team server's reviewers does NOT reach: the server list is shared, the reviewer rows are this
   * side's, and another side's own settings live in another window's extension host. Said rather than implied.
   */
  private onThisSideOnly(config: vscode.WorkspaceConfiguration): string {
    return this.perSide(config)
      ? ' The reviewers are removed on this side only: another side that keeps its own settings keeps its reviewers for this server until they are removed there.'
      : '';
  }

  /**
   * A value typed into the OTHER side's CLI-path box that is spelled for this side's OS (`cliPathRefusal`): kept with its
   * reason and drawn beside the box by the repaint, never a toast (the "paths per side" plan E4.1). Every write of the
   * other side's box is refused while this side keeps its own settings: it would land in this side's own `vendors`, which
   * the other side never reads (E4's own review, item 1). Any write of a CLI-path box that is not refused forgets that
   * box's refusal. True when the write was refused.
   */
  private async refusedBesideTheBox(write: Extract<SettingWrite, { kind: 'vendor' }>, from: SurfaceSlot, config: vscode.WorkspaceConfiguration): Promise<boolean> {
    const family = cliBoxFamily(write.key, hostFamily());
    if (family === undefined) {
      return false;
    }
    const box = cliBoxKey(write.vendor, family);
    const reason = cliPathRefusal(write.key, write.value, hostFamily(), writesTheOverlay(config, 'vendors'));
    this.typedRefusals = reason.length === 0 ? withoutRefusal(this.typedRefusals, box) : withRefusal(this.typedRefusals, box, { typed: String(write.value), reason });
    if (reason.length > 0) {
      await afterTheWrite(() => this.snapBack(from))();
    }

    return reason.length > 0;
  }

  /** This window's side as the side registry records it — the one activation stamps (`sideHereOf`). */
  private sideHere(): SideHere {
    return sideHereOf(thisSide(this.context.globalStorageUri), process.platform);
  }

  /** What a workspace sets for When the rounds run out that this side's choice does not override — the gate section names it. */
  private workspacePolicy(config: vscode.WorkspaceConfiguration): OnExhausted | undefined {
    const overlay = this.perSide(config) ? readOverlay(this.context.globalState, thisSide(this.context.globalStorageUri)) : {};

    return workspacePolicyOf(config.inspect('onExhausted') ?? {}, 'onExhausted' in overlay);
  }

  /** Whether this side keeps its own settings. Shared by every side, deliberately: one switch. */
  private perSide(config: vscode.WorkspaceConfiguration): boolean {
    return config.get<boolean>('perSideSettings') === true;
  }

  /**
   * How this side reads a setting: its own value first, the shared one otherwise.
   *
   * <p>One accessor, because a read that goes around it is a setting that silently stays shared —
   * and the person who set a different proxy on one side would find out when a review ran against
   * the wrong company's server.</p>
   *
   * <p>The rule was right and the ACCESSOR was private, which is not the same thing: the chat and the
   * settings file handed to `coai-mcp` went around it because they could not reach it. The decision
   * now lives in `sideSettings.sideConfigReader`, where all three call it, and this method is the
   * panel's way in rather than the only implementation.</p>
   */
  private read(config: vscode.WorkspaceConfiguration): ConfigReader {
    return readerFor(this.context, config);
  }

  /**
   * The configured reviewer ids — the ONE list every view colours from.
   *
   * <p>Public because the rounds-log page is rendered outside this class and must not infer its own
   * list from the rounds it happens to hold: two lists differing by a single name are two different
   * colour assignments for the same vendor. See `vendorColour.ts`.</p>
   */
  /**
   * The key names this side's vault holds, as coai-mcp last reported them — `undefined` until it has answered, which
   * an import's confirmation says rather than reading as an empty vault (the "one model catalog" plan E1.5).
   */
  vaultKeyNames(): readonly string[] | undefined {
    return this.providersCache.answered ? this.providersCache.notes.vaultKeys : undefined;
  }

  vendorIds(): readonly string[] {
    return this.vendorsHere().map((v) => v.id);
  }

  /** The vendors as THIS side has them. */
  private vendorsHere(): readonly Vendor[] {
    return vendorsFrom(this.read(vscode.workspace.getConfiguration('coai'))('vendors'));
  }

  /**
   * One of an `api` row's per-model settings (S3.8), measured against what coai-mcp last REPORTED for the
   * row: a value equal to the calibrated default is stored as nothing, so the row keeps following the next
   * calibration, and a value the module does not take is not stored at all — the control snaps back to what
   * is stored rather than keeping a choice nothing will honour.
   */
  private async writeApiSetting(config: vscode.WorkspaceConfiguration, write: Extract<SettingWrite, { kind: 'vendor' }>, from: SurfaceSlot): Promise<void> {
    if (!isApiSettingKey(write.key)) {
      return;
    }
    const key = write.key;
    const report = this.providersCache.reported[write.vendor]?.api;
    const vendors = vendorsFrom(this.read(config)('vendors'));
    const changed = vendors.map((v) => (v.id === write.vendor ? withApiSetting(v, key, write.value, report) : v));
    if (changed.includes(undefined)) {
      // STARTED, never awaited: this runs inside the write queue, and the repaint waits for that queue —
      // awaited here it was a wait on itself that froze every later write (plan F9, the #561 shape).
      await afterTheWrite(() => this.snapBack(from))();
      return;
    }
    await this.saveWrite(config, 'vendors', changed, write, from);
  }

  /** "Reset to calibrated default" on an `api` card: the row's own value for ONE setting is taken away (S3.8). */
  private async resetApiSetting(id: string | undefined, from: SurfaceSlot): Promise<void> {
    const target = resetTarget(id);
    if (target === undefined) {
      return;
    }
    const config = vscode.workspace.getConfiguration('coai');
    const vendors = vendorsFrom(this.read(config)('vendors'));
    const cleared = vendors.map((v) => (v.id === target.vendor ? withoutApiSetting(v, target.key) : v));
    await this.saveWrite(config, 'vendors', cleared, { kind: 'vendor', key: target.key, value: undefined, vendor: target.vendor }, from);
  }

  /**
   * Writes one setting, and SAYS SO when VS Code refuses.
   *
   * <p>Every write used to be a bare `await config.update(...)` reached through `void this.write(…)`,
   * so a rejection went nowhere at all. That is half of the bug the operator reported as "the
   * checkboxes come unticked": the three gate switches were never declared in
   * `contributes.configuration`, VS Code will not persist a key it does not know, and the refusal
   * was swallowed — the box lit up, nothing was saved, and nothing said a word. The declaration is
   * the fix; this is what makes the NEXT one loud instead of silent.</p>
   *
   * <p>The NEXT one arrived on 2026-09-14 and was not a missing declaration at all: the keys were
   * declared, and the WINDOW had not caught up with the update that declared them. That is why the
   * catch is here rather than inside `saveSetting` — and why what it reports is
   * {@link reportRefusal}, which offers the reload instead of describing the failure.</p>
   */
  /** One composite setting's save, snapping a refused box or dropdown back — `saveOrSnapBack` decides. */
  private async saveWrite(config: vscode.WorkspaceConfiguration, key: string, stored: unknown, write: SettingWrite, from: SurfaceSlot): Promise<void> {
    await saveOrSnapBack(() => this.save(config, key, stored), afterTheWrite(() => this.snapBack(from)), write.value, write.control);
  }

  /**
   * Repaints the WHOLE page from what is stored, after a refused write.
   *
   * <p>The paint key is cleared first, because nothing stored changed: the key a render computes equals the
   * one already painted, so it would post only the live regions and leave the control on the refused
   * choice — which is how PR #561's snap-back painted nothing. A paint withheld while a control has focus
   * is not recorded, so the render after focus leaves still paints.</p>
   */
  private snapBack(from: SurfaceSlot): Promise<void> {
    // Somebody's typed words, refused, are said and never painted over (`typedWrite.ts`); a dropdown goes back to what is stored.
    return snapBackAfter(this.typedWrites, from, () => this.render());
  }

  /** What the Question consultant's host is handed for one write or one button: the side-aware reader, the rows, how to store and refuse. */
  private qconsultHooks(config: vscode.WorkspaceConfiguration, save: (key: string, value: unknown) => Promise<void>, from: SurfaceSlot): QconsultWriteHooks {
    return {
      read: this.read(config),
      vendors: vendorsFrom(this.read(config)('vendors')),
      save,
      snapBack: afterTheWrite(() => this.snapBack(from)),
      // A folder typed into the other side's box and refused is drawn beside the box by the next paint (E4.2).
      besideTheBox: (box, refusal) => {
        this.typedRefusals = refusal === undefined ? withoutRefusal(this.typedRefusals, box) : withRefusal(this.typedRefusals, box, refusal);
      },
      // A key saved into this side's own settings is one the other side never reads: its typed box is refused (E4's own review, item 1).
      keptHere: (key) => writesTheOverlay(config, key),
    };
  }

  /** A Question consultant button: stored through the same queue and refusal path as every setting, then repainted. */
  private async runQconsult(command: string, id: string, from: SurfaceSlot): Promise<void> {
    if (!isQconsultCommand(command)) {
      return;
    }
    const config = vscode.workspace.getConfiguration('coai');
    await this.qconsult.run(command, id, this.qconsultHooks(config, async (key, value) => {
      await this.save(config, key, value);
    }, from));
    await this.render();
  }

  /** What follows a plain write that stands. */
  private async followPlain(config: vscode.WorkspaceConfiguration, key: string, value: unknown): Promise<void> {
    // Turning the per-side switch ON seeds this side with what it reads today, so nothing
    // changes until something is edited. An empty overlay looks identical - until the first
    // shared edit on another side silently changes this one, which is the surprise this feature
    // exists to remove. Idempotent, so switching off and on again keeps what was configured.
    if (key === 'perSideSettings' && value === true) {
      await seedIfEmpty(
        this.context.globalState,
        thisSide(this.context.globalStorageUri),
        // What this side reads TODAY — through the door, so a workspace's `vendors` is not copied into it.
        userLayer(config));
    }
    if (key === 'perSideSettings') {
      await this.carryTeamLogins(value === true);
    }
  }

  private async save(config: vscode.WorkspaceConfiguration, key: string, value: unknown): Promise<boolean> {
    // The per-side branch moved to `sideConfig.saveSetting` when the roles page needed it too. A
    // second copy of "which layer does this belong in" is how the roles page came to write a per-side
    // setting globally. The REPORT stayed with the callers, because only a caller knows whether a
    // notification or a banner is the right surface — this panel has no banner, so it is the toast.
    // A consultant or question row is folded through the catalog first (the "one model catalog" plan E1.4): an edit
    // of an entry that refers to a catalog row rewrites that row, so the panel never forks or orphans one.
    // The rows are saved FIRST, so a refusal between the two leaves a row nobody refers to yet. A catalog key is
    // read and written in ONE turn of the catalog, so a migration never reads it half-saved (PR #681's code round).
    try {
      const write = (): Promise<void> => this.foldAndWrite(config, key, value);
      await (MIGRATION_TRIGGERS.includes(key) ? inCatalogTurn(write) : write());
      this.backup.keySaved(key);

      return true;
    } catch (error: unknown) {
      reportRefusal(this.context, key, error);
      return false;
    }
  }

  /**
   * An edit of the review roles from the Settings page's Roles & prompts (the "one model catalog" plan E4.3), into the one queue
   * the Review roles tab uses too. A role's switch is ONE switch here: once the catalog's `active` has landed — through
   * every refusal the roles have — the panel's `roleEnabled` follows it (`rolesSwitch.ts`), so a server of any version
   * reads the same answer.
   *
   * <p>The edit is guarded with the panel's switches too (E5.1b): the queue reads them when it applies the edit, so the
   * last role ON in a bucket — by both switches, as the page draws it — is refused here as it is disabled there.</p>
   */
  private async roleEdited(edit: unknown): Promise<void> {
    const command = roleEdit(edit);
    await queueRoleEdit(command, () => this.roleSwitches());
    if (command.kind === 'edit' && command.field === 'active') {
      const config = vscode.workspace.getConfiguration('coai');
      const next = roleSwitchFollows(roleRows(), command.id, command.value === true, this.roleSwitches());
      if (next !== undefined) {
        await this.save(config, 'roleEnabled', next);
      }
    }
  }

  /** The panel's own switch per role (`roleEnabled`), as this side has it now. */
  private roleSwitches(): Readonly<Record<string, boolean>> {
    return settingsFrom(this.read(vscode.workspace.getConfiguration('coai'))).roleEnabled;
  }

  /**
   * A caller's consultant picked on the Settings page (the "one model catalog" plan E4.2): a reference to a catalog row, read and
   * written in ONE catalog turn, and never through the fold — a pick moves which row a caller asks, and the fold would
   * read a caller re-pointed away from a row only it used as that row's removal. A refusal is said; the picker snaps back.
   */
  private async savePick(caller: string, rowId: string, position: number): Promise<boolean> {
    try {
      const refusal = await inCatalogTurn(() => pressConsultant({ kind: 'choose', caller, position, rowId }, this.pressPorts()));
      if (refusal.length > 0) {
        reportRefusal(this.context, 'consultants', new Error(refusal));
      }

      return refusal.length === 0;
    } catch (error: unknown) {
      reportRefusal(this.context, 'consultants', error);
      return false;
    }
  }

  /**
   * What a consultant press needs from this host (`consultantManyHost.ts`): the map and the rows as stored NOW — a migration may have
   * run since the message was posted — the write, this side's data folder for the health files, and the `also` memory.
   */
  private pressPorts(): PressPorts {
    const config = vscode.workspace.getConfiguration('coai');
    const read = this.read(config);

    return {
      stored: () => asRecord(read('consultants')),
      rows: () => vendorsFrom(read('vendors')),
      save: (value) => saveSetting(this.context, config, 'consultants', value),
      dataDir: () => coaiDataDir(),
      memory: {
        read: () => memoryFrom(this.context.globalState.get(ALSO_MEMORY_KEY)),
        write: (next) => Promise.resolve(this.context.globalState.update(ALSO_MEMORY_KEY, next)),
      },
    };
  }

  /** The last `also` written per caller, brought level with what is stored now (a list written by hand is guarded too). */
  private alsoMemory(stored: Readonly<Record<string, unknown>>): AlsoMemory {
    const known = memoryFrom(this.context.globalState.get(ALSO_MEMORY_KEY));
    const level = rememberedFrom(known, stored);
    if (level !== known) {
      void this.context.globalState.update(ALSO_MEMORY_KEY, level);
    }

    return level;
  }

  /** A press of Remove, Ask first or Put them back: refused with its sentence, or done in one catalog turn. */
  private async pressOnConsultant(command: string, id: string | undefined): Promise<void> {
    const press = pressFor(command, id);
    if (press === undefined) {
      return;
    }
    try {
      const refusal = await inCatalogTurn(() => pressConsultant(press, this.pressPorts()));
      if (refusal.length > 0) {
        reportRefusal(this.context, 'consultants', new Error(refusal));
      }
    } catch (error: unknown) {
      reportRefusal(this.context, 'consultants', error);
    }
  }

  /** The fold and its writes — the rows first, then the entry. */
  private async foldAndWrite(config: vscode.WorkspaceConfiguration, key: string, value: unknown): Promise<void> {
    const fold = foldedWrite(key, value, this.read(config));
    if (fold.vendors !== undefined) {
      await saveSetting(this.context, config, 'vendors', fold.vendors);
    }
    await saveSetting(this.context, config, key, fold.value);
  }

  /**
   * One control's click. Unknown names are ignored; KNOWN ones must all be handled, and the
   * compiler is what enforces that — see {@link PANEL_COMMANDS}.
   */
  private async run(command: string | undefined, id: string | undefined, from: SurfaceSlot): Promise<void> {
    if (!isPanelCommand(command)) {
      return;
    }

    switch (command) {
      case 'addVendor':
        await this.addVendor();
        break;
      case 'removeVendor':
        if (id !== undefined) {
          await this.removeVendor(id);
        }
        break;
      case 'runVendor':
        if (id !== undefined) {
          await this.runVendor(id);
        }
        break;
      case 'checkForUpdate':
        this.latestCheckedAt = 0;
        break;
      case 'restoreConsultPrompt':
        await this.consultPrompt.saveConsultPrompt('');
        break;
      case 'usageWindow':
        // The Team-server totals are cached per window (teamUsageCache.ts), so the new window's are simply not fresh yet
        // and the next refresh asks for them — nothing to expire.
        if (id !== undefined) {
          this.usageWindow = id as Window;
        }
        break;
      case 'customModel':
        if (id !== undefined) {
          await this.customModel(id, from);
        }
        break;
      case 'resetApiSetting':
        await this.resetApiSetting(id, from);
        break;
      case 'installVendorCli':
        if (id !== undefined) {
          await this.installVendorCli(id);
        }
        break;
      case 'updateVendorCli':
        if (id !== undefined) {
          this.cliCheckedAt = 0; // the button stops being green as soon as the version moves
          await this.updateVendorCli(id);
        }
        break;
      case 'fixWslNetwork':
        await this.fixWslNetwork();
        break;
      case 'reprobeLocal':
        // Clearing the cache is the whole action: the next render probes, because a probe that is
        // not fresh is not reused. Nothing else to do and nothing to await beyond the repaint.
        this.localCheckedAt = {};
        await this.render();
        break;
      case 'listEndpointModels':
        if (id !== undefined) {
          await this.listEndpointModels(id);
        }
        break;
      case 'forgetUsage':
        if (id !== undefined) {
          await this.forgetUsage(id);
        }
        break;
      // Posted by the rounds-log page, never by the sidebar — the sidebar's spending region has no
      // chat half. It is in the shared vocabulary because that is where every `data-command` this
      // product emits is declared, and the exhaustiveness check below then demands a case here.
      case 'forgetChat':
        break;
      case 'showNotifications':
        // The same shape as every other button that opens a tab: the page is a registered command
        // that owns its own panel, and this button's job is only to reach it. The count beside it is
        // a live region, so pressing this does not repaint the sidebar — and RETURN is what makes
        // that true. `break` falls into the full render at the end of this method, which stats the
        // server binary, probes every vendor CLI, asks GitHub what is published and fetches two
        // price tables. The comment said it did not repaint; the keyword said otherwise.
        // (CodeRabbit, on the pull request.)
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR.showNotifications);

        return;
      case 'installServer':
        // The panel has no business downloading anything itself: the command that does it is
        // registered by the extension, is what the ⋯ menu invokes, and reports its own progress
        // and its own failure. The button's job is only to reach it.
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR.installServer);
        break;
      case 'editPhrases':
        // Once more for the phrases tab, which the Phrases section points at. A tab reachable only
        // from the command palette is a tab the operator could not find — the deviation the presets
        // tab shipped with, and which two tests now guard.
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR.editPhrases);
        break;
      case 'changeDataDirectory':
        // Delegated for the same reason `installServer` is: the flow it runs owns dialogs, a folder
        // picker and a setting write, and the panel has no business holding any of them. It is the
        // SAME flow the first install asks, so there is one question with one answer rather than two
        // that drift.
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR.changeDataDirectory);
        break;
      case 'useOneFolder':
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR.useOneFolder);
        break;
      case 'moveDataDirectory':
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR.moveDataDirectory);
        break;
      case 'backupNow':
      case 'chooseBackupFolder':
      case 'restoreBackup':
      case 'updateSnippet':
        // Delegated like the data folder's commands: the press runs the registered command, so the palette and the page are one flow (E4.S3).
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR[command]);
        break;
      case 'openGate':
        if (id !== undefined) {
          await this.openGate(id);
        }
        break;
      case 'refreshGates':
        // The lists are live regions: no full render for a press that only asks for a read.
        await this.refreshGates();
        return;
      case 'startBackupSeries':
        await this.backup.startSeries(false);
        break;
      case 'startBackupSeriesAnyway':
        await this.backup.startSeries(true);
        break;
      case 'adoptBackupSeries':
        await this.backup.adoptSeries();
        break;
      case 'deleteOldDataFolder':
        // The command keeps every check of its own (the record verified, nothing written to the old folder since).
        await vscode.commands.executeCommand(VSCODE_COMMAND_FOR.deleteOldDataFolder);
        await this.render();
        break;
      case 'restoreCliPath': {
        // The Models card's Restore (E4.1): the keeper's own restore, which re-reads the row AT THE CLICK and refuses a
        // stale offer — the same one the notice's button runs. An offer no longer listed restores nothing; the paint redraws.
        const offer = this.cliPathKeep?.dropped().find((one) => one.key === id);
        if (offer !== undefined) {
          await this.cliPathKeep?.restore(offer);
        }
        break;
      }
      case 'forgetSide':
        // A side gone for good stops counting before its 90 days are up (the "paths per side" plan E2.4); this
        // window's own record is refused inside. The render below redraws the list from the store.
        if (id !== undefined) {
          await forgetSide(this.context.globalState, id, this.sideHere().key);
        }
        break;
      case 'copyPhrase':
        await this.copyPhrase(id, from);
        break;
      case 'checkConsultant':
        // Confirmed first and run detached (`consultantHealthHost.ts`): the press returns before the paid turn ends.
        await this.consultantHealth.check(id ?? '');
        break;
      case 'removeConsultant':
      case 'promoteConsultant':
      case 'restoreAlso':
        await this.pressOnConsultant(command, id);
        break;
      case 'copyConsultantSnippet':
        // The page that was pressed is told, and only when the write resolved — the phrase copy's rule.
        await this.consultantHealth.copySnippet(id ?? '', (kind) =>
          from.post({ type: 'copied', command: 'copyConsultantSnippet', id: kind }, 'the panel could not be told that an allow rule was copied'));
        break;
      case 'addTeamServer':
        await this.addTeamServer();
        break;
      case 'signInTeamServer':
        if (id !== undefined) {
          await this.signInTeamServer(id);
        }
        break;
      case 'signOutTeamServer':
        if (id !== undefined) {
          await this.signOutTeamServer(id);
        }
        break;
      case 'removeTeamServer':
        if (id !== undefined) {
          await this.removeTeamServer(id);
        }
        break;
      case 'savePlanPrice':
        // `<server>/<vendor>|<what was typed>` from Setup › Team servers (story 6.2); the render below draws the refusal, if any.
        await this.savePlanPrice(id ?? '');
        break;
      case 'toggleUse':
        if (id !== undefined) {
          const [row, use] = id.split('|');
          await this.applyRowsChange(toggledUse(this.vendorsHere(), row ?? '', use ?? '', this.settings().bugzModel));
        }
        break;
      case 'duplicateModel':
        if (id !== undefined) {
          await this.applyRowsChange(duplicated(this.vendorsHere(), id));
        }
        break;
      case 'removeModel':
        if (id !== undefined) {
          await this.applyRowsChange(removedRow(this.vendorsHere(), id, this.settings().bugzModel));
        }
        break;
      case 'checkModel':
        if (id !== undefined) {
          await this.consultantHealth.checkModel(id);
        }
        break;
      case 'clearKimiMarker':
        await this.clearKimiMarker(id ?? '');
        break;
      case 'closeConsultation':
        await this.closeConsultation(id ?? '');
        break;
      case 'collectBugs':
        await this.collectBugs();
        break;
      case 'reviewBugs':
        await this.reviewBugs();
        break;
      case 'bugsKeys':
        await this.bugsKeys();
        break;
      case 'setBugsServer':
        await this.setBugsServer();
        break;
      case 'sendBugs':
        await this.sendBugs();
        break;
      case 'setBugsKey':
        await this.setBugsKey();
        break;
      case 'qconsultAddRow':
      case 'qconsultRemoveRow':
      case 'qconsultAddPrompt':
      case 'qconsultRemovePrompt':
      case 'qconsultRestorePrompt':
      case 'qconsultAddRoot':
      case 'qconsultRemoveRoot':
        await this.runQconsult(command, id ?? '', from);
        break;
      default: {
        // A PanelCommand with no case above lands here and fails to compile. That is the whole
        // guard: the Update button was posting a command nobody handled, and nothing said so.
        const unhandled: never = command;
        void unhandled;
        return;
      }
    }

    // Choosing Today/Week/Month/Year changes ONE region and nothing else, so it patches that region
    // rather than repainting the panel. It used to fall through to the full render below — which
    // stats the server binary, probes every vendor CLI, asks GitHub what is published and fetches
    // two price tables — and switching a window took seconds for an arithmetic change over rows the
    // extension already had in hand.
    await this.render();
  }

  /**
   * Points this WSL distro's `127.0.0.1` at the Windows host, or puts it back.
   *
   * <p><b>What it cannot do, and why the button stops where it does.</b> `.wslconfig` is read at
   * cold start, so applying it means `wsl --shutdown` — which terminates the distro this extension
   * host is running in, mid-call. So the file is written here and the one command is handed to the
   * person. Nothing is written before they press this, and nothing is written before they have seen
   * the exact text.</p>
   *
   * <p>It is a TOGGLE because the setting is global to every distro, `docker-desktop` included, and
   * mirrored mode is known to conflict with some VPN clients: a switch with no way back is not a
   * cure. Raised on the plan by the local reviewer, 2026-09-03.</p>
   */
  private async fixWslNetwork(): Promise<void> {
    const path = await windowsWslconfigPath();
    if (path.length === 0) {
      void notify({
        as: 'warning',
        class: 'failure',
        source: 'wslNetwork',
        code: 'windows-side-unreachable',
        title: 'The Windows side of this machine could not be reached through interop, so nothing was '
          + 'written. Put these two lines in %USERPROFILE%\\.wslconfig by hand, then run '
          + `\`wsl --shutdown\` from Windows:\n\n${mirroredLines('mirrored')}`,
        cure: 'Put the two lines in %USERPROFILE%\\.wslconfig by hand and run `wsl --shutdown`.',
      });

      return;
    }

    const existing = await readFile(path, 'utf8').catch(() => '');
    if (networkingModeOf(existing) === 'mirrored') {
      await this.mirroredIsAlreadyWritten(path, existing);

      return;
    }

    await this.setNetworkingMode(path, existing, 'mirrored');
  }

  /**
   * The second press, when the file already says what the first press wrote.
   *
   * <p>It used to be a blind toggle, and that was a trap: writing mirrored does not make the engine
   * reachable until WSL restarts, so the button and its note stayed exactly as they were — and
   * pressing again, which is what a person does when nothing appears to have happened, silently
   * undid the fix. Found by Gemini 3.7 Flash in the code round. Now the second press explains the
   * restart, and reverting is a deliberate choice with its own button.</p>
   */
  private async mirroredIsAlreadyWritten(path: string, existing: string): Promise<void> {
    const restart = 'Copy `wsl --shutdown`';
    const revert = 'Put it back to nat';
    const choice = await notifyAndAsk({
      as: 'information',
      class: 'confirmation',
      source: 'wslNetwork',
      code: 'mirrored-is-already-written',
      subject: path,
      modal: true,
      title: `${path} already says networkingMode=mirrored.`,
      detail: 'It takes effect when WSL next starts cold: run `wsl --shutdown` from Windows, then reopen '
        + 'this window. Nothing here can run it — it would terminate the distro this window is '
        + 'attached to, mid-call.',
      actions: [restart, revert],
    });
    if (choice === restart) {
      await vscode.env.clipboard.writeText('wsl --shutdown');
    }
    if (choice === revert) {
      await this.setNetworkingMode(path, existing, 'nat');
    }
  }

  /** Shows the whole merged file, writes it when they say so, and reports what actually happened. */
  private async setNetworkingMode(path: string, existing: string, mode: NetworkingMode): Promise<void> {
    const merged = wslconfigWith(existing, mode);
    if (merged.refused.length > 0) {
      void notify({
        as: 'warning',
        class: 'refusal',
        source: 'wslNetwork',
        code: 'wslconfig-merge-refused',
        subject: path,
        title: `${merged.refused}. Set it by hand instead:\n\n${mirroredLines(mode)}`,
        cure: 'Set networkingMode by hand, then run `wsl --shutdown`.',
      });

      return;
    }
    if (!merged.changed) {
      void notify({
        as: 'information',
        class: 'outcome',
        source: 'wslNetwork',
        code: 'wslconfig-already-says-this',
        subject: path,
        title: `${path} already says networkingMode=${mode}.`,
      });

      return;
    }

    const write = 'Write it';
    const confirmed = await notifyAndAsk({
      as: 'warning',
      class: 'confirmation',
      source: 'wslNetwork',
      code: 'write-the-wslconfig',
      subject: `${path}:${mode}`,
      modal: true,
      title: `Set networkingMode=${mode} in ${path}?`,
      // The WHOLE file, not the two lines this adds: the question a person needs answered before
      // approving a global change is whether their other settings survive it, and a preview that
      // shows only the addition cannot answer it.
      detail: `${previewOf(merged.text)}\n\nThis file is global: every WSL distro on this machine reads `
        + 'it, docker-desktop included. Nothing changes until WSL is restarted, which this cannot '
        + 'do for you — it would terminate the distro this window is attached to.',
      action: write,
    });
    if (confirmed !== write) {
      return;
    }

    const outcome = await writeWslconfig(path, merged.text);
    if (!outcome.written) {
      void notify({
        as: 'error',
        class: 'failure',
        source: 'wslNetwork',
        code: 'wslconfig-not-written',
        subject: path,
        title: outcome.message,
      });

      return;
    }
    if (outcome.message.length > 0) {
      // Written, but something about confirming it did not go to plan. Saying "it failed" here
      // would be a lie about a file that HAS changed, and the next press would offer to undo it.
      // A different CODE from the failure above for exactly that reason.
      void notify({
        as: 'warning',
        class: 'outcome',
        source: 'wslNetwork',
        code: 'wslconfig-written-but-unconfirmed',
        subject: path,
        title: outcome.message,
      });
    }

    const copy = 'Copy the command';
    const next = await notifyAndAsk({
      as: 'information',
      class: 'offer',
      source: 'wslNetwork',
      code: 'wslconfig-written-restart-wsl',
      subject: `${path}:${mode}`,
      title: `${path} now says networkingMode=${mode}. Run \`wsl --shutdown\` from Windows (not from here), `
        + 'then reopen this window — the setting is read when WSL next starts cold.',
      action: copy,
    });
    if (next === copy) {
      await vscode.env.clipboard.writeText('wsl --shutdown');
    }
  }

  /**
   * "another model…" from a picker: the list is a convenience, never a limit. `__translator__`
   * routes to the translator's model; anything else names a vendor.
   */
  private async customModel(id: string, from: SurfaceSlot): Promise<void> {
    const model = await askPerson(() => vscode.window.showInputBox({
      title: `Model for ${id}`,
      prompt: "The exact model id the CLI should be given. Empty keeps the CLI's default.",
      placeHolder: 'e.g. gemini-4-neon-low, gpt-5.4-mini, haiku',
    }));
    if (model === undefined) {
      return; // dismissed — the picker snaps back to the saved value on re-render
    }

    await this.write({ key: 'model', value: model.trim(), vendor: id }, from);
  }

  /** A preset, or a name and an endpoint typed in — the list is not meant to stay at two. */
  // ---------- Team servers ----------

  private teamServers(config: vscode.WorkspaceConfiguration): TeamServer[] {
    return teamServersFrom(this.read(config)('teamServers'));
  }

  /**
   * What the panel draws each server from.
   *
   * <p>Never awaits a network call: the section renders from what was last learned, and a fetch
   * started elsewhere repaints when it lands. A panel that waited would be a panel that hangs
   * whenever a server is slow.</p>
   */
  private teamServerStates(config: vscode.WorkspaceConfiguration): TeamServerState[] {
    const side = this.sideKeyHere();
    const scope = this.intentScope(config);

    return this.teamServers(config).map((server) => {
      const known = this.catalogs[server.id];
      // The FACT, not the intent. `email` is whose token file THIS side holds, so a WSL window that
      // has not minted one yet reads "not signed in here" instead of claiming the Windows session —
      // which is the whole defect this change is about. `elsewhere` is the intent, and only when
      // there is no token here, so the row can offer the one button that fixes it.
      const here = this.context.globalState.get<TokenFact>(tokenFactKey(server.id, side));
      const intent = this.context.globalState.get<SignedIn>(signedInKey(server.id, scope));
      const failed = this.mintFailure[server.id];
      const spent = this.teamUsage.cell(server.id, 'me', WINDOW_ON_THE_WIRE[this.usageWindow]);
      // A usage call that failed is not silence either — it would otherwise render as "nothing recorded on this
      // server", which is a measurement, not an absence of one. The catalog's own problem is said first.
      const problem = known === undefined ? undefined : (known.problem.length > 0 ? known.problem : (spent?.problem ?? ''));

      return {
        server,
        email: here?.email ?? '',
        elsewhere: here === undefined ? (intent?.email ?? '') : '',
        catalog: known?.catalog,
        usage: spent?.usage,
        // A failed silent sign-in is shown whether or not this side still holds SOMETHING. It used
        // to be suppressed while a token was present, which is the one case where it matters most:
        // the token belongs to an account the intent no longer names, so the row read "signed in as
        // <the wrong person>" with no sign that anything had gone wrong. Caught on the code round.
        problem: problem ?? (failed?.message ?? ''),
        stale: known?.stale ?? false,
        // From WHICHEVER call reached the server: the header rides every response.
        contract: known?.contract ?? spent?.contract,
        busy: this.busy[server.id] ?? '',
      };
    });
  }

  /** This side of the machine, as a key component. Always this side's own — see `TokenFact`. */
  private sideKeyHere(): string {
    return sideKey(thisSide(this.context.globalStorageUri));
  }

  /**
   * Which sign-in record applies: the shared one, or this side's own.
   *
   * <p>Derived from the SAME switch that decides whether this side keeps its own settings, so
   * "does this side keep its own things" has one answer rather than two that can disagree.</p>
   */
  private intentScope(config: vscode.WorkspaceConfiguration): string {
    return intentScopeOf(this.sideKeyHere(), this.perSide(config));
  }

  private authHost(): AuthHost {
    return {
      dataDir: coaiDataDir(),
      side: this.sideKeyHere(),
      perSide: this.perSide(vscode.workspace.getConfiguration('coai')),
      // Injected, because both stamps it writes are persisted and then compared to each other —
      // one injected clock, never two reads of the machine's. Raised on the code round.
      now: () => Date.now(),
      state: {
        get: <T,>(key: string) => this.context.globalState.get<T>(key),
        update: async (key: string, value: unknown) => {
          await this.context.globalState.update(key, value);
        },
      },
      getSession: async (scope, interactive) => {
        try {
          // `clearSessionPreference` ONLY when a person asked for this. Paired with
          // `createIfNone: false` it forces a prompt that is simultaneously forbidden, so a renewal
          // could only ever return nothing — and the extension would read that as an expired
          // identity session and sign them out. Weekly. See `renewIfDue`.
          const session = await vscode.authentication.getSession(
            'microsoft',
            [scope],
            interactive ? { createIfNone: true, clearSessionPreference: true } : { createIfNone: false },
          );

          return session?.accessToken;
        } catch {
          // A cancelled or failed sign-in is an answer, not a crash in a command handler.
          return undefined;
        }
      },
      confirmApplication: async (server, applicationId) => {
        const go = 'Sign in';
        const answer = await notifyAndAsk({
          as: 'warning',
          class: 'confirmation',
          source: 'teamServerAuth',
          code: 'approve-the-microsoft-application',
          subject: `${server.name}:${applicationId}`,
          modal: true,
          title: `Sign in to ${server.name}?`,
          detail: `${canonicalTeamServerUrl(server.url)} is asking for a token for Microsoft `
            + `application ${applicationId}. Only continue if that is your company's `
            + `ConnectOtherAIs server — a token minted here can be used by whoever runs it.`,
          action: go,
        });

        return answer === go;
      },
      say: (message) => void notify({
        as: 'information', class: 'outcome', source: 'teamServerAuth', code: 'team-server-said', title: message,
      }),
    };
  }

  /**
   * Add a server: verify it BEFORE saving, so a mistake is caught now rather than at the first review.
   *
   * <p>Raised on the plan round — a URL that is merely syntactically valid buys nothing, and the
   * failure would otherwise surface as a broken reviewer days later. A server that is simply DOWN is
   * not a mistake, so saving is still offered after the warning.</p>
   */
  /**
   * One copier for the life of the panel, so the status bar keeps ONE line.
   *
   * <p>It holds the handle to the message it last put there and disposes it before writing the next;
   * a copier made per press would leave five lines competing after five presses.</p>
   */
  private readonly copier = phraseCopier({
    writeText: (text: string) => Promise.resolve(vscode.env.clipboard.writeText(text)),
    say: (message: string, forMs: number) => vscode.window.setStatusBarMessage(message, forMs),
  });

  /**
   * A phrase onto the clipboard, and the button told whether it landed.
   *
   * <p>The deciding is `phraseCopy.ts`, where a test can reach it; this is the half that needs a
   * `vscode`. The page is told <b>afterwards</b>, and only when the write RESOLVED — a button that
   * said *Copied* the moment it was pressed would say it just as confidently while the clipboard was
   * held by something else, and the person would paste whatever was there before. (Plan round,
   * gemini, Blocking.)</p>
   */
  private async copyPhrase(id: string | undefined, from: SurfaceSlot): Promise<void> {
    const report = await this.copier.copy(this.phrases(), id);
    if (!report.copied || id === undefined) {
      return;
    }
    // A disposed view is expected and dropped; anything else keeps its reporter, exactly as the live
    // region's post does. Swallowing every rejection would hide a webview that had stopped accepting
    // messages, and the button would then never confirm with nothing anywhere saying why.
    // To the page that asked: the button that was pressed is on it.
    from.post({ type: 'copied', id }, 'the panel could not be told that a phrase was copied');
  }

  /**
   * The phrase catalog, read in ONE place.
   *
   * <p>The render and the copy each used to read the configuration for themselves. Two readers of
   * one list is how the panel comes to show a button whose id the copy then refuses — the moment a
   * second source is added (a workspace list, a team list) only one of them would learn about it.
   * (Code round, codex.)</p>
   */
  private phrases(): readonly Phrase[] {
    return phrasesFrom(vscode.workspace.getConfiguration('coai').get('phrases'));
  }

  /**
   * Runs the collector over this machine's own accepted findings.
   *
   * <p><b>Nothing here holds the state.</b> The run writes itself to the database before it starts
   * a candidate and again when it ends, and the section reads that row — so closing the window,
   * pressing F5 or hiding the panel changes what is DISPLAYED and never what is true. A flag on
   * this class would die with the view, which is the failure the durable-status rule names.</p>
   *
   * <p>The model is passed for the record; the collector refuses a non-local one itself, before it
   * reads a finding, and the refusal arrives here as a non-zero exit with its own sentence.</p>
   */
  /**
   * How long a collect may run before the spawn is given up on.
   *
   * <p>Generous: a default run is two hundred candidates and each is several git subprocesses with
   * a thirty-second budget of its own. Giving up here does not stop the run — the child keeps
   * going and keeps writing its own row — it only stops this window waiting, and the section then
   * shows the run's real state from the database like any other.</p>
   */
  /** The settings as configuration has them now — the same read the render does. */
  private settings(): CoaiSettings {
    return settingsFrom(this.read(vscode.workspace.getConfiguration('coai')));
  }

  private static readonly COLLECT_CAP_MS = 30 * 60_000;

  /**
   * How long a send may take.
   *
   * <p>Shorter than a collection because it is bounded by a network request rather than by a model,
   * and longer than one request because it is as many batches as it takes: two thousand pairs is ten
   * of them, each with the CLI's own two-minute timeout. A cap is not a promise that anything is
   * wrong at the end of it — the pairs are marked on acknowledgement, so a killed send is simply
   * offered again.</p>
   */
  private static readonly SEND_CAP_MS = 30 * 60_000;

  /**
   * How often the section re-reads the send's row while one is running.
   *
   * <p>Seconds rather than milliseconds, because every tick is one spawn of `--bugs-json` — the
   * panel owns no SQLite. The run beats once per batch, so the numbers move whether or not a tick
   * lands on one.</p>
   */
  private static readonly SEND_BEAT_MS = 2_000;

  /**
   * How often the section is repainted while a collection runs.
   *
   * <p>Three seconds. Each tick is a process spawn reading a database, so this is not free — but a
   * run is minutes long and a progress line that moves twice is not progress. The same order as
   * the ten-second rounds-log cache and the five-second escalation watcher beside it.</p>
   */
  private static readonly COLLECT_TICK_MS = 3_000;


  /** The corpus as last read, and when — the section repaints far more often than this changes. */
  private bugzCache: BugCorpus = EMPTY_CORPUS;

  private bugzAt = 0;

  /** The review window, held so a second press returns to it rather than opening another. */
  private review: BugzReviewPanel | undefined;

  /** The provider behind files opened at their revision — registered on the first press, see `revisionDocuments()`. */
  private revisions: RevisionDocuments | undefined;

  /**
   * What the corpus and the last run look like now.
   *
   * <p>Cached for a few seconds because a repaint is frequent and this is a process spawn. Setting
   * {@link bugzAt} to zero is how a press of Collect says "ask again now" without a second path.</p>
   */
  private async bugz(): Promise<BugCorpus> {
    const AGE_MS = 5_000;
    if (Date.now() - this.bugzAt < AGE_MS) {
      return this.bugzCache;
    }

    const server = serverPath(this.context.globalStorageUri);
    this.bugzAt = Date.now();
    this.bugzCache = server === undefined ? EMPTY_CORPUS : await readBugs(server.fsPath);

    return this.bugzCache;
  }

  /**
   * Ends a consultation by hand, because the AI that asked may never come back to say.
   *
   * <p><b>VS Code's own picker is the selector</b>, rather than a modal built in the webview: it
   * brings the confirmation, the cancellation (Escape), the keyboard and the screen-reader behaviour
   * with it, and a hand-made one in a panel this size would be a second, worse copy of all four. The
   * note is optional and is what a person reads months later when deciding whether consulting this
   * vendor was worth the money.</p>
   *
   * <p><b>The server is reached through its one-shot mode</b>, not through MCP — the extension does
   * not speak it. A refusal comes back on stdout with exit 65 and is SHOWN: a close that failed
   * silently would leave the card exactly as it was, which reads as a button that does nothing.
   * (issue #309.)</p>
   *
   * <p><b>And exit 64 is a sentence of its own.</b> The two halves of this product update
   * separately, so a person whose extension is newer than their server presses a button the binary
   * has never heard of. 64 is exactly what that binary answers — <c>.agents/PROJECT.md</c> reserves
   * the code for it — and showing its argument-parser's complaint instead would send somebody to
   * debug a request that was never read. (codex, the code round.)</p>
   *
   * <p><b>Under a progress notification</b>, because it is not instant: the run waits on the
   * consultation's own repository lock, which a turn in that checkout can hold for the length of a
   * vendor call. Without one the picker closes, nothing moves, and the only feedback for up to
   * twenty seconds is a table that has not changed. (codex UX, the code round.)</p>
   */
  async closeConsultation(id: string): Promise<void> {
    if (id.length === 0) {
      return;
    }
    const server = serverPath(this.context.globalStorageUri);
    if (server === undefined) {
      await notify({
        as: 'warning',
        class: 'refusal',
        source: 'consultations',
        code: 'server-not-installed-for-closing',
        title: 'The MCP server is not installed yet, so there is nothing to record this with.',
        cure: 'Install it from the ConnectOtherAIs panel.',
      });

      return;
    }

    // Looked up FIRST: the pick names the consultation's kind, and a consultation gone from the log is
    // said before anybody chooses an outcome for it.
    const target = closeTarget([...(await this.roundsLog()).consultations, ...this.consults.drawnCalls().map((call) => ({ ...call, id: call.consultationId }))], id);
    if (target.kind === 'gone') {
      await notify({
        as: 'warning',
        class: 'refusal',
        source: 'consultations',
        code: 'consultation-gone-from-the-log',
        // The consultation, because this code is about one of them and a shared counter would let
        // recovering one reset the other.
        subject: id,
        title: 'That consultation is not in the log any more.',
        detail: `${id} — a record is swept some days after it ends.`,
      });

      return;
    }

    const chosen = await askPerson(() => vscode.window.showQuickPick(
      CLOSE_CHOICES.map((one) => ({ label: one.label, detail: one.detail, outcome: one.outcome })),
      { title: target.title, placeHolder: 'Escape leaves it open' },
    ));
    if (chosen === undefined) {
      return; // cancelled, and a cancelled close changes nothing
    }

    const note = await askPerson(() => vscode.window.showInputBox({
      title: `Recording '${chosen.label}'`,
      prompt: 'One sentence for the log — what you did, or why it was dropped. Optional.',
      placeHolder: 'leave empty to record the outcome alone',
    }));
    if (note === undefined) {
      return; // Escape on the note is Escape on the whole thing
    }

    // `target.repo` is THE CONSULTATION'S OWN checkout (closeTarget says why), not this window's first folder.
    const { code, output } = await vscode.window.withProgress(
      {
        location: vscode.ProgressLocation.Notification,
        title: `Recording '${chosen.label}'…`,
        cancellable: false,
      },
      // The WHOLE wait: the run takes the consultation's repository lock, and a turn running in
      // that checkout holds it for as long as a vendor takes to answer.
      async () => serverRun(server.fsPath)(
        ['--close-consult', '--repo', target.repo, '--id', id, '--outcome', chosen.outcome,
          ...(note.trim().length > 0 ? ['--note', note.trim()] : [])],
        PanelProvider.CLOSE_CONSULT_CAP_MS));

    if (code === SERVER_TOO_OLD) {
      // Reserved, and for this only: a binary that knows the mode answers 65 however wrong the
      // request was. So this is not "something went wrong" — it is the one failure whose cure is a
      // version rather than a different click, and saying it is the whole value of the code.
      await notify({
        as: 'warning',
        class: 'refusal',
        source: 'consultations',
        code: 'server-too-old-to-close-a-consultation',
        title: 'This MCP server is too old to record how a consultation ended.',
        detail: 'Nothing was changed.',
        cure: 'Update the server from the ConnectOtherAIs panel, then try again.',
      });
    } else if (code !== 0) {
      // The SENTENCE the server wrote, not a code: it names what is already on the record, or the
      // word it would have taken. `refusalIn` reads the JSON and falls back to the raw text.
      await notify({
        as: 'error',
        class: 'failure',
        source: 'consultations',
        code: 'consultation-not-closed',
        subject: id,
        title: 'The consultation was not closed.',
        detail: refusalIn(output),
      });
    }

    await this.render();
  }

  /**
   * What the installed coai-mcp says it accepts, asked once per binary FILE — an update is a new file, asked again.
   *
   * <p>The window's ONE cache, handed in by `extension.ts` ({@link useFeatures}): the settings file reads its settled
   * answer, so a second cache here would settle on an updated binary while the file still said what the old one did.</p>
   */
  private features: FeaturesCache | undefined = undefined;

  /** The window's feature cache, handed in once right after `extension.ts` builds it — the panel never makes its own. */
  useFeatures(cache: FeaturesCache): void {
    this.features = cache;
  }

  private binaryFeatures(): Promise<BinaryFeatures> {
    return this.features?.of(serverPath(this.context.globalStorageUri)?.fsPath, serverRun) ?? Promise.resolve(NO_CACHE_YET);
  }

  /** The MCP clients' config files, each read again only when it changed (E4.5). */
  private readonly clients = new ClientReader();

  /** Whether the Settings page can be shown — its tab is open. */
  private newPageCanShow(): boolean {
    return this.settingsTab.view !== undefined;
  }

  /**
   * What only the Settings page draws — the roles' prompt files (E4.3) and the MCP
   * clients' config files (E4.5) — read only while that page can be shown, so a sidebar repaint reads no file.
   */
  private async newPageReads(server: ServerStatus): Promise<Pick<PanelState, 'roles' | 'mcpClients' | 'roleModels'>> {
    if (!this.newPageCanShow()) {
      return {};
    }
    const version = server.kind === 'absent' ? '' : server.version;
    const folder = workspaceFolderPaths()[0] ?? '';
    this.refreshRoleModels();

    return {
      roles: await rolesEmbedState(version),
      mcpClients: await this.clients.read(clientFilesFor(os.homedir(), folder), folder),
      roleModels: this.roleModelsShown(),
    };
  }

  /** coai's role table as Setup › Role models last read it (issue #1163), the binary it came from, and when. */
  private roleModels: RoleModelsRead | undefined;
  private roleModelsFrom = '';
  private roleModelsAt = 0;
  private roleModelsReading = false;

  /** How long a read of the role table is shown before it is read again: the person edits it in the settings file, which nothing here watches. */
  private static readonly ROLE_MODELS_TTL_MS = 60_000;

  /** How long the one-shot `--roles` may take: it reads one settings file. */
  private static readonly ROLE_MODELS_CAP_MS = 20_000;
  private static readonly GATES_CAP_MS = 20_000;
  private static readonly GATES_EVERY_MS = 5_000;
  /** The other sides: each read starts a process there, and WSL stops a distro after 15 idle seconds, so the pace of this side would keep one up for ever. */
  private static readonly OTHER_GATES_EVERY_MS = 30_000;

  /** The last read, but only when it came from the binary in use now: another binary's table is never shown as this one's ("Reading…" until this one answers). */
  private roleModelsShown(): RoleModelsRead | undefined {
    return this.roleModelsFrom === this.serverExecutable() ? this.roleModels : undefined;
  }

  /** A read is under way, or the last one is from this binary and younger than a minute. */
  private roleModelsSettled(executable: string): boolean {
    return this.roleModelsReading || (executable === this.roleModelsFrom && Date.now() - this.roleModelsAt < PanelProvider.ROLE_MODELS_TTL_MS);
  }

  /**
   * Reads the role table again when the last read is from another binary or older than a minute — NEVER awaited by a render: the read lands, then the page is drawn again
   * (and that render starts the read of the binary in use, when it changed meanwhile). One read at a time.
   */
  private refreshRoleModels(): void {
    const executable = this.serverExecutable();
    if (this.roleModelsSettled(executable)) {
      return;
    }
    if (executable.length === 0) {
      this.landRoleModels(executable, { kind: 'none', why: 'No coai server is installed on this side yet.' });

      return;
    }
    this.roleModelsReading = true;
    void serverRun(executable)(ROLES_ARGS, PanelProvider.ROLE_MODELS_CAP_MS)
      .then((run) => readRoleModels(run.code, run.output))
      .catch(() => readRoleModels(-1, ''))
      .then((read) => this.landRoleModels(executable, read))
      .finally(() => {
        this.roleModelsReading = false;
        void this.render();
      });
  }

  private landRoleModels(executable: string, read: RoleModelsRead): void {
    this.roleModels = read;
    this.roleModelsFrom = executable;
    this.roleModelsAt = Date.now();
  }

  /** A change to the roles' shape redraws the Settings page's Roles & prompts (E4.3). */
  private readonly rolesRedraw = onRolesRedraw(() => this.render());

  /** The same for the chat presets, edited from the Settings page's Chat or the Chat presets tab (E4.6b). */
  private readonly chatPresetsRedraw = onChatPresetsRedraw(() => this.render());

  /** How long the clear mode may take: it reads a few `/proc` entries and deletes one file. */
  private static readonly CLEAR_MARKER_CAP_MS = 20_000;

  /**
   * The Kimi card's *Clear the stuck Kimi marker* (E6): the server is asked again, the path comes from ITS answer for this row, the
   * one-shot `--kimi-clear-marker` runs on it, and its exit code is said in words (`kimiMarker.ts`). The state lives in the server's
   * marker file and is re-read by the providers probe, so a reload shows what is true; the probe is refreshed after the press.
   */
  private async clearKimiMarker(rowId: string): Promise<void> {
    const executable = this.serverExecutable();
    const said = executable.length === 0
      ? NOT_INSTALLED
      : await pressClearMarker(rowId, {
        providers: () => readProviders(executable),
        clear: (path) => serverRun(executable)(['--kimi-clear-marker', path], PanelProvider.CLEAR_MARKER_CAP_MS),
      });
    await notify({ as: said.as, class: 'outcome', ...said.notice, title: said.title });
    if (executable.length > 0) {
      await this.refreshProviders(executable);
    }
  }

  /** How long a close may take. It is one small write behind a repository lock, not a vendor turn. */
  private static readonly CLOSE_CONSULT_CAP_MS = 20_000;

  private async collectBugs(): Promise<void> {
    const server = serverPath(this.context.globalStorageUri);
    if (server === undefined) {
      await notifyAndAsk({
        as: 'warning',
        class: 'refusal',
        source: 'bugz',
        code: 'server-not-installed-for-collecting',
        title: 'The MCP server is not installed yet, so there is nothing to collect with.',
      });

      return;
    }

    // The decision is `collectWithPick`'s (E5.1's code round, finding 6) — the provider builds its ports. Through
    // `serverRun`, which is the door that carries THIS window's data directory: a spawn that skipped it would collect
    // against a different database from the one the section shows.
    await collectWithPick({
      inputs: () => this.bugzInputsNow(),
      // A stranded pick, or none, is refused by a sentence naming Models — never collected with an empty or stale model.
      refuse: (title) => notifyAndAsk({ as: 'warning', class: 'refusal', source: 'bugz', code: 'no-ranking-model', title }).then(() => undefined),
      // NOT awaited before the repaint, and this is the point. The run writes `running` to the
      // database before its first candidate, so the section can show it — but only if something
      // asks. Awaiting the whole process first meant the button stayed enabled and un-progressed
      // for the length of a multi-minute run, and a second click started a second collection.
      // (Code round, gemini and codex, four findings between them.)
      start: (args) => this.watchCollect(serverRun(server.fsPath)(args, PanelProvider.COLLECT_CAP_MS)),
    });
  }

  /**
   * What the Bugz pick is read from now — every catalog row (a catalog-only `bugz-local` included, which the reviewer
   * list hides), the saved pick, the engines last seen, the server's ranking list and whether it ranks by runtime.
   */
  private async bugzInputsNow(): Promise<BugzInputs> {
    // Built as the render builds its state — `vendors` the reviewers, `catalogRows` every row — and read
    // through the sidebar's own reader, so the collect cannot judge a pick differently from how the picker drew it.
    const rows = vendorsFrom(this.read(vscode.workspace.getConfiguration('coai'))('vendors'));

    return bugzInputsOf({
      vendors: rows.filter(isReviewerRow),
      catalogRows: rows,
      settings: this.settings(),
      localEngines: this.localEngines,
      bugz: await this.bugz(),
      rankByRuntime: hasFeature(await this.binaryFeatures(), FEATURES.bugzRuntime),
    });
  }

  /**
   * Repaints while a collection runs, and once more when it stops.
   *
   * <p>A poll rather than a subscription, because the writer is another PROCESS and the only
   * channel between them is the database. Every tick is one spawn of `--bugs-json`, which is why
   * it is seconds rather than milliseconds; the run writes a beat per candidate, so the numbers
   * move whether or not a tick lands on one.</p>
   *
   * <p>It stops when the process exits, and repaints a final time from the row the run's own
   * `finally` wrote — so a crash shows as `failed` and an abandoned run as `interrupted`, rather
   * than as a button that waits for ever.</p>
   */
  private async watchCollect(collecting: Promise<{ code: number; output: string }>): Promise<void> {
    let over = false;
    const finished = collecting.then((answer) => {
      over = true;

      return answer;
    });

    while (!over) {
      this.bugzAt = 0;
      await this.render();
      await Promise.race([
        finished,
        new Promise((wake) => setTimeout(wake, PanelProvider.COLLECT_TICK_MS)),
      ]);
    }

    const { code, output } = await finished;
    if (code !== 0) {
      // Its own words: the collector says why it refused, and paraphrasing them here would be a
      // second copy of a rule that lives in the core.
      // The collector's own words when it gave any, and a sentence of ours when it gave none — the
      // plan round named this as one of the six that say nothing at all when the output is empty.
      await notifyAndAsk({
        as: 'warning',
        class: 'failure',
        source: 'bugz',
        code: 'collector-refused',
        title: output.trim() || 'The collector could not run.',
        detail: output.trim(),
      });
    }

    this.bugzAt = 0;
    await this.render();
  }
  /**
   * Asks for the ingest server's address.
   *
   * <p>A dialog rather than a box in the section, as {@link addTeamServer} and the consultant's
   * custom endpoint already are. The section is in `staticKey` because the Collect button has to
   * repaint while a run happens, and a free-text control inside a repainting section is rebuilt
   * under the caret on every keystroke. There IS a third way — the consultant prompt is a textarea
   * held by `focusin` — but a dialog is what the two nearest neighbours do, it validates before it
   * closes, and it keeps this section free of the trap entirely.</p>
   */
  /**
   * Opens the review page over what has been collected.
   *
   * <p>One panel, held, so pressing the button twice brings the same window back rather than
   * opening a second one over the same rows — two windows writing decisions about the same pairs
   * would each redraw from a database the other had just changed.</p>
   */
  private async reviewBugs(): Promise<void> {
    const server = serverPath(this.context.globalStorageUri);
    if (server === undefined) {
      await notifyAndAsk({
        as: 'warning',
        class: 'refusal',
        source: 'bugz',
        code: 'server-not-installed-for-reviewing',
        title: 'The MCP server is not installed yet, so there is nothing to review.',
      });

      return;
    }

    this.review ??= new BugzReviewPanel({
      read: () => readPairs(server.fsPath),
      decide: (decisions) => writeDecisions(
        server.fsPath, decisions, keysFileIn(this.context.globalStorageUri.fsPath)),
      // The un-anonymised view: one process per opened row, cached by the panel. A VIEW — nothing
      // it reads reaches a decision or a send.
      readReal: (findingId) => readRealMethod(server.fsPath, findingId),
      // Reaching the code (story 3.1): the file at its revision comes through the server and lands
      // in a read-only document of this product's own scheme; the CURRENT file is opened from the
      // live filesystem only after the panel's guard has judged it against these folders.
      readFileAt: (asked) => readFileAt(server.fsPath, asked),
      showRevision: (document) => this.revisionDocuments().show(document),
      showCurrent: (file, line) => showCurrentFile(file, line),
      folders: () => workspaceFolderPaths(),
      readTreeAt: (asked) => readTreeAt(server.fsPath, asked),
      askCalls: (about) => askCalls(callHierarchyEditor(), about),
      // Guarded, and by story 3.1's own check rather than a second one: a language server can
      // answer with a path in node_modules, another workspace root, or anywhere at all, and
      // `showCurrentFile` on its own would open it. (Code round, gemini, twice.)
      openCall: (end) => openInsideWorkspace(end.file, end.line + 1),
      openFolder: (path) => openTreeFolder(path),
      // A decision changes how many pairs the Bugz section says are waiting, and that section is a
      // different window onto the same database. Without this the count sat stale until something
      // unrelated repainted the panel. (Code round, gemini.)
      changed: async () => {
        this.bugzAt = 0;
        await this.render();
      },
      choose: (chat) => this.chooseInChat?.(chat) ?? Promise.resolve(),
    });

    await this.review.show();
    // The Bugz section shows how many are waiting, and a decision changes that.
    this.bugzAt = 0;
    await this.render();
  }

  /**
   * The documents a file opened at its revision lives in — registered on first use, once, and
   * disposed with the extension through its subscriptions.
   *
   * <p>Lazily, because the scheme is only ever needed after somebody has pressed *Open at* on the
   * review page; a window that never opens it never registers a provider.</p>
   */
  private revisionDocuments(): RevisionDocuments {
    this.revisions ??= RevisionDocuments.register(this.context);

    return this.revisions;
  }

  /**
   * Opens the Users tab.
   *
   * <p>The server address comes from the same setting the ingest side uses, read at each call
   * rather than captured: it is changed by the button right below this one, and a panel holding a
   * stale copy would ask the wrong host and blame the key.</p>
   */
  private async bugsKeys(): Promise<void> {
    await usersPanel(this.context.secrets, () => bugzServerThisSide(this.context)).show();
  }

  /**
   * Sends what this machine has kept, through the real one-shot.
   *
   * <p><b>Everything is decided before the child exists.</b> `mayStart` reads the address, the key
   * and the database's own send row, so an address a credential must not cross never has one put
   * into a process environment — the CLI refuses it too, and that belt-and-braces is deliberate, but
   * only this check runs before the key moves. (Plan round, codex.)</p>
   *
   * <p><b>And the key reaches the child through `uploadRun`</b>, the one door that carries a
   * credential: never an argument, which is in `ps` and in a shell history, and never a file, which
   * is a cleanup a crash skips.</p>
   */
  private async sendBugs(): Promise<void> {
    const server = serverPath(this.context.globalStorageUri);
    if (server === undefined) {
      await notify({
        as: 'warning',
        class: 'refusal',
        source: 'bugz',
        code: 'server-not-installed-for-sending',
        title: 'The MCP server is not installed yet, so there is nothing to send with.',
      });

      return;
    }

    // The server and its key from ONE value, read the way the key was filed (bugzServerThisSide).
    const { server: where, key } = await contributorCredentialsFor(this.context.secrets, bugzServerThisSide(this.context));
    const refusal = mayStart({ server: where, key, corpus: this.bugzCache });
    if (refusal !== undefined) {
      await notify({
        as: 'warning',
        class: 'refusal',
        source: 'bugz',
        code: `send-refused-${refusal.kind}`,
        title: refusal.why,
      });

      return;
    }

    try {
      await this.watchSend(uploadRun(server.fsPath, key)(
        ['--upload-pairs', '--server', where], PanelProvider.SEND_CAP_MS));
    } catch (reason: unknown) {
      // Never silently: a spawn that could not start at all — a binary deleted between the check
      // and the run, a permission — would otherwise leave the section exactly as it was, with a
      // button somebody just pressed and nothing anywhere saying why nothing happened.
      await notify({
        as: 'error',
        class: 'failure',
        source: 'bugz',
        code: 'send-could-not-run',
        title: `The send could not be started: ${String(reason)}`,
        detail: String(reason),
      });
    }
  }

  /**
   * Repaints while a send runs, and says what it came to when it stops.
   *
   * <p>The same poll `watchCollect` uses, and for the same reason: the writer is another PROCESS and
   * the only channel between them is the database. What differs is the ending — a send has an
   * outcome a person has to read, and every exit the CLI can answer has its own sentence, including
   * the two that are about this machine rather than about the pairs.</p>
   */
  private async watchSend(sending: Promise<{ code: number; output: string }>): Promise<void> {
    // POLLED, exactly as `watchCollect` is, and for the reason story 5 built the run row at all: the
    // writer is another PROCESS and the only channel between them is the database. Awaiting the
    // whole run and repainting once meant the row moved every batch and the section never showed
    // it — "Sending… 1 of 4" would have been true and invisible. (Code round, gemini and codex.)
    let over = false;
    const finished = sending.then((answer) => {
      over = true;

      return answer;
    });

    while (!over) {
      await Promise.race([finished, new Promise((wake) => setTimeout(wake, PanelProvider.SEND_BEAT_MS))]);
      await this.render();
    }

    const answer = await finished;
    await this.render();


    // A send that WORKED is an outcome and a send that did not is a failure, which is the
    // difference the funnel of notification classes is for: one is a thing that happened and the
    // other is a thing to act on.
    const outcome = outcomeOf(answer.code, answer.output);
    const went = outcome.kind === 'sent' || outcome.kind === 'partly';
    await notify({
      as: went ? 'information' : 'warning',
      class: went ? 'outcome' : 'failure',
      source: 'bugz',
      code: `send-${outcome.kind}`,
      title: outcome.said,
    });
  }

  /**
   * Asks for the contributor key and stores it in the editor's secret storage.
   *
   * <p>Never `settings.json`: settings sync, and a credential that follows somebody to another
   * machine is one nobody can account for. The same rule and the same storage as the admin key,
   * which is why they share a module.</p>
   */
  private async setBugsKey(): Promise<void> {
    await askForContributorKey(this.context.secrets, bugzServerThisSide(this.context));
    await this.render();
  }

  private async setBugsServer(): Promise<void> {
    const typed = await askPerson(() => vscode.window.showInputBox({
      title: 'Where collected pairs are sent',
      value: this.settings().bugzServer,
      prompt: 'The address of the bug ingest server. Leave empty to send nowhere.',
      validateInput: (value) => {
        const trimmed = value.trim();
        if (trimmed.length === 0) {
          return undefined;
        }

        // Refuses while the box is still open, which is the reason for a dialog over a box: the
        // person fixes it where they typed it instead of finding out later from a failed send.
        try {
          const url = new URL(trimmed);

          return url.protocol === 'https:' || url.protocol === 'http:'
            ? undefined
            : 'An http or https address.';
        } catch {
          return 'That is not an address.';
        }
      },
    }));

    if (typed === undefined) {
      return;
    }

    // To configuration, like every other control here: a value kept on this object would be lost
    // on reload and invisible to the Settings UI. Through the one save, so a side that keeps its own
    // settings keeps its own server, and a refusal is said.
    await this.save(vscode.workspace.getConfiguration('coai'), 'bugzServer', typed.trim());
    await this.render();
  }

  private async addTeamServer(): Promise<void> {
    const name = await askPerson(() => vscode.window.showInputBox({
      title: 'Add a Team server',
      prompt: 'A short name for it — yours, and only for display',
      placeHolder: 'RemSoft Dev',
      validateInput: (v) => (v.trim().length === 0 ? 'A name is needed' : undefined),
    }));
    if (name === undefined) {
      return;
    }

    const url = await askPerson(() => vscode.window.showInputBox({
      title: `Add ${name.trim()}`,
      prompt: 'Its address',
      placeHolder: 'https://coai.example.com',
      validateInput: (v) => (v.trim().startsWith('http') ? undefined : 'An https address is needed'),
    }));
    if (url === undefined) {
      return;
    }

    const config = vscode.workspace.getConfiguration('coai');
    const existing = this.teamServers(config);
    const server: TeamServer = {
      id: newTeamServerId(name, existing.map((s) => s.id)),
      name: name.trim(),
      url: url.trim(),
    };

    if (!(await this.reachable(server))) {
      return;
    }

    await config.update('teamServers', [...existing, server], vscode.ConfigurationTarget.Global);
    await this.render();
  }

  /** Ask the server what it wants, and let the person decide what to do when it will not say. */
  private async reachable(server: TeamServer): Promise<boolean> {
    const config = await fetchClientConfig(server.url);
    if (config.ok) {
      return true;
    }

    const anyway = 'Add it anyway';
    const answer = await notifyAndAsk({
      as: 'warning',
      class: 'confirmation',
      source: 'teamServer',
      code: 'add-a-server-that-could-not-be-checked',
      subject: server.name,
      modal: true,
      title: `${server.name} could not be checked: ${config.message}`,
      detail: 'A server that is only down right now is not a mistake — but a wrong address is, '
        + 'and it would otherwise surface as a broken reviewer days from now.',
      action: anyway,
    });

    return answer === anyway;
  }


  private serverNamed(id: string): TeamServer | undefined {
    return this.teamServers(vscode.workspace.getConfiguration('coai')).find((s) => s.id === id);
  }

  private async signInTeamServer(id: string): Promise<void> {
    const server = this.serverNamed(id);
    if (server === undefined) {
      return;
    }

    // Sign-in awaits four requests and a Microsoft prompt. Without a visible in-progress state the
    // row still reads "Not signed in" throughout, the button stays pressable, and a person cannot
    // tell a slow sign-in from one that did nothing — so they press it again. Caught on the code
    // round.
    // A person pressing the button is a person saying "try again now": whatever the last silent
    // attempt decided, it must not delay this one or keep its sentence on the row afterwards.
    this.mintFailure = PanelProvider.without(this.mintFailure, server.id);
    this.busy = { ...this.busy, [server.id]: 'Signing in…' };
    await this.render();
    try {
      await this.signInAndTell(server);
    } finally {
      const { [server.id]: _done, ...rest } = this.busy;
      this.busy = rest;
      await this.render();
    }
  }

  private async signInAndTell(server: TeamServer): Promise<void> {
    const result = await signIn(server, this.authHost());
    if (result.ok) {
      await this.teamUsage.refresh(this.usageTargets([server], false, true), true);
    } else {
      void notify({
        as: 'warning',
        class: 'failure',
        source: 'teamServer',
        code: 'sign-in-failed',
        subject: server.name,
        title: result.message,
      });
    }
  }

  private async signOutTeamServer(id: string): Promise<void> {
    const server = this.serverNamed(id);
    if (server === undefined) {
      return;
    }

    const result = await signOut(server, this.authHost(), await readToken(coaiDataDir(), server.url));
    if (!result.ok) {
      void notify({
        as: 'warning',
        class: 'failure',
        source: 'teamServer',
        code: 'sign-out-failed',
        subject: server.name,
        title: result.message,
      });
    }

    this.forgetTeamServer(server.id);
    await this.render();
  }

  /**
   * Remove a server, and deal with everything that pointed at it.
   *
   * <p>Raised twice on the plan round: removing a server used to leave its token file on disk and
   * its reviewer rows in the settings, so a credential stayed behind and the panel showed reviewers
   * that could only fail. The rows are NAMED and the person decides — they carry spending history,
   * so deleting them silently is not reversible.</p>
   */
  /**
   * Save price on Setup › Team servers: stored when it is a price (0
   * takes it away), refused AT ITS CARD with the reason when it is not — and then nothing is stored.
   */
  private async savePlanPrice(id: string): Promise<void> {
    const config = vscode.workspace.getConfiguration('coai');
    const saved = savePlanPrice(planPricesFrom(config.get(PLAN_PRICES_SETTING)), id);
    if (saved.kind === 'refused') {
      this.planPriceRefusal = saved.refusal;

      return;
    }
    try {
      await config.update(PLAN_PRICES_SETTING, saved.prices, vscode.ConfigurationTarget.Global);
      this.planPriceRefusal = undefined;
    } catch (e) {
      // VS Code's own reason, said at the card — a stored price that did not store must not look stored.
      const at = id.indexOf('|');
      this.planPriceRefusal = { key: id.slice(0, Math.max(0, at)), typed: id.slice(at + 1), reason: `VS Code could not store it: ${e instanceof Error ? e.message : String(e)}` };
    }
  }

  private async removeTeamServer(id: string): Promise<void> {
    const config = vscode.workspace.getConfiguration('coai');
    const servers = this.teamServers(config);
    const server = servers.find((s) => s.id === id);
    if (server === undefined) {
      return;
    }

    const rows = vendorsFrom(this.read(config)('vendors')).filter(
      (v) => v.runtime === 'remote' && rowBelongsTo(v, server),
    );
    const both = rows.length === 1 ? 'Remove it and 1 reviewer' : `Remove it and ${rows.length} reviewers`;
    const answer = await notifyAndAsk({
      as: 'warning',
      class: 'confirmation',
      source: 'teamServer',
      code: 'remove-a-team-server',
      subject: server.name,
      modal: true,
      title: `Remove ${server.name}?`,
      detail: rows.length === 0
        ? 'You will be signed out of it and its token deleted from this machine.'
        : `You will be signed out of it and its token deleted. These reviewers point at it and `
          + `cannot work without it: ${rows.map((r) => r.id).join(', ')}. Their spending history `
          + `is kept either way.${this.onThisSideOnly(config)}`,
      actions: rows.length === 0 ? ['Remove'] : [both, 'Remove the server only'],
    });
    if (answer === undefined) {
      return;
    }

    // Signed out FIRST, so the session is ended ON the server rather than left running there. Its
    // failure is SHOWN: a token file that survived removal is a credential nobody is watching for.
    const gone = await signOut(server, this.authHost(), await readToken(coaiDataDir(), server.url));
    if (!gone.ok) {
      // The same code as the ordinary sign-out failure: it is the same condition, and the removal
      // carries on either way.
      void notify({
        as: 'warning',
        class: 'failure',
        source: 'teamServer',
        code: 'sign-out-failed',
        subject: server.name,
        title: gone.message,
      });
    }

    this.forgetTeamServer(server.id);

    await config.update(
      'teamServers',
      servers.filter((s) => s.id !== server.id),
      vscode.ConfigurationTarget.Global,
    );
    if (answer === both) {
      const ids = new Set(rows.map((r) => r.id));
      const kept = vendorsFrom(this.read(config)('vendors')).filter((v) => !ids.has(v.id));
      await this.save(config, 'vendors', kept);
    }

    await this.render();
  }

  /**
   * Ask one server what it offers, and remember it — the half of a Team-server refresh that is NOT usage.
   *
   * <p>Returns what the usage half needs from it: the token, and whether the caller is an admin there.</p>
   */
  private async refreshCatalog(server: TeamServer, renewalProblem = ''): Promise<Prepared> {
    const token = await readToken(coaiDataDir(), server.url);
    if (token.length === 0) {
      return { token: '', admin: false, account: '' };
    }

    const answer = await catalogOf(server, token);
    const known = this.catalogs[server.id];
    // A renewal that failed is reported even when the catalog call SUCCEEDED, because the old token
    // stays valid for up to two days: without this the panel looked healthy right until reviews
    // started failing with a 401 nobody had been warned about. Caught on the code round.
    const problem = answer.ok ? renewalProblem : answer.message;
    this.catalogs[server.id] = {
      catalog: answer.ok ? answer.value : known?.catalog,
      problem,
      stale: answer.ok ? false : known?.catalog !== undefined,
      // Only when an HTTP response actually arrived — `undefined` means the call never reached a server (a timeout,
      // a refused connection, a URL that is not https), and recording that as "this server named nothing" would
      // report every network blip as a server too old.
      contract: answer.contract ?? known?.contract,
    };
    const admin = (answer.ok ? answer.value : known?.catalog)?.isAdmin === true;

    return { token, admin, account: this.accountHere(server) };
  }

  /** Whose token this side holds for a server — the fact, never the shared intent. */
  private accountHere(server: TeamServer): string {
    return this.context.globalState.get<TokenFact>(tokenFactKey(server.id, this.sideKeyHere()))?.email ?? '';
  }

  /** What the surfaces showing a server's spending want of it, and how to bring the server up to date first. */
  private usageTargets(servers: readonly TeamServer[], renew: boolean, force = false): UsageTarget[] {
    const admins = this.adminServerIds();

    return servers.map((server) => ({
      server: { id: server.id, url: server.url },
      wants: this.teamPage.wants(server.id, WINDOW_ON_THE_WIRE[this.usageWindow], admins),
      prepare: () => this.catalogFor(server, renew, force),
    }));
  }

  /** The servers whose held catalog says this side's account is an admin there — the ones the Team server tab lists. */
  private adminServerIds(): string[] {
    return Object.entries(this.catalogs).filter(([, known]) => known.catalog?.isAdmin === true).map(([id]) => id);
  }

  /** The server's catalog and token: held while fresh, shared while in flight, asked again otherwise. */
  private catalogFor(server: TeamServer, renew: boolean, force: boolean): Promise<Prepared> {
    const flying = this.catalogFlight.get(server.id);
    if (flying !== undefined) {
      return flying;
    }
    const held = force ? undefined : this.freshPrepared(server.id);
    if (held !== undefined) {
      return Promise.resolve(held);
    }
    const asking = this.askCatalog(server, renew).finally(() => { this.catalogFlight.delete(server.id); });
    this.catalogFlight.set(server.id, asking);

    return asking;
  }

  /** What the last catalog refresh learned about a server, while it is still fresh. */
  private freshPrepared(serverId: string): Prepared | undefined {
    const held = this.prepared[serverId];

    return held !== undefined && Date.now() - held.at < USAGE_FRESH_MS ? held.value : undefined;
  }

  /** Renew quietly when asked to, then ask the catalog — stamped when it FINISHED, never when it started. */
  private async askCatalog(server: TeamServer, renew: boolean): Promise<Prepared> {
    const value = await this.refreshCatalog(server, renew ? await this.reconcileHere(server) : '');
    this.prepared = { ...this.prepared, [server.id]: { at: Date.now(), value } };

    return value;
  }

  /** Everything this side remembers about one server, gone: signed out of, or removed. */
  private forgetTeamServer(serverId: string): void {
    delete this.catalogs[serverId];
    this.prepared = PanelProvider.without(this.prepared, serverId);
    this.teamUsage.evictServer(serverId);
  }

/**
   * Renew quietly, then re-ask, for every server this machine knows — whatever is due, and nothing that is not.
   *
   * <p>Started by a render and never awaited by one — the panel draws from what is already known and
   * this repaints when it lands. Freshness is per server and per figure (teamUsageCache.ts), and is what stops a
   * repaint loop: a render kicks this off, each answer repaints, and that render finds everything fresh.</p>
   *
   * <p>Servers are independent, and asked CONCURRENTLY. Serially, one unreachable server spent its
   * full deadline before the next was even tried, so five of them could keep every healthy one
   * showing "asking what it offers…" for a minute.</p>
   */
  private async refreshTeamServers(): Promise<void> {
    await this.teamUsage.refresh(this.usageTargets(this.teamServers(vscode.workspace.getConfiguration('coai')), true));
  }

  /**
   * The Review rounds page asking — on its own minute, on a press, and with Refresh (`force`, for one server).
   *
   * <p>The page's clock is its own, so the figures move with the sidebar closed. The SAME owner fetches either way:
   * one cache, one request per figure in flight, whoever asked.</p>
   */
  async refreshTeamUsage(forceServer = ''): Promise<void> {
    const servers = this.teamServers(vscode.workspace.getConfiguration('coai'));
    const forced = servers.filter((server) => server.id === forceServer);
    await Promise.all([
      this.teamUsage.refresh(this.usageTargets(servers.filter((server) => server.id !== forceServer), true)),
      this.teamUsage.refresh(this.usageTargets(forced, true, true), true),
    ]);
  }

  /**
   * Bring this side's session into line, and remember a failure instead of repeating it.
   *
   * <p>Returns the sentence the row should show, or empty. A silent sign-in that failed is not
   * retried for ten minutes: the refresh runs every sixty seconds, and an identity provider that
   * cannot answer in this window would otherwise be asked sixty times an hour. The remembered
   * message keeps the row explaining itself while nothing is being tried.</p>
   */
  private async reconcileHere(server: TeamServer): Promise<string> {
    const failed = this.mintFailure[server.id];
    if (failed !== undefined && Date.now() - failed.at < MINT_BACKOFF_MS) {
      return failed.message;
    }

    // ASKED before it is DONE, so the row can say what is happening while it happens — and so that
    // it says nothing on the ordinary refresh, where the answer is `nothing` and a spinner once a
    // minute would be worse than the silence it replaced.
    const host = this.authHost();
    if (await plannedAction(server, host) === 'nothing') {
      this.mintFailure = PanelProvider.without(this.mintFailure, server.id);

      return '';
    }

    // SAYS SO while it runs. A silent sign-in is four requests and can take seconds, and without
    // this the row read "<somebody> is signed in on another side — press Sign in to use it here"
    // with an enabled button, throughout: the person is invited to start a second, interactive
    // sign-in against the one already in flight. The same finding the interactive path had on
    // epic 3's code round, one path over. Raised on this one's.
    this.busy = { ...this.busy, [server.id]: 'Signing in…' };
    await this.render();
    try {
      const done = await reconcile(server, host);
      this.mintFailure = done.problem.length > 0
        ? { ...this.mintFailure, [server.id]: { at: Date.now(), message: done.problem } }
        : PanelProvider.without(this.mintFailure, server.id);

      return done.problem;
    } finally {
      this.busy = PanelProvider.without(this.busy, server.id);
    }
  }

  /** One entry dropped, the rest kept — a copy, because nothing here is mutated in place. */
  private static without<T>(
    map: Readonly<Record<string, T>>,
    key: string,
  ): Readonly<Record<string, T>> {
    const { [key]: _gone, ...rest } = map;

    return rest;
  }

  /**
   * A reviewer from a Team server: pick the server, then pick from what it OFFERS.
   *
   * <p>The catalog is fetched at the moment of the choice rather than read from the cache. A stale
   * cache would mint a row naming a vendor the server has since dropped, and the failure would then
   * arrive at the first review reading exactly like a typo. Raised as blocking on the plan round.</p>
   *
   * <p>The vendor's id comes from the catalog VERBATIM — never from the label shown to the person —
   * because that string is what `--vendor` sends and what the server matches.</p>
   */
  private async addFromTeamServer(server: TeamServer): Promise<Vendor | undefined> {
    const token = await readToken(coaiDataDir(), server.url);
    const answer = await catalogOf(server, token);
    if (!answer.ok) {
      void notify({
        as: 'warning',
        class: 'failure',
        source: 'teamServer',
        code: 'catalog-could-not-be-read',
        subject: server.name,
        title: `${server.name}: ${answer.message}`,
      });

      return undefined;
    }

    // A catalog is a STRANGER'S answer. An id like `../../other` would otherwise be copied verbatim
    // into a reviewer row id — which names that row's spending history and its vault key — and onto
    // a command line as `--vendor`. Entries that cannot be an id are dropped and said out loud
    // rather than silently, because a vendor going missing needs a reason. Caught on the code round.
    const usable = (answer.value.vendors ?? []).filter((v) => isUsableVendorId(v.id));
    const refused = (answer.value.vendors ?? []).length - usable.length;
    if (refused > 0) {
      void notify({
        as: 'warning',
        class: 'refusal',
        source: 'teamServer',
        code: 'catalog-offered-unusable-ids',
        subject: server.name,
        title: `${server.name} offered ${refused} vendor(s) whose name this extension will not use as an `
          + 'id. They are not listed.',
      });
    }

    const offered = usable;
    if (offered.length === 0) {
      void notify({
        as: 'warning',
        class: 'refusal',
        source: 'teamServer',
        code: 'catalog-is-empty',
        subject: server.name,
        title: `${server.name} offers no vendors yet — the operator has not added any accounts to it.`,
      });

      return undefined;
    }

    const picked = await askPerson(() => vscode.window.showQuickPick(
      offered.map((v) => ({ label: v.id, detail: slotSentence(v), vendor: v })),
      { title: `Add a model from ${server.name}`, placeHolder: 'Which vendor should it run on?' },
    ));
    if (picked === undefined) {
      return undefined;
    }

    return {
      id: remoteVendorRowId(server.id, picked.vendor.id),
      runtime: 'remote',
      // Which server, by its permanent id — see `Vendor.teamServerId`.
      teamServerId: server.id,
      // Verbatim from the catalog: this is what `--vendor` sends and what the server matches.
      remoteVendor: picked.vendor.id,
      model: picked.vendor.models[0] ?? '',
      enabled: true,
      plan: true,
      code: true,
      baseUrl: canonicalTeamServerUrl(server.url),
      executablePath: '',
      pricePerMillionIn: 0,
      pricePerMillionOut: 0,
    };
  }

  private async addVendor(): Promise<void> {
    // The catalog's cap, checked where a row is ADDED (the "one model catalog" plan E3's plan round), before anything is asked.
    const full = addRefusal(this.vendorsHere());
    if (full.length > 0) {
      void notify({ as: 'warning', class: 'refusal', source: 'reviewers', code: 'a-catalog-edit-refused', subject: full, title: full });
      return;
    }
    const existing = new Set(this.vendorsHere().map((v) => v.id));
    // The catalogue is offered WHOLE. It used to drop any preset already in the panel, which made a
    // second row of anything impossible and said nothing about why the entry had gone — the same
    // one-way door VENDOR_PRESETS' own docblock records for gemini. A preset whose id is taken now
    // comes with the next free one and an item that says so.
    const items = reviewerPickItems(presetsOffered(VENDOR_PRESETS, existing));
    // Only servers THIS SIDE holds a token for. One that is merely configured — or one signed in on
    // another side of this machine — can neither be asked what it offers nor run a review here, so
    // offering it would be a dead entry.
    const config0 = vscode.workspace.getConfiguration('coai');
    const side = this.sideKeyHere();
    const teamServers = this.teamServers(config0).filter(
      (s) => this.context.globalState.get<TokenFact>(tokenFactKey(s.id, side)) !== undefined,
    );
    // The vault's API keys, by NAME, after everything else (S3.6): `!grok`, `!qwen`. From the server's
    // last `--providers` answer — the panel reads that every ten seconds while it is open — or asked
    // now when there is none, because a pick opened before the first probe landed must not read as
    // an empty vault.
    const vaultItems = vaultKeyItems(...(await this.vaultKeysNow()), this.vendorsHere());
    const choices = addModelChoices(items, teamServers, vaultItems);
    const picked = await askPerson(() => vscode.window.showQuickPick(
      grouped(choices).map((one) => ('separator' in one ? { label: one.separator, kind: vscode.QuickPickItemKind.Separator } : one)),
      {
        title: 'Add a model',
        placeHolder: 'Where does it run? A CLI here, an API key, this machine’s GPU or a Team server',
        // Both, and neither is decoration. Without matchOnDetail a person typing words from an
        // entry's hint gets an empty list; without matchOnDescription the same happens to anyone
        // typing the id a second row will take, which is only ever written in the description.
        matchOnDetail: true,
        matchOnDescription: true,
      },
    ));
    if (picked === undefined || !('notice' in picked)) {
      return;
    }
    if (picked.notice) {
      void notify({ as: 'information', class: 'outcome', source: 'reviewers', code: 'no-team-server-to-add-from', title: NO_TEAM_SERVER.detail });
      return;
    }

    if (picked.server !== undefined) {
      const fromServer = await this.addFromTeamServer(picked.server);
      if (fromServer !== undefined) {
        await this.saveVendor(fromServer);
      }

      return;
    }

    if (picked.vault !== undefined) {
      await (picked.vault.keyName.length === 0 ? this.sayNoVaultKeys(picked.vault) : this.addFromVault(picked.vault));

      return;
    }

    // `server` above and `offered` here are the two arms of the list, and the branch above returns,
    // so this is only ever reached for a catalogue entry. It is written as a guard rather than a
    // non-null assertion because four reviewers in one round read the assertion as a crash waiting
    // for anyone who picked a Team server — it was not, and a guard means nobody has to prove that
    // again from the control flow.
    const chosen = picked.offered;
    if (chosen === undefined) {
      return;
    }

    // The id comes from the OFFERING, not from the preset: a second row of a configured vendor was
    // allocated its own free name there. The blank preset keeps its empty id, so the branch below
    // still asks for a name and a URL rather than writing a row nobody named.
    let vendor: Vendor = { ...chosen.preset, id: chosen.id };
    if (vendor.id.length === 0) {
      const own = await this.askCustomEndpoint('Add a model');
      if (own === undefined) {
        return;
      }
      vendor = { ...vendor, id: own.id, baseUrl: own.baseUrl };
    }

    await this.saveVendor(vendor);
  }

  /**
   * The providers answer's vault facts and whether it answered — the cached one when there is one,
   * otherwise asked now (the same probe, with its own cap).
   */
  private async vaultKeysNow(): Promise<[ProviderNotes, boolean]> {
    const executable = this.serverExecutable();
    const known = this.cachedProvidersFor(executable) ?? await readProviders(executable);

    return [known.notes, known.answered];
  }

  /** This side's `coai-mcp`, or empty when none is installed. */
  private serverExecutable(): string {
    return serverPath(this.context.globalStorageUri)?.fsPath ?? '';
  }

  /** The last providers answer when it is from THIS binary and it answered — otherwise nothing. */
  private cachedProvidersFor(executable: string): ProvidersAnswer | undefined {
    return executable === this.providersFrom && this.providersCache.answered ? this.providersCache : undefined;
  }

  /**
   * A `!name` entry chosen: an `api` row that reads the key filed under that name (S3.6).
   *
   * <p>The endpoint comes from the name's preset when it has one, and is asked for otherwise; the model
   * list is the endpoint's own `GET /models`, asked through `coai-mcp --probe-api` — the server holds the
   * key, this side never does. A list the endpoint would not give is said, and the model is then typed.
   * Dismissing any box writes nothing.</p>
   */
  private async addFromVault(item: VaultKeyItem): Promise<void> {
    const baseUrl = presetEndpoint(item.keyName) || await this.askVaultEndpoint(item.keyName);
    const model = baseUrl.length === 0 ? undefined : await this.pickVaultModel(item.keyName, baseUrl);
    if (model === undefined) {
      return; // dismissed at a box — nothing is written
    }
    const taken = new Set(this.vendorsHere().map((vendor) => vendor.id));
    await this.saveVendor(vaultKeyRow(item.keyName, baseUrl, model, taken));
  }

  /** The explanatory row picked: the reason no keys were listed, said where a person reads it. */
  private async sayNoVaultKeys(item: VaultKeyItem): Promise<void> {
    await notify({
      as: 'warning',
      class: 'refusal',
      source: 'reviewers',
      code: 'vault-keys-not-listed',
      title: 'No API keys could be listed from the vault.',
      detail: item.detail,
    });
  }

  /** The base URL for a key whose name has no preset — empty when the box is dismissed. */
  private async askVaultEndpoint(keyName: string): Promise<string> {
    const typed = await askPerson(() => vscode.window.showInputBox({
      title: `Add a model: ${VAULT_KEY_MARK}${keyName}`,
      prompt: `The OpenAI-compatible base URL the key “${keyName}” is for`,
      placeHolder: 'https://api.example.com/v1',
      validateInput: (text) => badEndpoint(text),
    }));

    return (typed ?? '').trim();
  }

  /** The model for a vault key's row: picked from the endpoint's list, or typed when it gave none. */
  private async pickVaultModel(keyName: string, baseUrl: string): Promise<string | undefined> {
    const listed = await vscode.window.withProgress(
      { location: vscode.ProgressLocation.Notification, title: `Asking ${baseUrl} which models “${keyName}” can call…` },
      () => modelsForKey(this.serverExecutable(), keyName, baseUrl),
    );

    return listed.ids.length > 0
      ? askPerson(() => vscode.window.showQuickPick([...listed.ids], {
        title: `Add a model: ${VAULT_KEY_MARK}${keyName}`,
        placeHolder: 'Which model should review? — the endpoint’s own list',
      }))
      : this.typeVaultModel(keyName, listed.reason);
  }

  /**
   * ≡ on an endpoint card: ask that endpoint which models the row's key can call, and keep the answer.
   *
   * <p>The same probe the vault flow above uses — `coai-mcp --probe-api` with the row's KEY NAME
   * (`vaultKeyOf`), never its id: the probe finds its row in the settings file, which carries only enabled
   * rows, so a switched-off row filed under another key would be asked under the wrong name (plan round,
   * gemini). Bounded by `modelsForKey` itself (45 s for the spawn, 30 s per call), and whatever wraps it
   * is caught by `askedOrRefused`: a refusal — the probe's own, or a thrown error's words — is kept like an
   * answer so the card can say why (code round, codex and gemini).</p>
   *
   * <p>One ask per row at a time: a second press while one is in flight does nothing.</p>
   */
  private async listEndpointModels(id: string): Promise<void> {
    const asked = this.startEndpointAsk(id);
    if (asked === undefined) {
      return;
    }
    // The first render is INSIDE the cleanup: the row is already marked as asking, and a render that threw
    // outside it would leave the row busy for good, with every later ≡ ignored (CodeRabbit, #630).
    try {
      await this.render();
      const probed = await askedOrRefused(() => vscode.window.withProgress(
        { location: vscode.ProgressLocation.Notification, title: `Asking ${asked.baseUrl} which models “${asked.keyName}” can call…` },
        () => modelsForKey(this.serverExecutable(), asked.keyName, asked.baseUrl),
      ));
      this.endpointListings = { ...this.endpointListings, [id]: listingOf(asked, probed, new Date()) };
    } finally {
      this.askingEndpoints.delete(id);
      await this.render();
    }
  }

  /**
   * Marks an ask as started — or answers nothing when the row is gone, asks no endpoint (a stale or forged
   * message for a plain CLI row), or is already asking.
   */
  private startEndpointAsk(id: string): { baseUrl: string; keyName: string } | undefined {
    const vendor = this.vendorsHere().find((one) => one.id === id);
    if (vendor === undefined || !asksAnEndpoint(vendor.runtime, vendor.baseUrl) || this.askingEndpoints.has(id)) {
      return undefined;
    }
    this.askingEndpoints.add(id);

    return { baseUrl: vendor.baseUrl, keyName: vaultKeyOf(vendor) };
  }

  /** A model id typed by hand, when the endpoint would not list its models — with the reason it would not. */
  private async typeVaultModel(keyName: string, reason: string): Promise<string | undefined> {
    const typed = await askPerson(() => vscode.window.showInputBox({
      title: `Add a model: ${VAULT_KEY_MARK}${keyName}`,
      prompt: `The endpoint did not list its models (${reason}). Type the model id exactly as the endpoint names it.`,
      validateInput: (text) => (text.trim().length === 0 ? 'A model id is needed' : undefined),
    }));

    return typed?.trim();
  }

  /**
   * A name and a base URL for a model of your own, asked for *Add a model*.
   *
   * <p>The name box refuses a name that normalises to nothing, and refuses one another row already
   * holds AT A DIFFERENT ENDPOINT — said while the box is open rather than after it closes, which is
   * why the check is a validator and `endpointConflict` returns a sentence. The same endpoint under
   * the same name is not a clash: it is one service named once. Dismissing either box returns
   * `undefined` and nothing anywhere is written. (gemini, C6's plan round.)</p>
   */
  private async askCustomEndpoint(title: string): Promise<{ id: string; baseUrl: string } | undefined> {
    const config = vscode.workspace.getConfiguration('coai');
    const rows = vendorsFrom(this.read(config)('vendors'));
    const consultants = (this.read(config)('consultants') as Record<string, unknown> | undefined) ?? {};
    const name = await askPerson(() => vscode.window.showInputBox({
      title,
      prompt: 'A short name — it identifies the vendor and names its key in the vault entry',
      placeHolder: 'mistral',
      validateInput: (v) => (normaliseId(v).length === 0 ? 'A name is needed' : undefined),
    }));
    if (name === undefined) {
      return undefined;
    }

    const baseUrl = await askPerson(() => vscode.window.showInputBox({
      title: `${title}: ${normaliseId(name)}`,
      prompt: 'Its OpenAI-compatible base URL',
      placeHolder: 'https://api.example.com/v1',
      validateInput: (v) => (badEndpoint(v) ?? (endpointConflict(name, v, rows, consultants) || undefined)),
    }));

    return endpointAnswer(name, baseUrl);
  }

  /** One place a new reviewer is written, so both routes refuse a duplicate the same way. */
  private async saveVendor(vendor: Vendor): Promise<void> {
    const config = vscode.workspace.getConfiguration('coai');
    const vendors = vendorsFrom(this.read(config)('vendors'));
    // The cap again, AFTER the picker: another window may have added a row while it was open (epic 3's code round).
    const full = addRefusal(vendors);
    if (full.length > 0) {
      void notify({ as: 'warning', class: 'refusal', source: 'reviewers', code: 'a-catalog-edit-refused', subject: full, title: full });
      return;
    }
    if (vendors.some((v) => v.id === vendor.id)) {
      void notify({
        as: 'warning',
        class: 'refusal',
        source: 'reviewers',
        code: 'reviewer-already-added',
        subject: vendor.id,
        title: `${vendor.id} is already a reviewer.`,
      });

      return;
    }

    // Through the one save, so a side that keeps its own settings gets the row, and a refusal is said. Then drawn
    // from what is stored: a write to this side's overlay raises no configuration event to redraw the page.
    await this.save(config, 'vendors', [...vendors, vendor]);
    await this.render();
  }

  /**
   * One edit of the Models tab (`catalogCommands.ts`) — refused and said, or saved through the one save (and the
   * Bugz ranking model with it, when ticking Bugz moved it), then drawn from what is stored.
   */
  private async applyRowsChange(change: RowsChange): Promise<void> {
    if (change.refused.length > 0) {
      void notify({ as: 'warning', class: 'refusal', source: 'reviewers', code: 'a-catalog-edit-refused', subject: change.refused, title: change.refused });
      await this.render();
      return;
    }
    const config = vscode.workspace.getConfiguration('coai');
    // Bugz first, put back if the rows are refused: the two are one edit (PR #687's review, `savedInOrder`).
    const saved = await savedInOrder(change, this.settings().bugzModel, (key, value) => this.save(config, key, value));
    if (saved && change.said.length > 0) {
      void notify({ as: 'information', class: 'outcome', source: 'reviewers', code: 'bugz-model-moved', subject: change.said, title: change.said });
    }
    await this.render();
  }

  /**
   * Removing the last reviewer would leave a panel with nobody in it, so it is refused — and
   * removing ANY reviewer is confirmed first: the link sits one line above the model picker, it
   * takes that vendor's model and endpoint with it, and there is no undo.
   */
  private async removeVendor(id: string): Promise<void> {
    const config = vscode.workspace.getConfiguration('coai');
    const vendors = vendorsFrom(this.read(config)('vendors'));
    // Counted as the page shows them: a catalog-only row is no reviewer, so it cannot keep the panel populated.
    if (vendors.filter(isReviewerRow).length <= 1) {
      void notify({
        as: 'warning',
        class: 'refusal',
        source: 'reviewers',
        code: 'the-last-reviewer-stays',
        title: 'A review panel needs at least one reviewer.',
      });
      return;
    }

    const confirmed = await notifyAndAsk({
      as: 'warning',
      class: 'confirmation',
      source: 'reviewers',
      code: 'remove-a-reviewer',
      subject: id,
      modal: true,
      title: `Remove ${id} from the review panel?`,
      detail: 'Its model and endpoint settings go with it. Every vendor can be added back from the presets.',
      action: 'Remove',
    });
    if (confirmed !== 'Remove') {
      return;
    }

    await this.save(config, 'vendors', vendors.filter((v) => v.id !== id));
    await this.render();
  }

  /**
   * The Codex CLI's own model cache — what this machine can actually reach today, rather than a
   * list we would have to keep up to date by hand.
   */
  /**
   * The models this subscription actually has, from the CLI that knows.
   *
   * <p>Only when a vendor is set to that runtime — an installed `agy` nobody uses is not worth a
   * process on every repaint — and only once an hour. Anything at all going wrong leaves the list
   * empty, which the dropdown reads as "use the fallback and say so".</p>
   */
  private async readAgyModels(vendors: readonly Vendor[]): Promise<ModelChoice[]> {
    const AN_HOUR = 60 * 60 * 1000;
    if (!vendors.some((v) => v.runtime === 'antigravity')) {
      return [];
    }
    if (Date.now() - this.agyCheckedAt < AN_HOUR && this.agyModels.length > 0) {
      return this.agyModels;
    }
    this.agyCheckedAt = Date.now();
    // This side's agy only: the row's per-side value first, a path spelled for the other OS skipped (paths per side E1.2, E3.1).
    const agyRow = vendors.find((v) => v.runtime === 'antigravity');
    const agy = (agyRow === undefined ? '' : executableOf(agyRow, hostExecutableSide())) || 'agy';
    const { code, output } = await capture(unquoted(agy), ['models'], false, 20_000);

    return code === 0 ? parseAgyModels(output) : [];
  }

  private async readCodexModels(): Promise<ModelChoice[]> {
    const home = process.env['USERPROFILE'] ?? process.env['HOME'];
    const codexHome = process.env['CODEX_HOME'] ?? (home === undefined ? undefined : `${home}/.codex`);
    if (codexHome === undefined) {
      return [];
    }
    try {
      const bytes = await vscode.workspace.fs.readFile(vscode.Uri.file(`${codexHome}/models_cache.json`));
      return parseCodexModels(new TextDecoder().decode(bytes));
    } catch {
      return []; // codex has never run here, or keeps its cache elsewhere
    }
  }

  /**
   * The server's append-only spending ledger.
   *
   * <p>Read whole: a year of rounds is a few hundred kilobytes, and streaming it would buy
   * nothing a person could notice while adding a second way for the chart to be wrong.</p>
   */
  /**
   * The newest published server version, asked of GitHub at most every half hour.
   *
   * <p>The panel repaints on every keystroke in a settings field; asking GitHub each time would
   * spend the anonymous rate limit in a minute and then answer nothing at all. "Check again" in
   * the MCP server tab clears the clock for a person who wants an answer now.</p>
   */
  private async publishedVersion(): Promise<string> {
    const halfAnHour = 30 * 60 * 1000;
    if (Date.now() - this.latestCheckedAt < halfAnHour) {
      return this.latestServer;
    }
    this.latestCheckedAt = Date.now();
    this.latestServer = (await latestServerVersion()) ?? '';
    // The Team server's line, on the same clock and in the same breath: two release lines read from
    // one tag list, and a second timer would mean two rate limits and two answers about one moment.
    this.latestTeamServer = (await latestTeamServerVersion()) ?? '';
    return this.latestServer;
  }

  /**
   * The consultant's prompt override, or empty when there is none.
   *
   * <p>Read at paint rather than cached, exactly like the pasted snippet above it: the file is small,
   * it can be edited by hand or by another window, and a cache would show a person their own edit
   * from two minutes ago with nothing saying so.</p>
   */
  /** Every spending line on this side: `coai-mcp`'s ledger, and the extension's probe ledger beside it (story 3.3). */
  private async readUsage(): Promise<UsageEntry[]> {
    return [...await this.readUsageFile('usage.jsonl'), ...await this.readUsageFile(PROBE_USAGE_FILE)];
  }

  private async readUsageFile(name: string): Promise<UsageEntry[]> {
    try {
      const bytes = await vscode.workspace.fs.readFile(vscode.Uri.joinPath(this.dataDir, name));
      return parseUsage(new TextDecoder().decode(bytes));
    } catch {
      return []; // nothing has run yet, which the chart says in words
    }
  }

  private async readSessions(): Promise<SessionFile[]> {
    const dir = vscode.Uri.joinPath(this.dataDir, 'sessions');
    const sessions: SessionFile[] = [];
    try {
      for (const [name, kind] of await vscode.workspace.fs.readDirectory(dir)) {
        if (kind !== vscode.FileType.File || !name.endsWith('.json')) {
          continue;
        }
        const bytes = await vscode.workspace.fs.readFile(vscode.Uri.joinPath(dir, name));
        const session = parseSession(new TextDecoder().decode(bytes));
        if (session !== undefined) {
          sessions.push(session);
        }
      }
    } catch {
      // No data dir yet — the panel says "no rounds yet", which is true.
    }
    return sessions;
  }
}



/**
 * Where this window keeps its data — and never an exception, whatever the environment says.
 *
 * <p>`coaiDataDir()` THROWS on an unusable `COAI_DATA_SIDE`, which is right for every other caller:
 * the server refuses to start on it, and a token written to a guessed path would be worse than
 * none. It is wrong for the panel. That value is exactly when a person opens this section to find
 * out what is wrong, and an exception here would empty the whole panel and take the sentence that
 * explains it with them.</p>
 *
 * <p>`whereData` already returns the refusal as a state rather than throwing. This wrapper exists
 * for the other half of the same finding (codex, plan round): anything ELSE the environment or the
 * filesystem can throw — a permission error on the existence check, a path the platform rejects —
 * must also reach the page as a sentence instead of a blank section.</p>
 */
async function whereThisWindowKeepsItsData(): Promise<DataLocation> {
  try {
    // The two paths are probed BEFORE the pure rule runs, off the event loop. The primary use case
    // for a chosen directory is a NAS, and a synchronous existsSync against a disconnected SMB share
    // blocks the extension host for as long as the share takes to time out — every panel
    // interaction hung, with nothing on screen to say why. Raised on the code round by codex and
    // gemini. A probe that throws is a probe that answered "not there", which is the honest reading
    // of a permission error on a path we are only describing.
    const present = new Set<string>();
    // The chosen ROOT, from whichever layer named it — never the variable, which stopped being the
    // whole answer when a directory could be chosen in a setting.
    const configured = chosenRoot();
    for (const path of configured.length === 0 ? [] : probePaths()) {
      if (await reachable(path)) {
        present.add(path);
      }
    }

    // WITH the other installations' directories. `whereData` is pure and cannot read a setting, and
    // the panel is the one surface where a mistyped path can be seen at all — a directory that cannot
    // be read contributes no questions and throws nothing, which is the silence this feature exists
    // to end, and would be the silence again one level up.
    const resolved = whereData((path) => present.has(path));

    return {
      ...resolved,
      alsoWatched: await probeWatched(resolved.directory.length > 0 ? resolved.directory : coaiDataDir()),
    };
  } catch (error) {
    return {
      directory: '',
      side: dataSideName(),
      ignoredSide: '',
      refusal: `This window could not work out where its data lives: ${asText(error)}`,
      notes: [],
      alsoWatched: [],
      env: {},
      // Nothing resolved, so no layer answered. Naming one here would be this surface guessing about
      // the very question it has just failed to answer.
      source: 'default',
    };
  }
}

/** The two paths the notes ask about — the shared root's database, and this side's directory. */
function probePaths(): readonly string[] {
  const root = chosenRoot();

  // The ROOT itself too (E5.7): `whereData` keeps its quiet "not there yet" note for a side folder inside an existing
  // root alone — a missing named root is the watch's bright mark, not a note.
  return [root, join(root, 'coai.db'), coaiDataDir()];
}

/**
 * The watched directories, each PROBED, so the panel says what is really being read.
 *
 * <p>`watchedDirs` refuses what cannot work on this host — a POSIX path named from a Windows window.
 * A path that is merely absent, unmounted or permission-refused passes that and then contributes no
 * questions and throws nothing, which is indistinguishable from an installation that has asked
 * nothing. That is the exact silence `coai.alsoWatchDataDirectories` exists to end, so leaving it off
 * this surface would be the same bug one level up. (codex and gemini, the code round.)</p>
 *
 * <p>Probed off the event loop, for the reason every other probe in this file is: the use case is a
 * NAS, and a synchronous check against a disconnected share hangs the extension host. The window's
 * OWN directory is not probed here — `whereData` has already answered for it.</p>
 */
async function probeWatched(own: string): Promise<readonly WatchedDir[]> {
  const asked = watchedDirs(own, alsoWatchDataDirectories(), process.platform);

  return Promise.all(asked.map(async (dir, at) => (
    // Never the window's own, never a refused one, never the other side's (no path at all): nothing to probe there.
    at === 0 || dir.path.length === 0 || await reachable(dir.path)
      ? dir
      : {
        ...dir,
        refusal: 'this window cannot read that folder — check the path, and that the machine or share holding it is up',
      })));
}

/** The other installations' data directories this window was told about, usable from this host — the window's own is left out. */
function otherDirectories(own: string): readonly string[] {
  return usableDirs(watchedDirs(own, alsoWatchDataDirectories(), process.platform)).slice(1);
}

/** Whether a path is there, without ever throwing and without blocking the host. */
async function reachable(path: string): Promise<boolean> {
  try {
    await access(path);
    return true;
  } catch {
    return false;
  }
}

/**
 * Opens a file a LANGUAGE SERVER named, only if it is inside a folder this window has open.
 *
 * <p>A call hierarchy answers with whatever URIs its provider knows: a dependency in `node_modules`,
 * another workspace root, a generated file in a temp directory, or anything at all. Story 3.1 built
 * the guard for exactly this shape of question — `currentFileIn` checks the containing checkout
 * against the open folders and then the file against the checkout, as written AND as it really leads
 * — and it is reused rather than a second one written. (Code round, gemini, twice.)</p>
 */
async function openInsideWorkspace(file: string, line: number): Promise<void> {
  const folder = folderHolding(workspaceFolderPaths(), file);
  if (folder.length === 0) {
    return;
  }

  const inside = await currentFileIn([folder], folder, relative(folder, file));
  if (inside.ok) {
    await showCurrentFile(inside.path, line);
  }
}

/**
 * The chat's models AND every preset, moved or not (E4.6a): what the price book and the spend ledgers resolve against —
 * a line written before the move names a preset id, one written since names a row id, and both must find their vendor.
 */
function chatModelsAndPresets(): readonly ModelPreset[] {
  const config = vscode.workspace.getConfiguration('coai');

  return [...savedModels(config), ...chatModelPresetsFrom(userLayer(config)('chatModelPresets'))];
}

/**
 * "Add a model" grouped by WHERE the model runs (the "one model catalog" plan E3.2): a CLI here, an API key, this machine's
 * GPU, a Team server — with a line in the last group saying where to add a server when this side holds a token for none.
 */
function addModelChoices(items: ReturnType<typeof reviewerPickItems>, teamServers: readonly TeamServer[], vaultItems: readonly VaultKeyItem[]) {
  return [
    ...items.map((p) => ({
      label: p.label, detail: p.detail, description: p.description, offered: p.offered, server: undefined, vault: undefined,
      notice: false, group: groupOf(p.offered.preset.runtime),
    })),
    ...teamServers.map((s) => ({
      label: `Team server ${s.name}`,
      detail: `on ${canonicalTeamServerUrl(s.url)} — the company's subscription, nothing to install`,
      description: '', offered: undefined, server: s, vault: undefined, notice: false, group: 'remote' as const,
    })),
    ...(teamServers.length === 0
      ? [{ ...NO_TEAM_SERVER, description: '', offered: undefined, server: undefined, vault: undefined, notice: true, group: 'remote' as const }]
      : []),
    ...vaultItems.map((v) => ({
      label: v.label, detail: v.detail, description: v.description, offered: undefined, server: undefined, vault: v,
      notice: false, group: 'api' as const,
    })),
  ];
}
