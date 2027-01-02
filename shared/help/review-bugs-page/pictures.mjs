/** The Review bugs page: the list of pairs, and one pair open. */
const before = `function m0(p0, p1) {
  let v0 = 0;
  for (const v1 of p0) { v0 += v1.f0; }
  if (p1) { v0 += p1.f1; }
  return v0 + p1.f1;
}`;
const after = `function m0(p0, p1) {
  let v0 = 0;
  for (const v1 of p0) { v0 += v1.f0; }
  return p1 ? v0 + p1.f1 : v0;
}`;

const pairs = (kit) => [
  { findingId: 1, symbolName: 'cartTotal', severity: 'Major', category: 'Reliability', title: 'The delivery price is added twice', file: 'src/cart/total.ts', line: 42, keep: -1, why: 'The total already holds the delivery price when the cart has one. It is added again at the end.', fix: 'Add the delivery price in one place.', comment: 'A good example of a sum that is counted twice.' },
  { findingId: 2, symbolName: 'sortOrders', severity: 'Major', category: 'Reliability', title: 'Two orders of one second change their places', file: 'src/orders/list.ts', line: 30, keep: 1 },
  { findingId: 3, symbolName: 'readCity', severity: 'Major', category: 'Reliability', title: 'An empty address stops the page', file: 'src/address/city.ts', line: 11, keep: -1 },
  { findingId: 4, symbolName: 'label', severity: 'Major', category: 'Performance', title: 'The name is read again for every line', file: 'src/cart/line.ts', line: 18, keep: 0 },
].map((one) => ({
  language: 'typescript', skeletonBefore: before, skeletonAfter: after, repoPath: kit.data.REPOS.shop, headSha: '4f1c9a27', fixSha: 'b83e60d5', why: '', fix: '', comment: '', sentUtc: '', commentLost: '', ...one,
}));

export async function pictures(kit) {
  const { reviewPageHtml } = kit.from('bugzReviewPage.js');
  const { callsBlock } = kit.from('callsBlock.js');
  const page = (some, expanded) => kit.page(reviewPageHtml({ pairs: some, nonce: 'render', expanded: new Set(expanded), calls: new Map(expanded.map((id) => [id, callsBlock(id, { phase: 'unasked' })])) }));

  return {
    list: { html: page(pairs(kit), []), width: 900, height: 420 },
    pair: { html: page(pairs(kit).slice(0, 1), [1]), width: 1000, height: 900 },
  };
}
