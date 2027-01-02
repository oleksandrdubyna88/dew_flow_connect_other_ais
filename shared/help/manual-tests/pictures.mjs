/** The manual tests of a made-up shop: the section of the sidebar, the first step, an answer with a drawn screenshot, the second round, and the sent rounds in the log. */
import { plain } from '../design-architecture-gates/gates.mjs';

/** What a person would paste: a piece of the cart where the price does not fit its line. */
const SHOT = `data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="480" height="210"><rect width="480" height="210" fill="#252526"/><g font-family="Segoe UI,sans-serif" font-size="22" fill="#ddd"><text x="20" y="42">Tea, 250 g</text><text x="400" y="42">7.50</text><path d="M20 62h440M20 136h440" stroke="#3c3c3c"/><text x="20" y="92">Delivery</text><text x="20" y="120">4.90</text><text x="20" y="178" font-weight="600">Total</text><text x="388" y="178" font-weight="600">30.40</text></g><rect x="8" y="68" width="110" height="62" rx="8" fill="none" stroke="#f85149" stroke-width="4"/></svg>')}`;
const ID = '3f8a61d2';
const TITLE = 'The delivery price in the cart';
const SAW = 'The price stands under the word Delivery, not at the right edge.';
const ON_PICTURE = 'The price should stand where 7.50 stands.';

const test = (id, title, over) => ({ id, title, affects: '', where: '', steps: [], expect: '', failure: '', whyHuman: '', whyNotBefore: '', changed: '', again: '', ...over });
const LOOK = test('look', 'The price line looks right on a phone', {
  affects: 'Everybody who buys with a phone.', where: 'The cart page, opened on a phone.',
  steps: ['Open the shop on your phone.', 'Put a cup and a pack of tea into the cart.', 'Open the cart.'],
  expect: 'The line “Delivery” stands above the total. Its price is at the right edge, like the other prices.', failure: 'The price is cut off, or it stands on a line of its own.',
  whyHuman: 'Whether it looks right on a real phone, only a person can say.',
});
const MAIL = test('mail', 'The mail of the order arrives', {
  affects: 'Everybody who buys.', where: 'Your own mailbox.', steps: ['Buy one cup in the test shop.', 'Open your mailbox.'], expect: 'The mail names the delivery price.', failure: 'No mail after five minutes.',
  whyHuman: 'The mail goes to a real mailbox, and only you can open it.',
});

const round = (n, kind = 'before') => ({ fileId: `${ID}.manual-${n}`, round: n, kind });
const page = (kit, over = {}) => ({
  ...round(1), sha256: 'a'.repeat(64), state: 'waiting', language: 'en', repoName: 'demo-shop', repo: kit.data.REPOS.shop, branch: kit.data.BRANCHES.cart, title: TITLE,
  problem: 'The cart now shows the price of the delivery before people pay.', issue: 'https://git.example.com/team/demo-shop/issues/12', noIssue: '',
  build: { where: 'The test shop, started from this branch.', verify: 'The bottom of the page says “Test shop, feat/cart-total”.', prepare: 'cd ~/work/demo-shop && npm run test-shop' },
  commit: '4c1e77a90b52', version: '', releaseNote: '', overLimit: '', tests: [LOOK, MAIL], done: [], later: ['The price is right for an order to another country'], rounds: [round(1)], sent: '', answers: [], replacedBy: '', ...over,
});

/** One row of the section. */
const row = (kit, { n = 1, tests = 2, kind = 'before', version, answers, minutes = 12, ...over } = {}) => ({
  fileId: `${ID}.manual-${n}`, gate: 'manual', repo: kit.data.REPOS.shop, repoName: 'demo-shop', branch: kit.data.BRANCHES.cart, title: TITLE, created: kit.data.ago(minutes), state: 'waiting',
  path: '', sha256: 'a'.repeat(64), pageScriptHash: '', frameScriptHash: '', cards: [], recommended: '',
  manual: { record: ID, kind, round: n, tests, ...(version === undefined ? {} : { version }), ...(answers === undefined ? {} : { answers }) }, ...over,
});
const ORDERS = { fileId: '9b27c4e0.manual-2', repo: '/home/alex/work/demo-api', repoName: 'demo-api', branch: 'feat/order-list', title: 'The list of orders can be sorted' };

export async function pictures(kit) {
  const { manualPageHtml } = kit.from('manualPage.js');
  const { gateLogHtml } = kit.from('gateLog.js');
  const drawn = (of, { draft = {}, step = '0', then = '', hidden = '' } = {}) => kit.page(plain(manualPageHtml({ nonce: 'render', page: of, draft, session: 'shop-cart', wide: true })), {
    state: { file: of.fileId, step }, then: `${then} ${hidden === '' ? '' : `document.querySelectorAll('${hidden}').forEach((one) => one.remove());`}`,
  });
  const show = (image) => `window.dispatchEvent(new MessageEvent('message', { data: { type: 'pictures', images: [${JSON.stringify({ ...image, n: 1, src: SHOT })}] } }));`;
  const failed = { look: { answer: 'failed', words: SAW, pictures: [{ n: 1, type: 'image/png', base64: '', text: ON_PICTURE }] } };
  const second = page(kit, {
    ...round(2), rounds: [round(1), round(2)], commit: '81d0c3f5e6a7',
    tests: [{ ...LOOK, changed: 'The line no longer breaks on a narrow screen. The price is at the right edge.', earlier: { fileId: `${ID}.manual-1`, round: 1, words: SAW, images: [{ n: 1, text: ON_PICTURE }] } }, MAIL],
  });
  const gates = {
    kind: 'rows', rows: [row(kit), row(kit, { ...ORDERS, n: 2, kind: 'after', version: '2.4.0', tests: 1, minutes: 190, manual: { record: '9b27c4e0', kind: 'after', round: 2, tests: 1, version: '2.4.0' } })],
    features: [{ record: 'c40d18aa', repoName: 'demo-docs', branch: 'docs/delivery', later: ['The price is right for an order to another country'], open: [] }],
  };
  const size = { width: 1080, height: 720 };
  const sent = [
    row(kit, { minutes: 1_500, state: 'answered', decided: kit.data.ago(1_440), answers: { failed: 1, open: 1 } }),
    row(kit, { n: 2, minutes: 90, state: 'answered', decided: kit.data.ago(70), answers: { passed: 1, skipped: 1 } }),
  ];

  return {
    section: { html: kit.sidebar(['manualTests'], { gates, otherGates: [], gateAsker: (one) => (one.repoName === 'demo-shop' ? 'shop-cart' : 'api-orders') }), width: 360, height: 900, cut: '.sec-manualTests' },
    build: { html: drawn(page(kit)), ...size, height: 545 },
    answer: { html: drawn(page(kit), { draft: failed, step: '1', then: show({ id: 'look', text: ON_PICTURE }) }), ...size, height: 955 },
    again: { html: drawn(second, { step: '1', then: show({ slot: `${ID}.manual-1/1`, text: ON_PICTURE }) }), ...size, height: 985 },
    log: { html: kit.log([], { messages: [{ type: 'gates', html: gateLogHtml({ kind: 'rows', rows: sent, features: [] }, []) }], tab: 'gates', then: "document.querySelector('[data-unfold]').click();" }), width: 1000, height: 420 },
  };
}
