import type { Clock } from './credsMcpSession';
import type { CreateInput, SessionTarget } from './sessionCommands';
import { isLocalId } from './sessionLocalId';
import { isClaudeSessionId, isSessionFolder, isSessionNameOfRecord, type SavedRecord, type SavedRecords } from './sessionRecords';
import { isRunning, shellOn, type LocalDeps } from './sessionsLocal';

/**
 * Which Claude runs in a LOCAL tmux session (issue #1233): its session id and its folder, so that the record of the session holds the conversation that is really there, and never an id that coai made for a
 * session that was only attached. It is read before an adopt, a create, an attach and a resume, and every minute while a terminal of the session is open ({@link LocalClaudes}): `/clear` and `/resume` change
 * the conversation of a running Claude, and after a restart of the PC there is nothing left to read.
 *
 * <p>One fixed script runs on the target (`/bin/sh -s`, the script on stdin; the session names are its words and passed their class). It asks tmux for each session, walks the process table from the `claude`
 * processes up to a pane of the session, and prints the file that Claude Code keeps for each running process (`sessions/<pid>.json` of its folder: `sessionId`, `cwd`, `procStart`). The files of ended processes stay
 * on disk and a pid is used again after a restart, so on Linux the start time in the file must be the one of the process.</p>
 *
 * <p>That file is not a documented interface. Whatever is missing or of another shape is "not known"; it is never an error for the person.</p>
 */

/** The conversation of a running Claude, and the folder it was started in (none when it is outside the class of a folder). */
export interface Claude {
  readonly id: string;
  readonly folder?: string;
}

/** What runs in a tmux session: surely no such session, a session (with its Claude when that was read), or no answer. */
export interface SeenClaude {
  readonly kind: 'absent' | 'running' | 'unknown';
  readonly claude?: Claude | undefined;
}

const UNKNOWN: SeenClaude = { kind: 'unknown' };

/** The word for tmux's own server; a test names the socket of a private one instead. */
const OWN_SERVER = 'default';

/**
 * The words are the socket (or `default`) and the session names. For each name: `session <name> absent|running|unknown`, then for each candidate process under a pane, the shallowest first,
 * `claude <pane pid> <depth> <1 when its program is claude, else 0> <start time> <the file, or ->`. The start time is `-` on macOS, which has no `/proc`, and `?` when it could not be read. A process that is not `claude` itself and has no file is not printed. Only what tmux
 * says in so many words is `absent`.
 */
const SCRIPT = `LC_ALL=C; export LC_ALL
sock=$1; shift
t() { if [ "$sock" = ${OWN_SERVER} ]; then tmux "$@" </dev/null; else tmux -S "$sock" "$@" </dev/null; fi; }
none='?'; [ "$(uname)" = Darwin ] && none=-
dir=\${CLAUDE_CONFIG_DIR:-$HOME/.claude}/sessions
table=$(ps -A -o pid= -o ppid= -o args= </dev/null)
for name in "$@"; do
  if said=$(t has-session -t "=$name" 2>&1); then echo "session $name running"; else
    case $said in
      *"can't find session"*|*"no server running"*|*"error connecting to"*"(No such file or directory)"*) echo "session $name absent";;
      *) echo "session $name unknown";;
    esac
    continue
  fi
  { t list-panes -s -t "=$name" -F 'pane #{pane_pid}'; printf '%s\\n' "$table"; } | awk '
    $1 == "pane" { pane[$2] = 1; next }
    { up[$1] = $2 }
    /claude/ { own[$1] = ($3 ~ /(^|\\/)claude$/ || $4 ~ /(^|\\/)claude$/ || $4 ~ /claude-code\\//) ? 1 : 0 }
    END { for (pid in own) { at = pid; for (d = 0; d < 64 && (at in up); d++) { if (at in pane) { print d, at, own[pid], pid; break } at = up[at] } } }' | sort -n | while read -r depth pane own pid; do
    [ "$own" = 1 ] || [ -r "$dir/$pid.json" ] || continue
    start=$(sed 's/^.*) //' "/proc/$pid/stat" 2>/dev/null | cut -d' ' -f20)
    file=$(head -c 4096 "$dir/$pid.json" 2>/dev/null | tr -d '\\r\\n')
    printf 'claude %s %s %s %s %s\\n' "$pane" "$depth" "$own" "\${start:-$none}" "\${file:--}"
  done
done
exit 0
`;

const CANDIDATE = /^claude (\d+ \d+) ([01]) (\S+) (.+)$/u;

const parsed = (json: string): Readonly<Record<string, unknown>> => {
  try {
    return (JSON.parse(json) ?? {}) as Record<string, unknown>;
  } catch {
    return {};
  }
};

