import { hostExecutableSide } from './hostSide';
import { executableHere } from './pathFamily';
import { Vendor } from './vendors';
import { Runtime } from './models';
import { DEFAULT_CHAT_PROMPT, DEFAULT_CHAT_PROMPT_NAME } from './chatDefaultPrompt';
import { NAME_LIMIT, freshId, nameFor, record, text, withId } from './savedRows';

/** The preset a button named — the shared row lookup, kept under this name for its callers. */
export { rowById as presetById } from './savedRows';
/**
 * The two lists a person builds: named prompts, and named models.
 *
 * <p>Pure, over whatever `settings.json` actually holds — no `vscode` handle, so every rule below is
 * a unit test rather than a claim. That matters more here than in most settings modules for a reason
 * this feature is the first to meet: a preset is something a person COMPOSES, not something they
 * pick from a catalog this product shipped. `prompts.ts` is a list we wrote and they override;
 * this is a list they wrote, and it is the only place in the extension where losing a value means
 * losing their words.</p>
 *
 * <p><b>So a bad row is dropped and the rest survives.</b> Refusing the whole list because one entry
 * was mistyped would take away every prompt somebody had saved for the sake of the one they got
 * wrong — and `settings.json` is a file people edit by hand, so a mistyped entry is not an exotic
 * case. Nothing here throws.</p>
 *
 * <p><b>These are person-level settings and do not cross to the server</b>, the same two decisions
 * `chatSettings.ts` records for the four it owns: they are absent from `envBlock` and from the
 * settings mirrored into `coai-mcp`, and they are not in `OVERLAID_SETTINGS`. A prompt library is
 * exactly the kind of thing that would otherwise start travelling.</p>
 */


export interface PromptPreset {
  readonly id: string;
  readonly name: string;
  readonly text: string;
  /** The one a trigger that sends BY ITSELF uses. Exactly one list-wide; the first claim wins. */
  readonly main: boolean;
}

/**
 * A saved model — and the WHOLE of what the chat needs to run it.
 *
 * <p><b>The chat is independent of the review gate, and this type is where that became true.</b> A
 * preset used to name a reviewer ROW and borrow its runtime, its CLI path and its endpoint, so a
 * reviewer switched off took the chat with it and every picker read as a list of reviewers. Said by
 * the operator five times before it was built: *"это полностью независимый функционал этот чат…
 * чат никак не должен трогать ревьюы"*.</p>
 *
 * <p>A Team-server preset is the one that still points OUTWARD, and at the right thing: it names the
 * server entry and the vendor on it, and the address, the token and the allowlist come from the
 * *Team servers* section — which is its own configuration and has nothing to do with reviewers
 * either.</p>
 */
/**
 * Which VENDOR a recorded chat provider id belongs to.
 *
 * <p>A chat records the id of the model PRESET in force, because a preset is what a conversation is
 * switched between — and a preset id is a generated string (`preset-mtwxbymp-4`) that means nothing
 * to a person reading a spending page beside a list of vendors. The preset knows its runtime, which
 * IS the vendor; this is the lookup, built once so a ledger of a hundred thousand records does not
 * search a list per line.</p>
 *
 * <p>An id no preset claims is returned UNCHANGED. A preset can be deleted, and the honest answer
 * for a row recorded under one that is gone is the id that was written down.</p>
 */
export function vendorOfPreset(presets: readonly ModelPreset[]): (provider: string) => string {
  const byId = new Map<string, string>(presets.map((one) => [one.id, one.runtime]));

  return (provider) => byId.get(provider) ?? provider;
}

