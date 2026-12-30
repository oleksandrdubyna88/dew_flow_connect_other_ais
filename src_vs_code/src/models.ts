import { asksAnEndpoint, endpointModels, endpointNote, NO_ENDPOINT, RowEndpoint } from './endpointModels';
import { engineNote, LocalEngine } from './localEngines';
import { ASKING_CLAUDE, ProbeResult, claudeModels } from './claudeModels';
import { canonicalTeamServerUrl } from './teamServers';
import { TeamServerState } from './teamServerView';
import { Vendor } from './vendors';
/**
 * Which models a vendor can be pointed at, and where that list comes from.
 *
 * <p>Two different honesties. **Codex publishes its list**: the CLI keeps
 * `~/.codex/models_cache.json`, refreshed against the service, so the dropdown shows what this
 * machine can actually reach today. **Gemini publishes nothing** — its CLI has no models command
 * and writes no cache — so the list here is curated, and says so.</p>
 *
 * <p>Either way the field stays a COMBOBOX, never a closed dropdown: a list that cannot be
 * overridden is a list that goes stale in front of someone who knows better.</p>
 */

// Declared in its own module so `endpointModels.ts` can name it without a ring back to this file; it is
// re-exported here, where every existing importer looks for it.
export type { ModelChoice } from './modelChoice';
import type { ModelChoice } from './modelChoice';

/** The shape of a vendor's CLI — what argv to build, not who the vendor is. */
/**
 * Every reviewer runtime this build knows, as a VALUE — and the type is derived from it.
 *
 * <p>One declaration, deliberately. There used to be two: this union, and a `RUNTIMES` array in
 * `vendors.ts` that `vendorsFrom` validated against. Adding `local` to the type and not to the
 * array made every saved local reviewer come back as a CODEX one — the row kept its name, listed
 * codex's models, offered codex's buttons, and a round would have gone through the Codex CLI:
 * the one thing the local runtime exists to avoid. The comment beside that check already said the
 * two had to be kept in step, which is the argument for there being only one of them.</p>
 */
export const RUNTIMES = ['codex', 'gemini', 'claude', 'antigravity', 'local', 'remote', 'api', 'vibe', 'kimi'] as const;

export type Runtime = (typeof RUNTIMES)[number];

/**
 * The runtimes that run a CLI on THIS machine — the rows with ▶ ⤓ ⟳, a CLI version and a CLI path.
 *
 * <p>One list. There were two — the model card's CLI badge and the Setup tab's CLI table each kept
 * its own — and a runtime added to one and not the other is a CLI the card names and the table
 * forgets.</p>
 */
export const CLI_RUNTIMES: readonly Runtime[] = ['codex', 'claude', 'antigravity', 'gemini', 'vibe', 'kimi'];

/**
 * `agy models` → the ids it lists, in its order.
 *
 * <p>Two columns separated by a tab: the id, then the label a person reads. Anything else on the
 * line — the "Fetching available models..." it prints first, a blank line, a warning — is not two
 * columns and is skipped, so a CLI that greets you does not become a model called "Fetching".</p>
 */
export function parseAgyModels(text: string): ModelChoice[] {
  return text
    .split(/\r?\n/)
    .map((line) => line.split('\t'))
    .filter((columns) => columns.length >= 2 && columns[0]!.trim().length > 0 && columns[1]!.trim().length > 0)
    .map((columns) => ({ id: columns[0]!.trim(), label: columns[1]!.trim() }));
}

/** `~/.codex/models_cache.json` → the slugs it lists. A missing or broken cache is simply none. */
export function parseCodexModels(text: string): ModelChoice[] {
  try {
    const parsed = JSON.parse(text) as { models?: { slug?: unknown; display_name?: unknown }[] };
    if (!Array.isArray(parsed.models)) {
      return [];
    }
    return parsed.models
      .filter((m): m is { slug: string; display_name?: string } => typeof m.slug === 'string' && m.slug.length > 0)
      .map((m) => ({
        id: m.slug,
        label: typeof m.display_name === 'string' && m.display_name.length > 0 ? m.display_name : m.slug,
      }));
  } catch {
    return [];
  }
}

/**
 * Gemini's list is curated because there is nothing to read it from.
 *
 * <p>Kept short and generic on purpose: `-latest` aliases survive a model generation, which a
 * hard-coded version number does not. Anything absent is still typeable.</p>
 */
