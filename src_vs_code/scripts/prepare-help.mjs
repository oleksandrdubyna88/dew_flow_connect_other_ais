import fs from 'node:fs';
import { createHash } from 'node:crypto';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

/**
 * The help, from its one source: `shared/help/<id>/<lang>.md` and `article.json`, made into `dist/help/<lang>.json`
 * (issue #1275). The help panel reads the file of the language it shows; the server embeds the English articles.
 *
 * <p>Every mistake of form stops the build and names the file: an article that a person cannot read is found here,
 * not on the page.</p>
 */
export const SOURCE = 'shared/help';
export const OUTPUT = 'src_vs_code/dist/help';
export const LANGUAGES = ['en', 'ru', 'uk', 'de', 'es'];
export const SECTIONS = ['whatItIs', 'why', 'setup', 'usage', 'whatCanGoWrong'];
export const GROUPS = ['start', 'reviewers', 'gates', 'advice', 'sessions', 'chat', 'work', 'log', 'bugs', 'settings', 'hood', 'ai'];

const ID = /^[a-z][a-z0-9-]*$/;
const NOTE = /^<!-- (en|words): (.*?) -->\n/;
const PICTURE = /^!\[([a-z][a-z0-9-]*)\] (\S.*)$/;

/** The short hash of an English file, which each of its translations names in its first line. */
export const hashOf = (text) => createHash('sha256').update(text).digest('hex').slice(0, 12);

const read = (file) => fs.readFileSync(file, 'utf8').replaceAll('\r\n', '\n');

/** The notes before the title, `en` (the English text a translation was made from) and `words` (what people search by), and the rest. */
export function notesOf(text) {
  const notes = {};
  let rest = text;
  for (let found = NOTE.exec(rest); found !== null; found = NOTE.exec(rest)) {
    if (found[1] in notes) { throw new Error(`a second note "${found[1]}" before the title: ${found[0].slice(0, 60)}`); }
    notes[found[1]] = found[2];
    rest = rest.slice(found[0].length);
  }

  return { notes, rest };
}

