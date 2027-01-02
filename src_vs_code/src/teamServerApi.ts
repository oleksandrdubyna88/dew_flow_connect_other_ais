import { canonicalTeamServerUrl, isSafeAdvertisedScope, teamServerEndpoint } from './teamServers';

/**
 * Every request this extension makes to a Team server.
 *
 * <p>Pure in the sense that matters: it imports no `vscode` and touches no disk, so every branch is
 * testable with a stubbed `fetch`. The `vscode`-facing half — minting a Microsoft token, writing the
 * token file, telling the panel — is `teamServerAuth.ts`.</p>
 *
 * <p><b>Every call is bounded and none of them can hang the panel.</b> The panel renders from cache
 * and a fetch repaints when it lands; a server that never answers becomes a sentence, never a
 * spinner that outlives the person's patience. Raised on the plan round.</p>
 */

/** Why a URL was refused before anything was sent. */
export const INSECURE = 'a Team server must be https, or http on this machine — a token sent in the '
  + 'clear over a network is a token anybody on it can take';

/** How long any single request may take before it is abandoned. */
export const REQUEST_TIMEOUT_MS = 10_000;

/** The header the server judges BEFORE the token, answering 426 when this client is too old. */
export const CONTRACT_HEADER = 'X-Coai-Contract';

/** What this client speaks. Must match `RemoteAsk.ContractVersion` in C# — both halves pin 2 in a test (contract 2: a review may carry effort and a system prompt, the "one model catalog" plan E2.5).*/
export const CONTRACT_VERSION = 2;

/**
 * The oldest server contract this panel can work with.
 *
 * <p>The mirror of the server's `Coai:MinimumClientContract`, and it carries the same rule: **raise
 * it only when an older server would be MISREAD**, never merely because a newer one exists. The
 * value of the mechanism is that it stays quiet until it matters, and a warning that appears because
 * somebody bumped a number is one people learn to scroll past before the day it is true.</p>
 *
 * <p>One, because nothing has moved yet. The server's own comment argues for building the mechanism
 * before the first breaking change — "the day a response shape moves, the old clients are already in
 * the field with no way to say what they speak" — and this half is subject to exactly that: the day
 * it matters, the panels that cannot read the header are already installed.</p>
 */
export const SERVER_CONTRACT_REQUIRED = 1;

/**
 * What the server said it speaks, from a response it already sent.
 *
 * <p>Three answers, and the difference between the last two is the whole point. A number is what it
 * speaks. `0` is a server that ANSWERED and named nothing — genuinely old, since every release since
 * the mechanism landed sets the header. `undefined` is "not known": no response arrived at all, or
 * what arrived was not a number, and neither of those is evidence about the server's age. Recording
 * a dropped connection as `0` would flash a skew warning on every network blip.</p>
 */
function contractOf(response: Response): number | undefined {
  const said = response.headers.get(CONTRACT_HEADER);
  if (said === null) {
    return 0;
  }

  // Canonical decimal digits or nothing. `Number()` alone would have accepted the whole zoo a proxy
  // can put on a wire — `Number('')` and `Number(' ')` are BOTH 0, which is the one wrong answer
  // available here: an empty header would have been read as "this server is ancient" and warned
  // about a healthy one. `0x10` is 16 and `1e2` is 100 for good measure. Anything that is not plain
  // digits is something other than this server answering, and a guess dressed as a fact is worse
  // than saying nothing. Raised by four reviewers on the code round.
  if (!/^\d+$/.test(said.trim())) {
    return undefined;
  }

  const parsed = Number.parseInt(said.trim(), 10);

  return Number.isSafeInteger(parsed) ? parsed : undefined;
}

/**
 * What a server said, or why it could not be asked.
 *
 * <p>`status` is on BOTH arms. A success used to discard it, which meant no caller could tell
 * `201 Created` from any other 2xx — and the server's own test asserts exactly `201` for a minted
 * session, so the two halves of the contract could disagree about the code while agreeing about
 * the body. CodeRabbit asked for it on the contract suite's pull request; nothing pays for it but
 * one field.</p>
 */