export const CURATED_GEMINI_MODELS: readonly ModelChoice[] = [
  { id: 'gemini-flash-latest', label: 'Gemini Flash (latest)' },
  { id: 'gemini-flash-lite-latest', label: 'Gemini Flash Lite (latest)' },
  { id: 'gemini-pro-latest', label: 'Gemini Pro (latest)' },
];

/**
 * The choices to offer for one runtime — discovered first, curated when there is no discovery,
 * and always with whatever the person already typed, so a saved value never vanishes from its
 * own dropdown.
 */
/**
 * Claude's FAMILIES. An alias resolves to the latest of its family, which is what anyone picking
 * from a list actually wants — and `claudeModels.ts` asks the CLI which one that turned out to be.
 *
 * <p><b>This is a candidate list now, not an answer.</b> It was three entries resting on a theory
 * that holds only while a family gains versions; it broke the moment a NEW family appeared. Fable
 * was missing from the picker while the CLI had been resolving it to `claude-fable-5-1` all along
 * (issue #301, measured 2026-09-16). Adding a family here is what makes it asked about.</p>
 */
export const CURATED_CLAUDE_MODELS: readonly ModelChoice[] = [
  { id: 'haiku', label: 'Haiku — fastest, cheapest' },
  { id: 'sonnet', label: 'Sonnet — the balanced one' },
  { id: 'opus', label: 'Opus — the strongest' },
  { id: 'fable', label: 'Fable — the newest family' },
];

/**
 * Mistral Vibe's aliases — curated, because Vibe lists none without spending a model turn
 * (the "vibe and kimi runtimes" plan D10).
 *
 * <p><b>The list coai-mcp checks a launch against, not a suggestion.</b> Vibe does not refuse an alias
 * it does not know: it exits 0 and answers on its routed default (the "vibe confinement" measurement
 * §11), so coai-mcp refuses any alias outside its own list (`VibeModels.Curated`) before the launch.
 * The panel offers exactly those; a typed one stays in its dropdown, and the caption says the server
 * will refuse it. Seen accepted on Vibe {@link VIBE_MODELS_SEEN_ON}.</p>
 */
export const VIBE_MODELS: readonly ModelChoice[] = [
  { id: 'mistral-medium-3.5', label: 'Mistral Medium 3.5 — Vibe’s default' },
  { id: 'glm-5-3', label: 'GLM-5.3' },
];

/** The Vibe version the curated aliases were seen accepted on — the label D10 asks the list to carry. */
export const VIBE_MODELS_SEEN_ON = '2.26.1';

/**
 * Kimi Code's model ids — curated, because Kimi's ACP session lists the plan's models only after a session is open
 * (the "vibe and kimi runtimes" plan D10).
 *
 * <p><b>The list coai-mcp checks a launch against, not a suggestion.</b> It EQUALS `KimiModels.Curated` on the server —
 * the ids of `shared/kimi-model-blocks.json`, in that order, the first being what a row that names none runs on — and a
 * test reads both. coai-mcp refuses an id outside `kimi-code/` before the launch, because a `moonshot-ai/*` id bills the
 * person's own API key, and checks the id against the session's own list inside the shim (exit 65 with the list). Seen
 * accepted on Kimi {@link KIMI_MODELS_SEEN_ON}.</p>
 */
export const KIMI_MODELS: readonly ModelChoice[] = [
  { id: 'kimi-code/k3-256k', label: 'K3-256k — answered 64 paid turns in the probe' },
  { id: 'kimi-code/k3', label: 'K3' },
  { id: 'kimi-code/kimi-for-coding', label: 'K2.8 Preview' },
  { id: 'kimi-code/kimi-for-coding-highspeed', label: 'K2.8 Preview, high speed — answers 401 unless your Kimi Code plan includes it' },
];

/** The Kimi version the curated ids were seen accepted on — the label D10 asks the list to carry. */
export const KIMI_MODELS_SEEN_ON = '2.1.1';

/** A runtime whose models are a list shipped with this build, because its CLI publishes none. */
const CURATED_FOR: Partial<Record<Runtime, readonly ModelChoice[]>> = { vibe: VIBE_MODELS, kimi: KIMI_MODELS };

