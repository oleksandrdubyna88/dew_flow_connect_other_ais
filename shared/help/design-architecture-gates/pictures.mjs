/** The two lists of the sidebar, the settings of the gates, and the gate page: choosing a variant, and a screenshot in the note. */
import { architectureRow, gatePage, gateRow, plain } from './gates.mjs';

/** What a person would paste: a piece of the cart with the line that is asked about. */
const SHOT = `data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="600" height="230"><rect width="600" height="230" fill="#252526"/><g font-family="Segoe UI,sans-serif" font-size="24" fill="#ddd"><text x="24" y="48">Tea, 250 g</text><text x="500" y="48">7.50</text><path d="M24 72h552M24 142h552" stroke="#3c3c3c"/><text x="24" y="116">Delivery</text><text x="500" y="116">4.90</text><text x="24" y="190" font-weight="600">Total</text><text x="488" y="190" font-weight="600">30.40</text></g><rect x="12" y="82" width="576" height="52" rx="10" fill="none" stroke="#f85149" stroke-width="5"/></svg>')}`;
const NOTE = 'Please keep the line, but say when the delivery comes.';
const WORDS = 'Write the day here: “Delivery on Friday”.';

export async function pictures(kit) {
  const { gatePanelHtml } = kit.from('gatePanelPage.js');
  const { storedPage } = kit.from('gatePageShown.js');
  const { DEFAULTS } = kit.from('settingsShape.js');
  const row = gateRow(kit);
  const file = `${row.fileId} ${row.sha256}`;
  const page = ({ first = 'v1', of = row, state, then = '', texts = 'hidden', pictures = 0 }) =>
    kit.page(plain(gatePanelHtml({ nonce: 'render', row: of, page: storedPage(of, gatePage(first)), language: 'en', session: 'shop-cart', view: { texts, screens: 'list' }, pictures })), { state: state ?? undefined, then });
  const pasted = `window.dispatchEvent(new MessageEvent('message', { data: { type: 'pictures', images: [{ n: 1, src: ${JSON.stringify(SHOT)} }] } }));`;
  const note = (text, words) => ({ file, picked: 'v1', note: text, pictures: words === undefined ? [] : [{ n: 1, text: words }] });
  const size = { width: 1000, height: 560 };
  const gates = { kind: 'rows', rows: [row, architectureRow(kit)] };

  return {
    sidebar: { html: kit.sidebar(['designGates', 'architectureGates'], { gates, otherGates: [], gateAsker: (row) => (row.gate === 'design' ? 'shop-cart' : 'api-orders') }, { then: "const all = [...document.querySelectorAll('.sec-designGates, .sec-architectureGates')]; const box = document.createElement('div'); box.id = 'both'; all[0].before(box); box.append(...all);" }), width: 360, height: 900, cut: '#both' },
    settings: { html: kit.settings('reviews/stages', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS } }, { then: "document.querySelectorAll('[data-pane=\"reviews/stages\"] .role-group').forEach((group, i) => { if (i !== 5) { group.remove(); } });" }), width: 900, height: 1400, cut: '[data-pane="reviews/stages"] .role-group' },
    texts: { html: page({ texts: 'narrow' }), width: 1000, height: 986 },
    choose: { ...size, frames: [
      { html: page({}), ms: 2200 },
      { html: page({ first: 'v2' }), ms: 2200 },
      { html: page({ then: "document.querySelector('[data-choice=\"v1\"]').click();" }), ms: 2000 },
      { html: page({ of: gateRow(kit, { state: 'chosen', chosen: 'v1', by: 'person', decided: kit.data.ago(0), note: '' }) }), ms: 2600 },
    ] },
    screenshot: { ...size, frames: [
      { html: page({ state: note(NOTE) }), ms: 2000 },
      { html: page({ state: note(NOTE), pictures: 1, then: pasted }), ms: 2200 },
      { html: page({ state: note(NOTE, WORDS), pictures: 1, then: pasted }), ms: 2600 },
      { html: page({ state: note(NOTE, WORDS), pictures: 1, then: `${pasted} document.querySelector('.picture .thumb').click();` }), ms: 2200 },
    ] },
  };
}
