/** The map of the gates in Ukrainian, German and Spanish: {@link MapWords} says what each word is for. */
import type { MapWords } from './gateMapWordsShape';

export const uk: MapWords = {
  title: 'Карта гейтів',
  onward: 'далі', unapproved: 'далі без схвалення', back: 'назад', skip: 'можна пропустити', you: 'ви', waitsForYou: 'чекають на вас', models: 'моделі', theyChoose: 'обирають вони',
  aside: 'Будь-коли, поруч із дорогою', writing: 'Агент пише код', pullRequest: 'Pull request і мерж', release: 'Випуск',
  backTo: {
    PlanReview: 'зауваження: план ще раз', ArchitectureGate: '«Жоден»: малюємо знову', DesignGate: '«Жоден»: малюємо знову', CodeReview: 'зауваження: виправити код',
    TestsReview: 'зауваження: виправити тести', FeatureReview: 'блокує: читають ще раз',
  },
  codeAgain: 'новий коміт: код ще раз', manualAgain: 'тест не пройшов: виправити, код ще раз', noArchitecture: 'архітектура не змінюється', noDesign: 'екран не змінюється', noFeature: 'фіча невелика', noManual: 'для вас перевірок немає',
  who: 'Кого питають', whatTheySee: 'Що вони бачать', steps: 'По кроках', next: 'Що буде далі', limits: 'Межі', use: 'Скільки разів',
  nobody: 'Для цього нікого не ввімкнено.', leftOut: 'Увімкнені, але тут не беруть участі:', off: 'Цю перевірку вимкнено в налаштуваннях.', settings: 'Налаштування', log: 'Показати в журналі',
  roundsNow: 'Зараз у налаштуваннях: раундів до {0}, у кожної ролі відкритих зауважень не більше {1}.', turnsNow: 'Зараз у налаштуваннях: до {0} відповідей в одній бесіді.',
  questionsNow: 'Зараз у налаштуваннях: до {0} запитань за сесію.',
  times: 'за 30 днів: {0}', noRecord: 'за 30 днів записів немає', notTracked: 'у цій базі не рахується', last: 'востаннє {0}', skipped: 'пропущено: {0}', noCounts: 'чисел немає', counting: 'Рахую…',
  counted: 'Числа за 30 днів, база: {0} · {1}', recount: 'Порахувати знову', noServer: 'Чисел немає: coai-mcp на цьому боці не встановлено. Сама карта працює.',
  oldServer: 'Чисел немає: встановлений coai-mcp старіший за цю сторінку. Сама карта працює.', late: 'Чисел немає: coai-mcp не відповів вчасно. Сама карта працює.',
  unread: 'Чисел немає: {0}. Сама карта працює.', install: 'Встановити новий',
  stops: {
    PlanReview: {
      name: 'План', when: 'Завжди, до першого рядка коду.', sees: 'Текст плану і правила репозиторію.', steps: ['агент пише план', 'моделі читають', 'агент вирішує кожне зауваження'],
      next: {
        proceed: 'Добре: йдемо далі.', revise: 'Зауважень забагато. Агент змінює план, і моделі читають ще раз.', good_enough: 'Раунди скінчилися, а зауваження є. Агент вирішує кожне і йде далі.',
        not_reviewed: 'Ніхто не відповів. Робота йде далі, і журнал це каже.',
      },
    },
    ArchitectureGate: {
      name: 'Архітектура', when: 'Лише якщо в плані сказано, що архітектура змінюється.', sees: 'План, схема «зараз» і два або три варіанти. Код гілки їм можна читати.',
      steps: ['агент малює', 'моделі дивляться', 'агент виправляє', 'обирають варіант'],
      next: {
        proceed: 'Зауважень небагато. Креслення йде на вибір.', chosen: 'Варіант обрано: йдемо далі.', neither: '«Жоден»: агент малює знову за нотаткою.',
        good_enough: 'Зауваження є. Агент виправляє креслення і показує.', not_reviewed: 'Моделі не відповіли. Креслення все одно йде на вибір, з позначкою.',
      },
      rule: 'Один раунд на кожне креслення.',
    },
    DesignGate: {
      name: 'Дизайн', when: 'Лише якщо в плані сказано, що змінюється екран.', sees: 'План, малюнок «зараз» і два або три варіанти. Код гілки їм можна читати.',
      steps: ['агент малює', 'моделі дивляться', 'агент виправляє', 'обирають варіант'],
      next: {
        proceed: 'Зауважень небагато. Малюнок іде на вибір.', chosen: 'Варіант обрано: йдемо далі.', neither: '«Жоден»: агент малює знову за нотаткою.',
        good_enough: 'Зауваження є. Агент виправляє малюнок і показує.', not_reviewed: 'Моделі не відповіли. Малюнок усе одно йде на вибір, з позначкою.',
      },
      rule: 'Один раунд на кожен малюнок. Йде після архітектури, якщо потрібні обидва.',
    },
    CodeReview: {
      name: 'Перевірка коду', when: 'Завжди, коли код написано.', sees: 'Зміни гілки та їхня мета.', steps: ['моделі читають', 'агент вирішує кожне зауваження', 'агент виправляє'],
      next: {
        proceed: 'Добре: далі до тестів.', revise: 'Зауважень забагато. Агент виправляє код, і моделі дивляться ще раз.', good_enough: 'Раунди скінчилися, а зауваження є. Агент вирішує кожне і йде далі.',
        not_reviewed: 'Ніхто не відповів. Робота йде далі, і журнал це каже.',
      },
      rule: 'Новий коміт після перевірки можна перевірити знову.',
    },
    TestsReview: {
      name: 'Перевірка тестів', when: 'Коли код пройшов і тести написано.', sees: 'План, список тестів, що вони обіцяють, і зміни гілки.', steps: ['агент перелічує тести', 'моделі читають', 'агент вирішує кожне зауваження'],
      next: {
        proceed: 'Добре: далі до pull request.', revise: 'Бракує важливого тесту, або тест нічого не ловить. Агент виправляє.', good_enough: 'Раунди скінчилися, а зауваження є. Агент вирішує кожне і йде далі.',
        not_reviewed: 'Ніхто не відповів. Робота йде далі, і журнал це каже.',
      },
      rule: 'Якщо її роль вимкнено, перевірка відмовляє. Мовчки вона не проходить.',
    },
    ManualTests: {
      name: 'Ручні перевірки', when: 'Лише якщо після перевірки тестів лишилося те, що можете перевірити тільки ви.', sees: 'Яку збірку відкрити, а для кожного тесту кроки, що має бути і як виглядає помилка.',
      steps: ['агент складає список', 'ви проходите тести', 'агент читає ваші відповіді'],
      next: {
        passed: 'Усе пройшло: далі до pull request.', failed: 'Щось не так. Агент виправляє, код і тести перевіряють ще раз, і до вас приходить наступний раунд.',
        cannot_run: 'Збірка не запустилася або була не та. Агент пише, як її запустити, і питає знову.', automate: 'Агент може перевірити це без вас: він перевіряє сам, і тест зникає зі списку.',
        skipped: 'Ви пропустили тест: причину запишуть в issue, і робота йде далі.',
      },
      rule: 'До 5 тестів перед випуском і до 2 після нього, або агент пояснює, чому їх більше. Тести після випуску йдуть окремим раундом і нічого не затримують.',
    },
    FeatureReview: {
      name: 'Перевірка фічі', when: 'Один раз для кожної готової фічі, перед її випуском.', sees: 'Уся фіча: її план і огляд того, що змінили її pull request.', steps: ['моделі читають', 'просять файли', 'агент вирішує кожне зауваження'],
      next: {
        proceed: 'Добре: можна випускати.', revise: 'Зауваження блокує. Після виправлення фічу читають ще раз.', good_enough: 'Раундів більше не буде, а зауваження є. Виправлення йдуть новими pull request.',
        not_reviewed: 'Ніхто не відповів. Журнал це каже, і випуск іде далі.', skipped: 'Пропущено: фіча невелика, або нікого не ввімкнено.',
      },
      rule: 'Більше двох раундів не буває. Пропуски рахуються окремо.',
    },
    DocumentReview: {
      name: 'Документ', when: 'Коли готова робота це документ, а не код.', sees: 'Текст документа і навіщо він потрібен.', steps: ['моделі читають', 'агент вирішує кожне зауваження'],
      next: {
        proceed: 'Добре: документ готовий.', revise: 'Зауважень забагато. Агент править документ, і моделі читають ще раз.', good_enough: 'Раунди скінчилися, а зауваження є. Агент вирішує кожне і закінчує.',
        not_reviewed: 'Ніхто не відповів. Журнал це каже.',
      },
      rule: 'Своя дорога: плану і коду тут немає.',
    },
    cons: {
      name: 'cons', when: 'До складання плану, після нього і перед тим, як показати вам креслення. А ще коли агент застряг або сумнівається.', sees: 'Запитання агента і код гілки, лише для читання.', steps: ['агент питає', 'моделі відповідають', 'агент перевіряє пораду'],
      next: { answered: 'Відповідь є: агент перевіряє її і вирішує сам.', silent: 'Відповіді немає: причина в журналі, робота йде далі.' },
      rule: 'Це порада, а не наказ.',
    },
    consask: {
      name: 'consask', when: 'Перед тим як агент поставить запитання вам.', sees: 'Запитання, варіанти і що вже пробували. Папки, лише якщо ви їх дозволили.', steps: ['агент хоче спитати вас', 'моделі відповідають', 'агент бере відповідь'],
      next: { answered: 'Відповідь є: вас не відволікають.', silent: 'Відповіді немає, або моделі сперечаються: запитання приходить до вас.' },
    },
  },
};

