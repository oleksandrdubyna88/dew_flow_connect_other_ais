import * as vscode from 'vscode';
import { coaiDataDir } from './dataDir';
import { Notice, answered, buttonsOf, gapRecord, gapSentence, noticeRecord } from './notice';
import { NO_GAP, settled, widened } from './writeGap';
import { hostRuntime } from './hostRuntime';
import type { NotifyState } from './runtimeState';
import { NotificationRecord } from './notifications';
import { recordNotification } from './notificationsFile';
import { askPerson } from './personWait';

/**
 * The one door every message this extension shows a person goes through.
 *
 * <p>It RECORDS, then it shows. Until this existed there were 109 `window.show*Message` call sites
 * and no durable record of any of them, and on 2026-09-16 that cost ninety minutes: a
 * settings-mirror stand-down warned once, nobody saw it, and eleven code rounds ran against a role
 * deleted thirty-eight minutes earlier. Plan:
 * `todo/PLAN_every_message_is_written_down.md`; the pure half is `notice.ts`.</p>
 *
 * <h2>Two doors, because awaiting a toast inside a lock is a deadlock</h2>
 *
 * <p><b>`notify` never waits for the person.</b> It awaits the APPEND — microseconds — fires the
 * toast and returns. <b>`notifyAndAsk` does wait</b>, and is called only from outside a critical
 * section.</p>
 *
 * <p>That division is not tidiness. `show*Message` with a button does not resolve until somebody
 * clicks it, and the plan's second draft had every caller write `const chosen = await notify(…)`.
 * A stand-down raised inside `serverSettingsSync`'s critical section would then have held that
 * section for as long as the toast sat on screen; every later `sync()` would answer `'busy'`; and
 * the one dropped retry would fire. The mechanism built against the incident would have reproduced
 * the incident. (The plan round, round 2, as a blocking finding.)</p>
 *
 * <h2>The append is awaited for every class, not for three</h2>
 *
 * <p>An earlier draft awaited it only for `failure`, `stand-down` and `storm`. That makes "records,
 * then shows" false for the rest: an information toast shown while its append is still queued, on a
 * host killed a moment later, is a message the person saw and the ledger never had — this feature's
 * own definition of the defect. An append costs microseconds; there was nothing to buy.</p>
 */

/**
 * Which run this is, what bounds this run's share of the ledger, and what this run could not write: ONE per host, held in the shared
 * runtime (`runtimeState.ts`), not in this file. The shell loads features as separate bundles and each bundle carries its own copy of
 * this module, so a module-level `RUN`, suppressor or gap would exist once per bundle: two budgets, two run ids, two holes. (v2 E4.)
 *
 * <p>The run id is minted once per host start, and NOT the pid: pids are reused, so a pid cannot identify a process lifetime and two
 * unrelated incidents months apart would group into one row. It lives in memory, so a restart is a new run — which is the honest reading,
 * a new host being a new observer. The bounds are per run, and a restart is a new observer with a fresh count.</p>
 */
const state = (): NotifyState => hostRuntime().notify;

/** What the panel section and the page say about the ledger's own gap. Empty when there is none. */
export function theGap(): string {
  const { gap } = state();

  return gapSentence(gap.lost, gap.since === '' ? '' : new Date(gap.since).toLocaleTimeString());
}

/** For a test, and for the panel after a data directory move. */
export function forgetTheGap(): void {
  state().gap = NO_GAP;
}

function noteLoss(at: Date): void {
  state().gap = widened(state().gap, at.toISOString());
}

/**
 * The hole, written into the ledger by the first append that gets through.
 *
 * <p>Not through `write` below, and that is the whole care in it: `write` counts a failure as a lost
 * NOTICE, so a gap record the disk also refused would inflate the number it was trying to report,
 * and would try again with a bigger one. This one leaves the counter exactly as it found it when it
 * fails, so the hole stays described by the instants it really covers and the next successful append
 * carries it instead.</p>
 *
 * <p>The counter is cleared only on `landed`. Anything else is a hole nobody would ever read
 * about.</p>
 */
async function flushTheGap(at: Date): Promise<void> {
  const mine = state();
  if (mine.gap.lost === 0 || mine.flushing) {
    return;
  }
  mine.flushing = true;
  try {
    const held = mine.gap;
    let landed = true;
    await recordNotification(
      coaiDataDir(),
      gapRecord(held.lost, held.since, held.until, mine.run, process.pid, at),
      () => {
        landed = false;
      },
    );
    if (landed) {
      // Only what this record described. A notice lost WHILE it was being written is still lost,
      // and `settled` subtracts rather than zeroing for exactly that reason.
      mine.gap = settled(mine.gap, held);
    }
  } finally {
    mine.flushing = false;
  }
}

/**
 * Put one record down, and say whether it LANDED.
 *
 * <p>`appendLine` catches internally and hands back a resolved promise, so without the callback the
 * counter above would read zero straight through a disk failure — a log that lies by omission about
 * its own omissions. The boolean is the same fact, returned rather than only counted, because a
 * caller that is about to write a second record REFERRING to this one has to know: an answer
 * appended to an asking that is not on disk is a row about a question nobody can find. (codex, the
 * code round.)</p>
 */
