/**
 * The words around a gate drawing in the panel (issue #1248), in the five languages of `gateLanguage.ts`. One row holds a word in
 * all five, so a missing one does not compile. The page inside the frame brings its own words, in the language it was drawn in.
 */
import { GATE_LANGUAGES, type GateLanguage } from './gateLanguage';
import { whenText } from './gatesList';

/** In the order of `GATE_LANGUAGES`: en, ru, uk, de, es. */
type Row = readonly [string, string, string, string, string];

const ROWS = {
  design: ['Design gate', 'Гейт дизайна', 'Гейт дизайну', 'Design-Gate', 'Puerta de diseño'],
  architecture: ['Architecture gate', 'Гейт архитектуры', 'Гейт архітектури', 'Architektur-Gate', 'Puerta de arquitectura'],
  variant: ['Variant', 'Вариант', 'Варіант', 'Variante', 'Variante'],
  yourChoice: ['Your choice', 'Ваш выбор', 'Ваш вибір', 'Ihre Wahl', 'Su elección'],
  modelsChoice: ['The models’ choice', 'Выбор моделей', 'Вибір моделей', 'Wahl der Modelle', 'Elección de los modelos'],
  neither: ['Neither', 'Ни один', 'Жоден', 'Keine', 'Ninguna'],
  neitherTip: ['None of them: ask for new drawings. It needs a note.', 'Ни один не подходит: попросить новые рисунки. Нужна заметка.', 'Жоден не підходить: попросити нові малюнки. Потрібна нотатка.', 'Keine davon: neue Zeichnungen verlangen. Das braucht eine Notiz.', 'Ninguna de ellas: pedir dibujos nuevos. Hace falta una nota.'],
  addNote: ['Add a note', 'Добавить заметку', 'Додати нотатку', 'Notiz hinzufügen', 'Añadir una nota'],
  hideNote: ['Hide the note', 'Скрыть заметку', 'Сховати нотатку', 'Notiz ausblenden', 'Ocultar la nota'],
  showNote: ['Show the note (it is sent too)', 'Показать заметку (она тоже отправится)', 'Показати нотатку (її теж буде надіслано)', 'Notiz zeigen (sie wird mitgesendet)', 'Mostrar la nota (también se envía)'],
  note: ['Note', 'Заметка', 'Нотатка', 'Notiz', 'Nota'],
  noteLabel: ['Note (needed for “Neither”)', 'Заметка (нужна для «Ни один»)', 'Нотатка (потрібна для «Жоден»)', 'Notiz (nötig für „Keine“)', 'Nota (necesaria para «Ninguna»)'],
  notePlaceholder: ['What the agent should keep in mind, or what new drawings must do differently', 'Что агенту учесть или что новые рисунки должны сделать иначе', 'Що агентові врахувати або що нові малюнки мають зробити інакше', 'Was der Agent beachten soll oder was neue Zeichnungen anders machen müssen', 'Qué debe tener en cuenta el agente, o qué deben cambiar los dibujos nuevos'],
  send: ['Send', 'Отправить', 'Надіслати', 'Senden', 'Enviar'],
  sending: ['Sending…', 'Отправляю…', 'Надсилаю…', 'Wird gesendet…', 'Enviando…'],
  needsNote: ['“Neither” needs a note: say what the new drawings must do differently.', 'Для «Ни один» нужна заметка: напишите, что новые рисунки должны сделать иначе.', 'Для «Жоден» потрібна нотатка: напишіть, що нові малюнки мають зробити інакше.', '„Keine“ braucht eine Notiz: Sagen Sie, was die neuen Zeichnungen anders machen müssen.', '«Ninguna» necesita una nota: diga qué deben cambiar los dibujos nuevos.'],
  you: ['You', 'Вы', 'Ви', 'Sie', 'Usted'],
  models: ['The models', 'Модели', 'Моделі', 'Die Modelle', 'Los modelos'],
  newDrawings: ['new drawings were asked for', 'запрошены новые рисунки', 'запитано нові малюнки', 'neue Zeichnungen wurden verlangt', 'se pidieron dibujos nuevos'],
  number: ['Copy the number of this file', 'Скопировать номер этого файла', 'Скопіювати номер цього файлу', 'Die Nummer dieser Datei kopieren', 'Copiar el número de este archivo'],
  goTo: ['Go to', 'Перейти в', 'Перейти до', 'Gehe zu', 'Ir a'],
  goToTip: ['Copy the number and go to the terminal of the agent that asks', 'Скопировать номер и перейти в терминал агента, который спрашивает', 'Скопіювати номер і перейти до термінала агента, який питає', 'Die Nummer kopieren und zum Terminal des fragenden Agenten gehen', 'Copiar el número e ir al terminal del agente que pregunta'],
  noTerminal: ['Terminal not known', 'Терминал неизвестен', 'Термінал невідомий', 'Terminal unbekannt', 'Terminal desconocido'],
  noTerminalTip: ['coai does not know the terminal of the agent that drew this file. Its number can still be copied.', 'coai не знает терминал агента, который нарисовал этот файл. Номер всё равно можно скопировать.', 'coai не знає термінала агента, який намалював цей файл. Номер усе одно можна скопіювати.', 'coai kennt das Terminal des Agenten nicht, der diese Datei gezeichnet hat. Die Nummer lässt sich trotzdem kopieren.', 'coai no conoce el terminal del agente que dibujó este archivo. Su número se puede copiar igualmente.'],
  save: ['Save a copy', 'Сохранить копию', 'Зберегти копію', 'Kopie speichern', 'Guardar una copia'],
  full: ['Full screen', 'Во весь экран', 'На весь екран', 'Vollbild', 'Pantalla completa'],
  exitFull: ['Exit full screen', 'Выйти из полного экрана', 'Вийти з повного екрана', 'Vollbild beenden', 'Salir de pantalla completa'],
  picking: ['The models are picking. You are asked only if they do not agree.', 'Модели выбирают. Вас спросят, только если они не согласятся.', 'Моделі обирають. Вас спитають, лише якщо вони не дійдуть згоди.', 'Die Modelle wählen. Sie werden nur gefragt, wenn sie sich nicht einig sind.', 'Los modelos están eligiendo. Solo se le preguntará si no están de acuerdo.'],
  gone: ['No longer listed.', 'Файла больше нет в списке.', 'Файлу більше немає в списку.', 'Nicht mehr in der Liste.', 'Ya no está en la lista.'],
  changed: ['Changed since this panel opened — close it and open the file again.', 'Файл изменился после открытия панели. Закройте её и откройте файл снова.', 'Файл змінився після відкриття панелі. Закрийте її й відкрийте файл знову.', 'Seit dem Öffnen geändert – schließen Sie das Panel und öffnen Sie die Datei erneut.', 'Cambió desde que se abrió este panel: ciérrelo y abra el archivo de nuevo.'],
} as const satisfies Readonly<Record<string, Row>>;

export type GateWords = Readonly<Record<keyof typeof ROWS, string>>;

/** Every word of the panel in one language. */
export function gateWords(language: GateLanguage): GateWords {
  const at = GATE_LANGUAGES.indexOf(language);

  return Object.fromEntries(Object.entries(ROWS).map(([key, row]) => [key, row[at]])) as unknown as GateWords;
}

/** A UTC instant as this PC's clock says it, in the panel's language; nothing for something that is no instant. */
export function gateWhen(iso: string | undefined, language: GateLanguage): string {
  const plain = whenText(iso);
  if (plain === '' || language === 'en') {
    return plain;
  }
  return new Date(iso!).toLocaleString(language, { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' });
}
