import { escapeHtml, jsonForScript } from './webviewHtml';
import { PROMPT_GROUPS, PROMPT_TEXTS } from './helpPrompts';
import { bodyHtml, inline, plainText } from './helpMarkup';
import { HELP_LANGUAGES, HELP_LANGUAGE_LABELS, HELP_SECTIONS, type HelpArticle, type HelpCatalog, type HelpError, type HelpLanguage, type HelpPicture } from './helpSource';
import { HELP_CSS } from './helpStyle';
import { LABELS, UI } from './helpWords';
import { zoomControlHtml, zoomScript, zoomStyle } from './zoomControl';
import { toneControlHtml, toneScript, toneStyle } from './textTone';
import { webviewNonce } from './webviewNonce';

/**
 * The help page, as pure markup: the index by groups, one article with its pictures, breadcrumbs and Back, a search box
 * at the top centre, the language switch, and the zoom and tone every page carries. Routing is client-side page STATE,
 * index or article, never a panel made again, so Back is instant and the search box keeps its text.
 *
 * <p>`vscode`-free, like every other page module. The text comes as a {@link HelpCatalog} (issue #1275); a picture is a
 * file of the package that the browser fetches when its article is opened, because only then its `<img>` is in the page.</p>
 */

export interface HelpPageOptions {
  readonly language: HelpLanguage;
  readonly catalog: HelpCatalog | { readonly problem: string };
  /** Where `media/help` is for this webview, and the source its policy allows. Without it the captions stand alone. */
  readonly media?: { readonly base: string; readonly cspSource: string };
  readonly uiScale?: number;
  /** How far the text is from the theme's own colour. Optional like the scale, and 0 is the theme. */
  readonly textTone?: number;
}

/** What the page's search runs over, per article: title, search words, the sections and the entries of `ai-errors`, in the shown language; not the prompts printed in full. */
export function searchIndex(catalog: HelpCatalog): ReadonlyArray<{ id: string; oldIds: readonly string[]; title: string; haystack: string }> {
  return catalog.articles.map(({ id, oldIds, body }) => ({
    id, oldIds, title: body.title,
    haystack: [body.title, ...body.words, ...HELP_SECTIONS.map((section) => body[section]), ...(id === 'ai-errors' ? catalog.errors.flatMap((one) => [one.seen, one.means, one.check, one.do, one.askPersonWhen]) : [])].join(' ').toLowerCase(),
  }));
}

/** One picture with its caption; a moving one shows its still where the system asks for less motion. */
function pictureHtml(article: HelpArticle, media: HelpPageOptions['media']): (id: string, caption: string) => string {
  return (id, caption) => {
    const picture: HelpPicture | undefined = article.pictures[id];
    const said = `<figcaption>${inline(caption)}</figcaption>`;
    const plain = escapeHtml(plainText(caption));
    if (picture === undefined || media === undefined) { return `<figure>${said}</figure>`; }
    const at = (name: string): string => escapeHtml(`${media.base}/${article.id}/${name}.webp`);
    const image = `<img src="${at(id)}" alt="${plain}" width="${picture.width}" height="${picture.height}">`;
    const shown = picture.moving === true ? `<picture><source media="(prefers-reduced-motion: no-preference)" srcset="${at(`${id}.moving`)}">${image}</picture>` : image;

    return `<figure><button type="button" class="picture" data-picture aria-label="${plain}">${shown}</button>${said}</figure>`;
  };
}

/** What stands under the five sections of the two articles that print what the product itself holds. */
function appendixHtml(id: string, catalog: HelpCatalog, language: HelpLanguage): string {
  const appendices: Readonly<Record<string, () => string>> = { 'prompts-in-full': promptsHtml, 'ai-errors': () => errorsHtml(catalog.errors, language) };

  return appendices[id]?.() ?? '';
}

/** The article markup: the labelled sections in the fixed order, plus the fallback note. */
export function articleHtml(article: HelpArticle, catalog: HelpCatalog, options: Pick<HelpPageOptions, 'language' | 'media'>): string {
  const labels = LABELS[options.language];
  const picture = pictureHtml(article, options.media);

  return `<article data-article="${escapeHtml(article.id)}">
    <h2>${escapeHtml(article.body.title)}</h2>
    ${article.fallback ? `<p class="fallback">${escapeHtml(UI[options.language].fallback)}</p>` : ''}
    ${HELP_SECTIONS.map((section) => `<h3>${escapeHtml(labels[section])}</h3>${bodyHtml(article.body[section], picture)}`).join('\n')}
    ${appendixHtml(article.id, catalog, options.language)}
  </article>`;
}

