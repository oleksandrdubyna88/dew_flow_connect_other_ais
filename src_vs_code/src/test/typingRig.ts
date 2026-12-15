import { catalogHtml, catalogKey } from '../catalogPage';
import type { ModelPreset, PromptPreset } from '../chatPresets';
import { presetEdit, presetSettlesAs, type PresetCommand } from '../chatPresetsMessages';
import type { ChatSettings } from '../chatSettings';
import type { PanelState } from '../panelView';
import { settledWrites, type SettledWrites } from '../settledWrites';
import { SurfaceSlot, type SurfaceView } from '../surfaceSlot';
import { bubbled, pageTree, selectorsOf, type PageNode } from './pageTree';
import { runPageHtml, type Page } from './pageScriptHarness';
import { PageClock, panelState } from './panelPageHarness';

/**
 * A Settings page, its slot and its write queue on ONE clock — what the person in front of the page lives in.
 *
 * <p>The host (`panelProvider.ts`) imports `vscode`, so no test can start it; what it DECIDES is in `SurfaceSlot`,
 * `settledWrites` and the page's own script, and those are the real ones here. What this rig adds is only the glue the
 * provider adds: the page's messages go where `receive` sends them, a settled write ends in a render like the
 * configuration listener's, and a paint that lands replaces the document, as `webview.html = …` does.</p>
 *
 * <p>The person types into the Chat tab's first prompt preset: a large box whose text is the saved preset, written by the
 * host 300 ms after the last key (`chatPresetsHost.ts`).</p>
 */

const prompt = (id: string, name: string, text: string, main = false): PromptPreset => ({ id, name, text, main });

const MODELS: readonly ModelPreset[] = [];

/** The first prompt's id — the box every scenario types into. */
export const PROMPT_ID = 'p1';

/** The Chat tab, drawn from the text the host holds. */
function chatState(texts: Readonly<Record<string, string>>): PanelState {
  const chat: ChatSettings = {
    prompt: 'Explain', promptChoice: '', models: MODELS, conflicts: [], unreadable: [], language: 'en', autoSend: 'keyboard', model: '', modelName: '',
    prompts: [prompt('p1', 'Explain', texts['p1'] ?? '', true), prompt('p2', 'Review', texts['p2'] ?? '')],
  };

  return { ...panelState('reviewers'), chat, roles: { rows: [], texts: {}, serverVersion: '', perSide: false, stranded: [] } };
}

const AT_LOAD = ['[data-setting]', '[data-prompt]', '[data-command]', '[data-tab]', '[data-pane]'];

/** The selector the page's script asks for to find every text control. */
const TEXT_CONTROLS = 'textarea, input';

/** What a view of the rig is: the document it holds, replaced each time the slot paints. */
class RigView implements SurfaceView {
  visible = true;
  readonly webview: SurfaceView['webview'];
  readonly sent: unknown[] = [];

  constructor(load: (html: string) => void, deliver: (message: unknown) => void) {
    this.webview = {
      get html(): string { return ''; },
      set html(html: string) { load(html); },
      postMessage: (message: unknown): Thenable<boolean> => { this.sent.push(message); deliver(message); return Promise.resolve(true); },
    };
  }
}

/** Lets what is waiting on a promise run — the clock moves in small steps and the host's awaits catch up after each. */
const tick = (): Promise<void> => new Promise((resolve) => { setImmediate(resolve); });

export class TypingRig {
  readonly clock = new PageClock();
  /** What the host has saved, by prompt id. */
  saved: Readonly<Record<string, string>> = { p1: 'The prompt.', p2: 'Another.' };
  /** What a render read the moment it began — it paints this, however long the reads that follow it take. */
  readonly paints: string[] = [];
  /** How long a render's reads take (probes, files): the time in which the person goes on typing. */
  renderTakes = 100;
  /** The page does not answer a question: it is busy, not gone. */
  silence = false;
  private page: Page;
  private tree: PageNode;
  private heard = 0;
  private readonly view: RigView;
  readonly slot: SurfaceSlot<RigView>;
  private readonly writes: SettledWrites<PresetCommand>;

  constructor() {
    // A slot reads time 0 as "nobody is editing", as a real clock never says it.
    this.clock.advance(1_000);
    this.slot = new SurfaceSlot<RigView>(() => this.clock.time, {
      timers: { set: (run, ms) => this.clock.setTimeout(run, ms), clear: (timer) => { this.clock.clearTimeout(timer as number); } },
      onCleared: () => { void this.render(); },
    });
    this.view = new RigView((html) => { this.load(html); }, (message) => { if (!this.silence) { this.page.message(message); } });
    this.writes = settledWrites<PresetCommand>({
      apply: (command) => { this.store(command); return Promise.resolve(false); },
      // A text edit asks for no redraw; the configuration listener's own render is what follows the write.
      render: () => undefined,
      report: () => undefined,
      fieldOf: presetSettlesAs,
      setTimer: (run, ms) => this.clock.setTimeout(run, ms),
      clearTimer: (timer) => { this.clock.clearTimeout(timer as number); },
    });
    const first = this.build();
    this.page = this.start(first);
    this.tree = pageTree(first);
    this.slot.attach(this.view);
    this.slot.paint(this.key(), () => first);
    this.pump();
  }

