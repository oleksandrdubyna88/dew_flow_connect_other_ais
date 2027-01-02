<!-- words: log, history, rounds, filter, search, export, csv, conversations, consultations, questions, missing, blind spots, team server, administrator, database, recent rounds -->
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

![rounds] The tab Rounds with four reviews. The newest one still runs. More columns are at the right

- **All dates** shows the older ones too. **From** and **To** take a day and a time.
- Search, or pick a repository, a branch, a stage, a status, a verdict or a vendor. **Clear** removes all of it.
- Scroll the table to the right to see the time, the tokens, the cost and the reviewers.
- Press the name of a column to sort. Press a row to see its reviewers and what they found.
- **took** under a finding means that your AI accepted it. **declined** means that it was rejected, and the reason stands beside it.
- **Took** in the table has two times: how long the reviewers needed, and how long the answers to the findings took.

![opened] A review that is opened: two reviewers, one finding accepted and one rejected

**Conversations** shows your chats with other models in the same table, one row for each turn.

**Consultations** shows each time your AI was stuck and asked for advice: who asked whom, the problem, the advice and the cost. Press **record…** to write down how it ended, if your AI did not.

**Questions** shows each question that other models answered before you were asked. Open a row to see the answer of each model.

**Gates** shows the drawings that were decided: what was chosen, when and by whom.

**What each AI has used** shows tokens, money and time. It has an article of its own.

**What it keeps missing** counts the findings that your AI accepted, by kind, by role and by model. An accepted finding is something your AI did not see itself. Under it are the findings that were rejected and then raised again. Use this to improve the instructions of your project.

![missing] What the AI keeps missing, counted over a month

On four tabs you choose a period, such as **Today**, **Week** or **Month**.

**To export rounds,** press **Export** at the end of a row. For more rows, tick them and press **Export selected…**. The box in the head of the table ticks every row that the filters match. You get a CSV file with one line for each finding, for a program such as Excel.

**The databases.** Above the table there is a card for each database of rounds: this window, the other side of this PC (Windows or WSL), and the servers that are open in your terminals. Press a card to see its rounds. A server is asked only when you press **Ask now**. Only the database of this window can be changed. The others are marked **read only**.

![databases] Three databases. The one with the tick is shown

**Team server** is for an administrator of a Team server. It shows who in the team used how much: a card for each person, a card for each vendor, and the runs of the last 30 days. Choose **Today**, **Week**, **Month** or **Year**, search for a person, and press **Refresh** to ask again. Other people do not see this tab.

![team] The tab Team server, as an administrator sees it

## whatCanGoWrong

- **The table is empty.** It opens on today. Press **All dates**.
- **Your AI says it reviews, but no round runs here.** It may write to another database. Look at the cards above the table and press the other one.
- **“Claude Code does not use this folder.”** This window reads an old folder. Press **Where the data is…** and choose the folder of Claude Code there.
- **A round says interrupted.** The server was stopped while the round ran. Ask your AI to run the review again.
- **A round says “skipped — did not block”.** No review was run, and the work went on. Open the row to read why.
- **A card cannot be pressed.** The other side does not run, or its server is too old. The card says which, and its tooltip says what to do.
- **The export wrote nothing.** The findings of a round could not be read. The message names the rounds. Open them and try again.
