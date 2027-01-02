/** One entry of the list as the help shows it; the entry is written here, so that a change of the list does not change this picture. */
const ENTRY = {
  id: 'database-is-locked', seen: 'database is locked', where: 'outside: SQLite says it', article: 'where-your-data-lives',
  means: 'Another process of coai is writing to the database at this moment.',
  check: 'Look whether coai runs in a second VS Code window or in a second AI session.',
  do: 'Wait a minute. Look whether the step is done already, for example with the tool `status`. Repeat it only if it is not.',
  askPersonWhen: 'It is still there after ten minutes. Ask which VS Code windows and AI sessions are open. Do not end a process yourself.',
};

export async function pictures(kit) {
  const { renderHelpHtml } = kit.from('helpPage.js');
  const { HELP_SECTIONS } = kit.from('helpSource.js');
  const body = { title: 'When something goes wrong: for your AI', words: [], ...Object.fromEntries(HELP_SECTIONS.map((section) => [section, 'Text.'])) };
  const catalog = { groups: [{ id: 'ai', title: 'For your AI' }], articles: [{ id: 'ai-errors', group: 'ai', oldIds: [], body, pictures: {}, fallback: false }], errors: [ENTRY] };
  const html = renderHelpHtml({ language: 'en', catalog }).replace(/(nonce[-=]"?)[A-Za-z0-9+/=_-]{8,}/g, '$1render');

  return { entry: { html: kit.page(html, { then: "document.querySelector('[data-open=\"ai-errors\"]').click();" }), width: 760, height: 1400, cut: 'section.error' } };
}
