<!-- words: log, history, rounds, filter, search, export, csv, conversations, consultations, questions, missing, blind spots, team server, administrator, database, recent rounds, statistics, manual tests -->
# The log: Show review rounds

## whatItIs

Show review rounds is the page with everything that other models did for you: reviews, chats, advice, answers and costs. What runs now is there too.

It has seven tabs. The administrator of a Team server sees one more.

## why

A review takes minutes, and your AI tells you only the result. In the log you see who checked the work, what was found, what your AI accepted and what it cost.

## setup

There is nothing to set up. To open the log, press the list button at the top of the ConnectOtherAIs sidebar. You can also run **ConnectOtherAIs: Show review rounds** from the command palette.

## usage

**Rounds** shows one row for each review. It opens on the reviews of today.

![rounds] The tab Rounds after a press on All dates. The newest review still runs. More columns are at the right

- **All dates** shows the older ones too. **From** and **To** take a day and a time.
- Search, or pick a repository, a branch, a stage, a status, a verdict or a vendor. **Clear** removes all of it.
- Scroll the table to the right to see the time, the tokens, the cost and the reviewers.
- Press the name of a column to sort. Press a row to see its reviewers and what they found.
- **took** under a finding means that your AI accepted it. **declined** means that it was rejected, and the reason stands beside it. **open** means that nobody has answered it yet.
- **Status** says what became of a review. For example, `1 ✓ 1 ✗` means one finding accepted and one rejected. **awaiting decisions** means that your AI has not answered the findings yet.
- **Took** is the time that the reviewers needed. After the findings are answered there is a second time: how long that took.
- **Cost** stands for input, output and both together. `~` is an estimate from a price list, and `+` means that it is more, because one price is not known.

![opened] A review that is opened: two reviewers, one finding accepted and one rejected

**Conversations** shows your chats with other models, one row for each turn.

**Consultations** shows each time your AI asked another model for advice, because it was stuck or because a step of its work needs it. A table by work says which step has its advice and where nobody answered. The list under it shows who asked whom, the problem, the advice and the cost. Press **record…** to write down how it ended, if your AI did not. The article about cons explains each word of the table.

**Questions** shows the questions of your AI that other models were asked first, and what happened next. Press the number of models in a row to see each answer.

**Gates** shows the design and architecture drawings on which a choice was made: which variant, when and by whom. The manual tests that you answered are there too, one row for each piece of work. Press the title of a row to see more.

**What each AI has used** shows tokens, money and time. It has an article of its own.

**What it keeps missing** counts the findings that your AI accepted, by kind, by role and by vendor. A vendor is a row of your models, such as codex. An accepted finding is something your AI did not see itself. Under it are the findings that were rejected and then raised again. Use this to improve the instructions of your project.

![missing] What the AI keeps missing, counted over a month

**Conversations**, **Consultations**, **What each AI has used** and **What it keeps missing** have buttons for the period, from **Today** to **Year**. They open on today.

**To export rounds,** press **Export** at the end of a row. For more rows, tick them and press **Export selected…**. The box in the head of the table ticks every row that the filters match. Ticks stay when you change a filter. **Clear selection** removes them. You get a CSV file with one line for each finding, for a program such as Excel.

**The databases.** On **Rounds**, **Consultations**, **Questions** and **What it keeps missing** there is a card for each database of rounds: this window, the other side of this PC (Windows or WSL), and the servers that are open in your terminals. Press a card to see its rounds. A server is asked only when you press its card. Only the database of this window can be changed. The others are marked **read only**.

![databases] Three databases. The one with the tick is shown

**Team server** is for an administrator of a Team server. It shows who in the team used how much: a card for each person, a card for each vendor, the reviews, how much of a plan is used up, and the runs of the last 30 days. Choose **Today**, **Week**, **Month** or **Year**, search for a person, and press **Refresh** to ask again. Other people do not see this tab.

![team] The upper part of the tab Team server, as an administrator sees it

## whatCanGoWrong

- **The table is empty.** It opens on today. Press **All dates**.
- **Your AI says it reviews, but no round runs here.** It may write to another database. Look at the cards above the table and press the other one.
- **“Claude Code does not use this folder.”** This window reads an old folder. Press **Where the data is…**, and then **Use one folder…** in the table that opens.
- **A round says interrupted.** The server was stopped while the round ran. Ask your AI to run the review again.
- **A round says “skipped — did not block”.** No review was run, and the work went on. Open the row to read why.
- **A card cannot be pressed.** The other side does not run, its server is too old, or this window cannot reach it. The card says which, and its tooltip says what to do.
- **The export wrote nothing.** None of the findings could be read. The message names the rounds. Open one and try again. If only some rounds fail, the file is written and says `failed` for them.
