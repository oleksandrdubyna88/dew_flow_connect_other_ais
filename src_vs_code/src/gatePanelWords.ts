/**
 * The words around a gate drawing in the panel (issue #1248), in the five languages of `gateLanguage.ts`. One row holds a word in
 * all five, so a missing one does not compile. The page inside the frame brings its own words, in the language it was drawn in.
 */
import { GATE_LANGUAGES, type GateLanguage } from './gateLanguage';
import { whenText } from './gatesList';

/** In the order of `GATE_LANGUAGES`: en, ru, uk, de, es. */
type Row = readonly [string, string, string, string, string];

const ROWS = {
  design: ['Design gate', 'Гейт дизайна', 'Гейт дизайну', 'Design-Gate', 'Control de diseño'],
  architecture: ['Architecture gate', 'Гейт архитектуры', 'Гейт архітектури', 'Architektur-Gate', 'Control de arquitectura'],
  manual: ['Manual tests', 'Ручные проверки', 'Ручні перевірки', 'Manuelle Tests', 'Pruebas manuales'],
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
  notePlaceholder: ['What the agent should keep in mind, or what new drawings must do differently.', 'Что агенту учесть или что новые рисунки должны сделать иначе.', 'Що агентові врахувати або що нові малюнки мають зробити інакше.', 'Was der Agent beachten soll oder was neue Zeichnungen anders machen müssen.', 'Qué debe tener en cuenta el agente, o qué deben cambiar los dibujos nuevos.'],
  addPicture: ['Ctrl+V adds a screenshot.', 'Ctrl+V добавит скриншот.', 'Ctrl+V додасть знімок екрана.', 'Strg+V fügt einen Screenshot ein.', 'Ctrl+V añade una captura.'],
  picture: ['image', 'картинка', 'знімок', 'Bild', 'imagen'],
  pictures: ['Pictures', 'Картинок', 'Знімків', 'Bilder', 'Imágenes'],
  pictureWords: ['What is meant on this picture', 'Что имеется в виду на этой картинке', 'Що мається на увазі на цьому знімку', 'Was auf diesem Bild gemeint ist', 'Qué se quiere decir con esta imagen'],
  morePictures: ['Ctrl+V adds one more screenshot.', 'Ctrl+V добавит ещё один скриншот.', 'Ctrl+V додасть ще один знімок.', 'Strg+V fügt einen weiteren Screenshot ein.', 'Ctrl+V añade otra captura.'],
  removePicture: ['Remove the picture; its words move up to the note', 'Убрать картинку; её слова перейдут в заметку', 'Прибрати знімок; його слова перейдуть у нотатку', 'Bild entfernen; sein Text kommt in die Notiz', 'Quitar la imagen; su texto pasa a la nota'],
  openPicture: ['Open large', 'Открыть крупно', 'Відкрити великим', 'Groß öffnen', 'Abrir en grande'],
  closePicture: ['Esc closes it', 'Esc закроет', 'Esc закриє', 'Esc schließt es', 'Esc la cierra'],
  pictureGone: ['The file is missing', 'Файла нет', 'Файлу немає', 'Die Datei fehlt', 'Falta el archivo'],
  picturesThere: ['The pictures are on {}.', 'Картинки на {}.', 'Знімки на {}.', 'Die Bilder sind auf {}.', 'Las imágenes están en {}.'],
  readingPicture: ['Reading the picture…', 'Читаю картинку…', 'Читаю знімок…', 'Das Bild wird gelesen…', 'Leyendo la imagen…'],
  sendingPictures: ['Sending the note and its pictures…', 'Отправляю заметку и картинки…', 'Надсилаю нотатку і знімки…', 'Notiz und Bilder werden gesendet…', 'Enviando la nota y sus imágenes…'],
  notPicture: ['This is not a PNG, JPEG, GIF or WebP picture. It was not added.', 'Это не картинка PNG, JPEG, GIF или WebP. Она не добавлена.', 'Це не зображення PNG, JPEG, GIF чи WebP. Його не додано.', 'Das ist kein Bild in PNG, JPEG, GIF oder WebP. Es wurde nicht hinzugefügt.', 'No es una imagen PNG, JPEG, GIF ni WebP. No se añadió.'],
  tooLarge: ['The picture is larger than 5 MB and was not added.', 'Картинка больше 5 МБ и не добавлена.', 'Знімок більший за 5 МБ, його не додано.', 'Das Bild ist größer als 5 MB und wurde nicht hinzugefügt.', 'La imagen supera los 5 MB y no se añadió.'],
  tooMany: ['A note takes at most 5 pictures. This one was not added.', 'В заметке может быть не больше 5 картинок. Эта не добавлена.', 'У нотатці може бути щонайбільше 5 знімків. Цей не додано.', 'Eine Notiz fasst höchstens 5 Bilder. Dieses wurde nicht hinzugefügt.', 'Una nota admite como máximo 5 imágenes. Esta no se añadió.'],
  tooLargeTogether: ['The pictures together would be larger than 12 MB. This one was not added.', 'Все картинки вместе были бы больше 12 МБ. Эта не добавлена.', 'Усі знімки разом були б більші за 12 МБ. Цей не додано.', 'Alle Bilder zusammen wären größer als 12 MB. Dieses wurde nicht hinzugefügt.', 'Todas las imágenes juntas superarían los 12 MB. Esta no se añadió.'],
  textOnly: ['{} is reached through CredsForDevs, which cannot carry pictures. Write it in words.', '{}: связь идёт через CredsForDevs, он не передаёт картинки. Опишите словами.', '{}: зв’язок іде через CredsForDevs, він не передає знімки. Опишіть словами.', '{} ist über CredsForDevs erreichbar, das keine Bilder überträgt. Beschreiben Sie es in Worten.', 'A {} se llega por CredsForDevs, que no transmite imágenes. Descríbalo con palabras.'],
  oldServer: ['Update coai-mcp on {} to send pictures.', 'Чтобы отправлять картинки, обновите coai-mcp на {}.', 'Щоб надсилати знімки, оновіть coai-mcp на {}.', 'Aktualisieren Sie coai-mcp auf {}, um Bilder zu senden.', 'Actualice coai-mcp en {} para enviar imágenes.'],
  nothingSent: ['Nothing was sent.', 'Ничего не отправлено.', 'Нічого не надіслано.', 'Es wurde nichts gesendet.', 'No se envió nada.'],
  notKnown: ['There was no answer, so it is not known whether the choice was recorded. coai reads the file again; if it still waits, send again.', 'Ответа не было, поэтому неизвестно, записан ли выбор. coai читает файл ещё раз; если он всё ещё ждёт, отправьте снова.', 'Відповіді не було, тож невідомо, чи записано вибір. coai читає файл ще раз; якщо він досі чекає, надішліть знову.', 'Es kam keine Antwort, daher ist nicht bekannt, ob die Wahl gespeichert wurde. coai liest die Datei erneut; wartet sie noch, senden Sie noch einmal.', 'No hubo respuesta, así que no se sabe si la elección se guardó. coai vuelve a leer el archivo; si aún espera, envíe de nuevo.'],
  thisSide: ['this side', 'этой стороне', 'цьому боці', 'dieser Seite', 'este lado'],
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

/** A sentence with its one gap, `{}`, filled. */
export const filled = (sentence: string, word: string): string => sentence.replace('{}', () => word);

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
