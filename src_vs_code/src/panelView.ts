/* eslint-disable max-lines -- 2858 lines, over the 800 this package sets for NEW code.
   The limit is a boundary, not a rewrite mandate: splitting this file is a change with its own
   review. `reportUnusedDisableDirectives` turns this line into an error the day that happens. */
import { LedgerGlance, NOT_LOOKED, countSentence, openLabel } from './notificationsCount';
import { TEAM_MANAGE_COMMANDS } from './teamServerManage';
import {
  TeamServerState,
  teamServersBody,
  teamUsageBlock,
} from './teamServerView';
import { ChatDoorRecord } from './chatDoors';
import { ChatPriceOf, ChatSpendRow, ChatVendorOf, chatSpend } from './chatSpendRows';
import { ChatTurnRecord } from './chatUsage';
import { escapeHtml } from './escapeHtml';
import { type BackupViewInput, backupBlockHtml, backupModel } from './backupView';
import { describedBy } from './catalogShell';
import { jsonForScript } from './webviewHtml';
import { focusLiteral, type PanelFocus } from './focusSpot';
import { TYPING_QUIET_MS } from './typingHold';
import { focusRestoreScript, typingScript } from './typingScript';
import { activeQuestionsBody } from './activeQuestions';
import type { QuestionConsult } from './questionConsults';
import { BLANK_REGIONS, LIVE_REGION_IDS, liveRegion, type Regions, type SectionSpec, sidebarBody, sidebarKey } from './panelSurface';


import { SELECT_SEARCH_CSS, selectSearchScript } from './selectSearch';
import { BUSY_BAR, BUSY_CSS, busyMarkScript } from './busyMark';
import { type BusySnapshot, IDLE } from './busySnapshot';
import type { Phrase } from './phrases';
import { phraseColours } from './phrases';
import { ROLE_TONE_CSS, roleTone } from './roleTone';
import { menuReadyScript, MENU_BASE_CSS, MENU_SECTION_CSS, menuTitle } from './sidebarMenu';
import { runtimeOnServer, runtimeSkewNote } from './runtimeSince';
import { availabilityOf, ProviderHealth, ProvidersAnswer } from './providers';
import { ChatSettings, chatSettingsFrom } from './chatSettings';
import { consultantBody } from './consultantView';
import type { ClientRegistration } from './setupTab';
import type { MoveRecord } from './dataMove';
import type { RolesEmbedState } from './rolesEmbed';
import type { RoleModelsRead } from './roleModels';
import type { ConsultantHealthState } from './consultantHealthState';
import { CONSULTANT_HEALTH_CSS, COPY_COMMANDS } from './consultantHealthView';
import { consultantRuntimeSkewNote, consultantSkewNote, vaultKeyNote } from './consultSettings';
import { consultantsManyNote } from './consultantsWire';
import type { AlsoMemory } from './consultantAlsoMemory';
import { chatProvidersFromPresets, type ChatProviderList } from './chatModels';
import { mainPrompt } from './chatPresets';
import { ON_EXHAUSTED_CHOICES, gateNotes } from './onExhaustedPanel';
import { GATE_LANGUAGES } from './gateLanguage';
import { DEFAULT_GATE_VIEW, GATE_VIEW_SETTINGS, type GateView } from './gateView';
import { CoaiSettings, LANGUAGES, OnExhausted, enabledCodeRoles, keptPerSide, roleIsOn } from './settingsShape';
import { type GateAsker, type GatesRead, gatesBody, LOOK_BUTTON, type OtherGates } from './gatesList';
import { HELP, HelpKey } from './help';
import { DEFAULT_API_DIALECT, dialectChoices } from './apiRuntime';
import { featureNote, reviewsFeatures } from './featureGate';
import { help, segmentedRadio } from './panelControls';
import { allowedModelsFor, ModelChoice, RemoteProvenance, Runtime } from './models';
import { CONVENTIONS_ROLE_SINCE, ROLE_SWITCH_SINCE } from './prompts';
import { ARCHITECTURE_GATE_CODE, DESIGN_GATE_CODE, FEATURE_CODE, PLAN_CODE, RESULT_CODE, RESULT_DOCUMENT, TESTS_CODE, bucketOf, composed, isActive, isBuiltIn, stageOf, type RoleRow } from './roles';
import { CLIENT_TARGETS, clientTargetsLine } from './mcpBlock';
import { DATA_TO_LEAVE, DATA_TO_MOVE, type DataLocation, type StorageSource } from './dataDir';
import { type WatchedDir } from './escalationDirs';
import { roleOnServers } from './serverRoles';
import type { RoundsSnapshot } from './roundCountsCache';
import type { PlanPriceRefusal, PlanPrices } from './planPrice';
import { CUSTOM_ROLES_SINCE } from './rolesBlocks';
import { barWidth, estimated, money, shortDuration, shortNumber, totalsByVendor, UsageEntry, VendorTotals, Window, within } from './usage';
import { RoundRecord } from './rounds';
import { vendorPalette } from './vendorColour';
import { CliStatus, cliStatusNote, updateAvailable, UNKNOWN_CLI } from './cliVersions';
import { SnippetStatus, snippetNote } from './claudeSnippet';
import { ProbeResult } from './claudeModels';
import { asksAnEndpoint, type EndpointListing } from './endpointModels';
import { LocalEngine, remoteWarning } from './localEngines';
import { bugzBody } from './bugzView';
import { bugzInputsOf, bugzPickFrom } from './bugzPick';
import { BugCorpus, EMPTY_CORPUS } from './roundsDb';
import { isReading, notKnownLine, type Parts } from './stillReading';
import { ServerStatus, compareVersions } from './coaiInstall';
import { ModelPrice } from './modelPrices';
import { vaultKeyOf } from './vaultKey';
import { Vendor } from './vendors';
import { qconsultBody } from './qconsultView';
import { QCONSULT_COMMANDS, type RootPlaces } from './qconsultWrite';
import { hostFamily, type HostKind } from './hostSide';
import { storedForThisSide, type PathFamily } from './pathFamily';
import { type PathFinding, findingFor } from './pathFindings';
import { markAttributes, markClass, markNote } from './pathMark';
import { DATA_DIRECTORY, VENDOR_EXECUTABLE, VIBE_HOMES, WATCHED_DIRECTORIES } from './pathSettings';
import { type SidesView } from './sidesSeen';
import { sidesSeenHtml } from './sidesSeenView';
import { droppedFor, type DroppedValue } from './cliPathKeep';
import type { TypedRefusals } from './typedRefusals';
import type { OtherSideDataDirectory } from './otherSideValues';
import { otherSideDataHtml, watchedGroupsHtml } from './serverPathsView';
import { cliPathFieldsHtml, type CliPathFacts } from './cliPathFields';
import { pathSidesOf, type PathSides } from './pathSides';
import { thisSideLabel } from './consultantSides';
import { cardColumns } from './cardColumns';
import { promptPreview } from './promptPreview';
import type { RoundStore } from './roundStores';
import { dataPlacesHtml, type OneFolderResult } from './roundStoresHtml';

/**
 * The panel's HTML, as a pure function of what it shows.
 *
 * <p>Pure and `vscode`-free so the markup is a test rather than something checked by opening a
 * sidebar. Three rules the tests hold: every colour comes from a theme variable, every value that
 * came from a file or a person is escaped — a question is DATA, never markup — and nothing can
 * make the view scroll sideways.</p>
 *
 * <p><b>Labels sit above their controls, never beside them.</b> A sidebar is narrow and its width
 * is the person's choice; a label-and-field row collides the moment they drag it in, and then the
 * whole view scrolls sideways. Stacked fields cannot do that.</p>
 *
 * <p><b>One section per job, and most of them closed.</b> Almost everything here is configured
 * once and never touched again; a wall of it hides the two things that do change — who reviews,
 * and what came back.</p>
 */

export interface PanelState {
  /**
   * What the last look at the notification ledgers found.
   *
   * <p>Optional because every existing fixture predates it and a required field would make each of
   * them a compile error for no gain; absent reads as `NOT_LOOKED`, which is the honest state
   * before the first glance lands rather than a zero pretending to be one.</p>
   */
  readonly notifications?: LedgerGlance;
  readonly settings: CoaiSettings;
  /** How the person likes a gate page: two settings of the window, which the server never gets (issue #1263). */
  readonly gateView?: GateView;
  /**
   * The Team servers this machine knows, with whatever their catalogs last said.
   *
   * <p>It is IN {@link staticKey} rather than a live region: `liveRegions` returns only the regions in
   * `LIVE_REGION_IDS` (questions, rounds, consultations, notifications), so everything else reaches the
   * screen by the repaint. A section that
   * was patched instead would be a section that stops updating the day somebody reorders the DOM.</p>
   */
  /**
   * <p><b>Optional deliberately.</b> The provider always supplies it; a TEST fixture does not, and
   * making it required would have meant editing sixteen of them. That is not a style preference
   * here: these files are stored with CRLF under `core.autocrlf=true`, so any commit that touches
   * one rewrites every line of it — sixteen unreviewable whole-file diffs to add one field nobody's
   * assertions care about. Absent means none, which is what a panel with no Team servers has.</p>
   */
  readonly teamServers?: readonly TeamServerState[] | undefined;
  /**
   * What the SERVER says about each configured reviewer, from `coai-mcp --providers`.
   *
   * <p>Optional, and absent means the server was not asked or could not answer — which badges
   * NOTHING. The panel displays this decision; it does not make it.</p>
   */
  readonly providers?: ProvidersAnswer | undefined;
  /**
   * The consultant's prompt override as it is ON DISK, or empty for the shipped one.
   *
   * <p>A file rather than a setting, so it is read at paint time like the pasted snippet beside it.
   * Optional for the reason {@link teamServers} is: no fixture's assertions care.</p>
   */
  readonly consultPrompt?: string | undefined;
  /**
   * The gate files `coai-mcp --gates-json` listed last (issue #1174), drawn by the two gate sections. Absent until the
   * first read lands; the sections then say they are reading.
   */
  readonly gates?: GatesRead | undefined;
  /** The gate files of the other sides of this window (issue #1217); absent, there are no other sides. */
  readonly otherGates?: OtherGates | undefined;
  /** The terminal session that asks at a gate file (issue #1254); absent, no file is named. */
  readonly gateAsker?: GateAsker | undefined;
  /**
   * The question consultant's shipped prompts' override files as they are ON DISK, by prompt id — read at paint
   * time like {@link consultPrompt} (S4). Absent or empty = the shipped words.
   */
  readonly qconsultPromptOverrides?: Readonly<Record<string, string | undefined>> | undefined;
  /** Where a disk root may not be on this machine — the data folder, the profile, the system folders (D14 c). */
  readonly qconsultPlaces?: RootPlaces | undefined;
  /**
   * The family this window's host spells paths in — what decides which stored paths the page calls the other side's
   * (the "paths per side" plan E1.5). Absent is this extension host's own, which is what the panel always draws; a
   * test names it, so a page is the same on any machine.
   */
  readonly hostFamily?: PathFamily | undefined;
  /**
   * What this window runs on — Windows, WSL2, WSL1, a native Linux host or a Mac — read from the kernel once by the host
   * (`hostKind`). It decides what a Vibe card says about the host: "update
   * coai-mcp" on WSL2 only, a refusal on WSL1 and a native host. REQUIRED, with no fallback: the one fallback there could be
   * — this platform's own — maps every Linux platform to a native host, which would draw the refusal on a WSL2 window.
   * Whoever builds a state says what the window runs on (a test names it, so a page is the same on any machine). `undefined` is the moment before the kernel
   * has answered: nothing is said about the host then.
   */
  readonly hostKind: HostKind | undefined;
  /**
   * The ids of the reviewer rows whose CLI path this side skips as the other side's — `otherSideClis`, decided by the host
   * with the disk (`pathForThisSide`), because this page's modules ask none. Absent draws no note.
   */
  readonly otherSideClis?: readonly string[] | undefined;
  /**
   * The paths of this side that are not where the settings say they are — missing, or unanswerable — as the path watch
   * last published them (`findingsBoard.currentFindings`, the "paths per side" plan E5.4): what the marks on the
   * Question consultant, Models and MCP server places and the counts on their tabs are drawn from. Absent draws none.
   */
  readonly pathFindings?: readonly PathFinding[] | undefined;
  /**
   * The rows whose per-side CLI path an older save dropped while a copy is kept (`CliPathKeeper.dropped`,
   * the "paths per side" plan E4.1): each card draws **Restore** beside its CLI-path field. Absent draws none.
   */
  readonly droppedCliPaths?: readonly DroppedValue[] | undefined;
  /**
   * Text typed into the OTHER side's box and refused, by box (`typedRefusals.ts`, E4.1 / E4.2) — drawn beside the box,
   * never as a toast. Absent draws none.
   */
  readonly typedRefusals?: TypedRefusals | undefined;
  /**
   * The data directory each side of the OTHER family chose for itself, read from its overlay in `globalState` through the
   * side registry (`otherSideValues.ts`, E3.4) — drawn READ-ONLY on Setup › MCP server once both sides are known (E4.3,
   * D2). Never written from here, never `stat`ed. Absent draws none.
   */
  readonly otherSideData?: readonly OtherSideDataDirectory[] | undefined;
  /** Every place where coai keeps data, and what the last "Use one folder" came to (issue #1256). Absent while the block does not show. */
  readonly places?: { readonly here: string; readonly stores: readonly RoundStore[]; readonly result?: OneFolderResult };
  /** The questions the consultants are answering, and those finished a short while ago — Active questions' first stage. */
  readonly qconsults?: readonly QuestionConsult[] | undefined;
  /**
   * What the server says about each caller's consultant, here and on every other side named — the Consultant tab's
   * health blocks (epic 5). Built by `consultantHealthPanel.ts`; optional
   * for the reason {@link teamServers} is.
   */
  readonly consultantHealth?: ConsultantHealthState | undefined;
  /** The Backup block of Setup › MCP server: what `--backup-status` last said, with the last press's answer — `undefined` while that tab is not showing.*/
  readonly backup?: BackupViewInput | undefined;
  /** The last `also` this extension wrote for each caller — what lets the Consultant tab notice an older window took it away (D14). */
  readonly consultAlsoMemory?: AlsoMemory | undefined;
  readonly vendors: readonly Vendor[];
  readonly codexModels: readonly ModelChoice[];
  /** What `agy models` lists on this machine, or none when it could not be asked. */
  readonly agyModels: readonly ModelChoice[];
  /** What the Claude CLI last answered about the families it reaches, if it has been asked. */
  readonly claudeProbe?: ProbeResult | undefined;
  /** True while that answer is being refreshed — seconds of real requests, so it is said. */
  readonly askingClaude?: boolean;
  /**
   * The server binary on the side this panel is running on — the disk, then the binary's own
   * `--version`, then this side's record. Never a record made on another side.
   */
  readonly server: ServerStatus;
  /**
   * Which side that is, as VS Code's remote indicator names it (`WSL: Ubuntu`), or empty for a
   * local window — where there is one side and no need for a word for it.
   */
  readonly side: string;
  /**
   * Whether this side keeps its own settings.
   *
   * <p>Its own field rather than part of {@link CoaiSettings}, because it is the one setting that
   * must NOT be per side: it is the switch, shared by every side, and a switch that could differ
   * per side would let one side hold values another side cannot see.</p>
   */
  readonly perSide: boolean;
  /**
   * The sides this profile has been used on, this window's own and the switch (the "paths per side" plan E2.4) — read
   * from `globalState` on every render, so a side another window stamps appears at the next repaint. Absent (a test, the
   * sidebar) draws Setup › This side without the list.
   */
  readonly sides?: SidesView | undefined;
  /**
   * What is not known yet, by part: still being read, or asked and not answered (issue #1291). Every place that draws such a part says so in its own place,
   * and never what an empty answer would mean. Absent is a state that is whole, as every test and the builder by hand makes it.
   */
  readonly parts?: Parts | undefined;
  /** Which collapsible sections are open. Empty falls back to {@link OPEN_BY_DEFAULT}. */
  readonly openSections: readonly string[];
  /** The Settings tab's text size and tone; absent is the theme's own, as on the help page. */
  readonly uiScale?: number;
  readonly textTone?: number;
  /** The newest published server version, or empty while it is unknown or unreachable. */
  readonly latestServerVersion: string;
  /**
   * Where THIS WINDOW keeps its data, and what to say about it — issue #115.
   *
   * <p>Optional for the reason {@link teamServers} is: absent means a fixture that does not care,
   * and the section simply says nothing. The provider always supplies it, including when the side
   * was refused — a refusal is a state this renders, not an exception that empties the panel.</p>
   */
  readonly storage?: DataLocation | undefined;
  /** The newest published Team-server version, or empty. Admins see it; nobody can act on it here. */
  readonly latestTeamServerVersion?: string | undefined;
  /**
   * The local model engine on this machine, probed at repaint.
   *
   * <p>A local reviewer's model list is the only one that cannot be shipped: what is installed is a
   * fact about the machine the panel is running on. A vendor missing from this map has not been
   * probed yet, which is a different sentence from "nothing answered".</p>
   *
   * <p><b>Keyed by VENDOR id, not one for the panel.</b> It was a single engine, probed from
   * `vendors.find(v => v.runtime === 'local')` and handed to every card, so a second local reviewer
   * on another port displayed the first one's models and picking one sent a model that engine does
   * not have. Found by Claude Sonnet 5, 2026-09-02.</p>
   */
  readonly localEngines: Readonly<Record<string, LocalEngine>>;
  /**
   * Whether the installed coai-mcp ranks Bugz by the row's runtime (`--features` lists `bugzRuntime`,
   * the "one model catalog" plan E2.1). Absent: it is not known to, and the picker matches the row id as that binary does.
   */
  readonly rankByRuntime?: boolean;
  /**
   * What the installed coai-mcp's `--features` lists — `undefined` until that answer has SETTLED, which the new Settings
   * page tells apart from an empty list so a cold start never reads as an older binary (the "one model catalog" plan E3.1).
   */
  readonly serverFeatures?: readonly string[] | undefined;
  /**
   * A policy the workspace's `.vscode/settings.json` sets for When the rounds run out, which wins over the choice the
   * panel shows — `undefined` when it sets none, or this side's own overlay is the value in force.
   */
  readonly workspacePolicy?: OnExhausted | undefined;
  /**
   * EVERY catalog row, the ones that review nothing included — `vendors` is the reviewers only
   * (`isReviewerRow`). The Settings page's tabs read this one (the "one model catalog" plan E4, epic 3's missed row).
   */
  readonly catalogRows?: readonly Vendor[];
  /** Whether each MCP client registers coai, read from its own config file (`setupTab.ts`, E4.5). */
  readonly mcpClients?: readonly ClientRegistration[] | undefined;
  /** The data folder's last move, as this side remembers it across a reload (`moveRecord.ts`, E4.5). */
  readonly lastDataMove?: MoveRecord | undefined;
  /** The review roles as the Settings page's Roles & prompts draws them (`rolesEmbed.ts`, E4.3) — read only while it can be shown. */
  readonly roles?: RolesEmbedState | undefined;
  /** coai's own role table (`coai-mcp --roles --format json`) as Setup › Role models draws it (`roleModels.ts`) — `undefined` until the first read lands. */
  readonly roleModels?: RoleModelsRead | undefined;
  /** When each control the Settings page marks "new" was first seen in this profile (`newTags.ts`). */
  readonly firstSeen?: Readonly<Record<string, number>>;
  /** The time the state was gathered — what a "new" mark is measured against. Absent: the moment the page is drawn. */
  readonly now?: number;
  /**
   * What an endpoint row's own `GET /models` answered when ≡ was pressed, per row id — kept with what it
   * was asked WITH, so the card uses it only while the row still matches (`listingFor`). Optional: a
   * state built without one has asked nothing, which is the honest default.
   */
  readonly endpointListings?: Readonly<Record<string, EndpointListing>> | undefined;
  /** The rows whose ≡ ask is in flight, so the card says "asking" instead of going quiet. */
  readonly askingEndpoints?: readonly string[] | undefined;
  /**
   * The engines behind the CONSULTANT rows, keyed by the ENDPOINT each row stores.
   *
   * <p>A second map rather than the one above, because the two are keyed by different things and
   * the section they serve holds no reviewer rows: since story C5 a consultant is a definition with
   * its own endpoint, and two callers pointing at one engine share its answer.</p>
   *
   * <p>The name is the one the consultant section's own state uses. It was `consultEngines` here and
   * `enginesByEndpoint` there — two names for one value across a boundary, which is how a name stops
   * meaning anything. (Round 2.)</p>
   */
  readonly enginesByEndpoint?: Readonly<Record<string, LocalEngine>> | undefined;
  /**
   * What the corpus holds and what the last collector run made of it.
   *
   * <p>Optional for the reason {@link teamServers} is: the provider always supplies it and test
   * fixtures do not. Absent means the server has not been asked, which the section renders as
   * exactly that — never as "there is no material", which is a different and untrue sentence.</p>
   */
  readonly bugz?: BugCorpus | undefined;
  /**
   * The corpus has been asked for and has not answered: the Bugz card says it is loading, rather than "not read" (which is the
   * answer of a server that is not installed). It is so until the read lands (`panelReads.ts`); absent means not loading.
   */
  readonly bugzLoading?: boolean;