export type ServerResult<T> =
  | { readonly ok: true; readonly status: number; readonly contract: number | undefined; readonly value: T }
  | {
    readonly ok: false;
    readonly status: number;
    readonly contract: number | undefined;
    readonly message: string;
    /** What the refusal carried beside its sentence, when it was JSON: a `409` of `teamManageApi.ts` says what the server holds now. */
    readonly body?: unknown;
  };

export interface ClientConfig {
  readonly microsoftScope: string;
  readonly providers: readonly string[];
}

export interface SlotSummary {
  readonly total: number;
  readonly ready: number;
  readonly coolingDown: number;
  readonly needsSignIn: number;
  /**
   * When the first parked account comes back, in UTC — empty when none is parked (story 5.3b of
   * the "every round is counted" plan). Absent from a server older than the field; an instant, never an account name.
   */
  readonly resetsUtc?: string;
  /**
   * The latest reading of the vendor's own gauge among this vendor's accounts (story 6.1a of
   * the "every round is counted" plan) — absent from a server older than the field AND from one that never captured
   * a reading: the same absence, which story 6.2 renders as unavailable, never 0 %. Numbers, the vendor's own words and
   * instants only; never an account name.
   */
  readonly gauge?: GaugeReading;
}

/** One reported window of one limit, identified by the limit's id and the window's duration (6.1a). */
export interface GaugeWindow {
  readonly limitId: string;
  readonly kind: string;
  readonly usedPercent: number;
  /** Null when the vendor did not say — never 0. */
  readonly windowDurationMins: number | null;
  /** UTC instant, or empty when the vendor did not say. */
  readonly resetsAtUtc: string;
}

/** One reading of the vendor's own gauge, as the Team server keeps it on the slot (6.1a). */
export interface GaugeReading {
  readonly observedUtc: string;
  readonly planType: string;
  readonly rateLimitReachedType: string;
  readonly ordinaryUsageAllowed: boolean | null;
  readonly resetCreditsAvailable: number | null;
  readonly windows: readonly GaugeWindow[];
  /** True once a later capture failed: the numbers are the last the vendor said. */
  readonly stale: boolean;
}

export interface CatalogVendor {
  readonly id: string;
  readonly runtime: string;
  readonly models: readonly string[];
  readonly slots: SlotSummary;
  /** What the server found out about the CLI of this vendor. */
  readonly health?: CliHealth;
}

/** The CLI a vendor runs on, as the server last asked it. */
export interface CliHealth {
  readonly cliFound: boolean;
  /** What the CLI printed for its version — not a bare number. */
  readonly version: string;
  /** Why it was not found or did not say. */
  readonly note: string;
}

export interface Catalog {
  readonly serverVersion: string;
  readonly isAdmin: boolean;
  readonly vendors: readonly CatalogVendor[];
  readonly error: string;

  /**
   * The review roles this server will run — the five it ships with plus whatever its
   * `Coai:ExtraRoles` names.
   *
   * <p>OPTIONAL, and that is the whole compatibility story: a server older than this field sends no
   * such property, which means <b>the five this product ships</b> — never "none", which would
   * silently empty every round, and never "any", which would send roles to a server certain to
   * refuse them. An empty list means the same as absent, because a server that HAS the field always
   * accepts at least five, so `[]` can only be a bug. This is the rule `remoteVendor` was lost twice
   * for want of.</p>
   */
  readonly roles?: readonly string[];

  /** Whether it said it will run any well-formed role id at all, however it was named. */
  readonly allowAnyRole?: boolean;

  /** Which state of the model lists this is. A save carries it, so that a list changed in between is not overwritten. Absent: an older server. */
  readonly modelsRevision?: string;

  /** What the server runs on, in .NET's words (`linux-x64`). Absent: an older server. */
  readonly platform?: string;

  /** What this caller may change on the server (issue #1292). Absent is a server that cannot be changed from outside its machine at all. */
  readonly manage?: Manage;
}