async function write(record: NotificationRecord): Promise<boolean> {
  const at = new Date();
  // Three outcomes since E5.0 of paths per side: landed, HELD (the notice about a missing path, kept in memory while the
  // named data root it reports is missing — shown, never written) or lost. A held record is not on disk either, so a
  // caller about to refer to it is told exactly what a lost one tells it: nothing to refer to.
  const outcome = await recordNotification(coaiDataDir(), record, () => {
    noteLoss(at);
  });
  const landed = outcome === 'landed';
  if (landed) {
    // The disk is answering again, so the hole that opened while it was not gets written down now,
    // after the record that proved the disk is back — which puts it in the ledger in the order it
    // happened, between the records that surround it.
    await flushTheGap(at);
  }

  return landed;
}

/** What the toast says: the title, then the words of another program (`shown`). Those words are on the screen only; the record holds the title. */
const screenText = (notice: Notice): string => (notice.shown === undefined ? notice.title : `${notice.title} ${notice.shown}`);

/** The toast itself, exactly as the call site would have shown it. */
function show(notice: Notice): Thenable<string | undefined> {
  const options: vscode.MessageOptions = {
    ...(notice.modal === true ? { modal: true } : {}),
    ...(notice.detail === undefined ? {} : { detail: notice.detail }),
  };
  const actions = buttonsOf(notice);
  const text = screenText(notice);

  if (notice.as === 'error') {
    return vscode.window.showErrorMessage(text, options, ...actions);
  }
  if (notice.as === 'warning') {
    return vscode.window.showWarningMessage(text, options, ...actions);
  }

  return vscode.window.showInformationMessage(text, options, ...actions);
}

/**
 * The toast, handed over rather than dropped.
 *
 * <p>`show*Message` returns a Thenable and the three fire-and-forget doors do not wait for it — a
 * caller holding a lock must not be held until somebody clicks, which is this module's oldest rule.
 * But `void` on a Thenable is not "ignore the answer", it is "nobody will ever hear about a
 * rejection", and a window closing under a toast is the ordinary way one rejects.</p>
 */
function detached(shown: Thenable<unknown>): void {
  void Promise.resolve(shown).catch((reason: unknown) => {
    console.error('ConnectOtherAIs: a message could not be shown', reason);
  });
}

/**
 * The promise of a door that nobody waits for, KEPT even when this module cannot deliver.
 *
 * <p>Every fire-and-forget call site in this extension writes `void notify(…)` — there are over a
 * hundred of them, and the funnel exists precisely so that none of them has to remember anything.
 * So the net belongs HERE rather than at each site: `coaiDataDir()` throws on a `COAI_DATA_SIDE`
 * that is set and invalid, and that throw happens inside these async functions, so the message was
 * neither written down nor shown and the rejection went wherever the host sends unhandled ones.</p>
 *
 * <p>The console is the only surface left when the surface for saying things is the thing that
 * failed — the same regress this file already names for the write gap, one layer up. The three
 * doors that RETURN NOTHING are covered; `notifyAndAsk` is not, because its caller reads an answer
 * and acts on it, and a caller that is waiting must see a failure. (CodeRabbit, twice on one pull
 * request: once for the record, once for the display.)</p>
 */
async function kept(saying: () => Promise<void>): Promise<void> {
  try {
    await saying();
  } catch (reason) {
    console.error('ConnectOtherAIs: a message could not be raised at all', reason);
  }
}

/**
 * Put one occurrence down, unless this run's bounds have already had enough of it.
 *
 * <p>Returns what was written, or nothing when the bounds refused it — a caller that has an answer
 * to record later needs the asking it belongs to, and a question whose asking was never written must
 * not leave an answer behind with nothing to answer.</p>
 *
 * <p>The occurrence goes down before its meta-alert, so the file reads in the order things happened:
 * the thousandth repeat, then the row saying the thousandth was the last one kept.</p>
 */
async function record(notice: Notice, at: Date): Promise<{
  readonly firstEver: boolean;
  readonly kept: NotificationRecord | undefined;
}> {
  const verdict = state().bounds.admit(notice, at);
  const asked = verdict.write
    ? { ...noticeRecord(notice, state().run, process.pid, at), seq: verdict.seq }
    : undefined;
  // `landed`, not "we called write". A record the disk refused is not a record, and returning it
  // would have `notifyAndAsk` append an ANSWER to an asking that does not exist on disk.
  const landed = asked === undefined ? false : await write(asked);
  if (verdict.storm !== undefined) {
    await write(verdict.storm);
  }

  return { firstEver: verdict.firstEver, kept: landed ? asked : undefined };
}

/**
 * This condition has ended, so its next occurrence is news rather than a repeat.
 *
 * <p>The counterpart of `serverSettingsSync.ts:171`, which clears its own once-per-version guard on
 * a successful write because *"the situation is over; a stand-down after this is news, not a
 * repeat."* Without it a fault that comes back after being fixed is a silent increment on a counter
 * nobody is reading, which is the shape of the incident this whole ledger exists for.</p>
 */
