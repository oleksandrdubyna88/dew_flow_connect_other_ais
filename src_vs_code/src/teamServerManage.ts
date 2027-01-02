import { isFileBroken, type ModelList, type ModelSave, listThatMoved, runningInstead } from './teamManageApi';
import { type ModelDraft, draftOf, isSettled, toggled, whatMoved, withDefault, withName } from './teamModelDraft';
import type { Catalog, CatalogVendor, CliChange, CliOperation, ServerResult } from './teamServerApi';
import type { Timers } from './unrefTimers';

/**
 * Changing a Team server from Setup › Team servers: which models a vendor offers, and the version of a CLI (issue #1292). No `vscode`.
 *
 * <p>Nothing here holds up the page. A press is noted, drawn and asked; the answer is drawn when it comes. What the person has ticked and not saved stays
 * here until it is saved, whatever the server answers meanwhile.</p>
 *
 * <p>Whether somebody MAY change a server is the server's decision, which its catalog tells. This class only carries out what the card offered.</p>
 */

/** The commands of the card's controls. Their id is a JSON list: the server, then the CLI or the vendor, then a model. */
export const TEAM_MANAGE_COMMANDS = ['updateTeamCli', 'backTeamCli', 'foldTeamModels', 'tickTeamModel', 'defaultTeamModel', 'addTeamModel', 'saveTeamModels'] as const;
export type TeamManageCommand = (typeof TEAM_MANAGE_COMMANDS)[number];

/** How often the server is asked while it changes a CLI. */
export const WATCH_MS = 3000;

export interface Note {
  readonly tone: 'ok' | 'warn' | 'bad';
  readonly text: string;
}

/** The newest version that a CLI's vendor publishes, as far as it is known. */
export interface Newest {
  readonly version: string;
  readonly reading: boolean;
}

/** One vendor's list on the card. */
export interface ListShown {
  readonly open: boolean;
  readonly saving: boolean;
  readonly draft: ModelDraft;
  /** There is something to save. */
  readonly changed: boolean;
  readonly known: readonly string[];
  readonly note?: Note | undefined;
}

/** What a card draws beside the catalog. */
export interface ManageShown {
  readonly newest: Readonly<Record<string, Newest>>;
  readonly lists: Readonly<Record<string, ListShown>>;
  /** The CLI whose change was asked for and not answered yet, or empty. */
  readonly asking: string;
  /** Why the last press on a CLI began nothing, or empty. */
  readonly refusal: string;
  readonly now: number;
}

export interface ManageDeps {
  readonly catalog: (serverId: string) => Catalog | undefined;
  /** An answer said what the server holds now: the catalog this window holds is changed the same way. */
  readonly amend: (serverId: string, change: (catalog: Catalog) => Catalog) => void;
  /** Asks the server for its catalog, with a request that begins after this call. */
  readonly refresh: (serverId: string) => Promise<void>;
  readonly save: (serverId: string, save: ModelSave) => Promise<ServerResult<ModelList>>;
  readonly change: (serverId: string, runtime: string, change: CliChange) => Promise<ServerResult<CliOperation>>;
  readonly newest: (runtime: string, platform: string | undefined) => Newest;
  readonly known: (runtime: string) => readonly string[];
  /** Somebody can see the card. */
  readonly showing: () => boolean;
  readonly repaint: () => void;
  readonly timers: Timers;
  readonly now: () => number;
}

interface Card {
  readonly open: readonly string[];
  readonly saving: readonly string[];
  readonly drafts: Readonly<Record<string, ModelDraft>>;
  readonly notes: Readonly<Record<string, Note>>;
  readonly asking: string;
  readonly refusal: string;
}

const EMPTY: Card = { open: [], saving: [], drafts: {}, notes: {}, asking: '', refusal: '' };

const STILL_RUNS: ReadonlySet<string> = new Set(['waiting', 'downloading', 'checking', 'trying', 'switching']);

export const isRunning = (operation: CliOperation | undefined): boolean => STILL_RUNS.has(operation?.step ?? '');