  /** The box the person types in. */
  get box(): PageNode {
    return this.tree.one((node) => node.tagName === 'TEXTAREA' && node.dataset.chpField === 'text' && node.parent?.dataset.chpId === PROMPT_ID, 'the first prompt box');
  }

  /** What the page now shows in the box. */
  get shown(): string {
    return this.box.value;
  }

  /** What the page shows in the box of another preset. */
  shownOf(id: string): string {
    return this.tree.one((node) => node.tagName === 'TEXTAREA' && node.dataset.chpField === 'text' && node.parent?.dataset.chpId === id, `the box of ${id}`).value;
  }

  /** The person leaves the box — for nothing in particular: the next thing they touch is not a text control. */
  blur(): void {
    bubbled(this.page, 'focusout', this.box);
    this.pump();
  }

  /** Somebody else — another window, the settings file — changes a preset; the configuration listener's render follows. */
  external(id: string, text: string): void {
    this.saved = { ...this.saved, [id]: text };
    void this.render();
  }

  /** Every message the page has posted so far. */
  get posted(): readonly Record<string, unknown>[] {
    return this.page.posted;
  }

  private key(): string {
    return catalogKey(chatState(this.saved));
  }

  private build(): string {
    return catalogHtml({ ...chatState(this.saved), focus: this.slot.focus() }, 'test-nonce', 'chat');
  }

  private start(html: string): Page {
    const tree = pageTree(html);
    this.tree = tree;
    const texts = tree.find((node) => node.tagName === 'TEXTAREA' || node.tagName === 'INPUT');
    const page = runPageHtml(html, { ...selectorsOf(tree, AT_LOAD), [TEXT_CONTROLS]: texts }, this.clock, { value: undefined });
    this.heard = 0;

    return page;
  }

  private load(html: string): void {
    this.page = this.start(html);
  }

  private store(command: PresetCommand): void {
    if (command.kind === 'edit' && command.field === 'text') {
      this.saved = { ...this.saved, [command.id]: String(command.value) };
      void this.render();
    }
  }

  /** Hands the host what the page has posted since, where the provider's `receive` would send it. */
  pump(): void {
    while (this.heard < this.page.posted.length) {
      const message = this.page.posted[this.heard]!;
      this.heard += 1;
      this.receive(message);
    }
  }

  private receive(message: Record<string, unknown>): void {
    if (message['type'] === 'focus') {
      const ended = this.slot.edited(message['editing'] === true, String(message['id'] ?? ''), Number(message['start']), Number(message['end']));
      if (ended) {
        void this.writes.flush().then(() => this.render());
      }
    } else if (message['type'] === 'typing') {
      this.slot.typed(String(message['id'] ?? ''), Number(message['start']), Number(message['end']));
    } else if (message['type'] === 'repaintAnswer') {
      this.slot.answered(Number(message['n']), message['busy'] !== false);
    } else if (message['type'] === 'chatPresets') {
      void this.writes.queue(presetEdit(message['edit']));
    }
  }

  /** One render: the state is read now, the reads take a while, and then whatever the slot allows is painted. */
  async render(): Promise<void> {
    // Every paint waits for what is settling first (`PanelProvider.renderNow`), and reads the settings after.
    await this.writes.settleForPaint();
    const state = this.saved;
    this.paints.push(state['p1'] ?? '');
    await new Promise<void>((resolve) => { this.clock.setTimeout(resolve, this.renderTakes); });
    const html = (): string => catalogHtml({ ...chatState(state), focus: this.slot.focus() }, 'test-nonce', 'chat');
    this.slot.paint(catalogKey(chatState(state)), html);
    this.pump();
  }

  /** The person puts the caret in the box. */
  focusBox(): void {
    this.box.focus();
    bubbled(this.page, 'focusin', this.box);
    this.pump();
  }

  /** The person types more at the end of whatever the box shows NOW — over a rolled-back text if that is what it shows. */
  type(more: string): void {
    const box = this.box;
    box.value += more;
    bubbled(this.page, 'input', box);
    this.pump();
  }

  /** Time passes as the person sits there: the clock moves on in small steps and the host's awaits keep up. */
  async wait(ms: number): Promise<void> {
    for (let left = ms; left > 0; left -= 50) {
      this.clock.advance(Math.min(50, left));
      this.pump();
      await tick();
      this.pump();
    }
  }
}
