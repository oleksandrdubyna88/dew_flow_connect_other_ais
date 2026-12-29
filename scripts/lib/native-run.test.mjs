// node --test scripts/lib/*.test.mjs — the Windows half of the native-Linux run scripts (E1.S1 of
// todo/PLAN_kimi_and_vibe_on_native_linux_E1.md, DN11 of the parent plan): the lead renders a root-run script from a template and
// builds every ssh argument array, and NOTHING that reaches a root shell may be unchecked. Pure: no process is started, no file
// is written, so it runs on every platform. The bash scripts these strings are for are tested in scripts/native/native.test.mjs.
import '../../src_vs_code/scripts/inRunFolder.cjs';
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { renderRunScript } from './native-run.mjs';

const SERIES = '/tmp/native-vibe-20261021-a1b2c3';

const rendered = (over = {}) => renderRunScript({ series: SERIES, phase: 'n-v2', probe: 'probe-vibe-confinement.mjs', args: ['--cells', 'M-V7', '--repeats=3'], ...over });
const refusal = (fn, why = 'the call was accepted — it must be refused before anything reaches a root shell') => assert.throws(fn, Error, why);

test('a phase or a series that fails its pattern is refused by the renderer — "renderRunScript wrote phase \'n-v2;rm\' into a root-run script"', () => {
  refusal(() => rendered({ phase: 'n-v2;rm' }), "renderRunScript wrote phase 'n-v2;rm' into a root-run script");
  refusal(() => rendered({ phase: '' }));
  refusal(() => rendered({ phase: 'N-V2' }));
  refusal(() => rendered({ phase: 'a'.repeat(33) }));
  refusal(() => rendered({ series: '/tmp/../root' }), "renderRunScript wrote series '/tmp/../root' into a root-run script");
  refusal(() => rendered({ series: `${SERIES}/` }));
  refusal(() => rendered({ series: '/tmp/native-other-20261021-a1b2c3' }), 'a wrong kind');
  refusal(() => rendered({ series: '/var/tmp/native-vibe-20261021-a1b2c3' }), 'outside the root');
  refusal(() => rendered({ series: '/tmp/native-vibe-20261021-A1B2C3' }), 'upper-case hex');
  refusal(() => rendered({ series: '/tmp/native-vibe-2026102-a1b2c3' }), 'a date one digit short');
  refusal(() => rendered({ series: '/tmp/native-vibe-202610211-a1b2c3' }), 'a date one digit long');
  refusal(() => rendered({ series: '/tmp/native-vibe-20261021-a1b2c' }), 'hex one short');
  refusal(() => rendered({ series: '/tmp/native-vibe-20261021-a1b2c3/x' }), 'a separator in the leaf');
  refusal(() => rendered({ series: '/tmp/native-vibe-20261021-a1b2c3\n' }), 'a line break in the leaf');
  // The OLD name (the test-leftovers prefix first) is no series any more: a series started under it is finished with the checkout that made it.
  // testsToDelete-exempt: legacy-name — the old prefixed series name is the fixture this refusal test is about
  refusal(() => rendered({ series: '/tmp/testsToDelete-native-vibe-20261021-a1b2c3' }), 'the old prefixed name');
});

// ---------------------------------------------------------------- the caller's stat check (E5 S4, the rollout's epoch 5 item 4, evidence 4), every platform