/** What a control was pressed for, or nothing when its id is not one this page draws. */
export function targetOf(id: string | undefined): readonly string[] {
  try {
    return namesIn(JSON.parse(id ?? ''));
  } catch {
    return [];
  }
}

const namesIn = (value: unknown): readonly string[] => (Array.isArray(value) && value.every((one) => typeof one === 'string') ? value : []);

const dropped = <T>(record: Readonly<Record<string, T>>, key: string): Readonly<Record<string, T>> => Object.fromEntries(Object.entries(record).filter(([one]) => one !== key));

const KEPT = 'Your ticks are kept.';

const sentence = (text: string): string => `${text.charAt(0).toUpperCase()}${text.slice(1)}${/[.!?]$/.test(text) ? '' : '.'}`;

/** A request that got no answer may still have been carried out. */
const isUnheard = (answer: { readonly status: number }): boolean => answer.status === 0;

export class TeamServerManage {
  private cards: Readonly<Record<string, Card>> = {};
  private watching: Readonly<Record<string, unknown>> = {};

  constructor(private readonly deps: ManageDeps) {}

  /** What the card of this server draws. Also where a change that the last catalog brought is noticed, and where a running update begins to be watched. */
  shown(serverId: string): ManageShown | undefined {
    const catalog = this.deps.catalog(serverId);
    if (catalog === undefined) {
      return undefined;
    }
    catalog.vendors.forEach((vendor) => { this.catchUp(serverId, vendor); });
    this.watch(serverId, catalog.manage?.operation);
    const card = this.card(serverId);

    return {
      newest: this.newestOf(catalog),
      lists: Object.fromEntries(catalog.vendors.map((vendor) => [vendor.id, this.listOf(card, vendor)])),
      asking: card.asking,
      refusal: card.refusal,
      now: this.deps.now(),
    };
  }

  async press(command: TeamManageCommand, id: string | undefined): Promise<void> {
    const [serverId, what, model = ''] = targetOf(id);
    if (serverId === undefined || what === undefined) {
      return;
    }
    await this.does(command)(serverId, what, model);
  }

  /** Signed out of, removed, or another account: nothing that was ticked there stays. */
  forget(serverId: string): void {
    this.cards = dropped(this.cards, serverId);
    this.unwatch(serverId);
  }

  dispose(): void {
    Object.keys(this.watching).forEach((serverId) => { this.unwatch(serverId); });
  }

  private does(command: TeamManageCommand): (serverId: string, what: string, model: string) => Promise<void> | void {
    const ticks = (change: (draft: ModelDraft, model: string) => ModelDraft) => (serverId: string, vendor: string, model: string): void => {
      this.redraft(serverId, vendor, (draft) => change(draft, model));
    };
    const table: Readonly<Record<TeamManageCommand, (serverId: string, what: string, model: string) => Promise<void> | void>> = {
      updateTeamCli: (serverId, runtime) => this.changeCli(serverId, runtime, 'update'),
      backTeamCli: (serverId, runtime) => this.changeCli(serverId, runtime, 'back'),
      foldTeamModels: (serverId, vendor) => { this.fold(serverId, vendor); },
      tickTeamModel: ticks(toggled),
      defaultTeamModel: ticks(withDefault),
      addTeamModel: ticks(withName),
      saveTeamModels: (serverId, vendor) => this.save(serverId, vendor),
    };

    return table[command];
  }

  // ---------------------------------------------------------------- the lists of models

  private fold(serverId: string, vendor: string): void {
    const { open } = this.card(serverId);
    this.put(serverId, { open: open.includes(vendor) ? open.filter((one) => one !== vendor) : [...open, vendor] });
  }

  private redraft(serverId: string, vendorId: string, change: (draft: ModelDraft) => ModelDraft): void {
    const offered = this.offered(serverId, vendorId);
    const card = this.card(serverId);
    if (offered === undefined || card.saving.includes(vendorId)) {
      return;
    }
    const draft = change(card.drafts[vendorId] ?? draftOf(offered, this.revision(serverId)));
    this.put(serverId, { drafts: { ...card.drafts, [vendorId]: draft }, notes: dropped(card.notes, vendorId) });
  }

