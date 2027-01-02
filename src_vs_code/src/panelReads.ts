import { homedir } from 'node:os';
import * as vscode from 'vscode';
import { type BinaryFeatures, FEATURES, type FeaturesCache, hasFeature, settledFeatures } from './binaryFeatures';
import { type ServerStatus, serverStatus } from './coaiInstall';
import { latestCliVersion, type CliStatus, registryUrlFor, unquoted, type VersionSource, versionProbeCandidates, versionSourceFor, versionSourceOn } from './cliVersions';
import { rememberCliStatus } from './cliVersionMemory';
import { type ConsultPromptFile, isNotThere } from './consultPromptFile';
import { alsoWatchDataDirectories } from './alsoWatch';
import { chosenRoot, coaiDataDir } from './dataDir';
import { hostExecutableSide, hostKind, type HostKind, hostPlatform } from './hostSide';
import { installedVersion, latestServerVersion, latestTeamServerVersion, serverOnDisk, serverPath } from './installer';
import { type LocalEngine, openAiBaseOf, probeEngine } from './localEngines';
import { discoverEngine } from './localEngineDiscovery';
import { ClientReader, clientFilesFor } from './mcpClientsRead';
import type { OldMark } from './measureMarks';
import { type ModelChoice, parseAgyModels, parseCodexModels } from './models';
import type { PanelState } from './panelView';
import { cardPrices, PRICE_BOOK } from './priceBook';
import { onPromptFileChange, type PromptFileChange } from './promptFilesChanged';
import type { QconsultHost } from './qconsultHost';
import { workspaceFolderPaths } from './revisionOpen';
import { promptIdsHere, rolesEmbedState, type RolesOnDisk, rolesOnDisk } from './rolesHost';
import { type BugCorpus, EMPTY_CORPUS } from './roundsDb';
import { readBugs, serverRun } from './roundsDbRead';
import type { CoaiSettings } from './settingsShape';
import { type Known, type SlowRead, SlowReads, type SlowReadsPorts } from './slowReads';
import { pastedSnippetStatus } from './snippetInWorkspace';
import type { Parts } from './stillReading';
import { executableOf } from './pathFamily';
import { executableFor } from './vendorTerminal';
import type { Vendor } from './vendors';
import { askVersion, capture } from './versionProbe';
import { reachable, whereThisWindowKeepsItsData } from './whereDataHost';
import { windowsSideEngine } from './wslNetwork';

/**
 * Everything the two pages of the panel draw that is slow to know: a process, the network, a file (issue #1291).
 *
 * <p>{@link PanelReads.known} never waits. It answers what has landed so far, and `parts` names the rest, so each place on the page can say "Reading…" for itself.
 * What lands later asks for one repaint (`slowReads.ts`). A render after a saved setting therefore starts nothing here, unless the setting is one that a read
 * depends on — its key.</p>
 */
export interface PanelReadsPorts extends Pick<SlowReadsPorts, 'repaint'> {
  readonly storage: vscode.Uri;
  readonly memory: vscode.Memento;
  readonly features: () => FeaturesCache | undefined;
  readonly consultPrompt: ConsultPromptFile;
  readonly qconsult: QconsultHost;
  /** A price list was fetched: the settings file carries prices too, and is written again. */
  readonly pricesRefreshed: () => void;
  readonly mark: (name: OldMark) => void;
}

/** What a render asks with. */
export interface Asked {
  /** Every catalog row. */
  readonly vendors: readonly Vendor[];
  readonly settings: CoaiSettings;
  /** The Settings page is open: the files that only it draws are read too. */
  readonly settingsOpen: boolean;
  /** A page was opened or shown again, or something outside changed: what is old is read again behind what is known. */
  readonly afresh: boolean;
}

type ForBoth = 'codexModels' | 'agyModels' | 'server' | 'serverFeatures' | 'rankByRuntime' | 'hostKind' | 'latestServerVersion' | 'latestTeamServerVersion'
  | 'cliStatus' | 'cardPrices' | 'localEngines' | 'bugz';
