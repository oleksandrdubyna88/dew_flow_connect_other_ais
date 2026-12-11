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
export async function discoverEngine(
  candidates: readonly string[] = PROBE_CANDIDATES,
  timeoutMs = 4000,
  elsewhere: () => Promise<string> = windowsSideEngine,
  underWsl: () => Promise<boolean> = runningUnderWsl,
): Promise<LocalEngine> {
  // Each candidate's reason is KEPT. It used to be computed, carried through `probeEngine`, and
  // then thrown away by a hard-coded 'connection refused' on this line — so a firewall swallowing
  // the connection, an engine wedged mid-answer and a port with nothing on it all reached a person
  // as the same sentence, and three different actions had one prompt. Found by GPT-5.6-Luna,
  // 2026-09-02.
  const reasons: string[] = [];
  for (const candidate of candidates) {
    const engine = await probeEngine(candidate, timeoutMs);
    if (engine.reachable) {
      return engine;
    }
    reasons.push(`${hostOf(candidate)}: ${engine.status}`);
  }
  // The kind of machine decides both the question and the advice: only a WSL distro has a Windows
  // side to ask about, and only a WSL distro can act on the answer.
  const wsl = await underWsl();
  const seen = wsl ? await elsewhere() : '';
  const none = { ...noEngine(reasons.length > 0 ? reasons.join('; ') : 'nowhere to look'), wsl };

  return seen.length > 0 ? { ...none, elsewhere: seen } : none;
}