  /**
   * The server's list may be another one than the person was looking at when the ticks were made. Said before anything can be saved over it: the next Save is
   * then made by somebody who has read it, and only from here on does it go over the new list.
   */
  private catchUp(serverId: string, vendor: CatalogVendor): void {
    const card = this.card(serverId);
    const draft = card.drafts[vendor.id];
    if (draft === undefined || card.saving.includes(vendor.id)) {
      return;
    }
    const moved = whatMoved(draft, vendor.models);
    this.put(serverId, { drafts: { ...card.drafts, [vendor.id]: { ...draft, seen: vendor.models, revision: this.revision(serverId) } } });
    if (moved.length > 0) {
      this.note(serverId, vendor.id, { tone: 'warn', text: `${moved} ${KEPT} Look at the list and save again.` });
    }
  }

  private async save(serverId: string, vendorId: string): Promise<void> {
    const save = this.saveOf(serverId, vendorId);
    if (save === undefined) {
      return;
    }
    const card = this.card(serverId);
    this.put(serverId, { saving: [...card.saving, vendorId], notes: dropped(card.notes, vendorId) });
    this.deps.repaint();
    const answer = await this.deps.save(serverId, save);
    this.settle(serverId, vendorId, answer);
    // Only a whole catalog says what every list is now, so the next Save of any of them goes over what was really seen. Until it is here, this list is at work.
    await this.deps.refresh(serverId);
    this.put(serverId, { saving: this.card(serverId).saving.filter((one) => one !== vendorId) });
    this.deps.repaint();
  }

  /** What Save sends: the ticks over the list they were made on. Nothing when there is nothing to save, or while a save is on its way. */
  private saveOf(serverId: string, vendor: string): ModelSave | undefined {
    const { drafts, saving } = this.card(serverId);
    const draft = saving.includes(vendor) ? undefined : drafts[vendor];

    return draft === undefined ? undefined : { vendor, models: draft.ticked, revision: draft.revision };
  }

  private settle(serverId: string, vendorId: string, answer: ServerResult<ModelList>): void {
    if (answer.ok) {
      this.saved(serverId, vendorId, answer.value);
    } else {
      this.notSaved(serverId, vendorId, answer);
    }
  }

  private saved(serverId: string, vendorId: string, { models }: ModelList): void {
    this.hold(serverId, vendorId, models);
    const card = this.card(serverId);
    const text = `List saved at ${clock(this.deps.now())}. New reviews can use it at once. The names were not tried on the accounts.`;
    this.put(serverId, { drafts: dropped(card.drafts, vendorId), notes: { ...card.notes, [vendorId]: { tone: 'ok', text } } });
  }

  private notSaved(serverId: string, vendorId: string, answer: ServerResult<ModelList> & { readonly ok: false }): void {
    const moved = listThatMoved(answer.body);
    if (moved === undefined) {
      this.note(serverId, vendorId, { tone: 'bad', text: `Not saved. ${sentence(answer.message)}${whatHolds(answer)} ${KEPT}` });

      return;
    }
    // Said of this list by `catchUp`, when it is this list that moved.
    this.note(serverId, vendorId, { tone: 'warn', text: `Not saved: another list of this server was changed after you opened it. This one is the same. ${KEPT} Save again.` });
    this.hold(serverId, vendorId, moved.models);
  }

  /** What an answer said of one vendor's list, put into the catalog this window holds. Not its revision: that one speaks of every list, and the others were not in the answer. */
  private hold(serverId: string, vendorId: string, models: readonly string[]): void {
    this.deps.amend(serverId, (catalog) => ({ ...catalog, vendors: catalog.vendors.map((one) => (one.id === vendorId ? { ...one, models } : one)) }));
  }

  private revision(serverId: string): string {
    return this.deps.catalog(serverId)?.modelsRevision ?? '';
  }

  private note(serverId: string, vendorId: string, note: Note): void {
    this.put(serverId, { notes: { ...this.card(serverId).notes, [vendorId]: note } });
  }

