import { LOCAL_TITLE_PREFIX } from './credsSessionContract';
import { credsSession, credsTerminalName } from './credsSession';
import type { Merge } from './remoteHosts';
import type { Allowed, Permission } from './remotePermission';
import type { LiveTerminal } from './terminalSource';

/**
 * Which hosts the AI accounts page reads besides those of the `Creds: <host> / <session>` terminals (issue #1245): the hosts of the open SAVED sessions.
 *
 * <p>A saved session's tab is `Creds SSH: [<folder> / ]<entry> [<session>]`, or `coai local: WSL: <distro> [<session>]`. An entry is free text of a vault, so it is
 * a host only when the user's own ssh configuration has a `Host` line with exactly that name. A WSL session is the scope `wsl`, in a Windows window only.</p>
 *
 * <p>The permission of the page was given for the `Creds:` terminals. A saved session therefore counts only after an *Allow* to a question that named the saved
 * sessions, and only for the permission that was in force then: a withdrawal ends both. Pure over its seams; the round's door (`may`) still asks for every host.</p>
 */

/** The `globalState` key of the answers about the saved sessions. */
export const SAVED_KEY = 'coai.terminalAccountsSaved';

/** The scope host of WSL on this PC. No ssh name may stand for it, in whatever case. */
const WSL = 'wsl';
const WSL_TITLE = /^WSL: .+ \[\w[\w-]{0,63}\]$/u;
/** The session part of a counted name: nothing reads it, only the host counts. */
const SAVED_SESSION = 'saved';
/** How many permissions are remembered: a list that can never grow. */
const KEPT = 8;

export interface ScopeSeams {
  readonly terminals: () => readonly LiveTerminal[];
  /** The literal `Host` names of the user's ssh configuration, read now. */
  readonly names: () => PromiseLike<ReadonlySet<string>>;
  readonly permission: () => PromiseLike<Permission>;
  readonly stored: () => unknown;
  readonly commit: <C, R>(key: string, change: C, merge: Merge<C, R>) => PromiseLike<R>;
  /** Whether this window runs on Windows, where WSL is read. */
  readonly windows: () => boolean;
}

/** The permissions (by the time each was given) for which the question was asked, and those for which it was allowed. */
interface Answers {
  readonly asked: readonly string[];
  readonly given: readonly string[];
}

const textsOf = (value: unknown): readonly string[] => (Array.isArray(value) ? value.filter((one): one is string => typeof one === 'string') : []);

/** What is stored; anything that is not an answer is no answer. */
function answersOf(stored: unknown): Answers {
  const row = (typeof stored === 'object' && stored !== null ? stored : {}) as Record<string, unknown>;

  return { asked: textsOf(row['asked']), given: textsOf(row['given']) };
}

const withOne = (list: readonly string[], utc: string): readonly string[] => [...list.filter((one) => one !== utc), utc].slice(-KEPT);

const noted: Merge<{ readonly to: keyof Answers; readonly utc: string }, undefined> = (stored, { to, utc }) => {
  const answers = answersOf(stored);

  return { next: { value: { ...answers, [to]: withOne(answers[to], utc) } }, result: undefined };
};

/** The entry of a creds title: what follows its last ` / `, or all of it when the entry stands in no folder. */
const entryOf = (title: string): string => title.split(' / ').at(-1) as string;

/** The entry as an ssh host: a name of the user's ssh configuration that a `Creds:` terminal may carry too, and never `wsl`. */
function sshHost(entry: string, names: ReadonlySet<string>): string | undefined {
  const legal = credsSession(credsTerminalName(entry, SAVED_SESSION)).kind === 'session';

  return legal && names.has(entry) && entry.toLowerCase() !== WSL ? entry : undefined;
}

const wslHost = (title: string, windows: boolean): string | undefined => (windows && WSL_TITLE.test(title) ? WSL : undefined);

