import * as vscode from 'vscode';

import { COUNTS_ARGS, COUNTS_CALL, type CountsAnswer, type GateCounts, gateCountsFrom } from './gateCounts';
import { type MapSettings, type Stop, STOPS } from './gateMapModel';
import { gateMapHtml, mapParts, type MapView } from './gateMapPage';
import { HELP_LANGUAGES, type HelpLanguage } from './helpContent';
import type { LogPlace } from './logPlace';
import { asRecord } from './catalogLaunch';
import { appliedTextControl, pushTextControlsTo } from './textControlsHost';
import { currentTextTone } from './textToneHost';
import { currentUiScale } from './uiScaleHost';
import { webviewNonce } from './webviewNonce';

/**
 * The map of the gates (issue #1274): one page of this window, drawn at once from the settings, and its counts when they land. A setting that
 * changed is drawn with the same card open.
 */
export interface GateMapHost {
  readonly settings: () => MapSettings;
  readonly language: () => HelpLanguage;
  readonly keepLanguage: (language: HelpLanguage) => Promise<void>;
  readonly count: (args: readonly string[], call: typeof COUNTS_CALL) => Promise<CountsAnswer>;
  readonly openSettings: (place: string) => void;
  readonly openLog: (place: LogPlace) => void;
  /** Installs the newest coai-mcp; resolves when that ended. */
  readonly install: () => Promise<void>;
  readonly now: () => number;
}

/** A good count is not asked for again within this time when the page is only shown again. */
const FRESH_MS = 60_000;

let shown: GateMap | undefined;

export function showGateMap(host: GateMapHost): void {
  if (shown === undefined) {
    shown = new GateMap(host, () => { shown = undefined; });
  } else {
    shown.reveal();
  }
}

/** What the open log shows, and nothing when it closed. Another database than before is counted; the same one again is not, for the log says it at every look. */
export function gateMapStoreChanged(token: string): void {
  shown?.storeIs(token);
}

class GateMap {
  private readonly panel: vscode.WebviewPanel;
  private counts: GateCounts = { state: 'counting' };
  private countedAt = Number.NEGATIVE_INFINITY;
  /** The newest count that was asked for: an older answer that lands late is not drawn. */
  private turn = 0;
  private closed = false;
  private installing = false;
  /** The database that the open log showed when it last said so. */
  private inTheLog = '';

  constructor(private readonly host: GateMapHost, closed: () => void) {
    this.panel = vscode.window.createWebviewPanel('coaiGateMap', 'ConnectOtherAIs — Map of the gates', vscode.ViewColumn.Active, { enableScripts: true, retainContextWhenHidden: true, enableFindWidget: true, localResourceRoots: [] });
    const settings = vscode.workspace.onDidChangeConfiguration((change) => { if (change.affectsConfiguration('coai')) { this.draw(); } });
    const text = pushTextControlsTo(this.panel.webview);
    this.panel.webview.onDidReceiveMessage((message: unknown) => { this.heard(message); });
    this.panel.onDidChangeViewState(() => { if (this.panel.visible) { this.seen(); } });
    this.panel.onDidDispose(() => {
      this.closed = true;
      settings.dispose();
      text.dispose();
      closed();
    });
    this.panel.webview.html = gateMapHtml(this.view(), webviewNonce(), { size: currentUiScale(), tone: currentTextTone() });
    void this.count();
  }

  reveal(): void {
    this.panel.reveal();
    this.seen();
  }

  /** A token is the key of a side and the id of its folder; the window's own folder has the key alone. */
  storeIs(token: string): void {
    const known = ['', this.inTheLog, ...this.countedTokens()].includes(token);
    this.inTheLog = token;
    if (!known) {
      void this.count();
    }
  }

  private countedTokens(): readonly string[] {
    return this.counts.state === 'counted' ? [this.counts.store.key, `${this.counts.store.key}#${this.counts.store.id}`] : [];
  }

  private view(): MapView {
    return { ...this.host.settings(), language: this.host.language(), counts: this.counts };
  }

  private draw(): void {
    if (!this.closed) {
      const view = this.view();
      void this.panel.webview.postMessage({ type: 'draw', language: view.language, parts: mapParts(view) });
    }
  }

  /** Shown again: the settings are drawn as they are now, and an old or a failed count is asked for again. */
  private seen(): void {
    this.draw();
    if (this.counts.state !== 'counting' && (this.counts.state !== 'counted' || this.host.now() - this.countedAt >= FRESH_MS)) {
      void this.count();
    }
  }

  private async count(): Promise<void> {
    const turn = ++this.turn;
    this.counts = { state: 'counting' };
    this.draw();
    const counts = await this.host.count(COUNTS_ARGS, { ...COUNTS_CALL, stop: () => this.closed || turn !== this.turn })
      .then(gateCountsFrom, (error: unknown): GateCounts => ({ state: 'unread', why: String(error) }));
    if (turn === this.turn) {
      this.counts = counts;
      this.countedAt = this.host.now();
      this.draw();
    }
  }

  /** A failed install has said so itself. */
  private async install(): Promise<void> {
    if (this.installing) {
      return;
    }
    this.installing = true;
    await this.host.install().catch(() => undefined);
    this.installing = false;
    if (!this.closed) {
      await this.count();
    }
  }

  private heard(message: unknown): void {
    if (appliedTextControl(message, 'map of the gates')) {
      return;
    }
    const { type, stop, language } = asRecord(message);
    this.acts.get(type)?.(type === 'language' ? language : stop);
  }

  /** What each press of the page does. */
  private readonly acts: ReadonlyMap<unknown, (of: unknown) => void> = new Map<unknown, (of: unknown) => void>([
    ['ready', () => { this.draw(); }],
    ['recount', () => { void this.count(); }],
    ['install', () => { void this.install(); }],
    ['language', (language) => { this.choose(language); }],
    ['settings', (stop) => { this.at(stop, (one) => { this.host.openSettings(one.settings); }); }],
    ['log', (stop) => { this.at(stop, (one) => { this.host.openLog({ ...one.log, ...this.storeOfTheCounts() }); }); }],
  ]);

  /** The stop that a press names, when it is one of the map. */
  private at(key: unknown, go: (stop: Stop) => void): void {
    const stop = STOPS.find((one) => one.key === key);
    if (stop !== undefined) {
      go(stop);
    }
  }

  /** The log opens the database whose numbers stood on the card. */
  private storeOfTheCounts(): Pick<LogPlace, 'store'> {
    return this.counts.state === 'counted' ? { store: this.counts.store.key } : {};
  }

  private choose(language: unknown): void {
    const known = HELP_LANGUAGES.find((one) => one === language);
    if (known !== undefined) {
      void this.host.keepLanguage(known);
    }
  }
}
