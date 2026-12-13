import * as vscode from 'vscode';

import { type BackupPorts, adoptSeries, backupNow, chooseFolder, restoreBackup, startSeries } from './backupFlows';
import { BACKUP_READ_CAP_MS, BackupProbe } from './backupProbe';
import type { RestorePoint } from './backupStatus';
import { type BackupActionShown, type BackupViewInput, bytesText, whenText } from './backupView';
import { isInside } from './dataCommands';
import type { BackupOffer } from './dataMove';
import { coaiDataDir } from './dataDir';
import { serverPath } from './installer';
import { askPerson } from './personWait';
import { serverRun } from './roundsDbRead';
import { reportRefusal, saveSetting } from './sideConfig';

/**
 * The Backup block's host half — probe, last answer, and the presses — composed with `vscode` (E4.S2 and E4.S3 of `todo/PLAN_data_folder_backup.md`).
 *
 * <p>Wiring only, like `consultantHealthPanel.ts`: every decision is in a module a test reaches — `backupProbe.ts` (never awaited by a render, polled only while a run is live and the block is showing),
 * `backupFlows.ts` (each press over fake ports), `backupView.ts` (what each state says). What is here is the ports: the spawn through `serverRun` (the door that carries this window's data folder), the
 * folder picker, the quick pick, the save of the setting through the one writer of `coai.*` settings, and the toast of a refusal.</p>
 *
 * <p>Started by the first {@link stateWhile} that is SHOWING — the Settings tab visible with Setup › MCP server chosen — and paused by any render that is not: a window that is not showing the block spawns
 * nothing. Nothing here runs at activation (the start budget, D6 and E4.S5).</p>
 */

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

    return { probe: this.probe.shown(), features, scheduleSetting: schedule, folderSetting: folder, action: this.action, working: this.working };
  }

  pause(): void {
    this.probe.pause();
  }

  dispose(): void {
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

  /** Restore a backup…: from the home the status names, or one the person picks when there is none. */
  restore(): Promise<void> {
    return this.press('Restoring…', () => restoreBackup(this.ports(), this.shownHome()));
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

/** A flow that threw, said in the block: a press that answered nothing is the failure nobody can account for. */
function unfinished(error: unknown): BackupActionShown {
  return { tone: 'problem', text: `The press did not finish: ${error instanceof Error ? error.message : String(error)}` };
}

async function pickPoint(points: readonly RestorePoint[]): Promise<RestorePoint | undefined> {
  const picked = await askPerson(() => vscode.window.showQuickPick(
    points.map((point) => ({ label: whenText(point.startedUtc), description: `${point.files} files, ${bytesText(point.bytes)}`, point })),
    { title: 'Choose the restore point', placeHolder: 'Newest first' },
  ));

  return picked?.point;
}