export interface ModelPreset {
  readonly id: string;
  readonly name: string;
  /** The vendor this preset runs on — a runtime, not somebody's reviewer. */
  readonly runtime: Runtime;
  /** Which of that vendor's models. Empty means the vendor's own default. */
  readonly model: string;
  /**
   * The one a NEW conversation opens on. Exactly one list-wide; the first claim wins.
   *
   * <p>The rule the prompt list already keeps, for the same reason: a capture has to open on some
   * model, and "whichever id was saved last" is a choice nobody made — the operator asked for the
   * prompt list's tick in front of the models as well, and for the one thing it means.</p>
   */
  readonly main: boolean;
  /** What the composer opens with when this preset is chosen. Optional, and usually absent. */
  readonly startingPrompt?: string | undefined;
  /** Where that vendor's CLI is. Empty = look it up on PATH. */
  readonly executablePath: string;
  /** An OpenAI-compatible endpoint, for a vendor riding the codex runtime. Empty = the CLI's own. */
  readonly baseUrl: string;
  /** For a `remote` preset: which entry in the *Team servers* section answers it. */
  readonly teamServerId?: string | undefined;
  /** For a `remote` preset: the vendor name THAT SERVER knows — `codex`, not the preset's own id. */
  readonly remoteVendor?: string | undefined;
  /**
   * The vault key a model read from a catalog row is filed under (the "one model catalog" plan E4.6a): a moved preset's row
   * keeps its key under the preset's old id. Absent = the id, as a preset always was.
   */
  readonly vaultKeyName?: string | undefined;
  /**
   * A catalog row's effort and system prompt (the "one model catalog" plan E4.6c, D8): a row chats as it reviews. Absent for
   * a preset, which never had either, and for a row that says neither.
   */
  readonly effort?: string | undefined;
  readonly systemPrompt?: string | undefined;
}




/**
 * The prompt presets, and the migration of the single prompt that came before them.
 *
 * @param saved what `coai.chatPromptPresets` holds
 * @param legacy what `coai.chatPrompt` holds — a single string a person has been editing since the
 *   chat shipped. It becomes their first preset, ticked as the main one, **only when they have no
 *   presets at all**: somebody who has a list has already moved, and re-adding the old string on
 *   every read would resurrect a prompt they deleted.
 *
 * <p><b>A person with neither a list nor a string of their own gets the default prompt</b>, named
 * `Explain`, ticked main. It is built here, in memory, on every read and written nowhere: nothing in their
 * settings changes, and a build that ships a new default gives it to everyone who never saved anything. The
 * host's own default for `coai.chatPrompt` is the same text, so it arrives here as `legacy` and is
 * recognised by its words, not by the person having typed it.</p>
 */
export function chatPromptPresetsFrom(saved: unknown, legacy = ''): readonly PromptPreset[] {
  const rows = Array.isArray(saved) ? saved : [];
  const taken = new Set<string>();
  const presets = rows.flatMap((row, index): PromptPreset[] => {
    const one = record(row);
    if (one === undefined) {
      return [];
    }
    const name = text(one['name']).slice(0, NAME_LIMIT);
    // The TEXT is not truncated: a name has a width to respect and a prompt has meaning to keep.
    const body = text(one['text']);

    return name.length === 0 || body.length === 0
      ? []
      : [{ id: withId(text(one['id']), index, taken, 'preset'), name, text: body, main: one['main'] === true }];
  });

  if (presets.length === 0) {
    return [firstPrompt(legacy.trim())];
  }

  return onlyOneMain(presets);
}

/**
 * The one prompt of somebody with no list: what they wrote in the old single setting, or else the default.
 *
 * <p>The default is named `Explain` on purpose — `nameFor` would cut the first words of it, which are a
 * sentence about a veteran, and a person's own words keep the name they always had.</p>
 */
function firstPrompt(carried: string): PromptPreset {
  const body = carried.length === 0 ? DEFAULT_CHAT_PROMPT : carried;

  return {
    id: 'preset-1',
    name: body === DEFAULT_CHAT_PROMPT ? DEFAULT_CHAT_PROMPT_NAME : nameFor(body),
    text: body,
    main: true,
  };
}


/** Exactly one main row, and the first claim wins — two would make the choice arbitrary. */
function onlyOneMain<T extends { readonly main: boolean }>(presets: readonly T[]): readonly T[] {
  const first = presets.findIndex((preset) => preset.main);

  return presets.map((preset, index) => ({ ...preset, main: index === first }));
}

/**
 * Which prompt a trigger that sends by itself uses.
 *
 * <p>The ticked one, or the FIRST when nothing is ticked: while there is any prompt at all there
 * must be one to send, or the keybinding path has nothing to say. Nothing at all when the list is
 * empty, which the caller handles rather than this inventing a prompt nobody wrote.</p>
 */
export function mainPrompt(presets: readonly PromptPreset[]): PromptPreset | undefined {
  return presets.find((preset) => preset.main) ?? presets[0];
}