type ForSettings = 'storage' | 'snippetStatus' | 'consultPrompt' | 'qconsultPromptOverrides' | 'qconsultPlaces' | 'roles' | 'mcpClients';

export type KnownState = Pick<PanelState, ForBoth | ForSettings | 'bugzLoading'> & { readonly parts: Parts };

const SECOND = 1000;
const MINUTE = 60 * SECOND;
const HALF_AN_HOUR = 30 * MINUTE;
const AN_HOUR = 60 * MINUTE;

/** An empty word is a question nobody answered (offline, a CLI that is not there): it is asked again the next time a page is opened. */
const whenSaid = (ms: number) => (answer: string): number => (answer.length > 0 ? ms : 0);

/** A small local file, or a few of them. */
const FILE_MS = 10 * SECOND;
/** A process or a request. Most have a shorter limit of their own; the price lists have a longer one and may land late, which is taken. */
const ASK_MS = 20 * SECOND;

/** Which moment of the cold-start measurement the first answer of a read is. The names stay those of the render's old steps, so that two builds can be compared. */
const MARKS: Readonly<Record<string, OldMark>> = {
  agy: 'renderCliModels', published: 'renderPublished', features: 'renderFeatures', roles: 'renderNewPageReads', hostKind: 'renderHostKind', storage: 'renderStorage',
  cli: 'renderCliStatus', prices: 'renderCardPrices', snippet: 'renderSnippet', qconsultPrompts: 'renderPrompts', qconsultPlaces: 'renderPlaces',
  engine: 'renderLocalEngines', bugz: 'renderBugz',
};

const NOT_ASKED: Known<never> = { value: undefined, reading: false };

export class PanelReads {
  private readonly reads: SlowReads;
  private readonly clients = new ClientReader();
  private readonly marked = new Set<OldMark>();
  private readonly listening: { readonly dispose: () => void };
  /** How often a price list was fetched: the answer of that read, because the prices themselves are in the shared book. */
  private priceLists = 0;
  /** The look at the data folder that the reads of it wait for. */
  private folder: Promise<void> | undefined;
  /** One question to the Windows side for every local row that asks at the same moment. */
  private windowsSide: Promise<string> | undefined;

  constructor(private readonly ports: PanelReadsPorts) {
    this.reads = new SlowReads({ repaint: ports.repaint, landed: (name) => { this.markFirst(name); } });
    this.listening = onPromptFileChange((change) => { this.promptWritten(change); });
  }

  /** What is known now, and which parts are not. Starts what nobody has asked yet; waits for nothing. */
  known(asked: Asked): KnownState {
    const parts: Record<string, 'reading' | 'failed'> = {};
    const note: Note = (part, known) => {
      Object.assign(parts, unknownPart(part, known));

      return known.value ?? undefined;
    };
    const both = this.forBoth(asked, note);

    return { ...both, ...this.forSettings(asked, both.server, note), parts, bugzLoading: parts['bugz'] === 'reading' };
  }

  /** Reads these again now; ends when each has answered or run out of time. */
  refresh(...names: readonly string[]): Promise<void> {
    return this.reads.refresh(...names);
  }

  /** Something else that a page draws has landed: one repaint for all that come together. */
  repaintSoon(): void {
    this.reads.repaintSoon();
  }

  /** These will soon be old: the next time a page is shown they are read again. */
  stale(...names: readonly string[]): void {
    this.reads.stale(...names);
  }

  /** The corpus, for somebody who is about to act on it. */
  async bugz(): Promise<BugCorpus> {
    const read = this.bugzRead();

    return read === undefined ? EMPTY_CORPUS : await this.reads.value(read, true) ?? EMPTY_CORPUS;
  }

  /** The local engines, for somebody who is about to act on them: each row's answer, or nothing when it did not come. */
  async engines(vendors: readonly Vendor[]): Promise<Record<string, LocalEngine>> {
    const rows = await Promise.all(vendors.filter(isLocal).map(async (row) => [row.id, await this.reads.value(this.engineRead(row))] as const));

    return Object.fromEntries(rows.filter((one): one is readonly [string, LocalEngine] => one[1] !== undefined));
  }

