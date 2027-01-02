/**
 * The page of a gate file that a panel frames, with the hashes of its own two scripts (issue #1305).
 *
 * <p>`gate.html` is built by the process of the session that shows the file, and that one lives on after an update. So the page of a file that waits for a choice is asked of the INSTALLED `coai-mcp` of the
 * file's side (`--gate-draw`), which draws it in the look of its version and writes nothing. Any other file, and a server that cannot draw, gives the page as it is stored.</p>
 *
 * <p>The hashes travel with the page: a drawn page brings its own, a stored one has those of its `meta.json`, which the list gives. The CSP of the panel lets exactly these scripts run, so a drawn page under
 * the hashes of the stored one would be dead.</p>
 */
import { readFile } from 'node:fs/promises';
import { type GateRow, SCRIPT_HASH } from './gatesList';

export interface GatePageShown {
  readonly html: string;
  readonly pageScriptHash: string;
  readonly frameScriptHash: string;
}

/** The page, or why there is none: the sentence for the person. */
export type GatePageRead = GatePageShown | { readonly why: string };

/** The words that ask for the page of a file: as this server draws it, or as it is stored. */
export const pageArgs = (mode: '--gate-draw' | '--gate-page', row: GateRow): string[] => [mode, '--file', row.fileId, '--sha256', row.sha256];

/** The file changed after the list was read: another page would be shown under the old row, so none is. */
export const EX_STALE = 75;
export const CHANGED = 'it changed since the list was read; look for gate files again';

/** Whether the server of this file draws it: only one that waits, and only a server that says so. Another mode than it knows would cost a second call, and through CredsForDevs a second question. */
export const isDrawn = (row: GateRow): boolean => row.drawsPages === true && (row.state === 'waiting' || row.state === 'picking');

/** The stored page under the hashes that its `meta.json` says, which the list has. */
export const storedPage = (row: GateRow, html: string): GatePageShown => ({ html, pageScriptHash: row.pageScriptHash, frameScriptHash: row.frameScriptHash });

/** What was read as the stored page. An empty one is none: the panel would offer the choice beside nothing. */
export const readStored = (row: GateRow, html: string): GatePageRead => (html.trim() === '' ? { why: 'the stored page is empty' } : storedPage(row, html));

const isPage = (said: unknown): said is GatePageShown => {
  const { html, pageScriptHash, frameScriptHash } = Object(said) as Record<string, unknown>;

  return typeof html === 'string' && html !== '' && [pageScriptHash, frameScriptHash].every((hash) => typeof hash === 'string' && SCRIPT_HASH.test(hash));
};

/** What `--gate-draw` printed, or nothing when it is no page with two hashes. */
export function drawnPage({ code, output }: { readonly code: number; readonly output: string }): GatePageShown | undefined {
  try {
    const said: unknown = code === 0 ? JSON.parse(output) : undefined;

    return isPage(said) ? said : undefined;
  } catch {
    return undefined;
  }
}

/** How long the own server may take: the list that offered the file came from the same program moments ago, so it is not its first start. */
const DRAW_MS = 3_000;

type Run = (args: readonly string[], ms: number) => Promise<{ readonly code: number; readonly output: string }>;

const fromDisk = (row: GateRow): Promise<GatePageRead> =>
  readFile(row.path, 'utf8').then((html) => readStored(row, html), (error: unknown) => ({ why: String(error) }));

async function asked(row: GateRow, run: Run): Promise<GatePageRead> {
  const answer = await run(pageArgs('--gate-draw', row), DRAW_MS).catch(() => ({ code: -1, output: '' }));

  return answer.code === EX_STALE ? { why: CHANGED } : drawnPage(answer) ?? fromDisk(row);
}

/** The page of a file of this window's own side. Without a program to ask, or when it does not answer with a page, the stored one. */
export const ownPage = (row: GateRow, run: Run | undefined): Promise<GatePageRead> => (run !== undefined && isDrawn(row) ? asked(row, run) : fromDisk(row));
