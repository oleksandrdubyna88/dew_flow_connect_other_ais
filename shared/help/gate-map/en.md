<!-- words: map, gates, road, stages, overview, order, which model is asked, how often, count, numbers, limits, plan, architecture, design, code review, tests review, feature review, cons, consask -->
# The map of the gates

## whatItIs

The map is one page that shows the checks of coai and the way a piece of work goes through them, from the plan to the release. Each check is a stop that you can press.

On the way stand six stops: **Plan**, **Architecture**, **Design**, **Code review**, **Tests review** and **Feature review**. Beside the way stand three that can come at any time: **cons**, **consask** and **Document**.

![map] The whole map. Under the name of each stop stands how often it ran in 30 days

## why

Most of these checks run without you, so you do not see which ones there are. The map shows when each one comes, which of your models it asks, what follows its answer, and how often it really ran.

## setup

There is nothing to set up. The numbers come from `coai-mcp`, so it must be installed. Without it you see the map without numbers.

## usage

Move the mouse over the coai sidebar and press the icon **Map of the gates** in its title row. Or run **ConnectOtherAIs: Map of the gates** from the command palette.

**Read the map from top to bottom.** The lines say how the work goes on:

- A green line goes onward: the check is passed, or a variant was chosen.
- A grey line goes onward without approval: the rounds ran out, or nobody answered.
- An orange line goes back: something is corrected and looked at again.
- A dashed line goes past a stop that this work does not need, for example when the screens stay as they are.

Two words can stand at the stops **Architecture** and **Design**. **you** means that the stop waits for your choice. **models** means that the models choose.

**Press a stop,** and its card opens beside the map. In a narrow window it opens under the map.

![card] The card of the code review: who is asked, the steps, what each answer leads to, and the limits

- The first line says when the stop comes.
- **Who is asked** names the models that your settings choose for it now, and the roles if there are several. A model with a line through its name is switched on, but this stop never asks it, because it is on a Team server.
- **What they see** and **Step by step** say what the models get and what happens.
- **What comes next** has a line for each possible end. A word such as `good_enough` is the same one that the log uses.
- **Limits** shows how many rounds, answers or questions your settings allow now.
- **Use** says how often the stop ran in the last 30 days, when it ran last, and how often it was skipped.

**Settings** in the card opens the place where this check is set. **Show in the log** opens **Show review rounds** at the tab of this check, with the same database and with all dates.

**The line above the map** names the database that was counted. If **Show review rounds** is open, it is the one you see there. If not, it is the database of this PC that was used last. **Count again** counts once more.

The list with the name of a language changes the language of the map. The help changes with it.

If you change a setting while the map is open, the card changes too.

## whatCanGoWrong

- **No numbers.** The line above the map says why: `coai-mcp` is not installed, is older than the page, or did not answer in time. Press **Install the new one** or **Count again**, whichever is there. The map itself works.
- **A stop says “not tracked in this database”.** An older `coai-mcp` made this database and did not write this check down. It does not mean that the check never ran.
- **The numbers of a server are missing.** The map never counts a server. If a server is open in **Show review rounds**, the map counts the database of this window instead.
- **“Nobody is switched on for this.”** No model is ticked for this work. Open **Settings**, then **Models**, and tick one.
- **“This check is switched off in the settings.”** Press **Settings** in the card to see its switch or its roles.
- **The manual tests are not on the map.** They come after the tests review and have an article of their own.