  /**
   * What the coai snippet pasted into this workspace is, next to what this build hands out.
   *
   * <p>`older` and `ahead` produce a line; `current` only when its notes say something (another conventions source, a
   * CLAUDE.md that does not import AGENTS.md). A workspace that never adopted the gate is not a problem to report.</p>
   */
  readonly snippetStatus: SnippetStatus;
  /**
   * The published list price per catalog ROW id (`priceBook.cardPrices`): each row's own model on its own route — an
   * `api` row's endpoint — so two rows on one model and two endpoints each carry their own rate.
   *
   * <p>Shown as the rate fields' placeholder and used for the money when they are empty. It is a
   * LIST price, not a bill: reviews here run on a subscription, so this is what the tokens would
   * have cost through an API. Anything typed wins over it.</p>
   */
  readonly cardPrices: Readonly<Record<string, ModelPrice>>;
  /**
   * The rounds each Models card's line counts — the CACHED snapshot,
   * never a read of its own (`roundCountsCache.ts`); absent before the first read, and the card then says nothing.
   */
  readonly roundsSnapshot?: RoundsSnapshot | undefined;
  /**
   * The monthly plan prices typed on Setup › Team servers, by `<server>/<vendor>` (story 6.2 of
   * the "every round is counted" plan, `planPrice.ts`) — absent or empty when none is typed.
   */
  readonly planPrices?: PlanPrices | undefined;
  /** The last plan price refused at its card, drawn beside the box with what was typed — absent when none was. */
  readonly planPriceRefusal?: PlanPriceRefusal | undefined;
  /**
   * Each vendor's installed and published CLI version, by vendor id.
   *
   * <p>Absent, or both fields empty, is a legitimate answer — an offline machine, a CLI that is not
   * installed, a vendor this build has no official version source for — and it renders as a grey
   * button rather than as an error.</p>
   */
  readonly cliStatus: Readonly<Record<string, CliStatus>>;
  /**
   * The four settings the chat feature owns.
   *
   * <p>Optional for the same reason {@link teamServers} is: the provider always supplies it, and
   * sixteen test fixtures predate it. Absent means the defaults, which is what a panel that has
   * never been touched shows anyway.</p>
   *
   * <p>Its own field rather than part of {@link CoaiSettings} because it has its own reader —
   * `chatSettingsFrom` — and the command uses that reader without a panel in sight. Two readers for
   * one set of keys is the drift this repository has already paid for twice.</p>
   */
  readonly chat?: ChatSettings | undefined;
  /**
   * The phrases a person keeps, so the section can offer them as buttons.
   *
   * <p>Optional, like every list added after this type existed: sixteen test fixtures build a
   * `PanelState` and none of them care about phrases.</p>
   */
  readonly phrases?: readonly Phrase[] | undefined;
  /**
   * The `data-setting` name of the control that had focus when this paint could no longer be
   * withheld — so the page can put the caret back where the person left it.
   *
   * <p>Optional, like {@link PanelState.chat}: absent means nothing was focused, which is the
   * ordinary paint. Only ever a setting NAME; {@link panelHtml} refuses anything else before it can
   * reach the page's script.</p>
   */
  readonly focus?: PanelFocus | undefined;
  /**
   * What the host has in flight when this page is BUILT — set beside the caret in the paint, never in the paint key
   * (`inFlight.ts`). Absent is idle. The page starts its busy mark from it, after what is left of the delay.
   */
  readonly busy?: BusySnapshot | undefined;
}

/**
 * The control that had focus when a paint could no longer be withheld, and where its caret was.
 *
 * <p>`id` is `setting|vendor|role`, not the setting name alone: a role-keyed control and a
 * vendor-keyed one both carry `data-setting="rounds"`, so a name would refocus whichever of them
 * the document happened to hold first. The page builds this id from its own attributes and compares
 * it as DATA — it is never put into a selector, so nothing here can become one.</p>
 *
 * <p>A box also comes back with the direction of its selection and how far it was scrolled, which only a text area has to give.</p>
 */
export type { PanelFocus } from './focusSpot';

/**
 * How long a textarea waits after the last keystroke before its value is written.
 *
 * <p>One write per pause rather than one per key. Short enough that leaving the window cannot
 * plausibly cost a sentence, long enough that a fast typist does not produce a write per character.
 * The value is flushed at once on blur, on the panel being hidden and on the page unloading, so this
 * is the delay for somebody who stops typing and does nothing else at all. A paint that would read the settings in that delay
 * is made to wait for the write instead (`settleEdits`, panelProvider.ts), and the page saves what it holds when the host asks
 * before a paint (typingScript.ts).</p>
 */
export const SAVE_AFTER_MS = 400;

/**
 * How long a full repaint may be withheld from a focused control in which NOBODY TYPES before it lands anyway.
 *
 * <p>Absolute, from the moment focus was gained — not renewed by focus moving. `focusout` is not guaranteed: switch to
 * another application mid-sentence and the panel would never learn the box was abandoned. A person who TYPES is held
 * for longer than this, by another clock: the page reports typing, and a repaint waits while the last key is younger
 * than `TYPING_QUIET_MS` (`typingHold.ts`), and before one lands under a focused text control the page is asked
 * (`surfaceSlot.ts`). What the cap leaves unprotected is a box nobody has typed in, which holds nothing but what was saved.</p>
 */
export const REPAINT_HOLD_MS = 30_000;

/**
 * Whether a repaint must wait, because a control is being edited and the hold has not run out.
 *
 * <p>Pure, and outside `vscode` on purpose: it is half of the one decision every surface makes — repaint,
 * or patch the live regions — and `SurfaceSlot.paint` (`surfaceSlot.ts`) makes it with this and the
 * paint key, where a test can call both.</p>
 *
 * <p>Two clocks, either of which holds: the focus (half a minute from the first focus) and the typing (two seconds from the
 * last key, whatever the age of the focus).</p>
 *
 * @param editingSince when a control gained focus, or 0 when none has it
 * @param lastKeyAt when the page last reported typing in it, or 0 when it has not
 */
export function withholdsRepaint(editingSince: number, now: number, lastKeyAt = 0): boolean {
  return holdRemaining(editingSince, now, lastKeyAt) > 0;
}

/**
 * How much longer the two clocks of {@link withholdsRepaint} hold a paint: the later of the focus's end and the quiet time's end, or 0 when nothing holds.
 *
 * <p>The ONE number a slot arms its timer for, so "is it held" and "when to look again" cannot disagree.</p>
 */
export function holdRemaining(editingSince: number, now: number, lastKeyAt = 0): number {
  if (editingSince <= 0) {
    return 0;
  }
  const typing = lastKeyAt > 0 ? lastKeyAt + TYPING_QUIET_MS - now : 0;

  return Math.max(0, editingSince + REPAINT_HOLD_MS - now, typing);
}

/**
 * Nothing is open before anyone touches anything.
 *
 * <p>The panel opens as a list of headings that fits in one glance, and you expand what you came
 * for. Two sections open was still a wall on a narrow sidebar — and this is a panel you configure
 * once and afterwards only visit when something is waiting on you.</p>
 */
export const OPEN_BY_DEFAULT: readonly string[] = [];

/**
 * Every section of the panel, as data: its id, its heading, the webview it is drawn on, and its body.
 *
 * <p>One declaration for the page AND its paint key (`panelSurface.ts`), so the two cannot disagree
 * about what the page shows. A body is handed the live regions to embed; they are blank when a key is
 * being built, which is what keeps a moving round or a waiting question from reloading the webview.</p>
 */
export const PANEL_SECTIONS: readonly SectionSpec<PanelState>[] = [
  // The SIDEBAR: what is happening now, and the two tools a person reaches for while it happens — in the
  // order the operator named them (D1).
  { id: 'notifications', title: menuTitle('notifications'), surface: 'sidebar', body: (_state, live) => liveRegion('notifications', live) },
  // The design and architecture gate files (issue #1174), where Active gates and Active consultations were: each lists
  // its files from `coai-mcp --gates-json`, waiting ones first; a running round is in the Rounds log and the mod band.
  // The cadence section is gone (owner, 2026-11-23: removed in v2). The titles and the order are `sidebarMenu.ts`'s: the
  // shell's own menu draws the same headers before this code has loaded.
  { id: 'designGates', title: menuTitle('designGates'), surface: 'sidebar', tool: LOOK_BUTTON, body: (_state, live) => liveRegion('designGates', live) },
  { id: 'architectureGates', title: menuTitle('architectureGates'), surface: 'sidebar', tool: LOOK_BUTTON, body: (_state, live) => liveRegion('architectureGates', live) },
  { id: 'manualTests', title: menuTitle('manualTests'), surface: 'sidebar', tool: LOOK_BUTTON, body: (_state, live) => liveRegion('manualTests', live) },
  { id: 'phrases', title: menuTitle('phrases'), surface: 'sidebar', body: (state) => phrasesBody(state.phrases ?? []) },
  { id: 'bugz', title: menuTitle('bugz'), surface: 'sidebar', body: (state) => bugzSection(state) },
];

/**
 * The Consultant tab: the skew notes, who each caller asks, and when. Its running consultations are in the sidebar, under
 * Active consultations.
 *
 * @param callerRows each caller's pick from the catalog (`consultantPicksHtml`, E4.2), drawn under the switch
 */
export function consultantSection(state: PanelState, callerRows: string): string {
  return consultantSkew(state)
    + vaultKeySplit(state)
    // Each caller's pick carries its own health block (`consultantPicks.ts`); the body draws the switch, the caps and
    // the prompt around the picks.
    + consultantBody(state.settings.consult, { consultPrompt: state.consultPrompt, promptNotKnown: notKnownLine(state, 'consultPrompt', PROMPT_NOT_READ), vibeHomes: state.settings.vibeHomesDirectory,
      vibeHomesFinding: findingFor(state.pathFindings ?? [], VIBE_HOMES.id, state.settings.vibeHomesDirectory) }, callerRows);
}

/** The Question consultant tab: the rows, the prompts, the folders, the mode and the limits. Its live questions are in the sidebar. */
export function questionConsultantSection(state: PanelState, pickFrom: readonly Vendor[]): string {
  return qconsultBody(state.settings.qconsult, {
    // EVERY catalog row, not only the reviewers: since epic 1 a question row refers to an `ask-<id>` row that reviews
    // nothing, and resolved against the reviewers it read as having no runtime and could not be switched on.
    vendors: state.catalogRows ?? state.vendors,
    pickFrom,
    serverVersion: state.server.version,
    promptOverrides: state.qconsultPromptOverrides,
    promptsNotKnown: { all: notKnownLine(state, 'qconsultPrompts', PROMPT_NOT_READ), one: `<p class="hint" role="status">${PROMPT_NOT_READ}</p>` },
    placesReading: isReading(state, 'qconsultPlaces'),
    places: state.qconsultPlaces,
    findings: state.pathFindings,
    // The folders in three groups once both sides are known, the typed box's refusal beside it (paths per side E4.2).
    sides: pathSidesOf(state.sides, state.hostFamily ?? hostFamily()),
    refusals: state.typedRefusals,
    // While this side keeps its own folders the other side's typed box is not drawn (E4's own review, item 1).
    ownSettings: keptPerSide(state.perSide, 'qconsultRoots'),
  });
}

/** The Bugz section: the corpus, the ranking picker and the ingest server. */
function bugzSection(state: PanelState): string {
  // The rows ticked Bugz on Models (E5.1 step 2) — every catalog row read, a catalog-only `bugz-local` included, since
  // the reviewer list hides those — and only those the ranking allowlist accepts: the pass reads findings that are not
  // anonymised, and the collector refuses anything else anyway.
  const pick = bugzPickFrom(bugzInputsOf(state));

  return bugzBody({
    corpus: state.bugz ?? EMPTY_CORPUS,
    models: pick.offered,
    stranded: pick,
    // From CONFIGURATION, which is where the picker writes. They were read from panel fields
    // for one commit, and nothing assigned those fields — so choosing a model did nothing.
    model: state.settings.bugzModel,
    server: state.settings.bugzServer,
    loading: state.bugzLoading === true,
  });
}

export function panelHtml(state: PanelState, nonce: string, nowMs: number = Date.now()): string {
  const open = state.openSections.length === 0 ? OPEN_BY_DEFAULT : state.openSections;

  return pageDocument(sidebarBody(PANEL_SECTIONS, state, open, liveRegions(state, nowMs)), nonce, state.focus, NO_EXTRA, state.busy ?? IDLE);
}

/**
 * What a page adds to the shared document: its own rules after the shared ones, and its own script BEFORE
 * the shared wiring — so a page that decides what is visible (the Settings tab's held tab) has decided it
 * by the time the shared script puts a caret back.
 */
export interface PageExtra {
  readonly css: string;
  readonly script: string;
  /**
   * The webview's `cspSource`, for the ONE page that loads files of the extension (the Settings tab, for its Prompts & Commands and Plans tabs: the "settings tabs" plan, D2). It is added to `script-src` and
   * `style-src` and to nothing else; the files it can reach are the ones under the panel's `localResourceRoots`, which is `dist/pages` and nothing more. Absent on every other page.
   */
  readonly cspSource?: string;
}

const NO_EXTRA: PageExtra = { css: '', script: '' };

/** The content policy of a panel page: the sidebar's, and the Settings tab's with its one added source. */
export function pagePolicy(nonce: string, cspSource?: string): string {
  const source = cspSource === undefined || cspSource === '' ? '' : ` ${cspSource}`;

  return `default-src 'none'; style-src 'unsafe-inline'${source}; script-src 'nonce-${nonce}'${source};`;
}

/**
 * The document every panel page is: one CSP, one stylesheet, one script — the sidebar's, and the
 * Settings tab's, which draws the same sections with the same controls and therefore needs exactly the
 * same `data-setting` / `data-command` / focus wiring. A page adds to it
 * through {@link PageExtra}; it never gets a copy of it.
 */
export function pageDocument(
  body: string, nonce: string, focus: PanelFocus | undefined, extra: PageExtra, busy: BusySnapshot = IDLE,
): string {
  return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy"
      content="${pagePolicy(nonce, extra.cspSource)}">
<style>${CSS}${extra.css}</style>
</head>
<body>
${BUSY_BAR}
${body}
<script nonce="${nonce}">
  const vscode = acquireVsCodeApi();
  // The page's OWN script first — before the caret is put back below. The Settings tab opens its held
  // tab here, and a caret restored into a pane that is not shown yet is a focus the browser refuses.
${extra.script}
${busyMarkScript(busy)}

  // What names ONE control. A role-keyed control and a vendor-keyed one can share a setting name,
  // so a name alone would refocus whichever of them the document holds first.
  // The CALLER is part of it too: four consultant rows share one setting name, so without it a
  // repaint mid-edit would put the cursor back in whichever of them the document holds first.
  // And the PLACE, in a fifth part that FOCUS_ID allows: the several pickers of one caller share the setting and the caller.
  const idOf = (el) => el.dataset.setting + '|' + (el.dataset.vendor || '') + '|' + (el.dataset.role || '')
    + '|' + (el.dataset.caller || '') + (el.dataset.position ? '|' + el.dataset.position : '');
  const posted = new Map();
  // What each control last held that was a REAL value. A sentinel is a request, not a choice, so the
  // control goes straight back to this when one is picked: nothing is written, so no repaint is
  // coming, and a cancelled prompt would leave a dropdown sitting on an option that is not a vendor.
  // (gemini, C6's plan round — \`__other__\` has had the same hole since it shipped.)
  const real = new Map();
  const save = (el) => {
    const value = el.type === 'checkbox' ? el.checked : el.type === 'number' ? Number(el.value) : el.value;
    if (value === '__other__') {
      // Not a model — a request to type one; the input box comes from the provider side.
      el.value = real.get(el) || '';
      send({ type: 'command', command: 'customModel', id: el.dataset.vendor }, el);
      return;
    }
    // \`change\` compares with the value the control had when it gained FOCUS, not with the value
    // last sent — so typing, pausing past the write, then blurring wrote the same string twice.
    if (posted.get(el) === value) {
      return;
    }
    real.set(el, value);
    posted.set(el, value);
    // Through \`send\`: a write is numbered, and the control wears the busy mark if the host takes long (busyMark.ts).
    send({ type: 'setting', key: el.dataset.setting, value,
           vendor: el.dataset.vendor, role: el.dataset.role,
           caller: el.dataset.caller,
           // Which of the caller's consultants (the Consultant tab's pickers, one per consultant); no member at all elsewhere.
           ...(el.dataset.position === undefined ? {} : { position: el.dataset.position }),
           // Only on a dropdown: its value is a string like typed text's, and a refused one
           // snaps back where typed text must not (the follow-up to PR #561).
           ...(el.tagName === 'SELECT' ? { control: 'select' } : {}) }, el);
  };
  // The caret is read by 'placeOf' (typingScript.ts): a number field has none to read.
  const reportFocus = (el, editing) => sendFocus(el, editing);

  // A textarea fires \`change\` at BLUR, so everything typed before that lived only in the DOM — and
  // a repaint, which can land from five causes that are nobody's doing, threw the DOM away with it.
  // A textarea is written as it is TYPED now: one message per pause rather than one per key, and
  // flushed the moment the box is left, the panel is hidden, or the page goes away. A select and a
  // checkbox keep \`change\` alone — a dropdown must not save half-chosen.
  let waiting = null;
  let timer = 0;
  const forget = () => {
    if (timer !== 0) {
      clearTimeout(timer);
      timer = 0;
    }
    waiting = null;
  };
  const flush = () => {
    const el = waiting;
    forget();
    if (el !== null) {
      save(el);
    }
  };

  for (const el of document.querySelectorAll('[data-setting]')) {
    // Seeded from the page, because the first sentinel a person picks comes before any save: without
    // this the dropdown would fall back to blank instead of to the vendor it was showing.
    real.set(el, el.type === 'checkbox' ? el.checked : el.value);
    el.addEventListener('change', () => {
      forget();
      save(el);
      // A chosen dropdown RELEASES the repaint it was holding. The hold is half a minute and
      // \`focusin\` on any control starts it, a \`<select>\` included — so choosing a provider saved
      // the setting and then sat on the paint until focus left the dropdown, while the model select
      // beside it still listed the previous provider's models. The hold protects text that lives
      // only in the DOM; a dropdown has none, because its value is saved by the line above.
      if (el.tagName !== 'TEXTAREA') {
        reportFocus(el, false);
      }
    });
    if (el.tagName === 'TEXTAREA') {
      el.addEventListener('input', () => {
        waiting = el;
        if (timer !== 0) {
          clearTimeout(timer);
        }
        // The caret rides along with the write, so a paint that lands later puts it back where it
        // is rather than at the end — and it costs no message of its own.
        timer = setTimeout(() => { timer = 0; flush(); reportFocus(el, true); }, ${SAVE_AFTER_MS});
      });
    }
    el.addEventListener('focusin', () => reportFocus(el, true));
    el.addEventListener('focusout', (event) => {
      // The value first, ALWAYS, and the release second: the provider repaints when it hears the
      // release, and a repaint that overtook the write would re-stamp the box from the value being
      // replaced — the very symptom this fixes.
      flush();
      // Tabbing from one control to the next is not a moment to rebuild the page. The focusout of
      // the control being left arrives before the focusin of the one being entered, so a release
      // here would repaint over a caret that is on its way.
      // A list's search box counts as a control here: tabbing into it from its own select is not a release either.
      const next = event.relatedTarget;
      if (next && next.dataset && (next.dataset.setting !== undefined || next.dataset.searchFor !== undefined)) {
        return;
      }
      reportFocus(el, false);
    });
  }
  // Neither is a blur, and both can be the last thing that happens to this page.
  // The box that saves when it is left is saved here too: a page that is hidden holds nothing back.
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'hidden') {
      flushTyped();
    }
  });
  window.addEventListener('pagehide', () => flushTyped());
${typingScript()}
${selectSearchScript(['', '__other__'])}

${focusRestoreScript(focusLiteral(focus))}
  for (const el of document.querySelectorAll('.section')) {
    el.addEventListener('toggle', () =>
      vscode.postMessage({ type: 'section', id: el.dataset.section, open: el.open }));
  }
  // ONE binder, for the first paint and for every region patched afterwards. It is called with the
  // element whose contents were just REPLACED, never on a tick that changed nothing: addEventListener
  // adds, it does not replace, so a handler re-bound on every five-second tick means one click posts
  // a dozen messages and opens a dozen windows. (codex, the S5 code round — and the same defect was
  // already there for the questions region, three lines away, so both are fixed here.)
  function bindCommands(within) {
    for (const el of within.querySelectorAll('[data-command]')) {
      el.addEventListener('click', () =>
        send({ type: 'command', command: el.dataset.command, id: el.dataset.id }, el));
    }
  }
  bindCommands(document);

  // Live updates arrive as HTML for the regions that change on their own — the questions, the rounds in
  // flight, the consultations and the notifications (LIVE_REGION_IDS). Patching them leaves every other control ALONE,
  // which is the whole point: assigning the panel's html reloads the webview, and a reload
  // closes any open dropdown. This is what stopped the pickers snapping shut mid-choice.
  // What each region showed last. Identical markup is not re-applied: replacing it recreates
  // every element and drops the scroll position, and "nothing changed" is the common case on a
  // five-second tick.
  // SEEDED from what the page was rendered with, not empty. Starting empty made the first live
  // message replace every region even when its HTML was identical to what was already there —
  // one guaranteed DOM rebuild per paint, which is the exact cost this comparison exists to avoid.
  // (CodeRabbit, on the pull request.)
  // ONE loop over the regions the host declares, written into the script as a literal — it was four
  // copied blocks, one per region, and a fifth region would have been a fifth copy (2026-09-29).
  const liveRegionIds = ${jsonForScript(LIVE_REGION_IDS)};
  // The copy controls a copied message may relabel — a phrase, and the consultant's allow rule (epic 5).
  const copyCommands = ${jsonForScript(COPY_COMMANDS)};
  // Replaced, never mutated in place: each change makes a new record of what the regions show.
  let lastLive = {};
  for (const id of liveRegionIds) {
    lastLive = { ...lastLive, [id]: document.getElementById('live-' + id)?.innerHTML ?? '' };
  }
  window.addEventListener('message', (event) => {
    const message = event.data;
    // A phrase that reached the clipboard, said on the button that was pressed. It arrives AFTER the
    // write resolved — the click itself never changes the label, because a button that says Copied
    // on the press says it just as confidently when the write failed.
    if (message?.type === 'copied') {
      // The button is FOUND by comparing its own dataset, never by building a selector out of the
      // id. An id is a person's string: interpolating it makes a selector that throws on a bracket
      // and misses on a quote, and the sanitising that was there to prevent that was itself a broken
      // regex that swallowed the rest of this handler. Four reviewers, one root cause.
      const wanted = String(message.id ?? '');
      // WHICH copy: a message naming no command is the phrase one, as every host before the consultant's snippet
      // sent it. Only a copy command on the list may be named — a selector is built from it, and from nothing else.
      const command = message.command === undefined ? 'copyPhrase' : String(message.command);
      if (!copyCommands.includes(command)) {
        return;
      }
      const all = document.querySelectorAll('[data-command="' + command + '"]');
      for (const pressed of Array.prototype.slice.call(all)) {
        if (pressed.dataset.id !== wanted || pressed.dataset.said === '1') {
          continue;
        }
        const was = pressed.textContent;
        pressed.dataset.said = '1';
        pressed.textContent = 'Copied';
        setTimeout(() => {
          pressed.textContent = was;
          delete pressed.dataset.said;
        }, ${COPIED_FOR_MS});
      }

      return;
    }
    if (message?.type !== 'live') {
      return;
    }
    // Each region compared before it is written — an identical innerHTML assignment still rebuilds the DOM —
    // and re-bound exactly when it was replaced: the controls inside it die with the markup they lived in.
    for (const id of liveRegionIds) {
      const region = document.getElementById('live-' + id);
      const html = message[id];
      if (region !== null && typeof html === 'string' && html !== lastLive[id]) {
        lastLive = { ...lastLive, [id]: html };
        // What a person is typing in this region, and where the focus is, outlive the patch where the page has boxes in one (teamManageScript.ts).
        const putBack = typeof keepIn === 'function' ? keepIn(region) : () => undefined;
        region.innerHTML = html;
        bindCommands(region);
        putBack();
      }
    }
  });
  // LAST: this document is ready to hear what is running. Anything announced while it was being built reached the
  // document it replaced (busyMark.ts).
  vscode.postMessage({ type: 'ready' });
