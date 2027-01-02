/**
 * Says that this window changed a prompt file on disk (issue #1291).
 *
 * <p>The Settings page draws the prompt files from what was read last, not from the disk at every paint. So whoever writes or removes one says so here, after the
 * write is done and before the redraw that follows it, and the page's copy is changed the same way. A write that failed says nothing: the file is what it was.</p>
 */

/** One prompt by its id (its file is `prompts/<id>.md`) and the text the file has now, '' when it was removed. */
export interface PromptFileChange {
  readonly id: string;
  readonly text: string;
}

const listeners = new Set<(change: PromptFileChange) => void>();

/** Called on every change; answers how to stop. */
export function onPromptFileChange(listener: (change: PromptFileChange) => void): { readonly dispose: () => void } {
  listeners.add(listener);

  return { dispose: () => { listeners.delete(listener); } };
}

export function sayPromptFileChange(change: PromptFileChange): void {
  for (const listener of listeners) {
    listener(change);
  }
}