  /** The newest version of a CLI that runs on a Team server. Empty when nobody can say: the server is too old to name its platform, and the file to read depends on it. */
  newestOn(platform: string | undefined, runtime: string): { readonly version: string; readonly reading: boolean } {
    const source = versionSourceOn(platform ?? '', runtime);
    const known = this.lookIf(source === undefined ? undefined : publishedRead(source), false);

    return { version: orEmpty(known.value), reading: known.reading };
  }

  /** What is known of each row's CLI. Starts what nobody has asked yet, and waits for none of it; what is published is asked only for a page that compares the two. */
  cliStatus(vendors: readonly Vendor[], afresh = false, compared = true): Record<string, CliStatus> {
    return Object.fromEntries(vendors.map((vendor) => [vendor.id, this.cliStatusOf(vendor, afresh, compared)]));
  }

  dispose(): void {
    this.listening.dispose();
    this.reads.dispose();
  }

  private forBoth({ vendors, afresh, settingsOpen }: Asked, note: Note): Pick<PanelState, ForBoth> {
    const published = orEmpty(note('published', this.lookIf(settingsOpen ? PUBLISHED : undefined, afresh)));
    const bugz = this.bugzKnown(afresh, note);
    note('prices', this.reads.look(this.pricesRead(), afresh));
    const cliStatus = this.cliStatus(vendors, afresh, settingsOpen);
    // What the chat ledger names as the version a turn ran under, remembered, so a turn never spawns one.
    rememberCliStatus(cliStatus);

    return {
      ...this.models(vendors, afresh, note),
      server: this.server(afresh, published),
      ...this.taken(afresh, note),
      hostKind: this.reads.look(HOST_KIND).value,
      latestServerVersion: published,
      latestTeamServerVersion: orEmpty(this.lookIf(settingsOpen ? PUBLISHED_TEAM : undefined, afresh).value),
      cliStatus,
      cardPrices: cardPrices(vendors, (model, baseUrl) => PRICE_BOOK.priceOf(model, baseUrl)),
      localEngines: this.enginesKnown(vendors, afresh, note),
      bugz,
    };
  }

  /** The two lists the CLIs themselves give. Read for a sidebar alone too: the chat builds its choice of models from them. */
  private models(vendors: readonly Vendor[], afresh: boolean, note: Note): Pick<PanelState, 'codexModels' | 'agyModels'> {
    const agy = vendors.find((one) => one.runtime === 'antigravity');

    return {
      codexModels: note('codex', this.reads.look(CODEX_MODELS, afresh)) ?? [],
      agyModels: agy === undefined ? [] : note('agy', this.reads.look(agyRead(agy), afresh)) ?? [],
    };
  }

  private forSettings(asked: Asked, server: ServerStatus, note: Note): Pick<PanelState, ForSettings> {
    const look = <T>(part: string, read: SlowRead<T>): NonNullable<T> | undefined => note(part, asked.settingsOpen ? this.reads.look(read, asked.afresh) : NOT_ASKED);
    const { roots } = asked.settings.qconsult;
    const roles = look('roles', this.rolesRead());

    return {
      storage: look('storage', this.storageRead()),
      // Silent until it is known: the line speaks only when there is something to do about the pasted block.
      snippetStatus: look('snippet', snippetRead(asked.settings.conventionsSource)) ?? NO_SNIPPET_YET,
      consultPrompt: look<string | null>('consultPrompt', { name: 'consultPrompt', key: '', limitMs: FILE_MS, ttlMs: 0, read: () => this.inFolder(() => this.ports.consultPrompt.readConsultPrompt().catch(() => null)) }),
      qconsultPromptOverrides: look('qconsultPrompts', { name: 'qconsultPrompts', key: '', limitMs: FILE_MS, ttlMs: 0, read: () => this.inFolder(() => this.ports.qconsult.overrides()) }),
      qconsultPlaces: look('qconsultPlaces', { name: 'qconsultPlaces', key: '', also: roots.join('\n'), limitMs: FILE_MS, ttlMs: 0, read: () => this.ports.qconsult.places(roots) }),
      roles: roles === undefined ? undefined : rolesEmbedState(roles, { serverVersion: server.version, serverReading: server.kind === 'reading' }),
      mcpClients: look('mcpClients', this.clientsRead()),
    };
  }