${menuReadyScript()}
</script>
</body>
</html>`;
}

/** What the section shows when nothing has been configured — the reader's own fallbacks. */
export const DEFAULT_CHAT: ChatSettings = chatSettingsFrom(() => undefined);

/**
 * The option for a model the settings NAME and the chat cannot use.
 *
 * <p>Without it the browser falls back to the first option and the section reads "the first one that
 * can answer" while `settings.json` says `codex` — a panel describing a state that is not the one
 * the command will refuse. Selected, so what is configured is what is shown; disabled, so it cannot
 * be chosen again once it is left. Three reviewers raised this from three directions on one round.</p>
 */
/** One `<option>`, selected when it is the chosen one. Escaped, because every label here is data. */
function chatOption(value: string, label: string, chosen: string): string {
  return `    <option value="${escapeHtml(value)}"${value === chosen ? ' selected' : ''}>${escapeHtml(label)}</option>`;
}

function strandedOption(chosen: string, offered: readonly { readonly id: string }[], reason: string): string {
  if (chosen.length === 0 || offered.some((one) => one.id === chosen)) {
    return '';
  }

  return `    <option value="${escapeHtml(chosen)}" selected disabled>${escapeHtml(chosen)} — ${escapeHtml(reason)}</option>`;
}

/**
 * The chat's models as providers — which can answer, and which cannot and why — with the panel's OWN catalog in it.
 * Both Settings pages draw from it (the "one model catalog" plan E4.6b).
 *
 * <p>The half the "provider then model" plan left open: three of the four model sources are FETCHED rather than read —
 * the codex and agy CLIs' own lists and a Team server's allowlist — and all three are already in hand HERE. The chat
 * command builds the same list with them empty, so a row whose models must be discovered offers only what it is set
 * to. A `local` row cannot chat at all (`canChat`), so the engine that would name its models is never consulted:
 * passing one would be passing a value nothing on this path can read.</p>
 */
export function chatProviderListFor(chat: ChatSettings, state: PanelState): ChatProviderList {
  return chatProvidersFromPresets(chat.models, {
    discoveredCodex: state.codexModels,
    discoveredAgy: state.agyModels,
    localEngine: undefined,
    teamServers: state.teamServers ?? [],
  });
}

/**
 * What to ask about the selection, the language the answer comes in, and who presses send — the fields Chat on the
 * Settings page draws (E4.6b).
 */
export function chatSendingFields(chat: ChatSettings): string {
  return `<div class="field">
  ${labelled('chatPromptChoice', 'What to ask about the selection', 'chatPrompt')}
  <select id="chatPromptChoice" data-setting="chatPromptChoice">
${chatOption('', `The main one — ${mainPromptName(chat)}`, chat.promptChoice)}
${chat.prompts.map((preset) => chatOption(preset.id, preset.name, chat.promptChoice)).join('\n')}
${strandedOption(chat.promptChoice, chat.prompts, 'deleted — the main one is being sent')}
  </select>
  <div class="hint">${escapeHtml(promptPreview(chat.prompt))}</div>
</div>
<div class="field">
  ${labelled('chatLanguage', 'Answer in', 'chatLanguage')}
  <select id="chatLanguage" data-setting="chatLanguage">
${LANGUAGES.map((language) => chatOption(language.code, language.label, chat.language)).join('\n')}
  </select>
</div>
<div class="field">
  ${labelled('chatAutoSend', 'Who presses send', 'chatAutoSend')}
  <select id="chatAutoSend" data-setting="chatAutoSend">
${AUTO_SEND_CHOICES.map(([value, label]) => chatOption(value, label, chat.autoSend)).join('\n')}
  </select>
</div>
`;
}

/** Who presses send, as the select offers it. */
const AUTO_SEND_CHOICES: readonly (readonly [string, string])[] = [
  ['keyboard', 'The keybinding sends; the menu waits'],
  ['always', 'Always send at once'],
  ['never', 'Never — always let me press Enter'],
];

/** The main prompt's name — or, with none ticked, the words that are sent. */
function mainPromptName(chat: ChatSettings): string {
  return mainPrompt(chat.prompts)?.name ?? chat.prompt;
}

/**
 * One collapsible section.
 *
 * <p><code>&lt;details&gt;</code> rather than a scripted accordion: keyboard-operable and
 * screen-reader-correct for free, and its arrow cannot get out of step with its own state. The
 * open set is carried in {@link PanelState} because the panel repaints on every change — a
 * section that snapped shut while somebody was typing in it would be worse than no collapsing.</p>
 */
/** How much of a phrase a tooltip carries. Enough to tell two of them apart. */
const HOVER_LIMIT = 300;

/** How long a pressed phrase says *Copied* before it is a button again. */
const COPIED_FOR_MS = 1000;

/**
 * What hovering a phrase shows.
 *
 * <p>More than the first line, and that was a review finding rather than a flourish: two phrases
 * sharing a name — or sharing an opening — are two buttons nobody can tell apart, and the line that
 * distinguishes them is often the second one. Capped, because a tooltip is not a document.</p>
 */
export function hoverFor(phrase: Phrase): string {
  const whole = phrase.text.trim();
  // By CHARACTER, not by code unit: slicing a string of UTF-16 units can cut an emoji or any
  // astral character in half and put a replacement glyph in the tooltip.
  const letters = [...whole];

  return letters.length <= HOVER_LIMIT ? whole : `${letters.slice(0, HOVER_LIMIT - 1).join('')}…`;
}

/**
 * The phrases a person keeps, one button each.
 *
 * <p><b>A button carries the ID, never the words.</b> The list keeps the text and the surface keeps
 * the choice — the rule `chatPromptChoice` already follows — so a phrase exists in exactly one place
 * and cannot drift between two.</p>
 *
 * <p>An empty list says what to do rather than drawing nothing: a section that renders blank reads
 * as broken instead of as empty.</p>
 */
function phrasesBody(phrases: readonly Phrase[]): string {
  // The same allocator over the same ids as the editor tab, which is what makes a phrase the same
  // colour on its button as in its box. Built over the whole LIST, never one button at a time.
  const colour = phraseColours(phrases.map((phrase) => phrase.id));
  const buttons = phrases
    .map((phrase) => `<button type="button" class="run phrase" data-command="copyPhrase" data-id="${escapeHtml(phrase.id)}" style="border-left-color:${colour(phrase.id)}" title="${escapeHtml(hoverFor(phrase))}">${escapeHtml(phrase.name)}</button>`)
    .join('');
  const list = phrases.length === 0
    ? '<div class="hint">No phrases yet. What you keep here becomes a button — press one and it is on the clipboard, ready to paste.</div>'
    : `<div class="phrases">${buttons}</div>
  <div class="hint">Press one and it is on the clipboard. Paste it where you were about to type it.</div>`;

  return `<div class="field">
  ${list}
  <button type="button" class="run" data-command="editPhrases">Edit phrases…</button>
</div>`;
}

/**
 * The count, and the button that opens the page.
 *
 * <p>A LIVE REGION rather than part of `staticKey`, and that is the whole point of it. The
 * escalation watcher calls `onChanged` unconditionally every 5000 ms, so a moving number inside
 * `staticKey` would mean a full `webview.html` reassignment every five seconds in every window —
 * under a repeating fault, which is the case this feature exists for. `withholdsRepaint` does not
 * save it: it is capped absolutely at 30 s, it tracks only `[data-setting]` elements, so a person
 * dragging to select an error message out of THIS very section holds no focus at all, and a
 * rebuild drops the sidebar scroll position.</p>
 */
function notificationsBody(state: PanelState): string {
  const glance = state.notifications ?? NOT_LOOKED;

  return `<p class="status">${escapeHtml(countSentence(glance))}</p>`
    + `<p><button type="button" data-command="showNotifications">${escapeHtml(openLabel(glance))}</button></p>`;
}

/**
 * A visible line when a local reviewer points somewhere that is not this machine.
 *
 * <p>Visible, not a tooltip: the thing being warned about is that source code leaves the machine,
 * and a warning nobody hovers over is a warning nobody reads. Found by this product's own gate
 * reviewing the plan for this feature — the field was advertised for "a box on the network" with
 * nothing anywhere saying what that costs.</p>
 */
function remoteNotice(endpoint: string): string {
  const warning = remoteWarning(endpoint);

  return warning.length === 0 ? '' : `    <div class="stale remote">${escapeHtml(warning)}</div>`;
}

/** A published rate in the box, greyed as a placeholder — visibly not somebody's own number. */
function ratePlaceholder(perMillion: number | undefined): string {
  return perMillion === undefined || perMillion <= 0 ? '—' : String(perMillion);
}

/**
 * Where the number in the box came from, said out loud.
 *
 * <p>The distinction matters more than the number: a rate somebody typed is a fact about their
 * account, and a public list price is what these tokens would have cost through an API. The panel
 * must never let the second be mistaken for the first — which is the same reason the money it
 * produces keeps its tilde.</p>
 */
function rateNote(model: string, price: ModelPrice | undefined): string {
  if (price === undefined) {
    return `What this vendor bills per million tokens, in and out. No public list carries a price for ${model.length === 0 ? 'this model' : model}, so this one has to come from you.`;
  }
  const list = price.source === 'openrouter' ? "OpenRouter's model list" : "LiteLLM's public price file";

  return `Empty uses the published list price for ${model} — $${price.inPerMillion} in / $${price.outPerMillion} out per million, from ${list}. That is what these tokens would cost through an API, not what you were billed: reviews here run on your subscription. Type a rate to use your own, per field.`;
}

/**
 * What a screen reader says, which cannot be a colour.
 *
 * <p>The green is the fast signal and it is never the only one: the label and the tooltip both
 * carry the same fact in words.</p>
 */
function updateLabel(id: string, cli: CliStatus): string {
  if (cli.reading !== undefined) {
    return cliStatusNote(id, cli);
  }

  return updateAvailable(cli.installed, cli.latest)
    ? `Update the ${id} CLI to ${cli.latest}`
    : `The ${id} CLI is up to date`;
}

/** The part of the state that lists the models of a runtime, for those whose own CLI is asked. */
const MODEL_LIST_OF: Readonly<Partial<Record<Runtime, string>>> = { codex: 'codex', antigravity: 'agy' };

/** In the place of a prompt's box: an empty box means the shipped prompt, and what is typed into it is saved over the file. */
const PROMPT_NOT_READ = 'This prompt file could not be read, so it is not shown: an empty box would be saved over it. It is read again when this page is shown again.';

/**
 * What each Models card needs beyond its row (the "one model catalog" plan E3.2).
 */
export function cardContextFor(state: PanelState): (vendor: Vendor) => CardContext {
  // Built ONCE, from the whole configured list: "no two reviewers share a colour" is a statement
  // about the list, and it cannot be decided one card at a time.
  const colour = vendorPalette(state.vendors.map((v) => v.id));
  // Once, not per card: a server that is absent or cannot be versioned is not called old.
  const serverVersion = state.server.kind === 'known' ? state.server.version : '';
  // The host's disk and drive, in the family the page is drawn for (a test names it; absent is this host's).
  const family = state.hostFamily ?? hostFamily();
  // ONE source for the host, never mixed with the path family (which cannot tell WSL from a desktop Linux or a Mac).
  const host = state.hostKind;
  const otherSides = state.otherSideClis ?? [];
  // Once for the page: every card draws one field or two by the same decision (E4.1, E2's `twoPathFields`).
  const sides = pathSidesOf(state.sides, family);

  return (v) => ({
    colour: colour(v.id),
    codexModels: state.codexModels,
    agyModels: state.agyModels,
    claudeProbe: state.claudeProbe,
    askingClaude: state.askingClaude,
    cli: state.cliStatus[v.id] ?? UNKNOWN_CLI,
    price: state.cardPrices[v.id] ?? (isReading(state, 'prices') ? 'reading' : undefined),
    modelsReading: isReading(state, v.runtime === 'local' ? `engine:${v.id}` : MODEL_LIST_OF[v.runtime] ?? ''),
    localEngine: state.localEngines[v.id],
    endpointListing: state.endpointListings?.[v.id],
    askingEndpoint: (state.askingEndpoints ?? []).includes(v.id),
    allowedRemote: allowedModelsFor(v, state.teamServers ?? []),
    reported: state.providers?.reported ?? {},
    // Per card, so the sentence names THIS row (`runtimeOnServer` decides whether there is one).
    runtimeNote: runtimeSkewNote(serverVersion, [v], host),
    // WHAT switches the controls off: the server does not know the runtime. A note about the host rides `runtimeNote` too.
    runtimeHeld: !runtimeOnServer(v.runtime, serverVersion),
    // Per card too: a Team server row and an older server switch the feature box off for different
    // reasons, and the card says which (`featureNote`, story S3.3).
    featureNote: featureNote(v, serverVersion),
    // An api card's per-model settings name the installed server when it is too old for them (S3.8).
    serverVersion,
    kimiAllowNetworkSignIn: host === 'wsl2' || host === 'linux' ? state.settings.kimiAllowNetworkSignIn : undefined,
    otherSideCli: otherSides.includes(v.id) ? family : undefined,
    family,
    // The mark by THIS side's STORED value — what the box draws and the watch keys its finding on (paths per side,
    // E5.4; E3.1: the per-side value for this family when one was saved, else the legacy value).
    missingCli: findingFor(state.pathFindings ?? [], VENDOR_EXECUTABLE.id, storedForThisSide(v, family)),
    sides,
    dropped: droppedFor(state.droppedCliPaths ?? [], v),
    refusals: state.typedRefusals,
    ownSettings: keptPerSide(state.perSide, 'vendors'),
  });
}

/**
 * The shipped vendors that reach their own service and need no base URL.
 *
 * <p>By ID rather than by runtime: `deepseek` and `openrouter` are `codex` too, and a vendor
 * somebody named themselves is `codex` by default — those all need the field. A vendor that is not
 * on this list is asked for an endpoint, which is the safe direction: an unnecessary empty box is
 * a smaller defect than a reviewer that cannot be configured.</p>
 */
const KNOWS_ITS_OWN_ENDPOINT: ReadonlySet<string> = new Set(['codex', 'claude', 'gemini', 'antigravity', 'vibe', 'kimi']);

/**
 * What a Team server still allows for one of its vendors.
 *
 * <p>Empty for every other runtime, and empty for a remote row whose server has not been asked yet
 * — a guessed list would let somebody pick a model that was never going to be accepted. The row's
 * own saved model is added back by `modelsFor`, marked, so a selection never silently vanishes.</p>
 */

/**
 * A reviewer the SERVER says it cannot run, named on its own card.
 *
 * <p>The whole point of this plan: a row could be enabled, ticked for both stages, and silently
 * absent from every round. The round now says so when one runs — this says so before one does.</p>
 *
 * <p><b>Three states, and only one of them draws anything.</b> `unknown` — the server was not asked,
 * could not answer, or did not mention this row — is silent, because a badge that lights up on a
 * failed probe is a badge that lies. The reason travels as the title, because "unavailable" is not
 * something a person can act on and "not signed in to the Team server at …" is.</p>
 */
export function cannotRun(id: string, reported: Readonly<Record<string, ProviderHealth>>): string {
  if (availabilityOf(id, reported) !== 'unavailable') {
    return '';
  }
  const why = reported[id]?.note ?? '';

  // Where the verdict came from, said in the same breath. `coai-mcp --providers` reads the settings
  // file plus the environment of the process that asked it, and an MCP client's own `env` block
  // outranks that file key by key — so somebody whose client passes one can see that this reading is
  // not necessarily the running server's. Accepted finding, epic 3's code round; the alternative,
  // sharing the live server's environment, needs a channel into it that does not exist.
  const said = `${why} (as coai-mcp reads your settings file here)`;

  const label = escapeHtml(`${id} cannot review: ${said}`);

  return `<span class="badge cannot-run" title="${escapeHtml(said)}"`
    + ` aria-label="${label}">cannot review</span>`;
}

/**
 * Everything a card needs that is not the row itself: what was discovered, probed and priced.
 *
 * <p>One argument instead of seven. The list had reached eight parameters, at which point a reader
 * has to count commas to know which `readonly ModelChoice[]` is which — and every one of them is the
 * same kind of thing, a fact this panel went and found. Naming them is what makes the call site
 * legible, and an analyser was right to say so.</p>
 */
export interface CardContext {
  /** What the Claude CLI answered about its families, so this card offers facts. */
  readonly claudeProbe?: ProbeResult | undefined;
  /** True while the Claude probe runs, so the caption under its dropdown says so. */
  readonly askingClaude?: boolean | undefined;
  readonly codexModels: readonly ModelChoice[];
  readonly agyModels: readonly ModelChoice[];
  readonly cli: CliStatus;
  /** `undefined` is a model no list carries a price for; `reading` is that the lists have not been read yet. */
  readonly price: ModelPrice | 'reading' | undefined;
  /** The list this row's models come from has not answered yet: nothing is said about which there are, or which are gone. */
  readonly modelsReading?: boolean | undefined;
  readonly localEngine: LocalEngine | undefined;
  /** What this row's endpoint listed when ≡ was last pressed — used only while the row still matches it. */
  readonly endpointListing?: EndpointListing | undefined;
  /** True while this row's ≡ ask is in flight. */
  readonly askingEndpoint?: boolean | undefined;
  readonly allowedRemote: RemoteProvenance;
  /** What the SERVER says it can run — displayed, never re-decided here. */
  readonly reported: Readonly<Record<string, ProviderHealth>>;
  /** This vendor's colour, already decided against every other configured vendor. */
  readonly colour: string;
  /**
   * What this card says about the installed server and the host (`runtimeSince.ts`), or empty: for a row of a runtime
   * newer than the server (`api`, `vibe`) the sentence naming that server as too old to run it, and for a Vibe row on
   * Linux or WSL the sentence about the HOST (update on WSL2, a refusal on native Linux and WSL1). It is SHOWN on the
   * card; it does not decide the controls — {@link runtimeHeld} does.
   */
  readonly runtimeNote: string;
  /**
   * True when the installed server does not know this row's runtime (`!runtimeOnServer`). Only this DISABLES the card's
   * controls; the writer keeps the same row out of the settings file (`vendorsEnv`), so the card and the file agree
   * about what the old server will run. A note about the host is not this: a row that is merely refused at launch keeps
   * its ticks.
   */
  readonly runtimeHeld: boolean;
  /**
   * Why this card's "reviews features" box is off — a Team server row (D10), or an installed server
   * older than `FEATURE_SINCE` — or empty when the box is live. The writer holds the same tick back
   * (`vendorsEnv`), so the box and the file agree.
   */
  readonly featureNote: string;
  /** The installed `coai-mcp`'s version, or empty when absent or unknown — which is not old. */
  readonly serverVersion: string;
  /**
   * The saved `coai.kimiAllowNetworkSignIn` for a Kimi card's *Connection* fold, or UNDEFINED where
   * there is nothing to admit — a Windows, WSL1 or macOS window has no network mount of a Linux home to judge. Absent draws no box.
   */
  readonly kimiAllowNetworkSignIn?: boolean | undefined;
  /** The family of THIS side when the row's CLI path is the other side's (the host decided it) — else undefined, no note. */
  readonly otherSideCli: PathFamily | undefined;
  /**
   * The family the page is drawn for. The one CLI-path field is THIS side's (the "paths per side" plan E3.1), so it
   * draws the row's per-side value for this family when one was saved, else the legacy value.
   */
  readonly family: PathFamily;
  /** The finding about this row's CLI path — missing, or unanswerable — when the watch has one (E5.4); else undefined, no mark. */
  readonly missingCli: PathFinding | undefined;
  /** Both sides, when a path setting shows two fields (the "paths per side" plan E4.1) — undefined draws one.*/
  readonly sides?: PathSides | undefined;
  /** This row's previously saved per-side CLI path that is missing — **Restore** is drawn beside the field (E4.1). */
  readonly dropped?: DroppedValue | undefined;
  /** Text typed into an other side's box and refused, by box — drawn beside the box (E4.1). */
  readonly refusals?: TypedRefusals | undefined;
  /** Whether `vendors` is saved into THIS side's own settings — the other side's box is then not drawn (E4's own review, item 1). */
  readonly ownSettings?: boolean | undefined;
}

/**
 * The endpoint field, and the CLI-path and price fields.
 *
 * <p>Lifted out of `vendorCard` because that function had reached a cognitive complexity of 32
 * against an allowed 15 — one function deciding what a card shows for six runtimes, three of which
 * hide different halves of it. These two are whole answers on their own and read better named.</p>
 *
 * <p>Who is asked for an endpoint: everybody except the shipped vendors that already know where
 * they go. It used to be "everybody with a baseUrl already set, plus local" — which hid the field
 * from the one preset whose entire purpose is to be given a base URL ("Another OpenAI-compatible
 * endpoint" ships with an empty one), so it could never be filled in. Found by Gemma4 26B,
 * 2026-09-02, and it is the only defect in that campaign no hosted model found.</p>
 */
export function endpointField(vendor: Vendor, id: string, local: boolean, remote: boolean, off: boolean): string {
  if (remote || (KNOWS_ITS_OWN_ENDPOINT.has(vendor.id) && vendor.baseUrl.length === 0)) {
    return '';
  }

  const words = endpointWords(vendor, id, local);

  return `
  <div class="field">
    <input type="url" data-setting="baseUrl" data-vendor="${id}" title="${escapeHtml(words.title)}"
           placeholder="${endpointPlaceholder(vendor.runtime)}"
           value="${escapeHtml(vendor.baseUrl)}"${disabledAttr(off)}>
    ${words.hint}
  </div>`;
}

/** What an empty endpoint box suggests, per runtime — the two that have a usual address say it. */
function endpointPlaceholder(runtime: Runtime): string {
  switch (runtime) {
    case 'local':
      return 'http://127.0.0.1:11434/v1 — empty uses whatever was found';
    case 'api':
      return 'https://api.x.ai/v1 — the OpenAI-compatible base, ending in /v1';
    default:
      return '';
  }
}

/**
 * The endpoint box's tooltip and the line under it — and, for a local engine, the notice about where it
 * answers from. Two runtimes say two different things about the same box.
 */
function endpointWords(vendor: Vendor, id: string, local: boolean): { title: string; hint: string } {
  return local
    ? {
      title: HELP.localEndpoint,
      hint: `<div class="hint">Its OpenAI-compatible base, ending in <code>/v1</code>. Empty means the engine the probe found.</div>
