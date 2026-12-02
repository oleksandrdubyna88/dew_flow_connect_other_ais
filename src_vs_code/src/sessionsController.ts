import type { CredsMcpClient } from './credsMcpClient';
import type { CredsOutcome } from './credsMcpWire';
import { buildSessionsTree } from './sessionsTree';
import { viewItems, type Load, type ViewItem } from './sessionsView';

/**
 * What the view of the saved sessions reads and when (epoch 4 E2, story s2, task t3).
 *
 * <p>Opening the view is ONE `creds_folders` call and ONE `creds_list` call, made together, and no ssh connection; what they answered
 * is kept until a refresh. A refresh forgets it and asks the view to read again. A change of the open terminals builds the tree again
 * from what was kept and calls creds no more. A call that failed is a sentence in the view, never an empty tree.</p>
 *
 * <p>The client and the list of open terminals are given, so a test hands in a client of its own (a fake creds MCP child) and a fixed list.</p>
 */

/** What the controller needs of the editor: the names of the terminals that are open in this window. */
export interface SessionsHost {
  readonly terminalNames: () => readonly string[];
}

interface Kept {
  readonly entries: unknown;
  readonly folders: unknown;
  readonly foldersNote: string;
}

type Read = { readonly kind: 'ok'; readonly kept: Kept } | { readonly kind: 'failed'; readonly load: Load };

/** The sentence of an outcome that is not a body: a failure's own sentence, or the error and hint of a refusal. */
function problemOf(outcome: Exclude<CredsOutcome, { readonly kind: 'ok' }>): { readonly sentence: string; readonly hint: string } {
  return outcome.kind === 'refused' ? { sentence: outcome.error, hint: outcome.hint } : { sentence: outcome.sentence, hint: '' };
}

/** A problem as one text: the sentence, then the hint when there is one. */
const joined = (problem: { readonly sentence: string; readonly hint: string }): string => (problem.hint === '' ? problem.sentence : `${problem.sentence} ${problem.hint}`);

export class SessionsController {
  private loading: Promise<Read> | undefined;

  public constructor(
    private readonly client: Pick<CredsMcpClient, 'call' | 'waiting'>,
    private readonly host: SessionsHost,
    private readonly changed: () => void,
  ) {}

  /** The rows of the view. The first call reads; the next calls answer what was read, until {@link refresh}. */
  public async items(): Promise<readonly ViewItem[]> {
    this.loading ??= this.read();
    const read = await this.loading;

    return read.kind === 'failed' ? viewItems(this.client.waiting(), read.load) : this.render(read.kept);
  }

  /** Forgets what was read and asks the view to read again. */
  public refresh(): void {
    this.loading = undefined;
    this.changed();
  }

  /** The open terminals changed: the states are read again from the editor, creds is not asked. */
  public terminalsChanged(): void {
    this.changed();
  }

  private render(kept: Kept): readonly ViewItem[] {
    const tree = buildSessionsTree({ entries: kept.entries, folders: kept.folders, openTerminals: this.host.terminalNames() });

    return viewItems(this.client.waiting(), { kind: 'ready', tree, foldersNote: kept.foldersNote });
  }

  private async read(): Promise<Read> {
    const [folders, entries] = await Promise.all([this.client.call('creds_folders').result, this.client.call('creds_list').result]);
    if (entries.kind !== 'ok') {
      return { kind: 'failed', load: { kind: 'failed', ...problemOf(entries) } };
    }
    const foldersNote = folders.kind === 'ok' ? '' : `The folders could not be read, so sessions are grouped by host entry only. ${joined(problemOf(folders))}`;

    return { kind: 'ok', kept: { entries: entries.body, folders: folders.kind === 'ok' ? folders.body : undefined, foldersNote } };
  }
}