export function modelsFor(
  runtime: Runtime,
  discoveredCodex: readonly ModelChoice[],
  current: string,
  localEngine?: LocalEngine,
  discoveredAgy: readonly ModelChoice[] = [],
  allowedRemote: readonly string[] = [],
  /** What the CLI answered when it was last asked which Claude families it reaches. */
  claudeProbe?: ProbeResult,
  /**
   * Which Claude binary THIS caller will actually run, when it knows.
   *
   * <p>A probe belongs to the installation that produced it. Two Claude CLIs at one version are two
   * installations and very possibly two accounts, so labelling a row from another one's answers
   * means a person picks an alias that row's CLI may not know — and an unknown alias exits 0 and
   * runs the DEFAULT. The panel compared this; the chat did not, so its picker took the panel's
   * labels for a row on a different binary. Empty means the caller does not know, and a caller that
   * does not know is not second-guessed. (CodeRabbit, PR #335.)</p>
   */
  claudeExecutable = '',
  /**
   * The endpoint this ROW talks to, when it talks to one — and whatever that endpoint answered when it
   * was last asked. The runtime alone cannot say: a `codex` row is the Codex CLI pointed at OpenAI, or
   * at somebody else's endpoint, and only the second must never be offered the Codex cache.
   */
  endpoint: RowEndpoint = NO_ENDPOINT,
): ModelChoice[] {
  // A Team server's allowlist is as authoritative as an installed-model list, and for the same
  // reason: it is what this server will actually accept THIS minute. So the dropdown is discovered,
  // never curated — and a saved model the server no longer allows is kept and MARKED, exactly as a
  // local engine's is. Dropping it would silently switch the reviewer to another model; showing it
  // plainly would let a round be sent for one the server will refuse.
  if (runtime === 'remote') {
    const offered = allowedRemote.map((id) => ({ id, label: id }));

    return current.length > 0 && !offered.some((m) => m.id === current)
      ? [{ id: current, label: `${current} — this server does not offer it any more` }, ...offered]
      : offered;
  }

  // A hosted endpoint's list is neither discovered on every repaint nor curated: the panel does not
  // spend a call per repaint, and a list shipped with this extension would be wrong for every vendor a
  // person can point the row at. What the endpoint listed when the person pressed ≡, else the one they
  // typed — never the Codex cache (S1.2). This arm used to ask `runtime ===
  // 'api'` alone, so a `codex` row on OpenRouter fell through to that cache (2026-10-01).
  if (asksAnEndpoint(runtime, endpoint.baseUrl)) {
    return endpointModels(current, endpoint);
  }

  // A local engine's list is DISCOVERED, and that is the whole difference from the others: what can
  // be picked is what is installed on this machine this minute. A list compiled when this extension
  // was built would be wrong on every machine, including the one it was built on. An engine that did
  // not answer contributes nothing rather than a plausible-looking default.
  if (runtime === 'local') {
    const found = (localEngine?.models ?? []).map((m) => ({
      id: m.id,
      label: m.detail.length > 0 ? `${m.id} — ${m.detail}` : m.id,
    }));

    // A selection the engine no longer lists is kept and MARKED, never quietly dropped and never
    // shown as though it were still installed. Dropping it would silently switch the reviewer to
    // another model; showing it plainly would let a round be sent for a model that will 404. Raised
    // by this product's own gate on the plan for this feature.
    //
    // THREE STATES, not two, and the third is the one that was wrong. "Not on this engine any more"
    // is a claim about an engine that ANSWERED — and the consultant section passed no engine at all,
    // so a saved model was being called gone by something that had never asked. An engine nobody
    // asked, and an engine that refused, each say so instead. (codex, the plan round for #301.)
    if (current.length === 0 || found.some((m) => m.id === current)) {
      return found;
    }
    const why = localEngine === undefined
      ? 'the engine has not been asked yet'
      : localEngine.reachable
        ? 'NOT on this engine any more'
        : 'this engine did not answer';

    return [{ id: current, label: `${current} — ${why}` }, ...found];
  }
  const base =
    runtime === 'codex'
      ? [...discoveredCodex]
      : runtime === 'claude'
        ? claudeModels(probeFor(claudeProbe, claudeExecutable), CURATED_CLAUDE_MODELS)
        : runtime === 'antigravity'
          ? [...(discoveredAgy.length > 0 ? discoveredAgy : ANTIGRAVITY_MODELS)]
          // A runtime with a list of its own gets it; only gemini falls to the Gemini list. Vibe fell to it
          // before it had one, which offered a Mistral row three Google models.
          : [...(CURATED_FOR[runtime] ?? CURATED_GEMINI_MODELS)];
  if (current.length > 0 && !base.some((m) => m.id === current)) {
    base.unshift({ id: current, label: `${current} (yours)` });
  }
  return base;
}