${remoteNotice(vendor.baseUrl)}`,
    }
    : {
      title: HELP.vendorBaseUrl,
      hint: `<div class="hint">Its OpenAI-compatible endpoint. The key for it lives in the vault entry under <code>${id}</code>.</div>`,
    };
}

// The CLI-path field is shown for EVERY vendor with a CLI, not only a custom endpoint. PATH is not
// always able to answer: in WSL `codex` and `gemini` resolve to the WINDOWS npm shims through the
// interop PATH and die on a missing Linux binary, and until this field existed nothing could point
// at the native one.

/** What the card's CLI-path field(s) are drawn from, beside the row (`cliPathFields.ts`). */
export type CliFieldFacts = CliPathFacts;

/**
 * The CLI path of a row that runs a CLI here: THIS side's box — the row's per-side value for this family when one was
 * saved, else the legacy (paths per side E3.1), marked when missing (E5.4) — and, once both sides are known, the other
 * side's box beside it (E4.1). `cliPathFields.ts` draws them.
 */
export function runtimeFields(vendor: Vendor, remote: boolean, cli: CliFieldFacts): string {
  return remote ? '' : cliPathFieldsHtml(vendor, cli);
}

/**
 * The dialect picker of an `api` row: which row of `shared/api-dialects.json` spells its request.
 *
 * <p>A closed dropdown, unlike the model field, because a dialect is a row this build SHIPS — typing
 * one that is not there would be refused by `coai-mcp --ask-api` with 65 on every round. The generic
 * `openai` is the only choice until a vendor's own row has been measured (`API_PRESETS` says where
 * the next ones go).</p>
 */
export function dialectField(vendor: Vendor, id: string, off: boolean): string {
  const current = vendor.dialect ?? DEFAULT_API_DIALECT;

  return `
  <div class="field">
    <select data-setting="dialect" data-vendor="${id}" title="${escapeHtml(HELP.apiDialect)}"${off ? ' disabled' : ''}>
      ${dialectChoices().map((dialect) => `<option value="${dialect}"${dialect === current ? ' selected' : ''}>${dialect}</option>`).join('\n      ')}
    </select>
    <div class="hint">dialect · how the request is spelled for this endpoint family. <code>openai</code> is the generic one; a vendor’s own arrives once it has been measured.</div>
  </div>`;
}

/** What the price boxes say of the public lists: the listed price, or that the lists are still being read — never "no list carries it" before they are. */
function priceSaid(vendor: Vendor, asked: ModelPrice | 'reading' | undefined): { readonly price: ModelPrice | undefined; readonly empty: (listed: number | undefined) => string; readonly note: string } {
  return asked === 'reading'
    ? { price: undefined, empty: () => 'Reading…', note: 'Reading the public price lists…' }
    : { price: asked, empty: ratePlaceholder, note: rateNote(vendor.model, asked) };
}

/**
 * The two price rows, each carrying the stage box it pays for.
 *
 * <p>Separate from `runtimeFields` for one reason, raised on this change's own code round: the card
 * decides where the stage boxes go by asking whether there are PRICE rows to put them on, and while
 * the two were one function that question could only be asked as "did anything come back". A runtime
 * with a CLI path and no per-token price — a flat-rate local engine, a subscription CLI — would have
 * answered yes and silently lost both stage controls. Now the question and the answer are the same
 * thing.</p>
 */
export function priceFields(vendor: Vendor, id: string, local: boolean, remote: boolean, asked: ModelPrice | 'reading' | undefined, plan: string, code: string, off: boolean): string {
  const { price, empty, note } = priceSaid(vendor, asked);
  // The two rows differ in five values and in nothing else, so they are one row rendered twice
  // rather than two near-identical blocks — which is also what SonarCloud measured as duplication
  // on the pull request that moved the stage boxes onto them.
  const disabled = disabledAttr(off);
  const rate = (which: 'in' | 'out' | 'cached', listed: number | undefined, typed: number, stage: string): string => `
  <div class="field priced">
    ${labelled(`price-${which}-${id}`, `$ / 1M ${which}`, 'vendorPrice')}
    <input type="number" id="price-${which}-${id}" min="0" step="0.01"
           data-setting="pricePerMillion${RATE_SETTING[which]}" data-vendor="${id}"
           value="${typed === 0 ? '' : typed}"
           placeholder="${empty(listed)}" title="${escapeHtml(local ? HELP.localPrice : note)}"${disabled}>${stage}
  </div>`;

  return remote
    ? ''
    : rate('in', price?.inPerMillion, vendor.pricePerMillionIn, plan)
      + rate('out', price?.outPerMillion, vendor.pricePerMillionOut, code)
      + cachedRate(vendor, price, rate);
}

/**
 * An api row's third box: the cached-input rate (S3.7). That row is billed per token by its own vendor
 * and the SERVER prices its turns, and a prefix-caching vendor charges cached input a fraction of the
 * input rate — so only it takes one.
 */
function cachedRate(
  vendor: Vendor,
  price: ModelPrice | undefined,
  rate: (which: 'cached', listed: number | undefined, typed: number, stage: string) => string,
): string {
  return vendor.runtime === 'api' ? rate('cached', price?.cachedPerMillion, vendor.pricePerMillionCached ?? 0, '') : '';
}

/** The `Vendor` field each rate box writes. */
const RATE_SETTING: Readonly<Record<'in' | 'out' | 'cached', string>> = { in: 'In', out: 'Out', cached: 'Cached' };

/** The attribute that switches a control off, or nothing — one spelling for every control of a card. */
function disabledAttr(off: boolean): string {
  return off ? ' disabled' : '';
}

/**
 * ≡ — ask this row's endpoint which models its key can call, on demand and never per repaint.
 *
 * <p>Every endpoint row has one (`asksAnEndpoint`: an `api` row, or a `codex` row given a base URL);
 * nothing else does. Disabled while that row's ask is in flight, which is half of "one ask per row at a
 * time"; the host ignores a second press as the other half (plan round, both vendors).</p>
 */
export function endpointButton(vendor: Vendor, id: string, asking: boolean): string {
  if (!asksAnEndpoint(vendor.runtime, vendor.baseUrl)) {
    return '';
  }

  return `<button class="run upd" data-command="listEndpointModels" data-id="${id}"
            title="${escapeHtml(HELP.listEndpointModels)}"${asking ? ' disabled' : ''}
            aria-label="List the models this endpoint offers">≡</button>`;
}

/**
 * The buttons in a card's head: a local engine's re-probe (and the WSL fix when it applies), a CLI
 * vendor's run / install / update — and NOTHING for a hosted API, which has no CLI to run, install
 * or update. An api row's one button is {@link endpointButton}, which every endpoint row gets.
 */
export function headButtons(vendor: Vendor, id: string, local: boolean, api: boolean, localEngine: LocalEngine | undefined, cli: CliStatus): string {
  if (api) {
    return '';
  }

  return local ? localButtons(id, localEngine) : cliButtons(vendor, id, cli);
}

/** A local engine's buttons: re-probe, and the WSL networking fix when the engine answers from the other side. */
function localButtons(id: string, localEngine: LocalEngine | undefined): string {
  const elsewhere = localEngine?.elsewhere ?? '';
  const wslFix = elsewhere.length > 0
    ? `<button class="run get" data-command="fixWslNetwork" data-id="${id}"
            title="${escapeHtml(HELP.fixWslNetwork)}"
            aria-label="Switch WSL to mirrored networking">⇄</button>`
    : '';

  return `${wslFix}<button class="run upd" data-command="reprobeLocal" data-id="${id}"
            title="${escapeHtml(HELP.reprobeLocal)}"
            aria-label="Look for local models again">⟳</button>`;
}

/** A CLI vendor's buttons: run it, install it, update it — the last one green when there is an update. */
export function cliButtons(vendor: Vendor, id: string, cli: CliStatus): string {
  return `<button class="run" data-command="runVendor" data-id="${id}" title="${escapeHtml(HELP.runVendor)}"
            aria-label="Open ${id} in a terminal">▶</button>
    <button class="run get" data-command="installVendorCli" data-id="${id}" title="${escapeHtml(HELP.installVendorCli)}"
            aria-label="Install the ${id} CLI">⤓</button>
    <button class="run upd${updateAvailable(cli.installed, cli.latest) ? ' has-update' : ''}"
            data-command="updateVendorCli" data-id="${id}" title="${escapeHtml(cliStatusNote(vendor.id, cli))}"
            aria-label="${escapeHtml(updateLabel(vendor.id, cli))}">⟳</button>`;
}

/**
 * The model picker's tooltip and its empty-choice label, per KIND of row.
 *
 * <p>The kind is not the runtime alone. A `codex` row given a base URL is the Codex CLI pointed at somebody else's
 * endpoint, and there an empty model is not "the CLI's default": with no `-m` the CLI sends ITS default id, which
 * OpenRouter and its like do not serve. `asksAnEndpoint` is the one decision the model list already takes this from;
 * the label asks the same question, so the two can never disagree about a row
 * (symptom 3).</p>
 */
export function modelWords(runtime: Runtime, baseUrl: string): { title: string; empty: string } {
  switch (runtime) {
    case 'local':
      return { title: HELP.localModel, empty: 'whatever the engine answers with' };
    case 'api':
      return { title: HELP.apiModel, empty: 'no model yet — type the id the key can call' };
    default:
      return asksAnEndpoint(runtime, baseUrl)
        ? { title: HELP.endpointModel, empty: 'no model yet — press ≡ and pick one this endpoint lists' }
        : { title: HELP.vendorModel, empty: "the CLI's default" };
  }
}

/**
 * One stage box — `reviews plans` or `reviews code` — wrapped in the class that dims it.
 *
 * <p>The wrapper is what makes this one function rather than two pieces of markup. A stage box rides
 * on its own price row in a priced card and sits in a row of its own in a Team-server card, and the
 * rule that dims a switched-off vendor's boxes is a single selector, `.vendor .stages.off`. Wrapping
 * each box in `.stages` wherever it lands is what lets one rule reach both layouts — without it, the
 * hosted card's boxes stay bright while the remote card's dim, which is what two reviewers caught on
 * the plan round of issue #124.</p>
 *
 * @param why the id of the line on the page that says why the box is refused — the Models card's lock line
 */
export function stageBox(
  kind: 'plan' | 'code' | 'document' | 'feature', id: string, on: boolean, enabled: boolean, text: string, tip = '', why = '',
): string {
  return `<span class="stages${enabled ? '' : ' off'}"><label class="check">`
    + `<input type="checkbox" data-setting="${kind}" data-vendor="${id}"${on ? ' checked' : ''}${enabled ? '' : ' disabled'}${describedBy(why)}>`
    // The tip AFTER the label: a click inside a label activates its checkbox, so a "?" in it flipped the stage.
    + ` ${text}</label>${tip}</span>`;
}

/**
 * The fourth stage box — `reviews features` — and, when it
 * is off for a reason of its own, that reason in words beside it.
 *
 * <p>Drawn from the RULE (`reviewsFeatures`), like the document box: a Team server row is never ticked
 * whatever was stored, because the round would not ask it. Off, with the sentence, for a Team server
 * (D10) and for an installed server older than `FEATURE_SINCE`; the vendor's own master switch still
 * dims it the way it dims the other three.</p>
 */
export function featureBox(vendor: Vendor, id: string, stageOn: boolean, note: string): string {
  const box = stageBox('feature', id, reviewsFeatures(vendor), stageOn && note.length === 0, 'reviews features', help('vendorFeatures'));

  return note.length === 0 ? box : `${box} <span class="hint feature-off">${escapeHtml(note)}</span>`;
}

/** What that tab holds now. */
function teamServersRegion({ teamServers = [], latestTeamServerVersion = '' }: PanelState): string {
  return teamServersBody(teamServers, latestTeamServerVersion);
}

/**
 * The Team servers tab: the servers this side knows (`teamServerView.ts`), against the newest one published. Both
 * Settings pages draw it through this — the new one at Setup › Team servers.
 */
export function teamServersSection(): string {
  return liveRegion('teamServers', BLANK_REGIONS);
}

/**
 * One switch, and the words for the side it applies to.
 *
 * <p>The side is NAMED rather than implied. Somebody with a Windows window and two WSL distros is
 * about to keep three sets of settings, and the only way to be sure which one is being edited is to
 * read it off the panel that is editing it.</p>
 *
 * <p>Exported, as the gate, limits, keys and MCP server tabs below are, because the Settings page draws each in
 * its own place by its own builder (Setup › This side here) — `catalogSections.MOVED_SECTIONS`,
 * the "one model catalog" plan E4.1 and E5 prerequisite (b).</p>
 */
export function sideBody(state: PanelState): string {
  const here = sideName(state);

  return `<div class="field">
  <div class="hint">One machine can hold several working environments — a local window, and each WSL
  distro or remote host. VS Code hands the same settings file to all of them, so this is what keeps
  them apart. Off, every window shares one set of settings, exactly as before.</div>
  <div class="check-row"><label class="check"><input type="checkbox" data-setting="perSideSettings"${state.perSide ? ' checked' : ''}> Separate settings for each side</label>${help('perSideSettings')}</div>
  <div class="hint">This side is <b>${escapeHtml(here)}</b>. ${state.perSide
    ? 'It keeps its own vendors, models, proxies, CLI paths and vault key; your text size and help language stay shared.'
    : 'It shares its settings with every other side.'}</div>
</div>${state.sides === undefined ? '' : `\n${sidesSeenHtml(state.sides)}`}`;
}

/**
 * This window's side by name — never "this machine" (the "paths per side" plan E2.4): the name the side registry
 * records it under (`thisSideLabel`), or, on a page drawn without the registry, the remote's label or this host's
 * operating system.
 */
function sideName(state: PanelState): string {
  return state.sides?.here.label ?? (state.side.length > 0 ? state.side : thisSideLabel(undefined, '', process.platform));
}

/**
 * The way from a section to an editor that was a page of its own (E5.1 step 1): the
 * Settings page HOLDS the editor as a place, so the press jumps to it and asks for no page. The label the old page's
 * button had, so a person who knew it finds it.
 */
function editorWay(place: string, label: string): string {
  return `<button type="button" class="run" data-goto="${place}">${label}</button>`;
}

/** The select's options, drawn from the one list of choices (`onExhaustedPanel.ts`), the stored one selected. */
function onExhaustedOptions(stored: OnExhausted): string {
  return ON_EXHAUSTED_CHOICES.map(
    (choice) => `    <option value="${choice.value}"${stored === choice.value ? ' selected' : ''}>${escapeHtml(choice.label)}</option>`,
  ).join('\n');
}

/** What the gate section says under the select: a binary that predates Auto, and a workspace value that wins (`stopLocalSkew`'s shape). */
function onExhaustedNotes(state: PanelState): string {
  return gateNotes(state.settings.onExhausted, state.serverFeatures, state.workspacePolicy)
    .map((note) => `  <div class="stale">${escapeHtml(note)}</div>`)
    .join('\n');
}

/**
 * The gate tab: what happens when the rounds run out, and where the shared conventions come from. The Settings page draws
 * it at Reviews › The gate.
 */
export function gateBody(state: PanelState): string {
  const s = state.settings;
  // Rounds and threshold moved INTO each role's box, beside that role's prompts: they were two
  // sections describing one thing. What is left here is the one decision that belongs to neither
  // role nor stage \u2014 what to do when the rounds run out.
  return `<div class="field">
  ${labelled('onExhausted', 'When the rounds run out', 'onExhausted')}
  <select id="onExhausted" data-setting="onExhausted">
${onExhaustedOptions(s.onExhausted)}
  </select>
${onExhaustedNotes(state)}
</div>
<div class="field">
  ${labelled('conventionsSource', 'Conventions git URL', 'conventionsSource')}
  <input type="text" id="conventionsSource" data-setting="conventionsSource" value="${escapeHtml(s.conventionsSource)}"
         placeholder="a git URL, an absolute local folder, or off" spellcheck="false">
</div>
`;
}

/**
 * The five numeric limits, each a label and a 64px input at opposite ends of a `.inline` flex.
 *
 * <p>The round limit's derived note is a SIBLING hint under its row, never a third child of it:
 * `.inline` is `justify-content: space-between`, so a third item shares the width with the label and
 * the input and pushes that row's box out of the column the other four make — which is exactly what
 * it did until issue #118. Every other description in this panel is a sibling hint for the same
 * reason, and `panelView.test.ts` holds every row to two children so the next one cannot repeat
 * it.</p>
 *
 * <p>The note is the one hint in this panel with an id, because it is the one a control is
 * `aria-describedby` — visual proximity is what tied it to the input while it sat inside the row,
 * and a screen reader never had that. Raised on the code round of the move.</p>
 */
function limitsBody(s: CoaiSettings, vendors: readonly Vendor[]): string {
  return `<div class="field inline">
  ${labelled('maxConcurrency', 'Reviewers at once', 'maxConcurrency')}
  <input type="number" id="maxConcurrency" min="1" data-setting="maxConcurrency" value="${s.maxConcurrency}">
</div>
<div class="field inline">
  ${labelled('maxPerProvider', 'Per vendor', 'maxPerProvider')}
  <input type="number" id="maxPerProvider" min="1" data-setting="maxPerProvider" value="${s.maxPerProvider}">
</div>
<div class="field inline">
  ${labelled('reviewerTimeoutMinutes', 'Reviewer timeout, minutes', 'reviewerTimeout')}
  <input type="number" id="reviewerTimeoutMinutes" min="1" data-setting="reviewerTimeoutMinutes" value="${s.reviewerTimeoutMinutes}">
</div>
<div class="field inline">
  ${labelled('roundTimeoutMinutes', 'Round limit, minutes', 'roundTimeout')}
  <input type="number" id="roundTimeoutMinutes" min="0" data-setting="roundTimeoutMinutes" value="${s.roundTimeoutMinutes}"
         aria-describedby="roundTimeoutNote">
</div>
<div class="hint" id="roundTimeoutNote">${escapeHtml(roundLimitNote(s, vendors))}</div>`;
}

/**
 * The Limits tab: the round limit's note counts the reviewers switched on for code.
 * One function rather than the expression written into each page's table, which would be the second copy that drifts.
 */
export function limitsSection(state: PanelState): string {
  return limitsBody(state.settings, state.vendors.filter((v) => v.enabled && v.code));
}

/**
 * The keys, and — first — whether they are needed at all.
 *
 * <p>Somebody reading "CredsForDevs config key" with codex and gemini configured has no way to
 * know the answer is "not yet". A field that cannot say whether it applies to you is a field that
 * gets filled in wrongly, so this one says it.</p>
 *
 * <p>The Settings page draws it at Setup › Vendor keys, handed every catalog row as `vendors` (E4.5).</p>
 */
export function keysBody(state: PanelState): string {
  // Every row whose models belong to an endpoint, by the same decision the model list and its label use. Counting only
  // ENABLED rows said "none of them needs an API key" about a switched-off OpenRouter row that cannot run without one
  // (symptom 4).
  const endpoints = state.vendors.filter((v) => asksAnEndpoint(v.runtime, v.baseUrl));
  const field = `<div class="field">
  ${labelled('credsKey', 'CredsForDevs config key', 'credsKey')}
  <input type="text" id="credsKey" data-setting="credsKey" value="${escapeHtml(state.settings.credsKey)}"
         placeholder="${endpoints.length === 0 ? 'not needed yet' : 'the key from Enable Code Access…'}">
</div>`;

  if (endpoints.length === 0) {
    return `<div class="hint"><b>Nothing to fill in yet.</b> Every reviewer you have signs in through its own CLI, so none of them needs an API key. This becomes necessary when you add a vendor that has no CLI of its own — DeepSeek, OpenRouter, any endpoint you give a URL to.</div>
${field}`;
  }

  return `${keysNeededNow(endpoints.filter((v) => v.enabled))}${keysNeededLater(endpoints.filter((v) => !v.enabled))}
${field}`;
}

/** The sentence for the endpoint rows that run now — empty when none do. */
function keysNeededNow(running: readonly Vendor[]): string {
  if (running.length === 0) {
    return '';
  }
  const one = running.length === 1;

  return `<div class="hint">${vendorNames(running)} ${one ? 'reaches an endpoint of its own, so it needs' : 'reach endpoints of their own, so they need'} an API key. Put the keys in ONE CredsForDevs entry of kind <code>config</code> — a JSON object keyed by vendor name — turn on <i>Enable Code Access…</i> for it, and paste the key it mints here.</div>`;
}

/** The sentence for the endpoint rows that are switched off: no key is demanded now, and they are still named. */
function keysNeededLater(off: readonly Vendor[]): string {
  if (off.length === 0) {
    return '';
  }
  const one = off.length === 1;

  return `<div class="hint">${vendorNames(off)} ${one ? 'is switched off, and reaches an endpoint of its own: it needs an API key once it is switched on' : 'are switched off, and reach endpoints of their own: they need an API key once they are switched on'} — in a CredsForDevs entry of kind <code>config</code>, under ${keyNames(off)}, with <i>Enable Code Access…</i> turned on for it.</div>`;
}

/**
 * The names the rows' keys are filed under — `vaultKeyOf`, the name each row READS, which is not its id when the row
 * names another (CodeRabbit on #637). Escaped: every one is a person's string.
 */
function keyNames(vendors: readonly Vendor[]): string {
  const names = vendors.map((v) => `<code>${escapeHtml(vaultKeyOf(v))}</code>`).join(', ');

  return vendors.length === 1 ? `the key name ${names}` : `the key names ${names}`;
}

/** Row ids for a sentence — every one a person's string, so every one escaped. */
function vendorNames(vendors: readonly Vendor[]): string {
  return vendors.map((v) => escapeHtml(v.id)).join(', ');
}

/**
 * The one sentence at the top of the MCP server tab, for the side this panel is running on.
 *
 * <p><b>It names the side whenever there is one</b>, because a machine with a Windows window and a
 * WSL window has two servers and used to be described by one sentence that belonged to whichever
 * side pressed the button last. A local window says nothing about sides: there is only one.</p>
 *
 * <p>The `unknown` case is the pre-0.12.3 binaries, which answer `--version` with a refusal on
 * stderr. Saying so is the honest sentence — the alternative was calling them up to date.</p>
 */
export function serverSentence(server: ServerStatus, side: string): string {
  const here = side.length === 0 ? '' : ` in ${side}`;
  if (server.kind === 'reading') {
    return `Reading which coai-mcp is installed${here}…`;
  }
  if (server.kind === 'silent') {
    return `The place of coai-mcp${here} did not answer, so nobody can say which one is installed. Check again asks it again.`;
  }
  if (server.kind === 'absent') {
    return `coai-mcp is not installed${here.length === 0 ? ' yet' : here}.`;
  }
  if (server.kind === 'unknown') {
    // It says what IS, and leaves the action to the button. It used to end "— press Update", which
    // was a promise the section could not keep offline: with no published version there is no
    // button, and a sentence naming an action nobody can take is worse than a plain statement.
    return `A coai-mcp is installed${here}, but it cannot report its version.`;
  }

  return server.remembered
    ? `coai-mcp ${server.version} is installed${here} (from this side's own record — the binary could not be asked).`
    : `coai-mcp ${server.version} is installed${here}.`;
}

