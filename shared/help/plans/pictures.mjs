import fs from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

import { stopped } from '../ai-accounts-and-usage/pictures.mjs';

const CODE = path.join(path.dirname(fileURLToPath(import.meta.url)), '../../../src_vs_code');
const require = createRequire(path.join(CODE, 'package.json'));

/** The numbers of a made-up item: `in` and `out` are tokens; without them nobody recorded a size. */
const totals = (over = {}) => {
  const { gates = 0, rounds = 0, cons = 0, consask = 0, jobs = 0, minutes = 0, tokensIn, tokensOut, ...rest } = over;
  const size = (tokens) => ({ known: tokens !== undefined, tokens: tokens ?? null, partial: false });

  return { gates, rounds, cons, consask, roleJobs: { count: jobs, succeeded: jobs }, firstUtc: minutes === 0 ? '' : '2026-06-15T08:00:00Z', wallSeconds: minutes * 60, wallPartial: false, sizeIn: size(tokensIn), sizeOut: size(tokensOut), partial: false, ...rest };
};
const item = (at, level, title, status, over = {}) => ({
  path: at, parent: at.split('/').slice(0, -1).join('/'), level, folder: at.split('/').at(-1), title, status, kind: '', security: null, dependsOn: [], dod: [], declaredStatus: '', statusReason: '', statusMismatch: false, notGated: false,
  notReviewed: false, gateOutcome: '', greenBy: '', errors: [], notes: [], report: totals(), rollup: totals(), ...over,
});
const counts = (done, inProgress, open) => ({ done, inProgress, open, total: done + inProgress + open, notGated: 0 });
const first = totals({ gates: 2, rounds: 3, cons: 1, consask: 2, jobs: 1, minutes: 47, tokensIn: 182400, tokensOut: 21300 });

const TREE = {
  featureDir: 'plan', valid: true, truncated: false, errors: [], notes: [],
  items: [
    item('', 'feature', 'A new checkout', 'in-progress', { parent: '', counts: counts(1, 1, 2) }),
    item('epoch-1', 'epoch', 'The first version', 'in-progress', { parent: '', counts: counts(1, 1, 2) }),
    item('epoch-1/e1-cart', 'epic', 'The cart', 'in-progress', { counts: counts(1, 1, 0) }),
    item('epoch-1/e1-cart/s1-total', 'story', 'The total is right after a refresh', 'done', { complexity: 4, dod: [{ id: 'd1', item: 'A test reads the total after a refresh.' }, { id: 'd2', item: 'The old test of the cart still passes.' }], report: first, rollup: first }),
    item('epoch-1/e1-cart/s2-empty', 'story', 'An empty cart says so', 'in-progress', { complexity: 2 }),
    item('epoch-1/e2-pay', 'epic', 'The payment', 'open', { counts: counts(0, 0, 2) }),
    item('epoch-1/e2-pay/s1-card', 'story', 'Pay with a card', 'open', { complexity: 8, security: true }),
    item('epoch-1/e2-pay/s2-mail', 'story', 'A mail after the payment', 'open', { complexity: 3 }),
  ],
};

/** The settings that a page starts with, with an address of the made-up world in place of the real one (the whole Settings page is read for real names). */
export const madeUp = (kit) => ({ ...kit.from('test/panelPageHarness.js').panelState('reviewers').settings, conventionsSource: 'https://git.example.com/team/rules' });

/** The tab Plans with the product's own page mounted in it, as `embeddedPageScript.ts` does it, and `messages` as the extension would post them. */
function planPage(kit, messages, then) {
  const built = require('esbuild').buildSync({ entryPoints: [path.join(CODE, 'pages/plans.ts')], bundle: true, write: false, minify: true, platform: 'browser', format: 'iife' }).outputFiles[0].text;
  const css = [require.resolve('@oleksandrdubyna88/vscode-webview-kit/components.css'), path.join(CODE, 'pages/pages.css')].map((one) => fs.readFileSync(one, 'utf8')).join('\n');
  const mount = `${built.replaceAll('</script', '<\\/script')}
    { const old = document.querySelector('[data-module="plans"]'); const root = old.cloneNode(false); old.replaceWith(root); const hear = [];
      window.coaiEmbedded.plans.mount(root, { post() {}, onMessage: (one) => hear.push(one), save() {} }, undefined);
      for (const message of ${JSON.stringify(messages).replaceAll('<', '\\u003c')}) { for (const one of hear) { one(message); } } ${then} }`;

  return kit.settings('plans', { settings: madeUp(kit) }, { then: mount }).replace('</head>', () => `<style nonce="render">${css}</style></head>`);
}

export async function pictures(kit) {
  const folder = '/home/alex/work/shop/plan';
  const messages = [{ type: 'plans', plans: [{ path: folder, label: 'plan', kept: false }], cuts: [], selected: folder }, { type: 'tree', folder, tree: TREE }];
  const press = `root.querySelector('button[data-coai-key="item:epoch-1/e1-cart/s1-total"]').click();`;
  const page = (then, width) => stopped(planPage(kit, messages, then), kit.data.NOW, width);

  return {
    tree: { html: page('', 900), width: 900, height: 900, cut: '#cpane-plans' },
    report: { html: page(press, 900), width: 900, height: 1500, cut: '.coai-report' },
  };
}
