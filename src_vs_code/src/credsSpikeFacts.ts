/**
 * The facts of the creds MCP that epoch 4 E2 story s1 (the spike) measures, behind ONE named seam.
 *
 * <p>Until the spike has run, nothing here is measured. Each value is either a plan value (the list of calls that can open a
 * consent dialog, from SPEC section C) or "not known". The spike's result file fills this file, and no other file reads a fact
 * from anywhere else: a client or a tree that needs a fact asks for {@link CredsSpikeFacts}.</p>
 *
 * <p>Open until the spike: the road (S1) and the road of a file to the host (S3, read by story s4 only). The signal of a dropped connection and the tool that attaches are NO LONGER facts of this
 * file: the creds change that the owner asked for (2026-12-05, "creds change first") fixed them as a CONTRACT, which `credsSessionContract.ts` holds (`creds_open_terminal` with `session` runs ssh as the
 * terminal's own process, so the editor reports ssh's exit code when the tab closes; `sessionReconnect.ts` reads it). No import, so every module may read it.</p>
 *
 * <p>One more measure belongs to S4 and must be recorded BEFORE the road is filled: whether `creds_folders` and `creds_list` ever open a
 * dialog. The SPEC says that they never ask; the creds source says that every FOLDER action raises the modal. The client gives them the 30 s
 * deadline, and a plain call that is not answered in time kills the child — so a dialog that stays open longer than that would be cut. A tool
 * that asks goes into `consentTools`. (Security verify of story s2, E2S-5.)</p>
 *
 * <p>`envNames` is a plan value too: the child gets ONLY these names of the editor's environment. S1 confirms what the creds MCP needs.</p>
 */

/** How the extension host starts the creds MCP: an executable and an argument list, never a shell line. */
export interface CredsRoad {
  /** The executable. */
  readonly target: string;
  /** Its arguments, one element each. */
  readonly args: readonly string[];
}

/** The names that the argument binding a new terminal entry to its host entry may have: a union of literals, so it can never be `name`, `kind`, `folder` or `fields`. The spike may add a literal. */
export type HostArg = 'host';

/** What the spike records; every field says in its remark which measure (S1 to S4) gives it. */
export interface CredsSpikeFacts {
  /** S1: the road. `undefined` = not found: the client then answers that the creds MCP was not found. `credsRoad.ts` finds it for the host the extension runs on. */
  readonly road: CredsRoad | undefined;
  /** What `credsRoad.ts` knows about the missing road, as the cure the person is told (appended to "The creds MCP was not found."); empty = the general cure. */
  readonly roadSentence?: string;
  /** S4: the calls that can open a consent dialog. The plan's list until the spike has measured it. */
  readonly consentTools: readonly string[];
  /** S4: creds answers no second call while a dialog is open, so the client queues its calls. MEASURED `false` (2026-12-05: the second call was answered while a dialog waited; RESULTS_s1_spike.md row 19). */
  readonly serializesCalls: boolean;
  /** S3: the road of a file to the host (story s4 reads it). `'unknown'` until measured. */
  readonly fileRoad: 'unknown';
  /**
   * S4 (the `creds_create` probe): the argument of `creds_create` that binds a new terminal entry to its host entry, and the folder the sessions go in. The plan's values until the spike has
   * measured what creds takes: the host entry id as `host`, in the folder named "coai sessions". A refusal of creds is shown with its own words and changes nothing.
   */
  readonly createShape: { readonly hostArg: HostArg; readonly folder: string };
  /** S1: the names of the editor's environment that the creds MCP child is given — nothing else of it. The plan's list until the spike has measured it. */
  readonly envNames: readonly string[];
}

/** What a program needs to start and find its own files, and nothing that can be a credential: the plan's list for the creds MCP child. */
const PLANNED_ENV_NAMES: readonly string[] = [
  'PATH', 'PATHEXT', 'SystemRoot', 'WINDIR', 'COMSPEC', 'TEMP', 'TMP', 'TMPDIR', 'HOME', 'USERPROFILE', 'USERNAME', 'USER', 'LOGNAME',
  'APPDATA', 'LOCALAPPDATA', 'ProgramData', 'ProgramFiles', 'LANG', 'LC_ALL', 'XDG_RUNTIME_DIR', 'DOTNET_ROOT',
];

/** The tools of the creds MCP that coai calls. The client refuses a name that is not here and lists these. */
export const CREDS_TOOLS = ['creds_list', 'creds_folders', 'creds_create', 'creds_run', 'creds_open_terminal', 'creds_exec'] as const;

/** One tool of the creds MCP that coai calls. */
export type CredsTool = (typeof CREDS_TOOLS)[number];

/** The plan's list (SPEC section C) of the calls that can open a consent dialog. */
const PLANNED_CONSENT_TOOLS: readonly CredsTool[] = ['creds_create', 'creds_run', 'creds_open_terminal', 'creds_exec'];

/** The facts of today: the plan's values, and "not known" for everything the spike has not measured. */
export const SPIKE_FACTS: CredsSpikeFacts = {
  road: undefined,
  consentTools: PLANNED_CONSENT_TOOLS,
  serializesCalls: false,
  createShape: { hostArg: 'host', folder: 'coai sessions' },
  fileRoad: 'unknown',
  envNames: PLANNED_ENV_NAMES,
};