/** The published version beside the installed one. Without both there is no comparison, so neither "up to date" nor a button is drawn until both are read. */
function publishedLine(state: PanelState): string {
  const version = escapeHtml(state.latestServerVersion);
  if (version.length === 0) {
    return `<div class="hint">${isReading(state, 'published') ? 'Reading which version is published…' : 'The published version could not be read from GitHub just now.'}</div>`;
  }

  return ['reading', 'silent'].includes(state.server.kind) ? `<div class="hint">${version} is published.</div>` : publishedBeside(state.server, version);
}

function publishedBeside(server: ServerStatus, version: string): string {
  const present = server.kind !== 'absent';

  return present && !server.updateOffered
    ? `<div class="hint">${version} is the newest published — you are up to date.</div>`
    : `<div class="hint">${version} is published.</div>
<button class="add" data-command="installServer">⬇&nbsp; ${present ? 'Update' : 'Install'} coai-mcp ${version}</button>`;
}

/**
 * What is installed, what is published, and a button when those differ.
 *
 * <p>The published version is shown even when it MATCHES, because "you are up to date" and "the
 * check never ran" look identical when only a mismatch is displayed — and this check silently
 * never ran at all for weeks, asking GitHub for the newest release of any kind and being handed
 * an extension tag.</p>
 *
 * <p>The Settings page draws it at Setup › MCP server.</p>
 */
export function serverBody(state: PanelState): string {
  const installed = `<div class="status">${escapeHtml(serverSentence(state.server, state.side))}</div>`;

  // Three states, and the button appears in exactly one of them: something newer is published over
  // what is here, or nothing is here at all. `updateOffered` is false whenever the published version
  // could not be read, so no sentence in this section promises an action the section cannot offer —
  // which is what the "press Update" wording did offline, with no button under it.
  const published = publishedLine(state);

  // The pasted snippet is the other half of this section: the server is installed here, and
  // the instruction that makes an AI USE it lives in somebody's CLAUDE.md, where it goes stale
  // silently. One line, and only when there is something to do about it.
  // The check itself, when it could not be made. Here rather than on a card, because it says
  // nothing about any one reviewer — a badge fed by a failed probe would be a badge that lies — and
  // because "asked and could not answer" is a fact about this binary. `asked: false` is silent: the
  // line above already says the server is absent. Four reviewers raised this on the plan round.
  const probe = state.providers !== undefined && state.providers.asked && !state.providers.answered
    ? '<div class="stale">The installed coai-mcp could not report its reviewers, so no card can say '
      + 'whether the server would run it. An update usually fixes it.</div>'
    : '';

  const snippet = snippetNote(state.snippetStatus);
  // The in-place update only where it can do something: a block with both markers that is behind or names another source.
  const updatable = state.snippetStatus.kind !== 'absent' && (state.snippetStatus.notes?.updatable.length ?? 0) > 0
    ? '\n<button class="link" data-command="updateSnippet">Update the snippet</button>'
    : '';
  const stale = snippet.length === 0 ? '' : `<div class="stale">${escapeHtml(snippet)}${updatable}</div>`;

  // This section is about coai-mcp and nothing else. It carried the Team server's address and
  // version too for a day (0.31.1–0.31.3), on the reasoning that "what am I talking to" is one
  // question with two answers — and in front of the operator it read as two subjects sharing a
  // box. A Team server is described where it is managed, under *Team servers*; a section titled
  // for one thing describes that thing.
  return `${installed}${stale}${probe}
${published}
<div class="hint">Changes here are saved for the server straight away and count from its next call. coai registers itself in Claude Code and Codex; for another client, paste the config block from the ⋯ menu of the ConnectOtherAIs sidebar once.</div>
<button class="link" data-command="checkForUpdate">Check again</button>
${storageNotKnown(state)}${storageBlock(state.storage, storagePathsOf(state), placesOf(state))}
${state.backup === undefined ? '' : backupBlockHtml(backupModel(state.backup), HELP.backup)}`;
}

/**
 * Where THIS WINDOW keeps its data, and how to make a server agree with it.
 *
 * <p><b>"This window" is the whole design, and it came out of the plan round.</b> The first draft
 * said "the directory in use", which is a claim this surface cannot make: the extension host has its
 * own environment, and the MCP server's comes from the client entry that spawns it. A
 * <code>COAI_DATA_DIR</code> in somebody's <code>.mcp.json</code> reaches the server and never
 * reaches this process, so a panel reporting its own environment as the server's would be confidently
 * wrong exactly when a person came here to check.</p>
 *
 * <p>The product already knew this — the help page says, in five languages, that a rounds list
 * reading <i>Nothing is running</i> while your assistant says it is reviewing means the server is
 * writing somewhere this window does not share. Until now that was something you INFERRED from an
 * empty list. This says which directory this window reads and hands over the line that makes a
 * client's server read the same one, so the comparison is a glance rather than a deduction.</p>
 *
 * <p>Nothing here moves anything: copying is the half with every interesting failure in it — a
 * partial copy, a file in use, a database being written while it is read — and it stays out rather
 * than being done badly.</p>
 */
/**
 * The OTHER installations' directories this window answers questions from.
 *
 * <p>Rendered at all because the failure it guards against is silence. A directory that cannot be
 * read contributes no questions and throws nothing — which is indistinguishable from an installation
 * that has not asked anything, and is exactly the symptom the setting exists to end. A refusal named
 * here is a thing to correct; a refusal nowhere is the bug again, one level up.</p>
 *
 * <p>Nothing at all when the setting is unset, which is every installation that has one side.</p>
 */
function watchedElsewhere(dirs: readonly WatchedDir[], findings: readonly PathFinding[], sides: PathSides | undefined): string {
  const extra = dirs.slice(1);
  if (extra.length === 0) {
    return '';
  }
  const line = (dir: WatchedDir): string => watchedLine(dir, findingFor(findings, WATCHED_DIRECTORIES.id, dir.asked));
  // In the groups of their spelling once both sides are known (paths per side E4.3); one list otherwise, as before.
  const rows = sides === undefined ? extra.map(line).join('\n') : watchedGroupsHtml(extra, sides, line);

  return `<div class="hint">Questions from another installation are also answered here:</div>
${rows}`;
}

/**
 * One named directory's line: the other side's said in the quiet hint tone (the "paths per side" plan E1.3), a
 * refusal in the worth-noticing one, a directory this window reads plainly.
 */
function watchedLine(dir: WatchedDir, missing: PathFinding | undefined): string {
  if (dir.otherSide.length > 0) {
    return `<div class="hint watched-other-side">${escapeHtml(dir.asked)} — ${escapeHtml(dir.otherSide)}</div>`;
  }
  // The watch's finding outranks the panel's own "cannot read" refusal: it says missing or could not be checked, in the
  // mark's tone, with the sentence (E5.4); the refusal stays for a folder the watch has nothing against.
  if (missing !== undefined) {
    return `<div class="status${markClass(missing)}"${markAttributes(missing)}>${escapeHtml(dir.asked)}${markNote(missing)}</div>`;
  }

  return dir.refusal.length === 0
    ? `<div class="status">${escapeHtml(dir.asked)}</div>`
    : `<div class="stale">${escapeHtml(dir.asked)} — ${escapeHtml(dir.refusal)}</div>`;
}

/** The data directory's own line: the folder this window reads — marked when its NAMED root is missing (D3, E5.4). */
function dataDirectoryLine(storage: DataLocation, findings: readonly PathFinding[]): string {
  const missing = findings.find((one) => one.key === DATA_DIRECTORY.id);

  return `<div class="status${markClass(missing)}"${markAttributes(missing)}>${escapeHtml(storage.directory)}${markNote(missing)}</div>`;
}

/** What Setup › MCP server draws about paths beside the storage: the marks (E5.4), and the other side (E4.3). */
interface StoragePaths {
  readonly findings: readonly PathFinding[];
  readonly sides: PathSides | undefined;
  readonly otherSideData: readonly OtherSideDataDirectory[];
}

function storagePathsOf(state: PanelState): StoragePaths {
  return { findings: state.pathFindings ?? [], sides: pathSidesOf(state.sides, state.hostFamily ?? hostFamily()), otherSideData: state.otherSideData ?? [] };
}

/** The table of every place, or nothing while nobody asked. */
const placesOf = ({ places }: PanelState): string => (places === undefined ? '' : dataPlacesHtml(places.stores, places.here, places.result));

/** The data folder before it has answered: its heading and why there is nothing under it. A folder on a share that is down is this, and not an error of the page. */
function storageNotKnown(state: PanelState): string {
  const line = notKnownLine(state, 'storage', 'The data folder did not answer. It is asked again when this page is shown again.');

  return line.length === 0 ? '' : `<h3>Where this window keeps its data</h3>\n${line}\n`;
}

function storageBlock(storage: DataLocation | undefined, paths: StoragePaths, places: string): string {
  if (storage === undefined) {
    return '';
  }
  if (storage.refusal.length > 0) {
    // RENDERED, not thrown. The server refuses to START on this, so the panel is the only place the
    // reason can be read — and a section that threw would replace it with a blank. (codex, plan round.)
    return `<h3>Where this window keeps its data</h3>
<div class="stale">${escapeHtml(storage.refusal)}</div>`;
  }

  const side = storage.side.length > 0
    ? `<div class="hint">Side <b>${escapeHtml(storage.side)}</b>, so this window keeps its own database, sessions and sign-ins apart from any other side sharing that directory.</div>`
    : storage.ignoredSide.length > 0
      // A setting somebody made on purpose that is doing nothing. Saying "no side is named" here
      // would be the panel disagreeing with their own configuration in front of them.
      ? `<div class="stale">You have set <code>COAI_DATA_SIDE=${escapeHtml(storage.ignoredSide)}</code>, but no <code>COAI_DATA_DIR</code> — so nothing is partitioned and this is the default directory. A side only divides a directory you chose.</div>`
      : '<div class="hint">No side is named, so this is the directory itself. Set <code>COAI_DATA_SIDE</code> only when two installations share one directory — a NAS reached from both Windows and WSL — and each needs its own database.</div>';

  const notes = storage.notes
    .map((note) => `<div class="stale">${escapeHtml(note)}</div>`)
    .join('\n');

  return `<h3>Where this window keeps its data</h3>
${dataDirectoryLine(storage, paths.findings)}
${cameFrom(storage.source)}
${side}
${notes}
${otherSideDataHtml(paths.sides, paths.otherSideData)}
${watchedElsewhere(storage.alsoWatched, paths.findings, paths.sides)}
${places}
<button class="link" type="button" data-command="changeDataDirectory">Change where your data lives…</button>
<button class="link" type="button" data-command="moveDataDirectory">Move what is here to another folder…</button>
${pointAServerHere(storage)}
${movingHint(storage)}`;
}

/**
 * Which layer answered, said rather than left to be deduced.
 *
 * <p>Four answers and four different things to do about them, which is the whole reason the field
 * exists. A variable in this window's environment is not something the panel can change; a choice
 * this side made is; and a value inherited from the SHARED setting is the one worth a warning — it
 * was set on some other side of this machine, where the same NAS is reached by a different mount,
 * so it may name a path that does not exist here.</p>
 */
function cameFrom(source: StorageSource): string {
  const said: Readonly<Record<StorageSource, string>> = {
    environment: 'From <code>COAI_DATA_DIR</code> in this window\'s own environment, which outranks any setting.',
    'this side': 'Chosen for this side of the machine.',
    'shared setting': 'From <code>coai.dataDirectory</code>, set for every side of this machine — check it is a path that exists on THIS side, since the same drive is reached by a different route from Windows and from WSL.',
    default: 'The default folder — nothing has been chosen, so a reinstalled machine starts a fresh history here.',
  };

  return `<div class="hint">${said[source]}</div>`;
}

/**
 * The variables a client entry needs so its server reads what this window reads.
 *
 * <p><b>An <code>env</code> fragment, not a whole <code>mcpServers</code> block</b>, and that is the
 * code round's doing: the block needs the path to the binary, this section does not have it, and
 * rendering the block with a placeholder where the path goes produced something that looks
 * paste-ready and cannot start a server. Two reviewers raised it. The whole block, with the real
 * path, is what <i>Install the MCP server…</i> already puts on the clipboard; this is the two keys
 * to add beside it.</p>
 *
 * <p>The values come from {@link DataLocation.env} — read off the ENVIRONMENT where they were set,
 * never taken back out of the resolved path. They travel through the same
 * <code>JSON.stringify</code> the install flow uses, which is what makes <code>C:\\Users\\…</code>
 * and a UNC path survive being pasted.</p>
 */
function pointAServerHere(storage: DataLocation): string {
  if (Object.keys(storage.env).length === 0) {
    // The default directory needs no variable at all, so there is nothing to paste and no reason
    // to imply there is.
    return '<div class="hint">This is the default directory, so a server needs no configuration to find it — any client entry without a <code>COAI_DATA_DIR</code> reads the same place.</div>';
  }

  return `<div class="hint">To point a server here, add these to the <code>env</code> of its entry — the rest of the block, with the path to the binary, is what <b>Install the MCP server…</b> in the ⋯ menu of the ConnectOtherAIs sidebar puts on your clipboard:</div>
<pre class="paste">${escapeHtml(JSON.stringify({ env: storage.env }, null, 2))}</pre>
<div class="hint">It goes in ${escapeHtml(clientTargetsLine(CLIENT_TARGETS))}</div>`;
}

/**
 * What to move when the directory changes, and — the half that matters — what NOT to.
 *
 * <p>Two reviewers asked for this by name on the plan round, because a panel that shows a path and
 * says nothing else leaves a person to guess, and both wrong guesses are silent. The lists
 * themselves live in <code>dataDir.ts</code> beside the resolution rule, because they are a fact
 * about the storage rather than about this page: the day the server writes a new persistent
 * directory, that is where somebody would look.</p>
 *
 * <p>The destination warning is the code round's: "COPY the database into &lt;dir&gt;" is an
 * instruction that silently destroys a side's history if that side already has one.</p>
 */
function movingHint(storage: DataLocation): string {
  const move = DATA_TO_MOVE.map((name) => `<li><code>${escapeHtml(name)}</code></li>`).join('');
  const leave = DATA_TO_LEAVE.map((name) => `<code>${escapeHtml(name)}</code>`).join(', ');

  return `<div class="hint"><b>Moving to another folder.</b> <b>Move what is here to another folder…</b> above does all of this for you: it refuses a folder that already holds a history, copies, reads the new one back and compares it with this one, and deletes nothing.</div>
<div class="hint">By hand instead: Stop the server first — your MCP client restarting it is what releases the database — then COPY all of this OUT of ${escapeHtml(storage.directory)} and into the folder you are moving to:</div>
<ul class="inventory">${move}</ul>
<div class="hint">Start it again and check that the rounds list here still shows your history before deleting anything from the old place. <b>Only into an empty one:</b> if there is already a <code>coai.db</code> where you are copying to, that side has its own history and copying over it destroys that history — back it up and decide which one you are keeping first. Leave ${leave} behind: the first is scratch, pruned on every <code>open</code>, the second holds sign-ins that belong to the side that made them, and the third holds this device's claude keys (private files that must never reach another machine).</div>`;
}


/**
 * What has run — and what is running RIGHT NOW, which is the question people actually have
 * during a ten-minute code gate.
 *
 * <p>A round in flight sorts first and lists its reviewers one by one, because "four of six
 * answered, two running" is the difference between waiting and being stuck. Until the server
 * began writing the round at its START, this panel could not tell those apart at all.</p>
 */
export 
/**
 * Which prompt each role uses on each round, beside that role’s rounds and threshold.
 *
 * <p>One row per round because that is the unit a person actually reasons about — "the second
 * round should look for something else" — and a single prompt per role could not express it.
 * The universal prompt is the default everywhere; a narrow lens is always a deliberate pick.</p>
 */

/**
 * What the round limit will actually be, shown beside the box that sets it.
 *
 * <p>Zero means "work it out", and a reviewer on the plan round called that a hidden dependency —
 * rightly: raise the reviewer timeout and the round doubles, with nothing on screen saying so. The
 * derivation is the same arithmetic the server does, in the numbers currently configured, so the
 * person changing either one can see the consequence rather than read about it.</p>
 *
 * <p>It cannot be exact for a repository with no written rules and no shared conventions, where the server drops the
 * Conventions reviewers and the round is one wave narrower — the same "up to" the fan-out sentence
 * carries, and for the same reason.</p>
 */
function roundLimitNote(s: CoaiSettings, vendors: readonly Vendor[]): string {
  const longest = longestReviewer(s, vendors);

  return s.roundTimeoutMinutes > 0 ? typedLimitNote(s.roundTimeoutMinutes, longest) : derivedLimitNote(s, vendors.length, longest);
}

function typedLimitNote(typed: number, longest: number): string {
  return typed < longest ? `shorter than one reviewer's ${longest} min — reviewers will be cut off` : 'set by hand';
}

function derivedLimitNote(s: CoaiSettings, enabledVendors: number, longest: number): string {
  const codeRoles = enabledCodeRoles(s).length;
  const reviewers = Math.max(1, enabledVendors) * codeRoles;
  const waves = Math.max(1, Math.ceil(reviewers / Math.max(1, s.maxConcurrency)));
  const whole = waves * longest;
  const shown = Math.max(longest, Math.min(whole, DERIVED_ROUND_CEILING));

  // "AT MOST", because the server derives from the reviewers a round ACTUALLY schedules, and it
  // schedules fewer than this in two cases the panel cannot see from here: a repository without
  // rules, its own or shared, loses its Conventions reviewers, and a plan round runs one role rather than four.
  // The fan-out sentence above carries the same hedge for the same reason.
  return `worked out: at most ${waves} wave${waves === 1 ? '' : 's'} × ${longest} min = ${whole} min${shown < whole ? `, cut to ${shown} min` : ''}`;
}

/** The server's `RoundBudget.Ceiling`, in minutes: a limit that is worked out never goes past eight hours, unless one reviewer may take longer. */
const DERIVED_ROUND_CEILING = 480;

/** The longest time one reviewer of the round may take: a card's own limit where it is longer. An API card's own limit is for the feature review only. */
function longestReviewer(s: CoaiSettings, vendors: readonly Vendor[]): number {
  return Math.max(s.reviewerTimeoutMinutes, ...vendors.map((v) => (v.runtime === 'api' ? 0 : v.timeoutMinutes ?? 0)));
}

/**
 * The fan-out, multiplied out loud.
 *
 * <p>"three reviewers per vendor, every round" made a reader ask whether each reviewer runs six
 * times. It does not: six is the number of REVIEWERS in a round — vendors times roles — each run
 * once. What looks like six runs is the panel itself: three roles, each with a picker per round.
 * So the sentence does the arithmetic in the numbers actually configured, and a disabled vendor is
 * not counted, because a reviewer that will not run is not one.</p>
 */
function fanOut(state: PanelState): string {
  const vendors = state.vendors.filter((v) => v.enabled).length;
  // Both numbers come from ROLES rather than from a literal beside a list of the same names. They
  // were a hardcoded `3` and a hardcoded array until Conventions became a role, and the sentence
  // then said "3 roles" while four boxes sat under it.
  //
  // "UP TO", because the server drops the Conventions reviewers in a repository without rules,
  // its own or shared, and the panel cannot know that: whether rules exist is decided at round time by
  // looking in the worktree. Announcing four where three run is the mismatch a reviewer caught.
  // Only the roles that are switched ON: this sentence is a promise about the round that is about
  // to run, and one that counts a role the operator unticked is describing a different round.
  //
  // Through `enabledCodeRoles`, which is the ONE answer to "which code roles will run". This walked
  // the shipped `ROLES` instead, so it knew neither the roles a person added nor the catalog's own
  // `active` switch — promising four reviewers under a section drawing five boxes. Three places
  // counted this; there is one now.
  const codeRoles = enabledCodeRoles(state.settings);
  const reviewers = vendors * codeRoles.length;
  // Derived, not stored: it is the widest CODE role's budget, and a stored copy would be a
  // second source of truth for a number that already exists.
  const rounds = Math.max(1, ...codeRoles.map((id) => state.settings.rounds[id] ?? 1));

  return (
    `${vendors} vendor${vendors === 1 ? '' : 's'} × up to ${codeRoles.length} roles = ${reviewers} reviewer${reviewers === 1 ? '' : 's'} ` +
    `per round, each runs once per round, up to ${rounds} round${rounds === 1 ? '' : 's'}`
  );
}

/**
 * Said out loud while the installed server would not do what these pickers show.
 *
 * <p>The panel and `coai-mcp` know the same roles, and are installed separately: an extension
 * updates itself, a server is a binary somebody presses a button to replace. Below
 * {@link CONVENTIONS_ROLE_SINCE} the server has four roles and no `Conventions` among them.</p>
 *
 * <p><b>It degrades rather than breaking, and this sentence used to claim otherwise.</b> The server
 * builds its gates by iterating ITS OWN role list (`PanelSettings`, over `PanelConfig.AllRoles`),
 * so an env key naming a role it does not know is ignored — no unparseable enum, no failed round.
 * What actually happens is quieter and worth saying: the box is in the panel, and the reviewer
 * never runs. Three reviewers on the gate round called this a hard failure; checking the code is
 * what corrected both them and the warning.</p>
 *
 * <p>A sentence rather than a block: the fix is the Update button one section down, and this stops
 * being true the moment somebody presses it.</p>
 */
