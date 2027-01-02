/** The part of Setup, MCP server that names the folders, and the same part when the chosen folder is not there. */
const KEEP = `
  const heads = [...document.querySelectorAll('#cpane-setup-mcp h3')]; const first = heads.find((one) => one.textContent === 'Where this window keeps its data');
  const last = document.querySelector('#cpane-setup-mcp [data-command="moveDataDirectory"]'); const box = document.createElement('div'); box.id = 'folders'; box.style.cssText = 'margin: 24px 0; padding: 1px 0'; first.before(box);
  for (let one = first; one !== null; ) { const next = one === last ? null : one.nextSibling; box.append(one); one = next; }`;

export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const server = { server: { kind: 'known', version: '3.5.0', remembered: false, updateOffered: false }, latestServerVersion: '3.5.0' };
  const settings = { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS };
  const storage = (directory, source) => ({ directory, side: '', ignoredSide: '', refusal: '', notes: [], alsoWatched: [], env: {}, source });
  const store = (key, label, folder, minutes, more) => ({ key, label, folder, newest: kit.data.ago(minutes), state: 'ready', ...more });
  const places = {
    here: 'WSL: Debian', result: undefined,
    stores: [
      store('own', 'WSL: Debian', '/home/alex/coai-data', 60 * 24 * 6, { own: true, here: true, claude: false }),
      store('claude', 'WSL: Debian', '/home/alex/.local/share/coai-mcp', 45, { here: true, claude: true }),
    ],
  };
  const folder = '/mnt/nas/coai';
  const finding = { key: 'coai.dataDirectory', place: 'setup/mcp', value: folder, family: 'posix', state: 'missing', owner: '' };
  const missing = kit.settings('setup/mcp', { ...server, settings, hostFamily: 'posix', storage: storage(folder, 'this side'), pathFindings: [finding] }, { then: KEEP });

  return {
    places: { html: kit.settings('setup/mcp', { ...server, settings, hostFamily: 'posix', storage: storage('/home/alex/coai-data', 'this side'), places }, { then: KEEP }), width: 860, height: 1400, cut: '#folders' },
    missing: { html: missing, width: 860, height: 410 },
  };
}