/**
 * The model presets. A row with no VENDOR is not one: the vendor is what answers.
 *
 * <p><b>A row written before the chat had its own configuration names a REVIEWER in `provider` and
 * carries no runtime of its own.</b> It is not read, and it is not repaired: repairing it would mean
 * reading `coai.vendors`, which is the one thing this feature may not do from anywhere — the reader
 * took reviewer rows for exactly that migration and no caller ever passed any, which the code round
 * caught as dead code three times over. What such a row must NOT be is invisible: `unreadableModels`
 * counts them so the presets tab can say they are there and cannot be run. (codex, three findings.)</p>
 */
export function chatModelPresetsFrom(saved: unknown): readonly ModelPreset[] {
  const rows = Array.isArray(saved) ? saved : [];
  const taken = new Set<string>();

  return onlyOneMain(rows.flatMap((row, index): ModelPreset[] => {
    const one = record(row);
    if (one === undefined) {
      return [];
    }
    const name = text(one['name']).slice(0, NAME_LIMIT);
    // The vendor, from the preset ITSELF. Nothing here reads a reviewer row.
    const runtime = text(one['runtime']);
    if (name.length === 0 || runtime.length === 0) {
      return [];
    }
    const starting = typeof one['startingPrompt'] === 'string' ? one['startingPrompt'].trim() : '';
    const server = text(one['teamServerId']);
    const onServer = text(one['remoteVendor']);

    return [{
      id: withId(text(one['id']), index, taken, 'preset'),
      name,
      main: one['main'] === true,
      runtime: runtime as Runtime,
      model: text(one['model']),
      executablePath: text(one['executablePath']),
      baseUrl: text(one['baseUrl']),
      ...(server.length > 0 ? { teamServerId: server } : {}),
      ...(onServer.length > 0 ? { remoteVendor: onServer } : {}),
      ...(starting.length > 0 ? { startingPrompt: starting } : {}),
    }];
  }));
}

/**
 * The saved model rows this build cannot read, by the name their owner gave them.
 *
 * <p>A row with a name and no runtime: written before the chat carried its own vendor, and naming a
 * reviewer this feature is no longer allowed to look at. Refusing it silently is the one thing this
 * product does not do with a configured row — every other list here shows what it will not use and
 * says why — so the presets tab names them and asks for them to be added again.</p>
 */
export function unreadableModels(saved: unknown): readonly string[] {
  const rows = Array.isArray(saved) ? saved : [];

  return rows.flatMap((row): string[] => {
    const one = record(row);
    if (one === undefined) {
      return [];
    }
    const name = text(one['name']).slice(0, NAME_LIMIT);

    return name.length > 0 && text(one['runtime']).length === 0 ? [name] : [];
  });
}

/**
 * Which model a NEW conversation opens on, when the list says.
 *
 * <p>The TICKED one and nothing else — where `mainPrompt` falls back to the first row, this does
 * not, and the difference is deliberate. `coai.chatModel` is a value a person sets in the panel,
 * and a list nobody has ticked must not silently overrule it. "Nothing ticked" is answered further
 * out by `legacyPick`, which already turns a saved id naming nothing into the first provider.</p>
 */
export function mainModel(presets: readonly ModelPreset[]): ModelPreset | undefined {
  return presets.find((preset) => preset.main);
}

/**
 * What a re-ask would consist of, or nothing when there is nothing to re-ask.
 *
 * <p>Entry 24 of the operator's list: *"maybe I don't like gemini's answer and want to switch to
 * Fable. If I switch the model and press Enter with an empty box — take the previous context (except
 * the last answer) and feed it to the new model."*</p>
 *
 * <p><b>Except the last answer</b>, and the reason is sound: an answer somebody rejected, handed to
 * the next model, is a model being asked to agree with it. The QUESTION is kept — it is what they
 * want answered again — and everything before it stays, because that is the conversation the answer
 * was given in.</p>
 *
 * <p>On offer only when the model has CHANGED since that answer. Pressing Enter on an empty box with
 * the same model chosen is the gesture doing nothing, which is what it has always done.</p>
 */
