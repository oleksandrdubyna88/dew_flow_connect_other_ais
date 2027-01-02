/** Models: one whole card, the filters above the cards, and a card that coai-mcp cannot run. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const row = (id, runtime, model, more = {}) => ({ id, runtime, model, enabled: true, plan: true, code: true, baseUrl: '', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0, ...more });
  const claude = row('claude', 'claude', 'opus', { name: 'Claude, careful', effort: 'high', uses: ['consultant', 'chat'], feature: true, maxPromptKib: 400 });
  const vendors = [
    claude,
    row('codex', 'codex', '', { uses: ['consultant', 'qconsult'] }),
    row('antigravity', 'antigravity', 'gemini-4-neon-high', { uses: ['qconsult', 'chat'] }),
    row('grok', 'api', 'grok-4.7', { plan: false, baseUrl: 'https://api.example.com/v1', dialect: 'xai' }),
    row('local', 'local', 'qwen3-coder:30b', { plan: false, code: false, uses: ['bugz'] }),
    row('vibe', 'vibe', 'mistral-medium-3.5', { enabled: false }),
  ];
  const fine = (id) => ({ provider: id, auth: 'own sign-in', note: '' });
  const state = (rows) => ({
    settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS, consult: { ...DEFAULTS.consult, byCaller: {} } },
    vendors: rows, catalogRows: rows,
    server: { kind: 'known', version: '3.6.0', remembered: false, updateOffered: false }, latestServerVersion: '3.6.0',
    serverFeatures: ['systemPrompt', 'timeoutMinutes', 'maxPromptKib', 'cliEffort', 'apiStream', 'consultantRow', 'fastMode'],
    cliStatus: { claude: { installed: '2.1.335', latest: '2.1.335' }, codex: { installed: '0.171.0', latest: '0.172.0' } },
    providers: { asked: true, answered: true, notes: { unrecognised: [], vaultNote: '', vaultKeys: [], vault: 'read', settingProblems: [] },
      reported: { claude: fine('claude'), antigravity: fine('antigravity'), codex: { provider: 'codex', auth: 'unavailable', note: 'codex was not found on the PATH' } } },
  });
  const dark = "document.documentElement.style.colorScheme = 'dark';";

  return {
    card: { html: kit.settings('models', state([claude, vendors[1]]), { then: dark }), width: 800, height: 1100, cut: '[data-model-card="claude"]' },
    filters: {
      html: kit.settings('models', state(vendors), { then: `${dark} const filters = document.querySelector('.filters'); const bar = document.querySelector('.toolbar'); const both = document.createElement('div'); both.id = 'both'; both.style.paddingTop = '12px'; bar.before(both); both.append(bar, filters); document.querySelectorAll('[data-model-card]').forEach((one) => one.remove());` }),
      width: 1000, height: 700, cut: '#both',
    },
    refused: {
      html: kit.settings('models', state([vendors[1], claude]), { then: `${dark} document.querySelector('[data-model-card="codex"]').style.marginTop = '20px';` }),
      width: 800, height: 700, cut: '[data-model-card="codex"] .card-top',
    },
  };
}