function conventionsSkew(server: ServerStatus): string {
  const known = server.kind !== 'absent' && server.version.length > 0;
  if (!known || compareVersions(CONVENTIONS_ROLE_SINCE, server.version) <= 0) {
    return '';
  }

  return `  <div class="stale">The coai-mcp you have installed (${escapeHtml(server.version)}) does not `
    + `know <b>Conventions</b> is a role, so it will not run it — your code rounds are three code `
    + `roles, not four. Update it to ${escapeHtml(CONVENTIONS_ROLE_SINCE)} or later — the `
    + `<b>MCP server</b> tab.</div>`;
}

/**
 * Said out loud while the installed server would run a role this panel shows switched off.
 *
 * <p>Below {@link ROLE_SWITCH_SINCE} the server never looks for `COAI_ENABLED_*`, so it launches
 * every role whatever the boxes say. Louder than {@link conventionsSkew} deserves to be, because it
 * fails the wrong way round: an unticked box that still reviews tells a person the opposite of what
 * is happening, and they would only find out by reading the reviewer list of a finished round.</p>
 */
function roleSwitchSkew(server: ServerStatus, settings: CoaiSettings): string {
  const known = server.kind !== 'absent' && server.version.length > 0;
  const off = Object.entries(settings.roleEnabled).filter(([, on]) => !on).map(([role]) => role);
  if (!known || off.length === 0 || compareVersions(ROLE_SWITCH_SINCE, server.version) <= 0) {
    return '';
  }

  return `  <div class="stale">The coai-mcp you have installed (${escapeHtml(server.version)}) does not `
    + `know a role can be switched off, so it will run ${escapeHtml(off.join(', '))} anyway — `
    + `whatever these boxes say. Update it to ${escapeHtml(ROLE_SWITCH_SINCE)} or later — the `
    + `<b>MCP server</b> tab.</div>`;
}

/**
 * The `coai-mcp` that reads a person's own roles at all.
 *
 * <p>The third skew of this shape, and the quietest of the three. Below this version `COAI_ROLES` is
 * never read: the roles are drawn in this section and on the roles page, and they run in no round —
 * nothing fails, nothing errors, and nothing anywhere would say so. Same rule as its two neighbours:
 * only when the server is KNOWN and strictly older, naming the version that is installed and the
 * roles that will not run.</p>
 */
function customRolesSkew(server: ServerStatus, settings: CoaiSettings): string {
  const known = server.kind !== 'absent' && server.version.length > 0;
  const own = settings.roles.filter((r) => !isBuiltIn(r.id)).map((r) => r.name ?? r.id);
  if (!known || own.length === 0 || compareVersions(CUSTOM_ROLES_SINCE, server.version) <= 0) {
    return '';
  }

  return `  <div class="stale">The coai-mcp you have installed (${escapeHtml(server.version)}) does not `
    + `read roles you added, so ${escapeHtml(own.join(', '))} will not run — whatever these boxes `
    + `say. Update it to ${escapeHtml(CUSTOM_ROLES_SINCE)} or later — the <b>MCP server</b> tab.</div>`;
}

/**
 * Said out loud while the installed server would consult through the reviewer row instead of the
 * definition the Consultant section draws.
 *
 * <p>The fourth skew of this shape, and it fails the way {@link roleSwitchSkew} does — BACKWARDS:
 * the section shows a consultant's own endpoint and CLI path while an older server runs the
 * reviewer's, and a consultant defined with no reviewer row is drawn as one and refused as "not
 * configured". Measured against the released server on 2026-09-15, story B4 of
 * the "consultant has its own vendors" plan; the server module notes has the replies verbatim.
 * The SENTENCE is `consultantSkewNote`'s — pure, with the version as an argument, tested where it
 * lives — and this only puts it in the section it is about, in the class its three siblings use, so a
 * person reads one kind of warning for one kind of problem. It is rendered in `panelView.ts` rather
 * than in `consultantView.ts` because the installed server is the PANEL's knowledge, not the
 * section's: `consultantBody` takes the settings and the callers' picks and knows nothing about a binary.</p>
 */
function consultantSkew(state: PanelState): string {
  // The rows go in because the note's question is what an OLDER server would answer, and an older
  // server answers through them: a definition a row still backs reaches the same place on both
  // halves, and only one nothing backs is mishandled. (gemini, B4's plan round.)
  // And a consultant on a runtime that server cannot consult on at all: named, never withheld.
  const notes = [
    consultantSkewNote(state.server.version, state.settings.consult, state.vendors),
    consultantRuntimeSkewNote(state.server.version, state.settings.consult),
    consultantsManyNote(state.settings.consult, state.serverFeatures),
  ];

  return notes.filter((note) => note.length > 0).map((note) => `  <div class="stale">${escapeHtml(note)}</div>\n`).join('');
}

/**
 * One vendor id pointing at two endpoints — the consultant's, and the reviewer's of that name.
 *
 * <p>Beside the section rather than inside it, and for the same reason as {@link consultantSkew}:
 * the sentence needs the reviewer ROWS, which `consultantBody` does not take. The `stale` class is the
 * one its three siblings use, so a person reads one kind of warning for one kind of problem. A stored
 * definition can still name an id a reviewer row holds at another endpoint — written before the picks,
 * or by hand — and the panel says so rather than rewriting what somebody stored. (gemini, C6's code
 * round.)</p>
 */
function vaultKeySplit(state: PanelState): string {
  const note = vaultKeyNote(state.settings.consult, state.vendors);

  return note.length === 0 ? '' : `  <div class="stale">${escapeHtml(note)}</div>\n`;
}

/**
 * What a configured Team server will NOT run, said here rather than in a round's result.
 *
 * <p>A role a Team server refuses is already named once per (vendor, role) when the round comes
 * back. By then somebody has waited for a review that was never going to include it. The panel
 * already holds every configured server's catalog to draw its health, so the same fact can be stated
 * where the role is configured — which is the argument plan 2 settled for the version-skew banner.</p>
 *
 * <p>Silent in the ordinary case: no Team servers, or every server running the role. A person with
 * only local CLIs never sees any of this.</p>
 */
function serverNotes(state: PanelState, role: RoleRow): string {
  const lines = roleOnServers(
    // A STALE catalog is not an answer about roles. `refreshCatalog` keeps the previous one when a
    // fetch fails and marks it `stale`, so the Team servers section can still say what it last knew
    // — but "what it last knew" is a different claim from "what this server runs", and passing it
    // here would report an obsolete capability as current. Dropped to `undefined`, which is the
    // unreachable state and says so. (CodeRabbit, plan 3's pull request.)
    (state.teamServers ?? []).map((one) => ({
      name: one.server.id,
      catalog: one.stale ? undefined : one.catalog,
    })),
    role.id,
    role.name ?? role.id,
  );

  return lines.map((line) => `  <div class="hint">${escapeHtml(line)}</div>`).join('\n');
}

export function promptsBody(state: PanelState): string {
  const s = state.settings;
  // The COMPOSED catalog rather than the shipped five: a role a person added is drawn here beside
  // them, under the name they gave it, with its own rounds, threshold and pickers. `composed` is the
  // same order the server runs and the same edits it applies, so the box and the round agree.
  const all = composed(s.roles);
  const roleRow = (role: RoleRow): string => {
    const label = role.name ?? role.id;
    const stage = stageOf(role);
    // A switch, but only on the CODE roles: the plan stage has one role, and a checkbox whose only
    // setting turns the whole stage off is a different feature nobody asked for.
    const switched = stage !== 'plan';
    // Off by EITHER switch — `roleEnabled` and the catalog's `active` — the server reads both, and Roles & prompts
    // shows them as one (E5.1b).
    const on = isActive(role) && (!switched || roleIsOn(s, role.id));
    const inactive = !isActive(role) ? ' off' : '';
    const off = switched && !on ? ' off' : '';
    // How many times this role asks and how much it may still find, in one box. Stages draws no tick of its own: a role
    // has ONE switch, on Roles & prompts (E4.3).
    return `<div class="role role-${roleTone(role.id, stage)}${off}${inactive}">
  <div class="head"><span class="name">${escapeHtml(label)}</span></div>
${switched && !on ? '  <div class="hint">Off — its switch is under Roles &amp; prompts.</div>' : ''}
${serverNotes(state, role)}
  <div class="field inline">
    ${labelled(`rounds-${role.id}`, 'Rounds', 'maxRounds')}
    <input type="number" id="rounds-${role.id}" min="1" max="6" data-setting="rounds" data-role="${role.id}"
           value="${s.rounds[role.id] ?? 2}"${on ? '' : ' disabled'}>
  </div>
  <div class="field inline">
    ${labelled(`threshold-${role.id}`, 'Passes at or under', 'gateThreshold')}
    <input type="number" id="threshold-${role.id}" min="0" data-setting="thresholds" data-role="${role.id}"
           value="${s.thresholds[role.id] ?? 3}"${on ? '' : ' disabled'}>
  </div>
</div>`;
  };

  // By BUCKET, which is what a ROUND is selected by. A document role used to be filtered out
  // here because it took part in nothing; since plan 4 it has a round, and a role with a round
  // but no budget and no switch on this panel is a role a person cannot configure.
  // Each stage's boxes in the page's columns (`cardColumns.ts`): two side by side on a wide editor.
  const boxes = (bucket: string): string => cardColumns(all.filter((r) => bucketOf(r) === bucket).map(roleRow).join('\n'));
  const plan = boxes(PLAN_CODE);
  const code = boxes(RESULT_CODE);
  const documents = boxes(RESULT_DOCUMENT);
  // The fourth stage's own group (S2.1 of the feature-review plan): its role has a round, a budget
  // and a switch of its own, and drawing it among the code roles would count it into a fan-out it
  // takes no part in. The stage's vendor tick and its tool are epic 3's; this is what the seed forces.
  const features = boxes(FEATURE_CODE);
  // The fifth stage's group (issue #1136): the tests gate's role has its own budget and switch, and drawn among the code
  // roles it would be counted into a fan-out it takes no part in.
  const tests = boxes(TESTS_CODE);
  // The gates' roles (issue #1174), each with its own budget and switch, read by review_variants.
  const gates = `${boxes(ARCHITECTURE_GATE_CODE)}\n${boxes(DESIGN_GATE_CODE)}`;

  return stagesBody(state, { plan, code, documents, features, tests, gates });
}

/** The two answers to "who chooses at a gate", in the words of the Settings page (issue #1174). */
const GATE_PICKER_CHOICES: readonly (readonly [string, string])[] = [['person', 'Wait for me'], ['models', 'Let the models pick']];

/** The languages of the gate texts, each in its own words (issue #1248). */
const GATE_LANGUAGE_CHOICES = GATE_LANGUAGES.map((code) => [code, LANGUAGES.find((one) => one.code === code)?.label ?? code] as const);

/** The two questions of the gear menu on a gate page, asked here too (issue #1263). */
const GATE_TEXTS_CHOICES: readonly (readonly [GateView['texts'], string])[] = [['hidden', 'Hidden'], ['narrow', 'Narrow'], ['wide', 'Wide']];
const GATE_SCREENS_CHOICES: readonly (readonly [GateView['screens'], string])[] = [['list', 'A list'], ['buttons', 'Buttons']];

const gateViewFields = (view: GateView): string => `  <div class="field inline"><span class="label">Texts when a gate opens</span>
    ${segmentedRadio(GATE_VIEW_SETTINGS.texts, view.texts, 'Texts when a gate opens', GATE_TEXTS_CHOICES)}</div>
  <div class="field inline"><span class="label">Screens of a drawing</span>
    ${segmentedRadio(GATE_VIEW_SETTINGS.screens, view.screens, 'Screens of a drawing', GATE_SCREENS_CHOICES)}</div>
  <div class="hint">Count from the next gate you open. The gear on a gate page changes the same two.</div>`;

/** Who chooses at each gate, and in which language the gates speak. */
const gateFields = (s: CoaiSettings): string => `  <div class="field inline"><span class="label">Design gate</span>
    ${segmentedRadio('designGatePicker', s.designGatePicker, 'Who chooses at the design gate', GATE_PICKER_CHOICES)}</div>
  <div class="field inline"><span class="label">Architecture gate</span>
    ${segmentedRadio('architectureGatePicker', s.architectureGatePicker, 'Who chooses at the architecture gate', GATE_PICKER_CHOICES)}</div>
  <div class="field inline"><span class="label">Language of the gate texts</span>
    ${segmentedRadio('gateLanguage', s.gateLanguage, 'Language of the gate texts', GATE_LANGUAGE_CHOICES)}</div>
  <div class="hint">Buttons, headings and the agent\u2019s explanations. Words inside a drawing stay as they are in the product. Counts from the next file that Claude draws; no restart. A file that is already drawn keeps its language, but the buttons around it change when you open it again.</div>`;

/** Each stage's role boxes, drawn. */
interface RoleGroups {
  readonly plan: string;
  readonly code: string;
  readonly documents: string;
  readonly features: string;
  readonly tests: string;
  readonly gates: string;
}

/**
 * The stages around their role boxes: the workspace, the notes and the way to the roles — a jump to
 * Roles &amp; prompts (E5.1 step 1).
 */
function stagesBody(state: PanelState, { plan, code, documents, features, tests, gates }: RoleGroups): string {
  const s = state.settings;

  return `<div class="role-group">
  <div class="group-head">Plan stage</div>
${plan}
</div>
<div class="role-group">
  <div class="group-head">Code stage \u2014 ${fanOut(state)}</div>
${roleSwitchSkew(state.server, s)}
  <div class="field">
    ${labelled('codeWorkspace', 'What a reviewer gets', 'codeWorkspace')}
    ${segmentedRadio('codeWorkspace', s.codeWorkspace, 'What a reviewer gets', [['none', 'Fast — diffs only'], ['worktree', 'Full — with the code']])}
    <div class="hint">Fast sends the diff, the plan and this project’s rules — and nothing to explore. Measured on one commit: every hosted model found MORE that way, at a half to a third of the tokens. Full also gives a CLI reviewer a read-only copy of the committed files, for a review that needs the surrounding code.</div>
  </div>
  <div class="hint"><b>Conventions</b> is a code role of its own, with one prompt: it judges the diff against the rules this project has written down \u2014 <code>CLAUDE.md</code>, <code>AGENTS.md</code>, <code>GEMINI.md</code>, <code>.claude/rules</code> \u2014 and the shared conventions, and nothing else. It is skipped only when there are neither. Each role asks its first prompt in every round; other prompts of a role are stored and not asked.</div>
${conventionsSkew(state.server)}
${customRolesSkew(state.server, s)}
${code}
</div>
<div class="role-group">
  <div class="group-head">Document stage</div>
  <div class="hint">What <code>review_document</code> runs: reviewers that read a DOCUMENT rather than a diff \u2014 a specification, a policy, a proposal. No checkout, no change, and no plan round before it. A document review is its own session, keyed by the document, so one branch holds as many of them as you like.</div>
${documents}
</div>
<div class="role-group">
  <div class="group-head">Feature stage</div>
  <div class="hint">What <code>review_feature</code> runs: a reviewer that reads a whole plan’s worth of code, OUTLINED, once every epic has landed — plan-to-code gaps across epics, the seams between them, the members that changed. Which models review a feature is each Models card’s <b>reviews features</b> tick. That tick is also the switch: with no model ticked, the gate records that it did not run and does not block.</div>
${features}
</div>
<div class="role-group">
  <div class="group-head">Tests stage</div>
  <div class="hint">What <code>review_tests</code> runs, after the code stage of the same branch: a reviewer that checks the Critical tests are really critical and enough, the definition of done and the acceptance checks \u2014 the fewest tests that still guarantee quality. The count rule (Additional never more than Critical; at most half from six Critical on) is checked by the server before any reviewer. The models that review code review tests.</div>
${tests}
</div>
<div class="role-group">
  <div class="group-head">Design and architecture gates</div>
  <div class="hint">What <code>review_variants</code> runs, after a plan that declared <code>UI change: yes</code> or <code>Architecture change: yes</code>: one review round of the variants Claude drew, before you choose. The models that review plans review the variants. Whatever \u201CWhat a reviewer gets\u201D says, a CLI reviewer gets a read-only copy of the committed files here, to check the drawings against the product. An API, local or Team server reviewer gets the prompt only.</div>
${gateFields(s)}
${gateViewFields(state.gateView ?? DEFAULT_GATE_VIEW)}
${gates}
</div>
<div class="field">
  ${editorWay('reviews/roles', 'Edit roles…')}
  <div class="hint">Add a review role of your own — a question this product does not ship — or rewrite the text of one it does. The five above are there too.</div>
</div>`;
}


/**
 * The spending itself, which advances while a round runs, so it travels as a patch rather than a
 * repaint: a repaint reloads the webview, and a reload closes whatever dropdown was open.
 */
export /**
 * What one vendor cost: what it billed, and what its rates say about the lines nobody billed — or nothing.
 *
 * <p>Never the same line twice. A reported cost is the fact, and a billed line is never re-estimated;
 * a line its vendor did not bill is priced at its own model's rate and shown apart, as `$0.42 +
 * ~$3.00`, because a sum of the two is a number nobody can check. An estimate with no rate behind it
 * is a guess dressed as a number, so that stays a dash. The tilde is load-bearing — it is the
 * difference between what somebody charged and what we worked out — and `≥` says some line could not
 * be priced at all.</p>
 */
function spend(row: { costUsd: number | null; estimatedUsd: number | null; floor?: boolean }): string {
  return atLeast(row.floor === true, total(row.costUsd, row.estimatedUsd));
}

/** `≥ ` before a figure that leaves something out — never before a dash, which already says nothing is known. */
function atLeast(floor: boolean, shown: string): string {
  return floor && shown !== '—' ? `≥ ${shown}` : shown;
}


/** The total, saying which half is billed and which is worked out. */
function total(billed: number | null, guessed: number | null): string {
  if (billed === null && guessed === null) {
    return '—';
  }
  if (guessed === null) {
    return money(billed);
  }

  return billed === null ? estimated(guessed) : `${money(billed)} + ${estimated(guessed)}`;
}

/** One ledger's half of the page: what it draws, and what it spent — so the page can add them up. */
interface Half {
  readonly html: string;
  readonly totals: {
    readonly tokens: number;
    readonly cost: number | null;
    readonly guess: number | null;
    /** Reviewers only: a chat card carries no duration, and the joint line shows none. */
    readonly seconds: number;
    /** Reviewers only: some ledger line could not be priced, so the money is at least what is shown. */
    readonly floor?: boolean;
  };
}

/**
 * The spending region on its own — what the provider patches when the window changes.
 *
 * <p>Today/Week/Month/Year is arithmetic over rows the extension already holds. It used to go
 * through the full repaint — which stats the server binary, probes every vendor CLI, asks GitHub
 * what is published and fetches two price tables — so choosing a window took seconds for a sum.</p>
 */
function reviewersRegion(
  usage: readonly UsageEntry[],
  window: Window,
  vendors: readonly Vendor[],
  prices: Readonly<Record<string, ModelPrice>>,
  teamServers: readonly TeamServerState[] = [],
): Half {
  // What each Team server says was spent ON IT, under this machine's own totals. The server keeps
  // that ledger — a review that ran there left no line in this machine's — so the two are shown
  // beside each other rather than summed into a number neither of them holds.
  const team = teamServers
    .filter((s) => s.email.length > 0)
    .map((s) => teamUsageBlock(s, shortNumber))
    .join('\n');
  // The same canonical list the cards are drawn from, so a vendor is one colour on both.
  const colour = vendorPalette(vendors.map((v) => v.id));
  const rows = totalsByVendor(within(usage, window, new Date()), vendors, (modelId) => prices[modelId]);
  if (rows.length === 0) {
    return {
      html: `<div class="empty">Nothing recorded on this machine in this window yet.</div>
${team}`,
      totals: { tokens: 0, cost: null, guess: null, seconds: 0 },
    };
  }

  const busiest = Math.max(...rows.map((r) => r.tokensIn + r.tokensOut));
  const cards = rows
    .map((r) => {
      const total = r.tokensIn + r.tokensOut;
      const failed = r.failed === 0 ? '' : ` · <span class="warn">${r.failed} failed</span>`;
      return `<div class="spend">
  <div class="head"><span class="name" style="color:${colour(r.provider)}">${escapeHtml(r.provider)}</span><span class="cost">${spend(r)}</span>
    <button class="link forget" data-command="forgetUsage" data-id="${escapeHtml(r.provider)}"
            title="Clear ${escapeHtml(r.provider)}'s recorded runs from this chart. Nothing is deleted from the ledger — the row simply stops counting what is already there, and comes back the next time this vendor runs."
            aria-label="Forget ${escapeHtml(r.provider)}'s recorded spending">✕</button></div>
  <div class="bar"><span style="width:${barWidth(total, busiest)}%"></span></div>
  <div class="figures">${shortNumber(r.tokensIn)} in · ${shortNumber(r.tokensOut)} out · ${r.runs} run(s)${failed}</div>
  <div class="hint">${shortDuration(r.seconds)} total · ${shortDuration(r.averageSeconds)} average</div>
</div>`;
    })
    .join('\n');

  const all = rows.reduce(
    (t, r) => ({
      tokens: t.tokens + r.tokensIn + r.tokensOut,
      cost: r.costUsd === null ? t.cost : (t.cost ?? 0) + r.costUsd,
      // Kept apart from `cost` all the way to the end: a total that mixes what a vendor billed with
      // what we worked out from a rate somebody typed is a number nobody can check.
      guess: r.estimatedUsd === null ? t.guess : (t.guess ?? 0) + r.estimatedUsd,
      seconds: t.seconds + r.seconds,
      runs: t.runs + r.runs,
    }),
    { tokens: 0, cost: null as number | null, guess: null as number | null, seconds: 0, runs: 0 },
  );
  // One row that could not price a line makes every vendor's total a floor too.
  const floor = rows.some((r) => r.floor);

  return {
    html: `${cards}
<div class="hint total">All vendors: ${shortNumber(all.tokens)} tokens · ${atLeast(floor, total(all.cost, all.guess))} · ${summedTimeSpent(rows)}</div>`,
    totals: { ...all, floor },
  };
}

