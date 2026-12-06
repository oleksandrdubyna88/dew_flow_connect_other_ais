// The page's side of the conversation with the host (v2 epoch 4 E4 s1 t3). A page calls `connect` once: it takes the editor's API, keeps `{ page: <id> }` as the page's state
// (the editor hands that state to the `coaiPage` serializer after a reload, which is how a restored tab finds its page) and hands back the two things a page does.

export interface Connection {
  /** Says something to the host; the host acts on it only when it is a message the page's definition lists, with exactly those fields. */
  readonly post: (message: Readonly<Record<string, unknown>>) => void;
  /** Hears what the host posts, and nothing else (see `connect`). */
  readonly onMessage: (listener: (message: unknown) => void) => void;
}

/** The id the host put on the body (`data-page`), or `''` when there is none. */
export function pageIdOf(doc: Document): string {
  return doc.querySelector('body')?.getAttribute('data-page') ?? '';
}

/** True when a message's source can be the editor's outer frame: this page's origin is a real one (every frame of the opaque origin `'null'` shares it), and the source exists and is not this window. */
function isOuterFrame(win: Window, source: MessageEventSource | null): boolean {
  return win.origin !== 'null' && source !== null && source !== win;
}

/**
 * What a genuine message from the extension host looks like INSIDE a webview, read from the editor's own webview host page (`vscode/out/vs/workbench/contrib/webview/browser/pre/index.html`,
 * as installed here, 1.149.0). The page is the content frame of a two-frame arrangement: an outer frame the editor owns and, inside it, the frame that holds this page
 * (sandboxed with `allow-same-origin`, and loaded from `fake.html` on the OUTER frame's origin). The extension host's `webview.postMessage` goes to the outer frame, which forwards it with
 * `contentWindow.postMessage(message, window.origin, transfer)`. So, in this page:
 * <ul>
 * <li>`event.origin` is the origin of the outer frame, which is this page's own origin (`win.origin`): a per-webview origin such as `https://<uuid>.vscode-cdn.net` (older desktop builds: `vscode-webview://<uuid>`);</li>
 * <li>`event.source` is the outer frame's window, never `null` and never this window. It cannot be compared with `window.parent`: the editor's injected script sets `window.parent = window`
 * (and `top`, `frameElement`) so a page cannot reach the outer frame, which is why the check below is "not this window" and not "is the parent".</li>
 * </ul>
 * A message from any other origin, one with no source, one this window sent to itself and one heard in a frame whose origin is the opaque `'null'` (where every opaque frame has the
 * same origin) is not the host's, and the listener never hears it.
 */
export function connect(win: Window, doc: Document): Connection {
  const api = acquireVsCodeApi();
  api.setState({ page: pageIdOf(doc) });

  return {
    post: (message) => { api.postMessage(message); },
    onMessage: (listener) => {
      win.addEventListener('message', (event) => {
        if (event.origin !== win.origin || !isOuterFrame(win, event.source)) {
          return;
        }
        listener(event.data);
      });
    },
  };
}
