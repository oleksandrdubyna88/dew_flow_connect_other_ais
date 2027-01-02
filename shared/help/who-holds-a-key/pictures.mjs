/** Who holds a key: the list of keys, and a new key that nobody copied yet. */
const key = (id, note, sent, waiting, lastSeenMonth, revokedUtc) => ({ id, note, createdUtc: '2026-11-02T09:00:00Z', sent, waiting, lastSeenMonth, revokedUtc });
const ROWS = [key('k-103', 'workshop in January', 12, 3, '2027-01'), key('k-102', 'the shop team', 148, 0, '2027-01'), key('k-101', 'first try', 2, 0, '2026-11', '2026-12-01T10:00:00Z')];

export async function pictures(kit) {
  const { usersPageHtml } = kit.from('bugsKeysPage.js');
  const view = (rows) => ({ kind: 'keys', rows, total: rows.length, hasNext: false, hasBack: false, said: '', pagedPastTheEnd: false });
  const pending = { id: 'k-104', note: 'autumn course', key: 'example-key-not-a-real-one', server: 'https://bugs.example.com' };

  return {
    keys: { html: kit.page(usersPageHtml({ view: view(ROWS) }, 'render')), width: 900, height: 420 },
    'new-key': { html: kit.page(usersPageHtml({ view: view([key('k-104', 'autumn course', 0, 0), ...ROWS]), pending }, 'render')), width: 900, height: 520 },
  };
}
