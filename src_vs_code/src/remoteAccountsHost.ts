import * as vscode from 'vscode';
import { byCodeUnit } from './codeUnitOrder';
import { textCopier } from './copyText';
import { notify, notifyThen } from './notify';
import { AccountsDriver, CAN_BE_SHOWN, DriverWorld, RoundSummary, answerCanBeShown } from './remoteAccountsDriver';
import { AccountsPanel } from './remoteAccountsPanel';
import { readAccounts } from './remoteAccountsReply';
import { AgyBlocks, agyBlocksOnMemento } from './remoteAccountsAgyBlocks';
import { AccountsCall, Memory, RoundResult, STATE_KEY, Trigger, accountsHosts, callFor, logGate } from './remoteAccountsRound';
import { runAccountsCommand } from './remoteAccountsRun';
import { RoundNow, TableModel, tableModel } from './remoteAccountsTable';
import { readableOf } from './remoteHosts';
import type { RemoteSessions } from './remoteSessionHost';
import { ACCOUNTS_LIMITS, defaultRemoteSeams, runAccounts } from './remoteSsh';
import { hostPlatform } from './hostSide';
import { defaultWslSeams, wslPortOf } from './remoteWsl';
import type { WslPort } from './remoteWslRound';
import { registerCommand } from './shellBridge';

/**
 * The `vscode` seams of the accounts round (E1.S3, contract C4 and C7) and the accounts tab's wiring (E2.S3). Host code: every decision AND every
 * orchestration is `remoteAccountsRound.ts`'s and `remoteAccountsDriver.ts`'s (pure, tested with fake seams and a fake clock); this file holds the
 * window's memory and its one timer, reads the terminals and the Stop, binds the call, and hands the tab (`remoteAccountsPanel.ts`) the model.
 *
 * <p>Nothing of a reading is written anywhere: no `globalState`, no file, no log. The state row is written only through the pure
 * `stopTheRound` and `startTheRound` and the one notice's time. No `console` call here: the log goes through the one default seam of `remoteSsh.ts`.</p>
 *
 * <p><b>Test mode: two locks.</b> In `ExtensionMode.Test` the round never arms itself (`timerFor`) and the default call is a stub that spawns
 * nothing (`callFor`), so the three older host scenarios that open `Creds: h / s` start no `ssh`. A scenario drives rounds with `runRoundNow`.</p>
 *
 * <p>Unit tests cannot load this module (it imports `vscode`); `terminalAccountsScenario.ts` runs it in a real editor, in CI.</p>
 */

/** The window's accounts round, for the tab (S3): *Refresh now*, opening the tab, Stop and Start, what memory holds, and an event when a result landed. */
export interface TerminalAccounts {
  readonly refresh: () => Promise<'start' | 'busy' | 'floor'>;
  readonly openStarts: () => Promise<boolean>;
  readonly stop: () => Promise<void>;
  readonly start: () => Promise<boolean>;
  readonly memory: () => Memory;
  /** What the last round ended with: its end, the places it called and the ones that answered. */
  readonly summary: () => RoundSummary | undefined;
  /** What the tab draws now: the window's memory, the standings, the Stop and the permission as ONE model. */
  readonly model: () => Promise<TableModel>;
  /** A place's block changed (its host), or the whole thing did (nothing). */
  readonly onLanded: vscode.Event<string | undefined>;
  /** For the test door only. */
  readonly door: TerminalAccountsTestDoor;
}