/** What may be changed, and the server's own reason where it may not. The reasons are empty for somebody who is no admin. */
export interface Manage {
  readonly models: boolean;
  readonly modelsNote: string;
  readonly clis: boolean;
  readonly clisNote: string;
  /** The version that going back leads to, by runtime. */
  readonly previous?: Readonly<Record<string, string>>;
  /** The CLI change that runs, or the last one. */
  readonly operation?: CliOperation;
}

export type CliChange = 'update' | 'back';

export interface CliOperation {
  readonly id: string;
  readonly runtime: string;
  readonly kind: CliChange;
  readonly by: string;
  readonly startedUtc: string;
  /** `waiting`, `downloading`, `checking`, `trying`, `switching`, then `done` or `failed`. */
  readonly step: string;
  readonly from: string;
  readonly to: string;
  readonly reason: string;
  readonly endedUtc?: string | null;
}

export interface Session {
  readonly token: string;
  readonly expiresUtc: string;
  readonly email: string;
}

export interface VendorUsage {
  readonly vendor: string;
  readonly tokensIn: number;
  readonly tokensOut: number;
  readonly runs: number;
  readonly failed: number;
  readonly seconds: number;
  readonly costUsd?: number;
  /** The vendor-reported cost is a floor: some runs carried none. */
  readonly costIsFloor?: boolean;
  readonly unpricedRuns?: number;
  /**
   * What ran, per model — a newer server only (E2 story 2.2). Absent is an OLDER
   * server, never "no models": a new server answers it, empty, too.
   */
  readonly models?: readonly ModelUsage[];
  /**
   * The server's own round counts — a newer server only. Absent is an
   * OLDER server, never a count of none: read them through {@link serverRounds}, which says "unavailable" for that.
   */
  readonly rounds?: number;
  readonly runsWithoutRound?: number;
  readonly retries?: number;
  readonly repairs?: number;
  readonly followUps?: number;
  readonly cancelled?: number;
  readonly noBudget?: number;
  readonly launchesByKind?: Readonly<Record<string, number>>;
}

/** One window of a several-window answer, as a newer server sends it (story 5.1). */
export interface UsageWindowAnswer {
  readonly window: string;
  readonly fromUtc: string;
  readonly toUtc: string;
  readonly vendors: readonly VendorUsage[];
  readonly people: readonly PersonUsage[];
}

/** One model's share of a vendor row, from a server new enough to say (E2). */
export interface ModelUsage {
  readonly model: string;
  readonly runs: number;
  readonly failed: number;
  readonly tokensIn: number;
  readonly tokensOut: number;
  readonly costUsd?: number;
  readonly costIsFloor?: boolean;
  readonly unpricedRuns?: number;
}

/** One person's spending, in a company answer — grouped by the SERVER, case-insensitively (D2). */
export interface PersonUsage {
  readonly email: string;
  readonly vendors: readonly VendorUsage[];
}

/** Launches per vendor on one UTC calendar day, from a newer server's company answer (E2, D7). */
export interface DailyBucket {
  /** `yyyy-MM-dd` as the server wrote it — printed as-is, never through `new Date()`, which would shift it. */
  readonly day: string;
  readonly vendors: readonly { readonly vendor: string; readonly runs: number }[];
}

/** The last 30 UTC days, dense — a newer server only. Its ABSENCE is how an older server is recognised (D8). */
export interface DailyUsage {
  readonly fromUtc: string;
  readonly toUtc: string;
  readonly days: readonly DailyBucket[];
}

/** One row of a newer server's admin-only `GET /api/people` (E2, D5): three fields and never more. */
export interface PersonListing {
  readonly email: string;
  readonly displayName: string;
  readonly lastUsedUtc: string;
}

/**
 * What one KIND of work cost — the gate, or asking.
 *
 * <p>Absent from a server older than the field, which is why `Usage.kinds` is optional: a panel that
 * demanded it would show nothing at all against every server that has not been redeployed.</p>
 */
export interface KindUsage {
  readonly kind: string;
  readonly runs: number;
  readonly failed: number;
  readonly tokensIn: number;
  readonly tokensOut: number;
  readonly seconds: number;
  readonly costUsd?: number;
}