/**
 * What `agy models` of agy 1.6.5 listed on 2026-12-30, on one paid subscription.
 *
 * <p>One subscription, two vendors' families: the effort level is part of the model id rather than a
 * separate setting, which is why `-high` and `-low` are listed as distinct choices.</p>
 *
 * <p><b>A fallback, not the answer.</b> It is what the panel offers when the CLI cannot be asked,
 * and it goes stale in silence — the operator found Gemini 3.8 Flash missing from this list on
 * 2026-09-05 while `agy models` had listed it, along with 3.6 and a Pro (Low), for some time. The
 * discovered list comes first now.</p>
 */
export const ANTIGRAVITY_MODELS: readonly ModelChoice[] = [
  { id: 'gemini-4-neon-high', label: 'Gemini Neon (High)' },
  { id: 'gemini-4-neon-xhigh', label: 'Gemini Neon (XHigh)' },
  { id: 'gemini-4-neon-medium', label: 'Gemini Neon (Medium)' },
  { id: 'gemini-4-neon-low', label: 'Gemini Neon (Low)' },
  { id: 'gemini-4-carbon-medium', label: 'Gemini Carbon (Medium)' },
  { id: 'gemini-4-carbon-high', label: 'Gemini Carbon (High)' },
  { id: 'gemini-4-carbon-low', label: 'Gemini Carbon (Low)' },
  { id: 'gemini-helium-high', label: 'Gemini Helium (High)' },
  { id: 'gemini-helium-xhigh', label: 'Gemini Helium (XHigh)' },
  { id: 'gemini-helium-medium', label: 'Gemini Helium (Medium)' },
  { id: 'gemini-helium-low', label: 'Gemini Helium (Low)' },
  { id: 'gemini-4-hydrogen-high', label: 'Gemini Hydrogen (High)' },
  { id: 'gemini-4-hydrogen-xhigh', label: 'Gemini Hydrogen (XHigh)' },
  { id: 'gemini-4-hydrogen-medium', label: 'Gemini Hydrogen (Medium)' },
  { id: 'gemini-4-hydrogen-low', label: 'Gemini Hydrogen (Low)' },
  { id: 'gemini-pro-orchestrator-neon', label: 'Orchestrator (Neon)' },
  { id: 'gemini-pro-orchestrator', label: 'Orchestrator (Carbon)' },
  { id: 'claude-opus-5-5-low', label: 'Claude Opus 5.5 (Low)' },
  { id: 'claude-opus-5-5-medium', label: 'Claude Opus 5.5 (Medium)' },
  { id: 'claude-opus-5-5-high', label: 'Claude Opus 5.5 (High)' },
  { id: 'claude-sonnet-5-5-low', label: 'Claude Sonnet 5.5 (Low)' },
  { id: 'claude-sonnet-5-5-medium', label: 'Claude Sonnet 5.5 (Medium)' },
  { id: 'claude-sonnet-5-5-high', label: 'Claude Sonnet 5.5 (High)' },
];

/** Where the list came from, said in the panel so nobody mistakes curation for discovery. */
/**
 * What a Team server allows this vendor, as the caption needs it.
 *
 * <p>Declared here rather than imported from the panel so this module keeps knowing nothing about
 * how a card is drawn: this is the smallest shape the sentence needs, and the panel's own record
 * satisfies it structurally.</p>
 */
export type CatalogState =
  /** The server answered and this is its allowlist. */
  | 'here'
  /** A server entry exists and its catalog is not in the panel's state yet. */
  | 'waiting'
  /** No Team server on this side matches the row — usually one removed with its reviewers left behind. */
  | 'no-server';

export interface RemoteProvenance {
  readonly models: readonly string[];
  readonly named: string;
  readonly catalog: CatalogState;
}

/**
 * What a vendor that is not a Team-server row knows about a catalog: nothing.
 *
 * <p>A module constant rather than an object literal in a parameter default. A literal there is
 * allocated afresh on every call and is a default nobody can point at — which is why the analyser
 * flags it, and why two files had written the same three fields out by hand.</p>
 */
export const NO_REMOTE_CATALOG: RemoteProvenance = { models: [], named: '', catalog: 'no-server' };

