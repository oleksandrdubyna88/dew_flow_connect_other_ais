/** What a picture of the changes from here shows: one server of an admin, with an update of codex on its way, or the list of codex with a name added. */
function managed(kit) {
  const { draftOf } = kit.from('teamModelDraft.js');
  const now = kit.data.NOW;
  const slots = { total: 2, ready: 2, coolingDown: 0, needsSignIn: 0 };
  const cli = (id, models, version) => ({ id, runtime: id, models, slots, health: { cliFound: true, version, note: '' } });
  const vendors = [cli('claude', ['opus', 'sonnet'], '2.1.358'), cli('codex', ['gpt-6.3-astra', 'gpt-6.3-mini'], '0.180.0'), cli('antigravity', ['gemini-4-neon-low'], '1.6.7')];
  const newest = { claude: { version: '2.1.358', reading: false }, codex: { version: '0.181.0', reading: false }, antigravity: { version: '1.6.7', reading: false } };
  const closed = Object.fromEntries(vendors.map(({ id, models }) => [id, { open: false, saving: false, changed: false, known: [], draft: draftOf(models) }]));
  const typed = { ...draftOf(vendors[1].models), ticked: [...vendors[1].models, 'gpt-6.4-astra'], added: ['gpt-6.4-astra'] };
  const operation = { id: 'op', runtime: 'codex', kind: 'update', by: 'alex@example.com', startedUtc: new Date(now - 60_000).toISOString(), step: 'trying', from: '0.180.0', to: '0.181.0', reason: '' };
  const settings = { ...kit.from('settingsShape.js').DEFAULTS, conventionsSource: kit.data.CONVENTIONS };
  const page = (running, lists) => kit.settings('setup/team', {
    settings,
    teamServers: [{
      server: { id: 'team', name: 'Demo team', url: 'https://coai.example.com' }, email: 'alex@example.com', problem: '', stale: false, contract: 99,
      catalog: { serverVersion: '1.9.0', isAdmin: true, error: '', platform: 'linux-x64', modelsRevision: 'r', vendors, manage: { models: true, modelsNote: '', clis: true, clisNote: '', previous: { codex: '0.179.0' }, ...running } },
      manage: { now, newest, asking: '', refusal: '', lists },
    }],
  }, { then: "document.documentElement.style.colorScheme = 'dark'; const open = document.querySelector('.ts-list'); if (open) { open.parentElement.id = 'open-list'; open.parentElement.style.marginTop = '16px'; }" });

  return {
    clis: { html: page({ operation }, closed), width: 820, height: 900, cut: '.ts-row' },
    models: { html: page({}, { ...closed, codex: { ...closed.codex, open: true, changed: true, draft: typed } }), width: 820, height: 900, cut: '#open-list' },
  };
}

/** Setup › Team servers with one server signed in, and the prices of its subscriptions; and what an admin changes from there. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const server = { id: 'team', name: 'Demo team', url: 'https://coai.example.com' };
  const vendor = (id, slots) => ({ id, runtime: id, models: [], slots });

  return {
    servers: {
      html: kit.settings('setup/team', {
        settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS },
        teamServers: [{
          server, email: 'alex@example.com', problem: '', stale: false, contract: 99,
          catalog: { serverVersion: '1.9.0', isAdmin: false, vendors: [vendor('codex', { total: 3, ready: 2, coolingDown: 1, needsSignIn: 0 }), vendor('claude', { total: 2, ready: 2, coolingDown: 0, needsSignIn: 0 })] },
        }],
        planPrices: { 'team/codex': 200 },
      }, { then: "document.documentElement.style.colorScheme = 'dark'; document.querySelector('#cpane-setup .tabs')?.remove();" }),
      width: 820, height: 800, cut: '#cpane-setup-team',
    },
    ...managed(kit),
  };
}
