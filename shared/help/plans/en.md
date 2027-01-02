<!-- words: work plan, feature.yaml, epoch, epic, story, tree, progress, status, done, tokens, cost, time, report, validator, definition of done -->
# Work plans: see how far the work is

## whatItIs

A work plan is a folder in your project that says what has to be built, piece by piece. The tab **Plans** of Settings shows it as a tree, with the state of every piece and what it took.

![tree] The tab Plans. A feature has epochs, an epoch has epics, and an epic has stories.

- A **feature** is the whole thing that you want. Its folder holds the file `feature.yaml`.
- An **epoch** is a part that can be used by itself.
- An **epic** is a group of stories.
- A **story** is one piece of work, for one AI. It is the last level.

## why

When AIs work for hours, you want to know what is done, what is not, and what it took. coai reads that from the work itself, so nobody has to keep a list by hand.

## setup

Nothing to switch on. You need a folder with a plan, in a project that uses git. Your AI can write one: tell it what you want to build, and ask for a coai work plan. Then ask it to check the plan with `validate_work`.

The tab needs the coai server on this computer.

## usage

Open Settings and choose the tab **Plans**, or run **CoAI: show the plans** from the command palette.

- coai looks for plans in the folders that are open in VS Code. **Open a plan by path** opens any other.
- The small arrow beside a name folds and unfolds what is under it.
- The buttons above the table show only one status, for example **open**, or one level, for example **story**.
- **Progress** counts the stories that are done. **Complexity** is how hard the plan calls a story. **security** marks a story that needs more care.

Press the name of a piece to see its report under the table.

![report] The report of one story.

- **Gates run** and **Rounds**: how often other models reviewed it.
- **Consultations (cons)**, **Questions (consask)** and **Role jobs**: how often other models helped.
- **Execution time**, **Tokens in** and **Tokens out**: what it took. It is time and tokens, not money.
- **Definition of done**: what must be true at the end.

A dash means that nobody recorded the number. The word **partial** means that a part of it is missing.

**When is a story done?** When its work has succeeded, and a code review after it has ended and was answered. The words **not gated** mean that the work is ready and this review is still missing. **not reviewed** means that the review ended, but no model answered. An epic or an epoch is done when all its stories are.

While you look at the tab, it reads the plan again every 30 seconds. It never changes your files.

## whatCanGoWrong

**“No plan was found in the open folders.”** coai looks three folders deep, for `feature.yaml`, and lists 20 plans at most. Press **Open a plan by path** for one that lies elsewhere.

**“The server is too old for the Plans page”.** Update the server in the coai side bar, then open the tab again.

**A story is done in its file, but not here.** The report shows both, with the word **declared**. coai goes by the work and the reviews that it recorded, and the report says why.

**“Errors of the validator” in a report.** The plan breaks a rule, for example two stories wait for each other. Give the text to your AI and ask it to repair the plan.

**“This plan may be out of date”.** The last read failed, and the table shows the one before. The message says why.
