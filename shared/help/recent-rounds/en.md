# Show review rounds: every round and consultation, running or finished

## whatItIs

**Show review rounds** — the Rounds log — holds every round and every consultation, the running ones and the finished ones. A round in flight is a row like any other, and so is a consultation that is still being had. The sidebar does not list them; the Claude mod band still shows the consultations that are running.

## why

A review takes minutes, and a consultation can take several turns. One log for the running and the finished means one place to look, with a table, filters, sorting and search that a sidebar has no room for.

## setup

Nothing to set up. The server writes a round to disk the moment it starts and updates it as each reviewer moves, so the picture survives a reload, a restarted extension and a killed server.

## usage

Open it with the list icon in the ConnectOtherAIs sidebar's title bar, or from the command palette. A running round is a row on **Rounds** — click it to see its reviewers — and the page advances by itself while it runs. Every consultation, running or finished, is a row on **Consultations**. One whose process died between asking and hearing reads *interrupted* — the turn was not counted, and the AI picks it up with its consultation id.

That log holds your CONVERSATIONS as well as your rounds, each in a tab of its own — **Rounds** and **Conversations** — because “what did today cost me” is rarely a question about only one of them. A conversation has no repository, branch, stage or verdict, so its tab hides those columns and their filters rather than showing them empty: a chat is not held against a branch. *The log: Show review rounds* goes through the page tab by tab.

The log's **Took** column reports two stretches of time, not one: `2m 10s · 5m 0s` is how long the reviewers ran, then how long the DECIDING took — from the round finishing to its last decision. A round nobody has decided shows one number, and so does a conversation. One `resolve` call stamps everything it touches with one instant, so for an ordinary round the second figure is the deciding; a round you came back to after lunch counts the lunch.

**Every row ends with Export, and the whole log can leave as a file.** One round's **Export** writes a CSV where you choose: when it ran, on which branch and repository, its verdict, how many findings it gated on, both times, the tokens, the three cost figures, and a line per reviewer — then a line per FINDING, each carrying the round's own columns again and what you decided about it, in the same words the page uses (*took*, *declined*, *open*), with a declined finding's reason beside it.

For more than one round, tick them. The box in the header selects every round the filters currently match — across pages, not only the page on screen — and the toolbar button says how many you have picked and how many of them are out of sight (*Export 41 selected (3 hidden)…*). Filtering never unmakes a selection; **Clear selection** drops it in one gesture. A bulk export reports how many rounds it has read and can be cancelled, nothing is written if you stop it, and above five hundred rounds it asks first.

**A round can be skipped.** The feature review records a round nobody could serve — no vendor ticked for features, the gate switched off, a plan under three epics — as **skipped — did not block**: a neutral badge, no duration, and, opened, the server's reason (with ×N when the same skip repeated). It did not hold the release up; it is there so the absence of a review is on the record rather than invisible.

## whatCanGoWrong

A round abandoned by a crashed server is swept to *interrupted* on the next start; it stays in the log. If the log shows nothing running while your assistant says it is reviewing, the server it talks to is writing somewhere else — a `COAI_DATA_DIR` in its config that this window does not share.

In an exported file, an absent measurement stays absent: a round whose tokens nobody recorded leaves an empty cell rather than a zero, because zero is a number somebody measured. A round whose findings could not be READ is never written as a round that found nothing — the `findings_read` column says *loaded*, *not recorded* or *failed* for each one, the finding columns are blank for the last two, and the message after the export names every round it could not read. If nothing could be read at all, no file is written and the save dialog does not open.

Nothing in the file can run when you open it: a branch or a title beginning `=`, `+`, `-` or `@` is written as text, including when it hides behind a space. The instant is written twice — as stored, in UTC, and as your own machine's clock with its offset stated — because a file cannot know which zone it will be read in a year from now. Cancelling the save dialog does nothing and says nothing; a write that fails says what failed and never claims success. Against a `coai-mcp` older than this release a bulk export still works, one round at a time, four at once.

**The databases above the table say whose rounds you see.** The page asks the coai-mcp of this side, of every running WSL distro, and of a server when you press **Ask now**, and opens on the one with the newest round; once you have touched the table, a newer one is only offered. Another database than this window’s is read only: closing a consultation or forgetting a spending is off there. “Claude Code does not use this folder” means that the window reads an old folder: **Where the data is…** opens the table in Setup where you can change that. A round that is running on another side appears when it has ended.