/** Whether the file is of THIS process and not of an ended one that had its pid: the start times are equal, and one that could not be read equals none. macOS has none to compare, so there the pid is all there is. */
const isOfProcess = (written: unknown, start: string): boolean => start === '-' || (start !== '?' && written === start);

/** The Claude of a session file, when the file is of THIS process and names a session. A folder outside the class is left out. */
function claudeOf(json: string, start: string): Claude | undefined {
  const { sessionId, cwd, procStart } = parsed(json);
  if (!isOfProcess(procStart, start) || !isClaudeSessionId(sessionId)) {
    return undefined;
  }

  return { id: sessionId.toLowerCase(), ...(isSessionFolder(cwd) ? { folder: cwd } : {}) };
}

/** A candidate process: its place (the pane and the depth under it), and its Claude. `own` says that its program is `claude`, whatever could be read of it. */
interface Candidate {
  readonly place: string;
  readonly own: boolean;
  readonly claude: Claude | undefined;
}

function candidateOf(line: string): readonly Candidate[] {
  const found = CANDIDATE.exec(line);

  return found === null ? [] : [{ place: found[1], own: found[2] === '1', claude: claudeOf(found[4], found[3]) }];
}

const paneOf = (one: Candidate): string => one.place.split(' ')[0];

/**
 * The one Claude of a session, from the shallowest candidates of each pane that are `claude` itself or have a file. Two conversations among them name none, and neither does one that is `claude` and cannot be read:
 * a deeper one was started by it and is another conversation.
 */
function theOne(lines: readonly string[]): Claude | undefined {
  const found = lines.flatMap(candidateOf).filter((one) => one.own || one.claude !== undefined);
  // The script prints the shallowest first, so the first of a pane names its place.
  const top = found.filter((one) => found.find((first) => paneOf(first) === paneOf(one))?.place === one.place);

  return new Set(top.map((one) => one.claude?.id)).size === 1 ? top[0].claude : undefined;
}

/** The lines after the line at `at`, up to the next session. */
function linesOf(lines: readonly string[], at: number): readonly string[] {
  const rest = lines.slice(at + 1);
  const end = rest.findIndex((line) => line.startsWith('session '));

  return end < 0 ? rest : rest.slice(0, end);
}

/** What the script printed of the session `name`. */
export function seenIn(stdout: string, name: string): SeenClaude {
  const lines = stdout.split('\n').map((line) => line.replace(/\r$/u, ''));
  if (lines.includes(`session ${name} absent`)) {
    return { kind: 'absent' };
  }
  const at = lines.indexOf(`session ${name} running`);

  return at < 0 ? UNKNOWN : { kind: 'running', claude: theOne(linesOf(lines, at)) };
}

type Reader = Pick<LocalDeps, 'here' | 'exec' | 'socket'>;

/** Reads what runs in the tmux sessions `names` of the local target `id`, in one run. Never rejects: a run that fails or does not end knows nothing. */
export async function claudesIn(id: string, names: readonly string[], deps: Reader): Promise<(name: string) => SeenClaude> {
  const run = names.every(isSessionNameOfRecord) ? shellOn(id, deps.here, ['-s', deps.socket ?? OWN_SERVER, ...names]) : undefined;
  const got = run === undefined ? undefined : await deps.exec(run.file, run.args, SCRIPT);

  return (name) => (got?.code === 0 ? seenIn(got.stdout, name) : UNKNOWN);
}

/** How often the open local sessions are read. */
export const FOLLOW_MS = 60_000;

/** A saved session with a terminal in this window. */
interface OpenSession {
  readonly hostEntryId?: string | undefined;
  readonly session: string;
}

export interface LocalClaudesDeps extends Reader {
  readonly records: SavedRecords;
  readonly clock: Clock;
  /** The saved sessions that have a terminal in this window now, local or not. */
  readonly open: () => readonly OpenSession[];
  /** Whether the window still lives: after its end nothing is read or written. */
  readonly live: () => boolean;
  /** A record changed: the view is built again from what was read already. */
  readonly changed: () => void;
}

/** Keeps the records of local sessions on the conversation that really runs in them. */
export class LocalClaudes {
  private following = false;
  /** How many reads began, and the number of the read that each session was last kept from: a slow read that ends after a newer one of the same session is dropped. */
  private begun = 0;
  private readonly keptFrom = new Map<string, number>();

  public constructor(private readonly deps: LocalClaudesDeps) {}

  /** What runs in one session now; its record (if there is one) takes over the id and the folder. */
  public async look(hostEntryId: string, session: string): Promise<SeenClaude> {
    const read = this.nextRead();
    const seen = (await claudesIn(hostEntryId, [session], this.deps))(session);
    await this.keep(hostEntryId, session, seen.claude, read);

    return seen;
  }