export function reaskFrom(
  messages: readonly { readonly role: 'you' | 'model'; readonly text: string; readonly model?: { readonly id: string } | undefined }[],
  chosen: string,
): { readonly said: readonly { readonly role: 'you' | 'model'; readonly text: string }[]; readonly question: string } | undefined {
  const last = messages.length - 1;
  if (last < 1 || messages[last]?.role !== 'model' || chosen.length === 0) {
    return undefined;
  }
  const answered = messages[last]?.model?.id ?? '';
  if (answered.length === 0 || answered === chosen) {
    return undefined;
  }
  const question = messages[last - 1];
  if (question?.role !== 'you' || question.text.trim().length === 0) {
    return undefined;
  }

  return {
    said: messages.slice(0, last - 1).map((message) => ({ role: message.role, text: message.text })),
    question: question.text,
  };
}

/**
 * The question a failed turn would send again, and the transcript without it.
 *
 * <p><b>"The last question" is defined here and nowhere else, which is the point of the function.</b>
 * A plan reviewer asked what a retry would resend if the transcript moved underneath it, and the
 * honest answer is that a retry must not go hunting: it takes the TRAILING message and only when that
 * message is one of the person's own. A turn that failed leaves the transcript ending on its
 * question — `oneTurn` appends it before sending and the failing branch leaves it there — so that
 * trailing `you` IS the failed question, and if anything has been appended after it (a stopped turn's
 * line, an answer that arrived late, a carry) the tail is no longer a question nobody answered and
 * there is nothing here to retry.</p>
 *
 * <p><b>It returns the question and NOTHING else, unlike `reaskFrom` above it.</b> The first version
 * handed back a `said` transcript as well, and the caller never used it: `oneRetry` slices
 * `thread.messages` itself, because a projection to `{role, text}` would drop the marks, the model
 * and everything else a stored message carries. So the pair was two rollback implementations where
 * one is needed — and, worse, an O(N) copy of the whole conversation on EVERY state push, since the
 * only other caller is `canRetry`, which asks nothing of it but whether it is undefined. Three
 * reviewers found that independently on the code round. Reading the trailing message is now the whole
 * of the work.</p>
 *
 * <p>Beside `reaskFrom` because the two read the same transcript for almost the same thing and a
 * reader comparing them should not have to open two files. Neither of them is really about presets;
 * that this file holds them is inherited, not chosen.</p>
 */
export function retryFrom(
  messages: readonly { readonly role: 'you' | 'model'; readonly text: string }[],
): string | undefined {
  const question = messages[messages.length - 1];

  return question?.role === 'you' && question.text.trim().length > 0 ? question.text : undefined;
}



/**
 * The rows the prompt list is written from: what is saved, or — while nothing is — what the page shows.
 *
 * <p>A person who never saved sees one prompt (the one they wrote in the old single setting, or the default) that
 * exists only in memory. The first change to the list has to write THAT row down with the change, or the list would
 * hold the edit alone and lose the prompt the page showed. Pure, so the host and the test read the same rule.</p>
 */
export function promptRowsToStore(saved: readonly SavedRow[], legacy: string): readonly SavedRow[] {
  return saved.length > 0
    ? saved
    : chatPromptPresetsFrom(undefined, legacy).map((preset) => ({ id: preset.id, name: preset.name, text: preset.text, main: preset.main }));
}

/** What the list holds after *Add a prompt*: the rows to store, then the new one — not main, with an id of its own. */
export function promptRowsAfterAdd(saved: readonly SavedRow[], legacy: string): readonly SavedRow[] {
  const rows = promptRowsToStore(saved, legacy);

  return [...rows, freshPromptRow(rows as { id: string }[])];
}

/**
 * The row *Add a prompt* writes: a short, plain starting point, NOT the default prompt.
 *
 * <p>Deliberately still the one word `Explain`. The row is a draft the person is about to rewrite, and the
 * default is a long persona already on the list for anybody who never saved one — seeding every added row with
 * it would put a second copy beside the first and leave a paragraph to delete before a new prompt can be
 * typed. Nothing in the code gives a reason for the other choice: no reader, tick or fallback looks at what a
 * fresh row says.</p>
 */
export function freshPromptRow(taken: readonly { readonly id: string }[]): SavedRow {
  return { id: freshId(taken, 'preset'), name: 'New prompt', text: 'Explain', main: false };
}

