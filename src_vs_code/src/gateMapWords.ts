/**
 * The words of the map of the gates (issue #1274), in the languages of Help. Every language has every word: the type says so, so a missing one
 * does not compile. The words of the tools and of the verdicts stay as the log writes them.
 */
import type { HelpLanguage } from './helpSource';
import { de, es, uk } from './gateMapWordsMore';
import type { MapWords } from './gateMapWordsShape';

export { type Ending, ENDINGS, type MapWords, type StopKey } from './gateMapWordsShape';

const en: MapWords = {
  title: 'Map of the gates',
  onward: 'onward', unapproved: 'onward without approval', back: 'back', skip: 'may be skipped', you: 'you', waitsForYou: 'waits for you', models: 'models', theyChoose: 'they choose',
  aside: 'At any time, beside the way', writing: 'The agent writes the code', pullRequest: 'Pull request and merge', release: 'Release',
  backTo: {
    PlanReview: 'findings: the plan again', ArchitectureGate: '"Neither": drawn again', DesignGate: '"Neither": drawn again', CodeReview: 'findings: fix the code',
    TestsReview: 'findings: fix the tests', FeatureReview: 'blocked: read once more',
  },
  codeAgain: 'new commit: the code again', manualAgain: 'a test failed: fix it, the code again', noArchitecture: 'architecture stays', noDesign: 'screens stay', noFeature: 'a small feature', noManual: 'no check for you',
  who: 'Who is asked', whatTheySee: 'What they see', steps: 'Step by step', next: 'What comes next', limits: 'Limits', use: 'Use',
  nobody: 'Nobody is switched on for this.', leftOut: 'Switched on, but never asked here:', off: 'This check is switched off in the settings.', settings: 'Settings', log: 'Show in the log',
  roundsNow: 'In the settings now: rounds – {0} at most; open findings with which a role still passes – {1} at most.', turnsNow: 'In the settings now: up to {0} answers in one consultation.',
  questionsNow: 'In the settings now: up to {0} questions per session.',
  times: '{0} in 30 days', noRecord: 'no record in 30 days', notTracked: 'not tracked in this database', last: 'last {0}', skipped: 'skipped {0}', noCounts: 'no numbers', counting: 'Counting…',
  counted: 'Numbers of 30 days, from: {0} · {1}', recount: 'Count again', noServer: 'No numbers: coai-mcp is not installed on this side. The map itself works.',
  oldServer: 'No numbers: the installed coai-mcp is older than this page. The map itself works.', late: 'No numbers: coai-mcp did not answer in time. The map itself works.',
  unread: 'No numbers: {0}. The map itself works.', install: 'Install the new one',
  stops: {
    PlanReview: {
      name: 'Plan', when: 'Always, before the first line of code.', sees: 'The text of the plan, and the rules of the repository.', steps: ['the agent writes the plan', 'the models read it', 'the agent decides each finding'],
      next: {
        proceed: 'Good: onward.', revise: 'Too many findings. The agent changes the plan and the models read it again.', good_enough: 'No rounds are left, but findings are. The agent decides each and goes on.',
        not_reviewed: 'Nobody answered. Work goes on, and the log says so.',
      },
    },
    ArchitectureGate: {
      name: 'Architecture', when: 'Only when the plan says that the architecture changes.', sees: 'The plan, a diagram of today and two or three variants. They may read the code of the branch.',
      steps: ['the agent draws', 'the models look', 'the agent corrects', 'one variant is chosen'],
      next: {
        proceed: 'Few findings. The drawing goes to the choice.', chosen: 'A variant is chosen: onward.', neither: '"Neither": the agent draws again from the note.',
        good_enough: 'There are findings. The agent corrects the drawing and shows it.', not_reviewed: 'No model answered. The drawing goes to the choice all the same, and says so.',
      },
      rule: 'One round for each drawing.',
    },
    DesignGate: {
      name: 'Design', when: 'Only when the plan says that a screen changes.', sees: 'The plan, a picture of today and two or three variants. They may read the code of the branch.',
      steps: ['the agent draws', 'the models look', 'the agent corrects', 'one variant is chosen'],
      next: {
        proceed: 'Few findings. The drawing goes to the choice.', chosen: 'A variant is chosen: onward.', neither: '"Neither": the agent draws again from the note.',
        good_enough: 'There are findings. The agent corrects the drawing and shows it.', not_reviewed: 'No model answered. The drawing goes to the choice all the same, and says so.',
      },
      rule: 'One round for each drawing. It comes after the architecture when both are needed.',
    },
    CodeReview: {
      name: 'Code review', when: 'Always, when the code is written.', sees: 'The changes of the branch, and what they are for.', steps: ['the models read', 'the agent decides each finding', 'the agent fixes'],
      next: {
        proceed: 'Good: onward to the tests.', revise: 'Too many findings. The agent fixes the code and the models look again.', good_enough: 'No rounds are left, but findings are. The agent decides each and goes on.',
        not_reviewed: 'Nobody answered. Work goes on, and the log says so.',
      },
      rule: 'A new commit after the review can be reviewed again.',
    },
    TestsReview: {
      name: 'Tests review', when: 'When the code has passed and the tests are written.', sees: 'The plan, the list of tests and what they promise, and the changes of the branch.',
      steps: ['the agent lists the tests', 'the models read', 'the agent decides each finding'],
      next: {
        proceed: 'Good: onward to the pull request.', revise: 'An important test is missing, or one catches nothing. The agent fixes it.', good_enough: 'No rounds are left, but findings are. The agent decides each and goes on.',
        not_reviewed: 'Nobody answered. Work goes on, and the log says so.',
      },
      rule: 'When its role is off, this review refuses. It does not pass in silence.',
    },
    ManualTests: {
      name: 'Manual tests', when: 'Only when the tests review leaves a check that nobody but you can do.', sees: 'The build to open, and for each test the steps, what must be seen and what a failure looks like.',
      steps: ['the agent lists the checks', 'you go through them', 'the agent reads your answers'],
      next: {
        passed: 'Everything passed: onward to the pull request.', failed: 'Something is wrong. The agent fixes it, the code and the tests are reviewed again, and you get the next round.',
        cannot_run: 'The build did not start, or it was the wrong one. The agent says how it starts, and asks again.', automate: 'The agent can check it without you: it does so, and the test leaves your list.',
        skipped: 'You skipped a test: the reason goes into the issue, and work goes on.',
      },
      rule: 'Up to 5 tests before the release and 2 after it, or the agent says why there are more. Those after the release are a round of their own and hold nothing back.',
    },
    FeatureReview: {
      name: 'Feature review', when: 'Once for each finished feature, before its release.', sees: 'The whole feature: its plan and an outline of what its pull requests changed.', steps: ['the models read', 'they ask for files', 'the agent decides each finding'],
      next: {
        proceed: 'Good: it can be released.', revise: 'A finding blocks. After its fix the feature is read once more.', good_enough: 'There is no further round, but findings are left. Fixes go in new pull requests.',
        not_reviewed: 'Nobody answered. The log says so, and the release goes on.', skipped: 'Skipped: a small feature, or nobody is switched on.',
      },
      rule: 'Never more than two rounds. Skipped ones are counted apart.',
    },
    DocumentReview: {
      name: 'Document', when: 'When the finished work is a document and not code.', sees: 'The text of the document, and what it is for.', steps: ['the models read', 'the agent decides each finding'],
      next: {
        proceed: 'Good: the document is ready.', revise: 'Too many findings. The agent changes the document and the models read it again.', good_enough: 'No rounds are left, but findings are. The agent decides each and ends.',
        not_reviewed: 'Nobody answered. The log says so.',
      },
      rule: 'A way of its own: no plan and no code here.',
    },
    cons: {
      name: 'cons', when: 'Before a plan is written, after it is written, and before drawings are shown to you. Also when the agent is stuck or in doubt.', sees: 'The question of the agent, and the code of the branch, to read only.', steps: ['the agent asks', 'the models answer', 'the agent checks the advice'],
      next: { answered: 'An answer came: the agent checks it and decides.', silent: 'No answer: the reason is in the log and work goes on.' },
      rule: 'It is advice, not an order.',
    },
    consask: {
      name: 'consask', when: 'Before the agent puts a question to you.', sees: 'The question, the options and what was tried. Folders only if you allowed them.', steps: ['the agent wants to ask you', 'the models answer', 'the agent takes the answer'],
      next: { answered: 'There is an answer: you are not disturbed.', silent: 'No answer, or the models disagree: the question comes to you.' },
    },
  },
};

