import { NotificationClass, NotificationRecord } from './notifications';

/**
 * What a caller says about one message, and what that becomes on disk.
 *
 * <p>The pure half of the funnel. `notify.ts` is the thin host that touches `vscode` and the disk;
 * everything decided here is decided without either, which is the split `chatDoors.ts` /
 * `chatDoorsFile.ts` already uses and the only shape this suite can test at all — a module that
 * imports `vscode` cannot be imported by a test in this repository.</p>
 */

/**
 * Which `window.show*Message` a notice uses.
 *
 * <p>Stated by the CALLER rather than derived from the class, and that is deliberate. Deriving it
 * would quietly promote about a dozen warnings to errors the day the funnel landed, and the plan
 * promises the opposite: *recording is additive — no message stops being a toast, and none is
 * added*. What changes is that the message is written down; how it looks does not change at
 * all.</p>
 */
export type NoticeSurface = 'information' | 'warning' | 'error';

/** One message, as the place that raises it describes it. */
export interface Notice {
  readonly as: NoticeSurface;
  readonly class: NotificationClass;
  /** The module raising it — `serverSettingsSync`, `rolesPanel`. Grouped on, so keep it stable. */
  readonly source: string;
  /**
   * The key. A STRING LITERAL at the call site, never composed — a scan enforces it.
   *
   * <p>Keying on the rendered title was the plan's second draft, and it would have missed the
   * incident the whole feature exists for: a title carrying a round number mints a fresh key every
   * round.</p>
   */
  readonly code: string;
  /**
   * Which resource this one is about, when a `code` can be about more than one.
   *
   * <p><b>It is half the suppression key</b>, which is what a new call site has to know about it.
   * Omitting it where a code really is about two things merges them under one counter, so recovering
   * one resets the other and the second never reaches a storm; supplying something that CHANGES per
   * occurrence — a timestamp, a round number, a rendered sentence — mints a fresh key every time,
   * which is precisely the defect that made this plan stop keying repeats on titles. Name the
   * resource: a path, a server, a role. (local reviewer, the code round.)</p>
   */
  readonly subject?: string;
  /** What the person sees. */
  readonly title: string;
  /**
   * Words that are shown after the title and are NEVER written to the ledger: another program's own text (the creds MCP's error and hint). A presentation field like
   * `as`, so `given` leaves it out of the record (security verify E2S-17).
   */
  readonly shown?: string;
  /** What it says underneath — an exception's text, a server's answer, the long half. */
  readonly detail?: string;
  /** What to do about it, in this product's own words. */
  readonly cure?: string;
  /** The button, when there is one. Only `notifyAndAsk` and `notifyThen` wait for it. */
  readonly action?: string;
  /**
   * The buttons, when there is more than one.
   *
   * <p>Added because a real call site needed it rather than for symmetry: the `.wslconfig` modal
   * offers *Copy `wsl --shutdown`* and *Put it back to nat*, and collapsing that to one button
   * would have changed what a person can do. `action` stays for the overwhelmingly common single
   * case; giving both is a programming error and `actions` wins.</p>
   */
  readonly actions?: readonly string[];
  /**
   * Whether this is a modal question rather than a toast.
   *
   * <p>A modal is not an event — it is a question, and what gets recorded is the ANSWER as well as
   * the asking. Sixteen of the call sites are these.</p>
   */
  readonly modal?: boolean;
  readonly repo?: string;
  readonly branch?: string;
  readonly session?: string;
  readonly provider?: string;
  readonly role?: string;
}

/**
 * What a notice says that is ABOUT the notice rather than about the thing it reports.
 *
 * <p>Three fields, and everything else a notice carries belongs on the record. `as` is which toast
 * API to call; `actions` and `modal` are how it is presented. None of them is a fact about what
 * happened, and a record is a fact about what happened.</p>
 */
const PRESENTATION: ReadonlySet<string> = new Set<keyof Notice>(['as', 'actions', 'modal', 'shown']);

/**
 * Only the fields that were given, so a record carries no empty strings.
 *
 * <p><b>Derived from the notice's own entries, not from a list of names.</b> It used to be a list,
 * and `notificationLine` sat four functions away redacting by iterating entries for the stated
 * reason that *"a field added to `NotificationRecord` next year is redacted by this function without
 * anybody remembering to add it to a list"*. The same argument applied here and this function did
 * the opposite: a context field added to `Notice` and to `NotificationRecord`, and supplied at a
 * call site, was dropped on the floor in silence — the record simply did not have it, and nothing
 * anywhere said so. (codex, the code round.)</p>
 *
 * <p>The inversion is what makes it safe: instead of naming what to KEEP, it names what to leave
 * out, and that set is about presentation rather than about content, so it does not grow when a new
 * fact about an event is added.</p>
 */
