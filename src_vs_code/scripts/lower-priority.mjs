// Lowers this process — and every worker it starts — so a local test run does not starve the machine it runs on.
//
//   node --import ./scripts/lower-priority.mjs --test --test-concurrency=8
//
// It only ever LOWERS (BelowNormal on Windows, nice 19 elsewhere): a caller already lower stays where it is. Under CI nothing
// is changed: a runner is a dedicated machine with nobody to protect. Priority is inherited by children on every platform.
import os from 'node:os';

const TARGET = process.platform === 'win32' ? os.constants.priority.PRIORITY_BELOW_NORMAL : 19;
const ci = String(process.env.CI ?? '').trim().toLowerCase();

export function lowerOwnPriority() {
  if (os.getPriority(0) < TARGET) {
    os.setPriority(0, TARGET);
  }
}

if (ci === '' || ci === 'false' || ci === '0') {
  lowerOwnPriority();
}