/**
 * What the summed duration IS, said rather than implied — issue #116.
 *
 * <p>The line used to end in a bare `2.0 h`, which beside per-vendor cards that each read
 * `38 s total · 12 s average` looks like it might be elapsed time for the window. It is not: three
 * reviewers running in parallel for ten minutes put thirty minutes into this number. So it says it
 * is a sum and over how many vendors, gives the average per RUN — the same thing `x average` means
 * on every card above it, because two averages meaning different things on one page is worse than
 * none — and names the vendor that spent the most.</p>
 *
 * <p>"vendors", not "agents": every card here is a vendor and the line already opens `All vendors:`.
 * The request used the word "agent" for the same thing, and using both would invent a second level this
 * data does not have.</p>
 */
function summedTimeSpent(rows: readonly VendorTotals[]): string {
  // Derived HERE, from the rows the cards are drawn from, rather than taken as a second argument
  // beside them: a caller could otherwise hand this function filtered rows and an unfiltered total,
  // and the line would count its vendors from one window and its seconds from another. Raised on the
  // code round, and it is the plan's "same window, same forget-marks" made structural.
  const seconds = rows.reduce((t, r) => t + r.seconds, 0);
  const runs = rows.reduce((t, r) => t + r.runs, 0);

  const named = `${shortDuration(seconds)} summed across ${rows.length} vendor${rows.length === 1 ? '' : 's'}`;
  // Cannot be zero for a vendor that has a row — a row IS at least one run — but an unguarded
  // division renders `Infinity` on a page rather than throwing anywhere anybody would see it.
  const average = runs === 0 ? '' : ` · ${shortDuration(seconds / runs)} average per run`;

  // Computed only when there is something to compare, rather than computed and then hidden: with one
  // row there is no "longest", and asking for one over an empty list is a reduce with no seed.
  if (rows.length < 2) {
    return `${named}${average}`;
  }
  // `>` keeps the FIRST of equal values, and `totalsByVendor` orders rows busiest-by-tokens first,
  // so a tie always names the same vendor rather than whichever the engine happened to visit.
  const longest = rows.reduce((most, r) => (r.seconds > most.seconds ? r : most));

  return `${named}${average} · ${escapeHtml(longest.provider)} longest at ${shortDuration(longest.seconds)}`;
}

/** What the chat ledgers hand the page: every turn and every invocation, unfiltered. */
export interface ChatLedgers {
  readonly turns: readonly ChatTurnRecord[];
  readonly doors: readonly ChatDoorRecord[];
  /**
   * A recorded id, turned into the vendor whose row it belongs in.
   *
   * <p>The ledgers hold the id of the model PRESET in force, because a preset is what a chat is
   * switched between - and a preset id is a generated string nobody recognises. Resolved here rather
   * than at write time, so that every line already on disk is named correctly too.</p>
   */
  readonly vendorOf?: ChatVendorOf;
}

/** A number, or a dash — never a zero standing in for "nobody knows". */
function orDash(value: number | null, write: (one: number) => string): string {
  return value === null ? '—' : write(value);
}

/**
 * One chat card — deliberately the shape of a reviewer's card above it.
 *
 * <p>It was a table first, on the grounds that a chat row carries a model and two rates that a card
 * has no room for. The operator looked at the two halves and said the second should read like the
 * first: *"выглядеть должно так же как ревьюверы, с полосочкой"*. They are one question about two
 * ledgers, and two layouts make them look like two questions.</p>
 *
 * <p>So the card is the reviewer's card, and what a reviewer has no equivalent of goes UNDER it in
 * the same quiet line the durations use there — the two rates, what this pair has cost altogether,
 * and how often it was reached for.</p>
 *
 * <p>A pair with no vendor at all is a real state — a window where nothing was configured, reached
 * for anyway — and it is NAMED rather than dropped or folded into somebody else's card.</p>
 */
function chatSpendCard(row: ChatSpendRow, busiest: number, colour: (provider: string) => string): string {
  const named = row.provider.length > 0;
  const rate = (per: number | null): string => orDash(per, (one) => `$${one}`);
  const model = row.model.length > 0 ? row.model : '—';
  // A line of three dashes says nothing anybody can act on. Nothing prices this model is a FACT, and
  // it is the one that explains why the money beside it is empty, so it is said in words.
  const rates = row.inPerMillion === null && row.outPerMillion === null
    ? 'no rate set for this model'
    : `${rate(row.inPerMillion)} in · ${rate(row.outPerMillion)} out per million`;
  const ever = total(row.allTimeUsd, row.allTimeEstimatedUsd);
  const allTime = ever === '—' ? '' : ` · ${ever} all time`;

  // The ✕ the Reviewers half has had since this tab shipped, in the same place and with the same
  // words. It carries the MODEL as well as the vendor, because a chat row is a pair and one id
  // cannot name it. Both halves are escaped: a model id is written by a vendor, and one carrying a
  // quote would otherwise close the attribute and forge the pair the button acts on. (codex, the
  // plan round.)
  //
  // The `nothing chosen` row gets none: there is no pair to forget, and a control that cannot act is
  // worse than no control.
  const forget = named
    ? `<button class="link forget" data-command="forgetChat" data-id="${escapeHtml(row.provider)}" data-model="${escapeHtml(row.model)}"
            title="Clear ${escapeHtml(named ? `${row.provider} · ${model}` : model)}'s recorded chat from this chart. Nothing is deleted from the ledger — the row simply stops counting what is already there, and comes back the next time this model answers."
            aria-label="Forget ${escapeHtml(`${row.provider} · ${model}`)}'s recorded chat spending">✕</button>`
    : '';

  return `<div class="spend">
  <div class="head"><span class="name" style="color:${named ? colour(row.provider) : 'inherit'}">${escapeHtml(named ? row.provider : 'nothing chosen')}</span><span class="model">${escapeHtml(model)}</span><span class="cost">${total(row.costUsd, row.estimatedUsd)}</span>${forget}</div>
  <div class="bar"><span style="width:${barWidth(row.tokensIn + row.tokensOut, busiest)}%"></span></div>
  <div class="figures">${shortNumber(row.tokensIn)} in · ${shortNumber(row.tokensOut)} out · ${row.turns} turn(s)</div>
  <div class="hint">${rates}${allTime}</div>
  <div class="hint">asked ${row.asked} · opened ${row.opened}</div>
</div>`;
}

/** What the CHAT has cost — the second ledger on this page, and the one it never counted. */
function chatRegion(
  chat: ChatLedgers,
  window: Window,
  prices: Readonly<Record<string, ModelPrice>>,
  colour: (provider: string) => string,
): Half {
  // ONE pass over each ledger, for the cards and the total together - the second call used to redo
  // the whole aggregation. (Four reviewers of the code round, independently.)
  const priceOf: ChatPriceOf = (model) => prices[model];
  const { rows, totals: sums } = chatSpend(chat.turns, chat.doors, window, new Date(), priceOf, chat.vendorOf);
  // A turn nobody priced adds nothing to the money, so the money is a floor — the same rule as an unpriced reviewer line.
  const totals = { tokens: sums.tokens, cost: sums.costUsd, guess: sums.estimatedUsd, seconds: 0, floor: sums.unpriced > 0 };
  if (rows.length === 0) {
    return {
      html: '<div class="empty">No conversations in this window. Ask a second model about a passage and'
        + ' what it costs appears here.</div>',
      totals,
    };
  }
  const busiest = Math.max(...rows.map((row) => row.tokensIn + row.tokensOut));
  // The counts come from the LEDGER rather than from adding the cards up, so they go on agreeing
  // with it whatever the row filter does.
  const unpriced = sums.unpriced === 0 ? '' : ` · ${sums.unpriced} turn(s) nobody priced`;

  return {
    html: `${rows.map((row) => chatSpendCard(row, busiest, colour)).join('\n')}
<div class="hint total">All chats: ${shortNumber(sums.tokens)} tokens · ${total(sums.costUsd, sums.estimatedUsd)}`
      + ` · asked ${sums.asked} · opened ${sums.opened}${unpriced}</div>`,
    totals,
  };
}

/** Two halves of one number, with a bill and a guess kept apart to the end. */
function bothHalves(one: number | null, two: number | null): number | null {
  return one === null && two === null ? null : Math.round(((one ?? 0) + (two ?? 0)) * 10_000) / 10_000;
}

/**
 * The spending region: two ledgers, named, with a line between them — and one line under both.
 *
 * <p>They are written by different programs and they answer different questions — `coai-mcp` appends
 * a line per REVIEWER while a round runs, and this extension appends a line per chat turn and per
 * invocation. Adding them up by eye is wrong often enough that the page says which is which and
 * draws a rule so nobody has to.</p>
 *
 * <p>And then adds them up ITSELF, under a second rule, because "what has this cost me" is one
 * question whichever half of the product spent it. The bill and the estimate stay apart across that
 * join, for the same reason they stay apart inside each half.</p>
 */
export function usageRegion(
  usage: readonly UsageEntry[],
  window: Window,
  vendors: readonly Vendor[],
  prices: Readonly<Record<string, ModelPrice>>,
  teamServers: readonly TeamServerState[] = [],
  chat: ChatLedgers = { turns: [], doors: [] },
): string {
  const reviewers = reviewersRegion(usage, window, vendors, prices, teamServers);
  const chats = chatRegion(chat, window, prices, vendorPalette(vendors.map((v) => v.id)));
  const tokens = reviewers.totals.tokens + chats.totals.tokens;
  const money = atLeast(reviewers.totals.floor === true || chats.totals.floor === true, total(
    bothHalves(reviewers.totals.cost, chats.totals.cost),
    bothHalves(reviewers.totals.guess, chats.totals.guess),
  ));

  // TWO COLUMNS WHEN THERE IS ROOM, one when there is not - and the page decides, not the host: a
  // panel is dragged narrow and wide again without anybody redrawing it. The columns keep the width
  // the cards already had, so the wide layout is the same page side by side rather than a stretched
  // one. The rule between the halves belongs to the STACKED case; side by side, the gap is the
  // separator and the rule would be a line across nothing.
  return `<div class="ledgers-grid">
<section class="ledger-half"><h3 class="ledger">Reviewers</h3>
${reviewers.html}</section>
<hr class="ledgers">
<section class="ledger-half"><h3 class="ledger">Chat</h3>
${chats.html}</section>
</div>
<hr class="ledgers">
<div class="hint total everything">Reviewers and chat together: ${shortNumber(tokens)} tokens · ${money}</div>`;
}

/**
 * A round's identity across repaints — branch, stage, number and the instant it started.
 *
 * <p>Four fields rather than the round number: two rounds of the same number on two branches are
 * two rounds, and a re-run is a new one rather than the old one back.</p>
 */
export function roundKey(round: RoundRecord & { branch: string }): string {
  return `${round.branch}|${round.stage}|${round.number}|${round.startedUtc}`;
}

/**
 * The mark that leads a reviewer's status line — a glyph for a status we know, a held space for one
 * we do not.
 *
 * <p>Exported because it is a BRANCH, and a branch is tested by calling it. A substring assertion
 * over the generated page cannot tell a branch that returned the wrong glyph from one that returned
 * the right one: the page contains a glyph either way, and running/queued swapped would be green.</p>
 *
 * <p><b>An unrecognised status gets an EMPTY mark, not nothing.</b> The vocabulary is the server's —
 * `ReviewerState.status` is a free string, not a union — so inventing a glyph for a word we have not
 * seen would be a guess rendered as a fact. But returning nothing would start that row's text a
 * glyph-width to the left of every other row, and a ragged column is the "hard to read" this whole
 * change is against. The span holds the column; the meaning is left alone.</p>
 *
 * <p>Every glyph here already ships in this product — the tick and the cross on the rounds-log page,
 * the circular arrow on the vendor cards' run and update buttons, the ellipsis throughout the prose —
 * so none of them is a new font risk on a machine this has not been tried on.</p>
 */
export function statusMark(status: string): string {
  // `Object.hasOwn`, not a truthiness check on the lookup: a plain object answers for every name it
  // INHERITED, so `STATUS_MARKS['toString']` is a function rather than undefined, and the row came
  // out carrying `mark-toString` and the words `function toString() { [native code] }`. The status
  // is a free string the server writes; nothing sends that word today, which is precisely why it
  // would have been found in somebody's hand-edited session file instead of here. (codex, the code
  // round.)
  if (!Object.hasOwn(STATUS_MARKS, status)) {
    // Deliberately a quiet fallback rather than the fail-fast that coding-style.md asks of an
    // unknown name. The vocabulary is the SERVER's — a newer one may write a word this build has
    // never heard of — so refusing it would blank a panel over a reviewer that is working fine.
    return '<span class="mark" aria-hidden="true"></span>';
  }

  return `<span class="mark mark-${status}" aria-hidden="true">${STATUS_MARKS[status]}</span>`;
}

/**
 * The four statuses the sidebar can mark. Anything else is the server's word and stays unmarked.
 *
 * <p>Colour is never the only signal — the word is written beside the glyph in every case, which is
 * the same rule the role tones are held to.</p>
 */
const STATUS_MARKS: Readonly<Record<string, string>> = {
  done: '✓',
  running: '⟳',
  queued: '…',
  failed: '✗',
};


/**
 * The three regions the provider may patch without reloading the webview — the round in flight, a
 * waiting question, and a consultation being had. Everything else on the panel is a control, and a
 * control only changes when the person changes it.
 *
 * <p>A consultation is here rather than in the repaint for the reason the other two are: the section
 * around it holds pickers and a text box somebody may be editing, and rebuilding the page under a
 * caret to say a turn finished is the defect `withholdsRepaint` exists for.</p>
 */
export function liveRegions(
  state: PanelState,
  nowMs: number = Date.now(),
): Regions {
  return {
    qconsults: activeQuestionsBody(state.qconsults ?? [], nowMs),
    designGates: gatesBody(state.gates, 'design', state.otherGates, state.gateAsker),
    architectureGates: gatesBody(state.gates, 'architecture', state.otherGates, state.gateAsker),
    manualTests: gatesBody(state.gates, 'manual', state.otherGates, state.gateAsker),
    notifications: notificationsBody(state),
    teamServers: teamServersRegion(state),
  };
}

/**
 * A model list as SELECT options: the default first, every known model, the saved value
 * kept even when unknown, and "another model…" as the way out of the list.
 *
 * <p>A select rather than a datalist, learned the hard way: a datalist FILTERS its options by the
 * field's current value, so the moment a model was chosen every other option vanished and the
 * picker read as broken.</p>
 */
export function modelOptions(models: readonly ModelChoice[], current: string, emptyLabel: string): string {
  const known = models
    .map((m) => `<option value="${escapeHtml(m.id)}"${m.id === current ? ' selected' : ''}>${escapeHtml(m.label)}</option>`)
    .join('\n      ');
  return `<option value=""${current === '' ? ' selected' : ''}>${emptyLabel}</option>
      ${known}
      <option value="__other__">another model…</option>`;
}

/** A label with its explanation beside it. */
function labelled(forId: string, text: string, key: HelpKey): string {
  return `<label for="${forId}">${help(key)}${escapeHtml(text)}</label>`;
}

/** Every value here came from a file or a person; none of it may become markup. */
// Re-exported so every existing importer keeps working; the function itself lives in its own module
// now, because `teamServerView` also builds markup and importing it from here would be a cycle —
// which is exactly why a private fourth copy appeared. See `escapeHtml.ts`.
export { escapeHtml } from './escapeHtml';

