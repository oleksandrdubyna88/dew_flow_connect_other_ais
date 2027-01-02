/** The Phrases section of the sidebar, the tab where the list is edited, and the three steps from a press to a pasted sentence. */
const PHRASES = [
  { id: 'a', name: 'Explain', text: 'Explain this in plain words.' },
  { id: 'b', name: 'Your thoughts?', text: 'What do you think? Name what is weak in it.' },
  { id: 'c', name: 'Run the tests', text: 'Run all the tests and show me what failed.' },
  { id: 'd', name: 'Make a pull request', text: 'Make a pull request and wait until its checks are green.' },
];

export async function pictures(kit) {
  const { phrasesHtml } = kit.from('phrasesPage.js');

  return {
    section: { html: kit.sidebar(['phrases'], { phrases: PHRASES }), width: 360, height: 900, cut: '.sec-phrases' },
    editor: { html: kit.page(phrasesHtml({ rows: PHRASES.slice(0, 2), uiScale: 0, textTone: 0 }, 'render')), width: 900, height: 900 },
  };
}