/**
 * What the caption says when there is no allowlist to count.
 *
 * <p>Neither of these says "not asked yet". Nothing at this call site can tell a request still in
 * flight from one that failed — the fetch, its error and its retry belong to the Team servers
 * section, which already renders the server's own message and marks a stale answer. Claiming the
 * first when it may be the second is the kind of confident wrong sentence this file has had to
 * remove twice; pointing at the one place that knows costs a clause.</p>
 *
 * <p>And the two are kept apart, because they have different cures. A row whose server entry is
 * GONE — removed while its reviewers were left behind — must not be sent to a section that no
 * longer lists it. Accepted findings, this story's plan and code rounds.</p>
 */
const CATALOG_NOT_HERE: Readonly<Record<Exclude<CatalogState, 'here'>, string>> = {
  waiting: "this Team server's catalog has not arrived — the Team servers tab of Settings says why.",
  'no-server': 'no Team server on this side matches this reviewer — add it under Team servers, or remove the row.',
};

/**
 * The count, in a sentence rather than a template with a number bolted to it.
 *
 * <p>It does NOT substitute a friendly word for an empty `named`. That guard was written here first
 * and removed: it made the caption read plausibly while the LOOKUP behind it searched the catalog
 * for a vendor called nothing, and it silently disarmed the test for exactly that defect — the test
 * passed with the bug in place, which is the one failure mode a test cannot have. The caller
 * guarantees a name (`vendorsFrom` refuses a row with an empty id), so a blank one here should look
 * as wrong as it is.</p>
 */
function allowedNote(remote: RemoteProvenance): string {
  // Zero is a real state, not an error: a server can offer a vendor and allow it no models at all,
  // and "0 models this Team server allows" is a sentence nobody writes.
  if (remote.models.length === 0) {
    return `this Team server allows '${remote.named}' no models at all.`;
  }

  return remote.models.length === 1
    ? `the one model this Team server allows for '${remote.named}'.`
    : `the ${remote.models.length} models this Team server allows for '${remote.named}'.`;
}

/**
 * The probe a caller may draw on — which is only ever one taken from the binary it will run.
 *
 * <p>Both halves of "does not know" are permissive on purpose: a record written before the field
 * existed names no binary, and a caller holding no executable has made no claim about one.
 * Withholding on either would throw away good answers to guard a case neither side is in.</p>
 */
export function probeFor(probe: ProbeResult | undefined, executable: string): ProbeResult | undefined {
  if (probe === undefined || executable.length === 0 || (probe.executable ?? '').length === 0) {
    return probe;
  }

  return probe.executable === executable ? probe : undefined;
}

/**
 * What a caption may draw on beside the runtime and the Codex cache — each one optional, and passed by NAME.
 *
 * <p>They were five trailing positional parameters, and the row's endpoint made a sixth (SonarCloud S107, on
 * the pull request that added it): a caller had to pad with `undefined`s to reach the one it held, and two
 * neighbouring parameters of one type could be swapped without a compile error.</p>
 */
export interface ProvenanceFacts {
  readonly localEngine?: LocalEngine | undefined;
  readonly discoveredAgy?: readonly ModelChoice[] | undefined;
  readonly remote?: RemoteProvenance | undefined;
  readonly claudeProbe?: ProbeResult | undefined;
  readonly askingClaude?: boolean | undefined;
  /** The row's endpoint and any answer kept for it — what `modelsFor` was handed, so the caption describes that list. */
  readonly endpoint?: RowEndpoint | undefined;
}

/**
 * The caption of a list shipped with this build — said plainly, so nobody mistakes curation for discovery.
 *
 * <p>Vibe's says more than gemini's, because a typed alias means something different there: the Gemini
 * CLI runs any model it is given, while coai-mcp refuses a Vibe alias it has not seen Vibe accept (D10).
 * A caption promising "any other can be typed in" would send a person to a round that refuses it.</p>
 */
const CURATED_NOTE: Partial<Record<Runtime, string>> = {
  gemini: 'a curated list — the Gemini CLI publishes none. Any other model can be typed in.',
  vibe: `a curated list — the aliases coai-mcp has seen Vibe ${VIBE_MODELS_SEEN_ON} accept; Vibe lists none without `
    + 'a model turn. coai-mcp refuses any other alias before the launch, because Vibe would answer it on its default.',
  kimi: `a curated list — the ids coai-mcp has seen Kimi ${KIMI_MODELS_SEEN_ON} accept; the Kimi Code plan lists its models only `
    + 'inside an open session. coai-mcp refuses any id outside kimi-code/ before the launch, because a moonshot-ai/ id would '
    + 'bill your own API key, and checks the id against the session’s own list inside the launch.',
};