/** The sections of one file, each once and in the fixed order; `name` is what an error calls the file. */
export function parseArticle(text, name) {
  const { notes, rest } = notesOf(text);
  const parts = rest.split(/^## (.*)$/m);
  const title = /^# (\S.*)\n\s*$/.exec(parts[0]);
  if (title === null) { throw new Error(`${name}: begins with one line "# title" and nothing else before the first section`); }
  const heads = parts.filter((_, i) => i % 2 === 1);
  if (heads.join() !== SECTIONS.join()) { throw new Error(`${name}: the sections are ${SECTIONS.join(', ')}, in this order; found ${heads.join(', ')}`); }
  const sections = Object.fromEntries(heads.map((head, i) => [head, parts[i * 2 + 2].trim()]));
  for (const [head, said] of Object.entries(sections)) { checkForm(said, `${name}, ${head}`); }

  return { title: title[1].trim(), words: (notes.words ?? '').split(',').map((word) => word.trim()).filter(Boolean), ...sections };
}

/** Paragraphs, "- " lists, bold, code and picture lines: whatever else stands in a section would be shown as it is typed. */
function checkForm(text, name) {
  if (text === '') { throw new Error(`${name}: is empty`); }
  for (const block of text.split(/\n\s*\n|\n(?=- )/)) { checkMarks(block, name); }
  for (const line of text.split('\n')) {
    if (/^(#|\* |\d+\. |\||```|<)/.test(line.trim())) { throw new Error(`${name}: the help has no such form: ${line.trim().slice(0, 60)}`); }
    if (line.startsWith('![') && !PICTURE.test(line)) { throw new Error(`${name}: a picture is a line "![picture-id] caption": ${line.slice(0, 60)}`); }
  }
}

/** Code and bold are closed where they were opened, as the page reads them: block by block, code first; a link is no form of the help. */
function checkMarks(block, name) {
  const parts = block.split('`');
  if (parts.length % 2 === 0) { throw new Error(`${name}: a backtick is not closed: ${block.slice(0, 60)}`); }
  const plain = parts.filter((_, i) => i % 2 === 0).join('`').replace(/\*\*[^*]+\*\*/g, '');
  if (plain.includes('**')) { throw new Error(`${name}: bold is not closed: ${block.slice(0, 60)}`); }
  if (/\]\(/.test(plain)) { throw new Error(`${name}: the help has no links: ${block.slice(0, 60)}`); }
}

/** The pictures that a file shows, in its order. */
export const picturesIn = (text) => text.split('\n').map((line) => PICTURE.exec(line)).filter(Boolean).map((found) => found[1]);

function articleOf(root, id) {
  if (!ID.test(id)) { throw new Error(`${SOURCE}/${id}: an id is lower case letters, digits and hyphens`); }
  const name = `${SOURCE}/${id}`;
  const meta = JSON.parse(read(path.join(root, id, 'article.json')));
  if (!GROUPS.includes(meta.group) || !Number.isInteger(meta.place)) { throw new Error(`${name}/article.json: needs a group (${GROUPS.join(', ')}) and a whole number as place`); }
  const files = Object.fromEntries(LANGUAGES.map((lang) => [lang, path.join(root, id, `${lang}.md`)]).filter(([, file]) => fs.existsSync(file)).map(([lang, file]) => [lang, read(file)]));
  if (files.en === undefined) { throw new Error(`${name}: has no en.md`); }
  const shown = picturesIn(files.en).join();
  if (shown !== Object.keys(meta.pictures ?? {}).join()) { throw new Error(`${name}: article.json and en.md name the same pictures in the same order`); }

  return { id, meta, files, bodies: Object.fromEntries(Object.entries(files).map(([lang, text]) => [lang, parseArticle(text, `${name}/${lang}.md`)])) };
}

/** Every article, in the order of the help: by group, place and id. Two articles that answer to one id stop the build. */
export function readHelp(repo) {
  const root = path.join(repo, SOURCE);
  const articles = fs.readdirSync(root, { withFileTypes: true }).filter((entry) => entry.isDirectory()).map((entry) => articleOf(root, entry.name));
  // An AI asks for an article and for an entry of ai-errors by the same word.
  const ids = [...articles.flatMap(({ id, meta }) => [id, ...(meta.oldIds ?? [])]), ...errorsIn(repo, 'en').map(({ id }) => id)];
  const doubled = ids.find((id, i) => ids.indexOf(id) !== i);
  if (doubled !== undefined) { throw new Error(`${SOURCE}: two articles or entries answer to the id ${doubled}`); }

  return articles.sort((a, b) => GROUPS.indexOf(a.meta.group) - GROUPS.indexOf(b.meta.group) || a.meta.place - b.meta.place || (a.id < b.id ? -1 : 1));
}

/** Translations that were made from another English text than today's, or show other pictures: `<id>/<lang>`. */
export const staleTranslations = (articles) => articles.flatMap(({ id, files }) => Object.entries(files)
  .filter(([lang, text]) => lang !== 'en' && (notesOf(text).notes.en !== hashOf(files.en) || picturesIn(text).join() !== picturesIn(files.en).join())).map(([lang]) => `${id}/${lang}`));

/** What the page needs of one language: the article in it, or in English with `fallback`. */
const inLanguage = (lang) => ({ id, meta, bodies }) => ({
  id, group: meta.group, oldIds: meta.oldIds ?? [], pictures: meta.pictures ?? {},
  fallback: bodies[lang] === undefined, body: bodies[lang] ?? bodies.en,
});

/** The entries of `ai-errors` in one language: the translated words over the English ones. */
export function errorsIn(repo, lang) {
  const folder = path.join(repo, SOURCE, 'ai-errors');
  const english = JSON.parse(read(path.join(folder, 'errors.json'))).entries;
  const file = path.join(folder, `errors.${lang}.json`);
  const said = fs.existsSync(file) ? JSON.parse(read(file)).entries : {};

  return english.map((entry) => ({ ...entry, ...said[entry.id] }));
}

export function prepareHelp(repo) {
  const output = path.join(repo, OUTPUT);
  fs.rmSync(output, { recursive: true, force: true });
  const articles = readHelp(repo);
  fs.mkdirSync(output, { recursive: true });
  const groups = JSON.parse(read(path.join(repo, SOURCE, 'groups.json')));
  for (const lang of LANGUAGES) {
    fs.writeFileSync(path.join(output, `${lang}.json`), JSON.stringify({ groups: GROUPS.map((id) => ({ id, title: groups[id][lang] })), errors: errorsIn(repo, lang), articles: articles.map(inLanguage(lang)) }));
  }

  return articles;
}

const here = fileURLToPath(import.meta.url);
if (process.argv[1] && path.resolve(process.argv[1]) === here) {
  try {
    prepareHelp(path.resolve(path.dirname(here), '../..'));
  } catch (error) {
    console.error(`prepare-help: ${error.message}`);
    process.exitCode = 1;
  }
}