const ru: MapWords = {
  title: 'Карта гейтов',
  onward: 'дальше', unapproved: 'дальше без одобрения', back: 'назад', skip: 'можно пропустить', you: 'вы', waitsForYou: 'ждут вас', models: 'модели', theyChoose: 'выбирают они',
  aside: 'В любой момент, рядом с дорогой', writing: 'Агент пишет код', pullRequest: 'Pull request и мёрж', release: 'Выпуск',
  backTo: {
    PlanReview: 'замечания: план ещё раз', ArchitectureGate: '«Ни один»: рисуем заново', DesignGate: '«Ни один»: рисуем заново', CodeReview: 'замечания: исправить код',
    TestsReview: 'замечания: исправить тесты', FeatureReview: 'блокирует: читают ещё раз',
  },
  codeAgain: 'новый коммит: код ещё раз', manualAgain: 'тест не прошёл: исправить, код ещё раз', noArchitecture: 'архитектура не меняется', noDesign: 'экран не меняется', noFeature: 'фича маленькая', noManual: 'для вас проверок нет',
  who: 'Кого спрашивают', whatTheySee: 'Что они видят', steps: 'По шагам', next: 'Что будет дальше', limits: 'Лимиты', use: 'Сколько раз',
  nobody: 'Для этого никто не включён.', leftOut: 'Включены, но здесь не участвуют:', off: 'Эта проверка выключена в настройках.', settings: 'Настройки', log: 'Показать в журнале',
  roundsNow: 'Сейчас в настройках: раундов до {0}, у каждой роли открытых замечаний не больше {1}.', turnsNow: 'Сейчас в настройках: до {0} ответов в одной беседе.',
  questionsNow: 'Сейчас в настройках: до {0} вопросов за сессию.',
  times: 'за 30 дней: {0}', noRecord: 'за 30 дней записей нет', notTracked: 'в этой базе не считается', last: 'последний раз {0}', skipped: 'пропущено: {0}', noCounts: 'чисел нет', counting: 'Считаю…',
  counted: 'Числа за 30 дней, база: {0} · {1}', recount: 'Посчитать снова', noServer: 'Чисел нет: coai-mcp на этой стороне не установлен. Сама карта работает.',
  oldServer: 'Чисел нет: установленный coai-mcp старее этой страницы. Сама карта работает.', late: 'Чисел нет: coai-mcp не ответил вовремя. Сама карта работает.',
  unread: 'Чисел нет: {0}. Сама карта работает.', install: 'Установить новый',
  stops: {
    PlanReview: {
      name: 'План', when: 'Всегда, до первой строки кода.', sees: 'Текст плана и правила репозитория.', steps: ['агент пишет план', 'модели читают', 'агент решает каждое замечание'],
      next: {
        proceed: 'Хорошо: идём дальше.', revise: 'Замечаний слишком много. Агент меняет план, и модели читают ещё раз.', good_enough: 'Раунды кончились, а замечания есть. Агент решает каждое и идёт дальше.',
        not_reviewed: 'Никто не ответил. Работа идёт дальше, и журнал это говорит.',
      },
    },
    ArchitectureGate: {
      name: 'Архитектура', when: 'Только если в плане сказано, что архитектура меняется.', sees: 'План, схема «сейчас» и два или три варианта. Код ветки им можно читать.',
      steps: ['агент рисует', 'модели смотрят', 'агент исправляет', 'выбирают вариант'],
      next: {
        proceed: 'Замечаний немного. Чертёж идёт на выбор.', chosen: 'Вариант выбран: идём дальше.', neither: '«Ни один»: агент рисует заново по заметке.',
        good_enough: 'Замечания есть. Агент исправляет чертёж и показывает.', not_reviewed: 'Модели не ответили. Чертёж всё равно идёт на выбор, с пометкой.',
      },
      rule: 'Один раунд на каждый чертёж.',
    },
    DesignGate: {
      name: 'Дизайн', when: 'Только если в плане сказано, что меняется экран.', sees: 'План, рисунок «сейчас» и два или три варианта. Код ветки им можно читать.',
      steps: ['агент рисует', 'модели смотрят', 'агент исправляет', 'выбирают вариант'],
      next: {
        proceed: 'Замечаний немного. Рисунок идёт на выбор.', chosen: 'Вариант выбран: идём дальше.', neither: '«Ни один»: агент рисует заново по заметке.',
        good_enough: 'Замечания есть. Агент исправляет рисунок и показывает.', not_reviewed: 'Модели не ответили. Рисунок всё равно идёт на выбор, с пометкой.',
      },
      rule: 'Один раунд на каждый рисунок. Идёт после архитектуры, если нужны оба.',
    },
    CodeReview: {
      name: 'Ревью кода', when: 'Всегда, когда код написан.', sees: 'Изменения ветки и их цель.', steps: ['модели читают', 'агент решает каждое замечание', 'агент исправляет'],
      next: {
        proceed: 'Хорошо: дальше к тестам.', revise: 'Замечаний слишком много. Агент исправляет код, и модели смотрят ещё раз.', good_enough: 'Раунды кончились, а замечания есть. Агент решает каждое и идёт дальше.',
        not_reviewed: 'Никто не ответил. Работа идёт дальше, и журнал это говорит.',
      },
      rule: 'Новый коммит после проверки можно проверить снова.',
    },
    TestsReview: {
      name: 'Ревью тестов', when: 'Когда код прошёл и тесты написаны.', sees: 'План, список тестов, что они обещают, и изменения ветки.', steps: ['агент перечисляет тесты', 'модели читают', 'агент решает каждое замечание'],
      next: {
        proceed: 'Хорошо: дальше к pull request.', revise: 'Не хватает важного теста, или тест ничего не ловит. Агент исправляет.', good_enough: 'Раунды кончились, а замечания есть. Агент решает каждое и идёт дальше.',
        not_reviewed: 'Никто не ответил. Работа идёт дальше, и журнал это говорит.',
      },
      rule: 'Если её роль выключена, проверка отказывает. Молча она не проходит.',
    },
    ManualTests: {
      name: 'Ручные проверки', when: 'Только если после ревью тестов осталось то, что можете проверить лишь вы.', sees: 'Какую сборку открыть, а для каждого теста шаги, что должно быть и как выглядит ошибка.',
      steps: ['агент составляет список', 'вы проходите тесты', 'агент читает ваши ответы'],
      next: {
        passed: 'Всё прошло: дальше к pull request.', failed: 'Что-то не так. Агент исправляет, код и тесты проверяют ещё раз, и к вам приходит следующий раунд.',
        cannot_run: 'Сборка не запустилась или была не та. Агент пишет, как её запустить, и спрашивает снова.', automate: 'Агент может проверить это без вас: он проверяет сам, и тест уходит из списка.',
        skipped: 'Вы пропустили тест: причину запишут в issue, и работа идёт дальше.',
      },
      rule: 'До 5 тестов перед выпуском и до 2 после него, или агент объясняет, почему их больше. Тесты после выпуска идут отдельным раундом и ничего не задерживают.',
    },
    FeatureReview: {
      name: 'Ревью фичи', when: 'Один раз для каждой готовой фичи, до её выпуска.', sees: 'Вся фича: её план и обзор того, что изменили её pull request.', steps: ['модели читают', 'просят файлы', 'агент решает каждое замечание'],
      next: {
        proceed: 'Хорошо: можно выпускать.', revise: 'Замечание блокирует. После исправления фичу читают ещё один раз.', good_enough: 'Раундов больше не будет, а замечания есть. Исправления идут новыми pull request.',
        not_reviewed: 'Никто не ответил. Журнал это говорит, а выпуск идёт дальше.', skipped: 'Пропущено: фича маленькая, или никто не включён.',
      },
      rule: 'Больше двух раундов не бывает. Пропуски считаются отдельно.',
    },
    DocumentReview: {
      name: 'Документ', when: 'Когда готовая работа это документ, а не код.', sees: 'Текст документа и зачем он нужен.', steps: ['модели читают', 'агент решает каждое замечание'],
      next: {
        proceed: 'Хорошо: документ готов.', revise: 'Замечаний слишком много. Агент правит документ, и модели читают ещё раз.', good_enough: 'Раунды кончились, а замечания есть. Агент решает каждое и заканчивает.',
        not_reviewed: 'Никто не ответил. Журнал это говорит.',
      },
      rule: 'Своя дорога: плана и кода здесь нет.',
    },
    cons: {
      name: 'cons', when: 'До составления плана, после него и перед тем, как показать вам чертежи. А ещё когда агент застрял или сомневается.', sees: 'Вопрос агента и код ветки, только для чтения.', steps: ['агент спрашивает', 'модели отвечают', 'агент проверяет совет'],
      next: { answered: 'Ответ есть: агент проверяет его и решает сам.', silent: 'Ответа нет: причина в журнале, работа идёт дальше.' },
      rule: 'Это совет, а не приказ.',
    },
    consask: {
      name: 'consask', when: 'Перед тем как агент задаст вопрос вам.', sees: 'Вопрос, варианты и что уже пробовали. Папки, только если вы их разрешили.', steps: ['агент хочет спросить вас', 'модели отвечают', 'агент берёт ответ'],
      next: { answered: 'Ответ есть: вас не отвлекают.', silent: 'Ответа нет, или модели спорят: вопрос приходит к вам.' },
    },
  },
};

const WORDS: Readonly<Record<HelpLanguage, MapWords>> = { en, ru, uk, de, es };

export const mapWords = (language: HelpLanguage): MapWords => WORDS[language];

/** A sentence with its values in the places {0}, {1}. */
export const filled = (sentence: string, ...values: readonly (string | number)[]): string =>
  sentence.replace(/\{(\d)\}/g, (_all, at: string) => String(values[Number(at)] ?? ''));