/**
 * Every prompt, verbatim, under its role.
 *
 * <p>A `<pre>` rather than the article markup: this is the text a model receives, and reflowing it or interpreting its
 * asterisks would show something other than what is sent. A test holds these strings against the server's own files.</p>
 */
function promptsHtml(): string {
  const prompt = (id: string): string => `<div class="promptBlock"><div class="promptId">${escapeHtml(id)}.md</div><pre class="prompt">${escapeHtml(PROMPT_TEXTS[id] ?? '')}</pre></div>`;

  return PROMPT_GROUPS.map((group) => `<h3>${escapeHtml(group.role)}</h3>${group.ids.map(prompt).join('')}`).join('');
}

/** The errors, each with what it means, how to look without changing anything, and what to do. */
function errorsHtml(errors: readonly HelpError[], language: HelpLanguage): string {
  const words = UI[language];
  const row = (label: string, text: string): string => `<dt>${escapeHtml(label)}</dt><dd>${bodyHtml(text)}</dd>`;

  return errors.map((one) => `<section class="error" data-error="${escapeHtml(one.id)}"><h4><code>${escapeHtml(one.seen)}</code></h4><dl>${row(words.means, one.means)}${row(words.check, one.check)}${row(words.do, one.do)}${row(words.ask, one.askPersonWhen)}</dl>
      <button type="button" class="link" data-article-link="${escapeHtml(one.article)}">${escapeHtml(words.more)}</button></section>`).join('');
}

/** The three parts of the page, or in words why there is no text to show. */
function bodyOf(options: HelpPageOptions, nonce: string): string {
  const { catalog, language } = options;

  return 'problem' in catalog ? `<p class="problem" role="alert">${escapeHtml(catalog.problem)}</p>` : `${topHtml(options)}${indexHtml(catalog, language)}${helpScript(nonce, catalog, options)}`;
}

export function renderHelpHtml(options: HelpPageOptions): string {
  const nonce = webviewNonce();
  const pictures = options.media === undefined ? '' : ` img-src ${options.media.cspSource};`;

  return `<!DOCTYPE html>
<html>
<head>
<meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy"
      content="default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-${nonce}';${pictures}">
<style>
  body { ${zoomStyle(options.uiScale ?? 0)} ${toneStyle(options.textTone ?? 0)} }
  ${HELP_CSS}
</style>
</head>
<body>
${bodyOf(options, nonce)}
</body>
</html>`;
}

function topHtml(options: HelpPageOptions): string {
  const ui = UI[options.language];
  const language = (code: HelpLanguage): string => `<option value="${code}"${code === options.language ? ' selected' : ''}>${escapeHtml(HELP_LANGUAGE_LABELS[code])}</option>`;

  return `
  <div class="topBar">
    <div class="crumbs" id="crumbs"><a data-nav="home">${escapeHtml(ui.home)}</a></div>
    <button type="button" id="back" class="secondary hidden">${escapeHtml(ui.back)}</button>
    <select id="language" aria-label="Help language">${HELP_LANGUAGES.map(language).join('')}</select>
    ${zoomControlHtml(options.uiScale ?? 0)}${toneControlHtml(options.textTone ?? 0)}
  </div>
  <div class="searchRow" id="searchRow">
    <input id="search" type="search" placeholder="${escapeHtml(ui.search)}" autofocus>
  </div>`;
}

/** The list, by groups; a group whose articles the search hides is hidden with them. */
function indexHtml(catalog: HelpCatalog, language: HelpLanguage): string {
  const entry = ({ id, body }: HelpArticle): string => `<li data-open="${escapeHtml(id)}" tabindex="0"><div class="title">${escapeHtml(body.title)}</div><div class="lead">${escapeHtml(firstWords(body.whatItIs))}</div></li>`;
  const groups = catalog.groups.map(({ id, title }) => ({ id, title, articles: catalog.articles.filter(({ group }) => group === id) })).filter(({ articles }) => articles.length > 0);

  return `
  <div id="index">${groups.map(({ id, title, articles }) => `<section data-group="${escapeHtml(id)}"><h2 class="group">${escapeHtml(title)}</h2><ul class="index">${articles.map(entry).join('')}</ul></section>`).join('')}</div>
  <p id="noHits" class="empty hidden">${escapeHtml(UI[language].noHits)}</p>
  <div id="article" class="hidden"></div>
  <div id="large" class="large hidden" role="dialog" aria-modal="true" tabindex="-1"></div>`;
}

