import '../../scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { CHAT_RUNTIMES, launchSpecFor } from '../cliChatLaunch';
import { Vendor } from '../vendors';

/**
 * The model the person picked is the model the CLI is told to use.
 *
 * <p>Audit finding 7 of 2026-09-09. The chat offers a model per provider and a Team-server chat
 * sends the choice; a LOCAL chat did not. `launchSpecFor` built its command line from
 * `adapter.argv(resume)`, and the adapter contract had no parameter a model could travel in — so all
 * three adapters omitted it, every one of them correctly, and no test could have caught it. The
 * audit compiled the launch for each runtime and swapped one model name for another: byte-identical
 * command lines.</p>
 *
 * <p>What that costs is not only a wrong model. The tab records the label from the PICK, so the
 * answer is attributed to a model that never ran, and the spending line prices it as that model —
 * in a product whose own README says the rounds table is the product.</p>
 */

function vendor(over: Partial<Vendor> = {}): Vendor {
  return {
    id: 'antigravity',
    runtime: 'antigravity',
    model: 'the-row-default',
    enabled: true,
    plan: true,
    code: true,
    baseUrl: '',
    executablePath: '',
    pricePerMillionIn: 0,
    pricePerMillionOut: 0,
    ...over,
  };
}

/**
 * A row on one of the chat runtimes.
 *
 * <p>No cast: `CHAT_RUNTIMES` carries `Vendor['runtime']` now. It used to be `readonly string[]`, so
 * every call here narrowed it with an `as` — a fixture standing in for a real type, which is exactly
 * what the TypeScript doctrine warns about, and codex named it on the code round. The narrowing moved
 * to the adapter map, where a key `Vendor` does not know is a compile error rather than a surprise.</p>
 */
function onRuntime(runtime: Vendor['runtime']): Vendor {
  return vendor({ runtime });
}

test('changing the model changes the command line, for every runtime', () => {
  // The runtimes come from CHAT_RUNTIMES rather than a list typed here: a fourth adapter must not be
  // able to join the product without this guarantee being asked of it. That is the same reason the
  // defect existed at all — nothing forced an adapter to answer the question.
  for (const runtime of CHAT_RUNTIMES) {
    const a = launchSpecFor(onRuntime(runtime), 'C:/temp/empty', { resume: '', model: 'model-a', access: 'text' });
    const b = launchSpecFor(onRuntime(runtime), 'C:/temp/empty', { resume: '', model: 'model-b', access: 'text' });

    assert.notDeepStrictEqual(
      [...a.args],
      [...b.args],
      `${runtime}: two different models produced the same command line, so the picker decides nothing`,
    );
    assert.ok(a.args.includes('model-a'), `${runtime} did not carry model-a`);
    assert.ok(b.args.includes('model-b'), `${runtime} did not carry model-b`);
  }
});

test('a model name that could be read as a flag is refused by name, never sent', () => {
  // The same reason codex's resume id is checked before it reaches a command line, written down in
  // that adapter: this is untrusted input by POSITION. A model id arrives from settings a person
  // typed, from a Team server's catalog, or from a restored tab, and it leaves in an argv that on
  // Windows goes through cmd.exe. A name beginning with a dash is an OPTION to the CLI, not a model.
  //
  // Refused rather than dropped: dropping it silently would re-create the defect this whole file is
  // about — the tab would label the answer with a model the CLI was never told about.
  for (const hostile of ['--dangerously-skip-permissions', '-m other', 'a b', 'x" & calc.exe', '--']) {
    const spec = launchSpecFor(onRuntime('claude'), 'C:/temp/empty', { resume: '', model: hostile, access: 'text' });

    assert.notStrictEqual(spec.refusal, '', `a model of ${JSON.stringify(hostile)} was not refused`);
    assert.deepStrictEqual([...spec.args], [], 'a refused launch builds no command line');
  }
});