/**
 * @param providerId the row this preset answers through. REQUIRED, and that is the second half of
 *   the fix: one factory with a DEFAULTED provider left the original defect available to the next
 *   caller who forgot the argument. `model` is deliberately empty — the documented "whatever the row
 *   is set to" — because seeding one would pick a model on somebody's behalf.
 */
export function freshModelRow(
  taken: readonly { readonly id: string }[],
  vendor: ChatVendorChoice,
  modelId = '',
  name = 'New model',
): SavedRow {
  return {
    id: freshId(taken, 'preset'),
    name: name.trim().length > 0 ? name.trim() : 'New model',
    // NOT main. A row added to a list that already has one would otherwise take the tick from it by
    // arriving — and adding a model is not a decision about which one a capture opens on.
    main: false,
    runtime: vendor.runtime,
    model: modelId,
    executablePath: vendor.executablePath ?? '',
    baseUrl: vendor.baseUrl ?? '',
    ...(vendor.teamServerId !== undefined ? { teamServerId: vendor.teamServerId } : {}),
    ...(vendor.remoteVendor !== undefined ? { remoteVendor: vendor.remoteVendor } : {}),
  };
}

/** What the wizard decided a preset runs on — the vendor, and how to reach it. */
export interface ChatVendorChoice {
  readonly runtime: Runtime;
  readonly executablePath?: string | undefined;
  readonly baseUrl?: string | undefined;
  readonly teamServerId?: string | undefined;
  readonly remoteVendor?: string | undefined;
}

/**
 * Whether a row is the LITTER the empty-provider seed wrote — a rule of its own, deliberately.
 *
 * <p>The obvious implementation was `chatModelPresetsFrom([row]).length === 0`: whatever the reader
 * refuses. The code round showed why that is wrong as a cleanup rule (codex, Major): it makes the
 * CURRENT reader's acceptance the authority on what may be deleted, so an older build opening a
 * newer settings file would permanently remove rows it merely does not understand yet. What may be
 * deleted is what this product wrote by mistake, and that has a signature — a `provider` written as
 * an empty string, which no surface has ever been able to produce any other way. A row that is
 * strange for any other reason, or has no provider FIELD at all, is left where it is.</p>
 */
export function deadModelRow(row: unknown): boolean {
  const one = record(row);

  return one !== undefined && one['provider'] === '';
}

/** The rows a settings list holds, before any reader has had an opinion about them. */
export type SavedRow = Record<string, unknown>;

/**
 * What the model list should hold after *Add a model* — or nothing, when it must refuse.
 *
 * <p>Here rather than in the panel host, because the plan round said the obvious thing: a test of
 * the seed passes while the command is still wired to the old one. The rule this has to respect is
 * two lines up, and both are now one file.</p>
 *
 * <p>It prunes as it writes. A row the reader discards cannot be shown, edited or removed on any
 * surface, so it is not a draft — it is what the empty-provider seed left behind, and the write that
 * adds a real row is the moment to be rid of it.</p>
 *
 * @param providerId the row the new preset answers through. EMPTY means nothing configured can chat,
 *   and the answer is `undefined`: no write at all, so the caller says why instead of leaving
 *   something invisible in the file.
 */
export function modelRowsAfterAdd(
  rows: readonly SavedRow[],
  vendor: ChatVendorChoice | undefined,
  modelId = '',
  name = 'New model',
  startingPrompt = '',
): readonly SavedRow[] | undefined {
  if (vendor === undefined) {
    return undefined;
  }
  const kept = rows.filter((row) => !deadModelRow(row));
  const fresh = freshModelRow(kept as { id: string }[], vendor, modelId, name);

  return [...kept, startingPrompt.trim().length > 0 ? { ...fresh, startingPrompt: startingPrompt.trim() } : fresh];
}

/**
 * What a preset list should hold after the `main` box on one row was ticked or unticked.
 *
 * <p>BOTH lists, one implementation: the prompts' tick and the models' tick are the same rule about
 * the same field, and two copies of it would be two chances to disagree about what unticking the
 * last one does.</p>
 *
 * <p><b>Unticking the only main one is refused</b>, which makes the box a radio in everything but
 * appearance. `onlyOneMain` marks nothing when nothing is ticked and `mainPrompt` then falls back to
 * the FIRST prompt — so a list with no tick shows none while the first one is quietly what a capture
 * sends. A control that cannot be turned off is honest; one that turns off and changes nothing is
 * not. (gemini, the plan round.)</p>
 */