  private offered(serverId: string, vendorId: string): readonly string[] | undefined {
    return this.deps.catalog(serverId)?.vendors.find((one) => one.id === vendorId)?.models;
  }

  private listOf(card: Card, vendor: CatalogVendor): ListShown {
    const draft = card.drafts[vendor.id];

    return {
      open: card.open.includes(vendor.id),
      saving: card.saving.includes(vendor.id),
      draft: draft ?? draftOf(vendor.models),
      changed: draft !== undefined,
      known: this.deps.known(vendor.runtime),
      note: card.notes[vendor.id],
    };
  }

  // ---------------------------------------------------------------- the CLIs

  private async changeCli(serverId: string, runtime: string, change: CliChange): Promise<void> {
    if (this.card(serverId).asking.length > 0) {
      return;
    }
    this.put(serverId, { asking: runtime, refusal: '' });
    this.deps.repaint();
    const answer = await this.deps.change(serverId, runtime, change);
    this.holdOperation(serverId, answer.ok ? answer.value : runningInstead(answer.body));
    this.put(serverId, { asking: '', refusal: answer.ok ? '' : refusalOf(answer) });
    await this.deps.refresh(serverId);
  }

  /** The change that runs on the server now, by its own answer. */
  private holdOperation(serverId: string, operation: CliOperation | undefined): void {
    if (operation !== undefined) {
      this.deps.amend(serverId, (catalog) => (catalog.manage === undefined ? catalog : { ...catalog, manage: { ...catalog.manage, operation } }));
    }
  }

  /** Asks again while the server works and somebody is looking. An update that was begun before this page was opened, or by somebody else, is watched as well. */
  private watch(serverId: string, operation: CliOperation | undefined): void {
    if (!isRunning(operation) || this.watching[serverId] !== undefined || !this.deps.showing()) {
      return;
    }
    const timer = this.deps.timers.set(() => {
      this.watching = dropped(this.watching, serverId);
      void this.deps.refresh(serverId);
    }, WATCH_MS);
    this.watching = { ...this.watching, [serverId]: timer };
  }

  private unwatch(serverId: string): void {
    if (this.watching[serverId] !== undefined) {
      this.deps.timers.clear(this.watching[serverId]);
      this.watching = dropped(this.watching, serverId);
    }
  }

  private newestOf({ vendors, platform }: Catalog): Readonly<Record<string, Newest>> {
    const showing = this.deps.showing();

    return Object.fromEntries([...new Set(vendors.map((one) => one.runtime))].map((runtime) => [runtime, showing ? this.deps.newest(runtime, platform) : { version: '', reading: true }]));
  }

  private card(serverId: string): Card {
    return this.cards[serverId] ?? EMPTY;
  }

  private put(serverId: string, change: Partial<Card>): void {
    const card = { ...this.card(serverId), ...change };
    // Ticks that came back to what the server offers are nobody's change any more.
    const drafts = Object.fromEntries(Object.entries(card.drafts).filter(([vendor, draft]) => !isSettled(draft, this.offered(serverId, vendor) ?? [])));
    this.cards = { ...this.cards, [serverId]: { ...card, drafts } };
  }
}

/** What is true of the server's list after a save that was not confirmed. */
function whatHolds(answer: { readonly status: number; readonly body?: unknown }): string {
  if (isUnheard(answer)) {
    return ' It may have been saved all the same: the list shown here is what the server says now.';
  }

  return isFileBroken(answer.body) ? ' The server still uses its last good list.' : '';
}

const refusalOf = (answer: { readonly status: number; readonly message: string }): string =>
  `Nothing was begun. ${sentence(answer.message)}${isUnheard(answer) ? ' The server may have begun all the same: what is shown here is what it says now.' : ''}`;

/** `11:24`, and with the day when it was another one. */
export function clock(at: number, now = at): string {
  const then = new Date(at);
  const time = `${String(then.getHours()).padStart(2, '0')}:${String(then.getMinutes()).padStart(2, '0')}`;

  return then.toDateString() === new Date(now).toDateString() ? time : `${time} on ${then.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' })}`;
}
