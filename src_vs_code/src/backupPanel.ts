import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import * as vscode from 'vscode';

import { type BackupPorts, adoptSeries, backupNow, chooseFolder, restoreBackup, startSeries } from './backupFlows';
import { BACKUP_READ_CAP_MS, BackupProbe } from './backupProbe';
import { followRestore } from './backupRestoreFollow';
import { type RestoreStatus, endedMark, isTerminal, parseRestoreStatus, restoreEndText, restoreProgressText, yetToTell } from './backupRestoreStatus';
import type { RestorePoint } from './backupStatus';
import { type BackupActionShown, type BackupViewInput, bytesText, filesText, whenText } from './backupView';
import { isInside } from './dataCommands';
import type { BackupOffer } from './dataMove';
import { coaiDataDir } from './dataDir';
import { serverPath } from './installer';
import { askPerson } from './personWait';
import { serverRun } from './roundsDbRead';
import { notify } from './notify';
import { reportRefusal, saveSetting } from './sideConfig';

/**
 * The Backup block's host half — probe, last answer, and the presses — composed with `vscode` (E4.S2 and E4.S3 of `research/PLAN_data_folder_backup.md`).
 *
 * <p>Wiring only, like `consultantHealthPanel.ts`: every decision is in a module a test reaches — `backupProbe.ts` (never awaited by a render, polled only while a run is live and the block is showing),
 * `backupFlows.ts` (each press over fake ports), `backupView.ts` (what each state says). What is here is the ports: the spawn through `serverRun` (the door that carries this window's data folder), the
 * folder picker, the quick pick, the save of the setting through the one writer of `coai.*` settings, and the toast of a refusal.</p>
 *
 * <p>Started by the first {@link stateWhile} that is SHOWING — the Settings tab visible with Setup › MCP server chosen — and paused by any render that is not: a window that is not showing the block spawns
 * nothing. Nothing here runs at activation (the start budget, D6 and E4.S5).</p>
 */

/** The file the detached restore writes how it goes into, in this extension's storage: a window that is closed and reopened reads the same one. */
const RESTORE_STATUS_FILE = 'backup-restore-status.json';

/** The mark of the last restore end this window told the person about, kept so a reload does not tell them again. */
const RESTORE_TOLD = 'coai.backupRestoreTold';

/** How long the mirror of the settings into the server file may take, with room. */
const SETTINGS_FILE_LAG_MS = 2_000;

export interface BackupPanelDeps {
  readonly context: vscode.ExtensionContext;
  readonly storage: vscode.Uri;
  readonly render: () => void;
  /** The folder this side has saved ('coai.backupDirectory'), where the picker starts. */
  readonly currentFolder: () => string;
}

export class BackupPanel {
  private readonly probe: BackupProbe;

  private action: BackupActionShown | undefined;

  private working = '';

  private later: NodeJS.Timeout | undefined;

  /** The last restore's durable status, as last read; nothing until the block is first shown (the start budget). */
  private restoreState: RestoreStatus = { kind: 'none' };

  private resumed = false;

  private following = false;

  private closing = false;

  constructor(private readonly deps: BackupPanelDeps) {
    this.probe = new BackupProbe({
      executable: () => this.executable(),
      run: (executable, args) => serverRun(executable)(args, BACKUP_READ_CAP_MS),
      now: Date.now,
      render: deps.render,
      log: (message) => console.warn(message),
      every: (ms, tick) => {
        const timer = setInterval(tick, ms);

        return () => clearInterval(timer);
      },
    });
  }

  /** What the block draws now while Setup › MCP server is SHOWING — never a wait — and nothing, with the poll paused, while it is not. */
  stateWhile(showing: boolean, features: readonly string[] | undefined, schedule: string, folder: string): (BackupViewInput & { readonly working: string }) | undefined {
    if (!showing) {
      this.probe.pause();

      return undefined;
    }

    this.resumeOnce();

    return { probe: this.probe.shown(), features, scheduleSetting: schedule, folderSetting: folder, action: this.action, working: this.working, restore: this.restoreState };
  }

  /** The first time the block is shown (never at activation): a restore that went on without this window is picked up, and an end nobody was told of is told. */
  private resumeOnce(): void {
    if (!this.resumed) {
      this.resumed = true;
      this.resume();
    }
  }

