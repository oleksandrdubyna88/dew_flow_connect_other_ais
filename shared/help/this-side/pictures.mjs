/** Setup, This side with three sides, and a model card with a path for each side; both are seen from a WSL window. */
export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const { DEFAULT_VENDORS, vendorsFrom } = kit.from('vendors.js');
  const day = 24 * 60 * 60 * 1000;
  const seen = (side, family, label, days) => ({ side, family, label, firstSeen: kit.data.NOW - 40 * day, lastSeen: kit.data.NOW - days * day });
  const sides = {
    here: { key: 'wsl', family: 'posix', label: 'WSL: Debian' }, mode: 'auto', now: kit.data.NOW,
    seen: [seen('wsl', 'posix', 'WSL: Debian', 0), seen('windows', 'windows', 'Windows', 1), seen('remote', 'posix', 'SSH', 12)],
  };
  const [card] = vendorsFrom([{ ...DEFAULT_VENDORS[0], id: 'codex', runtime: 'codex', enabled: true, executablePath: '/usr/local/bin/codex', executablePathBySide: { posix: '/usr/local/bin/codex', windows: 'C:\\Users\\alex\\tools\\codex.exe', mirrored: '/usr/local/bin/codex' } }]);
  const state = { settings: { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS }, sides, hostFamily: 'posix', vendors: [card] };

  return {
    'this-side': { html: kit.settings('setup/side', state), width: 760, height: 900, cut: '#cpane-setup' },
    'two-fields': { html: kit.settings('models', state, { then: "document.querySelectorAll('article.card details').forEach((one) => { one.open = true; });" }), width: 760, height: 1800, cut: 'article.card details:has([data-setting="executablePath"])' },
  };
}