/** The host of a saved session's tab, or nothing when the tab is no saved session or its host cannot be read. */
export function savedHost(name: string, names: ReadonlySet<string>, windows: boolean): string | undefined {
  if (name.startsWith(LOCAL_TITLE_PREFIX)) {
    return wslHost(name.slice(LOCAL_TITLE_PREFIX.length), windows);
  }
  const said = credsSession(name);

  return said.kind === 'creds-ssh' ? sshHost(entryOf(said.title), names) : undefined;
}

/** The terminals whose hosts count, and the one more question that lets the saved sessions count. */
export class SavedScope {
  private names: ReadonlySet<string> = new Set();
  private inForce: string | undefined;
  private looks = 0;
  private readonly listeners = new Set<() => void>();

  constructor(private readonly seams: ScopeSeams) {}

  /** Reads the permission and the ssh names again. Called before every use of `live`; the answer of an older look never replaces a newer one's. */
  look = async (): Promise<Permission> => {
    const mine = ++this.looks;
    const [permission, names] = await Promise.all([this.seams.permission(), this.seams.names()]);
    if (mine === this.looks) {
      this.inForce = typeof permission === 'object' ? permission.given : undefined;
      this.names = names;
    }

    return permission;
  };

  /** The window's terminals; with the consent a saved session's is named as the `Creds:` terminal of its host, so every reader of the names counts it. */
  live = (): readonly LiveTerminal[] => {
    const consented = this.consented();

    return this.seams.terminals().map((one) => {
      const host = consented ? this.hostOf(one) : undefined;

      return host === undefined ? one : { ...one, name: credsTerminalName(host, SAVED_SESSION) };
    });
  };

  /** Whether a saved session that could be read is open and only the consent is missing: the permission itself is in force. */
  waits = (): boolean => this.inForce !== undefined && !this.consented() && this.seams.terminals().some((one) => !one.exited && this.hostOf(one) !== undefined);

  /** Told after an *Allow* that was kept: the page reads at once. */
  onConsent(listener: () => void): { dispose(): void } {
    this.listeners.add(listener);

    return { dispose: () => { this.listeners.delete(listener); } };
  }

  /** An *Allow* to the permission's own question, whose text names the saved sessions: it is the consent for the grant that it made. */
  allowed = async (result: Allowed): Promise<Allowed> => {
    if (result.kind === 'given' || result.kind === 'kept') {
      await this.consent(result.grant.utc);
    }

    return result;
  };

  /** The icon's press: asks ONCE for a permission, and only when a saved session waits for it. */
  askFirst = async (raise: () => Promise<boolean>): Promise<void> => {
    await this.look();
    if (this.waits() && !this.answers().asked.includes(this.inForce ?? '')) {
      await this.raised(raise);
    }
  };

  /** A press on the row of the hosts list: asks again, also after a *Not now*. */
  ask = async (raise: () => Promise<boolean>): Promise<void> => {
    await this.look();
    if (this.waits()) {
      await this.raised(raise);
    }
  };

  /** The answer belongs to the permission that was in force when the question was raised: one withdrawn meanwhile takes it along. */
  private async raised(raise: () => Promise<boolean>): Promise<void> {
    const utc = this.inForce as string;
    await this.seams.commit(SAVED_KEY, { to: 'asked', utc }, noted);
    if (await raise()) {
      await this.consent(utc);
    }
  }

  private async consent(utc: string): Promise<void> {
    await this.seams.commit(SAVED_KEY, { to: 'given', utc }, noted);
    await this.look();
    this.listeners.forEach((listener) => { listener(); });
  }

  private answers(): Answers {
    return answersOf(this.seams.stored());
  }

  private consented(): boolean {
    return this.inForce !== undefined && this.answers().given.includes(this.inForce);
  }

  private hostOf(one: LiveTerminal): string | undefined {
    return savedHost(one.name, this.names, this.seams.windows());
  }
}
