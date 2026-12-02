/**
 * The facts of the creds MCP that epoch 4 E2 story s1 (the spike) measures, behind ONE named seam.
 *
 * <p>Until the spike has run, nothing here is measured. Each value is either a plan value (the list of calls that can open a
 * consent dialog, from SPEC section C) or "not known". The spike's result file fills this file, and no other file reads a fact
 * from anywhere else: a client or a tree that needs a fact asks for {@link CredsSpikeFacts}.</p>
 *
 * <p>Open until the spike: the road (S1), the second call while a dialog is open (S4), the signal of a dropped ssh connection
 * (S2, read by story s3 only) and the road of a file to the host (S3, read by story s4 only). No import, so every module may
 * read it.</p>
 */

/** How the extension host starts the creds MCP: an executable and an argument list, never a shell line. */
export interface CredsRoad {
  /** The executable. */
  readonly target: string;
  /** Its arguments, one element each. */
  readonly args: readonly string[];
}

/** What the spike records; every field says in its remark which measure (S1 to S4) gives it. */
export interface CredsSpikeFacts {
  /** S1: the road. `undefined` = not measured: the client then answers that the creds MCP was not found. */
  readonly road: CredsRoad | undefined;
  /** S4: the calls that can open a consent dialog. The plan's list until the spike has measured it. */
  readonly consentTools: readonly string[];
  /** S4: creds answers no second call while a dialog is open, so the client queues its calls. `false` until measured. */
  readonly serializesCalls: boolean;
  /** S2: the signal of a dropped session (story s3 reads it). `'unknown'` until measured. */
  readonly dropSignal: 'unknown';
  /** S3: the road of a file to the host (story s4 reads it). `'unknown'` until measured. */
  readonly fileRoad: 'unknown';
}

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
  dropSignal: 'unknown',
  fileRoad: 'unknown',
};
