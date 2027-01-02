# The panel and the Settings tab

## whatItIs

The sidebar is what is happening now: **Active questions** — what consask is answering — then **Notifications**, **Design gates** and **Architecture gates** — the files of the two gates — **Phrases** and **Bugz**. Everything you configure once is in the **Settings** tab, which the gear beside the help button in the panel title bar opens. It has seven tabs, in this order. **Models** is every model this side can use, added once, each a card with what it is used for ticked on it. **Reviews** holds the review gate in four sub-tabs: **Stages** (each role's rounds and threshold and what a reviewer gets), **Roles & prompts** (the roles, their prompts and each role's one switch), **The gate** (what happens when the rounds run out) and **Limits**. **Cons & consask** holds **Cons** and **Consask**. **Chat** is which model a chat opens on, how a passage is sent and the prompt presets. **Setup** holds **Vendor keys**, **Team servers**, **MCP server** and **This side**. **Prompts & Commands** lists every text coai sends to a model or gives to the main AI, with its size, and lets you save your own text for a prompt the server allows. **Plans** shows every plan of the open folders as a tree with a status and a progress. Each opens when you first press its tab, and the commands **CoAI: Prompts and Commands** and **CoAI: show the plans** open Settings on these tabs.

## why

Fourteen folded sections in one narrow column meant scrolling past ten things you set up once to reach the four you come back for. The tabs hold the same controls the sections did, with the same effect — only where they are drawn changed — so a choice made in a tab is stored exactly as the same choice made in the sidebar was. **Models comes first** because a model is defined once and every feature picks from it: a reviewer, a consultant, a consask row, the chat and Bugz each name a model on Models rather than holding a copy of its settings, so editing a card changes that model everywhere it is used.

## setup

Nothing to set up. **ConnectOtherAIs: Settings** in the command palette opens the same tab. There is one per window: pressing the gear again brings it back rather than opening a second, and it opens on the place you last had in this window.

**This is the only Settings page.** The page it replaced is gone, and with it that page's own tabs for reviewers, roles, and chat presets, and the switch between the two pages. Two commands of that page — **Edit review roles** and **Edit chat presets** — stay in the command palette for one more release and open this tab at **Reviews › Roles & prompts** and **Chat**. A link to an old place opens the place that holds it now.

## usage

Click a tab, or use the keyboard: Left and Right move along the strip and wrap at its ends, Home and End go to the first and the last, and Tab leaves the strip. A tab with sub-tabs has a strip of its own that works the same way, and it opens on the sub-tab you last had there. Every change is saved as you make it, as it was in the sidebar, and a new answer — a CLI version, a model list, a price — is shown as soon as it arrives. Ctrl+F searches the place you are on. The two ± pairs beside the title change the text size and its tone here as on every other page.

**On a feature's place — Cons & consask, Chat — a line at the top names the models ticked for it**, and **Change on Models** opens Models narrowed to the models ticked for that feature. **Edit roles…**, in Reviews › Stages, jumps to Reviews › Roles & prompts.

**A small ? beside a setting says what it means** when you hover it: what the setting does and why it exists, in a sentence you can act on. These pages say the same things at length; the ? is for the moment you are looking at the control. A tab whose place holds a path of this side that is not found now carries a red ● with the count after its label — hover it for the words — and the row itself is marked inside.

## whatCanGoWrong

The gear shows while the panel is hovered or focused, like every title-bar button in VS Code; the command palette entry is always there. After a window reload the Settings tab does not come back by itself — press the gear again, and it opens on **Models**, because which place you had is remembered only for as long as the window lives. A consultation that is running is in **Show review rounds** under *Consultations*, not in **Cons & consask › Cons**: the log is where you see it, and Consultants is where you decide who is asked.
