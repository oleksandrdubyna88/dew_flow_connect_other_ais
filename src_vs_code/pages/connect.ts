// The page's side of the conversation with the host (v2 epoch 4 E4 s1 t3). A page calls `connect` once: it takes the editor's API, keeps `{ page: <id> }` as the page's state
// (the editor hands that state to the `coaiPage` serializer after a reload, which is how a restored tab finds its page) and hands back the two things a page does.

export interface Connection {
  /** Says something to the host; the host acts on it only when it is a message the page's definition lists, with exactly those fields. */
  readonly post: (message: Readonly<Record<string, unknown>>) => void;
  /** Hears what the host posts. */
  readonly onMessage: (listener: (message: unknown) => void) => void;
}

/** The id the host put on the body (`data-page`), or `''` when there is none. */
export function pageIdOf(doc: Document): string {
  return doc.querySelector('body')?.getAttribute('data-page') ?? '';
}

export function connect(win: Window, doc: Document): Connection {
  const api = acquireVsCodeApi();
  api.setState({ page: pageIdOf(doc) });

  return {
    post: (message) => { api.postMessage(message); },
    onMessage: (listener) => { win.addEventListener('message', (event) => { listener(event.data); }); },
  };
}
