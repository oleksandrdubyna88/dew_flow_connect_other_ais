/** The card of a local model with the engine coai found, and the warning about an engine on another machine. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const row = (more) => ({ id: 'local', runtime: 'local', model: 'qwen3-coder:30b', enabled: true, plan: true, code: true, baseUrl: '', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0, ...more });
  const engine = {
    kind: 'ollama', probeUrl: 'http://localhost:11434', apiBaseUrl: 'http://localhost:11434/v1', reachable: true, status: '0.30.1',
    models: [{ id: 'qwen3-coder:30b', detail: '30.5B · Q4_K_M · 18.6 GB' }, { id: 'gemma3:12b', detail: '12.2B · Q4_K_M · 8.1 GB' }],
  };
  const codex = { id: 'codex', runtime: 'codex', model: '', enabled: true, plan: true, code: true, baseUrl: '', executablePath: '', pricePerMillionIn: 0, pricePerMillionOut: 0 };
  const page = (local, then) => kit.settings('models', {
    settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS, consult: { ...DEFAULTS.consult, byCaller: {} } },
    vendors: [local, codex], catalogRows: [local, codex],
    server: { kind: 'known', version: '3.6.0', remembered: false, updateOffered: false }, latestServerVersion: '3.6.0',
    serverFeatures: ['systemPrompt', 'timeoutMinutes', 'maxPromptKib', 'cliEffort', 'apiStream', 'consultantRow', 'fastMode'],
    localEngines: { local: engine },
  }, { then: `document.documentElement.style.colorScheme = 'dark'; document.querySelector('[data-model-card="local"]').style.marginTop = '20px'; document.querySelectorAll('[placeholder*="11434"]').forEach((field) => { field.placeholder = ''; }); ${then}` });

  return {
    card: { html: page(row({ maxPromptKib: 90 }), ''), width: 800, height: 1200, cut: '[data-model-card="local"]' },
    away: { html: page(row({ name: 'Model in the office', baseUrl: 'http://gpu.example.com:8000/v1' }), ''), width: 800, height: 1200, cut: '[data-model-card="local"] .card-top' },
  };
}