  /** What the binary takes, once it has said. */
  private taken(afresh: boolean, note: Note): Pick<PanelState, 'serverFeatures' | 'rankByRuntime'> {
    const features = this.features(afresh, note);

    return features === undefined
      ? { serverFeatures: undefined, rankByRuntime: false }
      : { serverFeatures: settledFeatures(features), rankByRuntime: hasFeature(features, FEATURES.bugzRuntime) };
  }

  /** The list of what the binary takes. An answer that did not settle is asked again when a page is looked at again, like every other one. */
  private features(afresh: boolean, note: Note): BinaryFeatures | undefined {
    const cache = this.ports.features();

    return cache === undefined ? undefined : note('features', this.reads.look(this.featuresRead(cache), afresh));
  }

  private featuresRead(cache: FeaturesCache): SlowRead<BinaryFeatures> {
    const path = serverPath(this.ports.storage)?.fsPath;

    return { name: 'features', key: orEmpty(path), limitMs: ASK_MS, ttlMs: 0, read: () => cache.of(path, serverRun) };
  }

  private server(afresh: boolean, published: string): ServerStatus {
    const { storage, memory } = this.ports;
    const key = orEmpty(serverPath(storage)?.fsPath);
    const { value: facts, reading } = this.reads.look({ name: 'server', key, limitMs: FILE_MS, ttlMs: 0, read: () => serverOnDisk(storage) }, afresh);

    return facts === undefined ? { kind: reading ? 'reading' : 'silent', version: '', remembered: false, updateOffered: false } : serverStatus({ ...facts, remembered: orEmpty(installedVersion(memory, storage)), published });
  }

  private bugzKnown(afresh: boolean, note: Note): BugCorpus | undefined {
    const read = this.bugzRead();

    return read === undefined ? EMPTY_CORPUS : note('bugz', this.reads.look(read, afresh));
  }

  private cliStatusOf(vendor: Vendor, afresh: boolean, compared: boolean): CliStatus {
    const installed = this.lookIf(cliRead(executableFor(vendor)), afresh);
    const latest = this.lookIf(compared ? publishedCliRead(vendor.runtime) : undefined, afresh);
    const reading = [...(installed.reading ? ['installed' as const] : []), ...(latest.reading ? ['latest' as const] : [])][0];

    return { installed: orEmpty(installed.value), latest: orEmpty(latest.value), reading };
  }

  private lookIf<T>(read: SlowRead<T> | undefined, afresh: boolean): Known<T> {
    return read === undefined ? NOT_ASKED : this.reads.look(read, afresh);
  }

  private enginesKnown(vendors: readonly Vendor[], afresh: boolean, note: Note): Record<string, LocalEngine> {
    const rows = vendors.filter(isLocal).map((row) => [row.id, note(`engine:${row.id}`, this.reads.look(this.engineRead(row), afresh))] as const);

    return Object.fromEntries(rows.filter((one): one is readonly [string, LocalEngine] => one[1] !== undefined));
  }

  /**
   * One local row's engine. An endpoint somebody typed is asked directly; else the usual ports are. A list is kept for a minute: somebody who has just
   * pulled a model expects to see it. An engine that did not answer is asked again as soon as the page is looked at again.
   */
  private engineRead(row: Vendor): SlowRead<LocalEngine> {
    const wanted = row.baseUrl.length > 0 ? openAiBaseOf(row.baseUrl) : '';

    return {
      name: `engine:${row.id}`, key: wanted, limitMs: ASK_MS, ttlMs: (engine) => (engine.reachable ? MINUTE : 0),
      read: () => (wanted.length > 0 ? probeEngine(wanted) : discoverEngine(undefined, undefined, () => this.windowsSideOnce())),
    };
  }

  /**
   * A read of files in the data folder, begun only when that folder answers. A share that is down then holds ONE of Node's four file threads, and the
   * files of this machine are still read; without this each of these reads held one of its own.
   */
  private async inFolder<T>(read: () => Promise<T>): Promise<T> {
    this.folder ??= reachable(folderOrNothing()).then(() => undefined).finally(() => { this.folder = undefined; });
    await this.folder;

    return read();
  }

