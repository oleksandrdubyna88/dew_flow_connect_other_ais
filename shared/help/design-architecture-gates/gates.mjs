/** Made-up gate files of demo-shop: the rows that the server would list, and the page that Claude would draw. */
import fs from 'node:fs';

const FIXTURE = new URL('../../../src_vs_code/src/test/fixtures/gate-design.html', import.meta.url);
const fixture = () => fs.readFileSync(FIXTURE, 'utf8').replaceAll('\r\n', '\n');
/** The policy of each page names the hashes of its scripts, and its fonts name a distribution: both look like something real to the check of the pictures, and neither changes the look. */
export const plain = (html) => html.replace(/(?:<|&lt;)meta http-equiv=(?:"|&quot;)Content-Security-Policy.*?(?<!-)(?:>|&gt;)/g, '').replaceAll(/, ?Ubuntu/g, '');
const drawn = () => plain(fixture());
const esc = (text) => text.replaceAll('&', '&amp;').replaceAll('"', '&quot;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');

export const CARDS = [
  { id: 'v1', name: 'A line above the total', summary: 'The delivery price is a line of its own, like a product.', good: ['You see how the total is made.'], bad: ['The list gets one line longer.'], effort: 'small', risk: 'low' },
  { id: 'v2', name: 'A note under the total', summary: 'The total stays as it is. A note under it names the delivery.', good: ['The list stays short.'], bad: ['The note is easy to miss.'], effort: 'small', risk: 'low' },
];
const STORE_CARDS = [
  { id: 'v1', name: 'A table in the database', summary: 'The prices are in a table of their own.', good: ['A price changes without a release.'], bad: ['One more table to look after.'], effort: 'medium', risk: 'low' },
  { id: 'v2', name: 'A file beside the code', summary: 'The prices are in a file of the product.', good: ['Nothing new to look after.'], bad: ['Each new price needs a release.'], effort: 'small', risk: 'medium' },
];

/** One file as the server lists it; `over` changes its state. */
export function gateRow(kit, over = {}) {
  const [page, frame] = [...fixture().matchAll(/'(sha256-[^']{44})'/g)].map((found) => found[1]);

  return {
    fileId: '7c2e9a41.design-1', gate: 'design', repo: kit.data.REPOS.shop, branch: kit.data.BRANCHES.cart, title: 'The delivery price in the cart', created: kit.data.ago(12),
    state: 'waiting', path: '/home/alex/gates/7c2e9a41.design-1.html', sha256: 'a'.repeat(64), pageScriptHash: page, frameScriptHash: frame, cards: CARDS, recommended: 'v1', takesPictures: true, ...over,
  };
}
export const architectureRow = (kit, over = {}) => gateRow(kit, { fileId: '5b1d3f60.architecture-1', gate: 'architecture', repo: kit.data.REPOS.api, branch: 'feat/delivery-prices', title: 'Where the delivery prices are kept', created: kit.data.ago(25), cards: STORE_CARDS, ...over });

const CSS = `.shop{width:560px;font:14px "Segoe UI",sans-serif;color:#ddd;background:#252526;border:1px solid #3c3c3c;border-radius:6px;padding:16px 20px}
.shop h1{font-size:18px;margin:0 0 12px}.r{display:flex;justify-content:space-between;padding:9px 0;border-bottom:1px solid #3c3c3c}.t{font-weight:600;font-size:16px;border:0}
.n{color:#aaa;font-size:13px;padding:2px 0 8px}.b{display:inline-block;margin-top:12px;background:#0e639c;color:#fff;border-radius:4px;padding:8px 18px}`;
const goods = '<div class="r"><span>Blue cup × 2</span><span>18.00</span></div><div class="r"><span>Tea, 250 g</span><span>7.50</span></div>';
const cart = (inside) => `<section class="coai-screen" data-screen="The cart"><div class="shop"><h1>Your cart</h1>${goods}${inside}<span class="b">Pay</span></div></section>`
  + '<section class="coai-screen" data-screen="An empty cart"><div class="shop"><h1>Your cart</h1><div class="n">There is nothing in it yet.</div></div></section>';
const total = (sum) => `<div class="r t"><span>Total</span><span>${sum}</span></div>`;
const VIEWS = {
  today: cart(total('25.50')),
  v1: cart(`<div class="r" data-change="added"><span>Delivery</span><span>4.90</span></div><div data-change="changed">${total('30.40')}</div>`),
  v2: cart(`${total('25.50')}<div class="n" data-change="added">+ 4.90 for the delivery, added when you pay</div>`),
};

/** The gate page with the cart in it, opened on the variant `first`. */
export function gatePage(first = 'v1') {
  let html = drawn().replace('data-first="v1"', `data-first="${first}"`).replaceAll('Gate files in the sidebar', 'The delivery price in the cart').replaceAll('repo · feat/gates', 'demo-shop · feat/cart-total')
    .replaceAll('data-width="960" data-height="600"', 'data-width="640" data-height="400"')
    .replaceAll('Variant 1 · Variant v1', `Variant 1 · ${CARDS[0].name}`).replaceAll('Variant 2 · Variant v2', `Variant 2 · ${CARDS[1].name}`)
    .replace('the sidebar gets two sections', 'people see the delivery price before they pay')
    .replace('Nobody sees which gate waits.', 'People learn the price of the delivery only after they press Pay. Some of them leave then.')
    .replace('The sidebar shows gate files.', 'The cart names the price of the delivery.')
    .replace('Two lists replace two old ones.', 'The cart asks for the price as soon as the address is known.')
    .replace('The coai sidebar.', 'The cart page. The order page stays as it is.')
    .replace('It is the clearest.', 'It is the clearest.')
    .replace('Two lists or one.', 'A line in the list, or a note under the total.').replace('Two lists are clearer.', 'The line is hard to miss.').replace('One list is shorter.', 'The list gets longer.')
    .replace('Space against clarity.', 'Room against clarity.').replace('The owner reads per gate.', 'A surprise at the end costs orders.');
  for (const [i, card] of CARDS.entries()) {
    html = html.replace(new RegExp(`(data-card="v${i + 1}">.*?</h3>)<p>.*?</p>(.*?)<ul class="coai-good">.*?</ul><ul class="coai-bad">.*?</ul>`), `$1<p>${card.summary}</p>$2<ul class="coai-good"><li>${card.good[0]}</li></ul><ul class="coai-bad"><li>${card.bad[0]}</li></ul>`);
  }

  return html.replace(/<div data-view="(\w+)" data-name="([^"]*)" data-screens="[^"]*" data-srcdoc="([^"]*)"/g, (_whole, view, _name, doc) => {
    const names = { today: 'Today', v1: `Variant 1 · ${CARDS[0].name}`, v2: `Variant 2 · ${CARDS[1].name}` };
    const inside = doc.replace(/&lt;section class=&quot;coai-screen&quot;[\s\S]*&lt;\/section&gt;/, () => esc(VIEWS[view])).replace('&lt;/head&gt;', () => esc(`<style>${CSS}</style></head>`));

    return `<div data-view="${view}" data-name="${names[view]}" data-screens="${esc('["The cart","An empty cart"]')}" data-srcdoc="${inside}"`;
  });
}