  pause(): void {
    this.probe.pause();
  }

  dispose(): void {
    this.closing = true;
    clearTimeout(this.later);
    this.probe.pause();
  }

  /**
   * The setting changed (a schedule choice, a folder): the next render reads the status again — and once more a moment later, because the settings file the server reads is written a moment after the
   * setting is saved, and a read that beat it would draw the old word until the answer went stale.
   */
  /** A setting was saved: only the two backup ones move this block. */
  keySaved(key: string): void {
    if (key === 'backupSchedule' || key === 'backupDirectory') {
      this.settingChanged();
    }
  }

  settingChanged(): void {
    this.probe.forget();
    this.deps.render();
    clearTimeout(this.later);
    this.later = setTimeout(() => { this.probe.forget(); this.deps.render(); }, SETTINGS_FILE_LAG_MS);
  }

  /** Back up now: the answer of `--backup --detach`. */
  backupNow(): Promise<void> {
    return this.press('Starting a backup…', () => backupNow(this.ports()));
  }

  chooseFolder(offer?: BackupOffer): Promise<void> {
    return this.press('Choosing the folder…', () => chooseFolder(this.ports(), this.deps.currentFolder(), offer));
  }

  startSeries(allowSameVolume: boolean): Promise<void> {
    return this.press('Making the backup series…', () => startSeries(this.ports(), allowSameVolume));
  }

  adoptSeries(): Promise<void> {
    return this.press('Continuing the series…', () => adoptSeries(this.ports()));
  }

  /** Restore a backup…: from the home the status names, or one the person picks when there is none. One restore at a time: a restore that is still running is said, not raced. */
  async restore(): Promise<void> {
    await this.refreshRestore();
    const state = this.restoreState;
    if (state.kind === 'running') {
      this.action = { tone: 'problem', text: `A restore into ${state.target} is still running. Wait for it to end, then restore again.` };
      this.deps.render();

      return;
    }
    await this.press('Restoring…', () => restoreBackup(this.ports(), this.shownHome()));
    this.resume();
  }

  private statusFile(): string {
    return join(this.deps.storage.fsPath, RESTORE_STATUS_FILE);
  }

  private async readStatusFile(): Promise<string | undefined> {
    try {
      return await readFile(this.statusFile(), 'utf8');
    } catch (error: unknown) {
      if ((error as NodeJS.ErrnoException).code === 'ENOENT') {
        return undefined;
      }
      throw error;
    }
  }

  private setRestore(status: RestoreStatus): void {
    const changed = JSON.stringify(status) !== JSON.stringify(this.restoreState);
    this.restoreState = status;
    if (changed) {
      this.deps.render();
    }
  }

  private async refreshRestore(): Promise<void> {
    try {
      this.setRestore(parseRestoreStatus(await this.readStatusFile(), Date.now()));
    } catch (error: unknown) {
      this.setRestore({ kind: 'unreadable', why: String(error) });
    }
  }

  /** Reads the durable status once: a live restore is followed in a progress notification, an end nobody was told of is announced. Never awaited by a render. */
  private resume(): void {
    this.resuming().then(undefined, (error: unknown) => console.warn(`ConnectOtherAIs: the restore status could not be followed: ${String(error)}`));
  }

  private async resuming(): Promise<void> {
    await this.refreshRestore();
    if (this.restoreState.kind === 'running') {
      await this.follow();
    } else if (isTerminal(this.restoreState)) {
      await this.announce(this.restoreState);
    }
  }

  /** Follows the file inside a progress notification until the restore ends, then says how it ended — outside the block too, through the notice funnel. */
  private async follow(): Promise<void> {
    if (this.following) {
      return;
    }
    this.following = true;
    try {
      const ended = await vscode.window.withProgress(
        { location: vscode.ProgressLocation.Notification, title: 'Restoring a backup…' },
        (progress) => followRestore({
          read: () => this.readStatusFile(),
          now: Date.now,
          sleep: (ms) => new Promise((resolve) => { setTimeout(resolve, ms); }),
          seen: (status) => { this.setRestore(status); progress.report({ message: restoreProgressText(status) }); },
          stopped: () => this.closing,
        }),
      );
      this.setRestore(ended);
      await this.announce(ended);
    } finally {
      this.following = false;
    }
  }