  /** Begins to follow the open sessions, once for each window; the first read is now. */
  public follow(): void {
    if (!this.following) {
      this.following = true;
      void this.turn();
    }
  }

  private async turn(): Promise<void> {
    await this.readOpen().catch(() => undefined);
    if (this.deps.live()) {
      this.deps.clock.setTimeout(() => { if (this.deps.live()) { void this.turn(); } }, FOLLOW_MS);
    }
  }

  private async readOpen(): Promise<void> {
    for (const [id, names] of localsOf(this.deps.open())) {
      await this.readTarget(id, names);
    }
  }

  /** One run for a target that has open sessions; a distro that WSL does not list as running is not started for it. */
  private async readTarget(id: string, names: readonly string[]): Promise<void> {
    if (await isRunning(id, this.deps)) {
      const read = this.nextRead();
      const seen = await claudesIn(id, names, this.deps);
      for (const name of names) {
        await this.keep(id, name, seen(name).claude, read);
      }
    }
  }

  private nextRead(): number {
    this.begun += 1;

    return this.begun;
  }

  /** Whether no newer read of the session was kept already; this one is then the newest. */
  private isNewest(key: string, read: number): boolean {
    const newest = read > (this.keptFrom.get(key) ?? 0);
    if (newest) {
      this.keptFrom.set(key, read);
    }

    return newest;
  }

  private async keep(hostEntryId: string, session: string, claude: Claude | undefined, read: number): Promise<void> {
    if (claude === undefined || !this.deps.live() || !this.isNewest(`${hostEntryId}/${session}`, read)) {
      return;
    }
    const changed = await this.deps.records.learnClaude(hostEntryId, session, claude);
    this.told(changed);
  }

  private told(changed: boolean): void {
    if (changed) {
      this.deps.changed();
    }
  }
}

/** The names of the open LOCAL sessions, by their target. */
function localsOf(open: readonly OpenSession[]): ReadonlyMap<string, readonly string[]> {
  const targets = new Map<string, string[]>();
  for (const { hostEntryId = '', session } of open.filter((one) => isLocalId(one.hostEntryId ?? ''))) {
    targets.set(hostEntryId, [...targets.get(hostEntryId) ?? [], session]);
  }

  return targets;
}

// ───────────────── what the commands make of it ─────────────────

/** Makes an id only for a tmux session that is surely not there: the start of one that runs is never read, so an id made for it would be the id of no conversation. */
export const makerFor = (seen: SeenClaude | undefined, make: () => string): (() => string) | undefined => (seen === undefined || seen.kind === 'absent' ? make : undefined);

/** What coai keeps for a session: the id and the folder of its record. */
type Kept = Pick<SavedRecord, 'claudeSessionId' | 'folder'>;

const claudeBy = (kept: Kept | undefined): Claude | undefined =>
  (kept?.claudeSessionId === undefined ? undefined : { id: kept.claudeSessionId, ...(kept.folder === undefined ? {} : { folder: kept.folder }) });

/** The folder of a conversation: the one that came with it, else the kept one when it is the SAME conversation. */
const folderOf = (claude: Claude, kept: Claude | undefined): string | undefined =>
  [claude, kept].find((one) => one?.folder !== undefined && one.id.toLowerCase() === claude.id.toLowerCase())?.folder;

/** The target of an attach or a resume with the Claude that was read in its tmux session just now: the row may still show the id of before. */
export const seenTarget = (target: SessionTarget | undefined, seen: SeenClaude | undefined): SessionTarget | undefined =>
  (target === undefined || seen?.claude === undefined ? target : { ...target, recordId: seen.claude.id, recordFolder: folderOf(seen.claude, claudeBy({ claudeSessionId: target.recordId, folder: target.recordFolder })) });

/**
 * The input of a local create: a tmux session of that name that runs already is only attached, so its own Claude is the one to keep, whatever was typed; else the typed id, else the one that coai keeps for the
 * name, is resumed (in its folder, when that is known); only with none of them a new id is made ({@link makerFor}).
 */
export function seenInput(typed: CreateInput, seen: SeenClaude, record: Kept | undefined, make: () => string): CreateInput {
  const kept = claudeBy(record);
  const known = [seen.claude, claudeBy({ claudeSessionId: typed.resumeId }), kept].find((one): one is Claude => one !== undefined);

  return known === undefined ? { ...typed, madeId: makerFor(seen, make)?.() } : { ...typed, resumeId: known.id, folder: folderOf(known, kept) };
}
