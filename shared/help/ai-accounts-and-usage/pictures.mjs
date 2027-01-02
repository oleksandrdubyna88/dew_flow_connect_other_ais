/** The page reads the clock itself: this stops it at the made-up now, in UTC, and holds the page to its width. */
export const stopped = (html, now, width) => html.replace('<head>', `<head><style>html { width: ${width}px; } body { box-sizing: border-box; }</style><script nonce="render">(() => { const Real = Date; window.Date = class extends Real { constructor(...a) { super(...(a.length ? a : [${now}])); } static now() { return ${now}; } };
  for (const part of ['FullYear', 'Month', 'Date', 'Day', 'Hours', 'Minutes', 'Seconds']) { Real.prototype['get' + part] = Real.prototype['getUTC' + part]; } })();</script>`);

/** The tab "AI accounts and usage" with made-up readings of two hosts: the page of the product, given the model that the product makes of them. */
export async function pictures(kit) {
  const { tableModel } = kit.from('remoteAccountsTable.js');
  const { accountsHtml } = kit.from('remoteAccountsPage.js');
  const { NOW } = kit.data;
  const at = (minutes) => NOW + minutes * 60_000;
  const claude = (email, plan, five, week, reset) => ({
    state: 'found', version: '2.1.5', email, org: 'Example Shop', plan,
    usage: { state: 'read', unmatched: 0, windows: [{ name: '5h', usedPercent: five, resetsAtMs: at(reset) }, { name: 'week', usedPercent: week, resetsAtMs: at(4_100) }] },
  });
  const codex = { state: 'found', version: '0.98.0', signInFile: true, email: 'sam@example.com', plan: 'plus', usage: { state: 'read', windows: [{ minutes: 300, usedPercent: 28, resetsAtMs: at(65) }, { minutes: 10_080, usedPercent: 41, resetsAtMs: at(5_900) }] } };
  const agy = { state: 'found', version: '1.5.12', signInFile: true, email: 'alex@example.com', usage: { state: 'read', windows: [{ group: 'gemini', window: '5h', leftPercent: 92, resetsAtMs: at(95) }, { group: 'gemini', window: 'weekly', leftPercent: 60, resetsAtMs: at(3_600) }] } };
  const read = (over) => ({ reading: { atMs: at(-3), read: { kind: 'read', claude: { state: 'absent' }, codex: { state: 'absent' }, agy: { state: 'absent' }, jqMissing: undefined, ...over } } });
  const model = tableModel({
    hosts: ['build-server', 'test-server'], standings: [], stopped: false, permission: { given: kit.data.ago(600) }, round: { kind: 'ended', endedMs: at(-3), read: 2, asked: 2 }, windows: true,
    memory: new Map([
      ['build-server', read({ claude: claude('alex@example.com', 'max', 56, 31, 130), codex })],
      ['test-server', read({ claude: claude('kim@example.com', 'team', 94, 77, 22), agy })],
    ]),
  });

  return {
    tab: {
      html: stopped(kit.page(accountsHtml('render'), { then: `window.dispatchEvent(new MessageEvent('message', { data: ${JSON.stringify({ type: 'model', model })} }));` }), NOW, 900),
      width: 900, height: 500,
    },
  };
}
