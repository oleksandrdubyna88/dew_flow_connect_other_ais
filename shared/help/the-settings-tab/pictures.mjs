/** The sidebar with its five sections, and a place of the Settings page. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const limits = kit.settings('reviews/limits', { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS } });

  return {
    sidebar: { html: kit.sidebar(['phrases'], { phrases: [{ id: 'a', name: 'Explain', text: 'Explain this in plain words.' }, { id: 'b', name: 'Run the tests', text: 'Run all the tests.' }] }), width: 360, height: 900, cut: 'body' },
    'settings-page': { html: limits, width: 900, height: 620 },
  };
}