/** The first paragraph, without its marks: what the list says under a title. */
const firstWords = (text: string): string => plainText(text.split(/\n\s*\n/)[0] ?? '');

/** The page's own script: one template literal, a "function" only in the way TypeScript counts. */
// eslint-disable-next-line max-lines-per-function -- one page script, see above
function helpScript(nonce: string, catalog: HelpCatalog, options: HelpPageOptions): string {
  const articles = Object.fromEntries(catalog.articles.map((one) => [one.id, articleHtml(one, catalog, options)]));

  return `<script nonce="${nonce}">
  const vscode = acquireVsCodeApi();
  const ARTICLES = ${jsonForScript(articles)};
  const INDEX = ${jsonForScript(searchIndex(catalog))};
  const HOME = ${jsonForScript(UI[options.language].home)};
  const byId = (id) => document.getElementById(id);
  const indexEl = byId('index'), articleEl = byId('article'), crumbs = byId('crumbs'), back = byId('back');
  const searchRow = byId('searchRow'), noHits = byId('noHits'), search = byId('search'), large = byId('large');
  const show = (element, shown) => element.classList.toggle('hidden', !shown);
  const safe = (text) => text.replace(/[&<>]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;' })[c]);

  function showIndex() {
    show(articleEl, false); show(indexEl, true); show(searchRow, true); show(back, false);
    articleEl.innerHTML = '';
    crumbs.innerHTML = '<a data-nav="home">' + HOME + '</a>';
    applyFilter();
  }
  function showArticle(asked) {
    const entry = INDEX.find((e) => e.id === asked || e.oldIds.includes(asked));
    if (!entry) { return; }
    articleEl.innerHTML = ARTICLES[entry.id];
    show(articleEl, true); show(indexEl, false); show(searchRow, false); show(noHits, false); show(back, true);
    crumbs.innerHTML = '<a data-nav="home">' + HOME + '</a> › <span>' + safe(entry.title) + '</span>';
    window.scrollTo(0, 0);
  }
  function applyFilter() {
    const words = search.value.trim().toLowerCase().split(/\\s+/).filter(Boolean);
    let shown = 0;
    for (const section of indexEl.querySelectorAll('section[data-group]')) {
      let here = 0;
      for (const li of section.querySelectorAll('li[data-open]')) {
        const entry = INDEX.find((e) => e.id === li.dataset.open);
        const hit = words.every((word) => entry.haystack.includes(word));
        show(li, hit);
        here += hit ? 1 : 0;
      }
      show(section, here > 0);
      shown += here;
    }
    show(noHits, shown === 0);
  }
  let pressed;
  function showLarge(picture) {
    pressed = picture;
    large.innerHTML = picture.innerHTML;
    show(large, true);
    large.focus();
  }
  // Back to the picture, so that the keyboard goes on from where it was.
  function hideLarge() {
    show(large, false);
    pressed.focus();
  }
  const presses = [
    ['li[data-open]', (li) => showArticle(li.dataset.open)],
    ['[data-nav="home"]', showIndex],
    ['[data-article-link]', (link) => showArticle(link.dataset.articleLink)],
    ['[data-picture]', showLarge],
    ['#large', hideLarge],
  ];
  document.addEventListener('click', (e) => {
    for (const [what, act] of presses) {
      const found = e.target.closest(what);
      if (found) { act(found); return; }
    }
  });
  back.addEventListener('click', showIndex);
  search.addEventListener('input', applyFilter);
  byId('language').addEventListener('change', (e) => {
    vscode.postMessage({ type: 'language', language: e.target.value, field: '' });
  });
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Enter' && e.target.dataset && e.target.dataset.open) { showArticle(e.target.dataset.open); return; }
    // The large picture is all there is while it is open: nothing behind it gets the keyboard.
    if (e.key === 'Tab' && !large.classList.contains('hidden')) { e.preventDefault(); return; }
    if (e.key !== 'Escape') { return; }
    if (!large.classList.contains('hidden')) { hideLarge(); return; }
    if (!articleEl.classList.contains('hidden')) { showIndex(); }
  });
  ${zoomScript()}
  ${toneScript()}
</script>`;
}
