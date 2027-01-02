import type { HelpLanguage, HelpSection } from './helpSource';

/** What the help page itself says, in the five languages of the help. */
export const LABELS: Readonly<Record<HelpLanguage, Readonly<Record<HelpSection, string>>>> = {
  en: { whatItIs: 'What it is', why: 'Why', setup: 'How to set it up', usage: 'How to use it', whatCanGoWrong: 'What can go wrong' },
  ru: { whatItIs: 'Что это', why: 'Зачем', setup: 'Как настроить', usage: 'Как пользоваться', whatCanGoWrong: 'Что может пойти не так' },
  uk: { whatItIs: 'Що це', why: 'Навіщо', setup: 'Як налаштувати', usage: 'Як користуватися', whatCanGoWrong: 'Що може піти не так' },
  de: { whatItIs: 'Was es ist', why: 'Warum', setup: 'Einrichtung', usage: 'Verwendung', whatCanGoWrong: 'Was schiefgehen kann' },
  es: { whatItIs: 'Qué es', why: 'Por qué', setup: 'Cómo configurarlo', usage: 'Cómo usarlo', whatCanGoWrong: 'Qué puede salir mal' },
};

type Word = 'search' | 'back' | 'home' | 'fallback' | 'noHits' | 'means' | 'check' | 'do' | 'ask' | 'more';

export const UI: Readonly<Record<HelpLanguage, Readonly<Record<Word, string>>>> = {
  en: { search: 'Search the help…', back: '← Back', home: 'Help', fallback: 'Not translated yet — showing English.', noHits: 'Nothing matches.', means: 'What it means', check: 'How to check, changing nothing', do: 'What to do', ask: 'Ask the person when', more: 'The article about it' },
  ru: { search: 'Поиск по справке…', back: '← Назад', home: 'Справка', fallback: 'Ещё не переведено — показан английский.', noHits: 'Ничего не найдено.', means: 'Что это значит', check: 'Как проверить, ничего не меняя', do: 'Что делать', ask: 'Когда спросить человека', more: 'Статья об этом' },
  uk: { search: 'Пошук у довідці…', back: '← Назад', home: 'Довідка', fallback: 'Ще не перекладено — показано англійську.', noHits: 'Нічого не знайдено.', means: 'Що це означає', check: 'Як перевірити, нічого не змінюючи', do: 'Що робити', ask: 'Коли запитати людину', more: 'Стаття про це' },
  de: { search: 'Hilfe durchsuchen…', back: '← Zurück', home: 'Hilfe', fallback: 'Noch nicht übersetzt — Englisch wird angezeigt.', noHits: 'Keine Treffer.', means: 'Was es bedeutet', check: 'Wie man prüft, ohne etwas zu ändern', do: 'Was zu tun ist', ask: 'Wann man die Person fragt', more: 'Der Artikel dazu' },
  es: { search: 'Buscar en la ayuda…', back: '← Atrás', home: 'Ayuda', fallback: 'Aún sin traducir — se muestra en inglés.', noHits: 'Sin resultados.', means: 'Qué significa', check: 'Cómo comprobarlo sin cambiar nada', do: 'Qué hacer', ask: 'Cuándo preguntar a la persona', more: 'El artículo sobre esto' },
};
