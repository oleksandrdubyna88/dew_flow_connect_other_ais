/** The Backup block of Setup, MCP server: after a good backup, and while the backup drive is not connected. */
const CUT = `
  const head = [...document.querySelectorAll('#cpane-setup-mcp h3')].find((one) => one.textContent.trim() === 'Backup'); const block = document.createElement('div'); block.id = 'backup-block';
  block.style.cssText = 'margin: 24px 0; padding: 1px 0'; head.before(block);
  for (let one = head; one !== null && !(one !== head && one.nodeName === 'H3'); ) { const next = one.nextSibling; block.append(one); one = next; }`;

export async function pictures(kit) {
  const { DEFAULTS } = kit.from('settingsShape.js');
  const { DATA_BACKUP_FEATURE } = kit.from('backupView.js');
  const folder = '/mnt/nas/backups';
  const settings = { ...DEFAULTS, conventionsSource: kit.data.CONVENTIONS, backupDirectory: folder };
  const MB = 1024 * 1024;
  const good = { startedUtc: '2027-01-13T05:02:10Z', endedUtc: '2027-01-13T05:02:48Z', files: 1284, bytes: 412 * MB, copiedFiles: 37, copiedBytes: 9.4 * MB };
  const base = { schedule: 'daily', problem: '', folder, home: `${folder}/coai-backups/default`, hasSeries: true, due: false, dueReason: '', lastSuccess: good, lastAttempt: undefined, run: 'none', running: undefined };
  const shown = (status) => kit.settings('setup/mcp', { settings, backup: { probe: { kind: 'status', status }, features: [DATA_BACKUP_FEATURE], scheduleSetting: 'daily', folderSetting: folder, action: undefined } }, { then: CUT });
  const failed = { ...base, lastAttempt: { result: 'failed', reason: 'folder-missing', sentence: `The backup folder ${folder} was not found.`, startedUtc: '2027-01-14T05:01:00Z', endedUtc: '2027-01-14T05:01:02Z', failuresInARow: 1 } };

  return {
    backup: { html: shown(base), width: 860, height: 1800, cut: '#backup-block' },
    missing: { html: shown(failed), width: 860, height: 1800, cut: '#backup-block' },
  };
}
