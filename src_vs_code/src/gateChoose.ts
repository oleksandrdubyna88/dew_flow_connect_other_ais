/** One click on a gate file as `coai-mcp` is asked for it, and what each of its answers means for the person. */
import { EX_UNKNOWN_MODE, type GateRow } from './gatesList';

/** What the host answers after a click: the sentence to show, and whether the choice is over (recorded or stale). */
export interface GateChooseResult {
  readonly type: 'result';
  readonly done: boolean;
  readonly sentence: string;
  /** The server recorded this very choice: the panel is drawn again with it. */
  readonly recorded?: true;
  /** Words of the panel that say it better than the sentence, in the person's language (`gatePanelWords.ts`). */
  readonly say?: 'oldServer' | 'notKnown';
}

/** The arguments of one click: the file, its hash, the choice, and the note through a file (never an argument). */
export function chooseArgs(row: GateRow, choice: string, noteFile: string): string[] {
  return ['--gate-choose', '--file', row.fileId, '--sha256', row.sha256, '--choice', choice, '--note-file', noteFile];
}

/** The server's own sentence, when it printed one. */
const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null;
const sentenceIn = (parsed: unknown): unknown => (isObject(parsed) ? parsed['sentence'] : undefined);

function serverSentence(output: string): string {
  try {
    const sentence = sentenceIn(JSON.parse(output));
    return typeof sentence === 'string' ? sentence : '';
  } catch {
    return '';
  }
}

/** Per known exit: whether the choice is over, and what to say when the server said nothing. */
const CHOOSE_EXITS: Readonly<Record<number, { readonly done: boolean; readonly otherwise: string; readonly own?: true; readonly more?: { readonly recorded: true } }>> = {
  0: { done: true, otherwise: 'Recorded. The agent continues.', more: { recorded: true } },
  75: { done: true, otherwise: 'This file is no longer current.' },
  65: { done: false, otherwise: 'The choice was refused.' },
  74: { done: false, otherwise: 'The choice could not be written. Nothing was recorded.' },
  [EX_UNKNOWN_MODE]: { done: true, otherwise: 'This coai-mcp cannot record a choice. Update coai-mcp, then open the file again.', own: true },
};

/** An exit `--gate-choose` does not name: nothing was recorded, and the person may try again. */
const unknownExit = (code: number): GateChooseResult =>
  ({ type: 'result', done: false, sentence: code < 0 ? 'coai-mcp did not answer. Try again.' : `coai-mcp did not record the choice (exit ${code}).` });

/** What `--gate-choose` answered, for the person: 0 recorded, 75 stale, 65 a bad request, 64 an older server. */
export function chooseResult(code: number, output: string): GateChooseResult {
  const known = CHOOSE_EXITS[code];
  if (known === undefined) {
    return unknownExit(code);
  }
  const said = known.own ? '' : serverSentence(output);
  return { type: 'result', done: known.done, sentence: said || known.otherwise, ...known.more };
}
