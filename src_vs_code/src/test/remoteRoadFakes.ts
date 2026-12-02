import '../../scripts/inRunFolder.cjs';
import { PickRow, Picked, RemoteAnswer, RoadSeams } from '../remoteRead';
import type { HostAnswer } from '../remoteHosts';
import type { PermissionAsked, SessionAnswer } from '../remotePermission';
import { Backing, FakeDisk, KEY, windowOver } from './hostsFakes';
import { RemoteCall, TAIL_MAX, operandsOf } from '../remoteScript';
import { RemoteRun } from '../remoteSsh';

/** The fakes of the remote road (E2.S3): frames as `REMOTE_SCRIPT` prints them, a fake `run` that answers with them, and a world of windows over fake stores. Shared by `remoteRead.test.ts` and `remoteReadCut.test.ts`. */
export const H = 'ai1-dev2';
export const S = 'small-tasks';
export const NAME = `Creds: ${H} / ${S}`;
export const ID = '0b2e6a52-1f6c-4d0e-8a43-1c9d1d5e7f10';
export const ID2 = '7c1d44b0-2a9e-4c55-9b3e-5f0a8e2d6c21';
export const ID3 = '5e3a9c10-8b2d-4f61-a7c4-0d9e1b2c3a44';
export const KB = '/home/git/knowledge_base';
export const KB_FOLDER = '-home-git-knowledge-base';
export const NOW = '2026-11-11T10:00:00.000Z';

export const answered = (stdout: string): RemoteRun => ({ kind: 'answered', code: 0, stdout });
export const refusedRun = (refusal: string): RemoteRun => ({ kind: 'refused', refusal });
export const frame = (...lines: readonly string[]): string => ['COAI-BEGIN 1', ...lines, 'COAI-END', ''].join('\n');
export const data = (...lines: readonly string[]): string[] => lines.map((line) => `:${line}`);

export const asks = (id: string): string => JSON.stringify({
  type: 'assistant',
  sessionId: 's',
  timestamp: '2026-11-11T09:00:00.000Z',
  message: { content: [{ type: 'tool_use', id, name: 'AskUserQuestion', input: { questions: [{
    header: 'Scope', question: 'How far should this go?', multiSelect: false, options: [{ label: 'All of it', description: 'every part' }, { label: 'Just the first', description: 'and stop' }],
  }] } }] },
});
export const said = (text: string): string => JSON.stringify({ type: 'user', message: { content: text }, origin: { kind: 'human' } });
export const ai = (title: string): string => JSON.stringify({ type: 'ai-title', aiTitle: title });
export const reg = (over: Readonly<Record<string, unknown>>): string => JSON.stringify({ pid: 2000, sessionId: ID, cwd: KB, name: 'kb', status: 'busy', ...over });

export const tailOf = (id: string, folder: string, lines: readonly string[]): string[] =>
  [`COAI-TRANSCRIPT ${id} 1`, 'COAI-FILE 50', ...data(folder), 'COAI-TAIL', ...data(...lines), 'COAI-FILE-END 50'];

/** The registry road's answer: one pane, one claude, its registry file, its transcript. */
export const registryFrame = (lines: readonly string[] = [said('hello')]): string => frame(
  'COAI-PANE 0.0 %1 1000', 'COAI-CLAUDE 0.0 2000 5', 'COAI-REGISTRY 2000 ok', ...data(reg({ procStart: undefined })), ...tailOf(ID, KB_FOLDER, lines),
);
/** The answer to an `id` call about a pane with no `claude` of its own. */
export const idFrame = (id: string, folder: string, lines: readonly string[] = [said('picked')]): string =>
  frame('COAI-PANE 0.0 %1 1000', ...tailOf(id, folder, lines));
/** The registry road over a tail that is over the limit: the first line is the cut part of a line. */
export const cutFrame = (lines: readonly string[]): string => frame(
  'COAI-PANE 0.0 %1 1000', 'COAI-CLAUDE 0.0 2000 5', 'COAI-REGISTRY 2000 ok', ...data(reg({ procStart: undefined })),
  `COAI-TRANSCRIPT ${ID} 1`, `COAI-FILE ${TAIL_MAX + 1}`, ...data(KB_FOLDER), 'COAI-TAIL', ...data('part of a line', ...lines), `COAI-FILE-END ${TAIL_MAX + 1}`,
);
export const goneFrame = (id: string): string => frame('COAI-PANE 0.0 %1 1000', `COAI-TRANSCRIPT ${id} 0`);
export const fallbackFrame = (cwd: string, folders: readonly string[], skipped = 0, more = false): string =>
  frame('COAI-PANE 0.0 %1 1000', 'COAI-CWD', ...data(cwd), 'COAI-FOLDERS', ...data(...folders), `COAI-FOLDERS-END ${skipped} ${more ? 1 : 0}`);

export interface TitleSession { readonly id: string; readonly folder: string; readonly title: string; readonly mtime?: number }
export const titlesFrame = (sessions: readonly TitleSession[], scan = 'all', skipped = false): string => {
  const folders = [...new Set(sessions.map((one) => one.folder))];

  return frame(
    ...folders.flatMap((folder) => [
      `COAI-FOLDER ${folder} ok`,
      ...sessions.filter((one) => one.folder === folder).flatMap((one) => [`COAI-SESSION ${one.id} ${one.mtime ?? 100} 9 rows`, ...data(ai(one.title)), 'COAI-ROWS 0 0']),
    ]),
    ...(skipped ? [`COAI-SESSION ${ID3} - 70000000 skipped`] : []),
    `COAI-SCAN ${sessions.length} ${scan}`,
  );
};

