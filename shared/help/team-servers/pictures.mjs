/** Setup › Team servers with one server signed in, and the prices of its subscriptions. */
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
  };
}