export function modelsProvenance(
  runtime: Runtime,
  discoveredCodex: readonly ModelChoice[],
  facts: ProvenanceFacts = {},
): string {
  const { localEngine, discoveredAgy = [], remote = NO_REMOTE_CATALOG, claudeProbe, askingClaude = false } = facts;
  const endpoint = facts.endpoint ?? NO_ENDPOINT;
  // A Team-server row runs no CLI on this machine and has no cache here: its list came over HTTP
  // from a server's catalog. Without this arm the function fell through to the codex sentence, so a
  // Team-server reviewer was captioned "8 models the Codex CLI has cached for this machine" — a
  // claim about software that has nothing to do with it, under a dropdown filled from an HTTP
  // response. Reported from a screenshot, 2026-09-07.
  //
  // A state rather than a length test, because the not-yet-answered case deliberately returns the
  // row's own model rather than an empty list, so a count of one cannot tell the two apart.
  if (runtime === 'remote') {
    return remote.catalog === 'here' ? allowedNote(remote) : CATALOG_NOT_HERE[remote.catalog];
  }

  if (runtime === 'local') {
    // The engine's own note carries the reason when nothing answered, which is the case this line
    // exists for: an empty dropdown with no explanation reads as "you have no models".
    return localEngine === undefined ? 'no engine probed yet.' : engineNote(localEngine);
  }
  if (asksAnEndpoint(runtime, endpoint.baseUrl)) {
    // An `api` row AND a `codex` row on somebody else's endpoint: the caption is about that endpoint —
    // never the Codex CLI's cache, which is what an OpenRouter row was captioned with until 2026-10-01.
    // It used to send the person to a terminal for `coai-mcp --probe-api`; the ≡ on the card asks it.
    return endpointNote(endpoint);
  }
  const curated = CURATED_NOTE[runtime];
  if (curated !== undefined) {
    return curated;
  }
  if (runtime === 'claude') {
    // The sentence this used to carry was a CLAIM — that the CLI resolves each alias to the latest
    // of its family — made by a build that had never asked it. It was also wrong here: `fable` was
    // reachable and absent from the list, and an alias this CLI does not know exits 0 and answers
    // from the DEFAULT model, so the claim cannot fail loudly either. Now the caption says which of
    // the three states it is in, and only the third states anything as fact.
    if (askingClaude) {
      return ASKING_CLAUDE;
    }
    if (claudeProbe === undefined) {
      return 'a curated list — the Claude CLI has not been asked yet. Any exact id can be typed in.';
    }
    const answered = claudeProbe.models.filter((m) => m.verified).length;
    const asked = claudeProbe.checkedUtc.slice(0, 10);
    // ASKED AND CONFIRMED NOTHING is its own sentence. It used to fall into "not asked yet", which
    // hid the one thing a person can act on: the request WAS made, on that date, and no family
    // answered as itself — which is exactly what a spent allowance looks like. (CodeRabbit, #335.)
    if (answered === 0) {
      return `the Claude CLI was asked ${asked} and confirmed no family — the curated list stands. Any exact id can be typed in.`;
    }

    return `${answered} families the Claude CLI answered as themselves, asked ${asked}. Any exact id can be typed in.`;
  }
  if (runtime === 'antigravity') {
    // The truth about where the list came from, which this line used to state wrongly: it claimed
    // the CLI's own answer while offering a snapshot taken when the file was written — and the
    // snapshot was a model generation behind before anybody noticed.
    return discoveredAgy.length > 0
      ? `${discoveredAgy.length} models \`agy models\` lists for this subscription.`
      : 'a list from when this was written — `agy` did not answer, so it may be behind. Any id can be typed in.';
  }
  return discoveredCodex.length > 0
    ? `${discoveredCodex.length} models the Codex CLI has cached for this machine.`
    : 'the Codex CLI has cached no model list yet — type a model, or run codex once.';
}

// `hostPlatform` lived here for exactly one message — the WSL advice in `engineNote` — and it was
// the wrong question: `process.platform` is 'linux' both in a WSL distro and on a native Linux box,
// and only one of them has a `.wslconfig` to edit. The engine now carries whether the probe ran
// under WSL, which is the fact the message actually needed.