  /** Tells the person how a restore ended, once: the mark of what was told is kept in the global state, so a reload reads the result back without telling it twice. */
  private async announce(status: RestoreStatus): Promise<void> {
    if (!yetToTell(status, this.deps.context.globalState.get<string>(RESTORE_TOLD))) {
      return;
    }
    await this.deps.context.globalState.update(RESTORE_TOLD, endedMark(status));
    raise(status);
  }

  private shownHome(): string {
    const shown = this.probe.shown();

    return shown.kind === 'status' ? shown.status.home : '';
  }

  /**
   * One press: the block says what is being done (and disables its buttons) while the spawn runs, then keeps what it answered. A flow that throws is said in the block, never lost: a press that
   * answered nothing is the failure nobody can account for.
   */
  private async press(working: string, flow: () => Promise<BackupActionShown | undefined>): Promise<void> {
    if (this.working !== '') {
      return;
    }
    this.working = working;
    this.deps.render();
    try {
      this.action = (await flow()) ?? this.action;
    } catch (error: unknown) {
      this.action = unfinished(error);
    } finally {
      this.working = '';
      this.probe.forget();
      this.deps.render();
    }
  }

  private executable(): string {
    return serverPath(this.deps.storage)?.fsPath ?? '';
  }

  private ports(): BackupPorts {
    const executable = this.executable();

    return {
      executable: () => executable,
      run: (args, capMs) => serverRun(executable)(args, capMs),
      dataDirectory: () => coaiDataDir(),
      within: isInside,
      pickFolder: (title, start) => this.pick(title, start),
      saveFolder: (folder) => this.save(folder),
      pickPoint: (points) => pickPoint(points),
      pause: (ms) => new Promise((resolve) => { setTimeout(resolve, ms); }),
      changed: this.deps.render,
      restoreStatusFile: () => this.statusFile(),
    };
  }

  private async pick(title: string, start: string): Promise<string | undefined> {
    const chosen = await askPerson(() => vscode.window.showOpenDialog({
      canSelectFolders: true, canSelectFiles: false, canSelectMany: false, title, openLabel: 'Choose this folder',
      ...(start === '' ? {} : { defaultUri: vscode.Uri.file(start) }),
    }));

    return chosen?.[0]?.fsPath;
  }

  /** The one writer of `coai.*` settings; a refusal is reported by the reload offer and then thrown on, so the flow stops where the folder was not saved. */
  private async save(folder: string): Promise<void> {
    try {
      await saveSetting(this.deps.context, vscode.workspace.getConfiguration('coai'), 'backupDirectory', folder);
    } catch (error: unknown) {
      reportRefusal(this.deps.context, 'backupDirectory', error);
      throw error;
    }
  }
}

/** The notice of a restore that ended: its outcome, or its failure (a restore that was interrupted is one). */
function raise(status: RestoreStatus): void {
  const words = restoreEndText(status, (files, bytes) => `${filesText(files)} files, ${bytesText(bytes)}.`);
  if (words === undefined || !('target' in status)) {
    return;
  }
  if (status.kind === 'done') {
    void notify({ as: 'information', class: 'outcome', source: 'backupRestore', code: 'restore-finished', subject: status.target, ...words });

    return;
  }
  void notify({ as: 'warning', class: 'failure', source: 'backupRestore', code: 'restore-did-not-finish', subject: status.target, ...words });
}

/** A flow that threw, said in the block: a press that answered nothing is the failure nobody can account for. */
function unfinished(error: unknown): BackupActionShown {
  return { tone: 'problem', text: `The press did not finish: ${error instanceof Error ? error.message : String(error)}` };
}

async function pickPoint(points: readonly RestorePoint[]): Promise<RestorePoint | undefined> {
  const picked = await askPerson(() => vscode.window.showQuickPick(
    points.map((point) => ({ label: whenText(point.startedUtc), description: `${filesText(point.files)} files, ${bytesText(point.bytes)}`, point })),
    { title: 'Choose the restore point', placeHolder: 'Newest first' },
  ));

  return picked?.point;
}