export const de: MapWords = {
  title: 'Karte der Prüfungen',
  onward: 'weiter', unapproved: 'weiter ohne Zustimmung', back: 'zurück', skip: 'kann entfallen', you: 'Sie', waitsForYou: 'wartet auf Sie', models: 'Modelle', theyChoose: 'sie wählen',
  aside: 'Jederzeit, neben dem Weg', writing: 'Der Agent schreibt den Code', pullRequest: 'Pull Request und Merge', release: 'Release',
  backTo: {
    PlanReview: 'Befunde: Plan noch einmal', ArchitectureGate: '„Keine“: neu zeichnen', DesignGate: '„Keine“: neu zeichnen', CodeReview: 'Befunde: Code korrigieren',
    TestsReview: 'Befunde: Tests korrigieren', FeatureReview: 'blockiert: noch einmal lesen',
  },
  codeAgain: 'neuer Commit: Code noch einmal', manualAgain: 'Test fehlgeschlagen: korrigieren, Code noch einmal', noArchitecture: 'Architektur bleibt', noDesign: 'Oberfläche bleibt', noFeature: 'kleines Feature', noManual: 'keine Prüfung für Sie',
  who: 'Wer gefragt wird', whatTheySee: 'Was sie sehen', steps: 'Schritt für Schritt', next: 'Was danach kommt', limits: 'Grenzen', use: 'Nutzung',
  nobody: 'Dafür ist niemand eingeschaltet.', leftOut: 'Eingeschaltet, aber hier nie gefragt:', off: 'Diese Prüfung ist in den Einstellungen ausgeschaltet.', settings: 'Einstellungen', log: 'Im Protokoll zeigen',
  roundsNow: 'Jetzt in den Einstellungen: bis zu {0} Runden, und jede Rolle besteht mit bis zu {1} offenen Befunden.', turnsNow: 'Jetzt in den Einstellungen: bis zu {0} Antworten in einer Beratung.',
  questionsNow: 'Jetzt in den Einstellungen: bis zu {0} Fragen pro Sitzung.',
  times: '{0} in 30 Tagen', noRecord: 'kein Eintrag in 30 Tagen', notTracked: 'in dieser Datenbank nicht erfasst', last: 'zuletzt {0}', skipped: 'übersprungen: {0}', noCounts: 'keine Zahlen', counting: 'Wird gezählt…',
  counted: 'Zahlen aus 30 Tagen, Datenbank: {0} · {1}', recount: 'Neu zählen', noServer: 'Keine Zahlen: coai-mcp ist auf dieser Seite nicht installiert. Die Karte selbst funktioniert.',
  oldServer: 'Keine Zahlen: Das installierte coai-mcp ist älter als diese Seite. Die Karte selbst funktioniert.', late: 'Keine Zahlen: coai-mcp hat nicht rechtzeitig geantwortet. Die Karte selbst funktioniert.',
  unread: 'Keine Zahlen: {0}. Die Karte selbst funktioniert.', install: 'Neue Version installieren',
  stops: {
    PlanReview: {
      name: 'Plan', when: 'Immer, vor der ersten Zeile Code.', sees: 'Den Text des Plans und die Regeln des Repositorys.', steps: ['der Agent schreibt den Plan', 'die Modelle lesen', 'der Agent entscheidet jeden Befund'],
      next: {
        proceed: 'Gut: weiter.', revise: 'Zu viele Befunde. Der Agent ändert den Plan, und die Modelle lesen noch einmal.', good_enough: 'Keine Runden mehr, aber noch Befunde. Der Agent entscheidet jeden und macht weiter.',
        not_reviewed: 'Niemand hat geantwortet. Die Arbeit geht weiter, und das Protokoll sagt es.',
      },
    },
    ArchitectureGate: {
      name: 'Architektur', when: 'Nur wenn der Plan sagt, dass sich die Architektur ändert.', sees: 'Den Plan, ein Bild von heute und zwei oder drei Varianten. Den Code des Branches dürfen sie lesen.',
      steps: ['der Agent zeichnet', 'die Modelle schauen', 'der Agent korrigiert', 'eine Variante wird gewählt'],
      next: {
        proceed: 'Wenige Befunde. Die Zeichnung geht zur Wahl.', chosen: 'Eine Variante ist gewählt: weiter.', neither: '„Keine“: Der Agent zeichnet nach der Notiz neu.',
        good_enough: 'Es gibt Befunde. Der Agent korrigiert die Zeichnung und zeigt sie.', not_reviewed: 'Kein Modell hat geantwortet. Die Zeichnung geht trotzdem zur Wahl, mit Hinweis.',
      },
      rule: 'Eine Runde für jede Zeichnung.',
    },
    DesignGate: {
      name: 'Design', when: 'Nur wenn der Plan sagt, dass sich eine Oberfläche ändert.', sees: 'Den Plan, ein Bild von heute und zwei oder drei Varianten. Den Code des Branches dürfen sie lesen.',
      steps: ['der Agent zeichnet', 'die Modelle schauen', 'der Agent korrigiert', 'eine Variante wird gewählt'],
      next: {
        proceed: 'Wenige Befunde. Die Zeichnung geht zur Wahl.', chosen: 'Eine Variante ist gewählt: weiter.', neither: '„Keine“: Der Agent zeichnet nach der Notiz neu.',
        good_enough: 'Es gibt Befunde. Der Agent korrigiert die Zeichnung und zeigt sie.', not_reviewed: 'Kein Modell hat geantwortet. Die Zeichnung geht trotzdem zur Wahl, mit Hinweis.',
      },
      rule: 'Eine Runde für jede Zeichnung. Sie kommt nach der Architektur, wenn beide nötig sind.',
    },
    CodeReview: {
      name: 'Code-Prüfung', when: 'Immer, wenn der Code geschrieben ist.', sees: 'Die Änderungen des Branches und ihren Zweck.', steps: ['die Modelle lesen', 'der Agent entscheidet jeden Befund', 'der Agent korrigiert'],
      next: {
        proceed: 'Gut: weiter zu den Tests.', revise: 'Zu viele Befunde. Der Agent korrigiert den Code, und die Modelle schauen noch einmal.', good_enough: 'Keine Runden mehr, aber noch Befunde. Der Agent entscheidet jeden und macht weiter.',
        not_reviewed: 'Niemand hat geantwortet. Die Arbeit geht weiter, und das Protokoll sagt es.',
      },
      rule: 'Ein neuer Commit nach der Prüfung kann wieder geprüft werden.',
    },
    TestsReview: {
      name: 'Test-Prüfung', when: 'Wenn der Code bestanden hat und die Tests geschrieben sind.', sees: 'Den Plan, die Liste der Tests, was sie versprechen, und die Änderungen des Branches.',
      steps: ['der Agent listet die Tests', 'die Modelle lesen', 'der Agent entscheidet jeden Befund'],
      next: {
        proceed: 'Gut: weiter zum Pull Request.', revise: 'Ein wichtiger Test fehlt, oder einer fängt nichts. Der Agent korrigiert es.', good_enough: 'Keine Runden mehr, aber noch Befunde. Der Agent entscheidet jeden und macht weiter.',
        not_reviewed: 'Niemand hat geantwortet. Die Arbeit geht weiter, und das Protokoll sagt es.',
      },
      rule: 'Ist ihre Rolle aus, lehnt diese Prüfung ab. Sie besteht nicht stillschweigend.',
    },
    ManualTests: {
      name: 'Manuelle Tests', when: 'Nur wenn die Test-Prüfung etwas übrig lässt, das nur Sie prüfen können.', sees: 'Welchen Build Sie öffnen, und für jeden Test die Schritte, was zu sehen sein muss und wie ein Fehler aussieht.',
      steps: ['der Agent stellt die Liste auf', 'Sie gehen die Tests durch', 'der Agent liest Ihre Antworten'],
      next: {
        passed: 'Alles bestanden: weiter zum Pull Request.', failed: 'Etwas stimmt nicht. Der Agent korrigiert es, Code und Tests werden noch einmal geprüft, und Sie bekommen die nächste Runde.',
        cannot_run: 'Der Build startete nicht oder war der falsche. Der Agent sagt, wie er startet, und fragt noch einmal.', automate: 'Der Agent kann es ohne Sie prüfen: Er tut es selbst, und der Test verlässt Ihre Liste.',
        skipped: 'Sie haben einen Test übersprungen: Der Grund kommt ins Issue, und die Arbeit geht weiter.',
      },
      rule: 'Bis zu 5 Tests vor dem Release und 2 danach, oder der Agent sagt, warum es mehr sind. Die nach dem Release sind eine eigene Runde und halten nichts auf.',
    },
    FeatureReview: {
      name: 'Feature-Prüfung', when: 'Einmal für jedes fertige Feature, vor seinem Release.', sees: 'Das ganze Feature: seinen Plan und einen Überblick über das, was seine Pull Requests geändert haben.', steps: ['die Modelle lesen', 'sie bitten um Dateien', 'der Agent entscheidet jeden Befund'],
      next: {
        proceed: 'Gut: Das Release kann kommen.', revise: 'Ein Befund blockiert. Nach der Korrektur wird das Feature noch einmal gelesen.',
        good_enough: 'Es gibt keine weitere Runde, aber noch Befunde. Korrekturen kommen als neue Pull Requests.', not_reviewed: 'Niemand hat geantwortet. Das Protokoll sagt es, und das Release geht weiter.',
        skipped: 'Übersprungen: ein kleines Feature, oder niemand ist eingeschaltet.',
      },
      rule: 'Nie mehr als zwei Runden. Übersprungene werden getrennt gezählt.',
    },
    DocumentReview: {
      name: 'Dokument', when: 'Wenn die fertige Arbeit ein Dokument ist und kein Code.', sees: 'Den Text des Dokuments und seinen Zweck.', steps: ['die Modelle lesen', 'der Agent entscheidet jeden Befund'],
      next: {
        proceed: 'Gut: Das Dokument ist fertig.', revise: 'Zu viele Befunde. Der Agent ändert das Dokument, und die Modelle lesen noch einmal.', good_enough: 'Keine Runden mehr, aber noch Befunde. Der Agent entscheidet jeden und ist fertig.',
        not_reviewed: 'Niemand hat geantwortet. Das Protokoll sagt es.',
      },
      rule: 'Ein eigener Weg: kein Plan und kein Code.',
    },
    cons: {
      name: 'cons', when: 'Bevor ein Plan geschrieben wird, danach, und bevor Ihnen Zeichnungen gezeigt werden. Auch wenn der Agent festhängt oder zweifelt.', sees: 'Die Frage des Agenten und den Code des Branches, nur zum Lesen.', steps: ['der Agent fragt', 'die Modelle antworten', 'der Agent prüft den Rat'],
      next: { answered: 'Es gibt eine Antwort: Der Agent prüft sie und entscheidet.', silent: 'Keine Antwort: Der Grund steht im Protokoll, und die Arbeit geht weiter.' },
      rule: 'Es ist ein Rat, kein Befehl.',
    },
    consask: {
      name: 'consask', when: 'Bevor der Agent Ihnen eine Frage stellt.', sees: 'Die Frage, die Optionen und was versucht wurde. Ordner nur, wenn Sie sie erlaubt haben.', steps: ['der Agent will Sie fragen', 'die Modelle antworten', 'der Agent nimmt die Antwort'],
      next: { answered: 'Es gibt eine Antwort: Sie werden nicht gestört.', silent: 'Keine Antwort, oder die Modelle sind uneins: Die Frage kommt zu Ihnen.' },
    },
  },
};

