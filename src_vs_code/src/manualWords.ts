/** The words around the manual tests (issue #1264), in the five languages of a gate. One row holds a word in all five, so a missing one does not compile. */
import { GATE_LANGUAGES, type GateLanguage } from './gateLanguage';
import { type GateWords, gateWords } from './gatePanelWords';

/** In the order of `GATE_LANGUAGES`: en, ru, uk, de, es. */
type Row = readonly [string, string, string, string, string];

const ROWS = {
  before: ['Before the release', 'До выпуска', 'До випуску', 'Vor der Veröffentlichung', 'Antes de la versión'],
  after: ['After the release', 'После выпуска', 'Після випуску', 'Nach der Veröffentlichung', 'Después de la versión'],
  round: ['Round', 'Раунд', 'Раунд', 'Runde', 'Ronda'],
  answers: ['Answers:', 'Ответы:', 'Відповіді:', 'Antworten:', 'Respuestas:'],
  clear: ['Clear', 'Очистить', 'Очистити', 'Leeren', 'Borrar'],
  clearTip: ['Your answers stay on this computer until you send them. This erases them.', 'Ответы хранятся на этом компьютере, пока вы не отправите. Эта кнопка стирает их.', 'Відповіді зберігаються на цьому комп’ютері, доки ви не надішлете. Ця кнопка стирає їх.', 'Ihre Antworten bleiben auf diesem Computer, bis Sie sie senden. Dies löscht sie.', 'Sus respuestas quedan en este equipo hasta que las envíe. Esto las borra.'],
  sentBy: ['Sent by you', 'Отправлено вами', 'Надіслано вами', 'Von Ihnen gesendet', 'Enviado por usted'],
  narrow: ['Narrow', 'Узко', 'Вузько', 'Schmal', 'Estrecho'],
  wide: ['Wide', 'Широко', 'Широко', 'Breit', 'Ancho'],
  branch: ['branch', 'ветка', 'гілка', 'Branch', 'rama'],
  openBuild: ['Open the build', 'Откройте сборку', 'Відкрийте збірку', 'Build öffnen', 'Abra la compilación'],
  findVersion: ['Find the version number', 'Узнайте номер версии', 'Дізнайтеся номер версії', 'Versionsnummer ansehen', 'Busque el número de versión'],
  startHere: ['start here', 'с этого начните', 'з цього почніть', 'hier beginnen', 'empiece aquí'],
  noAnswer: ['no answer', 'нет ответа', 'немає відповіді', 'keine Antwort', 'sin respuesta'],
  back: ['Back', 'Назад', 'Назад', 'Zurück', 'Atrás'],
  next: ['Next', 'Дальше', 'Далі', 'Weiter', 'Siguiente'],
  lastStep: ['This is the last step. Send is at the top.', 'Это последний шаг. Кнопка «Отправить» наверху.', 'Це останній крок. Кнопка «Надіслати» вгорі.', 'Das ist der letzte Schritt. „Senden“ ist oben.', 'Es el último paso. «Enviar» está arriba.'],
  problem: ['The problem', 'Проблема', 'Проблема', 'Das Problem', 'El problema'],
  noIssue: ['No issue', 'Без issue', 'Без issue', 'Kein Issue', 'Sin issue'],
  overLimit: ['Why there are more checks than usual', 'Почему проверок больше обычного', 'Чому перевірок більше, ніж зазвичай', 'Warum es mehr Prüfungen sind als sonst', 'Por qué hay más pruebas de lo normal'],
  whichBuild: ['Which version to check', 'Какую версию проверять', 'Яку версію перевіряти', 'Welche Version zu prüfen ist', 'Qué versión probar'],
  prepare: ['Paste this into a terminal', 'Вставьте в терминал', 'Вставте в термінал', 'In ein Terminal einfügen', 'Pegue esto en un terminal'],
  copy: ['Copy', 'Копировать', 'Копіювати', 'Kopieren', 'Copiar'],
  copied: ['Copied', 'Скопировано', 'Скопійовано', 'Kopiert', 'Copiado'],
  notCopied: ['Not copied', 'Не скопировано', 'Не скопійовано', 'Nicht kopiert', 'No copiado'],
  verify: ['It is the right one if', 'Это она, если', 'Це вона, якщо', 'Es ist die richtige, wenn', 'Es la correcta si'],
  affects: ['What it affects', 'На что влияет', 'На що впливає', 'Worauf es sich auswirkt', 'A qué afecta'],
  where: ['Where', 'Где', 'Де', 'Wo', 'Dónde'],
  steps: ['Steps', 'Шаги', 'Кроки', 'Schritte', 'Pasos'],
  expect: ['You must see', 'Должно быть', 'Має бути', 'So muss es sein', 'Debe verse'],
  failure: ['It is broken if', 'Сломано, если', 'Зламано, якщо', 'Kaputt, wenn', 'Está roto si'],
  whyYou: ['Why you are needed', 'Почему нужны вы', 'Чому потрібні ви', 'Warum Sie gebraucht werden', 'Por qué hace falta usted'],
  whyNotBefore: ['Why not before the release', 'Почему не до выпуска', 'Чому не до випуску', 'Warum nicht vor der Veröffentlichung', 'Por qué no antes de la versión'],
  reviewerDoubts: ['A reviewer does not agree', 'Ревьюер не согласен', 'Рев’юер не згоден', 'Ein Prüfer ist anderer Meinung', 'Un revisor no está de acuerdo'],
  agentSays: ['The agent answers', 'Агент отвечает', 'Агент відповідає', 'Der Agent antwortet', 'El agente responde'],
  youWrote: ['You wrote in round', 'Вы написали в раунде', 'Ви написали в раунді', 'Sie schrieben in Runde', 'Usted escribió en la ronda'],
  changed: ['What was changed', 'Что исправлено', 'Що виправлено', 'Was geändert wurde', 'Qué se ha cambiado'],
  again: ['Why it is asked again', 'Почему спрашивают ещё раз', 'Чому питають ще раз', 'Warum noch einmal gefragt wird', 'Por qué se pregunta otra vez'],
  yourAnswer: ['Your answer', 'Ваш ответ', 'Ваша відповідь', 'Ihre Antwort', 'Su respuesta'],
  passed: ['Passed', 'Прошло', 'Пройшло', 'Bestanden', 'Correcto'],
  failed: ['Failed', 'Не прошло', 'Не пройшло', 'Nicht bestanden', 'Falla'],
  skipped: ['Skip', 'Пропустить', 'Пропустити', 'Überspringen', 'Omitir'],
  cannot_run: ['Does not start', 'Не запускается', 'Не запускається', 'Startet nicht', 'No arranca'],
  automate: ['Let the agent check', 'Пусть проверит агент', 'Хай перевірить агент', 'Der Agent soll prüfen', 'Que lo pruebe el agente'],
  chooseOne: ['Choose one answer.', 'Выберите один ответ.', 'Оберіть одну відповідь.', 'Wählen Sie eine Antwort.', 'Elija una respuesta.'],
  saysPassed: ['Recorded for this version. It is asked again only with a reason. Words are not needed.', 'Записано для этой версии. Спросят ещё раз только с причиной. Слова не обязательны.', 'Записано для цієї версії. Спитають ще раз лише з причиною. Слова не обов’язкові.', 'Für diese Version festgehalten. Noch einmal nur mit Begründung. Worte sind nicht nötig.', 'Anotado para esta versión. Solo se pregunta otra vez con un motivo. No hacen falta palabras.'],
  saysFailed: ['Write what you saw. The agent fixes it and asks again in the next round.', 'Напишите, что увидели. Агент починит и спросит снова в следующем раунде.', 'Напишіть, що побачили. Агент виправить і спитає знову в наступному раунді.', 'Schreiben Sie, was Sie gesehen haben. Der Agent behebt es und fragt in der nächsten Runde wieder.', 'Escriba lo que vio. El agente lo arregla y pregunta de nuevo en la próxima ronda.'],
  saysFailedAfter: ['Write what you saw. The release is not taken back. The agent fixes it and asks again with the next version.', 'Напишите, что увидели. Выпуск не отменяется. Агент починит и спросит снова со следующей версией.', 'Напишіть, що побачили. Випуск не скасовується. Агент виправить і спитає знову з наступною версією.', 'Schreiben Sie, was Sie gesehen haben. Die Version bleibt draußen. Der Agent behebt es und fragt mit der nächsten Version wieder.', 'Escriba lo que vio. La versión no se retira. El agente lo arregla y pregunta de nuevo con la siguiente.'],
  saysSkipped: ['Write the reason. It goes into the issue, where everybody who sees the issue can read it. Pictures do not go there. This check is not asked again.', 'Напишите причину. Она уйдёт в issue, её увидят все, кто видит issue. Картинки туда не идут. Больше об этой проверке не спросят.', 'Напишіть причину. Вона піде в issue, її побачать усі, хто бачить issue. Знімки туди не йдуть. Більше про цю перевірку не питатимуть.', 'Schreiben Sie den Grund. Er kommt in das Issue, wo ihn alle lesen können, die es sehen. Bilder kommen nicht dorthin. Diese Prüfung wird nicht wieder gefragt.', 'Escriba el motivo. Va al issue, donde lo leen todos los que lo ven. Las imágenes no van allí. Esta prueba no se vuelve a preguntar.'],
  saysCannotRun: ['Write what happened: the build does not open, or it is another version. The agent fixes that and asks again.', 'Напишите, что случилось: сборка не открывается, или версия другая. Агент исправит это и спросит снова.', 'Напишіть, що сталося: збірка не відкривається або версія інша. Агент виправить це і спитає знову.', 'Schreiben Sie, was passiert ist: Der Build öffnet sich nicht, oder es ist eine andere Version. Der Agent behebt das und fragt wieder.', 'Escriba qué pasó: la compilación no se abre o es otra versión. El agente lo arregla y pregunta de nuevo.'],
  saysAutomate: ['Write why no person is needed here. The agent checks it itself.', 'Напишите, почему человек тут не нужен. Агент проверит сам.', 'Напишіть, чому людина тут не потрібна. Агент перевірить сам.', 'Schreiben Sie, warum hier kein Mensch nötig ist. Der Agent prüft es selbst.', 'Escriba por qué no hace falta una persona. El agente lo comprueba.'],
  sendNow: ['You can send now; the other checks are asked again.', 'Можно отправить сразу, остальное спросят снова.', 'Можна надіслати одразу, решту спитають знову.', 'Sie können jetzt senden; die übrigen Prüfungen werden wieder gefragt.', 'Puede enviar ya; las demás pruebas se preguntan de nuevo.'],
  wordsHere: ['Your words.', 'Ваши слова.', 'Ваші слова.', 'Ihre Worte.', 'Sus palabras.'],
  addShot: ['Add a screenshot…', 'Добавить скриншот…', 'Додати знімок…', 'Screenshot hinzufügen…', 'Añadir una captura…'],
  takeAway: ['Remove the picture', 'Убрать картинку', 'Прибрати знімок', 'Bild entfernen', 'Quitar la imagen'],
  needsWords: ['This answer needs words.', 'Для этого ответа нужны слова.', 'Для цієї відповіді потрібні слова.', 'Diese Antwort braucht Worte.', 'Esta respuesta necesita palabras.'],
  tooManyHere: ['An answer takes at most 5 pictures. This one was not added.', 'К одному ответу можно добавить не больше 5 картинок. Эта не добавлена.', 'До однієї відповіді можна додати щонайбільше 5 знімків. Цей не додано.', 'Eine Antwort fasst höchstens 5 Bilder. Dieses wurde nicht hinzugefügt.', 'Una respuesta admite hasta 5 imágenes. Esta no se añadió.'],
  alreadyDone: ['Already done', 'Уже решено', 'Уже вирішено', 'Schon erledigt', 'Ya resuelto'],
  laterChecks: ['After the release there will be more checks. They hold nothing back', 'После выпуска будут ещё проверки. Они ничего не задерживают', 'Після випуску будуть ще перевірки. Вони нічого не затримують', 'Nach der Veröffentlichung gibt es weitere Prüfungen. Sie halten nichts auf', 'Después de la versión habrá más pruebas. No retrasan nada'],
  replaced: ['The agent showed a newer round in place of this one. Your answers here were not sent.', 'Агент показал новый раунд вместо этого. Ваши ответы здесь не отправлены.', 'Агент показав новий раунд замість цього. Ваші відповіді тут не надіслано.', 'Der Agent hat statt dieser eine neuere Runde gezeigt. Ihre Antworten hier wurden nicht gesendet.', 'El agente mostró una ronda más nueva en lugar de esta. Sus respuestas aquí no se enviaron.'],
  openNewer: ['Open the newer round', 'Открыть новый раунд', 'Відкрити новий раунд', 'Neuere Runde öffnen', 'Abrir la ronda nueva'],
  closed: ['The agent closed these tests. Nothing was sent.', 'Агент закрыл эти проверки. Ничего не отправлено.', 'Агент закрив ці перевірки. Нічого не надіслано.', 'Der Agent hat diese Prüfungen geschlossen. Es wurde nichts gesendet.', 'El agente cerró estas pruebas. No se envió nada.'],
  notKept: ['Your answers could not be kept on this computer. Send them before you close this page.', 'Не удалось сохранить ответы на этом компьютере. Отправьте их до закрытия страницы.', 'Не вдалося зберегти відповіді на цьому комп’ютері. Надішліть їх до закриття сторінки.', 'Ihre Antworten konnten auf diesem Computer nicht gespeichert werden. Senden Sie sie, bevor Sie diese Seite schließen.', 'No se pudieron guardar sus respuestas en este equipo. Envíelas antes de cerrar esta página.'],
  updateServer: ['Update coai-mcp on {} to send the answers. Nothing was sent.', 'Чтобы отправить ответы, обновите coai-mcp на {}. Ничего не отправлено.', 'Щоб надіслати відповіді, оновіть coai-mcp на {}. Нічого не надіслано.', 'Aktualisieren Sie coai-mcp auf {}, um die Antworten zu senden. Es wurde nichts gesendet.', 'Actualice coai-mcp en {} para enviar las respuestas. No se envió nada.'],
  answerNotKnown: ['There was no answer, so it is not known whether your answers were recorded. Send again: they are not recorded twice.', 'Ответа не было, поэтому неизвестно, записаны ли ваши ответы. Отправьте ещё раз: дважды они не запишутся.', 'Відповіді не було, тож невідомо, чи записано ваші відповіді. Надішліть ще раз: двічі вони не запишуться.', 'Es kam keine Antwort, daher ist nicht bekannt, ob Ihre Antworten festgehalten sind. Senden Sie noch einmal: Doppelt werden sie nicht festgehalten.', 'No hubo respuesta, así que no se sabe si sus respuestas quedaron anotadas. Envíe otra vez: no se anotan dos veces.'],
} as const satisfies Readonly<Record<string, Row>>;

/** The words of this page, and those of a gate's page that it shares (Send, the number, the way to the terminal, the pictures). */
export type ManualWords = Readonly<Record<keyof typeof ROWS, string>> & { readonly gate: GateWords };

export function manualWords(language: GateLanguage): ManualWords {
  const at = GATE_LANGUAGES.indexOf(language);

  return { ...Object.fromEntries(Object.entries(ROWS).map(([key, row]) => [key, row[at]])), gate: gateWords(language) } as unknown as ManualWords;
}
