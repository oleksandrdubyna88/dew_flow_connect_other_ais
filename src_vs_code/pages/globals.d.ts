// What the webview gives a page: the one function that hands out the editor's side of the conversation. It may be called ONCE per page load.
interface VsCodeApi {
  postMessage(message: unknown): void;
  setState(state: unknown): void;
  getState(): unknown;
}

declare function acquireVsCodeApi(): VsCodeApi;