export function notifyResolved(code: string, subject?: string): void {
  state().bounds.resolved(code, subject);
}

/**
 * Record it, then show it — and do not wait for the person.
 *
 * <p>Returns once the record is on disk. The toast outlives the call, which is what every fire-and
 * forget call site did before the funnel and what keeps a caller holding a lock safe.</p>
 */
export async function notify(notice: Notice): Promise<void> {
  await kept(async () => {
    await record(notice, new Date());
    detached(show(notice));
  });
}

/**
 * Record every occurrence; show only the first of each `(code, subject)` in this run.
 *
 * <p>For a call site whose condition is polled rather than raised — the panel asks the server what
 * it could not understand on every probe, and the same complaint comes back every few seconds. Those
 * sites already suppressed themselves, each with its own `Set` or flag; this is that guard, written
 * once, and it is strictly more honest than what it replaces: `panelProvider`'s `notesSaid` showed
 * the sentence once and recorded NOTHING, so a complaint arriving four thousand times looked exactly
 * like one arriving twice.</p>
 *
 * <p>It is not a fourth policy. The funnel never suppresses a toast on its own initiative — this
 * door exists because a caller asked for it, which is the only sanctioned way a message stops being
 * shown.</p>
 */
export async function notifyOnce(notice: Notice): Promise<void> {
  // `firstEver`, not `seq === 1`. They are the same number until something is evicted or the run
  // budget refuses a key, and then they are not: the question "have I already told them" is about
  // the run, not about whatever the counter happens to still be holding. (codex and gemini, the
  // code round, from two directions.)
  await kept(async () => {
    const { firstEver } = await record(notice, new Date());
    if (firstEver) {
      detached(show(notice));
    }
  });
}

/**
 * Record every occurrence; show — with its button — only the first of each `(code, subject)` in this run, and react to
 * the button without making the caller wait.
 *
 * <p>`notifyOnce`'s once-per-run and `notifyThen`'s button, in one door (research/PLAN_paths_per_side.md E5.3): the notice
 * about a missing path is raised at every start and again whenever the paths or the disk's answers change, and it
 * offers **Open in Settings**. A once-guard at the call site would be the fourth copy of the guard this funnel exists to
 * hold once; a `notifyThen` would toast on every refresh. The answer is recorded against the first record as
 * `notifyThen` records it — and not at all when that record was held or lost, because there is then no asking on disk
 * for it to answer.</p>
 */
export async function notifyOnceThen(
  notice: Notice,
  chosen: (answer: string | undefined) => void,
): Promise<void> {
  await kept(async () => {
    const { firstEver, kept: asked } = await record(notice, new Date());
    if (!firstEver) {
      return;
    }
    detached(show(notice).then(async (answer) => {
      if (asked !== undefined) {
        await write(answered(asked, answer));
      }
      chosen(answer);
    }));
  });
}

/**
 * Record it, show it, and react to the button — without making the caller wait for the person.
 *
 * <p>The shape `reportStandDown` has: it offers **Reload Window** and reloads if pressed, and it is
 * raised from inside `serverSettingsSync`'s critical section. `notifyAndAsk` there would hold the
 * lock until somebody clicked; plain `notify` would drop the button on the floor. So the answer is
 * awaited on its own, off the caller's path, and recorded when it arrives.</p>
 */
export async function notifyThen(
  notice: Notice,
  chosen: (answer: string | undefined) => void,
): Promise<void> {
  await kept(async () => {
    const asked = (await record(notice, new Date())).kept;
    // The WHOLE chain, not the display alone: the `write` of the answer inside this callback had
    // the same nowhere to go.
    detached(show(notice).then(async (answer) => {
      if (asked !== undefined) {
        await write(answered(asked, answer));
      }
      chosen(answer);
    }));
  });
}

/**
 * Record it, show it, wait for the answer, and record THAT.
 *
 * <p>Two records rather than one amended: nothing in this design is ever updated in place, which is
 * what keeps the measured append guarantee applicable. The asking is written before anything can
 * refuse — `chatDoorsFile` records a door the same way and for the same reason, *"because those are
 * invocations too"*, and that was the blocking finding on its own plan round. A question the person
 * walks away from is a fact worth having.</p>
 *
 * <p>With no `action` it is still the right door for a caller that must not carry on until the
 * message has been seen — several do, and the wait is the behaviour, not an accident. In that case
 * no second record is written: "dismissed" for a toast with no button on it is a fact about VS
 * Code's timer rather than about the person.</p>
 *
 * <p><b>Never call this while holding a lock.</b> It waits for a human.</p>
 */
export async function notifyAndAsk(notice: Notice): Promise<string | undefined> {
  const { kept } = await record(notice, new Date());
  // The person reading and deciding is not the panel working: a panel action asking this is paused meanwhile.
  const chosen = await askPerson(() => show(notice));
  if (kept !== undefined && (buttonsOf(notice).length > 0 || notice.modal === true)) {
    await write(answered(kept, chosen));
  }

  return chosen;
}