export function rowsAfterMain(
  rows: readonly SavedRow[],
  id: string,
  ticked: boolean,
): readonly SavedRow[] {
  // An id naming no row rewrites NOTHING. A webview message can arrive after the prompt it names was
  // removed in another window, and mapping over the list would then set every flag to false: no tick
  // on the page while `mainPrompt` falls back to the first prompt. The list ITSELF comes back, so the
  // caller can tell a no-op from a change and skip a write that would say the same thing.
  // (codex and gemini, the code round, from two directions.)
  if (!rows.some((row) => row['id'] === id)) {
    return rows;
  }
  // What the list WOULD hold. Unticking the only main one is refused — `onlyOneMain` marks nothing
  // when nothing is ticked and `mainPrompt` then falls back to the first prompt, so the page would
  // show no tick while the first one is quietly what a capture sends.
  const wanted = (row: SavedRow): boolean => (ticked
    ? row['id'] === id
    : (row['id'] === id ? !rows.some((other) => other['id'] !== id && other['main'] === true) : row['main'] === true));

  // The list ITSELF when every flag already says that. The host writes only when the reference moved,
  // so re-ticking the row that is already main, or unticking one that was never main, stops being a
  // configuration event that says what the file said. (gemini and local, the code round.)
  return rows.every((row) => (row['main'] === true) === wanted(row))
    ? rows
    : rows.map((row) => ({ ...row, main: wanted(row) }));
}

/**
 * What a preset looks like to everything that RUNS a conversation.
 *
 * <p>The launcher, the session, the price and the Team-server client were all written against a
 * `Vendor`, and they are right to be: that type IS "how to run this thing". What was wrong was where
 * the value came from — somebody's reviewer row. It is built from the preset now, so nothing
 * downstream had to change and nothing downstream reads `coai.vendors`.</p>
 *
 * <p>`enabled` is always true: a preset a person saved is a preset they want, and there is no
 * reviewer switch above it to turn it off. The id is the PRESET's, so the ledger and the spending
 * view name the thing that was chosen.</p>
 */
export function chatRunSpec(preset: ModelPreset): Vendor {
  return {
    id: preset.id,
    runtime: preset.runtime,
    model: preset.model,
    enabled: true,
    plan: false,
    code: false,
    baseUrl: preset.baseUrl,
    // THIS side's CLI: a saved path spelled for the other OS is skipped and the runtime's name runs from PATH.
    executablePath: executableHere(preset.executablePath, hostExecutableSide()),
    pricePerMillionIn: 0,
    pricePerMillionOut: 0,
    ...carriedOf(preset),
  };
}

/** The optional fields a chat model hands its run spec — each only when it has it. */
const CARRIED: readonly ('teamServerId' | 'remoteVendor' | 'vaultKeyName' | 'effort' | 'systemPrompt')[] = [
  'teamServerId', 'remoteVendor', 'vaultKeyName', 'effort', 'systemPrompt',
];

function carriedOf(preset: ModelPreset): Partial<Vendor> {
  return Object.fromEntries(CARRIED.filter((key) => preset[key] !== undefined).map((key) => [key, preset[key]]));
}

/**
 * Which model preset is actually IN FORCE — the button that should look pressed.
 *
 * <p><b>Both halves, or neither.</b> A preset names a vendor AND one of its models, and the two
 * selects below the buttons can be moved independently: picking `codex` in the first and a different
 * model in the second leaves a conversation that matches no preset at all. Recording the preset's id
 * anyway lit a button for a model that was not answering — the operator photographed exactly that,
 * *GPT-5.6-Terra* lit while *GPT-5.6-Sol* was the one in the dropdown.</p>
 *
 * <p>A preset whose `model` is EMPTY means "this vendor's own default", so it matches whatever that
 * vendor chose for itself — there is no second half to disagree about.</p>
 */
export function presetInForce(
  presets: readonly ModelPreset[],
  providerId: string,
  modelId: string,
): string {
  const found = presets.find((one) => one.id === providerId);
  if (found === undefined) {
    return '';
  }

  return found.model.length === 0 || found.model === modelId ? found.id : '';
}