const CSS = `
  table.places { width: 100%; border-collapse: collapse; margin: 6px 0; }
  table.places th, table.places td { text-align: left; padding: 4px 8px 4px 0; border-bottom: 1px solid var(--vscode-panel-border); vertical-align: top; }
  table.places td.path { font-family: var(--vscode-editor-font-family); font-size: .92em; overflow-wrap: anywhere; }
${MENU_BASE_CSS}
  h2 {
    font-size: calc(11rem / 13); text-transform: uppercase; letter-spacing: .06em; opacity: .75;
    margin: 10px 0 6px; font-weight: 600;
  }
${MENU_SECTION_CSS}
  .sec-reviewers > summary { color: var(--tone-arch); }
  .sec-prompts   > summary { color: var(--tone-plan); }
  .sec-gate      > summary { color: var(--tone-sec); }
  .sec-limits    > summary { color: var(--tone-limits); }
  .sec-keys      > summary { color: var(--tone-keys); }
  .sec-side      > summary { color: var(--tone-keys); }
  /* The two stage boxes sit on one line under the model: they are one decision about this vendor. */
  .vendor .stages { display: flex; gap: 12px; flex-wrap: wrap; }
  /* A price and the stage it pays for, on one row: label, the number, then the box (issue #124).
     NOT .inline — that row's label grows (flex: 1 1 auto) and would absorb the slack, bunching the
     number against the box at the right edge instead of leaving it between them. Two flexible
     children of equal weight around a fixed number is what puts the price in the middle.
     What WRAPS is decided rather than left to chance: the basis widths keep the label with its own
     number on the first line and send the stage box to the next one, because a price separated from
     its label reads as belonging to neither. */
  .vendor .priced { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
  .vendor .priced > label { flex: 1 1 calc(96rem / 13); min-width: 0; margin-bottom: 0; }
  .vendor .priced > input[type="number"] { flex: 0 0 calc(64rem / 13); width: calc(64rem / 13); }
  .vendor .priced > .stages { flex: 1 1 calc(128rem / 13); min-width: 0; }
  /* A vendor that is off everywhere: the boxes stay visible, so their state is readable, and go
     inert, so nobody ticks one expecting it to mean something. The gate said the contradiction was
     the defect - not the boxes themselves. */
  .vendor .stages.off { opacity: .55; }
  .sec-server    > summary { color: var(--tone-uxdx); }
  /* The chat borrows the UX tone rather than taking a sixth colour: it is the one section that is
     not about the gate at all, and a new hue would say "another kind of setting" when what it is
     is another kind of WORK. */
  .sec-chat      > summary { color: var(--tone-uxdx); }
  /* The consultant takes the chat's tone for the same reason the chat took the server's: the two
     are one idea from opposite ends — a person asking another vendor about a passage, an AI asking
     one about the tree it is stuck in — and sharing a hue says so without a word. */
  .sec-consultant > summary { color: var(--tone-uxdx); }
  .sec-usage     > summary { color: var(--tone-arch); }
  /* One row of buttons that wraps: a phrase list is a handful of short labels, and a column of them
     would push everything below it off the fold for no gain. */
  .phrases { display: flex; flex-wrap: wrap; gap: 4px; margin-bottom: 6px; }
  /* The edge WIDTH is here and the hue is inline, per phrase — the same shape the reviewer cards
     use, and for the same reason: the colour is decided over the whole list rather than named by a
     class. Without this rule the inline colour has nothing to paint. */
  .phrases .run { flex: 0 1 auto; max-width: 100%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; border-left: 3px solid var(--vscode-panel-border); }
  /* The second a phrase says *Copied*, keyed on the mark the script already writes — no class of its
     own, because data-said is what guards the acknowledgement from arriving twice, and a second name
     for one state is a state that can disagree with itself.

     THE FILL GOES, and that is the point rather than a flourish. Measured against VS Code's own
     registry defaults, charts.green on the button background is 2.48:1 in the default dark theme and
     1.46:1 in the light one — a word nobody sees, which is what was complained about.

     It goes to TRANSPARENT rather than to a background of its own, and that correction came from the
     code round. This panel is a sidebar view whose body is already transparent, so the ground here is
     sideBar.background, which is DARKER than editor.background in the default dark theme and slightly
     off white in the light one — naming editor.background would have painted a lighter rectangle onto
     that ground for exactly one second. Against the real ground the token gives 9.74:1 in the default
     dark theme and 4.07:1 in the default light one, 8.40 / 3.90 on the registry defaults a theme that
     sets neither falls back to, and 11.52 / 9.31 in the two high-contrast themes.

     (No hex anywhere in here, and that is not fussiness: a comment in this stylesheet is inlined into
     the page, so panelView.test.ts sees it as page content and refuses colours of ours. It caught the
     first draft of this paragraph.)

     The light figure is AA-large rather than AA-normal, and it is this token's own ceiling against
     its own ground: the three charts.green-on-background controls already in this panel sit at the
     same ratio, and closing it would take a colour of ours, which the conventions forbid.
     testing.iconPassed reads as the apter token and was measured too — it defines one pale green for
     BOTH modes and lands at 2.00:1 on white, so it is not used.

     Specificity (0,3,1) beats button:hover at (0,1,1), which is deliberate — the mouse is still
     sitting on the button it just pressed. panelPhrasesScript.test.ts asserts that ranking against
     the parsed sheet rather than trusting this paragraph, and it ranks background-color as well as
     the shorthand, because a longhand restores a fill just as completely.

     No backticks in here: this comment is INSIDE the CSS template literal, and one would end it. */
  .phrases .run[data-said="1"] { background: transparent; color: var(--vscode-charts-green); font-weight: 600; }
  .field { margin: 8px 0; }
  .field > label { display: block; margin-bottom: 3px; }
  /* A checkbox and its "?" on one line, the "?" OUTSIDE the label: a click inside a label activates its
     checkbox, so a "?" in it flipped the setting when somebody only wanted to read what it does. */
  .check-row { display: flex; align-items: center; gap: 2px; margin-bottom: 3px; }
  .check-row > label { margin-bottom: 0; }
  .check-row > .help { margin-left: 4px; }
  .inline { display: flex; align-items: center; justify-content: space-between; gap: 10px; }
  /* A two-position switch: Fast on the left, Full on the right, the chosen half lit. */
  .seg { display: flex; border: 1px solid var(--vscode-widget-border, #3c3c3c); border-radius: 4px; overflow: hidden; }
  .seg label { flex: 1; display: flex; align-items: center; justify-content: center; gap: 6px;
               padding: 4px 8px; cursor: pointer; font-size: calc(12rem / 13); }
  .seg label.on { background: var(--vscode-button-background); color: var(--vscode-button-foreground); }
  .seg input { margin: 0; }
  .inline > label { flex: 1 1 auto; min-width: 0; margin-bottom: 0; }
  .inline > input[type="number"] { flex: 0 0 calc(64rem / 13); width: calc(64rem / 13); }
  /* Sixteen names, in a sidebar whose width is somebody else's choice: two columns where there is
     room, one where there is not, and never a reason to scroll sideways. */
  .inventory { opacity: .65; font-size: calc(11rem / 13); margin: 3px 0 0; padding-left: 16px;
    columns: 2; column-gap: 12px; overflow-wrap: anywhere; }
  .inventory li { break-inside: avoid; }
  input[type="text"], input[type="url"], input[type="number"], input[type="search"], select, textarea {
    background: var(--vscode-input-background); color: var(--vscode-input-foreground);
    border: 1px solid var(--vscode-input-border, transparent); border-radius: 2px;
    padding: 3px 6px; font-family: inherit; font-size: inherit;
    width: 100%; max-width: 100%; min-width: 0;
  }
  /* Vertical only. A sidebar's width is the person's choice, and a box they can drag wider than
     the view is exactly the horizontal scrollbar this panel is not allowed to grow. */
  textarea { resize: vertical; }
  button {
    background: var(--vscode-button-background); color: var(--vscode-button-foreground);
    border: none; border-radius: 2px; padding: 5px 10px; cursor: pointer;
    font-family: inherit; font-size: inherit; width: 100%; margin: 6px 0 0;
  }
  button:hover { background: var(--vscode-button-hoverBackground); }
  button.add { margin-top: 10px; padding: 7px 10px; font-weight: 600; }
  button.link {
    background: none; color: var(--vscode-textLink-foreground); padding: 0; width: auto;
    margin: 0; text-decoration: underline; font-size: calc(11rem / 13);
  }
  button.link:hover { background: none; color: var(--vscode-textLink-activeForeground); }
  .help {
    display: inline-block; width: calc(14rem / 13); height: calc(14rem / 13); line-height: calc(14rem / 13); margin-right: 6px;
    text-align: center; border-radius: 50%; font-size: calc(10rem / 13); font-weight: 700; cursor: help;
    background: var(--vscode-badge-background); color: var(--vscode-badge-foreground);
    opacity: .8; flex: 0 0 auto;
  }
  .help:hover { opacity: 1; }
  /* The left edge carries the vendor's colour — the same one its name has in Active gates and in
     the rounds log, so a reviewer can be followed from its settings to its running round without
     reading. The width is here and the COLOUR is inline, because it is computed per vendor rather
     than named by a class; the fallback keeps a card deliberate when there is no colour to give it.
     Same reasoning as the role cards below, and deliberately the same shape. */
  .vendor {
    border: 1px solid var(--vscode-panel-border);
    border-left: 3px solid var(--vscode-panel-border);
    border-radius: 3px; padding: 8px; margin: 8px 0;
  }
  .vendor .head { display: flex; align-items: center; gap: 6px; }
  .vendor .name { font-weight: 600; flex: 0 1 auto; min-width: 0; overflow: hidden; text-overflow: ellipsis; }
  .vendor input[type="checkbox"] { flex: 0 0 auto; margin: 0; }
  /* The play button sits between the name and remove, centred in the gap they leave. */
  /* The install button sits beside ▶ and is deliberately quieter: it is the thing you press
     once, on a machine that does not have the CLI yet. */
  .vendor .head .get { font-size: calc(11rem / 13); }
  .vendor .head .run {
    flex: 0 0 auto; width: auto; margin: 0 auto; padding: 1px 8px; line-height: 1.2;
    background: none; color: var(--vscode-charts-green); font-size: calc(13rem / 13);
    border: 1px solid transparent; border-radius: 3px;
  }
  .vendor .head .run:hover {
    background: var(--vscode-toolbar-hoverBackground); border-color: var(--vscode-charts-green);
  }
  /* The update button says, by its colour, whether there is anything to do — which is the question
     somebody actually has, and the one they used to answer by leaving the panel. Grey is the
     resting state AND the "could not tell" state: a button that lights up because a fetch failed
     would be worse than one that never lights up.

     These sit AFTER the .run:hover rule on purpose. They have the same specificity as it, so
     earlier they lost: .run:hover paints a green border, hovering is how a tooltip gets read, and every
     up-to-date button therefore turned green the moment anybody looked at it. Reported against
     0.20.0 within the hour. */
  .vendor .head .upd { font-size: calc(12rem / 13); color: var(--vscode-descriptionForeground); }
  .vendor .head .upd:hover { border-color: var(--vscode-descriptionForeground); background: none; }
  .vendor .head .upd.has-update { color: var(--vscode-charts-green); font-weight: 600; }
  .vendor .head .upd.has-update:hover {
    border-color: var(--vscode-charts-green); background: var(--vscode-toolbar-hoverBackground);
  }
  .question {
    border-left: 3px solid var(--vscode-inputValidation-warningBorder);
    background: var(--vscode-inputValidation-warningBackground);
    padding: 8px 10px; margin: 8px 0; border-radius: 0 3px 3px 0;
  }
  /* A failed round's question, laid out (questionLayout.ts): the lead, a line per reviewer, the question. */
  .question .failures { margin: 6px 0; padding-left: 16px; }
  .question .failed { margin: 3px 0; overflow-wrap: anywhere; }
  .question .ask { margin-top: 6px; font-weight: 600; }
  .question .meta { opacity: .7; font-size: calc(11rem / 13); margin-top: 4px; }
  .finding { font-size: calc(11rem / 13); opacity: .85; margin: 3px 0 0 8px; }
  .verdict {
    font-family: var(--vscode-editor-font-family); font-size: calc(11rem / 13); margin: 2px 0;
    overflow: hidden; text-overflow: ellipsis; white-space: nowrap;
  }
  .usage { font-size: calc(11rem / 13); opacity: .7; margin: 0 0 4px; }
  /* The gate files (issue #1174): a list of unknown length inside a sidebar section, so it scrolls in place. */
  #live-designGates, #live-architectureGates, #live-manualTests { max-height: 640px; overflow-y: auto; }
  .gate-file { margin: 0 0 6px; }
  .gate-file .subject { font-weight: 600; }
  .gate-file .line { white-space: normal; overflow-wrap: anywhere; }
  /* Manual tests (issue #1264): before or after the release, and the quiet line of the ones that wait for one. */
  .gate-kind { font-size: calc(11rem / 13); padding: 0 6px; border-radius: 8px; border: 1px solid var(--vscode-charts-yellow); }
  .gate-kind.after { border-color: var(--vscode-charts-purple); }
  .gate-later { margin: 4px 0 6px; font-size: calc(11rem / 13); opacity: .8; overflow-wrap: anywhere; }
  .gate-later summary { cursor: pointer; }
  .gate-later div { margin: 2px 0 0 12px; }
  /* The files of one terminal session, under its name (issue #1254). */
  .gate-terminal { display: flex; gap: 6px; align-items: baseline; margin: 6px 0 3px; font-weight: 600; }
  .gate-terminal i { font-style: normal; font-size: calc(9rem / 13); padding: 0 3px; border: 1px solid currentColor; border-radius: 3px; opacity: .7; }
  .gate-terminal span { min-width: 0; overflow-wrap: anywhere; }
  .gate-terminal small { font-weight: 400; opacity: .7; }
  .gate-group .gate-file { margin-left: 7px; padding-left: 9px; border-left: 1px solid var(--vscode-panel-border, var(--vscode-contrastBorder)); }
  /* A side that was not read, at the end of the list: small, in the warning colour. */
  .gate-side { font-size: calc(11rem / 13); margin: 0 0 6px; overflow-wrap: anywhere; }
  /* ⟳ at the right of a gate section's header, in the header's own colour. */
  summary .look { width: auto; margin: 0 0 0 auto; padding: 0 4px; background: transparent; color: inherit; line-height: inherit; }
  summary .look:hover { background: var(--vscode-toolbar-hoverBackground, transparent); }
  summary .look:disabled { opacity: .4; cursor: progress; }
  /* A running round is a block: nothing to open, so nothing to point at. */
  .round { margin: 0 0 4px; }
  .round .subject { font-weight: 600; }
  .round .line { white-space: normal; overflow-wrap: anywhere; }
  .round .branch { font-family: var(--vscode-editor-font-family); font-size: .92em; opacity: .85; }
  /* A hand promises something opens. Only the cards that DO open show one — the flat ones are a
     line, not a control, and offering a hand over them is the panel telling a small lie. */
  /* Shown for the moment between the click and the reviewers arriving. The body is built by the
     provider, so there is always a gap; an empty card during it reads as a card with nothing in it. */
  /* A model id is one unbreakable 30-character token and the sidebar is narrow: without this it
     does not wrap, it overflows. Raised on the code round — splitting the status onto its own line
     fixed where the status goes, not what a long identity line does. */
  .reviewer { font-size: calc(11rem / 13); opacity: .85; margin: 1px 0 1px 8px; overflow-wrap: anywhere; }
  /* What a reviewer is DOING, under what it IS. Indented from the row's own 8px, so the status sits
     about five spaces in from the card edge and a long model id no longer decides where the line
     breaks. A margin rather than spaces: this is not a monospace surface. */
  .reviewer .said { margin-left: 16px; }
  /* The mark leads the status line. inline-block with a FIXED WIDTH is what holds the column when
     there is no glyph — an unrecognised status gets an empty mark rather than nothing, so its words
     still start where every other row's words start. The margin is what keeps the glyph off the
     first letter; without it the line reads as one run. */
  .reviewer .said .mark { display: inline-block; min-width: 1.1em; vertical-align: baseline; margin-right: 2px; }
  .reviewer .said .mark-done { color: var(--vscode-charts-green); }
  /* Blue, not green, and not by accident: done is green because the operator named it, and two
     meanings on one colour in one column is the thing this change is against. Blue is also what the
     rounds-log page's running badge already uses. */
  .reviewer .said .mark-running { color: var(--vscode-charts-blue); }
  .reviewer .said .mark-queued { color: var(--vscode-charts-yellow); }
  .reviewer .said .mark-failed { color: var(--vscode-charts-red); }
  .badge { padding: 0 5px; border-radius: 8px; font-size: calc(10rem / 13); font-weight: 600; }
  .badge.running { background: var(--vscode-charts-green); color: var(--vscode-editor-background); }
  /* The editor's own error colour, so it reads as a problem in every theme rather than in one. */
  .badge.cannot-run {
    background: var(--vscode-inputValidation-errorBackground);
    color: var(--vscode-inputValidation-errorForeground, var(--vscode-foreground));
    border: 1px solid var(--vscode-inputValidation-errorBorder);
    margin-left: 6px;
  }
  .badge.stopped {
    background: var(--vscode-inputValidation-warningBorder);
    color: var(--vscode-editor-background);
  }
${CONSULTANT_HEALTH_CSS}
  .role-group { border: 1px solid var(--vscode-widget-border); border-radius: 4px; padding: 6px 8px 2px; margin: 0 0 10px; }
  /* One assistant's two model boxes, side by side: the sidebar is narrow, so a three-column table
     would squeeze the names it exists to show. Each box keeps its own label above it. */
  .model-pairs-head { font-weight: 600; margin: 4px 0 2px; }
  .model-pair { margin: 6px 0 8px; }
  .model-pair-boxes { display: flex; gap: 6px; }
  .model-pair-boxes label { flex: 1 1 0; min-width: 0; display: flex; flex-direction: column; font-size: calc(11rem / 13); opacity: .9; }
  .model-pair-boxes select { width: 100%; box-sizing: border-box; }
  .group-head { font-size: calc(11rem / 13); font-weight: 600; opacity: .8; margin: 0 0 6px; }
  /* A left edge rather than a filled box: it marks the role at a glance without turning the
     settings panel into four coloured slabs, and it survives a light theme unchanged. */
  .role { border: 1px solid var(--vscode-widget-border); border-left: 3px solid var(--tone-plan);
          border-radius: 3px; padding: 6px 8px 2px; margin: 0 0 8px; }
  .role .head { margin: 0 0 4px; display: flex; align-items: center; gap: 6px; }
  .role .name { font-weight: 600; }
  /* A role switched off keeps its colour on the edge — it is still that role — and dims everything
     that no longer applies. The name stays at full strength so the box is still findable. */
  .role.off .field { opacity: .5; }
  .role.off .name { opacity: .7; }

${ROLE_TONE_CSS}
  /* The spending card. It was called .usage, which the rounds section had already claimed for its
     own line - so opacity .7 from a rule written for something else dimmed every card, and the
     .hint inside it to .7 x .65. Nothing was broken; the whole section just read as disabled.
     A name each. */
  .spend { margin: 0 0 12px; }
  .spend .head { display: flex; align-items: baseline; justify-content: space-between; gap: 8px; }
  .spend .name { font-weight: 600; overflow: hidden; text-overflow: ellipsis; }
  /* The money is the quiet half of the row: a dash where a vendor does not price its own runs. */
  .spend .cost { font-size: calc(11rem / 13); opacity: .75; flex: 0 0 auto; }
  .spend .forget { flex: 0 0 auto; padding: 0 2px; font-size: calc(11rem / 13); opacity: .55; }
  /* A stale pasted snippet is worth noticing and not worth alarming about: the gate still
     works, the AI reading it is just being told an older story. */
  .stale {
    border-left: 3px solid var(--tone-limits); padding: 6px 8px; margin: 6px 0;
    font-size: calc(11rem / 13); background: var(--vscode-textBlockQuote-background);
  }
  /* The Backup block: a failure is said in the error colour (the last attempt, a setting that stops it), a finished backup in the quiet green. */
  .stale.backup-error { border-left-color: var(--vscode-errorForeground); color: var(--vscode-errorForeground); }
  .hint.backup-ok { color: var(--vscode-charts-green); }
  .spend .forget:hover { opacity: 1; color: var(--tone-keys); }
  /* The tokens are what the section is FOR, so they are read at full strength; the durations
     underneath stay a .hint, because they are context rather than the answer. */
  .spend .figures { font-size: calc(11rem / 13); margin: 3px 0 0; line-height: 1.45; }
  .bar { height: 6px; background: var(--vscode-editorWidget-background); border-radius: 3px;
         overflow: hidden; margin: 4px 0 2px; }
  .bar span { display: block; height: 100%; background: var(--vscode-button-background); }
  .warn { color: var(--vscode-editorWarning-foreground); }
  .total { margin-top: 8px; border-top: 1px solid var(--vscode-widget-border); padding-top: 6px; }
  .subject { font-weight: 600; margin: 6px 0 1px; }
  .empty { opacity: .6; font-style: italic; margin: 6px 0; }
  .status { margin: 2px 0 0; }
${SELECT_SEARCH_CSS}
${BUSY_CSS}
`;

/**
 * Every command a control in this panel can post.
 *
 * <p>It exists because the Update button did nothing for a day. The markup emitted
 * `data-command="installServer"`, the provider's switch had no case for it, and the click fell
 * into `default: return` — no error, no notification, no log. A button wired to nothing looks
 * exactly like a button whose work failed silently.</p>
 *
 * <p>The list is declared HERE, beside the markup that emits it, and the provider switches over
 * this type with an exhaustiveness check: a command added here without a case is a COMPILE error,
 * not a dead button. The test below adds the other half — a `data-command` in the markup that is
 * not in this list.</p>
 */
export const PANEL_COMMANDS = [
  'showNotifications',
  'openGate',
  // ⟳ in the header of the two gate sections: read the gate files of this side and the others now (issue #1217).
  'refreshGates',
  'addVendor',
  'removeVendor',
  'runVendor',
  'installServer',
  'checkForUpdate',
  // "Update the snippet" beside the line that says the workspace's coai snippet is behind (or names another source).
  'updateSnippet',
  'usageWindow',
  'installVendorCli',
  'updateVendorCli',
  'forgetUsage',
  'forgetChat',
  'reprobeLocal',
  // ≡ on an endpoint row: ask that endpoint which models its key can call.
  'listEndpointModels',
  // Takes the consultant's prompt override away, so the shipped prompt answers again. A command
  // rather than an emptied box: both do it, and only one of them is discoverable.
  'restoreConsultPrompt',
  // Only rendered when the probe SAW an engine on the Windows side that this WSL distro cannot
  // reach; on every other machine the button does not exist, because there is nothing to fix.
  'fixWslNetwork',
  // Posted by the model picker rather than by a button: "another model…" is a request to type one.
  'customModel',
  // The Consultant tab's health block (epic 5): one real, paid check of a
  // caller kind's consultant, confirmed first; and agy's allow rule onto the clipboard. Both carry the CALLER KIND as id.
  'checkConsultant',
  'copyConsultantSnippet',
  // The Consultant tab's several pickers (the "cons asks several consultants" plan E2.S3): Remove and Ask first carry `<caller>:<place>`,
  // Put them back carries the caller. The host decodes them in `consultantManyHost.ts`.
  'removeConsultant',
  'promoteConsultant',
  'restoreAlso',
  // An api card's "reset to calibrated default" (S3.8): takes ONE of the row's own settings away, so the
  // module's default applies again. Its id is `<vendor id>:<setting>` — three resets share the command.
  'resetApiSetting',
  // Team servers. Each is a button in the section above, and the provider's switch is checked for
  // exhaustiveness — a command added here without a case is a COMPILE error, not a dead button.
  'addTeamServer',
  'signInTeamServer',
  'signOutTeamServer',
  'removeTeamServer',
  // What a Team server runs, changed by its admins (issue #1292); the command for its own machine, onto the clipboard.
  ...TEAM_MANAGE_COMMANDS,
  'copyTeamCliCommand',
  // Save price on Setup › Team servers: the id is `<server>/<vendor>|<typed>`,
  // posted by the page's own handler (it reads the box beside the button); the host validates and refuses at the card.
  'savePlanPrice',
  // The Settings page's Models tab (the "one model catalog" plan E3.2): a use ticked on a row (id `<row>|<use>`), a
  // row duplicated, and a row removed after the page's own confirm — so the host asks no second question.
  'toggleUse',
  'duplicateModel',
  'removeModel',
  // A Kimi card's *Clear the stuck Kimi marker*: drawn only while the server reports a
  // standing marker for the row. Its id is the ROW; the host asks the server again and runs the one-shot mode on the path it names.
  'clearKimiMarker',
  // ✓ Check on a Models card: one paid turn of that row, asked first by the host (D10), kept as `model-<id>`.
  'checkModel',
  // A phrase, onto the clipboard. Handled in the provider rather than by a registered command,
  // because it needs the id the button carries and nothing outside the panel ever asks for one.
  'copyPhrase',
  // And the way into the phrases tab, which the section points at the same way.
  'editPhrases',
  // Where the data is kept. It runs the same question the first install on a side asks, so there is
  // one flow rather than two ways of answering it differently (issue #115).
  'changeDataDirectory',
  // And moving what the old folder already holds, which is a different job with the opposite
  // refusal: a move wants an EMPTY destination where the change above wants a full one.
  'moveDataDirectory',
  'useOneFolder',
  // And deleting what a VERIFIED move left behind, offered on the Settings page's MCP server tab after a reload (E4.5).
  'deleteOldDataFolder',
  // The Backup block's buttons (E4.S3): the first three run a registered command, so a press from the palette and one from the page are one flow; the series buttons are the page's own.
  'backupNow',
  'chooseBackupFolder',
  'restoreBackup',
  'startBackupSeries',
  'startBackupSeriesAnyway',
  'adoptBackupSeries',
  // Setup › This side: one side's record dropped from the side registry (the "paths per side" plan E2.4). Its id is the
  // side's key; the host refuses this window's own.
  'forgetSide',
  // A Models card's Restore of a per-side CLI path a save dropped (the "paths per side" plan E4.1) — the panel button
  // E3's notice duplicates. Its id is the kept copy's key; the keeper re-reads the row at the click.
  'restoreCliPath',
  // The Bugz section. Collect runs the collector over this machine's own accepted findings;
  // Review opens what it collected; and the server address is asked for in a dialog rather than
  // typed into the section, because a free-text control here would be rebuilt under the caret on
  // every keystroke by the repaint the Collect button needs.
  // Ending a consultation by hand: the AI that asked may never come back to say, and until
  // this existed a consultation simply lapsed with nothing recorded about whether it helped.
  'closeConsultation',
  'collectBugs',
  'reviewBugs',
  'bugsKeys',
  'setBugsServer',
  // Sending is the last thing the Bugz section could not do: everything before it read a local
  // database and a local git history, and uploading was a CLI invocation a person made by hand.
  'sendBugs',
  'setBugsKey',
  // The Question consultant tab's buttons (S4), listed in `qconsultWrite.ts`
  // beside the decisions they reach and handled as one group by the provider.
  ...QCONSULT_COMMANDS,
] as const;

export type PanelCommand = (typeof PANEL_COMMANDS)[number];

/**
 * Panel commands that are only a request to run a command the extension registered, by id.
 *
 * <p>Named here rather than typed at the call site because the exhaustiveness check proves a
 * `case` EXISTS, not that it invokes the right thing: a typo in the id would compile, pass every
 * guard, and reproduce the original silence exactly. A test holds these ids against the manifest's
 * own contributed commands, which is the only check that can catch that.</p>
 */
export const VSCODE_COMMAND_FOR = {
  installServer: 'coai.installServer',
  editPhrases: 'coai.editPhrases',
  changeDataDirectory: 'coai.changeDataDirectory',
  moveDataDirectory: 'coai.moveDataDirectory',
  useOneFolder: 'coai.useOneFolder',
  deleteOldDataFolder: 'coai.deleteOldDataFolder',
  backupNow: 'coai.backupNow',
  chooseBackupFolder: 'coai.changeBackupDirectory',
  restoreBackup: 'coai.restoreBackup',
  showNotifications: 'coai.showNotifications',
  updateSnippet: 'coai.updateClaudeSnippet',
} as const satisfies Partial<Record<PanelCommand, string>>;

export function isPanelCommand(value: string | undefined): value is PanelCommand {
  return value !== undefined && (PANEL_COMMANDS as readonly string[]).includes(value);
}

/**
 * What the panel paints on: the markup a REPAINT would draw, with the live regions blank.
 *
 * <p>A repaint reloads the webview, which closes any dropdown that was open, so it happens only when
 * what is drawn changed. Everything that moves by itself travels through {@link liveRegions} instead.</p>
 *
 * <p><b>It used to be a list of state fields</b>, and anything left out of that list was a control
 * that could never change: the spending window sat on Week for good, the local model list was frozen,
 * the Bugz button did not move — each fixed by adding a field — and on 2026-09-28 ten more drawn fields
 * were found missing, among them the server's *cannot review* verdict and the CLI update button, which
 * therefore reached the screen only when something unrelated repainted (the "settings page" plan,
 * F1). Built from the markup, the key cannot miss a field. See `panelSurface.ts` for what it leaves out
 * on purpose.</p>
 */
export function staticKey(state: PanelState): string {
  return sidebarKey(PANEL_SECTIONS, state);
}