/** What a host scenario may reach: present only in test mode (`remoteExportGuard.test.ts` holds that). */
export interface TerminalAccountsTestDoor {
  /** Replace the call; `undefined` puts the stub back (in test mode the default call is a stub). */
  readonly replaceCall: (call: AccountsCall | undefined) => void;
  /** Replace the WSL port (E3.S3); `undefined` puts the lock back: in test mode there is no WSL port, so no `wsl.exe` can start. */
  readonly replaceWsl: (port: WslPort | undefined) => void;
  readonly runRoundNow: (trigger: Trigger) => Promise<RoundResult | undefined>;
  /** Whether the timer would be armed outside test mode: what `timerFor` makes of `armFor`'s answer now (never without the permission). In test mode no timer ever runs. */
  readonly armed: () => Promise<boolean>;
  readonly memoryHosts: () => readonly string[];
  /** Whether a round is in flight: a scenario lets it end before it puts the profile back, so no round of it writes or reads after the next scenario began. */
  readonly running: () => boolean;
  /** The model the open tab holds now, or `undefined` while no tab is open. */
  readonly lastModel: () => TableModel | undefined;
  /** Whether the tab is open. */
  readonly tabOpen: () => boolean;
  /** How many times the one notice `accounts-can-be-shown` was raised in this window. */
  readonly noticeShown: () => number;
}

export const terminalAccountsTestDoorOf = (accounts: TerminalAccounts): TerminalAccountsTestDoor => accounts.door;

/** The window's one round: the driver (`remoteAccountsDriver.ts`, pure over its seams) bound to `vscode`, the keeper and the clock. */
class AccountsWindow implements TerminalAccounts {
  readonly onLanded: vscode.Event<string | undefined>;
  readonly door: TerminalAccountsTestDoor;
  /** The tab: ONE for this window. Its commands run through `runAccountsCommand` over this window's doors. */
  readonly tab: AccountsPanel;
  private readonly landed = new vscode.EventEmitter<string | undefined>();
  private readonly driver: AccountsDriver;
  private readonly copier = textCopier({
    writeText: (text) => Promise.resolve(vscode.env.clipboard.writeText(text)),
    say: (message, forMs) => vscode.window.setStatusBarMessage(message, forMs),
  });
  private readonly agyBlocks: AgyBlocks;
  private replaced: AccountsCall | undefined;
  private replacedWsl: WslPort | undefined;

  constructor(private readonly context: vscode.ExtensionContext, private readonly sessions: RemoteSessions, private readonly test: boolean) {
    this.onLanded = this.landed.event;
    this.agyBlocks = agyBlocksOnMemento(this.context.globalState);
    this.driver = new AccountsDriver(this.worldOf());
    this.tab = new AccountsPanel({ run: (command) => { guarded(runAccountsCommand(command, this.seams()).then(() => this.redraw())); } });
    this.door = {
      replaceCall: (call) => { this.replaced = call; },
      replaceWsl: (port) => { this.replacedWsl = port; },
      runRoundNow: (trigger) => this.driver.runNow(trigger),
      armed: () => this.driver.armedNow(),
      memoryHosts: () => [...this.driver.memory().keys()].sort(byCodeUnit),
      running: () => this.driver.isRunning(),
      lastModel: () => this.tab.current,
      tabOpen: () => this.tab.isOpen,
      noticeShown: () => noticesRaised,
    };
  }

  /** The doors a command of the tab uses: the road's own and the driver's, bound once. A press that widens only raises a question. */
  private seams(): Parameters<typeof runAccountsCommand>[1] {
    return {
      refresh: () => { this.agyBlocks.clearTransient(); return this.driver.refresh(); },
      tooSoon: () => notify({ as: 'information', class: 'refusal', source: 'accounts', code: 'accounts-read-a-moment-ago', title: 'The accounts were read less than a minute ago. Press Refresh now again in a minute.' }),
      stop: () => this.driver.stop(),
      start: () => this.driver.start(),
      askPermission: () => this.sessions.askPermission(),
      withdraw: () => this.sessions.withdraw(),
      saveWaiting: () => this.sessions.saveWaiting(),
      refuse: (host) => this.sessions.commitHost({ kind: 'person', host, answer: 'no' }),
      askChange: (host) => { this.agyBlocks.clear(host); return this.sessions.changeHost(host); },
      copy: (decision) => this.copier.copy(() => decision),
    };
  }

