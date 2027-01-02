import { madeUp } from '../plans/pictures.mjs';

/** A conversation, and the tab Chat of Settings: both are the product's own pages. */
const PROVIDERS = [
  { id: 'gemini', label: 'Gemini', vendor: 'antigravity', caption: 'local · antigravity · keeps the conversation', models: [{ id: 'gemini-3.8-flash', label: 'Gemini 3.8 Flash' }] },
  { id: 'gpt', label: 'GPT', vendor: 'codex', caption: 'local · codex · keeps the conversation', models: [{ id: 'gpt-5.6', label: 'GPT-5.6' }] },
];
const PROMPTS = [
  { id: 'explain', name: 'Explain', text: 'Explain this in plain words.', main: true },
  { id: 'risks', name: 'What can go wrong?', text: 'Name what can go wrong here, the worst first.', main: false },
];
const MODELS = [
  { id: 'gemini', name: 'Gemini', runtime: 'antigravity', model: 'gemini-3.8-flash', main: true, startingPrompt: '', executablePath: '', baseUrl: '' },
  { id: 'gpt', name: 'GPT', runtime: 'codex', model: 'gpt-5.6', main: false, startingPrompt: 'Answer in five short points.', executablePath: '', baseUrl: '' },
];

export async function pictures(kit) {
  const { chatPageHtml, NO_MARKS } = kit.from('chatPage.js');
  const by = { id: 'antigravity', label: 'Gemini 3.8 Flash' };
  const chat = chatPageHtml({
    id: 'one', title: 'Cart total', passage: 'The total is now computed once, behind a memo that is keyed by the cart revision.', models: [], providers: PROVIDERS, providerId: 'gemini', chosenModelId: 'gemini', modelId: 'gemini-3.8-flash',
    promptPresets: PROMPTS, modelPresets: MODELS, promptId: 'explain', reask: '', canRetry: false, attached: '', spend: '~$0.0021', fromSession: true, asked: [], carryFrom: 0, running: false, capped: false, turn: 2, waiting: [], failure: '', draft: '',
    marks: NO_MARKS, access: 'text', agentOffered: false, uiScale: 0, textTone: 0,
    messages: [
      { role: 'you', text: 'Explain this in plain words.' },
      { role: 'model', model: by, text: 'The page remembers the **total** of the cart. It adds the prices up again only when the cart changes.\n\n- Faster: no sum on every click.\n- Safe: a new item always gives a new sum.' },
      { role: 'you', text: 'And when a price changes while the page is open?' },
      { role: 'model', model: by, text: 'Then the page shows the **old** total until the cart changes. Ask for the price to be part of the key too.' },
    ],
  }, 'render');
  const { chatSettingsFrom } = kit.from('chatSettings.js');
  const [base] = kit.from('test/panelPageHarness.js').panelState('reviewers').vendors;
  const rows = MODELS.map(({ startingPrompt, ...one }) => ({ ...base, ...one, enabled: true, uses: ['chat'], chatStartingPrompt: startingPrompt }));
  const read = { vendors: rows, chatPromptPresets: PROMPTS.slice(0, 1), chatModel: 'gemini' };

  return {
    // The chat is as high as its window, and a window of the headless browser shows less than its size: the page gets a height of its own.
    chat: { html: kit.page(chat).replace('<head>', '<head><style>html { height: 680px !important; }</style>'), width: 860, height: 800 },
    settings: { html: kit.settings('chat', { settings: madeUp(kit), chat: { ...chatSettingsFrom((key) => read[key]), models: MODELS }, vendors: rows, catalogRows: rows }), width: 860, height: 1500, cut: '#cpane-chat' },
  };
}