  private windowsSideOnce(): Promise<string> {
    this.windowsSide ??= windowsSideEngine().finally(() => { this.windowsSide = undefined; });

    return this.windowsSide;
  }

  /** The corpus: a process that reads a database. Undefined when no server is installed, which is an answer and no question. */
  private bugzRead(): SlowRead<BugCorpus> | undefined {
    const path = serverPath(this.ports.storage)?.fsPath;

    return path === undefined ? undefined : { name: 'bugz', key: path, limitMs: ASK_MS, ttlMs: 5 * SECOND, read: () => readBugs(path) };
  }

  /** Both public lists, fetched at most once a day by the shared book, which knows itself when they are old. */
  private pricesRead(): SlowRead<number> {
    return {
      name: 'prices', key: '', limitMs: ASK_MS, ttlMs: 0,
      read: async () => {
        if (await PRICE_BOOK.refresh()) {
          this.priceLists += 1;
          this.ports.pricesRefreshed();
        }

        return this.priceLists;
      },
    };
  }

  private clientsRead(): SlowRead<NonNullable<PanelState['mcpClients']>> {
    const folder = workspaceFolderPaths()[0] ?? '';

    return { name: 'mcpClients', key: folder, limitMs: FILE_MS, ttlMs: 0, read: () => this.clients.read(clientFilesFor(homedir(), folder), folder) };
  }

  private rolesRead(): SlowRead<RolesOnDisk> {
    return { name: 'roles', key: folderOrNothing(), also: promptIdsHere(), limitMs: FILE_MS, ttlMs: 0, read: () => this.inFolder(rolesOnDisk) };
  }

  private storageRead(): SlowRead<NonNullable<PanelState['storage']>> {
    const key = JSON.stringify([folderOrNothing(), chosenRoot(), alsoWatchDataDirectories()]);

    return { name: 'storage', key, limitMs: FILE_MS, ttlMs: 0, read: () => this.inFolder(whereThisWindowKeepsItsData) };
  }

  /** This window wrote or removed a prompt file: what the page shows is changed the same way, and no read from before can bring the old text back. */
  private promptWritten({ id, text }: PromptFileChange): void {
    if (id === 'consult') {
      this.reads.amend<string | null>('consultPrompt', () => text);
    }
    this.reads.amend<Record<string, string | undefined>>('qconsultPrompts', (known) => (id in known ? { ...known, [id]: text } : known));
    this.reads.amend<RolesOnDisk>('roles', (known) => ({ ...known, texts: withText(known.texts, id, text) }));
  }

  private markFirst(name: string): void {
    const mark = MARKS[name.split(':')[0] ?? ''];
    if (mark !== undefined && !this.marked.has(mark)) {
      this.marked.add(mark);
      this.ports.mark(mark);
    }
  }
}

const orEmpty = (value: string | undefined): string => value ?? '';

/** Notes the part when nobody knows it. `null` is an answer too: the file is there and cannot be read. */
type Note = <T>(part: string, known: Known<T>) => NonNullable<T> | undefined;

const isAnswered = (known: Known<unknown>): boolean => known === NOT_ASKED || (known.value !== undefined && known.value !== null);

const unknownPart = (part: string, known: Known<unknown>): Parts => (isAnswered(known) ? {} : { [part]: known.reading ? 'reading' : 'failed' });

const isLocal = (row: Vendor): boolean => row.runtime === 'local';

const NO_SNIPPET_YET: PanelState['snippetStatus'] = { kind: 'absent', current: 0 };

/** The prompt bodies with one of them written, or without it when it was removed: no file means the shipped words. */
function withText(texts: Readonly<Record<string, string>>, id: string, text: string): Record<string, string> {
  const { [id]: _gone, ...others } = texts;

  return text.length === 0 ? others : { ...others, [id]: text };
}

const HOST_KIND: SlowRead<HostKind> = { name: 'hostKind', key: '', limitMs: FILE_MS, ttlMs: AN_HOUR, read: () => hostKind() };

