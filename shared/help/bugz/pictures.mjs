/** The sidebar section Bugz after one run: pairs wait to be read, and some kept ones wait to be sent. */
export async function pictures(kit) {
  const { EMPTY_CORPUS } = kit.from('roundsDb.js');
  const corpus = {
    ...EMPTY_CORPUS, read: true, sendable: 6, funnel: { ...EMPTY_CORPUS.funnel, collected: 18, unprocessed: 0 },
    lastRun: { ...EMPTY_CORPUS.lastRun, id: 'run-1', state: 'done', picked: 42, collected: 18, skipped: 23, failed: 1 },
  };
  const raw = { vendors: [{ id: 'local', enabled: true, runtime: 'local', model: 'qwen3-coder', plan: false, code: false, uses: ['bugz'] }], bugzModel: 'local/qwen3-coder', bugzServer: 'https://bugs.example.com' };
  const settings = kit.from('settingsShape.js').settingsFrom((key) => raw[key]);

  return { section: { html: kit.sidebar(['bugz'], { bugz: corpus, settings, vendors: kit.from('vendors.js').vendorsFrom(raw.vendors) }), width: 360, height: 1100, cut: '.sec-bugz' } };
}