export const es: MapWords = {
  title: 'Mapa de los controles',
  onward: 'adelante', unapproved: 'adelante sin aprobación', back: 'atrás', skip: 'se puede omitir', you: 'usted', waitsForYou: 'le espera a usted', models: 'modelos', theyChoose: 'eligen ellos',
  aside: 'En cualquier momento, junto al camino', writing: 'El agente escribe el código', pullRequest: 'Pull request y merge', release: 'Publicación',
  backTo: {
    PlanReview: 'hallazgos: el plan otra vez', ArchitectureGate: '«Ninguna»: se dibuja de nuevo', DesignGate: '«Ninguna»: se dibuja de nuevo', CodeReview: 'hallazgos: corregir el código',
    TestsReview: 'hallazgos: corregir las pruebas', FeatureReview: 'bloquea: se lee otra vez',
  },
  codeAgain: 'nuevo commit: el código otra vez', manualAgain: 'falló una prueba: corregir, el código otra vez', noArchitecture: 'la arquitectura no cambia', noDesign: 'la pantalla no cambia', noFeature: 'una funcionalidad pequeña', noManual: 'nada que comprobar usted',
  who: 'A quién se pregunta', whatTheySee: 'Qué ven', steps: 'Paso a paso', next: 'Qué viene después', limits: 'Límites', use: 'Uso',
  nobody: 'No hay nadie activado para esto.', leftOut: 'Activados, pero aquí no participan:', off: 'Esta revisión está desactivada en los ajustes.', settings: 'Ajustes', log: 'Mostrar en el registro',
  roundsNow: 'Ahora en los ajustes: hasta {0} rondas, y cada rol pasa con hasta {1} hallazgos abiertos.', turnsNow: 'Ahora en los ajustes: hasta {0} respuestas en una consulta.',
  questionsNow: 'Ahora en los ajustes: hasta {0} preguntas por sesión.',
  times: '{0} en 30 días', noRecord: 'sin registros en 30 días', notTracked: 'no se cuenta en esta base', last: 'última vez {0}', skipped: 'omitidas: {0}', noCounts: 'sin números', counting: 'Contando…',
  counted: 'Números de 30 días, base: {0} · {1}', recount: 'Contar de nuevo', noServer: 'Sin números: coai-mcp no está instalado en este lado. El mapa funciona.',
  oldServer: 'Sin números: el coai-mcp instalado es más antiguo que esta página. El mapa funciona.', late: 'Sin números: coai-mcp no respondió a tiempo. El mapa funciona.',
  unread: 'Sin números: {0}. El mapa funciona.', install: 'Instalar el nuevo',
  stops: {
    PlanReview: {
      name: 'Plan', when: 'Siempre, antes de la primera línea de código.', sees: 'El texto del plan y las reglas del repositorio.', steps: ['el agente escribe el plan', 'los modelos lo leen', 'el agente decide cada hallazgo'],
      next: {
        proceed: 'Bien: adelante.', revise: 'Demasiados hallazgos. El agente cambia el plan y los modelos lo leen otra vez.', good_enough: 'No quedan rondas, pero sí hallazgos. El agente decide cada uno y sigue.',
        not_reviewed: 'Nadie respondió. El trabajo sigue, y el registro lo dice.',
      },
    },
    ArchitectureGate: {
      name: 'Arquitectura', when: 'Solo si el plan dice que cambia la arquitectura.', sees: 'El plan, un esquema de hoy y dos o tres variantes. Pueden leer el código de la rama.',
      steps: ['el agente dibuja', 'los modelos miran', 'el agente corrige', 'se elige una variante'],
      next: {
        proceed: 'Pocos hallazgos. El dibujo pasa a la elección.', chosen: 'Hay una variante elegida: adelante.', neither: '«Ninguna»: el agente dibuja de nuevo según la nota.',
        good_enough: 'Hay hallazgos. El agente corrige el dibujo y lo muestra.', not_reviewed: 'Ningún modelo respondió. El dibujo pasa igualmente a la elección, con un aviso.',
      },
      rule: 'Una ronda para cada dibujo.',
    },
    DesignGate: {
      name: 'Diseño', when: 'Solo si el plan dice que cambia una pantalla.', sees: 'El plan, una imagen de hoy y dos o tres variantes. Pueden leer el código de la rama.',
      steps: ['el agente dibuja', 'los modelos miran', 'el agente corrige', 'se elige una variante'],
      next: {
        proceed: 'Pocos hallazgos. El dibujo pasa a la elección.', chosen: 'Hay una variante elegida: adelante.', neither: '«Ninguna»: el agente dibuja de nuevo según la nota.',
        good_enough: 'Hay hallazgos. El agente corrige el dibujo y lo muestra.', not_reviewed: 'Ningún modelo respondió. El dibujo pasa igualmente a la elección, con un aviso.',
      },
      rule: 'Una ronda para cada dibujo. Va después de la arquitectura si hacen falta las dos.',
    },
    CodeReview: {
      name: 'Revisión del código', when: 'Siempre, cuando el código está escrito.', sees: 'Los cambios de la rama y para qué son.', steps: ['los modelos leen', 'el agente decide cada hallazgo', 'el agente corrige'],
      next: {
        proceed: 'Bien: adelante a las pruebas.', revise: 'Demasiados hallazgos. El agente corrige el código y los modelos miran otra vez.', good_enough: 'No quedan rondas, pero sí hallazgos. El agente decide cada uno y sigue.',
        not_reviewed: 'Nadie respondió. El trabajo sigue, y el registro lo dice.',
      },
      rule: 'Un commit nuevo después de la revisión se puede revisar otra vez.',
    },
    TestsReview: {
      name: 'Revisión de las pruebas', when: 'Cuando el código ha pasado y las pruebas están escritas.', sees: 'El plan, la lista de pruebas, lo que prometen y los cambios de la rama.',
      steps: ['el agente enumera las pruebas', 'los modelos leen', 'el agente decide cada hallazgo'],
      next: {
        proceed: 'Bien: adelante al pull request.', revise: 'Falta una prueba importante, o una no detecta nada. El agente lo corrige.', good_enough: 'No quedan rondas, pero sí hallazgos. El agente decide cada uno y sigue.',
        not_reviewed: 'Nadie respondió. El trabajo sigue, y el registro lo dice.',
      },
      rule: 'Si su rol está desactivado, esta revisión se niega. No pasa en silencio.',
    },
    ManualTests: {
      name: 'Pruebas manuales', when: 'Solo si la revisión de las pruebas deja algo que solo usted puede comprobar.', sees: 'Qué versión abrir y, para cada prueba, los pasos, lo que debe verse y cómo se ve un fallo.',
      steps: ['el agente prepara la lista', 'usted hace las pruebas', 'el agente lee sus respuestas'],
      next: {
        passed: 'Todo pasó: adelante al pull request.', failed: 'Algo está mal. El agente lo corrige, el código y las pruebas se revisan otra vez, y usted recibe la siguiente ronda.',
        cannot_run: 'La versión no arrancó o no era la correcta. El agente dice cómo arranca y pregunta de nuevo.', automate: 'El agente puede comprobarlo sin usted: lo hace él, y la prueba sale de su lista.',
        skipped: 'Usted omitió una prueba: el motivo va a la issue, y el trabajo sigue.',
      },
      rule: 'Hasta 5 pruebas antes de publicar y 2 después, o el agente dice por qué hay más. Las de después son una ronda propia y no retienen nada.',
    },
    FeatureReview: {
      name: 'Revisión de la funcionalidad', when: 'Una vez por cada funcionalidad terminada, antes de publicarla.', sees: 'Toda la funcionalidad: su plan y un resumen de lo que cambiaron sus pull requests.', steps: ['los modelos leen', 'piden archivos', 'el agente decide cada hallazgo'],
      next: {
        proceed: 'Bien: se puede publicar.', revise: 'Un hallazgo bloquea. Tras la corrección, la funcionalidad se lee una vez más.', good_enough: 'No habrá más rondas, pero quedan hallazgos. Las correcciones van en nuevos pull requests.',
        not_reviewed: 'Nadie respondió. El registro lo dice, y la publicación sigue.', skipped: 'Omitida: una funcionalidad pequeña, o no hay nadie activado.',
      },
      rule: 'Nunca más de dos rondas. Las omitidas se cuentan aparte.',
    },
    DocumentReview: {
      name: 'Documento', when: 'Cuando el trabajo terminado es un documento y no código.', sees: 'El texto del documento y para qué sirve.', steps: ['los modelos leen', 'el agente decide cada hallazgo'],
      next: {
        proceed: 'Bien: el documento está listo.', revise: 'Demasiados hallazgos. El agente cambia el documento y los modelos lo leen otra vez.', good_enough: 'No quedan rondas, pero sí hallazgos. El agente decide cada uno y termina.',
        not_reviewed: 'Nadie respondió. El registro lo dice.',
      },
      rule: 'Un camino propio: aquí no hay plan ni código.',
    },
    cons: {
      name: 'cons', when: 'Antes de escribir un plan, después de escribirlo y antes de mostrarle los dibujos. También cuando el agente está atascado o duda.', sees: 'La pregunta del agente y el código de la rama, solo para leer.', steps: ['el agente pregunta', 'los modelos responden', 'el agente comprueba el consejo'],
      next: { answered: 'Hay respuesta: el agente la comprueba y decide.', silent: 'No hay respuesta: el motivo está en el registro y el trabajo sigue.' },
      rule: 'Es un consejo, no una orden.',
    },
    consask: {
      name: 'consask', when: 'Antes de que el agente le haga una pregunta a usted.', sees: 'La pregunta, las opciones y lo que se probó. Carpetas solo si usted las permitió.', steps: ['el agente quiere preguntarle', 'los modelos responden', 'el agente toma la respuesta'],
      next: { answered: 'Hay respuesta: no se le molesta.', silent: 'No hay respuesta, o los modelos no coinciden: la pregunta le llega a usted.' },
    },
  },
};