  /** The seams of the driver: the ONE call and the ONE parse, the door of the keeper, the clock and the timer. None of them asks a person. */
  private worldOf(): DriverWorld {
    const wslPort = (log: (line: string) => void): WslPort | undefined => this.wslPort(log);
    const write = defaultRemoteSeams().log;
    const gate = logGate(write);
    const real: AccountsCall = (host, mode, operand) => runAccounts(host, mode, operand, ACCOUNTS_LIMITS, { ...defaultRemoteSeams(), log: gate.seamFor(host) });

    return {
      test: this.test,
      live: this.sessions.scope.live,
      permitted: async () => typeof (await this.sessions.scope.look()) === 'object',
      may: (host) => this.sessions.may('round', host),
      standings: () => this.sessions.hostStandings(),
      call: async (host, mode, digest) => {
        const run = await callFor(this.test, real, this.replaced)(host, mode, digest);
        if (run.kind === 'answered') {
          gate.answered(host);
        }

        return run;
      },
      parse: (run, mode) => readAccounts(run, mode, Date.now()),
      wsl: () => wslPort(gate.seamFor('wsl')),
      now: () => Date.now(),
      setTimer: (ms, run) => setTimeout(run, ms),
      clearTimer: (handle) => { clearTimeout(handle as ReturnType<typeof setTimeout>); },
      landed: (host) => { this.landed.fire(host); },
      log: write,
      agy: this.agyBlocks,
      readState: () => this.context.globalState.get(STATE_KEY),
      door: this.sessions,
      canBeShown: () => { canBeShownNotice(); },
    };
  }

  /**
   * The WSL port of a round (E3.S3): a test run's replaced one, else — in a Windows window outside a test run — the actual calls, each asking the door
   * `may('round', 'wsl')` inside its one spawn function; in any other window nothing, and the scope host `wsl` is never called.
   */
  wslPort(log: (line: string) => void): WslPort | undefined {
    if (this.replacedWsl !== undefined || this.test || hostPlatform() !== 'win32') {
      return this.replacedWsl;
    }

    return wslPortOf(defaultWslSeams(() => this.sessions.may('round', 'wsl'), log));
  }

  /** Whether this window reads WSL: it has a WSL port (a Windows window, or a test run that replaced it). The model says the sentence of S1 otherwise. */
  private wslReads(): boolean {
    return this.wslPort(() => undefined) !== undefined;
  }

  rearm = (): Promise<void> => this.driver.rearm();

  closed = (): void => { this.driver.closed(); };

  changedList = (): Promise<void> => this.driver.changed();

  stop(): Promise<void> {
    return this.driver.stop();
  }

  start(): Promise<boolean> {
    return this.driver.start();
  }

  refresh(): Promise<'start' | 'busy' | 'floor'> {
    return this.driver.refresh();
  }

  /** The saved sessions were allowed: read them now, and show their blocks. */
  widened = (): void => {
    this.driver.widened();
    guarded(this.redraw());
  };

  /** Called right after `openTab`, whose look it goes by. */
  openStarts(): Promise<boolean> {
    return this.driver.openStarts();
  }

  memory(): Memory {
    return this.driver.memory();
  }

  summary(): RoundSummary | undefined {
    return this.driver.summary();
  }

  /** The model, from what the window holds now (`tableModel`, pure). */
  async model(): Promise<TableModel> {
    const summary = this.driver.summary();
    const file = (await this.sessions.roundStop()) === 'damaged';
    const list = readableOf(this.sessions.keeper.stored()).damaged;

    const permission = await this.sessions.scope.lookAtPermission();

    return tableModel({
      hosts: accountsHosts(this.sessions.scope.live()),
      memory: this.driver.memory(),
      standings: await this.sessions.hostStandings(),
      stopped: await this.driver.stoppedNow(),
      permission,
      damaged: file ? 'file' : list ? 'list' : undefined,
      round: this.roundNow(summary),
      windows: this.wslReads(),
    });
  }