export interface Usage {
  readonly window: string;
  readonly vendors: readonly VendorUsage[];
  /** Optional: a server that predates the field sends none, and the panel then says nothing. */
  readonly kinds?: readonly KindUsage[];
  /** The trailing UTC range the server counted over. */
  readonly fromUtc?: string;
  readonly toUtc?: string;
  /** `company` answers only: each person's spending, sorted by email. */
  readonly people?: readonly PersonUsage[];
  /** `company` answers only, and only to an admin: ledger lines the server could not read. */
  readonly unreadableLines?: number;
  /** `company` answers from a newer server only (E2): launches per day for the last 30 UTC days. */
  readonly daily?: DailyUsage;
  /**
   * The round windows a company request asks for beside its own ({@link ROUND_WINDOWS}) — a server new enough to count
   * rounds only (story 5.1). An older one ignores the parameter and answers 200 without this key.
   */
  readonly windows?: readonly UsageWindowAnswer[];
}

/** The bearer this machine holds for one server, or empty when it has never signed in. */
export type TokenOf = (url: string) => string;

interface Attempt {
  readonly method?: string | undefined;
  readonly token?: string | undefined;
  readonly body?: unknown;
  readonly fetchImpl?: typeof fetch | undefined;
}

/**
 * One request, with a deadline, translated into an answer rather than an exception.
 *
 * <p>A network failure and a refusal are both ordinary here: the panel must render either as a
 * sentence beside the server it is about. The one thing it may never do is throw into a render.</p>
 */
export async function ask<T>(
  url: string,
  route: string,
  attempt: Attempt = {},
): Promise<ServerResult<T>> {
  // Checked HERE rather than at the call sites, which is the whole point: it used to live only in
  // `fetchClientConfig`, so a server URL edited to plain http in settings.json after signing in
  // would have had the catalog and usage calls carry the bearer token in the clear. Two reviewers
  // found it. The measure belongs on the road in, not at each door.
  if (!isHttpsOrLoopback(url)) {
    return { ok: false, status: 0, contract: undefined, message: INSECURE };
  }

  const controller = new AbortController();
  const deadline = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS);
  // What the server said about itself, if it got as far as saying anything. Held outside the `try`
  // so a failure AFTER the response arrived still carries it.
  let spoken: number | undefined;
  const headers: Record<string, string> = { [CONTRACT_HEADER]: String(CONTRACT_VERSION) };
  if (attempt.token !== undefined && attempt.token.length > 0) {
    headers['Authorization'] = `Bearer ${attempt.token}`;
  }
  if (attempt.body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  try {
    const send = attempt.fetchImpl ?? fetch;
    const request: RequestInit = {
      method: attempt.method ?? 'GET',
      headers,
      signal: controller.signal,
      // A configured server could otherwise redirect `/api/catalog` to an origin it does not own and
      // `fetch` would forward the Authorization header there — or, from `/api/session`, the Microsoft
      // token in the body. There is no legitimate redirect on this API, so any redirect is refused
      // rather than followed to a host nobody confirmed.
      redirect: 'error',
    };
    if (attempt.body !== undefined) {
      request.body = JSON.stringify(attempt.body);
    }
    const response = await send(teamServerEndpoint(url, route), request);
    // Read BEFORE the body. `response.text()` can throw on a truncated or mis-encoded payload, and
    // the catch arm below would then answer `undefined` for a server that had already said what it
    // speaks — losing the number on exactly the call that most wants it.
    spoken = contractOf(response);
    const text = await response.text();
    if (!response.ok) {
      return { ok: false, status: response.status, contract: spoken, message: said(text, response.status), body: jsonOf(text) };
    }

    return {
      ok: true,
      status: response.status,
      contract: spoken,
      value: (text.length > 0 ? JSON.parse(text) : {}) as T,
    };
  } catch (e) {
    // Includes the deadline: an aborted request is a server that did not answer, which is exactly
    // what a person needs told, and is not different in kind from one that refused the connection.
    return { ok: false, status: 0, contract: spoken, message: reason(e) };
  } finally {
    clearTimeout(deadline);
  }
}