function given(notice: Notice): Partial<NotificationRecord> {
  const kept: Record<string, string> = {};
  for (const [field, value] of Object.entries(notice)) {
    if (!PRESENTATION.has(field) && typeof value === 'string' && value.length > 0) {
      kept[field] = value;
    }
  }

  return kept as Partial<NotificationRecord>;
}

/**
 * One notice as the record that goes on disk.
 *
 * <p>The clock, the run and the pid are PARAMETERS. The clock because `utc-timestamps.md` asks for
 * one a test can control and because the host that calls this imports `vscode`, so a test can only
 * reach the record through here; the run because it is minted once per host start and a pure
 * function may not mint anything; the pid for the same reason.</p>
 */
export function noticeRecord(notice: Notice, run: string, pid: number, at: Date): NotificationRecord {
  // The whole decision surface, when there was more than one choice on it. `action` already carries
  // the single case through `given`, and a one-button notice needs nothing more; a two-button one
  // left the ledger holding an answer with no record of what it was an answer to.
  const buttons = buttonsOf(notice);

  return {
    utc: at.toISOString(),
    class: notice.class,
    source: notice.source,
    code: notice.code,
    run,
    pid,
    ...given(notice),
    ...(buttons.length > 1 ? { offered: buttons.join(' · ') } : {}),
  };
}

/** The same record, with what the person pressed — an answer is the event a question produces. */
export function answered(record: NotificationRecord, answer: string | undefined): NotificationRecord {
  return { ...record, answer: answer ?? 'dismissed' };
}

/** Every button this notice offers, in order. Empty when it offers none. */
export function buttonsOf(notice: Notice): readonly string[] {
  if (notice.actions !== undefined) {
    return notice.actions;
  }

  return notice.action === undefined ? [] : [notice.action];
}

/**
 * What the panel and the page say while writes are failing.
 *
 * <p>Not a notification — a notification about a notification that could not be written is an
 * infinite regress with a disk error at the bottom of it. A STATE instead, which is the difference
 * between "the ledger is honest about its own gap" and "the ledger quietly loses the records from
 * exactly the period the machine was in trouble". The plan's own thesis, applied to the plan.</p>
 */
export function gapSentence(lost: number, sinceLocal: string): string {
  if (lost === 0) {
    return '';
  }
  const records = lost === 1 ? '1 record' : `${lost} records`;

  return `${records} could not be written since ${sinceLocal}`;
}

/** The code a gap is written under. One literal, so every reader of the ledger agrees on it. */
export const WRITE_GAP = 'notifications-write-gap';

/**
 * The same gap, as a RECORD — what makes it survive the window that noticed it.
 *
 * <p>The sentence above is a state, and a state dies with its host: a reloaded window reports no gap
 * while the records it lost are still missing, which is this plan's own thesis turned on the plan.
 * So the gap is written down too, and the only place it can be written is the LEDGER. A second file
 * beside it is unreachable in exactly the circumstance it exists to record — the directory is what
 * failed, so the write documenting the failed write fails as well, and the reasoning is circular.
 * The ledger has none of that: it is durable because the ledger is, it needs no second parser and no
 * second budget, it cannot fail while the disk is down because it simply waits for the disk, and it
 * lands where somebody asking "what happened at 09:20" is already looking — in time order, beside
 * the records that surround the hole. (Operator, 2026-09-17, reversing a plan-round finding that was
 * accepted and should not have been.)</p>
 *
 * <p>It is carried by the next append that LANDS, never by a write of its own: a write of its own
 * would be the regress again, one disk error lower down.</p>
 */
export function gapRecord(
  lost: number,
  sinceIso: string,
  untilIso: string,
  run: string,
  pid: number,
  at: Date,
): NotificationRecord {
  const many = lost === 1 ? '1 notification' : `${lost} notifications`;

  return {
    utc: at.toISOString(),
    class: 'failure',
    source: 'notify',
    code: WRITE_GAP,
    title: `${many} could not be written down`,
    detail: `Between ${sinceIso} and ${untilIso}. What they said is lost; this is the hole they left.`,
    cure: 'The data directory refused a write — a share that went away, a disk that is full, a '
      + 'permission that changed. The records on either side of this one are intact; the ones '
      + 'between those two instants are not, and cannot be recovered.',
    run,
    pid,
  };
}
