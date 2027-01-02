/** The sidebar section Notifications, the page with its tabs, and the tab of secret findings. */
function pageOf(kit, tab) {
  const { parseNotifications } = kit.from('notifications.js');
  const { group, NOTHING_READ } = kit.from('notificationsRead.js');
  const { notificationsPageHtml } = kit.from('notificationsPage.js');
  const row = (minutes, over) => ({ utc: kit.data.ago(minutes), pid: 4100, seq: minutes, class: 'failure', source: 'providers', code: 'x', title: '', detail: '', cure: '', subject: '', ...over });
  const records = [
    ...[12, 14, 19, 25].map((m) => row(m, { code: 'reviewer-did-not-start', title: 'The reviewer Antigravity could not start.', detail: 'agy is not signed in.', cure: 'Run agy in a terminal and sign in.', subject: 'antigravity' })),
    row(95, { source: 'update', code: 'update-failed', title: 'The update of coai-mcp could not be downloaded.', detail: 'The network did not answer.', cure: 'Check the network and press Update again.' }),
    row(300, { source: 'speech', code: 'model-missing', title: 'The speech model is not on this PC.', cure: 'Open Settings, Speech and Phrases, and download it.' }),
    row(40, { class: 'confirmation', source: 'rounds', code: 'remove-vendor', title: 'Remove the model Kimi from the list?' }),
    row(61, { class: 'outcome', source: 'export', code: 'export-done', title: 'Two rounds were written to coai-rounds.csv.' }),
    row(200, { class: 'refusal', source: 'bugsKeys', code: 'bugz-key-needs-a-server', title: 'Set the Bugz server for this side first.' }),
    row(33, { class: 'failure', source: 'role-jobs', code: 'instructions-secret', title: 'Role job job-7 (Coder): the instruction step printed text the redactor flags (1 finding)', detail: 'Found: password at line 14.', cure: 'Change the step so that it prints nothing of the kind, and rotate what it printed if that was real.', subject: 'job-7',
      findings: [{ class: 'password', line: 14, context: 'shop database password [password]' }] }),
  ].sort((a, b) => (a.utc < b.utc ? 1 : -1));
  const arrivals = parseNotifications(records.map((one) => JSON.stringify(one)).join('\n')).map((record, at) => ({ record, at, ledger: 'server' }));
  const html = notificationsPageHtml({ rows: group(arrivals, NOTHING_READ), dataDir: '/home/alex/coai-data', older: false, loaded: arrivals.length, generation: 1 }, 'render');

  return kit.page(html, { then: tab === undefined ? '' : `document.querySelector('[data-tab="${tab}"]').click();` });
}

export async function pictures(kit) {
  return {
    section: { html: kit.sidebar(['notifications'], { notifications: { readable: true, anyRecords: true, unread: 3, more: false, older: false } }), width: 360, height: 900, cut: '.sec-notifications' },
    page: { html: pageOf(kit), width: 1100, height: 620 },
    secrets: { html: pageOf(kit, kit.from('notificationsRead.js').SECRET_TAB), width: 1100, height: 520 },
  };
}
