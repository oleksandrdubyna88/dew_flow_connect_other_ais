/** The first page of the help with a few articles, written here, so that a change of another article does not change this picture. */
const GROUPS = [['gates', 'Gates'], ['settings', 'Settings and your data'], ['ai', 'For your AI']];
const ARTICLES = [
  ['the-gate', 'gates', 'The gate: what stops your AI, and what lets it go on', 'After each review round the gate says whether your AI may go on. It looks at the findings and at how serious they are.'],
  ['limits', 'gates', 'Limits: rounds, time and how many at once', 'The limits say how long a review may take and how many models work at the same time.'],
  ['backing-up-your-data', 'settings', 'Back up your data, and restore it', 'coai can copy its whole data folder to another drive, once or twice a day or when you press a button. Each copy is a restore point.'],
  ['this-side', 'settings', 'Windows and WSL on one PC: settings for each side', 'A side is one place where VS Code runs its extensions: Windows itself, one WSL distro, or a remote computer.'],
  ['ai-errors', 'ai', 'When something goes wrong: for your AI', 'The messages of coai that say something did not work, each with what it means and what to do.'],
];

export async function pictures(kit) {
  const { renderHelpHtml } = kit.from('helpPage.js');
  const { HELP_SECTIONS } = kit.from('helpSource.js');
  const body = (title, lead) => ({ title, words: [], ...Object.fromEntries(HELP_SECTIONS.map((section) => [section, lead])) });
  const catalog = { groups: GROUPS.map(([id, title]) => ({ id, title })), articles: ARTICLES.map(([id, group, title, lead]) => ({ id, group, oldIds: [], body: body(title, lead), pictures: {}, fallback: false })), errors: [] };
  const html = renderHelpHtml({ language: 'en', catalog }).replace(/(nonce[-=]"?)[A-Za-z0-9+/=_-]{8,}/g, '$1render');

  return { index: { html: kit.page(html), width: 820, height: 640 } };
}