export const candidate = (pane: string, pid: number, id: string, cwd: string, name: string): string[] => [
  `COAI-PANE 0.${pane} %${Number(pane) + 1} ${pid - 1000}`, `COAI-CLAUDE 0.${pane} ${pid} 5`, `COAI-REGISTRY ${pid} ok`, ...data(reg({ pid, sessionId: id, cwd, name, procStart: undefined })),
];
export const twoPanes = (...tail: readonly string[]): string => frame(...candidate('0', 2000, ID, '/home/git/a', 'A'), ...candidate('1', 2001, ID2, '/home/git/b', 'B'), ...tail);
export const onePane = (...tail: readonly string[]): string => frame(...candidate('0', 2000, ID, '/home/git/a', 'A'), 'COAI-PANE 0.1 %2 1001', ...tail);

/** What a fake run is told: the operands it was called with, and how many calls came before. */
export type Script = (operands: readonly string[], calls: number) => RemoteRun;

export interface Options {
  readonly list?: unknown;
  /** What the ONE question answers when the first door asks it; the default is *Not now*. */
  readonly asked?: PermissionAsked;
  /** Whether the permission is given first, through the keeper's `allow()`: the default is yes. */
  readonly permitted?: boolean;
  readonly script?: Script;
  readonly choose?: (rows: readonly PickRow[]) => string | undefined;
  readonly live?: (reads: number) => string | undefined;
  /** The first door waits until a test releases it: the door can take time. */
  readonly holdDoor?: boolean;
  /** Awaited inside the fake run, before its answer: a test saves a "no" or a withdrawal DURING a spawn. */
  readonly during?: (call: number) => Promise<void>;
  /** Awaited inside the pick list, before its answer: a pick can be open for minutes. */
  readonly beforePick?: () => Promise<void>;
  /** `askPermission` throws when it is called: no later door of a press may ask. */
  readonly askThrows?: boolean;
  /** Called with the host at every door, before it answers: a test saves a "no" or a withdrawal here. */
  readonly atDoor?: (host: string, door: number) => Promise<void>;
}

export const yesFor = (host: string): readonly HostAnswer[] => [{ host, answer: 'yes', askedUtc: '2026-11-01T00:00:00.000Z' }];

export function world(options: Options = {}) {
  const backing = new Backing();
  backing.values.set(KEY, 'list' in options ? options.list : yesFor(H));
  const disk = new FakeDisk();
  const win = windowOver(backing, disk);
  /** The permission is given first, as a fixture does, through the keeper's own *Allow*; the door waits for it. */
  const ready: Promise<unknown> | undefined = options.permitted === false ? undefined : win.keeper.allow();
  const w = {
    backing,
    disk,
    keeper: win.keeper,
    view: win.view,
    doors: 0,
    asks: [] as string[],
    runs: [] as (readonly string[])[],
    picks: [] as (readonly PickRow[])[],
    partials: [] as boolean[],
    kept: [] as (Picked | undefined)[],
    reads: 0,
    progress: 0,
    releases: [] as (() => void)[],
  };
  const seams: RoadSeams = {
    store: {
      may: async (host) => {
        await ready;
        w.doors += 1;
        if (options.holdDoor === true && w.doors === 1) {
          await new Promise<void>((resolve) => { w.releases.push(resolve); });
        }
        await options.atDoor?.(host, w.doors);

        return win.keeper.may('session', host) as Promise<SessionAnswer>;
      },
    },
    askPermission: async () => {
      w.asks.push('permission');
      if (options.askThrows === true) {
        throw new Error('a door that is not the first asked the person');
      }

      return options.asked ?? 'not-now';
    },
    liveName: () => { const one = options.live?.(w.reads); w.reads += 1; return options.live === undefined ? NAME : one; },
    run: async (_host, _session, operands) => {
      const calls = w.runs.length;
      w.runs.push(operands);
      await options.during?.(calls);

      return (options.script ?? (() => answered(registryFrame())))(operands, calls);
    },
    pick: async (rows, partial) => { w.picks.push(rows); w.partials.push(partial); await options.beforePick?.(); return options.choose?.(rows); },
    progress: async (_host, work) => { w.progress += 1; return work(); },
    keep: (picked) => { w.kept.push(picked); },
  };

  return { w, seams };
}

export type World = ReturnType<typeof world>;

export const sequence = (...answers: readonly RemoteRun[]): Script => (_operands, calls) => answers[calls] ?? refusedRun('the script ran out of answers');
export const refusal = (answer: { readonly kind: string; readonly refusal?: string }): string => (answer.kind === 'refused' ? (answer.refusal ?? '') : `a ${answer.kind} answer, not a refusal`);
export const linesOf = (answer: RemoteAnswer): readonly string[] => (answer.kind === 'lines' ? answer.lines : []);
export const id = (call: RemoteCall): readonly string[] => operandsOf(call);
export const FALLBACK_FOLDERS = [KB_FOLDER, '-home-git-a', 'C--Users-x'];
