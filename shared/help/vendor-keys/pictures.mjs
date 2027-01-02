/** Setup › Vendor keys with one model that needs a key, and the table of the CLIs. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const row = (id, runtime, more = {}) => ({ id, runtime, model: '', enabled: true, plan: true, code: true, baseUrl: '', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0, ...more });
  const vendors = [row('codex', 'codex'), row('claude', 'claude', { model: 'opus' }), row('claude-2', 'claude', { model: 'sonnet' }), row('antigravity', 'antigravity', { enabled: false }), row('deepseek', 'api', { model: 'deepseek-chat', baseUrl: 'https://api.example.com/v1' })];

  return {
    keys: {
      html: kit.settings('setup/keys', {
        settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS, credsKey: 'made-up-key-of-one-entry' },
        vendors, catalogRows: vendors,
        cliStatus: { codex: { installed: '0.171.0', latest: '0.172.0' }, claude: { installed: '2.1.335', latest: '2.1.335' }, antigravity: { installed: '1.5.14', latest: '1.5.14' } },
      }, { then: "document.documentElement.style.colorScheme = 'dark'; document.querySelector('#cpane-setup .tabs')?.remove(); document.querySelector('#cpane-models')?.remove();" }),
      width: 760, height: 800, cut: '#cpane-setup-keys',
    },
  };
}