/** The newest releases, asked of GitHub at most every half hour: the anonymous allowance is small. Check again asks at once. */
const PUBLISHED: SlowRead<string> = { name: 'published', key: '', limitMs: ASK_MS, ttlMs: whenSaid(HALF_AN_HOUR), read: async () => await latestServerVersion() ?? '' };
const PUBLISHED_TEAM: SlowRead<string> = { name: 'publishedTeam', key: '', limitMs: ASK_MS, ttlMs: whenSaid(HALF_AN_HOUR), read: async () => await latestTeamServerVersion() ?? '' };

/** Codex's own cache file. No file is an empty list: codex has never run here, or keeps its cache elsewhere. One that is there and cannot be read is a failed read. */
const CODEX_MODELS: SlowRead<ModelChoice[]> = { name: 'codex', key: '', limitMs: FILE_MS, ttlMs: 0, read: readCodexModels };

const codexHome = (): string => process.env['CODEX_HOME'] ?? `${process.env['USERPROFILE'] ?? process.env['HOME']}/.codex`;

async function readCodexModels(): Promise<ModelChoice[]> {
  try {
    return parseCodexModels(new TextDecoder().decode(await vscode.workspace.fs.readFile(vscode.Uri.file(`${codexHome()}/models_cache.json`))));
  } catch (error) {
    if (isNotThere(error)) {
      return [];
    }
    throw error;
  }
}

/**
 * The models this subscription has, from the CLI that knows. Asked at most once an hour, and again at the next look when it did not answer: a list written
 * into this extension went a model generation stale in silence.
 */
function agyRead(row: Vendor): SlowRead<ModelChoice[]> {
  const agy = unquoted(executableOf(row, hostExecutableSide()) || 'agy');

  return {
    name: 'agy', key: agy, limitMs: ASK_MS, ttlMs: (models) => (models.length > 0 ? AN_HOUR : 0),
    read: async () => {
      const { code, output } = await capture(agy, ['models'], false, ASK_MS - SECOND);
      if (code !== 0) {
        throw new Error(`agy models ended with ${code}`);
      }

      return parseAgyModels(output);
    },
  };
}

/** What a CLI's vendor publishes; nothing for a runtime with no official source. */
function publishedCliRead(runtime: Vendor['runtime']): SlowRead<string> | undefined {
  const source = versionSourceFor(runtime, hostPlatform(), process.arch === 'arm64' ? 'arm64' : 'x64');

  return source === undefined ? undefined : publishedRead(source);
}

/** Named by what is read, so a CLI here and the same CLI of a Team server are one request. */
const publishedRead = (source: VersionSource): SlowRead<string> => ({ name: `latest:${registryUrlFor(source)}`, key: '', limitMs: ASK_MS, ttlMs: whenSaid(HALF_AN_HOUR), read: () => latestCliVersion(source) });

/**
 * What a CLI on this machine says its version is. Named by the CLI and not by the row, so ten rows on one CLI are one process. On Windows the answer is usually
 * `codex.cmd`, so the candidates are tried in order and the first that ANSWERS wins; a name that does not exist fails at once.
 */
function cliRead(executable: string): SlowRead<string> | undefined {
  return executable.length === 0 ? undefined : {
    name: `cli:${executable}`, key: '', limitMs: ASK_MS, ttlMs: whenSaid(HALF_AN_HOUR),
    read: async () => {
      for (const candidate of versionProbeCandidates(executable, hostPlatform())) {
        const version = await askVersion(candidate);
        if (version.length > 0) {
          return version;
        }
      }

      return '';
    },
  };
}

/** `coaiDataDir` throws on a side name that cannot be used, and the read then says why on the page. */
function folderOrNothing(): string {
  try {
    return coaiDataDir();
  } catch {
    return '';
  }
}

function snippetRead(source: string): SlowRead<PanelState['snippetStatus']> {
  return { name: 'snippet', key: JSON.stringify([source, workspaceFolderPaths()[0]]), limitMs: FILE_MS, ttlMs: 0, read: () => pastedSnippetStatus(source) };
}