  /** What the toolbar says of the round: where it is while it runs, else how the last one ended, else nothing. */
  private roundNow(summary: RoundSummary | undefined): RoundNow {
    const progress = this.driver.progress();
    if (progress !== undefined) {
      return { kind: 'running', ...progress };
    }

    return summary === undefined ? { kind: 'idle' } : { kind: 'ended', endedMs: summary.endedMs, read: summary.read, asked: summary.asked };
  }

  /** The tab is opened (or revealed) with the model of now. */
  async openTab(): Promise<void> {
    await this.sessions.scope.look();
    this.tab.show(await this.model());
  }

  /** After a press, a refusal or a permission change: the whole model again, when a tab is open. */
  async redraw(): Promise<void> {
    if (this.tab.isOpen) {
      this.tab.replaceModel(await this.model());
    }
  }

  /** A place landed: its block (and the blocks that share its account), or the whole model after a Stop. */
  async afterLanded(host: string | undefined): Promise<void> {
    if (!this.tab.isOpen) {
      return;
    }
    const next = await this.model();
    if (host === undefined) {
      this.tab.replaceModel(next);
    } else {
      this.tab.landed(next);
    }
  }

  dispose(): void {
    this.driver.dispose();
    this.landed.dispose();
  }
}

/**
 * Activation: the window's round, armed 30 s after an eligible terminal is seen when the permission is in force, and again when a terminal opens or
 * closes, or the keeper's list or permission changes. `test` is `context.extensionMode === vscode.ExtensionMode.Test` and nothing else.
 */
export function bindTerminalAccounts(context: vscode.ExtensionContext, sessions: RemoteSessions, test: boolean): TerminalAccounts {
  const accounts = new AccountsWindow(context, sessions, test);
  context.subscriptions.push(
    accounts,
    registerCommand('coai.terminalAccounts', () => { guarded(openTab(accounts, sessions)); }),
    vscode.window.onDidOpenTerminal(() => { void accounts.rearm(); }),
    vscode.window.onDidCloseTerminal(accounts.closed),
    sessions.onChanged(() => { void accounts.changedList(); guarded(accounts.redraw()); }),
    sessions.scope.onConsent(accounts.widened),
    accounts.onLanded((host) => { guarded(accounts.afterLanded(host)); }),
  );
  void accounts.changedList();

  return accounts;
}

// ───────────────── the one notice ─────────────────

const TAB_FAILED_LINE = 'ConnectOtherAIs: the accounts tab could not finish a press';

/** How many times the one notice was raised in this window; the test door reads it. */
let noticesRaised = 0;

/** A detached piece of work of the tab or of the notice: a failure is one fixed line and nothing else. */
function guarded(work: Promise<unknown>): void {
  work.catch(() => { defaultRemoteSeams().log(TAB_FAILED_LINE); });
}

/** The one notice (W15): the tab can show the accounts. One button, *Open*, which opens the tab and decides nothing. */
function canBeShownNotice(): void {
  noticesRaised += 1;
  void notifyThen({
    as: 'information',
    class: 'outcome',
    source: 'terminalAccounts',
    code: 'accounts-can-be-shown',
    title: CAN_BE_SHOWN.title,
    action: CAN_BE_SHOWN.action,
  }, (button) => {
    answerCanBeShown(button, () => { void vscode.commands.executeCommand('coai.terminalAccounts'); });
  });
}

// ───────────────── the tab ─────────────────

/**
 * The icon's press: ONE tab (a second press reveals it), opened with the model of now. Without a permission, and only the first time (W14), the
 * ONE question is asked by this press and by nothing else; the tab is already open behind it. The round is nudged as the old list nudged it.
 */
async function openTab(accounts: AccountsWindow, sessions: RemoteSessions): Promise<void> {
  await accounts.openTab();
  guarded(accounts.openStarts());
  await sessions.askPermissionFirst();
  await sessions.askSavedFirst();
  await accounts.redraw();
}