/** The server's own sentence when it sent one, else something short and true. */
function said(text: string, status: number): string {
  const error = textOf(recordOf(jsonOf(text))['error']);
  if (error.length > 0) {
    return error;
  }

  return text.trim().length > 0 ? cut(text.trim(), 200) : `the server answered ${status}`;
}

/** The body as JSON, or undefined: something in front of the server can answer with an HTML error page. */
function jsonOf(text: string): unknown {
  try {
    return JSON.parse(text) as unknown;
  } catch {
    return undefined;
  }
}

const recordOf = (value: unknown): Record<string, unknown> => (isRecord(value) ? value : {});

function reason(e: unknown): string {
  if (e instanceof Error && e.name === 'AbortError') {
    return `it did not answer within ${REQUEST_TIMEOUT_MS / 1000}s`;
  }

  return e instanceof Error ? e.message : String(e);
}

function cut(text: string, max: number): string {
  const single = text.replace(/[\r\n]+/g, ' ');

  return single.length <= max ? single : `${single.slice(0, max)}…`;
}

/**
 * What a server says about signing in — the FIRST thing asked of any server, and unauthenticated.
 *
 * <p>The advertised scope is checked here rather than at the call site, because this is the boundary
 * where a stranger's answer becomes something this extension acts on. A scope that is not
 * `api://<guid>/coai.access` is refused outright: without that, a server a person added could name
 * any resource and have the extension mint a Microsoft token for it.</p>
 */
export async function fetchClientConfig(
  url: string,
  fetchImpl?: typeof fetch,
): Promise<ServerResult<ClientConfig>> {
  const answer = await ask<ClientConfig>(url, 'api/client-config', { fetchImpl });
  if (!answer.ok) {
    return answer;
  }

  if (!isSafeAdvertisedScope(answer.value.microsoftScope)) {
    return {
      ok: false,
      status: 0,
      contract: answer.contract,
      message: `the Team server at ${canonicalTeamServerUrl(url)} asked for a sign-in permission this `
        + `extension will not request (${cut(String(answer.value.microsoftScope), 80)}). It must be `
        + 'api://<application id>/coai.access.',
    };
  }

  return answer;
}

/**
 * Whether a URL may carry a bearer token.
 *
 * <p>https anywhere, http only on this machine. The exception exists because a developer running the
 * server locally has no certificate and no exposure; everything else does.</p>
 */
export function isHttpsOrLoopback(url: string): boolean {
  try {
    const parsed = new URL(canonicalTeamServerUrl(url));
    if (parsed.protocol === 'https:') {
      return true;
    }

    return parsed.protocol === 'http:'
      && ['localhost', '127.0.0.1', '::1', '[::1]'].includes(parsed.hostname);
  } catch {
    return false;
  }
}

/**
 * Trade an identity-provider token for a session on this server.
 *
 * <p><b>The token travels in the Authorization header, and only there.</b> This route is
 * authorised like every other one: the server resolves the caller from
 * `Request.Headers.Authorization` before the handler runs, and reads nothing out of the request
 * body. Posting the token as `{ token }` instead — which is what 0.31.1 shipped — is answered
 * `401` with an empty body before any JWT scheme is even attempted, so the failure names neither
 * the token nor the reason.</p>
 */
export function createSession(
  url: string,
  idpToken: string,
  fetchImpl?: typeof fetch,
): Promise<ServerResult<Session>> {
  return ask<Session>(url, 'api/session', {
    method: 'POST',
    token: idpToken,
    fetchImpl,
  });
}

/** Give up this session. Best effort: a server that is down must not keep somebody signed in here. */
export function deleteSession(
  url: string,
  token: string,
  fetchImpl?: typeof fetch,
): Promise<ServerResult<unknown>> {
  return ask<unknown>(url, 'api/session', { method: 'DELETE', token, fetchImpl });
}

/**
 * What this server offers, and how healthy it is.
 *
 * <p>This is the call the whole panel section is drawn from, and the plan for epic 3 forgot to
 * specify it at all — two stories depended on a "cached catalog" that nothing ever filled. The plan
 * round caught it as blocking.</p>
 */
export function fetchCatalog(
  url: string,
  token: string,
  fetchImpl?: typeof fetch,
): Promise<ServerResult<Catalog>> {
  return ask<Catalog>(url, 'api/catalog', { token, fetchImpl });
}

