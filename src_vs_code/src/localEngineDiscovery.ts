import { type LocalEngine, PROBE_CANDIDATES, hostOf, noEngine, probeEngine } from './localEngines';
import { runningUnderWsl } from './wslBanner';
import { windowsSideEngine } from './wslNetwork';

/**
 * Engine discovery, with its defaults wired to the machine — the half of `localEngines.ts` that is NOT page-safe.
 *
 * <p>Split off 2026-12-11: `discoverEngine` defaults its two questions to `runningUnderWsl` and `windowsSideEngine`, which start a Windows
 * program through the launcher. `localEngines.ts` is imported by the model catalogue and the panel view, and so by page bundles; a module
 * that names the launcher must not sit on that path (`pageBundlesStayOffTheLauncher.test.ts`).</p>
 */

/**
 * The first candidate that answers, or a `none` engine carrying why not — and, in WSL, what is
 * answering on the other side of the machine.
 *
 * <p>The Windows question is asked LAST and only when everything here refused, because it costs a
 * process launch and answers nothing a working engine leaves open. It is injected so the tests can
 * drive both orders without a machine.</p>
 */
export function discoverEngine(
  candidates?: readonly string[],
  timeoutMs?: number,
  elsewhere?: () => Promise<string>,
  underWsl?: () => Promise<boolean>,
): Promise<LocalEngine> {
  return discovered(waysOf({ candidates, timeoutMs, elsewhere, underWsl }));
}

/** What discovery asks, and how: the candidates, the time each gets, and the two questions about the other side of the machine. */
interface Ways {
  readonly candidates: readonly string[];
  readonly timeoutMs: number;
  readonly elsewhere: () => Promise<string>;
  readonly underWsl: () => Promise<boolean>;
}

/** The machine's own ways, looked up when asked (not once at load), so a test that replaces one of them is seen. */
const defaultWays = (): Ways => ({ candidates: PROBE_CANDIDATES, timeoutMs: 4000, elsewhere: windowsSideEngine, underWsl: runningUnderWsl });

/** The ways that were given, each falling back to the machine's own where it was left out (`undefined`). */
function waysOf(given: { readonly [K in keyof Ways]?: Ways[K] | undefined }): Ways {
  const asked = Object.entries(given).filter(([, way]) => way !== undefined);

  return { ...defaultWays(), ...(Object.fromEntries(asked) as Partial<Ways>) };
}

type Probed = { readonly engine: LocalEngine } | { readonly reasons: readonly string[] };

async function discovered(ways: Ways): Promise<LocalEngine> {
  const probed = await probedAll(ways.candidates, ways.timeoutMs);

  return 'engine' in probed ? probed.engine : nothingFound(probed.reasons, ways);
}

/** The first candidate that answers, or why each one did not. */
async function probedAll(candidates: readonly string[], timeoutMs: number): Promise<Probed> {
  // Each candidate's reason is KEPT. It used to be computed, carried through `probeEngine`, and
  // then thrown away by a hard-coded 'connection refused' on this line — so a firewall swallowing
  // the connection, an engine wedged mid-answer and a port with nothing on it all reached a person
  // as the same sentence, and three different actions had one prompt. Found by GPT-5.6-Luna,
  // 2026-09-02.
  const reasons: string[] = [];
  for (const candidate of candidates) {
    const engine = await probeEngine(candidate, timeoutMs);
    if (engine.reachable) {
      return { engine };
    }
    reasons.push(`${hostOf(candidate)}: ${engine.status}`);
  }

  return { reasons };
}

/** No candidate answered: a `none` engine with the reasons, and what is answering on the Windows side. */
async function nothingFound(reasons: readonly string[], ways: Ways): Promise<LocalEngine> {
  // The kind of machine decides both the question and the advice: only a WSL distro has a Windows
  // side to ask about, and only a WSL distro can act on the answer.
  const wsl = await ways.underWsl();
  const seen = wsl ? await ways.elsewhere() : '';
  const none = { ...noEngine(reasons.length > 0 ? reasons.join('; ') : 'nowhere to look'), wsl };

  return seen.length > 0 ? { ...none, elsewhere: seen } : none;
}
