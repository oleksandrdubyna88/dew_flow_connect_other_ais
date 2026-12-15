// The page's side of the conversation with the host (v2 epoch 4 E4 s1 t3; the pages are tabs of the Settings page since research/PLAN_settings_tabs.md). A page does NOT take the editor's API: the Settings
// page already took it (the webview gives it out once per document), and it hands each page the connection of THIS mount — `post`, `onMessage` and `save` — and nothing else. A page never calls
// `acquireVsCodeApi`, `getState` or `setState`; `save` is its one way to keep something across a repaint of the Settings document.

export interface Connection {
  /** Says something to the host; the host acts on it only when it is a message the page's definition lists, with exactly those fields. */
  readonly post: (message: Readonly<Record<string, unknown>>) => void;
  /** Hears what the host posts to this page, and nothing else (the Settings page checks where a message came from before it is handed on). */
  readonly onMessage: (listener: (message: unknown) => void) => void;
  /**
   * Keeps `record` for the next mount of this page in this webview: it is merged into this page's own record of the saved state (a key given again replaces the one before; `null` clears a key),
   * synchronously, before the call returns — so nothing the Settings page does next can lose it.
   */
  readonly save: (record: Readonly<Record<string, unknown>>) => void;
}

/** What a page bundle registers for the Settings page to mount (`window.coaiEmbedded[id]`). */
export interface EmbeddedEntry {
  /** Draws the page into `root`, talks through `connection`, and starts from `saved` (what an earlier mount of this page kept; `undefined` for a first one). */
  readonly mount: (root: HTMLElement, connection: Connection, saved: unknown) => void;
}

/** Puts a page where the Settings page looks for it. A bundle calls this once, at load; it draws nothing and posts nothing. */
export function register(win: Window, id: string, entry: EmbeddedEntry): void {
  const holder = win as unknown as { coaiEmbedded?: Record<string, EmbeddedEntry> };
  holder.coaiEmbedded ??= {};
  holder.coaiEmbedded[id] = entry;
}