export function fetchUsage(
  url: string,
  token: string,
  window: string,
  scope: 'me' | 'company',
  fetchImpl?: typeof fetch,
): Promise<ServerResult<Usage>> {
  return ask<Usage>(url, usageRoute(window, scope), { token, fetchImpl });
}

/**
 * The usage route for a window and a scope.
 *
 * <p>A company request — the Team server tab's — also asks for the round windows (story 5.2 of
 * the "every round is counted" plan), so the rounds come from the same request, the same scan and the same answer as the
 * figures they sit beside, whatever window the admin chose. A server older than round counting ignores the parameter and
 * answers its own range; {@link serverRounds} tells that by the shape. Nothing personal shows server rounds, so a `me`
 * request asks for none.</p>
 */
function usageRoute(window: string, scope: 'me' | 'company'): string {
  const rounds = scope === 'company' ? `&windows=${ROUND_WINDOWS.join(',')}` : '';

  return `api/usage?window=${encodeURIComponent(window)}&scope=${scope}${rounds}`;
}

/** The windows the Team server tab counts rounds over, beside the window it shows — trailing, as the local Rounds block's. */
export const ROUND_WINDOWS = ['5h', '24h', 'week'] as const;

export type RoundWindow = (typeof ROUND_WINDOWS)[number];

/** The count fields a vendor row of a round-counting server carries, every one a whole number. */
export const ROUND_COUNT_FIELDS = ['rounds', 'runsWithoutRound', 'retries', 'repairs', 'followUps', 'cancelled', 'noBudget'] as const;

/** One vendor's round counts over one window, as the server counted them. */
export interface VendorRounds {
  readonly vendor: string;
  readonly rounds: number;
  readonly runsWithoutRound: number;
  readonly retries: number;
  readonly repairs: number;
  readonly followUps: number;
  readonly cancelled: number;
  readonly noBudget: number;
  readonly launchesByKind: Readonly<Record<string, number>>;
}

/** One person's vendors over one window — a company answer only. */
export interface PersonRounds {
  readonly email: string;
  readonly vendors: readonly VendorRounds[];
}

/** One round window, read. */
export interface WindowRounds {
  readonly window: RoundWindow;
  readonly fromUtc: string;
  readonly toUtc: string;
  readonly vendors: readonly VendorRounds[];
  readonly people: readonly PersonRounds[];
}

/** What a usage answer says about rounds: every round window counted, or — from an older server — nothing at all. */
export type ServerRounds =
  | { readonly kind: 'counted'; readonly windows: readonly WindowRounds[] }
  | { readonly kind: 'unavailable'; readonly reason: string };

/** Why the counts are not shown when the answer has none — a server older than round counting (story 5.1). */
export const ROUNDS_UNAVAILABLE = 'this Team server answered without the 5 h / 24 h / 7 d windows — Team servers count rounds from 0.12.0';

/**
 * A usage answer's round counts (story 5.2) — judged by the SHAPE of the answer, never by its status.
 *
 * <p>A server older than story 5.1 binds only `window`, so it answers `?windows=5h,24h,week` with 200 and its own range:
 * no `windows`, and no count on any vendor row. So the counts are believed only when EVERY round window came back by
 * name and every vendor row in it — the people's included — carries every count as a whole number; anything less is
 * <i>unavailable</i>, never a zero, because a zero is a measurement and an absence is not one. A window that came back
 * with no vendor in it IS a measurement: the server counted it and found nothing.</p>
 *
 * <p>A stranger's answer, so nothing is cast: every field is read by hand, and the result holds only what was read.</p>
 */
export function serverRounds(usage: unknown): ServerRounds {
  const windows = ROUND_WINDOWS.map((name) => windowRounds(usage, name));

  return windows.every(isRead) ? { kind: 'counted', windows } : { kind: 'unavailable', reason: ROUNDS_UNAVAILABLE };
}