/**
 * MOVED HERE from `panelView.ts` (2026-09-09), unchanged.
 *
 * <p>It was always pure — it reads a row and a list of server states and returns three fields — but
 * it lived in the file that renders the panel, so anything else that needed the same answer had to
 * import the view to get it. The chat picker needs exactly this answer, and a pure module importing
 * a webview renderer to ask what a Team server allows is the coupling that makes a lane boundary
 * meaningless. It sits beside `modelsFor`, which consumes what it returns, and beside
 * `RemoteProvenance`, which was already declared here. (gemini, the plan round.)</p>
 */
/**
 * What a Team server allows, and whether the server has actually said so.
 *
 * <p>The two cannot be collapsed into a list length. When the catalog has not arrived this returns
 * the row's OWN model — never an empty list, because an empty one means "your server withdrew this
 * model" and `modelsFor` would mark it so, on every reload, for as long as a server stayed
 * unreachable. So a one-item list is ambiguous by construction, and the caption has to be told which
 * of the two it is looking at rather than counting.</p>
 *
 * <p>The shape is `RemoteProvenance`, declared beside the caption that reads it. It was declared
 * twice for one release — the same three fields, once here and once there — which is the beginning
 * of the drift this plan spent two stories closing on the other seam.</p>
 */
export function allowedModelsFor(vendor: Vendor, servers: readonly TeamServerState[]): RemoteProvenance {
  if (vendor.runtime !== 'remote') {
    return { models: [], named: vendor.id, catalog: 'no-server' };
  }

  // By ID first, because an address is CORRECTABLE and an id is not: fixing a typo in a hostname
  // would otherwise orphan every row that matched the old string. The address is the fallback, for
  // rows written before the id was recorded — and it is compared CANONICALLY, never as typed, since
  // the row stores one spelling and the server entry holds whatever the person entered.
  const url = canonicalTeamServerUrl(vendor.baseUrl);
  const server = servers.find((s) => (vendor.teamServerId !== undefined && vendor.teamServerId.length > 0)
    ? s.server.id === vendor.teamServerId
    : canonicalTeamServerUrl(s.server.url) === url);
  // Guarded by `typeof`, not by `!== undefined`: a JSON null passes the second and then has
  // `.length` read off it, and this is a field a person can hand-write. Length-checked rather than
  // `??`, because nullish coalescing keeps an EMPTY string — a row carrying `remoteVendor: ''` would
  // be looked up in the catalog under a blank name. The C# side of this seam asks the same question
  // the same way (`VendorIdentity.Recorded`), and two halves of one contract disagreeing about what
  // counts as absent is how this whole plan started. Both raised on this story's rounds.
  const named = typeof vendor.remoteVendor === 'string' && vendor.remoteVendor.length > 0
    ? vendor.remoteVendor
    : vendor.id;

  // Three states, not two. "No server entry matches this row" is not "its catalog has not arrived
  // yet" — it is what a person is left with after removing a Team server and keeping its reviewers,
  // and sending them to a section that no longer lists their server is worse than saying nothing.
  if (server === undefined) {
    return { models: [vendor.model], named, catalog: 'no-server' };
  }

  if (server.catalog === undefined) {
    // NOT an empty allowlist. An empty one means "this server no longer offers your model", and
    // `modelsFor` would then mark every remote row's saved model as withdrawn — on every reload,
    // before the first fetch has landed, and for as long as a server stays unreachable. A person
    // would read that as their configuration having been dropped. Caught on the code round.
    return { models: [vendor.model], named, catalog: 'waiting' };
  }

  const wanted = named.toLowerCase();

  return {
    // Case-insensitively, because `RemoteProbe.Read` on the other side of this seam compares with
    // `OrdinalIgnoreCase`. A server whose catalog says `DeepSeek` answers a row that recorded
    // `deepseek` perfectly well, and this comparison showed that same row an empty dropdown and a
    // caption saying the server allows it nothing. Neither side may lower-case the name it SENDS —
    // that is the server's own spelling — but both must agree about which names are the same one.
    // Found by the automated reviewer on this change's pull request.
    // `named` is lower-cased ONCE rather than inside the predicate. It was a fresh string allocation
    // per catalog entry, per remote row, per rebuild of the picker — invisible at three rows and not
    // at thirty. (gemini, the code round.)
    models: (server.catalog.vendors ?? [])
      .find((v) => v.id.toLowerCase() === wanted)?.models ?? [],
    named,
    catalog: 'here',
  };
}