function isRead<T>(value: T | undefined): value is T {
  return value !== undefined;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function listAt(value: unknown, key: string): readonly unknown[] {
  const found = isRecord(value) ? value[key] : undefined;

  return Array.isArray(found) ? found : [];
}

function isCount(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
}

/** One round window by its name, or undefined when the answer has none of that name or it is not whole. */
function windowRounds(usage: unknown, name: RoundWindow): WindowRounds | undefined {
  const found = listAt(usage, 'windows').find((one) => isRecord(one) && one['window'] === name);
  if (!isRecord(found)) {
    return undefined;
  }
  const vendors = rowsOf(found['vendors']);
  const people = peopleOf(found['people']);

  return vendors === undefined || people === undefined
    ? undefined
    : { window: name, fromUtc: textOf(found['fromUtc']), toUtc: textOf(found['toUtc']), vendors, people };
}

function textOf(value: unknown): string {
  return typeof value === 'string' ? value : '';
}

/** Every row a counted vendor row, or undefined: one row without its counts makes the whole window unknown. */
function rowsOf(value: unknown): readonly VendorRounds[] | undefined {
  const rows = Array.isArray(value) ? value.map(vendorRounds) : [undefined];

  return rows.every(isRead) ? rows : undefined;
}

function vendorRounds(value: unknown): VendorRounds | undefined {
  const row = isRecord(value) ? value : {};
  const vendor = row['vendor'];

  return typeof vendor === 'string' && ROUND_COUNT_FIELDS.every((field) => isCount(row[field])) ? countsOf(row, vendor) : undefined;
}

/** A row whose every count was checked whole — read off it by name. */
function countsOf(row: Record<string, unknown>, vendor: string): VendorRounds {
  const count = (field: (typeof ROUND_COUNT_FIELDS)[number]): number => Number(row[field]);

  return {
    vendor,
    rounds: count('rounds'),
    runsWithoutRound: count('runsWithoutRound'),
    retries: count('retries'),
    repairs: count('repairs'),
    followUps: count('followUps'),
    cancelled: count('cancelled'),
    noBudget: count('noBudget'),
    launchesByKind: launchesOf(row['launchesByKind']),
  };
}

/** The launches per kind, keeping only whole counts — a kind this build has not heard of is kept by its own name. */
function launchesOf(value: unknown): Readonly<Record<string, number>> {
  return Object.fromEntries(Object.entries(isRecord(value) ? value : {})
    .filter((entry): entry is [string, number] => isCount(entry[1])));
}

/** Each person's counted rows, or undefined when any row is not one; absent on a personal answer is no people. */
function peopleOf(value: unknown): readonly PersonRounds[] | undefined {
  const people = Array.isArray(value) ? value.map(personRounds) : [];

  return people.every(isRead) ? people : undefined;
}

function personRounds(value: unknown): PersonRounds | undefined {
  const row = isRecord(value) ? value : {};
  const email = row['email'];
  const vendors = rowsOf(row['vendors']);

  return typeof email === 'string' && vendors !== undefined ? { email, vendors } : undefined;
}

/**
 * Who is signed in to a server — `GET /api/people`, admin-only (2.1 and 3.1).
 *
 * <p>A stranger's answer, so it is believed only as far as its shape: a row without a string email is dropped, a missing
 * name or stamp is empty. Anything else the server adds is not kept — the listing is three fields by contract.</p>
 */
export async function fetchPeople(
  url: string,
  token: string,
  fetchImpl?: typeof fetch,
): Promise<ServerResult<readonly PersonListing[]>> {
  const answer = await ask<unknown>(url, 'api/people', { token, fetchImpl });

  return answer.ok ? { ...answer, value: peopleFrom(answer.value) } : answer;
}

/** The rows of a people listing that are rows at all. */
export function peopleFrom(value: unknown): readonly PersonListing[] {
  const text = (field: unknown): string => (typeof field === 'string' ? field : '');

  return (Array.isArray(value) ? value : [])
    .filter((row): row is Record<string, unknown> => typeof row === 'object' && row !== null && typeof (row as { email?: unknown }).email === 'string')
    .map((row) => ({ email: text(row['email']), displayName: text(row['displayName']), lastUsedUtc: text(row['lastUsedUtc']) }));
}
