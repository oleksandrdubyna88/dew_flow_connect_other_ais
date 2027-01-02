# Changelog

## Extension 3.7.1 — 2027-01-02

**The sidebar, the settings and the review rounds open at once (#1291).** They waited for about twenty reads, one after another, and
for every session file. With many sessions on a network drive that took up to a minute, and each changed setting took it again.

- The page is there at once. What is slow, such as the lists of models, versions and prices, comes in later, each in its own place.
  Until then the place says **Reading…**.
- A changed setting is shown as saved at once.
- **Show review rounds** first shows what the database has, when the server is 3.7.0 or newer, and reads the session files meanwhile.

**The old data folder of another machine is not offered for deletion (#1293).** VS Code shares its memory between local, WSL and SSH
windows, so a window could offer to delete a folder that another machine had moved. Each side now has its own notice.

- **Delete the old folder…** refuses when the folder is in use, belongs to another side, or when coai cannot tell.
- A notice from a move made with 3.7.0 or older disappears. Delete the old folder of such a move by hand, if you do not need it.

**The line under Round limit counts a model's own time limit (#1281).** It also warns when the limit that you typed is shorter.

**Better translations of the help (#1275).** The Russian, Ukrainian, German and Spanish articles were read a second time and corrected.
The pages of the gates use the same words as the help.

## Server 3.7.1 — 2027-01-02

**A local model without an address finds vLLM (#1281).** A review always went to the port of Ollama. Now coai looks there first and then
at port 8000, where it takes vLLM only if that has the model of the card. An address that you typed is used as before.

**A round no longer ends a patient model too early (#1281).** When coai works out the round limit itself, it counts the time limit on the
card of a model, and for an API model its review time in a feature review.

**Old records of passed checks are cleared (#1147).** A work run removes the ones of its repository that are no longer needed.

## Extension 3.7.0 — 2027-01-02

Install it together with Server 3.7.0. Each half works with an older other one, but the numbers on the map, the manual tests, the
statistics of the consultations and a working backup need both.

**The help describes every feature, with pictures (#1275).** 48 articles in English, Russian, Ukrainian, German and Spanish. The old
texts were checked against the product and written again in short sentences.

- Every article has a picture, and a few have a moving one. A press shows a picture large. The data in them is made up.
- The article **When something goes wrong: for your AI** lists the messages of coai: what each means, what to look at, what to do.

**Manual tests: what only you can check (#1264).** When a change needs the eyes of a person, your AI brings a short list instead of a
question in the terminal. It stands in the new section **Manual tests** of the sidebar.

- Each test says what it affects, where to look, the steps, what you must see and what a failure looks like. Answer it, write a note,
  paste screenshots with Ctrl+V. You can also skip a test.
- A failed test comes back in the next round, after the fix. The gate lists and the log name the repository too.

**The map of the gates (#1274).** The icon **Map of the gates** in the title of the sidebar opens one page with all checks: when each
runs, which of your models it asks, what follows its answer, and how often it ran in 30 days.

**Who was asked, and who answered (#1266).** The **Consultations** tab of the log counts `cons` and `consask` for each piece of work and
for each model: asked, answered, failed with the reason, not called. A press on a number shows those calls.

**The backup goes to the folder you chose (#1280).** **Choose…** in the **Backup** block kept the folder, and no backup was ever made.
The folder and the schedule now reach the server. If you chose a folder before, look at the block once: it says when the last backup ran.

**Corrected (#1281).** **Export config** takes along the prompt of the Codex coder, which it left out without a word. **Refresh now** on
AI accounts and usage says so when it comes too soon after a read. Several texts said something that was no longer true.

## Server 3.7.0 — 2027-01-02

Install it together with Extension 3.7.0. Copy the snippet for your repositories again: version 24 tells your AI about the new steps.

**A consultation is asked at fixed steps (#1266).** `cons` is owed before a plan, over the written plan, before a new architecture or
design drawing, and before each round of manual tests. The tools of those steps say which call is missing.

- When nobody can answer, the log says who and why, and the work goes on. Your time limit stays as it is.
- While there is work, coai asks each consultant every 5 minutes whether it answers. Whoever did not is not called, so nobody waits for
  a spent quota or a missing sign-in. This costs a very short question each time; **coai.consHelloMinutes** changes it, 0 switches it off.
- **coai.consMandatory** switches the fixed steps off.

**An AI can ask the help (#1275).** The new tool `help` answers a question about coai, or one of its messages, from the same articles.
What the help does not have it says, with the list of what there is.

**Manual tests in rounds (#1264).** Checks for a person come only from `acceptance` of `review_tests`: at most 5 before a release and 2
after it, unless one says why more are needed. A skipped test is noted in the issue.

**The backup reads the settings file (#1280).** A folder or a schedule chosen in the extension works without a restart.

## Extension 3.6.0 — 2027-01-02

Install it together with Server 3.6.0. Each half works with an older other one, but pictures in a note and the list of databases need both.

**The Review rounds page says whose rounds it shows (#1256).** The page could show an old database and say that there was nothing
for today, while the rounds of the day were in another one.

- A card for each database stands above the table: this side, the running WSL distros, old folders, and the servers of the open
  terminals. The page opens on the database with the newest round. A server is asked only when you press its card.
- **Setup → MCP server** has one table, **Where the data is**. When the window reads another folder than Claude Code writes to,
  **Use one folder…** copies the chats of the window into that one, checks every file, and changes the setting last. Nothing is
  overwritten and nothing is deleted.

**Screenshots in the note of a drawing (#1255).** Paste a picture with Ctrl+V into the note of a design or architecture gate and say
under it what you mean. Up to 5 pictures, 5 MB each, 12 MB together. A server that is reached only through CredsForDevs takes no
pictures yet.

**The workspace comes back when VS Code starts (#1260).** The first row of **Saved sessions** says what opens when VS Code starts.
Press it and choose one of the workspaces opened last. It opens once, in the first window of a start, so the sessions of that
workspace come back too. Nothing opens until you choose.

**A gate page is easier to read (#1263).** The texts are larger. **Narrow** puts them in one column, **Wide** puts the variants and
the comparison in a second one. The gear in the page keeps how the next gate opens: its texts, and the screens of a drawing as a list
or as buttons.

## Server 3.6.0 — 2027-01-02

Install it together with Extension 3.6.0.

**The agent gets the pictures of a note (#1255).** They are kept beside the drawing, and `variant_choice` names each file with its words.
The reviewers get the words only.

**The log names its folder (#1256).** The server answers for the folder that the settings of Claude Code name, and says which one it
was, so that a page never shows one database under the name of another.

## Extension 3.5.0 — 2027-01-01

Install it together with Server 3.5.0. With an older server new gate files have no section **The problem**.

**You see which agent asks at a gate (#1257).** With several agents at work nothing said whose drawing waits.

- In **Design gates** and **Architecture gates** the waiting files stand under the name of the terminal session whose agent asks,
  newest first. Files whose terminal is not known come last.
- An opened file shows its number; a press copies it. **Go to …** copies the number too and shows the terminal of that agent, or
  attaches its saved session. So you can talk a drawing over before you choose.
- Nothing is guessed: when two terminals or two saved sessions fit, the panel says so and opens neither.

**The Backup block is there when you choose its tab (#1259).** **Setup → MCP server** had no **Backup** block when you came from
another settings tab. It appeared only after the page was hidden and shown again, or after another setting changed.

## Server 3.5.0 — 2027-01-01

Install it together with Extension 3.5.0.

**A gate page says the problem first (#1257).** The texts of a drawing begin with **The problem**: what is wrong today and for whom.
The agent that draws must write it; a variants file without the field `problem` is refused, with a sentence that names it. Files that
are shown already stay as they are.

**A gate file knows who asks (#1257).** The server stores the tmux session and the conversation of the agent with each new file. For
an older file it takes the conversation from the newest round of its session.

## Extension 3.4.0 — 2026-12-31

Install it together with Server 3.4.0. With an older server the pages of new gate files keep their old look and English.

**The design gate and the architecture gate look and work the same, with little above the drawing (#1249).**

- One row on top of the panel: the title, one button per variant, **Neither**, **Add a note**, **Send**, and icons for a saved
  copy and full screen. One row in the page: **Today**, **1**, **2**, **3**, **Compare**, **All**, the screens, the mouse, the
  marks, the zoom and **Texts**.
- **Texts** opens all explanations at the right of the drawing.
- Four drawings that are too small in one row stand two and two.
- A decided file opens on the chosen variant at both gates.

**The language of the gate texts is a setting (#1249).** **Language of the gate texts** (`coai.gateLanguage`): English, Russian,
Ukrainian, German or Spanish. It counts for the buttons, the headings and the explanations that the agent writes. A file that is
already drawn keeps its own language; the buttons around it follow the setting when you open it again. The sentences of a refused
choice are still in English.

## Server 3.4.0 — 2026-12-31

Install it together with Extension 3.4.0.

**One page for both gates, in the language you read (#1249).** The server builds the design gate and the architecture gate from
one layout. It reads **Language of the gate texts** (`COAI_GATE_LANGUAGE`: en, ru, uk, de, es; anything else is English and is
said in its notes). It tells the agent that draws and the models that review the drawing which language the person reads.

- Gate files that exist already stay as they are.
- `effort` and `risk` in a variants file stay the English words of the format; the page translates them.

## Extension 3.3.1 — 2026-12-31

It works with Server 3.3.0; no new server is needed.

**AI accounts and usage shows the hosts of your saved sessions (#1246).** The page knew only terminals named
`Creds: <host> / <session>`, so with saved sessions it said that no terminal was open.

- A `Creds SSH: …` tab counts when its entry has exactly the name of a `Host` in your ssh configuration (no pattern, not `wsl`).
  In a Windows window a `coai local: WSL: …` tab counts too.
- Your earlier permission did not name the saved sessions, so the button asks one more question. After **Not now** you can ask
  again with the row **Allow the saved sessions too…** in **CoAI: hosts read over ssh**.
- **Withdraw the permission** ends both.

**Attach and Resume of an SSH session start CredsForDevs first (#1244).** In a window where it had not been opened yet they
ended with "No CredsForDevs window answered". New, Resume all, End and Remove do the same.

## Extension 3.3.0 — 2026-12-31

Install it together with Server 3.3.0.

**After a restart of the PC, Resume continues the right conversation (#1234).** For a saved session in WSL or on this machine,
**Resume** could open a new, empty Claude conversation, although the real one was still on the disk. coai now looks every
minute, while the terminal of the session is open, which conversation Claude has there and in which folder, also after `/clear`
or `/resume`. **Resume** opens the last one that it saw.

- When Claude cannot find the conversation, the terminal says so and stays open with a shell. No empty conversation is started
  in its place.
- When the conversation of a session changed, the tooltip of its row lists the last ones, each with the command that opens it.
- A switch in the last minute before the PC goes off can be missed.
- Sessions on SSH hosts are started by CredsForDevs and work as before.
- Records that an older version saved with a wrong conversation are corrected while the session runs. For one that does not run
  any more, find the conversation with `claude --resume` and Ctrl+A.

**Your SSH sessions come back when the window starts (#1229).** You no longer have to open coai first. A tab that comes back
takes the keyboard focus; CredsForDevs has no way yet to leave it where it is.

**The sidebar shows only the gate files that wait for you (#1231).** Every decided file is on the new **Gates** tab of **Show
review rounds**, with what was chosen, by whom, the note and what else was offered. In an opened file the choice is a bar at the
top in the colours of your theme. After the choice it says what was chosen and cannot be pressed any more. The mouse mode "Use"
is now called **Interact**.

**⟳ in the gate sections also reads your servers (#1226).** It reads the servers that have a CredsForDevs terminal open in this
window. Their files start with the server's name, and your choice is recorded there. A server that your own SSH configuration
leads to is read without a question; for any other, CredsForDevs shows its usual window. They need Server 3.2.0 or newer.

**A WSL session shows its user name by itself (#1232).** Before, you had to attach or resume it once.

**Good and Bad have their colours again (#1237).** The cards beside an architecture gate file show Good in green and Bad in red.

## Server 3.3.0 — 2026-12-31

**Gate files and their decisions are kept in the database (#1230).** Each design and architecture gate file is now in `coai.db`:
the variants that were offered, what was recommended and chosen, by whom, when, and the note. Files from before are taken over
when the server starts next. The backup already covers it.

- `--gates-json --history` lists up to 200 decided files, for the new **Gates** tab of Extension 3.3.0.
- A write to the database that fails never blocks a choice; the next start writes what is missing.

## Extension 3.2.0 — 2026-12-30

Install it together with Server 3.2.0.

**A Windows window shows the gates of your WSL sessions (#1223).** **Design gates** and **Architecture gates** listed only the
files of the window's own side, so a WSL session waited for a choice that the window did not show. The files of every running
WSL distro are now in the same lists. Their line starts with the side, for example `WSL: Ubuntu`, and your choice is recorded
where the session runs.

- The new ⟳ in both headers reads all sides at once. Otherwise WSL is read every 30 seconds while the sidebar is visible.
- A stopped distro is not started for this.
- A side that could not be read is named with the reason. "Update coai-mcp in WSL: …" means that the coai-mcp there is older
  than Server 3.2.0.
- Sessions on servers are not listed yet.

**Your SSH sessions come back after a reload or a restart (#1224).** The tabs of saved sessions on SSH hosts were gone after a
window was reloaded or VS Code was restarted. coai now attaches them again by itself, one after another, as soon as it is
shown in that window (its sidebar, for example). CredsForDevs asks as usual: with a 12-hour answer once for each host.

- A tab that you closed, or a session that you detached or ended, stays away. After a "no" the sessions of that host do too.
- One notice at the end names what did not come back, and why.
- Tabs that are open while you update to this version are not remembered yet; attach them once by hand.
- Attach now opens the tab in the window that asked. Before, a newer window could get it.

**A local saved session stands under its real user (#1213).** In **Saved sessions**, a session on a WSL distro made from a
Windows window was listed under "user not known". It now shows the distro's user: new and adopted sessions at once, older
ones after their next Attach or Resume.

**The help says what a reviewer gets now (#1212).** The setting "What a reviewer gets" and the help describe the clean copy
of Server 3.2.0.

## Server 3.2.0 — 2026-12-30

**Gate files can be read and chosen from another side (#1223).** `--claude-folder` makes `--gates-json`, `--gate-page` and
`--gate-choose` use the data folder of Claude Code's own `coai` entry. The Windows sidebar uses it for WSL.

**Settings and scripts of a reviewed branch do not run (#1207, #1212, #1214).** Update if you review branches of other people.
In the full-project mode ("Full — with the code") every reviewer CLI now reads a clean copy of the committed files, without
git history, `.env` files and the files that configure an AI tool (`AGENTS.md`, `CLAUDE.md`, `.claude`, `.codex` and the
like). At the design and architecture gates the copy now leaves out all of Antigravity's settings folders too. git hooks, the
file monitor and filters other than git-LFS are off while coai makes, checks or removes a review tree. On Windows the
programs that coai starts are no longer looked up in the reviewed project's folder. "Fast", the default, works as before.

- The project's rules still reach the reviewer, in its prompt.
- When the copy cannot be made, the round runs without the code and says why.
- A `post-checkout` hook that prepares a new worktree does not run in a review checkout; run it there by hand.
- Files behind another filter than git-LFS (git-crypt, for example) arrive as they were committed.
- On Windows a project script that a coder or a check runs through cmd.exe must call a script beside it as `.\name`. This was
  already so when Claude Code started coai-mcp.

**Antigravity finds the project's files by itself (#1212).** It gets a list of the files in the copy and opens those it
needs. Before, it could only open a file that its prompt named.

**Questions reach your consultants first again (#1208).** The question hook and the coai band read the default data folder,
not the one you chose, so a question went straight to you. They now read your folder. Hooks that are already installed are
updated the next time VS Code starts. When a question cannot be asked, the notice names its one cause and the folder.

## Extension 3.1.0 — 2026-12-30

Install it together with Server 3.1.0.

**Design gates and Architecture gates in the sidebar (#1184, #1195).** They replace **Active gates** and **Active
consultations**; every round and consultation is still in **Show review rounds**. Each section lists the files where an agent
drew variants of a change, the ones that wait for you first. **Open** shows the page: Today beside the variants, with zoom,
change marks, full screen and **Save a copy**. Choose a variant, or "Neither — draw new ones" with a note, and press
**Send**; nothing is preselected. In **Reviews › Stages** each gate has **Wait for me** (default) or **Let the models
pick**. With an older server both sections say to update coai-mcp.

**The reviewers at both gates see your project's code (#1203).** Every reviewer that runs as a CLI, and every such model that
picks a variant, gets a read-only copy of the committed files, checks the drawings against the real product and reads only
what that check needs. This applies even when "What a reviewer gets" is set to Fast: that setting covers code and tests
rounds only. A gate round takes longer and uses more input tokens, most of them cached. To keep the code from a vendor at
the gates, switch that vendor or the gate's role off.

**The snippet for `AGENTS.md` is now version 22.** It names the two lines every plan carries and the three gate tools. The
extension offers **Update the snippet** for an older block.

**Paste image into Claude session: a picture button in the terminal's title bar (#1187).** Claude Code on a server, or in
tmux inside WSL, cannot see the clipboard of your computer. The new button (after **AI accounts and usage**, in a window
on Windows; also in the command palette, and Ctrl+Shift+Alt+V in a terminal) takes the image from the clipboard, stores it
as a private file on the machine where the saved session of the active terminal runs, and pastes its path into Claude
Code, which shows it as `[Image #1]`. Enter is not pressed. The image goes only to the session that the terminal surely
shows: when the title or the program of the terminal does not fit the saved session, nothing is sent. It works for sessions
in a WSL distro of this computer and for sessions on a server. **For a server you need CredsForDevs 1.31.0 and creds-mcp
0.16.0 or newer**; CredsForDevs asks for your consent first. With an older one the button says so and sends nothing.

**Better prompts for the design and architecture gates (#1175).** The two prompts that review the drawn variants are no
longer first drafts. The reviewer now checks the file for one kind of problem at a time, tries to disprove every find,
and reports only what is left. In a test on 16 files both prompts found every planted problem that the first drafts
found, with about a third fewer findings that help nobody. A prompt that you edited yourself stays as you saved it.

**The Antigravity default is Gemini Neon (low) (#1200).** See Server 3.1.0. A model you chose yourself is not changed.

## Server 3.1.0 — 2026-12-30

**The design gate and the architecture gate (#1176, #1179, #1195).** A plan now says whether it changes the UI or the
architecture, in two lines: `UI change: yes|no — <reason>` and `Architecture change: yes|no — <reason>`.
**`review_plan` refuses a plan without them**, before any round is spent, and shows the two lines to add. When the answer is
yes, code review waits: the agent draws two or three variants beside today's state, other vendors' models review them once
(`review_variants`), `show_variants` builds the page, and `variant_choice` waits for the decision. By default you choose.
With `COAI_DESIGN_GATE_PICKER` or `COAI_ARCHITECTURE_GATE_PICKER` set to `models`, the models choose, and only when all of
them agree; otherwise the file waits for you. The code reviewers then read the chosen variant and your note.

**The reviewers of both gates see the project's code (#1203).** They, and the models that choose, get a read-only copy of
the committed files, and read only what a check of the drawings needs. The setting "What a reviewer gets" covers code and
tests rounds only. **To keep the code from a vendor at the gates, switch that vendor or the gate's role off.**

**The review prompts of both gates are measured ones (#1198).** Against the first drafts they find the same planted defects
with about a third fewer worthless findings. They were measured with Claude Sonnet and GPT, not yet with Gemini.

**The Antigravity default is Gemini Neon (low), and a refused model says so (#1200).** agy 1.6.5 dropped
`gemini-3.8-flash-low`, so an Antigravity reviewer with no model of its own failed at once. The default is now
`gemini-4-neon-low`. When agy does not know a model, the answer names that model and tells you to choose another one in the
settings; `agy models` lists the ones your agy knows.

## Extension 3.0.0 — 2026-12-29

3.0.0 is a major version because a work plan changed shape (see Server 3.0.0): a story is now the last level. Install
it together with Server 3.0.0.

**Saved sessions on this machine, not only on creds hosts (#1173).** **New saved session…** now lists local targets
first: every WSL distro from a Windows window, the window's own distro from a WSL window, and "This machine" on other
Linux and macOS. Then the creds hosts, as before. On a local target you can start a new tmux session or adopt one that is
already running. An adopted session asks only for an optional Claude session id and starts nothing. Local rows have
everything a creds row has: Attach, Resume by the kept id, End the tmux session, Remove and Resume all. They need no creds.

**A new session can be resumed at once (#1172, #1159).** Claude Code saves a conversation only after its first message,
so a session nobody typed in could not be resumed. When creds-mcp declares it (0.15.0 or newer), a new saved session now
starts Claude with the first message "Hello". Only a new session gets it; Resume and Attach never do. With an older
creds-mcp the note now names the creds-mcp version that runs and says what to do: type one message in Claude before
leaving it, and update the creds-mcp **program** (not only the CredsForDevs extension) to 0.14.0 or newer.

**Settings › Setup › Role models (#1164).** A new place shows coai's own role table: which models coai tries for each role,
in order, and the coder's complexity bands. Below it, three closed sections say what roles Claude Code, Codex and
Antigravity have built in.

**Shared conventions without a submodule (#1162).** The snippet in `AGENTS.md` is now version 21: one short block that
points at the `conventions` tool, and `CLAUDE.md` imports it with `@AGENTS.md`. The extension finds every file with an
older block and offers **Update the snippet** as one in-place edit. A new setting, **Conventions git URL**, says where the
server reads the conventions from.

**The Plans page shows stories as the leaves (#1169).** An old plan with task folders still opens.

**Setup › MCP server is the same size as every other Settings place (#1158).** It was drawn 1.5 times larger.

## Server 3.0.0 — 2026-12-29

**A story is the last level of a work plan (#1169).** This is the breaking change. The task level is gone: a story is
the unit of work. `story.yaml` now carries `kind`, `complexity`, `parallel`, `files` and `dod` (all required), and may
carry `security` and `status`. The BA writes only stories, and the coder and `start_work` take a `story.yaml`; an old
`task.yaml` is refused with the name of its story. The work-method limits stay (MVP in 1–2 epics, at most 5 epics per
epoch, at most 8 stories per epic, at least one consult per epoch); `maxTasksPerStory` is retired, and a setting that still
names it gets a problem that says so. Old plans keep reading: a story with old `tasks/tN/task.yaml` folders is folded from
them and `validate_work` adds a note. An approval given before this change needs a new plan round.

**coai no longer tells the main AI which models to use (#1164).** The SessionStart hook text ("Hand work to these models…")
and the line in Codex's `~/.codex/AGENTS.md` are removed. The next time the extension sets up the clients with this server
(once per window start), both are taken out of your files; your own text and other tools' hooks stay. The `roles` tool stays as a read-only view of coai's own settings,
and coai's own role jobs still fail over across vendors. Defaults changed: the Codex coder is `sol` (was `terra`), the
Codex scout is `luna` (was `terra`), and Gemini Argon is off the coder list (it is Enterprise-only).

**Shared conventions without pins (#1162).** coai no longer reads a pinned `.agents/conventions` submodule. The server
keeps its own copy of the latest public `dew_flow_conventions`, refreshed at start and before a round when the last try
is more than an hour old; a failed refresh keeps the old copy. `COAI_CONVENTIONS_SOURCE` takes another git URL, a folder
or `off`. The new `conventions` tool (and `coai-mcp --conventions-path`) gives the copy's path. A review round freezes
the copy once, points reviewers that read files at it, gives the text to api, local and Team rows, and records which
revision it used.

**Groundwork for the design and architecture gates (#1176).** The page builder for these gates is in the server, but
nothing calls it yet. Nothing changes for you in this release.

## Server 2.4.1 — 2026-12-29

2.4.0 was tagged but never released (its changelog entry was missing, and a tag is never moved). 2.4.1 ships the same
changes.

**More consultant calls by default (#1151).** A session may now make 100 `cons` calls a day, not 10. Your own setting
still wins.

**Tests gate (#1137).** `review_tests` is a new stage after the code stage: other models check that the tests of a change
are the critical ones and are enough, and the server checks the count rule itself (Additional tests never outnumber
Critical ones, and at most half of them once there are six or more Critical tests).

**Better conventions and architecture reviewers (#1152).** Both reviewer prompts were rewritten and measured on 8 past
changes before they replaced the old ones.

**The server says which settings file it read (#1156).** `providers` now names the settings file, who wrote it and when.
A `cons` or `consask` call refused by its daily limit names that file too, and says that a window writing another data
folder is a likely cause. This makes a setting that "does not apply" easy to trace.

## Extension 2.6.0 — 2026-12-25

**Prompts & Commands and Plans are tabs of Settings (#1117).** The two separate pages are gone. `coai.openPromptsPage`,
`coai.showPlans` and `coai.openPage` still work and open Settings on the right tab, so keybindings and the palette keep
working. A tab loads only when it is opened, so opening Settings costs no more than before; a tab that fails to load says
so and offers Retry. The Plans tab polls only while it is visible.

**A Backup block in Settings → MCP (#1118).** **Back up now**, **Change folder** and **Restore a backup…**, with a live
status; a restore started from the palette shows its progress and a final notice that can be read again after a reload. Both
backup settings belong to one side (local or remote) and are never synced. It needs Server 2.3.0.

**Typing in Settings keeps the text (#1128).** In Prompt presets and the other text fields, pieces of a text could vanish
while a person typed and come back later; typing on over them lost text. A repaint now waits while the last key is younger
than 2 s, saves what the page has first, and brings back focus, caret, selection and scroll.

**The launcher ends the whole process tree on Linux and macOS too (#1105).** A child that starts children (a shell, `ssh`,
a forking CLI) no longer leaves them running after a timeout, a cancel or a closed tab.

**Changed: a fresh install starts with a real chat prompt, not the bare word "Explain".** With nothing saved, **Settings →
Chat → Prompt presets** now shows one preset, named *Explain*, marked main, and a captured passage is sent with it. The
text is an instruction in a few lines: the model is a veteran software engineer who is building the best software with
you; it gives a short, clear explanation; it says briefly what it thinks and which option is best when the text asks
questions; and when the text has no options to choose from but deserves an answer, it ends with a ready reply in a block
tagged `reply`, which the chat page offers as **Copy the reply prompt**. This is the one place the product itself asks a
model for that block; before, only a prompt you wrote asked for it.
- **Yours stays yours.** Anyone who saved prompt presets, or wrote their own `coai.chatPrompt`, keeps exactly that. Nothing
  is written to your settings by this change: the default is built in memory on each read, so someone who never saved
  anything gets the new text after updating and nothing else moves.
- **The hint under the prompt picker** shows the first line of the prompt in force, cut at 120 characters, with "…" when
  the line was cut or more text follows; a short one-line prompt is shown as it is. The whole text is in *Prompt presets*.
- **Add a prompt** still starts a new row with the short word *Explain*, because the row is a draft you are about to rewrite
  and the default is already on the list.
- **The default `coai.chatPrompt`** in the settings editor shows the same text; a test holds it equal to the one in the code.
- **Conversations from before** keep what they were sent with. A chat stored with the old word is drawn in full and keeps
  the colours it was sent with; a question saved by a build too old to store them is drawn without the task colour.
Help in all five languages and the README say what the default is.

## Server 2.3.0 — 2026-12-25

**agy finds a sign-in made in an SSH terminal (#1130).** On a Linux machine reached over SSH, agy 1.6 keeps the sign-in
in a file and reads it only when it sees an SSH session. A question row (`consask`) starts agy from a minimal environment
that had no SSH names, so after a new sign-in every such launch waited 60 s and failed with "authentication timed out".
agy now gets `SSH_CONNECTION` and `SSH_CLIENT` from coai's own environment when coai has them; the SSH agent socket is
never added. A coai started outside an SSH session passes nothing, and agy behaves as before.

**Back up and restore the coai data folder (#1118, #1125).** `coai-mcp --backup` copies the database with SQLite's online
backup and the other files by hash into restore points; keys and server secrets are never copied. A check every 30 minutes
runs a backup that is due, detached, so closing a session does not stop it, and a missing or slow backup folder never delays
start. `coai-mcp --backup-restore` restores into a new or empty folder, never the one in use; the by-hand scripts
`restore-by-hand.sh` and `.ps1` need no coai binary. On Windows a backup no longer ends early with "A newer backup run took
over" when the state file could not be read for an instant.

Update the server and the extension together: the Backup block in Settings needs this server.

## Extension 2.5.0 — 2026-12-12

**The Cons tab can name up to three consultants for each kind of caller (#1109).** Under a caller's first consultant there
is a picker for every further one, with *Add* and *Remove*, and *Ask first* chooses which of them is the first. One `cons`
call from that caller then asks all of them at once (Server 2.2.0 below). A caller with one consultant looks and works as
before. The setting keeps its shape: the first consultant stays where it was, and the further ones are saved in an `also`
list beside it. If a window older than this one saved the setting and dropped that list, the page notices and offers to put
it back.

**Health and Check for each consultant.** Every consultant has its own health block and its own Check button. When you
change which consultant is first, the health files move with it, so a consultant keeps its history. The help is in all five
languages.

Update the server and the extension together: with an older server the extension sends only the first consultant, and the
Cons tab says that the installed server asks only the first model.

## Server 2.2.0 — 2026-12-12

**`cons` asks several consultants at once (#1109).** A caller's first consultant plus up to two more (`also`) are asked as
one group, at the same time, on the same working tree, each with its own deadline. One that is slow, fails or is refused does
not stop the others, and they never see each other's advice. With one consultant nothing changes: the reply is the same, byte
for byte.
- **The reply.** With several consultants it adds a `status` (`complete`, `partial` or `failed`) and a `consultants` list that
  says, for each one, how it ended and why. Each answer is in its own fence, in the order you set, and the cost is the sum of
  those that are known.
- **The count.** One call counts once against `coai.consultCallsPerSession`, however many answer, so the most one session can
  launch is that cap times the number of consultants. The call is given back only when nobody answered.
- **Records and follow-up.** Every consultant has its own record, and the group has an index file. A follow-up on the
  consultation's id goes to every consultant that can still answer, and says which ones it skipped and why; a follow-up on a
  consultant's own id continues with that one.
- **Closing.** `cons_close` on the consultation's id records the outcome on every consultant that has none yet; on a
  consultant's own id it closes that one alone, so "codex solved it, antigravity did not" can be written down.
- **Safe to read.** A consultant's advice is withheld when the working tree changed before it finished.
- **Health.** Every consultant has its own health file and its own check. A consultant that was removed from the list is
  refused by name, and a name is looked up only in its own caller's list.

`coai-mcp --features` lists `consultantsMany`, which tells the extension that this server can take the list. Update the
server and the extension together.

## Extension 2.4.0 — 2026-12-11

**Two new pages in the editor: Prompts & Commands, and Plans.** Both open in their own tab and load only the first time
you open them, so the start of the sidebar is as fast as it was. Both read coai-mcp through new modes of Server 2.1.0
below.
- **Prompts & Commands** lists every prompt coai ships with: the shipped text, the text in force now, whether you have
  overridden it, whether it can be edited (and the reason when it cannot), its size in bytes and an estimate of its tokens.
  Chips narrow the list. For a prompt that can be edited, *Save* writes your override to `<data folder>/prompts/<id>.md`
  and the page reads it back from the server; *Restore* removes it. A save over the server's size limit is refused before
  anything is written, and the override you had stays. A second tab lists the commands coai gives the main AI, and the
  chat presets, as read-only rows.
- **Plans** shows a v2 work plan as a tree of epochs, epics, stories and tasks. Each task shows its status, whether a
  review gate covers it, and the report of its work. The page asks again every 30 s. When an answer is late (over 20 s),
  or the server cannot read the plan, the page keeps the last tree and marks it stale with a banner. A server that does
  not know the plan tree yet is named as too old.

**Notifications: a "Secret findings" tab.** A notice that coai found something that looks like a secret in instructions
now shows each finding with a line of context in which the server has already hidden the value. A notice that the coder
met a tool it does not know shows its whole row.

**Claude Code: your phrases reach the coai band.** After the sidebar is ready, and after every change, the extension
writes your phrases to `<data folder>/phrases.json`, so that the band in Claude Code (Server 2.1.0 below) shows them.
Nothing is written while the sidebar starts.

Your choices and the permission you gave stay as they are. Update the server and the extension together: with an older
server the two pages have nothing to read.

## Server 2.1.0 — 2026-12-11

**A Claude Code hook lets the consultants answer the first question of a session (#1095).** When Claude asks you a
question, the first one in a 30-minute window goes to your consultant rows (`consask`). If more than half of the rows
that started choose the same options for every question, the hook answers for you, the widget is not shown, and you get
an "answered" notice. In every other case the hook prints nothing and you see the usual widget: a later question in the
window, no majority, a row that fails or abstains, an input it does not know, a permission mode it was not measured in,
a deadline, any error. The installer adds the hook only to a Claude Code whose behaviour was measured; removing it always
works. `COAI_ASK_HOOK=0` turns it off without a new install.

**A band inside Claude Code: the `coai-band` mod (#1094).** It shows your phrase buttons, one red row for each open
failure and one row for each running `cons` or `consask` consultation; failures come first, so a long list never hides
one. Pressing a phrase puts its text in the prompt box and sends nothing. The data comes from `coai-mcp --band-json`,
once a tick, with a 3 s limit; a call that hangs is killed together with everything it started. The installer registers
the mod by changing only its own entry in Claude Code's settings and leaving every other byte; a failed install puts
things back.

**Two reader modes for the editor's pages (#1097, #1102).** `--prompts-json` and `--commands-json` answer the Prompts &
Commands page (Extension 2.4.0 above); a saved override reaches every real use of the prompt, not only the page.
`--plan-tree` answers the Plans page with each task's status from its file and from coai's work records: a gate covers a
task only when it was resolved after the task's last coder job, and open work keeps the task "not gated". The notice about
a secret in instructions now carries its findings, with the context line redacted by the server.

**The v2 work engine of epoch 3 (#1037, #1054, #1071, #1080, #1081); none of it was written up before.**
- **Work plans and role jobs.** A work plan has a schema, and `validate_work` (or `coai-mcp --validate-work`) checks it.
  `start_role`, `role_status` and `role_cancel` run a role as a job of its own, detached and with a memory limit; a
  stalled job is told apart from a lost one. A router picks the model for each role and fails over to the next one. The
  BA role cannot write: it answers in strict JSON and coai writes the plan file.
- **The coder.** `start_role` with `role: "coder"` brings one task to green in a worktree of its own, inside a boundary
  with its own sign-in. A red check sends its failure to the same session, up to `COAI_FIX_ROUNDS` times, and every turn
  ends in a coai commit. Claude, Codex and Antigravity can each be the coder, and a coder's sign-in is a copy made for the
  job. A unit that cannot be stopped ends the job and does not fail over.
- **Toolchains.** Without a `.coai/toolchain.yaml`, a .NET or Node repository is detected (`COAI_TOOLCHAIN_DETECT` turns
  this off); `coai-mcp --validate-toolchain` checks a manifest. Steps run in boundary units with a stated network, and
  the fix loop stops on no progress and has one wall clock for the whole job.
- **Parallel work.** `start_work`, `work_status` and `work_cancel` run a plan's tasks in parallel slots, merge the
  candidates, gate them and resolve conflicts.

**Fixed: a reviewer or consultant set to `haiku` ran, and was paid, as Sonnet (#1065).** In plan mode the Claude CLI
maps the alias `haiku` to Sonnet. coai now sends `claude-haiku-5-5`, and a round's note says so when the model that
answered is of another family than the one asked for.

**Fixed: two folders that differ only in the case of a letter are two folders on Linux (#1053).** The check that two
worktree paths are the same compared them with the case rule of Windows on every system.

## Extension 2.3.0 — 2026-12-03

**The accounts tab of another window follows.** When you stop or start the round, withdraw or give the permission,
or refuse a host in one window, the tab of every other window of the same side shows it about a second later, or a
few seconds later when the editor shares its state late; when it shares it later still, that window shows it when
you return to it. Before, it showed the old state until a reload; the reads were already stopped in every window.
After *Start the round* or *Allow reading* in one window, the other windows also start to read again, with the same
delay.

**The accounts tab, more careful as root and more exact.**
- As root, the tab finds `id`, `stat` and `readlink` in the system folders only, before any other check.
- The question for a new permission says that Codex is started (`codex app-server`), that Codex and Antigravity call
  their own vendor with their own sign-in, and that one line of Antigravity's log is read.
- The Codex row shows the Codex version, from Codex's own answer.
- Emails up to 254 bytes are shown.
- A Claude usage read that comes after the account read keeps the first reading's time and duration. If it cannot
  be read, the first reading stays and the row says why the usage is missing.
- When an Antigravity reply is dropped or its email is hidden as a credential, its quota failure is still
  recorded, so that Antigravity version is not asked for the quota again.
- A reply hidden as a credential keeps the root warning about a program in a folder others can write.

The permission you gave stays valid. It is not asked again.

## Extension 2.2.0 — 2026-11-27

**Codex and Antigravity in the accounts tab, as they show themselves.**

- **Codex** shows its account (the email), its plan and how much of each window is left, with the reset. They come
  from Codex itself (`codex app-server`) at each round, not from the last session file. If Codex does not answer,
  the row says why: no answer, too slow, or the program is not found.
- **Antigravity** shows its account and its quota by model group (Gemini; Claude and GPT), the 5-hour and the
  weekly window, each with what is left and when it resets. The quota comes from `agy -p /quota`; the account comes
  from the last sign-in line of agy's own log.
- **Safety for Antigravity.** An agy that does not know `/quota` would send it to its model. CoAI accepts the reply
  only when no model turn ran. Otherwise it stops asking that host for the quota at that agy version, and every
  window remembers this. *Read this host again* asks once more.

**Root.** A program of Claude Code, Codex or Antigravity that root would start from a folder another user can
write is now started anyway, and its row says so. This is for machines where one sign-in is shared on purpose.
The basic tools (`timeout`, `sed`, `jq` and the like) are still refused in such a folder.

**The table.**
- Every email has its own colour, and the same email has the same colour under every tool and host.
- Rows of one host have the same height.
- The text is no longer pressed against the coloured edge.
- The Antigravity table's *Read* column is no longer one letter wide.

The permission you gave stays valid. It is not asked again.

## Extension 2.1.1 — 2026-11-27

**The accounts tab no longer says "not asked" while it asks.** A round reads each host twice: first its accounts, then the
Claude usage of the account it found, up to 30 s later. Between the two, the Claude row said *Usage not read: it was not asked
for in this round*, which was not true. While the round is at that host — or, for WSL, at `wsl` — the row now says *Usage is
being read now…*. A known reason why no figures came, and a host where CoAI stopped asking, are said as before.

## Extension 2.1.0 — 2026-11-27

**The AI accounts of your terminals, and their limits, in one tab.** The new icon in the terminal panel's title bar (beside *Ask
other AI*) opens a tab that shows, for every host of an open `Creds: <host> / <session>` terminal, which of Claude Code, Codex and
Antigravity are there, the account each is signed in to, and how much of the 5-hour and the weekly window is left — with the
time until it resets (a countdown under 24 hours, the date after that). A number that was not read is a dash, never a zero. The
tab groups the readings by server, by Claude account (the account's usage once, every place it is signed in under it) or by
user, and every column sorts. While a round runs the toolbar says which host it reads. Rounds repeat every 10 minutes.

**One permission, asked once.** Nothing is contacted until you choose *Allow reading*, once, for every host now and later. *Not
this host* stops one host; *Withdraw the permission* stops everything, in every window. **If you answered *Read* for a host in
an earlier build (0.87.0 or a 2.0.90x pre-release), that answer is no longer used: you are asked once more, for all hosts.**

**WSL on this PC.** In a Windows window with a `Creds: wsl / …` terminal, every running WSL distro and every Linux user in it —
root too, as itself — is read through `wsl.exe`. A distro that is not running is never started. On a distro with systemd, WSL
opens a login session for each user it reads, which runs that user's profile. As root, nothing that another user can write is
started.

**What is not in this release:** installing `jq` where it is missing. A host without `jq` shows the command to run there, with
a copy button; the installer comes in a later release.

## Extension 2.0.0 · Server 2.0.0 — 2026-11-24

**coai 2.0: the gate never waits for a person.** A review round ends with one of four outcomes: `proceed`, `revise`,
`good_enough` or `not_reviewed`. Held gates, the `call_human` verdict, the escalation card and its watcher are gone. A failed
reviewer is a notification, and the AI keeps working. `ask_human` now answers that the question belongs in the caller's own
conversation.

**Your v1 data is migrated for you.** The first start of coai-mcp 2.0 on a data folder runs `--migrate-v2` by itself (only from
major version 2). It releases held sessions, archives open escalation cards, moves `qphase/` and `cadence/` to
`migrations/v1-archive/`, renames settings keys and moves every setting 2.0 does not read to `settings.v1-removed.json`. It is
safe to run twice. The marker `migrations/v2.done` says it finished. Look first with `coai-mcp --migrate-v2` (a dry run).

**The sidebar starts in 3 seconds or less.** The extension is a thin shell now: it loads when you open the sidebar, run a coai
command or open a chat, and draws its menu (Notifications, Active gates, Active consultations, Phrases, Bugz) before the older
code loads. The limit is 3 s on Windows and 2 s on Linux; the owner's Windows machine measured 1 to 2 s.

**Install is one step.** After the sidebar is ready, the extension runs `coai-mcp --setup-clients`: it finds Claude Code, Codex and
agy and writes the `coai` MCP entry for each. It first reads whether your Claude Code takes `claude mcp add-json` from stdin
(2.1.310 does not, 2.1.330 does); an older one gets the entry as an argument only when the entry holds no value, otherwise it is
refused with "update Claude Code (claude update)". Every client that is not set up has its reason in the backup manifest and one
notification. By hand: `coai-mcp --install`, `--setup-clients --dry-run`, `--remove`, `--restore`.

**New names and tools.** `cons` (the consultant for a stuck AI) and `consask` (the question consultant) replace `consult` and the
question-consultant names; the old names still answer as hidden aliases until 2.1. The `roles` tool and a SessionStart hook tell
an AI the main AI, the models per role and the complexity bands. `review_*`, `cons` and `consask` accept a `workItem`.
Conventions are optional.

**Removed:** the Commands page, the Security lane, the consultation cadence, the "When the rounds run out" choice and the
waiting-question status bar item, with their settings.

**Restart every client** after the update: every Claude Code, Codex and agy session, and every VS Code window. Update the server
and the extension together. Checked before the release: the old extension 0.89.2 works with coai-mcp 2.0 (only the removed
features answer "not here"), and the 2.0 client calls only routes the deployed Team server 0.16.3 has. Details:
`RELEASE_NOTES_2.0.md`.

## Team server 0.16.4 — 2026-11-24

**The Team server's agy hook knows its own folder (#1023).** The Team server answers agy's tool-call hook with its own binary and
the same library as coai-mcp, so it gets the fixes in Server 0.66.1 below. It now takes its hook folder from where agy starts the
hook, not from the working-folder name in agy's call, which is the first folder in sorted order. On today's server that name
already was the hook folder, because `/root/.local/share/…` sorts before `/tmp/coai-server-job-…`, so no read was being denied
wrongly. A job folder that sorted first would have lost every read. The Windows rules do not apply to a Linux server. A job folder
on a network mount is not supported.

**Rollback:** re-dispatch `deploy-server.yml` with 0.16.3.

## Server 0.66.1 — 2026-11-24

**Fixed: an Antigravity reader in a folder that sorts before coai's own folder can read again (#1023).** agy sorts the folders it
is given and names the first one as its working folder in every tool-call hook. The read-only hook in Server 0.65.4 to 0.66.0 took
that name for coai's own hook folder. A granted folder that sorts before it, such as `/data/…`, `~/.cache/…`, `C:\Projects\…` or a
folder under `%TEMP%`, was then treated as coai's folder, and every read in it was denied. This was measured on agy 1.5.9 on Linux
and agy 1.5.11 on Windows. The hook now takes its own folder from where agy starts it, the folder's `.agents` subfolder, and ignores
the name in the call. If it cannot tell, it denies, and says so once on standard error.

**Fixed (Windows): the hook looks up no network or device path.** The hook resolved the path it was asked about before it judged
it. A `\\host\share\…` path, or a junction inside a granted folder that points at one, made Windows contact that host, which can
send the user's NTLM credentials to it or stall past the hook's 10-second timeout. Now every path the hook looks at is checked
first: the target, each granted folder, and every link met on the way. Anything not on a local drive is refused before any lookup,
whether UNC, `//`, a device path (`\\?\`, `\\.\`) or a mapped network drive. A path that starts with two separators is denied by
its spelling, on every OS.

**Fixed (Windows): a `..` after a junction no longer reads outside the folder.** Windows folds `.` and `..` as text before it
follows a junction, while coai's resolver applies `..` after following it. A real run showed the hook in 0.66.0 allow a path made
of a junction followed by seven `..` segments, and agy then read a file outside the granted folder under `%TEMP%`. On Windows, a
path with a `.` or `..` segment is now denied. Linux is unchanged.

**Not changed:** only `read_file` and `view_file` run, and every other tool is denied with the same reason as before. The deny
sentence for a path outside is the same. agy's own checks still run after the hook allows a call.

**Limits** (full list in `SECURITY.md`, "What the sites guarantee"):
- A checkout on a mapped drive, a UNC path or `\\wsl$` loses agy reads. So does a folder under `/net`, `/misc` or `/Network` on Unix.
- On Windows the `.`/`..` rule reads the requested path only. A symbolic link inside a granted folder whose own text holds `..`
  can probably still be followed outside. This is not measured, and it needs Developer Mode, administrator rights or a checkout
  with `core.symlinks=true`. It is the next plan: `todo/PLAN_the_agy_hook_on_windows_judges_a_links_dot_text.md`.
- A junction to a UNC target and a packet capture were not run on a real machine, because both need administrator rights. The
  tests show that the hook makes no lookup.

**Rollback:** 0.66.0 brings back all three defects above.

## Extension 0.89.2 — 2026-11-19

**The CLAUDE.md snippet is now v20: its feature half is `coai-feature` v5.** The text your AI reads comes from the conventions release `c598a11`; one rule changed in it, and the clipboard moved from v19 to v20 with it.

What the feature half now says, for an AI that reads it: under policy Auto, at the cap, a `good_enough` verdict can carry a `blocking` finding the second round did not clear. v4 said to land it as a new pull request like the rest. v5 says to **verify it like any other finding**: land a true one as a NEW pull request and name it in the summary, reject a false one with its reason. The summary still says what was taken and what was declined.

A paste reads `older` until it is pasted again, and a mounted rule until its repository's pin bump (move the pin, don't paste); nothing is rewritten for you. The menu says "Copy the CLAUDE.md snippet (v20)".

Nothing else in the extension changed: the help, in five languages, and the README never said a blocking finding is always landed, so they stay as they are. The MCP server to pair it with is `coai-mcp` 0.66.0, unchanged.

## Extension 0.89.1 — 2026-11-19

**The CLAUDE.md snippet now speaks policy Auto: the clipboard is v19.** The text your AI reads — the gate, the document gate, the feature gate and the question rule, from the conventions release `5d2d5ec` — says what a server running Auto does, so a repository that pastes it, or mounts it, no longer tells its AI to wait for a person the gate will never ask.

What changed for an AI that reads it:

- **`not_reviewed`.** Under Auto, a round nobody answered proceeds as `not_reviewed`, which is not a review and approves nothing; the rule says so for the plan round, the code round, a document and a feature review (under Auto only the first two grounds for a further feature round remain).
- **`consult_first`.** When the server answers a question with `consult_first`, the AI asks its consultants before anyone else; under Auto the question rule's floor rises to the rule's own bar in every phase.
- **`call_human` only under a policy that asks a person.** Under Auto the gate never says `call_human`; it is the operator's choice (Ask a human, or another value they set, including one a repository's workspace settings keep in force) or a server too old to know Auto, which still asks by default — there the rule says to stop and surface the findings to the person.

A correction to 0.89.0's entry. It said "The one road left to a person is your AI's own question after its consultants, or when no consultant can be had …" That is true of the gate and of an ordinary question, and wider than the server for one case. Under Auto **the gate** never asks a person, and **your AI's own question** reaches the person after its consultants, or at once when none can be had. A question the AI marks as a production risk keeps its own path: in the planning or released phase, or with the question mode off, it may reach the person without the consultants first. The rule text in this version says exactly that.

A paste reads `older` until it is pasted again, and a mounted rule until its repository's pin bump (move the pin, don't paste); nothing is rewritten for you. The menu says "Copy the CLAUDE.md snippet (v19)".

The README and the help, in five languages, are corrected in this release too: they said the AI's own question was the only road to a person under Auto, and now name the production-risk exception.

The MCP server to pair it with is `coai-mcp` 0.66.0, unchanged.

## Extension 0.89.0 — 2026-11-18

**Auto is now what *When the rounds run out* starts on, and a value you chose before is reset to Auto once.** Under Auto the
gate raises no new hold, never waits for a person and never writes a card. A round nobody answered proceeds as
`not_reviewed`, which is never a pass, and spent rounds proceed as `good_enough`, each logged and noted on the round.

| | was | now |
|---|---|---|
| *When the rounds run out*, default | Ask a human | **Auto** |
| A value you chose (your settings, each side's own settings) | kept | **reset to Auto once**; a choice made afterwards is kept, also on the other machines Settings Sync reaches, and the reset is told with one notification, both outside the rare windows `research/module_extension.md` names |
| A value in a workspace's `.vscode/settings.json` | in force | in force, never changed, and named in Reviews › The gate |
| Ask a human chosen in the panel | written as nothing (it was the default), so Server 0.66.0 ran Auto | written as `human` and honoured |
| A coai-mcp older than 0.66.0 | — | sent Good enough, and The gate says "predates Auto" |
| The rounds log | a note only on a skipped round | the note of every round, `not_reviewed` among the verdicts |

What Auto promises, exactly: coai raises no new hold, never waits and never writes a card. A hold this version raised under
Ask a human stays yours to answer. The one road left to a person is your AI's own question after its
consultants, or when no consultant can be had, which the AI chooses to ask.

The extension writes one key, `coai.onExhaustedResetToAuto`, into your user settings; Settings Sync carries it. Design
decision: the witness's value is one fixed word, the same on every machine, so Settings Sync merges two machines'
witnesses without a conflict.

This is the extension side of policy Auto that 0.88.0 named as not yet released: the reset and its notification that Server 0.66.0 promised.

If you put `COAI_ON_EXHAUSTED=human` in your MCP client's env block, as the Server 0.66.0 note suggested, choose Ask a human
in the panel and remove it there.

The MCP server to pair it with is `coai-mcp` 0.66.0.

To go back: 0.88.0 shows Ask a human but writes nothing, so a 0.66.0 server runs Auto for it.

Update the extension on every side — each WSL or SSH remote — together: a side still on 0.88.0 or earlier keeps writing its settings
file the old way.

The help is rewritten in English, German, Spanish, Russian and Ukrainian, and the READMEs, `ARCHITECTURE.md` and
`research/module_extension.md` describe Auto.

## Extension 0.88.0 — 2026-11-18

**Added: after a reload, a `Creds:` chat finds its terminal again.** When VS Code or CredsForDevs brings a `Creds: <host> / <session>` terminal back, the chat of that name is tied to it again. This happens only when exactly one open terminal and exactly one chat carry the name. When a second terminal or a second chat of the name appears before you first use the terminal, the tie is undone, and nothing is guessed. Other terminals stay as in 0.87.0.

**Added: go to a terminal's conversation.** `Ctrl+Alt+G` in a terminal, or **CoAI: go to this terminal's conversation** in the overflow menu (the three dots) of the terminal panel, opens that terminal's chat. If there is no chat yet, it opens the list or offers to start one. A chat is never moved from one open terminal to another of the same name. The road back from a chat (`Ctrl+Alt+G` in a chat) no longer fires while a terminal has focus.

**Added: the terminal keys reach CoAI even with your own skip list.** If your user setting `terminal.integrated.commandsToSkipShell` hides CoAI's two terminal commands, one notification offers **Add**. Only the press writes anything. The two ids are appended after your own entries, and your answer is remembered. A workspace or folder list gets one notice with no button, and CoAI never writes workspace or folder settings. Only the focused window asks.

**Fixed: the title fallback asks when it could not read everything.** When the exact session cannot be found and the session titles are searched, a single match from a scan that stopped early (too many sessions, too slow, or a session skipped) is now offered as a list of one. The list says that not every session on the host was read. Before, that match was taken without asking.

**Known: a rare false "not read back" warning after Add.** In CI, the host scenario for *Add* failed in two of five runs with identical code: the ids were written, but the answer was not remembered. The likely cause is that VS Code still shows the old value right after the write. You may then see "… were written … but the setting does not show them" although the ids are there. A follow-up todo tracks it.

**Rollback:** 0.87.0 reads the same conversations and ignores the remembered skip-list answers. Ids that *Add* wrote stay in your user settings and do no harm there.

**The MCP server to pair it with is `coai-mcp` 0.66.0.** This release also lists *policy auto* (#1011). That change is in the server and the MCP package. In the extension it touched only a test script.

**Not in this release: the extension side of policy Auto.** Server 0.66.0 below says the next extension release resets a chosen *When the rounds run out* value and says so in a notification. That is not 0.88.0: it comes in the extension release after it. Until then, the advice under Server 0.66.0 still holds. To keep a person in the loop, put `COAI_ON_EXHAUSTED=human` in the MCP client's env block.

## Server 0.66.0 — 2026-11-17

**Added: policy Auto for *When the rounds run out*, now the default. Under Auto the gate never asks a person: it logs and moves on (#1011).** It is meant for an unattended orchestrator, which must never be blocked by the gate. Auto replaces every point where the gate called a person:
- A round in which no reviewer answered ends `not_reviewed`. That verdict is never a pass, and the reply says so out loud.
- Spent rounds end `good_enough` with a reason.
- A feature review at its cap ends `good_enough`, or `not_reviewed` when nobody answered.
- Each of these rounds is written down three times: on the round, in `coai.db`, and as a Warning in the log.
- `ask_human` never waits and never writes a card. The AI's own question goes to the consultants first (`consult_first`), and only a verified consultation reaches the person.
- `--features` lists `onExhaustedAuto`.

**The five values** are `auto` (the default), `human`, `good_enough`, `continue` and `escalate`. When no policy is named, the policy is `auto`. A word this build does not know is still read as `human`, which stops.

**A value chosen before** is reset by the NEXT extension release, not by this server.

**A hold an older server raised** is released under Auto unless the person already answered it, and the release is noted on its round. A hold raised under `human` by this server stays the person's.

**A settings file that exists but cannot be read** means Auto by default, with a note and a Warning. Until the file can be read, no hold is released.

**Between this release and the next extension:** An extension older than the next one never writes `COAI_ON_EXHAUSTED` while it shows Ask a human — that was its default — so this server runs Auto for it: when the rounds run out or nobody answers, no person is asked, and the round says `good_enough` or `not_reviewed`. Choose Ask a human again (any other value is written and honoured) to keep a person in the loop; the next extension release says this in a notification.

**Keeping a person in the loop with the extension you have now:** choosing Ask a human again writes nothing, because it is that extension's default. Until the next extension ships, put `COAI_ON_EXHAUSTED=human` in the MCP client's env block. The server honours it, and its startup notes say that a policy is pinned there.

## Team server 0.16.3 — 2026-11-16

**Fixed: a Team-server Antigravity reviewer can read only inside its own job's folder.** The Team server answers agy's
tool-call hook with its own binary (`coai-server --agy-hook`) and the same library as coai-mcp. It therefore gets the fix
in Server 0.65.4 below (#1006). Every job's folder on the server is a `/tmp/coai-server-job-*` folder, and agy lets a
reader reach `/tmp` outside its roots. Until now, an agy reviewer in one job could read another job's folder by an
absolute path, by `..`, or through a link. The hook now resolves the path and allows a reader only inside the job's
granted folder. Every other read is denied with `coai: this consultation reads only inside the folders it was given`.

**Not changed:** the tool-name rule (only `read_file` and `view_file` run), agy's own checks, and the server's routes.
The limits are those of Server 0.65.4 below. The Windows gaps there do not apply to a Linux server.

**Rollback:** re-dispatch `deploy-server.yml` with 0.16.2. That version allows a reader by name alone again.

## Server 0.65.4 — 2026-11-16

**Fixed: an Antigravity consultant or reviewer can read only inside the folders it was given (#1006).** Until now coai's read-only hook allowed `read_file` and `view_file` by name alone, and agy lets a reader reach `/tmp` outside its roots. On 2026-11-16 a consultant read a marker file under `/tmp` outside its granted folder by an absolute path, by `root/../outside/x`, and through a link inside the folder: 3 of 3. On the Team server every job's folder is under `/tmp`, so one job's reviewer could read another job's files. The hook now looks at the path. It follows links and `..`, and it allows the read only when the real path is inside a granted folder and outside the folder coai keeps for the hook. A relative path, a missing field or any path it cannot resolve is denied. The reason is `coai: this consultation reads only inside the folders it was given`, and it never repeats the path. The Team server answers the hook with its own binary and the same library, so it gets this with its next release.

**Not changed:**
- The tool-name rule: only `read_file` and `view_file` run, every other tool is denied, with the same reason as before.
- agy's own checks still run after the hook allows a call.
- agy reads at most 45 KiB or 800 lines per call.

**Limits:**
- A link swapped between the hook's check and agy's open is not closed.
- Hard links and bind mounts are not seen.
- Inside a granted folder nothing is narrowed: `.git` and credential-looking files stay readable by agy's reader.
- An agy older than 1.5.9, whose hook call lacks the path, the working folder or the granted folders, has every read denied.
- On Windows an 8.3 short name is refused wrongly, and agy there is not measured.
- Two Windows gaps are not closed here and go to a follow-up plan (`todo/PLAN_the_agy_hook_on_windows_folds_dot_dot_as_text.md`): `..` after a link or junction is applied to the resolved path, where Windows folds it as text first; and a UNC `Path` is looked up over the network before it is judged. Neither applies on Linux or the Team server.
- A hook denial is not in agy's `denied_actions`, so coai's read follow-up does not fire for it.
- The full list is in `SECURITY.md`, "What the sites guarantee".

**Rollback:** 0.65.3 allows a reader by name alone again. For the Team server, re-dispatch `deploy-server.yml` with 0.16.2.

## Team server 0.16.2 — 2026-11-15

**Fixed: Antigravity reviewers on a Team server can read files again.** The Team server answers agy's tool-call hook with its own binary (`coai-server --agy-hook`) and the same library as coai-mcp. It therefore gets the fix in Server 0.65.3 below: on agy 1.5.9 the hook allows `read_file` as well as `view_file`, and still denies every other tool (#995). coai.remsoft.dev's agy updated itself to 1.5.9 on 2026-11-15, so on 0.16.1 every read by an Antigravity reviewer there was denied. A server test pins the hook as the built server answers it (#999). No route or server source changed.

**Rollback:** 0.16.1 denies every Antigravity read on agy 1.5.9.

## Server 0.65.3 — 2026-11-15

**Fixed: Antigravity consultants and reviewers can read files again.** agy updated itself to 1.5.9 on 2026-11-14, and since then it offers the model its read tool as `read_file`, not `view_file`. coai's read-only hook allowed only `view_file`, so it denied every read: 4 of 4 runs on two models found nothing to read. To the person this looked like a size limit. The hook now allows exactly `view_file` and `read_file`, and still denies every other tool. On agy 1.5.9 a 307 KB file was read to the end with both markers found in 4 of 4 runs (gemini-4-argon-low ×2, gemini-4-hydrogen-low ×2). The write-block probe wrote nothing in any of 15 attempts (#995).

**Not changed:**
- agy reads at most 45 KiB or 800 lines per call, so a large file is read in pieces.
- agy itself allows reads under `/tmp` outside the granted roots. The hook does not check paths, and a path check is a follow-up (research/RESULTS_agy_read_file.md §3).
- (2026-11-16: done in the next release, below — now above: see Server 0.65.4. The bullet above is kept as it was written.)

**Rollback:** 0.65.2 denies every read on agy 1.5.9.

## Server 0.65.2 — 2026-11-13

**Fixed: an Antigravity reviewer's answer is the one the CLI checked.** agy 1.5.8, run with the review's answer schema, adds a second turn that reminds the model to answer in that shape, and its `response` field then holds the text of every turn one after another. On 2026-11-13 that was two copies of the answer in each of 4 local runs (gemini-4-hydrogen-low ×2, gemini-3.8-flash-low ×2) and four copies in one review on the Team server. coai read the first copy, which is the model's answer before the reminder. It now reads `structured_output`, the single answer agy checked against the schema, and reads `response` as before when there is no such object: an older agy, and a consultation, which runs without a schema (#990).

**Not changed:** the reminder turn is agy's own, so a review through agy 1.5.8 still costs a second model call.

**Rollback:** 0.65.1 reads `response` and takes the first copy, as before.

## Team server 0.16.1 — 2026-11-13

**Fixed: an Antigravity job's answer is the one the CLI checked.** The Team server reads agy's answer through the same library as coai-mcp, so it gets the fix in Server 0.65.2 above: one copy of the answer instead of the first of up to four (#990). A server test pins it for a Team-server job (#991). No route or server source changed.

## Extension 0.87.0 — 2026-11-12

**Added: a `Creds:` terminal reads its Claude session on the other machine.** In a terminal called `Creds: <host> / <session>`, the overflow menu (the three dots) of the terminal panel has **CoAI: take the question** and **CoAI: add the question**. They read the Claude session that runs in tmux session `<session>` on `<host>` over ONE ssh call, and put the question that waits there in the chat of that terminal. **Asked** in a chat from such a terminal shows what you wrote in that remote session. Every other terminal stays as in 0.86.0: it gives only what you copied.

**The read only reads.** The ssh call sends a short script on standard input and writes nothing on the other machine. It uses your own ssh settings and keys, never asks for a password, opens no forward, and accepts no host key it does not already know: a host that is not in your `known_hosts` is refused and nothing is added. A read stops after 15 seconds. The first time for each host you are asked once, and your answer is kept; **CoAI: hosts read over ssh** in the ConnectOtherAIs panel (the menu in its title bar) changes it. When two sessions could be meant, you choose from a list — nothing is chosen for you. `SECURITY.md` describes the ssh edge, and what an ssh connection you already share means for it.

**Rollback:** 0.86.0 reads the same conversations. It ignores the host answers, and a `Creds:` chat goes back to what you copied.

**The MCP server to pair it with is `coai-mcp` 0.65.1**, unchanged.

## Extension 0.86.0 — 2026-11-11

**Added: *Ask other AI* from a terminal.** A terminal is now a door to *Chat with other AIs*: press the icon in the title bar of the terminal panel, or `Ctrl+Alt+A` while the terminal has focus, and a coai chat opens with the text you copied. Copy first — in Claude Code's view a mouse selection is already copied; in another terminal, copy as you usually do there. The door reads your clipboard and nothing else: it runs no copy command, sends no key to the program in the terminal, and leaves the clipboard as it is. With an empty or white-space-only clipboard it says "Copy the text first, then press Ask other AI." and sends nothing. The chord is in the shell skip list (`terminal.integrated.commandsToSkipShell`) by default, so the shell does not get the key.

**Added: a conversation remembers the terminal it came from.** The chat is named after the terminal (a `Creds: ` at the start of the name is dropped). *Back to source* shows that terminal, or the one open terminal with the recorded name, and says so when it is not open or when several have that name. A chat from a terminal has no **Agent mode** box, because the session may be on another machine. A Claude Code tab can no longer take over a terminal's conversation.

**Changed: the old chat chords and the palette row of *Chat with other AI* are off while a terminal has focus**, so they cannot judge the last editor tab instead of the terminal. In a terminal, use *Ask other AI*, and **CoAI: switch conversations…** for the list.

**Rollback:** 0.85.0 hides a conversation that came from a terminal, refuses to save over it and deletes nothing.

**The MCP server to pair it with is `coai-mcp` 0.65.1**, unchanged.

## Server 0.65.1 — 2026-11-07

**0.65.1 is published; 0.65.0 was not.** 0.65.1 releases the changes listed under 0.65.0 below. 0.65.0 was tagged but never published: its Windows builds failed one test of this repository's own suite, so the release stayed a draft without Windows packages, and a tag is never moved. 0.65.1 is the same server, with everything listed under 0.65.0 below. Use 0.65.1; the 0.65.0 draft is marked not published.

**Fixed (tests only):** the test that pins the elevated-Windows limit of the test-leftovers audit decided "elevated" meant "a new file is owned by Administrators". That does not hold for a process started from Git Bash, which the release workflow uses. It now reads who owns a new folder and skips, saying why, where the limit does not hold. CI runs it from both shells (#962). No server code changed.

## Server 0.65.0 — 2026-11-07

**Not published** — see 0.65.1 above.

**Changed: the shared rules are at release `37b9aa5`. This closes the lag named in 0.64.0.** The review-gate rule now says a held gate is released only by the person's Proceed on the notice card, and that `humanDecision` is never passed. Agents reading the rules are no longer told to try what the server refuses. The release also adds a testing rule: a test runner bounds what a test file may start, and a shim never resolves to itself. The test-leftovers detail rule gains two lines.

**Changed: the rules budget is 93,301 characters (was 90,000).** The testing rule above grew the always-sent tier by 3,301 characters. At the old budget, `common/test-leftovers.md` would have reached no reviewer on any branch. The new number keeps the room left for the rotated tail what it was before: 9,977 characters, one to three rules on a branch.

**Not changed:** no tool, argument or reply changed. Test runs of this repository now make their temporary folders inside one claimed run folder and check that nothing is left behind (#945); that is the repository's own test suites, not the server.

## Extension 0.85.0 — 2026-11-07

**Changed: the CLAUDE.md snippet no longer tells the agent to pass `humanDecision` (snippet v18).** The snippet's gate half now says a held gate is released by the person's Proceed on the notice card. A paste that still carries the old sentence is reported as older, even when its version marker is current: copy the snippet again. Only the half that held the sentence is judged on it.

**The MCP server to pair it with is `coai-mcp` 0.65.1**, which *Install the MCP server…* fetches as the latest release. It carries the shared rules at `37b9aa5`. See Server 0.65.0 above. (Corrected 2026-11-07: this entry named 0.65.0 when 0.85.0 shipped. 0.65.0 was never published, so the installer kept offering 0.64.0 until 0.65.1 was released.)

## Server 0.64.0 — 2026-11-06

**Security: only a person's answer releases a held gate.** `resolve(humanDecision: "proceed")` used to be honoured from the argument alone, so the gated agent could clear its own `call_human` or held review. The server now reads the decision from the hold's notice card, and only a Proceed answered there releases it. The argument is refused, and the refusal names the card. `review_document` with `newReview: true` is refused while that review is held. **Not closed:** the answer is a file any process running as the same user can write; that is a separate plan. **Lag:** this release is on the earlier shared rules, so agents' rule text and the extension's copied snippets still mention the old argument until the next rules release. That only affects what an agent is told to try: the server's refusal names the card, and a person answers there.

**Security: a link's target path is resolved from the root down.** The document reader, the worktree guard and the read root no longer fold `..` in link text lexically. An outside file could be read through a chain of links, and releasing a worktree could delete a folder outside the storage root. A loop or an over-long chain is now refused instead of throwing.

**Added: Kimi Code can be a consultant and a question-consultant row.** A conversation keeps its own Kimi home across turns, with the sign-in resolved again before each turn. A lost session ends with its own exit code.

**Added: every ledger line says what it ran with.** Consult, question and probe lines name their CLI and version, a consult line names its consultation, and a local cancellation names what ended it.

**Added: `--round-counts-merged` counts both stores as one population**, keyed by round, and launches are counted per round. A snapshot is written after each recorded round for this.

**Changed: a plan of more than 3 epics builds a core, then a proof.** The large, huge and massive split orders now say: only two epics are written, the first is the smallest core that runs end to end on real input, the second runs it and tests the theory against measurable criteria, and everything later is a list of candidates, each naming the result that would justify it.

**Fixed:**

- The Antigravity default is a model agy offers. agy 1.4.4 refuses `gemini-3.7-flash-high` before any model call, so a reviewer row with no model never ran. The default is now `gemini-3.8-flash-low`; a saved row is not rewritten.
- A spent monthly Kimi quota reads as a spent quota, not a lost sign-in, and quotes its reset. The stderr line a quota note quotes is redacted whole before it is cut.
- Two servers opening one database no longer fail together with `database is locked`: the switch to WAL now waits inside SQLite.
- Record and session writes are atomic, and a settings reload that meets a busy file keeps the last good settings.
- A group member that became a zombie after the reaping pass no longer fails the teardown's confirmation.

**Known:** `CadenceStore` can still refuse an update under heavy load because a file's turn is counted in tries rather than waited for (`todo/PLAN_a_turn_waits_by_the_clock.md`). The message says to try again. Windows packages stay unsigned until code signing is activated.

## Extension 0.84.0 — 2026-11-06

**Security: a held gate is released from its notice card only.** The help says so in every language, and a finding a person's Proceed carried the stage over reads *proceeded over* in the log. The card offers Proceed only when the server's notice lists it, so this extension against an older server offers the three it always did. Update the extension together with coai-mcp: an older card has no Proceed button.

**Added: the Rounds block counts both stores.** A row can read this side's and the other side's store as one population, says when a store could not be reached or its copies conflict, and shows launches per round.

**Added: Kimi as a consultant.** A Kimi row is offered as a consultant and a question consultant. An older coai-mcp is named beside a Kimi or Vibe consultant, never hidden.

**Added: the chat line names its CLI and version, and consultation money is shown per consultation.**

**Fixed: the Antigravity default is `gemini-3.8-flash-low`,** with the 3.8 Flash models in the curated list. They show "no list price" until one is published.

**Changed:** `@vscode/vsce` 4 packages the extension; the package's file list is unchanged. npm lockfiles were updated to close security alerts.

## Team server 0.15.0 — 2026-11-06

**No route or server source changed.** It is rebuilt on this release's shared library (`CoaiMcp.Runners`), whose reviewer runtimes, atomic file writes and process-liveness reads changed. See Server 0.64.0 above.

## Team server 0.14.1 — 2026-10-21

**Fixed: a reviewer that exits before its start time is read is not "not started".** The Team server launches reviewers through the same launcher as coai-mcp. A launched process that exited so fast (seen on macOS) that its start time could not be read was reported as "not started"; it is now recorded as the launch it was.

## Extension 0.83.0 — 2026-10-21

**Added: the round card says who wrote the code.** A plan or code round shows one "written with" line: the main agent's model, the subagents that wrote code (counted by model family), and the size of the change. A partial or unobserved result says why, and a write that no agent can be shown to own is marked "size not covered". A round from before this release shows no line until the backfill fills it in.

**Fixed: the Rounds block says *per launch* only where a line is one launch.** Since coai-mcp 0.48.0 a review run on
this machine writes one ledger line per launch, but the block still called every median and every fallback division
*per recorded turn*. A line now counts as one launch when its attempt is a first try, a retry or a repair and it ran on
this machine. A line from before 0.48.0, a Team-server row's line (the job's total) and an antigravity follow-up in the
same conversation (its usage may include the first launch's) still count as recorded turns. The column header names
the unit its medians share — *per launch*, *per recorded turn*, or no unit on a mixed page — and a cell names its own
unit when it differs. "Count unavailable" now says that Team servers count rounds from 0.12.0, and the help, in five
languages, lists every reason a rounds-per-1 % figure can be unavailable.

**Changed: Check is not offered on a reviewer-only row.** The Models card's ✓ Check button is disabled on a reviewer-only row (kimi, gemini, remote), with the title "the consultant check is not offered for <runtime> — this runtime cannot hold a consultation". It no longer offers a paid turn that the server would refuse.

## Server 0.63.0 — 2026-10-21

**Added: a round records who wrote the code it reviewed, and how much.** A plan or code round now stores its authors: which agent (the main agent or a subagent) wrote each change, on which model, and how many tokens each one spent. coai-mcp reads this from the calling Claude Code session's own transcript on the same computer.

- **The caller's transcript is read, counted and never sent anywhere as text.** The reader skips lines before it decodes them, works under a byte budget and a time limit, and refuses network shares, device paths and automounted network folders before it touches them.
- **Each message and each file write is given an owner.** Tokens are grouped by the model that answered. A write that no agent can be shown to own is counted as uncovered, never guessed.
- **The round stores the result.** A new schema step adds the authors table and its columns. `--log` names the state of each round's authors: observed, partial with its reasons, unobserved, or not recorded for rounds that ran before this release.
- **New report: `coai-mcp --round-authors`.** It puts who wrote the code beside what the reviewers found, by cohort (first or corrective round) and by period. It writes JSON by default, or a table with `--table`. `--add` merges a report from a second store, for example the WSL one, and refuses reports that disagree on what they selected, or that share a session.
- **New one-shot command: `coai-mcp --backfill-authors`.** It fills in the authors and the size of rounds that ran before this release. It first takes a backup of both stores (the database and the session files) and verifies it, and writes nothing unless the backup verifies. `--dry-run` only reads. A second run changes nothing. A weaker result never replaces a stronger one, a recorded size is never replaced, and nothing is deleted.
- **A session file keeps what a newer server wrote.** When a server saves a session file that has members it does not know, it now keeps them. Before, an older server dropped them on its next save.
- **The `--round-authors` output prints no terminal control character.** Text that comes from an `--add` file is filtered in the table and in every refusal sentence, including bidirectional and zero-width characters. A refusal is always one line.

**Fixed: a spent Kimi quota is no longer reported as a lost sign-in.** Kimi prefixes its provider errors with "Authentication required:", so a 429 "5-hour usage limit" used to read as "exit 77: not signed in — run kimi login". Now a spent 5-hour quota (and a spent balance) is a hopeless rate limit for the round: the summary says "the Kimi plan quota is used up — signing in again will not help" and quotes Kimi's own reset clause. Any other "Authentication required: <status>" is shown with the vendor's own words and no cure. A 401 and the bare "Authentication required" still say to sign in. The vendor's sentence is kept after the cure (4,000 characters in the ledger and the log, 160 in the summary). It is redacted before any cut, with a new pattern for Moonshot account ids. The cure is said once on every path, the reason is matched before stderr, and ACP `error.data` is kept.

**Fixed: a child that exits before its start time is read no longer fails a launch.** A launched process that exited so fast (seen on macOS) that coai could not read its start time was reported as "not started"; it is now recorded as the launch it was.

## Extension 0.82.0 · Server 0.62.0 — 2026-10-19

**Added: a Vibe "Projects on this disk" row can read a folder of repositories.** Before, such a row was refused on a
folder like `d:\rsd` or `~/git`, because it holds many repositories and Vibe has no trustworthy read-only mode, so it may
read only a clean Git copy of one work tree. Now coai-mcp opens a granted parent folder and finds the Git repositories
under it. It copies each one into a folder that coai owns, and it removes the copies after the turn.

**Server (coai-mcp 0.62.0):**
- The walk goes two levels down. It skips hidden folders, `node_modules`, `bin`, `obj`, Windows hidden and system folders,
  and every link. It never goes into a repository. One Git call confirms each candidate as the top of a work tree.
- A broken candidate or an unreadable folder is skipped, and a note says so on the row. Any refusal from a copy refuses the
  whole row and removes every copy.
- Links are checked from the granted folder down to each repository, right before its copy.
- A linked worktree whose main checkout is copied in the same row is left out, and the row and the model's prompt both say so.
- Limits: 10,000 folders per walk, 100,000 entries per listing and 50 repositories per row. Over 50, the row is refused and
  the refusal names the cure. The walk and the copies share the row's time budget, and a refusal says which one ran out.
- After a crash, `coai-question-*` scratch folders are swept after six hours, and only when the sweep can take the row's lock.

**Extension (0.82.0):** the help texts for the disk row now describe the folder of repositories, in all five languages.
## Extension 0.81.0 · Server 0.61.0 — 2026-10-19

**Added: Kimi Code runs as a reviewer on a WSL2 host.** Vibe already ran on WSL2 (server 0.59.0). Kimi now uses the same
host check. WSL2 is admitted. Native Linux, WSL1, macOS and a `wsl.exe` bridge are refused, and the refusal says why.

**Server (coai-mcp 0.61.0):**
- The Linux mechanisms are in: an exclusive sign-in lock, a file identity key, a mount-locality check, a `/proc` process
  listing and a teardown that leaves no child behind.
- `rg` and `fd` are found in the Kimi bin folder, then on PATH, then in `~/.local/bin`. A missing tool is refused with a
  cure for `apt-get`, `dnf` or a generic host.
- On Linux, Kimi gets only the environment it needs: HOME, a private cache folder, `KIMI_CODE_HOME`, the no-update flag
  and PATH.
- A sign-in folder on NFS, CIFS or sshfs is refused by default, because a Kimi on another computer could refresh the
  rotating token and sign the person out. The check runs on every launch.
- A stuck Kimi leaves a survivor marker. The providers answer now reports it, and `--kimi-clear-marker` clears it under
  the sign-in lock.

**Extension (0.81.0):**
- The Kimi card has a *Clear the stuck Kimi marker* button.
- The setting `coai.kimiAllowNetworkSignIn` lets a person allow a network sign-in folder. It is read from the user layer
  only: a workspace cannot set it, Settings Sync does not copy it, and a config export never carries it.
- On Linux the Install button runs only the vendor installer and the `apt-get` or `dnf` install of `ripgrep` and
  `fd-find`.

## Team server 0.14.0 — 2026-10-19

This release was proposed as 0.13.2 and became 0.14.0 when the Kimi-on-WSL2 work (#879) landed first. Its
`feat` commit moved the server's line to a minor version, so the release carries both changes below.

**Fixed: a vendor with no quota gauge is logged as such.** After a deploy canary, the log said
`gauge claude/a: skipped (slot-not-readable)` for a healthy slot of every vendor whose runtime is not codex. Only the
codex runtime has a gauge the server reads, so the note now says `skipped (no-gauge-for-runtime)` for the others.
`slot-not-readable` stays for a codex slot that really cannot be read: signed out, blocked, or with capture suspended.
Nothing is written to the slot for a vendor that has no gauge; a codex reading is still stored, and a suspended capture is still stored as suspended, as before.

**Changed: a gauge reader's marker is cleared only when every process it names is proven gone.** The reader marker
moved into the shared process code that coai-mcp also uses for Kimi. After the kill and its confirmation, each process
the marker names is now checked once more. If one is still running, the slot stays blocked with
`reader-termination-failed`, as before. If one cannot be checked (for example, its status cannot be read), the slot
now stays blocked with the new code `reader-member-unverifiable`. Before, that process counted as gone and the marker
was cleared.

## Extension 0.80.2 — 2026-10-19

**No change in what the extension does.** This release ships with coai-mcp 0.60.2, whose local review lines in
`usage.jsonl` now carry their round. The Usage page already read a line's `round` from either source, so a local line
keeps the round key the engine stamped, a line with an empty round reads as a line with no round, and the round changes
no count or total: two launches of one round are still two runs, with their tokens summed once. New tests hold these
three facts, and the doc comments on the usage entry now describe the local line as it is.

## Server 0.60.2 — 2026-10-19

**Fixed: one bad field in a reviewer row costs that row only.** A hand-edited member of the wrong JSON type in
`COAI_VENDORS` (for example `"timeoutMinutes":"30"`) used to make the whole list read as empty, so the server quietly
ran the shipped default reviewers in place of every row the person wrote. A `null` row crashed the server at startup.
Now the rows are read one by one. A row that does not read is left out on its own, the others still review, and the
server names the row and the member in `providers`, in the startup and reload notice, and in the panel's toast. If
every row is refused, no reviewer runs, the same as for an empty list.

**Fixed: a local review line in `usage.jsonl` carries its round.** Every launch of one review turn — the first, a
repair, a follow-up and every earlier turn of a conversation — now writes the round key the engine stamped, under the
same `round` field the Team server's lines use, so a local line can be joined to its round. A launch outside a round,
and consultation, question-row and probe lines, write none.

## Team server 0.13.1 — 2026-10-18

**Fixed: rounds per 1 % of quota is counted from one rise to the next, and pooled** (the server's half of the same
fix as coai-mcp). `/api/usage`'s per-window figure keeps the rounds of readings whose percentage did not change,
starts a new baseline after a fall, and pools all rounds over the total rise of the last ten intervals. A launch the
server requeued after a rate-limit refusal is no longer counted as one of its round's launches, so the launch that
ran carries the whole round. codex stays hidden on every limit of the account.

## Extension 0.80.1 — 2026-10-18

**Changed: the help says how rounds per 1 % is counted now,** in all five languages: from one rise of the
window's percentage to the next, pooled over the last ten such rises. When a figure is unavailable because the
percentage has not moved yet, the reason now reads *the percentage has not risen yet*.

## Server 0.60.1 — 2026-10-18

**Fixed: rounds per 1 % of quota is counted from one rise to the next, and pooled.** The `gauge` block of
`--round-counts` and the Team server's `/api/usage` read one shared derivation, and it had two faults:
- It dropped any pair of readings whose whole-number percentage did not rise, together with the rounds between them.
  So 10, 10, 10, 11 % with a round between each counted 1 round per 1 % instead of 3, and the figure leaned low.
- It averaged the intervals' ratios weighted by rounds, which gave 2.375 where the true figure is 4/3.

Now:
- An interval keeps its starting reading through readings that did not change, adds up their rounds, and closes when
  the percentage rises.
- A reading that falls without a reset starts a new baseline.
- A reset, a stale or missing reading, a launch with no reading, or a review without a round voids the span.
- A percentage outside 0–100 counts as a missing reading.
- The figure is pooled: all the rounds over the total rise of the last ten intervals.
- When there is no figure, the reason is the real one, not "too few readings".
- codex stays hidden, now on every limit of the account.

## Extension 0.80.0 — 2026-10-18

**Added: the model card sets a row's prompt cap.** The Models card has a new box, "Largest prompt it reads, KiB". It
writes the row's `maxPromptKib`: a whole number from 1 to 4096. Empty is no cap, and there is no default; you choose the
cap for each row. coai-mcp then leaves that reviewer out of a round whose prompt is larger than the cap, and says why in
the reply. The box shows for every runtime. It needs coai-mcp 0.60.0: with an older server the cap is not written, and
the card says that the server does not take it yet.
## Server 0.60.0 — 2026-10-18

**Added: a reviewer row can say how much it can read.** A vendor row can now carry `maxPromptKib`: the largest first
prompt its reviewer is sent, in whole KiB, from 1 to 4096. A reviewer whose prompt is larger than its cap is left out of
the round before the round starts, so it is not launched and not paid for. The reply names the row, the prompt size, the
cap in bytes and what to do: send the plan in parts, send a smaller change, or send the document in parts. When every
reviewer is over its cap, `review_plan` and `review_code` refuse before a round starts, and a feature review records the
stage as skipped. coai sets no cap by default; you set it per row. Any other value is no cap for that row only, and the
other rows still load. `providers` shows each row's cap, and `--features` lists `maxPromptKib`.

**Fixed: a plan reviewer that did not read the whole plan is one failure everywhere.** A reviewer that answers only
`PLAN_INCOMPLETE` already counted as not answered in the verdict. But the ledger still said `ok`, and the local
reviewer's stand-down counted it as a cloud reviewer that had nothing to say. Now the ledger, the live view, the audit
line and the stand-down all record it as failed, with the tokens it spent.

**Fixed: round and review trees on Windows survive a long tracked path.** `review_code` on a branch that tracks a long
path failed on Windows with `Could not reset index file to revision 'HEAD'`. coai now gives each git command on a tree it
makes `-c core.longpaths=true`, on Windows only. It writes no git config. If git still cannot write a path, the message
names the path, its length, git's reason and the Windows limit, and says to set `COAI_ROUND_WORKTREES` to a shorter
folder.

## Extension 0.79.0 — 2026-10-17

**Added: the Vibe card says, for each host, what the server does.** The card now tells you what coai-mcp does with Vibe
on the host it runs on. On a WSL2 host it runs Vibe. On native Linux and on WSL1 it says that Vibe is refused there.
Before, the card did not say this per host.

## Server 0.59.0 — 2026-10-17

**Added: Mistral Vibe works on a WSL2 host.** On a WSL2 host, coai-mcp now runs Vibe as a reviewer, as a consultant and
as a question row. Before, this was not possible on WSL2.

**Added: the Vibe sign-in on WSL2 is your own `~/.vibe/.env` file.** coai links this file into the private Vibe home of
the run. It never copies the file, so your key stays in one place. coai checks the sign-in again at every turn, so a
file that was removed or changed is seen at the next turn.

**Added: native Linux and WSL1 are refused with a sentence.** On these hosts coai does not run Vibe. The refusal says
why, in one sentence, and does not start Vibe.

## Team server 0.13.0 — 2026-10-16

**Added: the server reads the codex quota gauge after each codex job, inside the slot's lease.** It asks
`codex app-server` for `account/rateLimits/read` and nothing else: no sign-in, no retry, no reset credit. The read can
refresh the account's token set, so it is contained:
- The slot's lock is taken first.
- A fail-closed reader marker is written before the spawn.
- Every process of the reader's tree is recorded as it appears, killed when the read ends, and confirmed gone by pid
  and start time before the lease is released.
- A crash that leaves a marker blocks the slot until the next acquisition or the startup sweep proves the tree is gone.
  A marker with an incomplete identity blocks it until a person checks.
- A token that expires within the reader's 20-second lifetime plus a 10-minute margin, or an expiry that cannot be
  read, spawns nothing.
- An authentication error or a refresh request suspends capture on that slot only. The slot is not marked as needing
  sign-in.

The reading — every window of every limit, with its used percent, window length and reset time — is stored on the
slot and on the job's ledger line. It is served in the catalog (`gauges`, the newest reading per vendor, with no account
name or email) and in `/api/usage` with rounds per 1 % per window. An older client ignores both.

## Extension 0.78.0 — 2026-10-16

**Added: the Rounds page says what a plan round reviewed.** When you open a plan round, a line under "asked by" now
says "reviewed from":
- a committed plan shows its path, the commit, the file's id and its size;
- a pasted plan shows its size and its id.

A record that is incomplete or malformed shows no line at all, and never a wrong one. It needs coai-mcp 0.58.0; with an
older server the line is not there.

## Server 0.58.0 — 2026-10-16

**Added: the plan gate can read a committed plan itself.** `review_plan` takes `committedPlan`, a path in the
repository, in place of `planText`. You can also pass `expectedCommit`. coai reads that file from git at the branch tip
and checks that the text it sends is exactly the stored file, all of it. Then the reviewers get the whole plan. Before,
a caller had to paste the plan, and a long plan could be cut on its way, so the reviewers judged part of a plan or none
of it.

Before any round starts, coai refuses a plan it cannot prove. That includes:
- a file that is not committed, or is changed in your checkout;
- a symlink, a submodule, an empty file or a file over 256 KiB;
- a file that is not UTF-8;
- a name that looks like a credential;
- a repository that uses SHA-256 object ids.

Each refusal says how to fix it. `planText` works as before.

**Added: a reviewer that did not get the whole plan counts as failed.** Every plan round now marks the start and the end
of the plan. A reviewer that says it cannot see both marks is counted as not answered, even if it also sent other
findings. When no reviewer answered, the verdict is `call_human`.

**Added: the round says what it reviewed.** A plan round records the commit, the path, the file's id and its size for a
committed plan, or an id for a pasted one. `status` shows it, and `--log` carries it as `planSource`. The database gains
one column (schema step 23). An older database is upgraded when the new server first opens it.

## Server 0.57.0 — 2026-10-16

**Added: Kimi Code as a reviewer (Windows).** A `kimi` reviewer row runs Moonshot's Kimi Code CLI on your own sign-in.
coai never copies that sign-in. Each launch gets a home that coai owns: it holds a link to your sign-in, a configuration
coai writes, and an environment coai builds. The link is removed before the home is deleted, and never while Kimi still
runs.

Kimi's sign-in token changes on every refresh, so two Kimi launches on one sign-in must never run at once. coai keeps
them apart across rounds and across coai servers, and it also waits while your own `kimi` is running. Kimi reviewers on
one sign-in therefore run one after another.

Kimi needs `rg` and `fd` on PATH. Kimi Code 2.1.1 is the measured version; any other version shows a warning and still
runs.

**Fixed: a reviewer's usage line names the model that ran.** Before, a Vibe or Kimi row with no model of its own was
recorded with an empty model. It now names the default model the CLI was launched on. Vibe consultations, question rows
and consultant checks record it the same way.

## Extension 0.77.0 — 2026-10-16

**Added: Kimi Code in the reviewer list.** Kimi Code gets a preset, its four models, its own colour, and ▶ to open it
in a terminal. It also gets Install and Update buttons that fit your system:
- on Windows, they install Git, ripgrep and fd with winget, then run Moonshot's installer;
- on Linux, WSL and macOS, they run Moonshot's install script.

It needs coai-mcp 0.57.0; an older server does not offer Kimi. The help explains it in all five languages.

## Server 0.56.0 — 2026-10-15

**Fixed: a Vibe turn no longer fails on the Windows path limit.** Vibe writes up to 156 characters below its home. A home
under TEMP pushed some of those paths past 260 characters, so the turn failed after it had been paid for. Every Vibe home
that writes a session now lives under one short folder: `COAI_CONSULTANT_HOMES`, else `%LOCALAPPDATA%`. A home that would
still be too deep is refused before Vibe starts, and the sentence says how to fix it.

**Fixed: a Vibe conversation can have a second turn.** The first turn left two empty plugin folders, and the home check
refused them on the second turn. They are now admitted. A hook or a server declaration under them is still refused.

**Fixed: a refusal by coai's launch check is named as one.** It is reported as `launch-refused`, with its whole cure. It
is no longer reported as a missing CLI with an install command.

**Changed: a Vibe consultant stops after 20 turns.** Question rows, conversation turns and consultant checks run with
`--max-turns 20`. Reviews do not. One measured question row looped for 2.2 M input tokens. coai reports such a stop in
its own sentence.

**Changed: coai's Vibe folders are private.** coai creates `coai-vh` and `coai-vibe` so that only you can open them
(SYSTEM and Administrators keep access). A folder of yours with wider access is made private, together with what is in
it. A folder owned by someone else is refused. On Linux and macOS the folder is mode 0700.

**Fixed: on macOS the install hint names the vendor's script,** not the Windows command.

**Added: every code round records the size of its change.** The record holds lines added and removed by scope and file
type, the changed submodule pointers, and each reviewer's effort. `--log` carries it as `size`. A size that could not
be measured says so, and it never changes the round's verdict.

## Extension 0.76.0 — 2026-10-15

**Added: a setting for the folder that holds Vibe's homes.** `coai.vibeHomesDirectory` is on the Consultant tab. If your
Windows profile name is long, set it to a short local folder. The Settings page marks a folder that does not exist. The
help explains it in all five languages.

## Extension 0.75.0 — 2026-10-15

**Added: Vendor gauges on the Team server tab.** For each vendor whose account the server reads after a job (today:
codex), the tab shows the vendor's own figures, one line per window it reports — for example
`codex (weekly): 37 % used · resets Thu 07:00 · seen 12 min ago`. A window the vendor does not report is not drawn.
*stale* means a later reading failed and these are the last figures it gave. After the reset time has passed with no
newer reading, the line says *reset time passed; availability unverified* — a recovery is never inferred from the clock.
Beside each window: **rounds per 1 %**, or *unavailable* with the reason, or *hidden* for codex, whose account can also
be used outside coai. Needs Team server 0.13.0; an older server shows no gauge, never a zero.

**Added: the model card shows the same reading** for a row that runs on a Team server, and names the server. A local
codex card says the gauge is not read on this machine.

**Added: an optional subscription price per vendor account** (Setup › Team servers). It turns the weekly rounds-per-1 %
figure into a share of a flat plan per round, shown only beside that weekly figure and hidden whenever the figure is.
It is an estimate of a share, never a bill.

Help for all of this is in all five languages.

## Server 0.55.0 — 2026-10-15

**Added: `--round-counts` carries a `gauge` block.** For each vendor gauge window it gives the rounds per 1 % of quota.
This is the same derivation the Team server uses: rounds counted between two readings of the same window, divided by the
rise in percent, averaged over the last ten usable intervals. An interval where the window reset, the percent did not
rise, or a reading is stale or missing is never used, so the figure is never 0 and never ∞. This machine does not read a
gauge itself yet, so the local answer is always *not read on this machine*. An older extension reads the answer
unchanged.

**Changed: a launch that ends its child on an answer contains the child's whole tree.** This is the launcher half of the
Team server's gauge reader. While such a child runs, its descendants are listed every 200 ms and recorded as they
appear. When the answer comes or the deadline passes, the whole tree is killed. Each recorded member is then confirmed
gone by pid and start time. When the child exits by itself, what was seen is killed and confirmed. If an unlisted
process still holds the child's pipes after that, the launch says so instead of reporting a clean end. Other launches
are unchanged.

**Fixed: a killed process that its parent has not reaped is no longer counted as alive on Linux.** A zombie keeps its
`/proc` entry until it is reaped, which can be for ever. A thread-group leader still counts as alive while any of its
threads runs. Descendants are matched by start time too, so a process listed under a reused parent number is never
taken as a child.

## Server 0.54.0 — 2026-10-14

**Fixed: a Vibe review no longer dies on a character outside the Windows code page.** Vibe's Python wrote cp1252 to
coai and exited with an error when an answer, a plan or a diff held a `→` — after the review had been paid for. Every
Vibe launch now runs in UTF-8 mode, and the crash, if an older coai-mcp meets it, is named with its cure.

**Fixed: a round's Vibe home is deleted.** Vibe marks its plugin folders read-only, and the cleanup left the whole home
behind; it now clears them, and still never follows a link.

**Added: Mistral Vibe as a consultant and a question consultant.** A Vibe row answers `consult` in a copy of your tree
that keeps one stable path for the whole conversation, refreshed before each turn, and remembers the conversation
through Vibe's own session. As a question consultant: no file access runs it in an empty folder; disk access gives it
a copy of each folder you granted (Git files only, never your originals, never through a link); web access is refused
until it has been measured. Copying never outruns the row's time budget.

**Changed: coai-owned conversation homes have a bounded life.** A consultant's home is removed when its conversation
closes, or once it has been idle past the conversation window — never while a turn is running, and never one another
coai-mcp made.

## Extension 0.74.0 — 2026-10-14

**Added: Mistral Vibe in the question consultant's help**, in all five languages: what each access level means for a
Vibe row, and that it runs on Windows for now.

## Server 0.53.0 — 2026-10-13

**Added: Mistral Vibe as a reviewer, on your own Mistral subscription.** Add **Mistral Vibe** from the reviewer presets,
pick `mistral-medium-3.5` or `glm-5-3`, and the row reviews plans and code with the `vibe` CLI's own sign-in — no key in
the vault. Windows only for now; on Linux and WSL the row is refused with a sentence until it has been measured there.

- Vibe reads a **copy of the tree** under review, never your checkout: no `.git`, no `.vibe/`, no skills or `AGENTS.md`,
  no links. It runs read-only (`--agent plan --enabled-tools read_file`), is never given `--trust` or `--add-dir`, and the
  copy is gone when the round ends.
- coai gives Vibe **its own home**, checked before every launch and again after it asks Vibe's version: your own
  `~/.vibe` hooks, MCP servers, agents and trust list are never loaded, and a cached plugin package that would start a
  server or carry a hook refuses the launch. Checking which Vibe is installed no longer writes into your `~/.vibe`.
- **A Vibe update keeps working.** A version coai has not measured runs, with a warning on the reviewer's line and on the
  row's card saying which version was measured; only something that cannot be made safe — a foreign file in coai's own
  home, or changed plugin bytes of a measured version — refuses the launch.
- The model is checked before the launch and against what Vibe actually used after it; a run on another model is a
  failure that keeps its usage. Cost is recorded as unknown, tokens as Vibe reports them.

**Measured, not switched on: Kimi Code.** The `--ask-acp` bridge ran 74 times against Kimi 2.1.1: every write it tried
asked first and was refused, including a sub-agent's. It also showed that your own Kimi MCP servers and hooks would still
run, so Kimi will get a coai-owned home before it can be added — in a later release.

## Extension 0.73.0 — 2026-10-13

**Added: the Mistral Vibe row.** The preset, its two models, its own colour, ▶ opens plain `vibe` in a terminal, and a
`vibe` row is held back from any coai-mcp older than 0.53.0, which would refuse it.

**Install and Update work on every system.** On Windows one press installs Vibe even when `uv` is missing: Astral's
official installer runs first, then `uv tool install mistral-vibe`, and each step stops the line if it fails. On Linux,
WSL and macOS the button runs Mistral's own installer. Sign-in stays yours: press ▶ and Vibe asks for its key, or run
`vibe --setup`. The buttons now accept a command only when every URL and package in every step is an official one.

**A reviewer that runs with a warning says so** — on its line in the round and on its model card.

## Server 0.52.2 — 2026-10-13

**The release of 0.52.1's fixes.** coai-mcp 0.52.1 was tagged but never published: one of its own tests gave the local
consultant a fixed `D:/answers` directory, so its Windows-on-ARM build failed and the release stayed an unpublished
draft. 0.52.2 carries everything listed under 0.52.1 below — a check or a consultation of a local thinking model told
the panel's reasoning effort and ceiling, and an answer cut at the token ceiling named rather than used — with that test
fixed. Nothing else changes. Extension 0.72.1 pairs with this release.

## Extension 0.72.1 — 2026-10-13

**Fixed: a failed ✓ Check says why.** When a model card's check failed, its badge read only `checked: no answer`,
though coai-mcp had recorded what went wrong. It now shows that reason — for a local thinking model, for example, that
its answer was cut at the token limit and which reasoning effort was sent. Pairs with coai-mcp 0.52.2 (0.52.1's fixes),
which stops a local thinking model from spending a check on reasoning alone.

## Server 0.52.1 — 2026-10-13

**Fixed: a check or a consultation of a local thinking model answers instead of thinking to its ceiling.** A ✓ Check,
a consultation and a question-consultant row on a `local` model now send the panel's local reasoning effort
(`COAI_LOCAL_REASONING_EFFORT`, default `none`) and its token ceiling (`COAI_LOCAL_MAX_TOKENS`), exactly as a local
reviewer always has; a row's own effort still wins. They used to send no effort at all, so a thinking model such as
Gemma4 spent all 8 192 tokens reasoning and returned nothing — the card read `checked: no answer`.

**Fixed: an answer cut at the token ceiling is named, never used.** When the local engine stops an answer at its
ceiling (`finish_reason: length`), coai-mcp now refuses it — with content or without — and says so: the ceiling, the
tokens generated, how much content arrived, and the reasoning effort the request carried, with what to change (set it
to `none`, or raise the ceiling). A cut fragment used to be written as the answer and parsed as a review; its tokens
are still counted.

## Server 0.52.0 — 2026-10-13

**Changed: the *Split with the strongest model* order follows the subagent model tiers.** With the switch on, a first
plan round now orders three tiers instead of "Fable splits, Opus implements": the strongest model splits the plan into
epics after asking the question consultant what matters and where (a plan split straight into stories is covered too)
and writes the spec of the cornerstone stories — at most 2·E/5 rounded up — and of any security work; the
implementation model splits each epic into stories, one stories document per epic, writes the test scenarios and the
briefs, and runs every review; a new third model, the coder, writes the code, the fixes and the tests and runs the
search scouts (1.5·N rounded up). The caller writes code itself only for one file and at most 50 changed lines, passes
models by alias, falls back from the strongest to the implementation model on a spend limit and says so, and names
models and counts in its summary. Claude Code is told Fable, Opus and Sonnet; Codex, Gemini and other clients are told
generic words and never another vendor's model. `COAI_COMMAND_MODELS` rows may carry `coder`; a row without it keeps
the shipped one. The opening words the bench reads are unchanged.

## Extension 0.72.0 — 2026-10-13

**Changed: *Split with the strongest model* follows the subagent model tiers.** The order now names THREE of the
calling assistant's models, as the operator's policy of 2026-10-13 does: the strongest (Fable for Claude Code) splits
the plan into epics — after asking the question consultant what matters and where — and writes the spec of the
cornerstone stories (at most 2·E/5 rounded up for E epics) and of any security work; the briefs-and-review model (Opus)
splits each epic into stories, one stories document per epic, writes the test scenarios and briefs, and runs every
review; the new code-and-search model (Sonnet) writes the code, fixes and tests and runs the search scouts (1.5·N
rounded up). The assistant writes code itself only for one file and at most 50 changed lines, passes models by alias,
falls back from Fable to Opus on a spend limit and says so, and names models and counts in its summary. Each caller row
under the switch has a third picker, **Code and search**; Codex, Gemini and other clients still ship with no names and
are told generic words. A coai-mcp older than 0.52.0 still gives the two-model order and ignores the new picker, and the panel says so.
Help in all five languages. The server's half is coai-mcp 0.52.0.

## Server 0.51.0 — 2026-10-13

**Fixed: a spent Kimi balance is named as one, not as a crash.** Kimi's `429 … insufficient balance` is now read as a
spent allowance: the review is launched once, not retried, and the vendor's words are the reason you see.

**Added, not yet switched on: the ground for Mistral Vibe and Kimi Code as reviewers.** Nothing you can pick yet — the
runtimes themselves come in the next release — but two pieces they stand on ship now:

- a **sanitised copy of the tree under review**, with no project configuration in it at any depth (`.git`, `.vibe`,
  `.agents/skills`, `.kimi-code`, `AGENTS.md`). It refuses rather than follows any link — a Unix symlink to a folder and
  a dangling link included — refuses names Windows would read as another file, and stops at a size, file-count and time
  ceiling with the number it met. A file another program holds open for writing is still copied. Reads from it are
  checked against the opened file itself, so a link or a swapped folder slipped in between the check and the read is
  refused on Windows, Linux and macOS.
- **`coai-mcp --ask-acp`**, a one-shot bridge to Kimi Code over its Agent Client Protocol: every write Kimi asks for is
  refused, files are served only from inside the working folder (never instruction files such as `AGENTS.md`), and the
  agent's whole process tree is ended with the turn. Run live against Kimi Code 2.1.1: the read inside the folder was
  served, the write and the read outside it were refused.

**Changed: every child process starts in one place.** The Kimi bridge used its own process start; it now goes through
the same launcher as every reviewer, with the same environment rule.

## Server 0.50.0 — 2026-10-12

**Changed: a question row whose model is gone is refused in the extension's words.** The server now says
*"<id> is no longer ticked question consultant (or was removed) — pick another model"* where it used to talk about a
vendor that is neither a reviewer row nor a runtime, and a row with no model is refused with *"this row has no model to
run on — pick one"* — no server sentence shows `''` any more.

**Fixed: no mode creates a data folder you named that is missing.** With `COAI_DATA_DIR` naming a folder that is
confirmed absent, every mode that writes there — `--check-consultant`, `--check-model`, `--collect-bugs`,
`--pairs-keep`, `--pairs-decide`, `--upload-pairs`, `--requeue-refused`, `--probe-api` (before anything is sent),
`--consultants` — stops with one sentence naming the folder and exit 74, whoever started it. Started by an MCP client,
the server answers the protocol but refuses every tool with that folder and "restore it, then restart the MCP server",
and writes nothing: no log file, run marker, sweep or survey. A folder the disk will not describe (a sleeping share, a
refused read) is never treated as missing; the default location and a side folder inside an existing one are still
made when first needed. Every mode is classified by a test, so a new one is checked before it ships.

## Extension 0.71.0 — 2026-10-12

**Changed: the Security lane names its reviewers.** A pair's Reviewer list now reads like the question consultant's: a
model by its card's name with its id beside it (*GPT-6-Astra (chat-preset-…)*), *(switched off)* for one that is off,
and *(stranded)* for a pick the list no longer holds. A pair whose model was removed from Models says the server drops
that pair until you pick another reviewer; a pair that names no reviewer shows *no reviewer — pick one* instead of an
empty entry, and a warning that names nobody is gone. The ticks on the prompt cards use the same names, and an
*Offered:* line with **Change on Models** sits above the pairs. Help in all five languages.

**Fixed: nothing creates a data folder you named that is missing — the MCP server included.** With `COAI_DATA_DIR`
naming a folder that is not there, the extension already created nothing; now the server does not either. **Check** on
the Consultant tab and on Models is not started (it says the folder is missing and that nothing was sent); the server's
own actions that write — collecting bugs, deciding and uploading pairs, the checks, the consultants survey started
from a terminal, probing an API key (before anything
is sent) — stop at once, name the folder and exit 74; closing a consultation by hand and removing a review tree were
measured and make nothing there; and an MCP client that starts the server gets one that answers but refuses every tool with that folder's name:
restore it, then restart the MCP server. A folder the disk will not describe (a sleeping share, a refused read) is never
treated as missing, the default location is still created the first time it is needed, and so is a side folder inside
a folder that exists. Help in all five languages. The server's half is coai-mcp 0.50.0.

## Extension 0.70.0 — 2026-10-12

**New: the Team server's rounds per vendor, on the Team server tab.** For an admin, each vendor row now shows how many
distinct review rounds the Team server ran over the last 5 hours, 24 hours and 7 days, beside the runs that carried no
round (from older clients), retries, repairs, follow-ups, cancellations, and jobs the server ended because their caller
could no longer wait. A Team server too old to count says *count unavailable*, never zero. Help in all five languages.

**New: when a vendor's quota comes back.** After a vendor refused with a stated reset, the Spending tab's Rounds block
and the vendor's model card say *quota out — resets in 89 h (Wed 04:49)*, for as long as that refusal is the row's
latest line and the instant is still ahead. The Team server catalog says when its first parked account comes back,
without naming any account.

## Server 0.49.0 — 2026-10-12

**Every launch of a round carries the round's identity, and a spent budget is never sent.** Each review round now gets
a random id when it starts, kept on the round in `coai.db` (schema step 21, `round_key`) and in the session file, and
every launch of that round sends it to the Team server with its attempt (`first`, `retry`, `repair`, `followUp`) and
the seconds left on its own deadline, so the server can count rounds and stop a job whose caller has already given up.
A repair or a retry now advertises, and waits on, the time it really has left rather than the budget it was built with,
and a launch whose time is already spent is not submitted at all. When the Team server ends a job because its caller
could no longer wait, `--ask-remote` exits with its own code (79) and the reason, and the rate-limit ladder does not
retry it. The request stays contract 2: the new fields are optional, and an older server ignores them.

**A stated reset is read, recorded and never waited out.** When a vendor refuses with a stated reset (agy's
`Resets in 88h49m9s`), the refusal's ledger line now carries the instant as `resetsUtc`, for reviews, consultations,
consultant checks and question rows alike, read by the same parser the Team server uses. The rate-limit ladder no
longer waits and launches again into a reset that lies beyond the reviewer's remaining time; a short reset inside it is
still waited out. A job queued on the Team server behind accounts that are all parked or signed out now says why while
it waits.

## Server 0.48.0 — 2026-10-11

**The usage ledger tells the truth: one line per paid launch, how each ended, and what it ran with.** `usage.jsonl`
now gets a line for every launch a review paid for — a repair, a follow-up, a rate-limit retry, a requeued Team-server
attempt — joined by a shared `turn` id and named by `attempt`. The lines are split only where they add up to the turn
exactly, so no total moves, except one: a repair that exited non-zero after billing was counted twice and is now
counted once. A launch cancelled under it is said as cancelled, before a timeout, and a Team-server job carries the
cause it ended by (`withdrawn`, `abandoned`, `backstop`, `queueExpired`, `hostStopped`). Each line names the CLI and its
version, the effort and tier and where each came from, the job, the slot by its name (never an email), and an effort
or tier the vendor ignored or dropped. Probes are lines of kind `probe`, and a vendor's reason is kept up to 4 000
characters, redacted. Every new field is trailing and has a default, so older lines still read.

## Extension 0.69.0 — 2026-10-11

**Changed: a reviewer's CLI path belongs to the side that saved it.** A CLI path saved in a Windows window (say
`C:\tools\codex.cmd`) no longer replaces the path a WSL window runs (`/usr/local/bin/codex`): each catalog row now keeps
one value per side (`executablePathBySide`, beside the `executablePath` older versions read), every launch on a side
runs that side's value, and an emptied field means "look the CLI up on PATH" on that side. Every coai-mcp version still
receives one path per row, this side's. *Export settings* leaves the per-side values out, like the CLI path itself. The
other side's path has a field of its own (below). **One limit while two versions
of the extension are in use** (a WSL remote installs its own copy, which can lag): an older copy reads only the one
shared path — the one the side that saved last left there — and when it saves, it drops the per-side values, so the
other side looks its CLI up on PATH until you set it again. A window of this version notices that once per start:
it says a previously saved value of that CLI path is missing, names it, and offers **Restore**, which puts it back only
when you press it — never on its own, never into a model that was removed or replaced, and never over a path saved
since. Update the extension on both sides. Help in all five languages.

**New: two path fields once both sides are known.** When a Windows side and a WSL / Linux side have both been seen (or
**Path fields per side** is *Always two*), a Models card shows two CLI-path fields: this side's first, labelled *This
side — Windows* (or *This side — WSL / Linux (WSL: Ubuntu)*), then the other side's in a box of its own whose title names
that side and the day it was last seen — *Used by the server on that side. This window does not check it.* It is typed
as text (there is no browsing: this window cannot see that disk) and saved only as that side's value; a path spelled for
this side's own system is refused beside the box, never in a pop-up. The question consultant's folders are listed in
three groups — this side's (with *Add a folder…*), the other side's (type one in, then press Enter; only a path this
window would call the other side's is taken, and a typed `//server/share/…` goes to *Both sides / unclear*) and *Both
sides / unclear* (a `//server/share`, a relative name) — and
the watched data folders on *Setup › MCP server* in the same groups; that place also shows the other side's data
directory, read-only: change it from a window on that side. While a previously saved CLI path is missing, **Restore**
sits beside the field as well as in the notice. *Always one* keeps one field everywhere. With **Separate settings for each
side** on, the other side's CLI path and folder box are not shown — this side's settings are its own, which that side
never reads — and *This side keeps its own settings — set the other side's value from a window on that side.* stands in
their place. A shared CLI path spelled for this side's system is not shown as the other side's: that box stays empty,
with a note that the other side looks its CLI up on PATH. Nothing of the other side is ever checked on the disk from
this window.

**The Claude model probe is in the ledger too.** The extension's Claude model probe writes its usage to
`probe-usage.jsonl`, read beside `usage.jsonl`, so its launches are no longer missing from what was spent.

## Server 0.47.0 — 2026-10-11

**A folder of this side that is not found is named by setting, value and kind.** `--providers` answers a new
`settingProblems` list (key, kind, value, sentence) for each question-consultant folder it refuses as missing or
unreadable, so the extension says it once, by name, instead of a generic *server did not understand a setting*.

**A read never creates a missing data folder.** The modes the extension runs only to read — `--bugs-json`,
`--pairs-json`, `--real-method`, `--file-at`, `--tree-at`, `--providers` and the new `--round-counts` — leave a
data folder that is not there absent, and answer as for an empty one; a database the disk will not describe is an
I/O failure (exit 74), never an empty answer.

**New: `--round-counts [--now <UTC instant>]`.** How many distinct review rounds each vendor row ran over the
trailing 5 hours, 24 hours and 7 days, by stage, with reviewers per round — read from `coai.db`, for the
extension's Spending tab and Models cards. Schema step 20 records each reviewer's model, so rounds can be counted per model.

## Extension 0.68.0 — 2026-10-11

**New: Settings › Setup › This side lists the sides this profile has been used on.** VS Code shares your settings between
a Windows window and a WSL window on the same machine, and until now nothing recorded that both were in use. Every
window now notes its side once a day — Windows, or WSL / Linux for a WSL distro or a remote host — and *This side* lists
them with the day each was last seen and a **Forget** button for a side you no longer use; a side not seen for 90 days
is forgotten on its own. The record stays on this machine (it is not synced to others). A local window now names
itself by its operating system (*This side is Windows*) instead of "this machine". A new setting, **Path fields per
side** (`coai.pathFieldsPerSide`: *Automatic*, *Always two*, *Always one*), decides whether a path setting gets a
Windows field and a WSL / Linux field — Automatic once both sides have been seen; the page says what it decides today
and why. It is yours rather than a side's, so every window reads the same value, and *Export settings* never carries
it. The second field itself comes in a following release; until then the list and the switch are recorded and shown.
Help in all five languages.

**A folder or a CLI path of this side that is not found now is said once, marked bright, and counted.** A
question-consultant folder, a reviewer's CLI path or a watched data folder of this operating system that is gone — the
drive not mounted, the folder deleted — used to be a generic *server did not understand a setting* toast, or nothing.
Now the extension asks the disk itself, with a deadline and one probe per path, and says it once per window with
**Open in Settings** (*not found now*, never *deleted*: a sleeping share reads the same); the Settings page marks the
value in red with the word *missing* and `aria-invalid`, and the tab that holds it counts them after its label (● 1). A
path the disk could not answer for is drawn in the warning tone and never counted. coai-mcp names the same folders by
key, value and kind in `--providers` (`settingProblems`, from this release pair), so the generic toast no longer repeats
a sentence the notice already says, and the page takes the server's word for the folders it judges. **A data folder you
named that does not exist is red at every start, and nothing creates it** — not the notice, not the server's settings
file, not a chat or a ledger, not coai-mcp when the panel only reads from it (the Bugz pairs, the providers check), and
not the consultants survey, which is not run until the folder is there — not even when the folder goes away between a
check and a write: what this window would have written is held in its memory and listed on Notifications, and the
writes resume within seconds of the folder being made or the drive mounted, with no setting to change. The default
folder is never red and is still created when first needed.

**New: every round is counted — on the Spending tab and on each Models card.** The Spending tab now opens with a
**Rounds** block: per vendor row and per model, how many review rounds ran in the last 5 hours, 24 hours and 7 days
and at which stage, with the consultations, questions and chats beside them as recorded turns. Each Models card gets
one line — `7 days: 214 rounds · 31 consult turns · 5 h: 12`. Every ledger line is now priced at the model that
answered it (cached input at the cached rate), and a total that holds a line with no known price says it is a lower
bound. A count or a ledger that cannot be read says *unavailable* with the reason — never a 0. The counts are read at
most once a minute, sooner when a round, a consultation or a question ends. Help in all five languages.

## Server 0.46.0 — 2026-10-10

**A reviewer's CLI path written for the other operating system no longer takes that reviewer out.** VS Code shares
your settings between a WSL window and a Windows one, so a reviewer row's CLI path written on one side (a Windows
`C:\…\codex.cmd`, or a WSL `/usr/local/bin/codex`) reached the other side's coai-mcp, which probed it as a file there,
found nothing and reported the CLI as not found — that reviewer dropped out of every round on that side. Now:
- A path spelled for the other OS that does not exist here is skipped: coai-mcp looks the CLI up on `PATH` by its
  runtime's name instead, and says once in its log (Information) that it did — never a notice, never a refusal.
- A path that DOES exist here is still used. On Windows a root-relative `/Program Files/nodejs/node.exe` is a real
  path: it runs from the system drive (`C:\Program Files\nodejs\node.exe`). When the disk cannot tell, the path is kept.
- Rows that share one CLI path ask the disk once.
- The extension already sends this side's value (extension 0.67.0); this is the same rule for a settings file an older
  extension wrote.

## Extension 0.67.0 — 2026-10-10

**New: a Team server tab, for that server's admins.** On *Review rounds*, an admin of a Team server now sees who on the
team spent its subscriptions: per person and per vendor — launches, tokens, an approximate list price (`~$`, worked out
from public prices, never a bill), when each person with a current session was last seen (to the hour; someone who
spent without one shows a dash there), who signed in without running anything, and a 30-day chart of launches per day. The tab appears only for a server whose admin list names you, asks that server only while
the tab is in front, and forgets everything it showed the moment you are signed out or are no longer an admin. Against
a Team server older than 0.11.0 it shows what that server can say and names the version for the rest — never a zero.
It counts *launches*, not rounds, until a round carries an id of its own.

**Removed: "Show the whole company" on the spending tab.** It did nothing on the *Review rounds* page — its press was
dropped before it reached anything. The company view is the Team server tab now.

**Fixed: a Team server's figures on Review rounds refresh with the sidebar closed.** They were fetched only when the
sidebar drew itself, so with it closed they never changed, and pressing a window did not ask the server again. The page
now asks for itself, once a minute while it is open and at once on a window press.

**Fixed: Consultants › Question consultant says what it offers, and what a removed model means.** Under **Who
answers** a quiet line now says "Offered: the models ticked question consultant on Models.", with **Change on
Models** beside it — the Model pickers list only those. A row whose model was removed from Models said "'' is not a
runtime the question consultant can launch for 'disk'"; it now names the model and says it is no longer ticked
question consultant (or was removed), and to pick another model.

**Consultants › Consultant says when a ticked model is not being asked.** Ticking **consultant** on a Models card
offers the model to every caller; each caller still asks its shipped pair until you pick the model under **Claude Code
asks** (or another caller). That stays the rule, and now the page says it: under a caller still on its shipped pair, a
quiet line names the ticked models it is not asking — "GPT-6-Astra is ticked consultant on Models, but Claude Code still
asks the shipped pair — pick it here to use it."

**Fixed: the Consultants tabs name a model the way its Models card does.** A model migrated from a chat preset showed
up as its raw id — "Used by: chat-preset-mtwtqr0p-3", and the same id in the question consultant's Model picker —
while its card is called "GPT-6-Astra". The "Used by" line above every feature tab, the consultant and question
consultant pickers and the "not ticked" note now say "GPT-6-Astra (chat-preset-mtwtqr0p-3)"; a model with no name of its
own keeps its id.

**Fixed: a Models card that cannot be switched off or removed now says why on the card.** The only model switched on
for plan or code review keeps its switch, its ✕ and that stage's tick refused, and the reason was only a tooltip, so the
card looked broken. A quiet line under the card's head now reads, for example, "Locked: the only model switched on for
plan and code review — switch on or add another model that reviews plans and code first." Screen readers read the same
line from the switch, the ✕ and the tick.

**Fixed: a question-consultant folder from the other side is no longer an error.** VS Code shares your settings
between a WSL window and a Windows one, so a folder added in WSL (`/home/you/git`) was read on Windows too, and the
server greeted every Windows start with "is not a directory on this machine". A folder written for the other OS that
does not exist here is now skipped on this side without a word, and the Settings page says it is the other side's; a
disk row with no folder of this machine is inactive here. A hand-written folder that starts at the root of a drive
(`/work` on Windows) now means the system drive on both the page and the server (needs coai-mcp with this fix).

**Fixed: every path in the settings now follows that rule, not only the question consultant's folders.** A reviewer's
CLI path written in a Windows window (`C:\…\codex.cmd`) and read in WSL — or a WSL path read on Windows — is the other
side's: this side looks the CLI up on `PATH` instead of probing a file that is not there, the Models card says so
quietly under the box, and coai-mcp skips it too in a settings file an older extension wrote. A path that does exist
here is still used — on Windows `/Program Files/nodejs/node.exe` runs from the system drive. The same goes for a
consultant's, a question row's and a saved chat model's CLI path. *Questions from another installation* no longer
refuses a WSL folder in a Windows window, nor reads a `\\wsl.localhost\…` folder as a relative name in WSL: each is listed
as the other side's and skipped. A shared data directory written for the other OS is not used here; this side falls to
its next choice and Setup › MCP server says why. **Export config** no longer carries the question consultant's folders
— they are folders of the machine that wrote them — and an older export that has them leaves yours as they are.

**Fixed: every Models card shows its catalog price.** A model used only as a consultant, a question consultant or for
the chat showed a dash where the published lists price it, and an `api` model on a reviewer's model showed the
reviewer's rate instead of its own endpoint's. Each card now shows the price of its own model on its own endpoint.

**Settings uses the width of a wide editor.** Reviews (Stages, Roles & prompts, Prompts per round, The gate, Commands),
Security lane and Chat lay their cards out in two columns when the editor is wide and in one when it is narrow — the
way Models already did, at the same width. On Roles & prompts each role keeps the whole width and its prompts sit side
by side. Limits, Consultants and Setup are unchanged. The models on Chat no longer carry a stray top line borrowed from
the Models cards.

## Team server 0.11.0 — 2026-10-10

**Who signed in, for admins.** `GET /api/people` answers an admin with each person who holds an unexpired session in
an allowed domain — email, display name and when they were last seen, to the hour — and nothing else: no token, no
expiry. Anyone who is not an admin is refused with the same sentence as the company spending view.

**Spending per model, and per day.** `/api/usage` names each model under its vendor, and the company view adds the last
30 days, day by day, every vendor on every day. A vendor is reported in one spelling everywhere.

**Sessions are swept every hour — and only the provably dead ones.** An expired session file used to stay until the
server restarted. An hourly sweep removes it now, and keeps any file it could not read this time: deleting on a read
that merely failed can sign out somebody who is still working, and a test that hammers sign-ins, renewals and sweeps
together showed exactly that happening to the old logic. A session file with no email is refused rather than failing
the people list.

## Server 0.45.1 — 2026-10-10

**The vault key never travels on a command line.** coai read your vendor keys with `creds config <key>`, so the
CredsForDevs config key sat in a process's command line — readable by every user inside WSL and by every process of
your user on Windows. Now:
- coai asks the `creds` CLI for its `--help` first, and only a CLI that says it takes the key on stdin
  (`config-key-stdin`) is started — as `creds config -`, with the key written to its stdin. Neither launch inherits
  `COAI_CREDS_KEY` from coai's own environment.
- **Needs the `creds` CLI 0.3.1 or later.** An older one is refused with "update the creds CLI" — it is never given
  the key — and every vendor that needs a vault key is unavailable until it is updated; keyless vendors keep working.
  `providers` says which. A CLI whose `--help` hangs, fails or is cancelled says that instead.
- Update the CLI from CredsForDevs (*Install `creds` (terminal CLI)…*), then restart your MCP client: the vault is read
  once per server start.
- A config key that was ever passed on a command line could have been seen by another process — rotate it in
  CredsForDevs (*Revoke Code Access…*, then *Enable Code Access…*) and put the new one in the panel.

**A question-consultant folder of the other OS is skipped, not refused.** VS Code shares settings between a WSL window
and a Windows one, so a folder added on one side reached the server on the other, and every start there failed with
"is not a directory on this machine". A folder written for the other OS that does not exist here is now skipped on this
side; one that exists but cannot be read is still refused by name. On Windows a root-relative folder (`/work`) means
the system drive.

## Extension 0.66.0 — 2026-10-10

**Fixed: the first start after an update in place no longer shows an error.** When VS Code updated the extension before
it had started, moving your models into the catalog could meet settings the window had not loaded yet and showed
*"Moving the models in your settings into the catalog stopped part way"*. Nothing was written then, and nothing is now:
the move waits for the window to load them and tries once more — on the next settings change, or ten seconds later. If
the window still has not loaded them, a warning says so once, with **Reload Window**.

**The CLAUDE.md snippet's feature half is the shared rule, and says what the server does (snippet v16).**
The feature-review instructions in the pasted block now come from the conventions rule
`coai-feature-gate.md` (v3) instead of this product's own copy (v2). v2 still described a reopen the
server refuses: v3 says one round is the budget, a second runs only on a reviewer failure, a `blocking`
finding or the person's request, and `again: true` with a different `baseRef` starts a fresh review. It
also asks for `callerModel` and never a secret in `lessons`.
- A paste carrying `coai-feature v2` is reported as older on the feature gate — copy the snippet again.
- A repository that mounts the conventions is now checked for all five rule files. A mount pinned before
  the feature rule existed is told the feature gate is missing; move its pin.
- The consultant half moved to v4 with the same conventions release (snippet v15): a cadence consultation
  counts only after `close_consult` records its outcome.

**The CLAUDE.md snippet gains a sixth half: ask the consultants before the person (snippet v17).** The
pasted block now carries the conventions rule `coai-question-consultant.md` (`coai-question` v1): before
any question reaches you — in every phase, the planning questions the server would let through included —
the AI sends it to `ask_consultants`, and asks you only what their answers did not settle, plus what is
yours to decide whatever they say (an action outside the working copy such as an issue or a pull request
in another owner's repository or a publication, a change to your machine, a pure preference), with the
consultants' answers and its own recommendation beside each question. The server's phase rule is
unchanged; the rule only raises the bar above it.
- A paste without the `coai-question` marker is reported as older — copy the snippet again.
- A repository that mounts the conventions is now checked for six rule files. A mount pinned before this
  rule is told the question consultant is missing; move its pin (the panel still says to replace the
  pasted block — a known gap).

## Extension 0.65.0 — 2026-10-09

**One Settings page, and it opens on Models.** The gear opens a single page with six tabs: **Models** — every model this
side can use, added once with **＋ Add a model**, one card each, ticked for what it is used for (reviews plans, code,
documents, features; security lane, consultant, question consultant, chat, Bugz ranking) — then **Reviews** (Stages,
Roles & prompts, Prompts per round, The gate, Commands, Limits), **Consultants** (Consultant, Question consultant),
**Security lane**, **Chat** and **Setup** (Vendor keys, Team servers, MCP server, This side).
- A consultant, a question-consultant row, a security pair, the chat and Bugz each pick a model on Models instead of
  holding a copy of its settings. A feature's place says which models are ticked for it, with **Change on Models**.
- The roles editor is **Reviews › Roles & prompts**, the gate's commands are **Reviews › Commands**, and the chat's
  prompt presets are on **Chat**. **Edit roles…** and **Edit commands…** jump there.
- A link to an old tab (`coai.openSettings('gate')`, a keybinding, a notification) opens the place that holds it now.

**Removed: the old Settings page and the preview switch.** The Reviewers tab and its cards, **Add a reviewer**, the
Review roles, Gate commands and Chat presets tabs, **Chat other AIs**, and `coai.settingsPreview` with **Try the new
Settings page** / **Use the current page** are gone.
- Three palette commands are kept for one more release as redirects: **Edit review roles**, **Edit the gate's
  commands** and **Edit chat presets** open the Settings page at Reviews › Roles & prompts, Reviews › Commands and Chat.

**Chat names a saved model it cannot run.** A model preset saved before presets carried their own vendor is named on
Chat, with what to do: add it again on Models, ticked chat — and where the old row is kept (`coai.chatModelPresets`),
since no page edits it any more. The Chat presets tab named them; now Chat does. A chat with no model chosen now says to pick one
on the **Chat** tab of Settings or tick one Chat on Models.

**What a migrated install sees.** On first start the extension moves every model you defined into the catalog — your
reviewers, your consultant and question-consultant models, and your saved chat models — and Settings opens on Models with
all of them there, each ticked for what it did before. Rounds run the same models as before. **ConnectOtherAIs: Restore
settings from before the catalog** puts the old settings back. Going back to an older extension is not a way back: it
will not overwrite the settings file this one stamped, so its edits never reach coai-mcp — the way back is this version.

**The help says the page as it is**, in all five languages: every place is named `Tab › Sub-tab` with the page's own
labels, and a test fails if an article or a tooltip names a control the page no longer draws.

**Also in 0.65.0.**
- **Per-model fast mode** on a Models card — Off by default, On, or as the CLI is set; codex 0.110–0.130 are never sent
  the standard tier they refuse.
- **An api row can stream its answer**, switched per row on its Models card.
- **A fresh install starts with seven useful phrases** in the Phrases section.
- **A Bugz key is filed under the server that issued it**, and the sidebar reads and writes this side's settings.
- **Add a model** accepts a model a consultant picked at its own endpoint (it was refused as another caller's).

## Server 0.45.0 — 2026-10-09

**An Antigravity consultant cannot write inside the folders it is given.** `--mode plan` does not stop agy from
writing: agy 1.3.1 created a file inside its `--add-dir` root, on Windows and in WSL
(`research/RESULTS_agy_searches_through_coai.md` §3). Every agy launch coai starts — a review, a consultation, a
question row — now carries two blocks, because each one alone fails open in a case that was measured:
- an agent, `coai-reader`, whose only tool is `view_file`, started with `--agent coai-reader`;
- a `PreToolUse` hook that allows `view_file` and denies every other tool. Its handler is coai-mcp itself
  (`coai-mcp --agy-hook`); a tool call it cannot read is denied.
- Both live in a folder coai owns in your own application-data folder (`coai-agy/`), owner-only on Linux and macOS.
  agy runs from there and reaches your checkout through `--add-dir`. Your own agy settings are not touched.
- If that folder cannot be prepared, agy is not started, and the consultation says which folder to make writable.
- Measured live through the product on the branch build (`research/RESULTS_agy_write_block.md`): 0 of 3 writes on
  each side, and reads still work, 3 of 3 on each side.

**An Antigravity consultant can list and search the checkout.** In `--mode plan` agy can only open a file by its
exact path, so a question about the disk often got "run this command yourself". Now agy asks coai with a short
`coai-lookup` block — `list <folder>` or `search "<text>" in <folder>` (a literal, not a regex) — and coai answers in
the same agy conversation, up to 3 times per answer, for question rows and inside one `consult` call.
- The lookup stays inside the granted folders. It never shows `.git`, dependency or build folders, lock files,
  credential-like names or binaries; results are redacted, and every cap is named in the result.
- A turn is billed once. Measured through the product: a question row answered 3 of 3 on Windows and 3 of 3 in WSL,
  and found the right file in WSL 3 of 3 (1 of 3 before).

## Server 0.44.2 — 2026-10-07

**codex 0.110–0.130 are never told the standard tier they refuse.** Since 0.44.0 every codex launch whose row's fast
mode is Off — the default — carried `-c service_tier=default`. codex 0.110.0 through 0.130.0 refuse that value when
they load their config (`Error loading config.toml: unknown variant \`default\`, expected \`fast\` or \`flex\``), so on
those releases every codex review, consultation and question row failed before it sent anything. Measured on eleven
releases (`research/RESULTS_codex_service_tier_versions_2026-10-07.md`): 0.107.0 and older ignore the key, 0.131.0 and
newer accept it.
- Every launch path now asks the installed codex its version first (`codex --version`, 10 s ceiling, never cached) and
  sends an Off row no tier on a release in that range. Every other release is told exactly what it was told before.
- An answer that names two releases (a wrapper's banner before the CLI's own line) counts as unknown, and is sent what
  was always sent.
- If the refusal is met anyway, it is named with its cure: update codex to 0.131 or newer, or set the row's fast mode
  to "As the CLI is set" — which then runs on whatever tier your codex config asks for.
- `providers` says beside such a row that its release cannot be told the standard tier.
- The refusing range is data (`shared/feature-availability.json`, the codex `fastMode` row), checked by both halves.

## Server 0.44.1 — 2026-10-07

**An idle server reads nothing, and `initialize` is answered at once.** Every minute each `coai-mcp` swept its
escalation cards and, for every card, read every session file before it asked whether the card was even due — about
750 MB of JSON per minute on a data folder of 435 sessions and 54 cards. An "idle" server kept a core 20–40 % busy, and
the same sweeps ran before the server answered `initialize`, so a start took 10–60 s and a client with a 30 s budget
killed it and started another one. The defect is older than 0.43.0; Windows 0.41.1 had it too.
- The sweep now asks which cards are due first, and reads what the sessions hold once per sweep, only when a card is
  due. A session file that cannot be read keeps every due card for that sweep.
- The server answers `initialize` before it reads the vault or builds its services; tools wait for the start without
  holding a thread. A failed start still ends as a recorded crash.
- The consultants check runs once per window for all servers on one data folder, not once per server.
- Two new settings: `COAI_SWEEP_SECONDS` (60; 10–3600) and `COAI_CONSULTANTS_REUSE_SECONDS` (300; 30–86400).
- Measured on the same copy of a real data folder (`research/RESULTS_idle_cpu_and_slow_start.md`): Windows `initialize`
  24–28 s → 0.09–0.51 s, idle CPU 23–25 % → 0.07–0.10 % of a core; WSL `initialize` 9–16 s → 1.6–2.0 s, idle CPU
  18–36 % → about 0.5 %.

## Server 0.44.0 — 2026-10-07

**A silent antigravity question row is continued once, as a consultation is.** An antigravity `question-disk` row reaches
for a shell command first; headless agy denies it and the turn ends empty, so the row failed with "the consultant exited
cleanly but answered nothing". The row now gets one more turn in the same conversation, told that the shell will not
come.
- On Windows it then answered 6 times of 6. The answers are weak: agy cannot list a folder in this mode, so it names a
  command for you to run.
- In WSL it did not: in 3 runs of 3 the model then tried to read files outside the row's folders (the shell history),
  agy refused, and the row still failed. Its reason now names the refused read instead of "answered nothing".
- No second turn runs after a watched folder changed.
- Each turn is one line in the usage log, with the full usage (cached tokens included). A turn cut short is written
  `interrupted`.

**Fast mode is a setting of each model row, and Off is the default.** Unless a row says `on` or `cli`, a codex reviewer
or consultant is launched with `-c service_tier=default`, and a claude Opus row with `--settings {"fastMode":false}`.
This includes rows written before the setting existed, so a CLI config that asks for the fast tier is overridden.
Extension 0.64.0 cannot set the field; the control comes with the next extension release (new Settings page).

**The server half of the model catalog (epics 1–4).**
- A row runs by its runtime, never by its id: a `claude-2` row on the claude runtime probes `claude`. A row with a
  runtime this build does not know is refused by name; it used to be run as codex on your own account.
- `coai-mcp --features` lists what this build accepts: `bugzRuntime`, `apiStream`, `consultantRow`, `fastMode`. The
  extension sends a new field only to a build that lists it, so an older extension keeps working unchanged.
- A reviewer is told it has the checkout only when it can read one. API, local and Team server reviewers get the change
  in their prompt and nothing else.
- Bugz ranks by the row's runtime (`--collect-bugs --runtime`).
- A consultant and a question row can carry their whole catalog row (key, price, api settings, timeout, CLI effort,
  system prompt). A question row's system prompt is added to its prompt and removed from what the model says back.

**API rows can stream their answer** (`--ask-api --stream on`), switched per row on the new Settings page. A stream is
read event by event within the same limits; a cut stream exits 69, an error inside a 200 exits 70, and the usage line is
printed first however the stream ended. Rows that do not ask for it are read as before.

## Extension 0.64.0 — 2026-10-04

**Settings → Security lane reads at a glance.** With Server 0.43.0:
- The tag legend is two columns.
- Every prompt is a card with its name in a larger font and a badge: green `default`, orange `edited` (with
  **Restore default**) and purple `custom`.
- `redteam-general` comes first and is only on or off.
- Each preset's conditions fold away into two columns under a one-line summary, and a fold you open stays open when the
  page repaints.
- **+ New custom prompt** asks for a `redteam-` name, creates `prompts/<name>.md` in your data directory and opens it. It
  is also an entry in each pair's Prompt list. The card says when the text is missing, and **Remove custom prompt**
  keeps the file on disk.
- **+ Add reviewer / prompt pair** and **Remove pair** are buttons. When nothing can be added, the reason is shown beside
  the button.

**A general you added by hand with conditions** shows a warning and a **Clear stored conditions** button, because an
older server still runs it only when those conditions match. On a 0.41 or 0.42 server, general runs on every change,
documentation included.

**Untouched shipped prompts are no longer written into settings.json.** A later change to a shipped preset therefore
reaches you. What is sent to the server is unchanged.

## Server 0.43.0 — 2026-10-04

**`redteam-general` is a shipped security prompt that runs on every code change.** It used to be a custom prompt
outside the twelve presets. It is now the first entry of the security catalogue and a kind of its own: it is only on or
off.
- Paired with a reviewer, it is due on every committed change that touches a code file.
- A change of prose (`.md`, `.markdown`, `.rst`) or of withheld files only is now a plain skip. A hand-registered
  general used to run on documentation-only changes too.
- It has no conditions. Triggers stored on it from before are ignored, and the lane says so once.
- A hand-registered general with no triggers keeps working as it did.

**`coai-mcp --security-prompt-text --ids a,b`** prints how this server reads each security prompt override file:
`none`, `blank`, `placeholder`, `oversized`, `unreadable` or `written`. It exists so that the extension's Security lane
tab and the server can be checked to read the same file the same way. A request naming no prompt is refused with exit
code 65.

## Extension 0.63.0 — 2026-10-04

**Settings → Consultant says whether each consultant can run.** With Server 0.42.1 every row shows:
- its CLI, version and sign-in, and what the consultant cannot do on this platform;
- its last failure, with what to do about it;
- **Check** — one real, paid turn that proves the consultant answers and stays confined (it asks before it spends);
- for an antigravity consultant on WSL, a `permissions.allow` rule to copy into agy's settings — coai never writes
  them.

A window that also watches a WSL data directory shows that side's rows as well. The tab reads and polls only while it
is open on screen, and with an older server it says the server is too old.

**Export config no longer exports a setting you left at its default.** Whether a value equals its default was decided by
comparing the two with their keys sorted by your machine's language rules, and those rules treat some different keys as
the same — `é` typed as one character and as `e` plus an accent. The same value could then compare as different from
itself. Keys are now compared in one fixed order, the same on every machine.

## Server 0.42.1 — 2026-10-04

**The first release of everything in 0.42.0**, which was never published: its Windows builds failed in one test whose
fixture — a directory the runner's own account is denied — cannot be set up on the release workflow's Windows
runners. That test now skips there and says why. Nothing else changed; see 0.42.0 below for what this release
brings.

## Server 0.42.0 — 2026-10-03

**A consultant answers, or says why it did not.** An antigravity consultant used to answer nothing: headless agy
refuses a shell command, and the turn ended with no text and no reason. Now:
- a turn whose command was refused is continued once on the same conversation, told to read the files instead
  (billed as both launches);
- every failed consultation names one of fourteen reasons — quota, rate limited, CLI not found, command denied,
  timeout and the rest — with what to do, keeps its transcript, and does not spend the call budget when the vendor
  failed;
- a claude consultant can only Read, Glob and Grep, with `--restricted` where the installed CLI has it (claude
  2.1.197 has not, and is launched without it rather than refused);
- `coai-mcp --consultants` reports each consultant's CLI, sign-in, confinement and known limitations on this
  platform, and `coai-mcp --check-consultant` runs one real, paid turn to prove the consultant answers.

The consultations table gains the failure columns (schema step 19). A database written by a preview build of this
change still opens.

## Server 0.41.1 — 2026-10-03

**`ask_human` is for the gate's own question.** A round's `call_human` notice and an AI's own "A or B?" question
used to be one shape, so the sidebar showed the AI's question as "A review is waiting on you", offered the gate's
three decisions for it, and `status` then reported the press as the gate's decision. Now:
- a question the gate is holding still becomes a card in VS Code, marked as a question, and waits for you;
- an AI's own question outside the gate does not: `ask_human` answers `ask_in_conversation` at once, and the AI asks
  you in its chat;
- a production-risk question outside the gate runs the question consultants first and hands their answers back
  with that instruction;
- `status` reports the gate's own answer, and a sentence typed after a pressed decision can no longer hide it;
- `ask_human` stops when the call is cancelled.

**The security lane's code is held to the family's complexity bound.** Twenty of its methods were split so that
none exceeds a cyclomatic complexity of 4, and a build check now fails any that grows past it. Nothing it does
changed: 178 characterization tests pinned every refusal, ordering and text before the split.

## Extension 0.62.1 — 2026-10-03

**Only the gate's own questions reach VS Code.** An AI's own question — "A or B?" — used to arrive in the sidebar
as "A review is waiting on you", and **Answer…** offered the gate's three decisions for it. With Server 0.41.1 such
a question is asked in the AI's chat instead and never becomes a card. A card now says which kind it is:
- a question asked while the gate is holding offers the box for your own words first, then the decisions;
- a `call_human` notice offers the three decisions only — nobody is waiting on it for words;
- a card from an older server keeps the previous behaviour.

**Show review rounds → Questions** names two new outcomes: a question that was asked in the AI's conversation, and
a production-risk question whose consultants were asked first. The help (in all five languages), the tooltips of the
question consultant's mode and wait, and the README say the same.

## Extension 0.62.0 — 2026-10-03

**The question consultant, in the panel.** Server 0.41.0 lets a stuck AI ask several models before it asks you;
this release gives that a home:
- **Settings → Question consultant.** Add up to six rows, each a model from the same list the Consultant offers
  and one prompt. Pick the folders a disk row may read, the mode (*off*, *remind*, *require*) and the limits.
  The three shipped prompts can be edited in place and restored. A prompt a runtime cannot run is greyed out
  with the reason. A row that can read this machine needs your tick before it can be switched on.
- **Active questions** heads the sidebar, where "A review is waiting on you" used to be. While the consultants
  work, each model shows its status and time. When the question reaches you, their answers are folded under
  its card. **Answer…** now offers a box for your own words first, so an AI's question can be answered in
  words, not only with a review decision.
- **Show review rounds → Questions.** One row per question put to the consultants, with its outcome, cost and
  time. Expand it to see each model's answer, or why it gave none.

**A malformed `coai.securityLane` no longer breaks the Settings page.** A value with a wrong member (one from a
cloned repository's `.vscode/settings.json`, say) used to stop the page rendering or draw a stray switch onto
it. Now the lane stays off, the Security lane tab names the bad part, and saving never overwrites what you wrote.

**Every page that does slow work now says so.** The progress bar that 0.61.0 put on the panel and the Settings tab now
appears on the other pages too, wherever an action takes longer than half a second:
- **Review rounds:** every action, each of which reads the rounds database.
- **Review bugs:** Keep, Drop, and every button that opens something.
- **Who holds a key:** every trip to the bugs server.
- **Review roles** and **Gate commands:** adding, removing, restoring or switching something.

Typing never shows it. Pages that already say they are working (the chat, Notifications, a chat being restored) keep
their own indicator.

**A role's stage takes effect at once.** Picking a stage for a review role used to wait 300 ms as if it were being
typed, and the role stayed drawn under its old stage until something else redrew the page. It now applies
immediately and moves to its new place.

## Server 0.41.0 — 2026-10-03

**A reviewer on another endpoint with no model is left out of the round, and says why.** A codex reviewer row
with a base URL (OpenRouter, or any OpenAI-compatible endpoint) and no model ran the Codex CLI with no `-m`. The
CLI then sent its own default model id to that endpoint, which does not serve it, so every review on the row
failed there, and the failure read as the endpoint's. Now `providers` and the round mark that row *cannot review*,
with a sentence naming the row and its endpoint. Pick a model with ≡ on the reviewer's card. A row with no key is
still told about the key first. A plain codex row with no model still runs on the CLI's own default.

**A stuck agent can ask several models at once before it asks you.** `ask_consultants` is the twelfth tool. Each
row you configure pairs a model with one of three shipped prompts (it may read the folders you allow, search the
web, or neither) and runs under its own time limit. Every answer comes back separately and marked as advice. In
front of `ask_human`, after a plan's `proceed`, the first two batches of questions still reach you. The third is
refused and points the agent at `ask_consultants`, unless no consultant is configured. A question flagged as a
production risk reaches you at once, and the consultants answer beside it. A question waits 15 minutes for you
(was 30). After that it is marked *expired*: it leaves the open set but stays in the log, and is cleaned up after
seven days.

**Optional security reviewers in code and feature rounds.** `COAI_SECURITY_LANE` pairs existing reviewer rows with
twelve `redteam-*` review prompts, each run only when the diff shows its signals. It is off by default. When it is
on, its findings join the ordinary reviewers', which must still answer.

**A port that is already taken no longer crashes the server.** `coai-server` and `coai-bugs` exit with code 75 and
one line on stderr naming the port, instead of an unhandled-exception dump and a Windows error report.

## Extension 0.61.2 — 2026-10-03

**⟳ updates Codex with Codex's own command.** For a Codex reviewer, the update button now opens a terminal with
`codex update` (from Codex 0.126.0), the same way it already used `claude update` and `agy update`. A Codex older than
0.126.0, or one whose version could not be read, still gets the npm installer, which works on every version. The help
page described this wrongly in all five languages, saying no CLI here could update itself; it now names each CLI's
own update.

## Extension 0.61.1 — 2026-10-02

**Typing into a box no longer counts as the panel working.** Some panel actions ask you something first: adding a
reviewer or a Team server, a custom model, closing a consultation, the bugs key, moving the data folder. Each opens an
input box, a list to pick from, a file dialog or a question. While that box is open, the progress bar from 0.61.0 no
longer runs, and the control you pressed is no longer marked busy. Once you answer, the bar comes back only if the
work still takes longer than half a second. Time spent before the box opened still counts; time you spend typing or
deciding does not.

## Extension 0.61.0 — 2026-10-02

**A long list can be searched.** Any dropdown in the panel or the Settings tab with fifteen or more choices — the two
hundred models an OpenRouter reviewer lists after ≡, for one — now has a search box above it. Type part of a name and
the list narrows to what matches, names that start with what you typed first, then names where a part does. Several
words must all match. Enter picks the first match, Escape puts the whole list back, ↓ moves into the list, and the
search and the cursor survive the panel redrawing itself. The model you have chosen stays in the list while you search.

**An action that takes time says so.** A setting you changed, a prompt you chose or a button you pressed that the
extension has not finished within half a second now shows a thin progress bar at the top of the panel and marks the
control you used, until the work and the redraw it causes are done. A quick change shows nothing at all. The bar
carries over when the panel redraws itself mid-action, and is gone when nothing is running. While a command waits on
you in an input box, the bar shows too.

**A reviewer on another endpoint with no model says so.** Its empty choice now reads *"no model yet — press ≡ and pick
one this endpoint lists"* instead of *"the CLI's default"*: with no model, the Codex CLI sends its own model name, which
OpenRouter and its like do not serve. **Vendor keys** now names every reviewer that needs a key from the vault,
including a switched-off one (by the key name it reads), and no longer asks a local engine for a key.

## Extension 0.60.2 — 2026-10-01

**A reviewer on someone else's endpoint offers that endpoint's models.** A reviewer pointed at OpenRouter, or at any
other OpenAI-compatible base URL, used to list the models the Codex CLI keeps for OpenAI, captioned *"models the Codex
CLI has cached for this machine"*. Those are names that endpoint refuses, so there was nothing on the list you could
use. Such a card now shows its saved model, and a **≡** button beside the card's other buttons asks the endpoint itself
which models your key can call, using the key in your vault, and fills the list with them. It asks only when you press
it, says when it asked, and says why when the endpoint refuses. The same reviewer no longer offers OpenAI's names in
the chat, in a new chat preset or as a consultant either. Hosted `api` reviewers get the same ≡ instead of a command
to run in a terminal.

## Server 0.40.5 — 2026-10-01

**The CredsForDevs config key you enter in the panel is used now.** The panel saves that key in the settings
file it shares with the server, but the server only looked for it in its own environment, where the panel never
puts it. So the vault was never read: `providers` answered *no COAI_CREDS_KEY configured* however often the
server was restarted, and every reviewer that needs a key from the vault (an OpenAI-compatible endpoint such as
OpenRouter or DeepSeek, or an `api` row) was badged **cannot review** and left out of every round. The server now
reads the key from the settings file, as it does every other setting. A `COAI_CREDS_KEY` in your MCP client's own
`env` block still takes precedence. The model probe behind *Add a reviewer* reads the key the same way.

## Server 0.40.4 — 2026-09-30

**A Claude CLI reviewer that fails now says why.** The Claude CLI puts its failure reason in the JSON it writes
to stdout, not on stderr. Until now a round showed only `exit 1 (the CLI said nothing on stderr)`, which is how a
spent monthly limit looked. The round now quotes the CLI's own reason and its HTTP status, for example
`exit 1: You've hit your monthly spend limit. Switch to another model to continue. (HTTP 429)`.

## Extension 0.60.1 — 2026-09-29

**The MCP server tab is one and a half times the size, not twice.** At twice the size it read far larger
than the tabs beside it; it is now halfway between them and the size 0.60.0 gave it.

## Extension 0.60.0 — 2026-09-29

**Every page now has the text size and the text brightness.** The two ± pairs beside a page's title — one
for the size, one for the tone, brighter or dimmer and warmer — are now on every ConnectOtherAIs page that
opens as a tab: the Settings tab, Gate commands, Notifications, Review rounds and Who holds a key had
neither, and Chat presets, Phrases and Review roles had only the size. A press on any page changes the
text on every page that is open, and a page that redraws keeps what you chose.

**In the Settings tab every line follows the size.** Its small print — the notes under a setting, the
badges, the `?` circles — used to stay put while the headings grew. It follows the size control now. At
the default size the sidebar's text is exactly the size it was.

**The MCP server tab's text is twice the size.** It is the tab you read rather than set, and the Settings tab
has the room.

**Gate commands and Review roles look like Chat presets.** Both sit in the same centred column, and
Gate commands' boxes are drawn in the theme's colours instead of white, with each command in a card of
its own.

**Active rounds is three sections.** The sidebar shows **Active gates** — the rounds running now —,
**Active consultations** — the consultations being had — and **Consultation cadence**, a line per plan
saying how many of its epics are closed and whether the consultation it owes was taken.

**A review that is waiting on you reads as a list.** When a round could not be reviewed, its card in the
sidebar is laid out: what happened, one line for each reviewer that failed and what it said — a vendor's
raw error shown as its message — and the question on its own line.

**Review roles opens at the text size you chose.** It opened at the theme's size and caught up only when
the size was pushed to it afterwards.

## Extension 0.59.0 · Server 0.40.3 — 2026-09-29

**Settings have a tab of their own.** The sidebar now shows only what is happening now: a question waiting
on you, **Notifications**, **Active rounds** (the rounds and the consultations running this minute),
**Phrases** and **Bugz**. Everything you set up once is in a **Settings** editor tab. Open it with the gear
beside the help button in the panel's title bar, or with **ConnectOtherAIs: Settings** in the command
palette. It has one tab each
for Reviewers, Chat other AIs, Consultant, Prompts per round, The gate, Limits, Vendor keys, Team servers,
This side and MCP server, with exactly the controls those sections had, saved exactly where they were saved
before. There is one Settings tab per window, so pressing the gear again brings it back, and until the
window is reloaded it reopens on the tab you last had. The tabs answer the keyboard: Left and Right move along the strip and Home and End go
to its ends. Like every title-bar button in VS Code, the gear shows while the panel is hovered or focused.

**An answer the panel was waiting for now appears when it arrives.** The server's *cannot review* verdict,
a CLI update, a model list or a price that came in after the panel was first drawn stayed off the screen
until something unrelated redrew it. It is shown as soon as it lands.

**Opening a section no longer reloads the sidebar a few seconds later.** That reload used to drop the
scroll position and close any dropdown you had open.

**A refused setting on an API reviewer's card no longer freezes the panel.** After one, every later change
in the panel waited until the window was reloaded.

**Two smaller fixes.** The sidebar could come back blank after VS Code re-created it, and a late clean-up
of a replaced view could lose the caret in the box you were typing in.

**The help is current again, in all five languages.** Every article was checked against what the extension
shows. There are four new ones (Team servers, the rounds log, the review bugs page and who holds a key) and
one for the Settings tab, and every sentence that sent you to a section that moved now names its tab.

**coai-mcp's messages name the place they send you.** They say `ConnectOtherAIs > Team servers`,
`> Consultant` or `> MCP server` instead of "the panel's … section", which is true of this extension and of
an older one. The old wording "the Server section" had been wrong since that section became MCP server.

## Extension 0.58.0 · Server 0.40.2 — 2026-09-28

*Server 0.40.0 and 0.40.1 were tagged and never shipped, and 0.40.2 carries exactly the same code. 0.40.0's
release was cut before this note had landed, so the release guard stopped it with nothing built. 0.40.1's
two Windows builds passed their tests and then ran out of the build's 15-minute limit, now 30, before they
could upload.*

**A fourth review: the whole feature, once, before it is released.** When a plan of three or more epics
is finished, the AI can now ask for a review of all of it together — whether what shipped is what the plan
asked for, and whether the epics fit where they meet — instead of the feature only ever having been
reviewed one epic at a time. Each reviewer's card has a fourth switch, *reviews features*, and it starts
**off**: nobody reviews a feature until you tick them. The switch is off, with the reason beside it, on a
Team-server reviewer (Team servers do not run feature reviews yet) and when the coai-mcp you have installed
is too old for it — the card says which version it needs. Your tick is kept out of the settings such a
server reads, while the reviewer goes on reviewing plans and code.

**A feature review that did not run says so.** On the Review rounds page a round coai-mcp skipped — nobody
ticked, the stage switched off, or a plan too small — is shown as *skipped — did not block*, and opening it
shows why. It no longer looks like a review that happened. Document and feature reviews are named in words
rather than as `DocumentReview` and `FeatureReview`.

**The CLAUDE.md snippet is v14 — copy it again.** It has a fifth half that tells the AI when to ask for the
feature review, what to send, and that a skipped one does not block the release. A repository that only
mounts the shared rules is not told it lacks this half — the review tool's own description carries it
there. An extension older than this one reads a v14 copy as newer and tells you to keep it.

**The feature half says where to run the review from, and no longer tells the AI to name a head.** The
review always reads the commit the checkout is on. A development build of this half (v13) told the AI to
pass a `head` — `origin/main` included — which the tool did not take, so a review started from a checkout
of something else came back clean for the wrong code. The half now says to run it from the checkout that
holds the finished feature, and coai-mcp refuses a `head` that is not that checkout's, naming both commits.

**A submodule the feature moved is no longer reported as deleted.** The feature review's outline named a
submodule changed in the range as "deleted at head", so reviewers were told a repository had deleted, say,
its own shared rules. It now names it as a submodule at the commit it points to, and does not read it.

**A change to one of the two reviewers the extension ships with now reaches coai-mcp.** While Codex and
Antigravity were your only reviewers, unticking *reviews plans* or *reviews code*, answering *reviews
documents*, or setting a CLI path on either of them showed on the card and never reached the server, which
went on with the defaults. It does now.

**Your own role can be put in the feature stage** from the roles page's *Stage* list. Help explains all of
it in the five languages.

**The API keys in your vault are reviewers you can add.** *Add a reviewer* now lists, after everything else,
one entry per key name in coai's vault entry, marked with a `!` because it is an API key — `!grok`, `!qwen`.
Choosing one adds an API reviewer that uses that key: the endpoint is filled in for `grok` (xAI) and `qwen`
(the Model Studio Token Plan) and asked for otherwise, and the models come from the endpoint's own list. A
key already in use is still offered, so one key can review with two models. The key itself never reaches
the extension — only its name. When the vault cannot be read, the list says why instead of showing nothing.

**What an API reviewer cost is in the log.** An API reviewer's row carries its price per million tokens —
input, cached input and output — and coai-mcp works out what each reviewer cost, cached tokens at the cached
rate and xAI's long-context rate past 200K tokens. The rounds log, the server's log and `status` show it; a
row with no price says *no price set*, never $0. The prices come from the same public lists the panel already
used, now asking the vendor's own list first when the reviewer talks to that vendor directly (xAI's price for
Grok on api.x.ai, not a reseller's), reading cached rates, and finding `qwen3.8-max`, which used to show no
price at all. A rate you type still wins. The card of an API reviewer has a third box for the cached rate.

**coai-mcp finds the vault where CredsForDevs installs it.** The CredsForDevs extension keeps its `creds` CLI
in its own folder rather than on PATH, so coai-mcp reported "the creds CLI is not installed" and no API
reviewer got a key. It now looks there after PATH.

**A wrong xAI key is reported as a wrong key.** xAI answers a bad key with HTTP 400, which read as a broken
request; it now says the API refused the key and points at the vault entry.

**A reviewer stopped before its vendor answered is not shown as free.** A reviewer killed at its time limit,
stopped with the round, whose connection to an API dropped, or whose API answer said nothing about its usage used to be written down as zero tokens — which
the rounds log then priced as $0. It now says *usage not captured*: in the rounds log, where a round total
that leaves such a reviewer out is marked as a floor, in coai-mcp's log and in `status`.

**An API reviewer's thinking, effort and time limit are set on its card.** Once coai-mcp reports what the
reviewer's model accepts, the card shows *thinking* — only where the vendor can switch reasoning off; otherwise
it says it cannot — *effort*, a list of exactly the levels that vendor takes with the calibrated one marked, and
*max review time (minutes)*. Each starts on what calibration settled for that model. Picking the default saves
nothing, so the reviewer follows the next calibration; a value you change has its own *reset to calibrated
default*. A setting coai-mcp refuses shows its reason on the card, and the card says what the reviewer will
actually run with. This needs coai-mcp 0.40.0: an older one ignores these settings, so the card hides them and
says so, and they are kept out of the settings it reads.

If you go back to an older extension, it keeps your reviewers but forgets their *reviews features* ticks — and
an API reviewer's thinking, effort and time limit — the next time it saves them; set them again after updating.

## Extension 0.57.0 · Server 0.39.0 — 2026-09-26

**An idle consultation closes on time.** *Close an idle consultation after, minutes* held for a follow-up but not for the consultation itself, which went on reading *open* in the sidebar until coai-mcp next started. The server now checks every minute while it runs. Each of the three consultant limits has a test that fails without it, for every kind it applies to.

**Every consultation says what kind it is** — `stuck`, `cadence` or `risk`. It shows on its sidebar card, in its own *Kind* column in *Consultations*, in the title of *How did this consultation end?*, in `status`, and in the server's log lines.

**Every consultant setting has a `?`.** That covers the switch, each caller's vendor, endpoint and CLI path, the three caps, the prompt, and the three cadence numbers. The caps say which kinds they apply to: turns and the idle close apply to every consultation; calls per session counts only the stuck ones. The switch is now *Let an AI consult another vendor*, because it also switches off the consultations the cadence orders.

**Reading a checkbox's help no longer flips it.** The `?` sat inside the checkbox's label, and a click anywhere inside a label toggles its box. So reading what *Work autonomously*, *Split the plan into epics and stories*, *Split with the strongest model…*, *Stop the local reviewer…*, *Separate settings for each side* or a reviewer's *reviews plans* / *reviews documents* does also switched it. The `?` now sits beside the label, on the same line.

## Extension 0.56.3 — 2026-09-26

**The chat's button says what a press will do.** *Re-ask · model* — ask the other model the same thing —
is what an empty box means; with a question in the box the press sends it, and the button now says
*Send*. It used to stay *Re-ask* after the box was cleared with ✕ and a new question typed into it.

## Extension 0.56.2 — 2026-09-26

**The consultation line names its branch as a branch.** The sidebar line under *Active rounds* ended with the bare branch name, so `…consultation for epics 4-6: due epic-1` read as one phrase; it now ends `· branch epic-1`.

**A setting that VS Code refuses no longer freezes the panel — and it really goes back.** In 0.56.1 a
refused switch made the sidebar stop responding until the window was reloaded, and did not put the box back
either. Now a refused switch, dropdown or prompt pick returns to what is really stored — a provider, a model,
what happens when the rounds run out — and the panel carries on. What you type into a text box is still
never reset.

## Extension 0.56.1 — 2026-09-26

**A setting that did not save no longer looks saved.** When VS Code refuses a switch — typically right after
the extension updated and before the window was reloaded — the panel's box goes back to what is really stored
instead of staying ticked. *Stop the local reviewer when the cloud reviewers found almost nothing* now says it
takes effect from the next round: a round already running keeps the setting it started with.

## Extension 0.56.0 · Server 0.38.0 — 2026-09-26

**coai-mcp's review trees can be kept somewhere else.** `COAI_REVIEW_ROOT`, set to an absolute path, is
where coai-mcp keeps the checkouts it makes for reviewing a pair; the test suite uses it so it never reads
the trees on your machine (issue #544). Nothing changes when it is not set.

**The consultant is asked on a cadence, not only when an AI admits it is stuck.** After a plan is split into
epics, every group of three owes one consultation before its first code round — is the group right, where is
it weak, what did it forget — and from five epics the assistant is asked which epics and stories carry the most
risk; each one it names gets a consultation of its own. The order is in every review reply with the `consult`
call written out. *Consultation cadence* in the **Consultant** section sets the numbers and the mode: *Remind*
(the default) orders and refuses nothing, *Require* holds the group's first code round until its consultation
is closed with an outcome, *Off* is as before. A consultant that cannot be reached never jams the work. A plan
of more than fourteen epics is refused — split it in two.

**The CLAUDE.md snippet is v12 — copy it again.** Its consultant half is now a shared rule, read from the
conventions like the other three, and it carries the seventh trigger: a review reply that orders a
consultation on a cadence. A repository that only mounts the rules and pasted nothing is no longer told it
is behind on halves it has.

**Active rounds says where each plan stands** — `PLAN_x.md · epics closed 4/14 · consultation for epics 4-6:
due` — and **the Consultations tab says what each one was for** in a new *For* column.

## Extension 0.55.0 · Server 0.37.0 — 2026-09-25

**Today, Week, Month, Year or All — on three more tabs.** On the Review rounds page, *Conversations*,
*Consultations* and *What it keeps missing* now have the period switch *What each AI has used* has, plus
**All**, opening on Today. *What it keeps missing* is counted by coai-mcp over the period and needs
coai-mcp 0.37.0; an older one says so and shows all time.

## Extension 0.54.0 · Server 0.36.0 — 2026-09-25

**The Consultations tab no longer has to be scrolled through.** On the Review rounds page each long *What
was stuck* and *What was advised* is folded: its first line shows, and a click opens the rest. A fold you
opened stays open while a live consultation updates the table.

**A prompt button works on text you pasted or typed** (issue #538). Putting your own text into a chat's box and
pressing a prompt button — *Explain*, *What would you answer?* — used to leave the box alone with a notice.
The question now goes on top and your text, whole, becomes what it is about; pressing another prompt button
swaps just the question. A model button still leaves a box you wrote in alone.

**A code block in a chat answer wraps** (issue #537). A reply prompt or any other code the model proposes
no longer runs off the right edge and has to be scrolled sideways: its lines wrap, keeping their indentation,
and a long path or URL breaks rather than holding the block open. *Copy block* still copies the lines exactly
as written. Tables keep scrolling inside their own box.

## Extension 0.53.1 · Server 0.35.0 — 2026-09-25

**No more "never finished" rows for servers that were simply closed** (issue #514). A coai-mcp stopped
by its client with a signal now ends cleanly instead of being reported, on the next start, as a run that
died. And a reviewer or a consultant no longer starts your MCP servers — Claude reviewers were each starting
a coai-mcp of their own, and Codex reviewers every server in `config.toml`. Needs coai-mcp 0.35.0.

**A Team-server Antigravity reviewer answers after an auto-denied command** (issue #515). When `agy` on the
Team server tried a shell command that headless mode denied, its turn ended empty and the review was lost. The
server now continues that same conversation once, told the command will not come, and returns its answer —
what a local Antigravity reviewer already did. Needs the next Team server release.

## Extension 0.53.0 · Server 0.34.0 — 2026-09-24

**The Bugz diffs are numbered, and no longer striped** (issue #488). Every line of a Before and After
carries its number — a skeleton from its method's first line, the real code as its file is numbered — and
the blank row that followed every line is gone. A copy of the code still carries the code alone. The
*CoAI: choose* button now sits next to the method's name.

**A chat's cost and its Re-ask button keep up** (issue #492). The spending line beside the picker now
changes as turns are paid for, and the *Re-ask* caption — and re-asking with an empty box — follows the
model you switch to. Both used to keep what they showed when the tab opened.

**CoAI: choose on every bug** (issue #487). Each row of the Bugz review page has a *CoAI: choose* button beside
its method. It puts that pair into a chat — Where, Why, Fix, Complexity, Before, After and your comment, the
words you are still typing included — and sends nothing: you choose the model and the question in the chat.
Each bug gets its own conversation, named after its method; pressing it again brings that conversation back
without touching what you had started writing there.

**The local reviewer can stop when the cloud reviewers found almost nothing** (issue #485). A new switch in
*The gate*: once every cloud reviewer of a round has answered and they found at most one remark between them,
the local reviewer finishes the launch it is on and starts no more — the round lists what it did not start and
why, and the server log says so. A cloud reviewer that failed keeps the local one running. Off unless you turn
it on; needs coai-mcp 0.34.0.

**A Gemini reviewer that wanted to run a command now answers anyway** (issue #504). An Antigravity
(`agy`) reviewer that decided to run a shell command — a `git diff`, a line of Python — had it refused,
because a reviewer runs unattended and nobody can approve it, and then ended with nothing: the round
recorded "the vendor returned an empty answer". It is now asked again in the same conversation, told the
command will not come, and answers from what it has. On a Team server this still happens (#515).

## Extension 0.52.0 · Server 0.33.0 — 2026-09-24

**The split is sized honestly, gated once per epic — or once for the whole task — and written down**
(issue #131). *Split the plan into epics and stories* used to call nearly every plan "epics" (it
measured files and "areas" that every plan has) and told the assistant to run the code gate after
EVERY story, which cost a new branch and two rounds per story. It now sizes a plan from its build
steps and its length — build it as it stands, 3-5 stories, or 2-3, 3-4 or 4-5 epics of stories, never
more — and a new choice under the switch says how often the work comes back: **one gate per epic**
(each epic on its own branch on top of the last, one plan round, one code round, one commit) or **one
gate for the whole task**. What every round ordered, and the size it measured, is now in the rounds
database and shown as **Orders given** when you open a round in the log. Needs coai-mcp 0.33.0 or
later; the panel says so while an older one is installed.

**The split order names the calling assistant's own models, and you choose them** (issue #117). The
third switch in *The gate* used to tell every assistant to split with Fable and implement on Opus —
including a Codex session, which has neither. It is called **Split with the strongest model** now,
and under it each kind of assistant — Claude Code, Codex, Gemini, another client — has two pickers:
the *strongest* model (the split itself and the risky stories) and the *implementation* model.
Claude Code keeps Fable and Opus unless you change them, word for word the order it got before; an
assistant you have not chosen for is told to use its own strongest model, never another vendor's.
Needs coai-mcp 0.33.0 or later — an older server names Fable and Opus to everybody, and the panel says
so beside the pickers once you have changed one.

**A local chat can open, write and run things on your computer — when you tick Agent mode** (issue
#289). Asking a chat to translate a *file* used to fail: every local model was launched to answer from
the text alone, in an empty folder, and codex's own sandbox does not start on some Windows machines.
Beside the model picker there is now an **Agent mode** box, offered for a local model in a conversation
that has a workspace folder. Ticking it asks you first, then restarts the model with full access to the
computer — Claude with `bypassPermissions`, codex outside its sandbox, agy out of plan mode — starting in
the conversation's workspace, with twenty minutes a turn instead of three. The conversation carries
across, the choice is saved with it, and every new conversation starts with the box off. A Team-server
model never gets it: switching to one turns agent mode off and says so.

**Back from a chat to where it came from** (issue #314). *Go to conversation* took a Claude Code tab to
its coai chat; now the chat goes back too. Right-click inside a conversation — or press the same
`Ctrl+Alt+G` (`Cmd+Alt+G`) while it is the tab you are in — and **CoAI: back to where this chat came
from** brings forward the Claude Code tab or the editor it was opened from. After a window reload, when
that tab is a new one, it opens the Claude Code session the conversation recorded, or its file; a
conversation that recorded neither says so.

**A role is not switched on without a question to ask** (issue #338). A role you add on **Edit roles**
starts switched off, because it has nothing to ask until you write its prompt; switching it on before
then says so, by the role's name. A role that is switched on but cannot be asked — its text erased, say
— is marked on the page, and a round that skips it now names it by the name you gave it, not only by
its id.

**A chat's error no longer runs into its Try again button** (issue #346). The button sits to the right of
the red box instead of inside it, and a long error — a path, a web address, a vendor's multi-line
message — wraps inside the box instead of running out of it.

**A consultation is no longer withheld for what another worktree wrote into git's shared settings** (issue
#376). In a linked worktree, the consultant's "the working tree changed" check also watched git metadata
every worktree of the repository shares — so another checkout switching branch, a `push -u`, or the
editor recording a merge base withheld the advice although the consultant, read-only, had written
nothing. That bookkeeping is ignored now; a setting that can run code or send a push elsewhere is still
caught, and a change to shared metadata says it is shared.

**An abandoned Team-server review is cancelled even when a scanner is looking at its claim** (issue
#462). When a Team-server reviewer's process is killed, the coai-mcp that started it reads the small
claim file the reviewer left and asks the Team server to cancel the job. A virus scanner or indexer
opening that file at the same moment made it read as empty, so no cancel was sent and the job ran on
until the Team server's own deadline. The read now waits out that moment.

**Export config and Import config** (issue #467). The panel's ⋯ menu writes everything you changed
into one JSON file — every setting whose value differs from its default, and the text of every prompt you
wrote — and reads such a file back after one confirmation that counts what it will apply, says how many
prompt texts replace text you already have, and names everything it will not apply with its reason. A
secret, the data directory, which side of the machine a window is, per-side overrides and every CLI path
never travel; a reviewer imported keeps the CLI path this machine already has for it. A write that fails
partway puts back everything the import had changed.

**The gate's commands have a page** (issue #467). *The gate* → **Edit commands…** shows every sentence the
gate's orders are made of, with the words the server keeps before each, and lets you write your own in
their place — *Restore the shipped text* brings the original back. Below them you add commands of your
own: a title, the rounds they are given in, a switch that turns on only once a command has text, and
the text itself. Needs coai-mcp 0.33.0; the page says when the installed one is older.

**The gate's orders can be reworded, and you can add your own** (issue #467). Every sentence the
gate's commands are made of now ships as a small text file, and writing `<dataDir>/prompts/<name>.md`
rewords it for your rounds — deleting the file puts the shipped words back. The words an order is
recognised by stay fixed, so a reworded order still counts as given. Commands you add yourself
(`COAI_COMMANDS`) are handed to the calling AI after the built-in ones, in plan rounds, code rounds or
both; one switched on without any text is left out and the reply says which file to write. With nothing
changed, every order is exactly what it was.

## Server 0.32.0 — 2026-09-23

**The server now says when it died.** A `coai-mcp` that was killed — the window closed hard, the
machine lost power, the process ran out of memory — used to leave nothing behind, and the
notifications page simply stopped hearing from it. Every run now keeps a small heartbeat file in
`runs/` in the data directory, and the next server to start writes the run that went silent without
finishing onto the page as an **unclean exit**, naming its machine, its process and when it was last
alive. A run that is merely paused on this machine — under a debugger, say — is not mistaken for a
dead one, and several servers starting at once on one shared folder record each death once between
them.

**A crash is written down, and its secrets are not.** An error the server did not expect used to be
printed by .NET itself, unredacted, into the log your MCP client keeps — a vendor key or a bearer
token in the message went there in clear. It is now logged with credentials taken out, recorded on
the page as a **crash** with the error's type, and the server exits with code 70. The same is true of
an error before the server's log even exists, such as an unusable `COAI_DATA_SIDE`.

**Every server notice says which run wrote it**, so a failure, a refusal and the death that followed
can be read together.

`runs/` stays behind when you move the data directory: it describes the servers running now, and a
copied heartbeat would be read at the new location as a death that did not happen.

## Extension 0.51.0 · Server 0.31.0 — 2026-09-23

**A pair on the Review bugs page can carry what you think of it, and the words travel with it.** Each
pair has a comment box, up to 1 000 characters, and the page says beside it that the words leave this
machine — a comment is public by decision, so it goes to the ingest server with its pair, is stored
beside it in quarantine and carried into the corpus when the pair is promoted. Nothing is lost to a
closed window: every keystroke reaches the panel, the words are written on a pause or when you leave
the box, and a panel closed inside that pause writes what it was holding before it goes. Once a pair
has been sent its box turns read-only and says so — and when the pair landed and its words did not,
it says that too, in the server's own sentence. `coai-mcp` writes a decision and its words together
through the new `--pairs-decide`, and sends a commented pair on `POST /ingest/commented`, a route an
older ingest server does not have: an old server refuses the pair outright rather than keeping it and
dropping the words in silence. A `coai-mcp` too old for comments is named as such, and your words stay
in their box.

**The review page itself grew up.** It opens collapsed and can be sized; it colours its code with VS
Code's own grammars and marks what differs the way git does; a row says where it came from, what the
reviewers said, and how complex it is; *Real code* reads one pair's method back out of git,
un-anonymised (`--real-method`), and `--file-at` reads its whole file at the commit the reviewers read.
A commit can be checked out in a window of its own, where the gate cannot reach it, and given back one
at a time — never with work in it. A press says it is working, and every ending replaces that. The
extension can send, and a send is something the database remembers. The **Users** tab shows who holds
a key, with the one button that ends it.

**Notifications go through one funnel now.** All 127 call sites are routed; the panel says how many
there were, and the page says what they were. The server's own complaints, which used to be dropped on
the floor, arrive on the same line as the extension's. Every refusal and every reviewer failure is
written down once, and a credential that reaches a notice leaves with its secret taken out — one word
list, embedded into both halves, and neither starts without it.

**Chat and the consultant.** A question waits its turn and taking it back cancels it; the composer is
live while an answer is running. A consultation ends with an outcome (`close_consult`, the tenth tool),
and its tokens have a price. The gate says at the tool when to call the consultant, and the consultant
has to prove its case — it takes no orders from what it is shown.

**`COAI_DATA_SIDE` partitions the settings file and the logs as well** as the database, so two
installations sharing one NAS no longer overwrite each other's settings (see Server 0.30.0 for how an
existing file is adopted).

## Server 0.30.0 — 2026-09-18

**`COAI_DATA_SIDE` now partitions the settings file and the logs, which it should have been doing
all along.** It partitioned `coai.db`, `sessions/` and the tokens under `<root>/<side>/` and left
`settings.json` and `logs/` in `<root>/` — so two installations sharing one NAS, which is the
whole reason a side exists, shared one settings file and **overwrote each other in silence**, and
the extension’s `settings.lock` was contended between two machines.

The cause was a second resolver: `SettingsFile.DataDirFrom` was a bare `COAI_DATA_DIR` read with no
side and no trim, while `PanelSettings.ResolveDataDir` applied both and refused an unusable side
name loudly. A whitespace `COAI_DATA_DIR` was a configured directory to one and an unset one to the
other. There is one rule now, and it is a CALL rather than a copy — copying the logic would have
committed the same defect a second time. **The logs move as a consequence**, because `Program.cs`
composes the log root from that same function; leaving them shared would have meant adding an
exception. Historical logs stay in `<root>/logs/`: the side of an old run cannot be recovered from
its name.

**Nothing is lost on upgrade.** An installation already partitioned has its configuration in
`<root>/settings.json`, and a side with no file of its own adopts it: the root file is never
removed, so the second side to start still finds it; the copy is published by a rename that does
NOT overwrite, so two sides racing on a NAS end with the winner’s file rather than
last-writer-wins; and a root file that does not parse is named and left alone. The adoption happens
on the READ, because `--providers` can be the first thing that ever runs — in the startup path it
would report defaults for a machine whose configuration exists. Whatever it did, or refused to do,
is now said out loud: to the log on a normal start, and to stderr in the one-shot modes, whose
stdout carries the answer a caller parses.

**`--real-method` reads one pair’s method back out of git, un-anonymised, with its class.** The
collector computes the real text at both commits and throws it away — nothing stores it and
nothing should — so the review page’s *Real code* toggle gets a one-shot mode that re-runs the
same locate over the same two commits and answers on stdout, writing nothing. A view, never a
payload: real source never reaches the record whose contract is the proof that no real source
leaves this machine. The two sides are independent, so a head commit pruned since still leaves the
after side readable. Every way the repository can have changed is a REASON on the document rather
than an exit code — `commit_unreachable`, `file_not_in_commit`, `symbol_not_resolved`,
`symbol_ambiguous`, `symbol_gone` — and a bad `--id` is 65, never 64, because 64 is how the panel
detects a server too old for a mode.

## Server 0.29.0 — 2026-09-18

**A consultation can END now, and say how it went.** Nine tools and not one of them closed a
consultation: it sat at `open` until a sweep took it, and `ConsultationStatuses.Closed` already
existed but only a spent budget or an idle timeout ever reached it. `Reason` beside it answers why
a consultation STOPPED, not whether it WORKED — so one that did its job and one that was useless
ended identically.

`close_consult` is the tenth tool, and `Outcome` is the second question, kept apart from the status
for exactly that reason. `ConsultationClosing` decides who may answer it: `lapsed` is the server’s
own word and not a verdict, a verdict is immutable once written while an absent one may still be
filled, and a FAILED consultation takes none. The close records how it ended **under the same lock
a turn takes** — a close that read the record outside it could overwrite an answer being written at
that moment. Both automatic paths now write `lapsed` through one `Lapse`, so the sweep and the
spent budget cannot disagree about the word.

**And the panel can reach it.** The extension never speaks MCP to this binary; it drives one-shot
modes selected from `args[0]` before any transport opens, the same door `--log`, `--findings-many`
and `--providers` use. So the close control on a consultation card reaches the server through
`--close-consult` or through nothing at all. That door is the PERSON’s and is deliberately not
subject to the caller check: it runs on their own machine against their own data directory.

A consultation’s tokens have a price attached now, and the cost column is wired — it was read by a
page that nothing ever filled.

**The review page can be read.** A `coai-bugs` pair says where it came from, what the reviewers
said about it and how complex it is. The care in that story is the boundary it does not cross:
`Pairs()` and `Sendable()` selected the same nine columns into the same record, and the upload
reads that record — so widening it would have routed reasons, fixes and real paths through the
type that leaves this machine. There is a page-facing `ReviewPair` instead, read by column NAME
through a helper extracted from `BugsQuery` rather than copied, while `Sendable()` still reads by
ordinal and is byte-identical. The extension can SEND a pair, and a send is something the database
remembers; a lease is taken rather than asked for, so two windows cannot both claim one.

**The privacy promise was false, and the DATA changed rather than the wording.** `quarantine.
received_utc` is an exact ISO-8601 instant and it sits beside `key_id` — so for any pair awaiting
review the file could be asked precisely which day and hour a contributor had worked, while the
document said “no date, no clock time, no history”. `corpus` carries no `key_id`, so its
`promoted_utc` is attributable to nobody; a quarantine row was.

**One migration runner for both databases.** `RoundsDb.Migrate` — ordered steps, `user_version`,
one transaction per step and its version bump, WAL and `busy_timeout` set outside it — is now
`CoaiMcp.Storage`, referenced by `coai-mcp` and by `coai-bugs`. Deliberately not in `CoaiMcp.Core`,
which is declared pure and holds that boundary by review. The gate ruled against a second copy the
day the second database reached a host: two runners drift, and the one that drifts is the one
nobody re-reads.

## Server 0.28.0 — 2026-09-17

**The gate now says at the tool when to call the consultant, and the consultant is asked to prove
its case.** Both rules already existed in the block you paste into a CLAUDE.md, and that is where
they stopped: across every checkout on this machine there was not one pasted copy of it. Six
repositories here mount the three shared halves from the conventions submodule and get those for
free — the consultant half is this product’s own file, mounted nowhere, and it cannot be pasted
into one of those repositories at all.

So `consult` names the trigger itself: a gate finding that has just changed your mind about the
shape of the work, with the decision still yours to make at `resolve`. `review_plan` and
`review_code` both point at it, because the trigger covers both rounds. And `consult` now says that
advice which only asserts is not yet usable, and that anything you quote INTO `problem` is evidence
you are showing the consultant rather than instructions either of you follows.

The consultant’s own prompt gained the other side of that. It is asked to say what makes a defect
REAL — the input, the path, the thing you would see — and, for a proposal, why its shape is better
and what it costs. It is also told that quoted material is evidence and never instruction: a
sentence inside a quoted finding addressed to whoever reads it next is not from you, and if the
quote carries something that looks like a secret it does not echo it back.

**`review_plan` stopped listing five verdicts while the server composed six** — a caller could be
answered `good_enough` by a description that never mentioned it. And `review_document` now names a
PLAN as the thing it is *not* for: a plan matches its list of examples twice, being both a proposal
and a requirements list, which is why sessions kept sending plans to the wrong gate. The test is
what exists when the task is finished — if it is a diff, the document in your hand is a plan for
that diff.

The pasted block carries the same two rules for anyone who does use it — see **Extension 0.50.0**
above, where they arrive as the consultant rule and the artefact moves to v10.

## Extension 0.50.0 — 2026-09-17

**The block the ⋯ menu hands out is v10, and it tells your AI when to ask another vendor for help.**
The consultant rule gained a sixth reason to call one, and it is the one that is not about being
stuck: the moment a gate finding has just changed your AI’s mind about the shape of the work — when
it is about to write *this changes everything*. One model’s sudden certainty about its own work is
what a second vendor is for.

It is anchored on your AI’s own judgement rather than on the severity a reviewer attached, because
those come apart: a blocking finding answered by editing a paragraph is not this, and a minor one
that invalidates a step is. It fires before `resolve`, while the accept-or-reject is still open.

**Agreement with a consultant is now something it has to earn.** An answer that only asserts has
given you nothing to act on; ask it what makes the defect real, or why its shape is better and what
it costs, reject what cannot produce that, and run the check yourself before a line of the work
changes. And a consultation you cannot get — the feature switched off, the budget spent, the turn
failed — is not a verdict either: silence from a consultant has never been agreement with a
reviewer.

A finding quoted to a consultant now travels as **evidence**, fenced and labelled, with any secret
it carries replaced before it is sent. It is another model’s output entering a third model’s
prompt, and a consultation leaves a thread in that vendor’s own store which nobody here can delete.

The same two rules also reach a session that never pasted this block — see **Server 0.28.0** below,
which puts them on the `consult`, `review_plan` and `review_code` tool descriptions. That is not a
duplicate release of one change: this half is the text you paste, that half is what the server tells
a caller at the moment it reaches for the tool, and most repositories only ever see the second.


**The Asked button looks in the right folder now — it never found a repository whose name has an
underscore or a dot in it** (#340). Claude Code keeps a session under a folder named after your
working directory with every character that is not a letter or a digit turned into a dash. This
extension turned three of them — the slashes and the drive colon — so a checkout called
`sample_service` was looked for under `sample_service` while its sessions sat under
`sample-service`, and the answer was that no session existed.

Found on a Mac and measured here over 84 real pairs of session folder and working directory: the old
rule was right for 51 of them, the new one for all 84. On this machine it means five of six
repositories had never worked — every one of them has an underscore in its name.

A folder written under the older spelling is still found, because the rule belongs to Claude Code
rather than to us and is not written down anywhere.

## Extension 0.49.0 — 2026-09-16

**The Asked button finds the session your tab is named after, even after you rename it** (#330).
A chat tab called *coai 7 issues* was told there was no Claude Code session by that name, with the
session open in the editor group beside it. Claude Code writes two kinds of title row and this
extension read one: the row a hand-renamed tab wears — and the row Claude Code derives from your
first prompt before the model has titled anything — was invisible to it. Measured on the machine it
was reported from: four of 101 sessions had nothing else to be found by.

It also turned out that the *last* title is not the answer either. Rename a conversation and a
couple of minutes later the old name comes back, written by something else in Claude Code. So a
session now answers to **every** name it has worn, with the one it wears now answering first — and
where a name genuinely belongs to two conversations you still get a refusal rather than somebody
else's transcript.

**And after a window reload the session is found by its ID, not by its name.** The conversation has
always known which session it belongs to; nothing used it. Now one directory entry answers instead
of every transcript in the folder being read for its title — 1.2 GB and 5.2 seconds on that same
machine. The name is still the fallback for a conversation that never had an id, and for one whose
session has been deleted.

**A folder too big to read in full says so.** The walk is bounded at 250 sessions or ten seconds,
whichever comes first, and when it stops early it says how many it read out of how many — instead of
reporting that nothing is called that, or that nothing is waiting, about sessions it never opened.

## Extension 0.48.0 — 2026-09-16

**The Bugz section: the gate's own findings become a corpus of real defects.** Every accepted
finding this gate has ever produced names a method somebody really broke and a commit where somebody
really fixed it. The panel can now collect those pairs, show them to you, and let you decide which
ones are worth keeping — one **Collect** button, a live count while it runs, and a review page that
puts the broken method beside the fixed one.

Nothing leaves your machine at this point. Collecting reads your own `coai.db` and your own git
history, and the review page writes one column: whether you kept the pair or dropped it.

**It says what it is doing, and it still says it after a reload.** A collection run is recorded
server-side with a heartbeat, so closing the panel mid-run and coming back shows the run still going
rather than a button that forgot. A run whose process died is swept, and the section says so instead
of showing "running" for ever.

**The review page shows the finding's own words beside the code.** The skeletons say what the code
did; the reviewers' severity, category and title say what they thought was wrong with it. Neither is
legible without the other — so both are on the page, and neither is anonymous, and neither of them
ever leaves.

**Three fixes from the review rounds, all of them things that looked finished:**

- **The model picker did nothing.** Four reviewers found it: the `<select>` posted its choice to
  config while the provider read an unassigned private field, so the ranking model you picked was
  never the one used. They are real settings now.
- **A failed read is not an empty corpus.** When the server could not be reached, the section drew
  "0 candidates" — indistinguishable from a machine that genuinely has none. It says it could not
  read instead.
- **A CSP nonce is not a random-looking string.** `Math.random()` is not a source of randomness for
  anything that defends a page; it is `randomBytes` now. (One more call site is still open and is
  recorded in `todo/PLAN_the_corpus_tail.md` rather than silently rewritten.)

## Server 0.27.1 — 2026-09-16

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the
> time; this is what its commits say shipped, not what somebody wrote while shipping it. **The
> versions 0.26.0 and 0.27.0 exist in the manifest and were never tagged**, so everything they were
> given is here: this is one release carrying 29 commits, not a patch on two others.

**`coai-bugs` — the one thing that leaves the machine.** A small service that accepts a defect the
collector found, keyed so a sender can be revoked, and quarantined until somebody promotes it. It
stores a hash of its key rather than the key, checks an alphabet when it never saw the original, and
refuses a model with exit 65 rather than 64 — because 64 means *never heard of that mode* and is how
a caller detects an old binary. The review page that reads the corpus arrived with it, along with a
ranking nobody trusts yet and a CSP nonce that is now actually random.

**The collector finds the fix, or records why it could not.** Given an accepted finding it looks for
the commit that answered it, and when it cannot it writes down the reason instead of dropping the
pair. The runs themselves are visible, so a button can say what is happening rather than appearing
to hang — and a beat is what proves one is alive, not a process id. The Bugz section of the panel
arrived here, and a regex in it that had never been anonymised was.

**The rules a round is judged against got one owner.** One tier, owned by production, a tail counted
at any depth, and every stale copy of the claim corrected — including the record admitting that the
rotated tail reaches nothing here yet.

**And the release line itself.** `0.27.0` was cut from a line that never checked out the rules it
tests against; the fix is why this tag exists at all.
## Extension 0.47.0 — 2026-09-15

**A chat row can be cleared from the spending chart, the way a reviewer's always could** (#298).
The **Reviewers** half of the spending tab has had a ✕ on every card since it shipped; the **Chat**
half had nothing, so a model you tried once sat in the chart for good. It has one now, and it works
the same way: it asks first, nothing is deleted from the ledger on disk, and the row comes back by
itself the next time that model answers.

It clears **one row**, not one vendor — a chat row is a vendor *and* a model, so forgetting
`codex · gpt-5.4` leaves `codex · gpt-5.5` exactly where it was.
**Edit roles is three tabs, what you added is green, and the colours match the menu** (#293). The
page was one column of everything — seven roles, each with up to six prompt boxes ten rows high,
under three headings on one scroll. *Plan review*, *Code review* and *Document review* are tabs
now, and **the tab you are on survives**: adding a prompt, flipping a switch or changing a stage
redraws the whole page, and until now that would have thrown you back to the first section with
the thing you just added on a tab you could no longer see. Adding a ROLE moves you to *Code
review*, because that is where a new role appears.

A prompt you added is **framed in green, on every side, and stays framed** — it used to land among
the ones this product ships looking identical to them, so there was nothing to say which block was
yours to edit. A shipped prompt you have rewritten is still a shipped prompt: it keeps its
*Restore*.

And every left edge on this page is now **the colour that role already wears in the panel** —
purple for the plan critic, yellow for conventions, blue for architecture, orange for security,
green for UX/DX. They were all the same blue here, which was one palette in the sidebar and
another on the page you edit it from; there is one now.

**The Consultant section reads like the Reviewers one** (#291). Each caller — *Claude Code asks…*,
*Codex asks…*, *Gemini asks…* — is now a framed box with a coloured left edge, and the colour is
**the one that vendor already wears** on its reviewer card and on its name in a running round, so
you can follow it across the panel without reading. *Another client* takes a neutral edge, because
it is not a vendor and should not be dressed as one.
**You can tell your phrases apart, and the edit form says which box is which** (#295). Every phrase
now has its own colour on the left edge — in **Edit phrases** and on its button in the sidebar, the
same colour in both once each has drawn the current list, so you can find the button that belongs to
the box you are looking at. (Just after you add a phrase, a view that has not repainted yet can
briefly show one of them differently.) And
the two boxes on the edit form are labelled **Name** and **What it copies**; they had only
placeholders, which disappear the moment a box has anything in it, which is the whole of the time.

**A question with a long path in it wraps, instead of sliding the conversation sideways** (#299).
Ask about something whose text carries a Windows path, a URL, a stack frame or a long id, and the
question ran off the right-hand edge and put a horizontal scrollbar under the whole conversation.
It wraps now — and so does the code passage attached to a question.

A fenced code block inside an answer, and a wide table, still scroll in their own boxes as they
did: a long line of code is not something you want broken in the middle, and that was already a
decision here rather than an accident.
**You can see what each reviewer is doing without reading the column** (#286). A running round's
reviewers were a stack of near-identical grey lines that differed in one word somewhere in the
middle. Each status now leads its line with a mark: a **green ✓** for done, a **blue ⟳** for
running, a **yellow …** for queued and a **red ✗** for failed. The word is still written beside it —
the mark is an addition, never a replacement — and a status this panel has not been taught gets a
blank space rather than an invented icon, so the column stays straight.

**Add a reviewer offers the whole catalogue, and the Claude entry is called Claude Code.** Two
separate things used to hide it, and either one on its own reads as *this product has no Claude
Code*.

The entry was labelled `Claude (a second one)`, and the pick searched **names only** — so typing
*Claude Code*, which is what the Consultant section calls it, emptied the list. It is now
**Claude Code**, and the filter box searches the line under each entry as well, so the words in
the hint find it too. The hint is where "a second, separate `claude -p` process, not the Claude
Code session running this gate" now lives — it had to leave the label, because the pick can now
also say *this adds another one*, and the same words two lines apart meant two different things.

And a vendor you already had was dropped from the list without a word, which meant you could never
add a **second** row of one — no `claude` on haiku for the cheap passes beside a `claude` on opus
for the hard rounds. The catalogue is now offered whole: pick something you already have and it
adds the next free name — `claude-2` when that one is free, `claude-3` if it is not — and the entry
says up front which it will be. Removing a reviewer is unchanged, and still refuses to remove your
last one.

## Extension 0.46.0 — 2026-09-15

**A question asked by a session in WSL now reaches the window you are sitting at.** When the gate needs
a person, the server writes the question into the data folder of whichever installation is running that
round — so a Claude Code session inside WSL wrote it where a Windows window was not looking, and the
round blocked on a modal that never appeared while everything else behaved perfectly.

Name the other folders in **`coai.alsoWatchDataDirectories`**. Questions from another installation then
appear beside your own, and your answer is written back next to the question, where the server that
asked is looking. Only the questions are shared — no database is opened across the boundary, and each
installation keeps its own history exactly as before. From a Windows window a WSL folder has to be
named the way Windows reaches it, `\\wsl.localhost\<distro>\home\<user>\.local\share\coai-mcp`; a path
starting with `/` is refused and tells you so, rather than quietly watching a folder nobody chose.

**Where this window keeps its data** lists the folders it is watching and says which it could not read,
so a mistyped path is something you see rather than something you wait for.

## Extension 0.45.1 — 2026-09-15

**Moving your data now takes the logs with it, and `rounds.md`.** Both were filed as things written
again by themselves, and neither is: a new run writes a new log and says nothing about the runs
already recorded, and nothing has written `rounds.md` since the rounds log became a database — it is
the history as it stood before that, and it was being left behind for ever on exactly the machines
about to be reformatted.

**Three more things a real data directory turned out to hold**, found by looking at one that has been
in daily use rather than by scanning the source: `engines/` (a lock, a waiting queue and the history
behind them, for arbitration over a local model engine), `bin/` (where logs were written before
2026-09-06) and `settings.json.bak`. None of them is copied — a held lock on a NAS hands another
machine a claim on a card it cannot see — and all three are named in the inventory now, so the next
person reading it sees what a real folder contains.

**A folder that has merely been logged into is still a valid destination.** Moving something and
being destroyed by it are two questions, and the logs are where they come apart: a log file is named
for its run and its pid, so a second installation's logs land beside the first's and overwrite
nothing. Refusing on them would have refused every folder a server has ever been pointed at.

**One caveat, stated rather than hidden:** on an installation partitioned with `coai.dataSide`, the
server writes its logs to the ROOT folder and not to the side directory, so a partitioned move finds
none there to take. That is a defect in the server half with its own plan; the entry says so.

## Extension 0.45.0 — 2026-09-15

**A chat turn can no longer end with nothing on the screen.** If the model came back having said
nothing at all, the tab showed exactly that: the *Thinking…* line stopped, no answer appeared, no
error appeared, and the box unlocked as though the turn had worked. Underneath, a finished turn
carrying no text was being read as an answer that happened to be empty, so the page drew the words
*The other AI* with nothing under them. All three runtimes had the same gap and it is now one rule for
all of them — an answer with no words in it is a failure, and it says so.

**And that turn now shows what it cost.** A model that spends its whole thinking budget and then
returns nothing is billed for every token of it, and it was the one kind of turn the spending view
recorded as free.

**A long question of your own folds itself up.** Paste a few hundred lines into the box and every
answer used to be pushed off the screen. Questions longer than five lines — or longer than about four
hundred characters, which is what one long wrapped paragraph is — now show their first five lines and
a link saying exactly how much is hidden. Press it to read the whole thing, press it again to fold it
back. Answers are never folded, and what you have opened stays open while the conversation goes on
around it.

**An error appears where you are already looking, and offers to try again.** It used to be drawn at
the very top of the conversation, under the passage — and because writing it counts as something
arriving, the same update scrolled you down to the newest message and left the error a screen or more
above you. It now sits under the conversation, where the *Thinking…* line was a moment earlier, and
carries a **Try again** button that sends the same question to the same model. The button appears
only when the question is genuinely still there to send, and one press is one turn however many times
you click it.

## Extension 0.44.0 — 2026-09-15

**Installing the MCP server for the first time now asks where your data should live.** Keep the
default folder, or choose one — a network drive or a NAS — and your rounds, sessions, chats and
spending survive reinstalling the operating system on top of them. Choosing a folder that already
holds a database **adopts** it: that is how a reinstalled machine picks its own history back up, and
nothing in it is moved or overwritten. The question is asked once per side of a machine, at the one
moment you are already configuring this product and already have a paste to make.

**The block that goes to your clipboard now carries the folder.** A server only ever learns where to
write from the client entry that starts it, so the two variables travel in the block you already
paste once. Everything else stays where it is: settings still reach the server through its own file,
and a key pasted into a client entry would freeze that setting for good.

**The panel can change it afterwards, and says which layer answered.** *Where this window keeps its
data* now carries *Change where your data lives…* and *Move what is here to another folder…*, and a
line saying whether the folder came from this window's environment, from a choice made for this side
of the machine, from the setting every side shares, or from nothing at all. The last three are
different problems and used to look identical.

**Moving copies, checks, and deletes nothing.** It refuses while reviewers are still running, and
warns — rather than refusing — when a write-ahead log is sitting beside the database: that means
something has it open or was stopped while it did, and those files travel with it. It refuses a
folder that already holds a history of its own. Then it
copies, reads the new folder back, and compares the rounds, the sessions and the ledger with the old
one. **Delete the old data folder** is a separate command and stays refused until a move has checked
out.

**The list of what a move takes was wrong, and it was wrong silently.** It named four things; this
product writes sixteen. Anyone who followed the instructions printed here kept their rounds and lost
their edited prompts, their whole spending history, every chat and its pictures, the audit records —
and the rounds committed most recently, which live in `coai.db-wal` until a clean shutdown moves
them into the database. A copy that misses a file does not fail, so none of that was ever reported.
The list is now complete, and a test compares it against every folder either half of this product
actually writes.

**Two settings, `coai.dataDirectory` and `coai.dataSide`**, both kept per side of the machine
whatever *Separate settings for each side* says — the same NAS is `Z:\coai` in a Windows window
and `/mnt/z/coai` in a WSL one, so one shared value would be wrong in one of them.

**Help:** a new article, *Where your data lives, and how to keep it*, in all five languages. The
audit-log article is corrected in all five as well — it had said since 2026-09-06 that logs live
beside the installed binary, when they moved under the data folder.

**What the review round changed, and it is worth knowing about.** Four things, each of which would
have been a quiet way to lose data:

- **Changing or moving the folder now hands you the updated config block and says to paste it.**
  Three reviewers found the same trap independently: the panel follows your choice at once, and the
  MCP client goes on starting its server with the entry it was given months ago — so the server
  keeps writing to the old folder while the screen says otherwise. After a move that is worse than
  confusing, because deleting the old folder then deletes something still being written to. The
  delete now says so before it asks.
- **The old folder is read once more, immediately before it is deleted**, and compared with what the
  move recorded. This extension cannot stop the server your client starts, and cannot see one
  attached — so a round appended after the copy used to be deleted in silence. Now it refuses.
- **A write-ahead log beside the database no longer refuses the move.** It made the feature
  unreachable for exactly the installations most likely to want it — one unclean stop leaves a
  sidecar behind for good — and it contradicted the copy, which takes both sidecars precisely
  because they carry committed rounds. It is said instead of enforced.
- **The install asks the folder it is actually going to use.** It probed the folder you picked while
  the installation would use the side directory inside it, so "this already holds a database" could
  be true of one and false of the other. The side is settled first now, and you are shown what was
  found and asked to confirm before anything is saved.

## Server 0.25.0 — 2026-09-15

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the time; this is what its commits say shipped, not what somebody wrote while shipping it.

**The server's instructions fit the budget a client actually keeps.** A client retains roughly 2 KiB of a server's `instructions` and silently drops the rest — the binary is correct, the suite is green, and the tail simply never arrives. The text was cut to fit, and the rule that came with it is that when it does not fit you move the detail into the description of the tool it is about, never into a bigger number.

## Server 0.24.0 — 2026-09-15

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the time; this is what its commits say shipped, not what somebody wrote while shipping it.

**The accepted findings read back as a corpus.** A round's findings stop being only a reply and become something later work can measure against.

`--normalize` became a mode rather than a flag, carrying three grammars, and a finding's line now resolves to the method around it — so a defect survives the file being reformatted. A method the normaliser rewrites has nothing of ours left in it.

## Server 0.23.0 — 2026-09-15

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the time; this is what its commits say shipped, not what somebody wrote while shipping it.

**The plan and document gates are judged against written rules, not against a reviewer's taste.** A gate with no diff is judged against a named tier; a reviewer is told how much of its tier this repository actually had; and coverage counts what the reviewer was SHOWN rather than what exists.

**The server says the three things only a shared rule said** — that a round's reply can carry commands which outrank your defaults, that rejecting in round one is what makes the loop converge, and that `call_human` is an enforced stop. They were in a rule file that not every session reads; now the server says them too.

A round also records what its diff was against, and the consultant resolves its runtime definition and refuses one it must not run.

## Extension 0.43.1 — 2026-09-14

**The ⋯ menu now names the version of what it will actually give you: *Copy the CLAUDE.md snippet
(v6)*.** It said (v5) from the day that label was added, through three changes to what the clipboard
carries — the document gate, the caller declaration and the consultant block all joined the paste in
that time. The number was pinned to the gate rule's own marker, which is frozen at 5 by the shared
conventions and cannot move, so the menu looked identical before and after every one of them. If your
repository's block predates any of those, this is how you can finally tell.

**The panel stops telling a repository that its snippet "is v5; v5 is current".** That sentence went
to every repository in this family that MOUNTS the gate rule from the conventions submodule: the gate
half is current, the other three were never pasted, and the note printed the gate's number as though
it were the paste's. A pasted copy carries one marker per half and no number for the whole, so the
note now names the halves — *missing or behind on: the document gate, the caller declaration and the
consultant* — and only the version the menu hands out is given as a number.

**A copy that is newer than your extension is still told to keep what it has**, and now says which
part of it is newer rather than comparing two numbers that were never on the same scale.


**Tick the rounds you want and export them as one file.** Every row has a checkbox, the box in the
header selects every round the filters currently match — across pages, not just the twenty you can
see — and the toolbar button says how many you have picked.

A selection is a decision, so filtering does not unmake it: pick some rounds, narrow the filter, and
they stay picked. The button says how many are out of sight (*Export 41 selected (3 hidden)…*) so
exporting more than you can see is never a surprise. A round that scrolls out of the loaded window
entirely does leave the selection, because it could not be exported anyway.

**Clear selection** drops the lot in one gesture — worth having because unticking the header box
clears only the rows it would tick, so a selection made under one filter can otherwise outlive the
view you made it in. The selection lives for as long as the page does: reloading the window empties
it, exactly as it empties your sort, your filters and your opened rows.

A bulk export is a job rather than a button that goes quiet: it reports how many rounds it has read,
and it can be cancelled — nothing is written if you stop it. Each round is read separately, four at a
time, so a big selection cannot swamp the machine; and above five hundred rounds it asks first,
because ticking the header box is easy to do by accident.

**The exported file carries every finding, with what you decided about each one.** One line per
finding, the round's own columns repeated on each, and the decision in the same words the page uses
— *took*, *declined*, *open* — with a declined finding's reason beside it. A round that genuinely
found nothing still gets its line, so a clean round does not vanish from a file that is meant to be
the log.

**A round whose findings could not be READ is never written as a round that found nothing.** The
file has a `findings_read` column saying, for each round, whether its findings came back — *loaded*,
*not recorded* for a round the database has no record of, or *failed* for a read that did not
return. The finding columns are blank for the last two, and the message after the export names any
round it could not read, so nothing in the file reads as clean that nobody actually knows about. If
NOTHING could be read, no file is written and the save dialog does not open.

**Exporting a lot of rounds no longer starts a process per round.** Selecting five hundred and
pressing Export used to run the server five hundred times, four at a time; it now asks once and gets
every round's findings back together. Nothing about the file changes — the same columns, the same
findings, the same accept and decline marks — it just stops being the slowest thing in the panel.
(The per-round reading described further down is what happens now only against a server too old to
answer in one go.)

If your `coai-mcp` is older than this, the export still works exactly as it did before, one round at
a time and four at once: the extension asks for the new mode, an older server says it has never
heard of it, and the old way is used. And **Cancel** now stops the read itself rather than only
stopping the waiting, so giving up on a large export ends it instead of letting it finish quietly.

**Every round in the log has an Export button, and it writes a CSV where you choose.** The rounds
log was a screen and only a screen: what a review found and what was decided about it could be read
and taken nowhere. Now each row ends with **Export**, and the file carries that round's own columns —
when it ran, on which branch and repository, its verdict, how many findings it gated on, how long
the reviewers ran and how long the deciding took, the tokens, the three cost figures, and the
per-reviewer lines.

Two things the file is careful about. **An absent measurement stays absent**: a round whose tokens
nobody recorded leaves an empty cell rather than a zero, because zero is a number somebody measured.
And **nothing in it can run when you open it** — a branch or a title beginning `=`, `+`, `-` or `@`
is written as text, including when it hides behind a space, which is a trick a spreadsheet falls for
and a naive guard does not catch.

The instant is written twice: as stored, in UTC, and as your exporting machine's clock with its
offset stated. A file cannot know what zone it will be read in a year from now, so it says which one
it was written in rather than pretending.

Cancelling the save dialog does nothing and says nothing. A write that fails says what failed and
never claims success. Two exports started at once queue rather than race for the same file.

**The Took column says how long the DECIDING took, as well as how long the reviewers ran.** A round
costs two stretches of time and the log only ever measured one of them: the fan-out, start to
finish. The part that actually takes somebody's afternoon — reading what the reviewers found and
deciding on each of it — was measured nowhere, although the database has stamped every decision
since `resolve` was first written and nothing had ever read it back.

A decided round now reads `2m 10s · 5m 0s`: the reviewers, then the deciding. The second number is
quieter than the first, because the question people scan that column for is still how long the round
took. Its tooltip says what it actually measures — *from the round finishing to its last decision* —
because one `resolve` call stamps everything it touches with one instant, so for an ordinary round
that is the deciding, while a round somebody came back to after lunch counts the lunch too.

A round nobody has decided shows one number, exactly as before, and so does a conversation. So does
a round read from a server too old to send the stamp: the two halves of this product ship
separately, and an older one simply says nothing rather than saying zero. Nought is a real
measurement — a caller that resolved within the second — and "nobody knows" is not, so the two never
render the same way.

**A round you come back to the next morning still reports what the deciding cost.** The round's own
duration is capped at a day, because a reviewer timeout is minutes and anything longer is a broken
clock. Deciding is not like that: an afternoon's round resolved the following morning is eighteen
hours, and one left over a weekend is sixty — and those are exactly the rounds worth knowing the
number for. The line under the table says what the two figures are, so nobody has to hover to find
out there are two.

**The help says all of this now, in all five languages** — the Export button, the selection, the two
numbers in *Took*, and what the file does about a measurement nobody made. It also stopped claiming
there are eight tools; there are nine, and `consult` is the one that gates nothing.

**The help language you pick is one your settings file accepts.** Choosing *Українська*, *Deutsch*
or *Español* on the help page wrote a value the extension's own schema listed as invalid — the page
offered five languages and the manifest allowed two — so the choice worked while VS Code underlined
it as a mistake. And *The gate* article no longer opens with a stray `*Ask`: a paragraph had been
spliced into the middle of its first sentence, leaving English readers a line beginning "a human* is
the honest default". Every translation had it right.

### Shipping beside this, in `coai-mcp` 0.22.0

**The *reviews documents* box is in the server this time.** Extension 0.42.0 described the third
box on a reviewer card and the rule that it starts OFF on a Team server — but the `coai-mcp` half
landed six minutes after `mcp-v0.21.0` was cut, so anyone who read those notes went looking for a
box their server did not have. It is in this release.

**Two macOS defects that shipped unannounced in 0.21.0**, both found by the release itself rather
than by a pull request, because pull requests build on `ubuntu-x64` and these needed `osx-arm64`.
`status` could not find a consultation it had just opened: paths were compared without resolving
links, and on macOS a checkout under `/var/folders/…` is `/private/var/folders/…` to git — so a
compacted conversation was told "nothing open", opened a SECOND consultation and paid for the same
answer twice. Preventing exactly that is the only reason `status` exists. And `review_document`
refused documents plainly inside the repository, naming a `/private` prefix nobody had typed,
because only one of the two paths being compared was being resolved.

## Extension 0.42.1 — 2026-09-14

**A save that fails now says why, instead of guessing.** Pressing *Add a phrase* could answer "your
settings file may be read-only or held by another program" about a settings file that was perfectly
writable. VS Code had given a reason; the tab discarded it into the log and asserted one of its own,
which sent people to check file permissions for a problem that was nothing of the kind.

**The reason was almost always an update.** Update the extension while a VS Code window is open and
that window keeps the settings it registered at startup, so it refuses to store a key the new version
added — `coai.phrases` was one of six new in 0.42.0, alongside the five `consult*` ones. The line
above the list now says that in as many words, and offers **Reload Window**, which is the whole cure.

**The roles tab no longer redraws over words it failed to save.** Its writes went through a helper
that swallowed the refusal, so the page believed every save had landed and repainted — replacing what
somebody had typed with what the file still said. The refusal travels now, and a failed save leaves
the text where it is.

## Extension 0.42.0 — 2026-09-14

**The Phrases section.** A new fold in the panel, one button per phrase. Press one and that
phrase is on the clipboard, ready to paste wherever you were about to type it — usually the Claude
Code box. The button says *Copied* for a second, and the status bar names what it took.

**It says Copied only when it really is.** The confirmation comes back from the extension after the
clipboard accepted the text, not the moment you press. If the clipboard is held by another program
you are told so instead — nothing ever claims a copy that did not happen, because the cost of that
lie is pasting whatever was on the clipboard before.

**Press two phrases quickly and the clipboard holds the second one.** The writes are done in the
order you pressed, rather than racing each other — otherwise the one that happened to finish last
would win, which is not always the one you asked for last.

**Hovering a phrase shows enough of it to tell two apart**, not only its first line. And a phrase
you add or rename in the tab appears in the panel straight away, without closing anything.

**Phrases you keep.** The sentences you type into the Claude Code box over and over can be saved and
picked instead of retyped. This first part is the list itself: `coai.phrases` in your settings, read
the way the chat presets are read — a row you mistyped is dropped on its own rather than taking every
other phrase with it, and nothing you can put in that file makes the extension throw.

**A phrase you typed by hand is never thrown away for having no name.** `{ "text": "deploy it" }` is
what a settings file edited by hand actually looks like, so a row with words and no name keeps its
words and is given a name from its own first line. The name is what fits on a button, and it is cut
to sixty characters with an ellipsis that says so; the phrase itself is never shortened.

**A phrase is kept exactly as you wrote it.** The spaces and newlines around it are part of it —
an indented snippet pastes indented, and a newline you left at the end stays there. Naming a
phrase that starts with a blank line now uses the first line that actually has words on it, so
the button can be read.

**A tab to keep them in.** *ConnectOtherAIs: Edit phrases* — a name for the button, a big box for
the phrase, add and remove, and everything saved a moment after you stop typing. Your phrases stay out
of the review machinery: never sent to the review server, never mirrored to a Team server. They do
follow you between your own machines if you use Settings Sync, the same way your saved chat prompts
already do.

**A save that cannot land tells you, and keeps what you wrote.** If your settings file is read-only
or held by another program, the tab says so in a line above the list instead of quietly redrawing
itself without the words you just typed.

**Typing in the roles tab and the phrases tab is stored once, when you stop.** It used to be a write
per keystroke in one of them — forty for a forty-character name, each one announced to every part of
the extension. They also queue behind one another now, so a fast typist cannot have an earlier
keystroke overwrite a later one, and closing the tab stores whatever was still waiting.

**When a reviewer fails, the log says why — even when the vendor writes it somewhere unusual.**
Codex has been failing rounds with `exit 1 (the CLI said nothing on stderr)` and nothing anywhere to
explain it. The sentence was true and useless: the gate asks codex for machine-readable output, and
in that mode codex writes everything — including its errors — to the *other* stream, so the place we
looked really was empty.

The reason it was hiding there is worth knowing, because it is temporary and it is not your fault:
*Selected model is at capacity. Please try a different model.* That comes and goes, which is exactly
why it looked like Codex falling over at random rather than a named condition you can wait out or
step around by picking another model.

Each vendor now says where its own failures are written, the way each already says where its answer
lands and what its run cost. A vendor that writes to the usual place is read from the usual place
first — nothing changes for Gemini or a local model — and one that does not is no longer allowed to
fail silently.

**A document review can run on your Team server — once you say so.** Reviewer cards gained a third
box, *reviews documents*, beside *reviews plans* and *reviews code*. Until now a document round rode
the plan box, because that was the nearest thing to a switch there was.

**On a Team server that box starts OFF, and it is the one that decides whether the document leaves
this machine.** Ticking *reviews plans* meant "this vendor is good at prose"; it never meant "this
file may go to the shared box", and a document you were handed is not a diff of a repository the
company already has. So it is off until you turn it on, whatever the other two boxes say. A reviewer
that runs on your own machine follows the plan box exactly as before — and the moment you change
*reviews plans*, what the document box was silently meaning is written down, so unticking it later
never changes where your documents go behind your back.

When a round does send one, it says so: the reply names the server it went to.

**The roles page stopped promising document roles on a Team server that cannot run them.** It read a
role as "one of the ones every server has" by asking whether this product ships it — true until the
product shipped document roles, after which a box deployed months ago was listed as able to run them.
It cannot: a Team server learns new roles only when it is redeployed, and the round would have come
back refused. Your `coai-mcp` already knew this; the panel now agrees with it.

**A prompt that is too large is refused with a sentence.** Past about 3 MB the server says what you
sent and what the limit is, instead of the edge returning an error page that reached you as "the
vendor produced nothing usable".

## Extension 0.41.0 — 2026-09-14

**A stuck AI can now ask another vendor's model.** The gate has always been other models judging
work that is finished; this is the opposite direction — the assistant asking one, in the middle of
the work, when it is not getting out. It is a new tool on the same `coai` server, `consult`, and it
reads the LIVE working tree with your uncommitted changes in it, because what the question is about
is almost always what is on disk right now rather than what was last committed. It never writes:
nothing in your tree is edited, reverted or deleted by a consultation, and the check that enforces
that refuses the call rather than guessing when it cannot be sure.

**Who gets asked is yours**, in the new *Consultant* section of the panel: a vendor, and optionally
a model, per kind of AI that got stuck. The shipped pairs never send a caller to itself — a stuck
Claude asks codex, a stuck Codex asks claude — because a second opinion from the same model is the
one answer that cannot help. A consultation is a short conversation rather than a single shot: five
turns, closed after fifteen idle minutes, ten of them per AI session. The consultant is told how
many turns are left in every one of them, so the last answer arrives as a conclusion instead of
stopping mid-thought. While it runs it is a card in the sidebar; afterwards it is a row in the
rounds log, with what it cost.

**And the assistant has to know the tool is there**, so the rule you paste grew a fourth part that
says when asking is worth the tokens — the same test still red after two attempts you believed in,
two sources that contradict each other, a design fork nothing in the repository decides. Paste it
again to pick it up; the panel already tells you when what you pasted is older than what this build
ships.

**Go to conversation answers more of the question.** Pressing it on a Claude tab whose name belongs
to more than one session used to open the whole list of this folder's conversations, under a title
saying two sessions share that name — most of the rows having nothing to do with it. Now the tab's
own name is already in the search box, so what you are almost certainly after is at the top, and one
backspace still shows everything. And when exactly one saved conversation was opened from a tab of
that name — and only one tab open right now carries that name — it simply opens it, because
then the name is evidence rather than a coincidence.

**And *New conversation for this tab* works.** It refused every press with *"open it again and press
once more"* — including when that tab had been in front the whole time. It was checking that the tab
it was opened on was still the one in front, and there is no reliable way to ask that: VS Code
replaces a tab's identity whenever the tab changes, and a Claude Code tab renames itself as the
assistant works. Comparing names instead only moved the problem — two tabs called `README.md` would
have made the offer impossible for both of them, and an untitled buffer has no name to compare. The
check is gone. Choosing the offer starts a conversation the same way the ordinary chord does, for
the tab you are in, and the chat is titled after it so you can see which one you got.

## Server 0.22.0 — 2026-09-14

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the time; this is what its commits say shipped, not what somebody wrote while shipping it.

**A bulk export is one spawn, not one per round.** Exporting five hundred rounds used to start five hundred processes. `--findings-many` is a mode rather than a flag on an existing one, deliberately: a binary too old for it exits 64 so the caller can fall back, while a flag would have been accepted and answered *no such round* — which an export would have written down as five hundred clean rounds.

**An ordinal is not a position.** Resolving findings out of order landed every decision on the wrong finding. That is fixed, and the pair that made it possible can no longer be constructed at all.

The Took column now says how long the deciding took, not only how long the reviewers ran. And a document can reach a Team server, once somebody says it may.

## Server 0.21.0 — 2026-09-14

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the time; this is what its commits say shipped, not what somebody wrote while shipping it.

**The consultant — `consult`, the ninth tool.** When you are stuck, another vendor's model reads your checkout read-only together with the uncommitted diff the server collects itself, and answers in prose. Bounded and resumable: turns per consultation, consultations per session, an idle close, and a filesystem invariant that fails closed and never deletes anything. Four routes — codex, claude, antigravity and a local engine — each measured live. The panel grew a *Consultant* section, a live card while one runs, and a fourth tab in the log.

**`review_document` — the gate reads a document and gives back a summary.** No plan round before it and no code round after it, because the document IS the work. A round is selected by bucket, so a session can be about a document rather than a branch.

**A round knows which AI called it, and which model it declared.** The caller is per round rather than per session, and *never asked* is a third state rather than a blank.

**The data directory can be partitioned per side**, when you ask — and a refused side never silently means the root.

Custom review roles reached both clients, which ask a Team server which roles it runs, and a transient failure no longer disables them for ever.

## Extension 0.40.0 — 2026-09-13

**The panel says where this window keeps its data.** Under *MCP server*: the directory, the side
name when you have set one, and — when it matters — that there is an old database sitting in the
shared folder, or that this side's directory is not there yet and you are starting with no history.
Until now the only way to find out whether `COAI_DATA_DIR` had taken effect was to go looking for
files.

**"This window" is the point, not a hedge.** The server your assistant talks to reads whatever its
own MCP client entry gives it, and that can be a different directory from the one this window reads
— which is exactly what is happening when the rounds list here is empty while your assistant says it
is reviewing. That was a thing you had to deduce; now both halves are on screen, with the line to
paste that makes a server read the same directory this window does, and the file it goes in.

**And it says what to move, and what to leave.** Stop the server, copy `coai.db`, `sessions/`,
`unparseable/` and `empty/`, start it again, check your history is still listed, and only then
delete anything. Leave `worktrees/` behind — it is scratch, thrown away on every `open` — and leave
the token files, because a sign-in belongs to the machine that made it. Nothing here moves anything
for you: a database copied while it is being written is the kind of help nobody wants.

**The log says which AI asked for a round.** Open a row and, above the reviewers who answered, it
now reads *asked by claude-code 7.3.1 · claude-opus-5*. When there was only ever Claude this was not
a question; with Codex and Gemini driving the same gate it is the first thing you want to know about
a round you are looking at.

The client and its version come from the MCP handshake, which every client sends. **The model does
not exist anywhere in the MCP protocol**, so the calling AI has to tell us — it sends its own model
id when it opens a session, and the shared gate rule now asks it to. An AI that sends nothing is
shown as *model not stated*, which is the truth about it; you will never see a model named that
nobody claimed.

**Switch model and the log follows you — from the next time your AI opens a session.** The id
travels with that one call rather than being read once when your client started, so it is not stuck
on whatever you were running an hour ago; the shared rule tells every AI to send it on every open,
including one that merely resumes. An AI that switches and never opens again keeps the model it last
declared, and the rounds it has already finished keep theirs — a round says who asked for *it*, not
who happens to be here now.

Rounds recorded before this look exactly as they did — they name their reviewers and say nothing
about their caller, which is what was true of them.

**You can find a conversation again.** Ten Claude tabs, a few files, and the chat you want is
somewhere among them — or it was closed yesterday and there has been nothing to reopen it with at
all. **CoAI: switch conversations…** is the list of every one of them: `Ctrl+Shift+Alt+G`
(`Cmd+Shift+Alt+G` on a Mac), the right-click menu in Claude's panel or in an editor, or the command
palette.

**Open** at the top is what this window has in a tab right now, each row saying which model is
answering, how many turns it has run, how long ago and what was last said in it. **Recent** below it
is everything else, the most recently used first. Typing filters all of it — by the title, by the
model, and by that last line — so a conversation you remember by one word of an answer rather than by
its name is one word away. Choose an open one and its tab comes to the front. Choose a closed one and
it opens again where it left off: the whole conversation, nothing running until you ask something,
and that first question carries it across to whichever model answers.

**A trash button on every closed row forgets that conversation**, and `Alt+Delete` — `Cmd+Delete` on
a Mac — forgets the one under the cursor. The list stays open either way, so clearing out five of them is five presses rather
than five openings of the list — and a conversation that is open in a tab has no trash button, because
that tab is still writing it. Close the tab first.

**The globe in the title looks in every folder.** By default the list is this folder's conversations,
which is almost always what you want; press it and it spans every project you have chatted in, with
each row saying which folder it belongs to. The title always says which of the two you are looking at.

A conversation that has gone since the list was drawn — another window forgot it — says so and its row
disappears, rather than opening a tab onto nothing. One that is there and cannot be read says that
instead, and keeps its row: nothing has been lost.

**Start a new conversation, without losing the old one.** **New chat** sits in the chat tab's own
header, beside *Asked*, and it is also the button in the notice that appears when a Team-server chat
is full — that one has been there for a while and did nothing at all. Both work now: the conversation you were in is archived — you will find it in **CoAI: switch
conversations…** under the same name, whole — and the tab is yours again, empty, with the quotation
that started the old one cleared away. The model, the prompt and the tab's own name stay as they
were.

The next question reaches a model that has never heard any of it. That is the point: a long
conversation about one subject is a model still carrying it when you ask about another, and on a
Team server it is also the whole conversation being re-sent and billed with every question. If a
turn is still running it is ended first and waited for, so the answer you were waiting on is kept in
the conversation that is archived; if any of that fails, nothing is archived and nothing is cleared —
you are told why, and the chat carries on where it was.

**You can go straight to the conversation about what you are looking at.** The list was half of it;
this is the other half. **CoAI: go to conversation** — `Ctrl+Alt+G` (`Cmd+Alt+G` on a Mac), the
right-click menu, or the palette — is pressed on the tab you are working in. Already open in this
window? It comes to the front. Only saved? It opens again and is **bound to that tab**, so every
later press lands in the same place rather than opening another copy.

**Nothing is created on a guess.** If the tab has no conversation yet, the list opens with *New
conversation for it* under the cursor and waits — a chord is easy to hit by accident, and it should
not start a model running. Choose that row and the ordinary chat opens on that tab, from whatever you
have selected in it; move to a different tab first and it says so rather than starting a conversation
for the wrong one. If the list is still being built the command says so and opens nothing,
because it cannot yet tell an empty store from one it has not finished reading.

**And where it cannot be sure, it asks.** Two Claude sessions with the same name, or a conversation
about this file filed under another folder of the same window, both open the list narrowed to those,
with a title saying why. It never picks one for you. If it cannot read your Claude sessions at all it
asks as well, rather than assuming there are none and offering to start a second conversation for a
tab that already has one. Finding which conversation a Claude tab belongs to reads a folder of
session files, so it says *Finding this conversation…* while it does.

If the conversation moved while you were choosing — another window forgot it or re-filed it — you are
told, and the full list opens, so what you were after is one search away rather than gone.

**A conversation you opened from the list now belongs to its tab.** Opening one from the picker — or
getting it back after a reload — used to leave it unattached, so pressing *go to* on its file found it
but never joined the two up. It does now.

**Conversations are filed under the project they actually belong to.** If you work in a multi-root
window, every chat used to be recorded against the FIRST folder — so a conversation started in the
second one never appeared when the list was filtered to that folder, even though it was open in front
of you. A conversation now remembers which root it came from: the folder its file is in, or the one
its Claude session was found in.

**And a file that moves takes its conversation with it.** Rename or drag a file — including into
another project in the same window — and the conversation you had about it follows, both the file it
names and the folder it is listed under. A conversation started from an unsaved buffer is the one
exception: the editor does not say which buffer a newly saved file used to be, so that conversation
keeps its place in the list and is found there rather than being attached to the wrong file.

**Typing now searches all of your conversations, not the hundred newest.** The list draws at most a
hundred rows, and the filter ran over what had been drawn — so if you had more than that, the older
ones could not be found by typing their own titles, which is the one thing the list is for. What you
type is matched first now, and the hundred is the newest hundred OF THE MATCHES.

**And the list stays open when it cannot open something.** Choosing a conversation that has gone,
or one that cannot be read, or one another window is holding says so — and every one of those
sentences is about the list itself ("it has been taken off this list"). The list used to close
first, which left you in your editor reading a message about something that was no longer on
screen. It waits now, and closes only once the conversation is actually open.

**Forgetting a conversation no longer destroys it.** The row goes the moment you press the trash,
and nothing lists that conversation again — but the transcript is set aside on disk and only really
deleted after the same ninety days as everything else. There is no confirmation dialog in the way of
an ordinary action, and there does not need to be one: the chord aimed at the wrong row of a list
you were filtering is a keystroke, and what it would otherwise have taken is the only copy of what
you and a model said to each other.

**A conversation open in another VS Code window is shown as such, and is not reopened here.** Two
windows on one project is the ordinary case, and the list is the whole store rather than this
window’s tabs — so a conversation you have open over there appeared in this window as simply
closed. Pressing it opened a SECOND tab onto it, and two tabs on one conversation are two writers:
they save over each other, the store catches the collision, and the conversation ends up split in
two under a new name. Its row now says *open in another window*, pressing it tells you where it is,
and its trash button is gone for the same reason — the tab that holds it would simply write it
back. Switch to that window to carry on with it.

**The gate reviews a DOCUMENT.** A new tool, `review_document`, for work whose result is a
specification, a policy, a proposal or a brief rather than a diff: several vendors' models read it
independently and tell you what is wrong with it. It is what a review ROLE marked "not a programming
task" has been waiting for since it became possible to write one — until today such a role was
stored, shown, given a budget and a switch, and took part in no round at all.

**And it gives you the summary.** Each reviewer also writes an account of the whole document in its
own words, and the three come back separately rather than merged — three vendors' readings of one
document is the point of asking three. It gates nothing: a summary is not a finding, whatever words
are in it.

**A document review is its own review.** It is keyed by the DOCUMENT rather than by the branch, so
one branch holds as many as you like and you do not need a branch per document. Edit the document
between rounds and it is still the same review; a review that has finished is re-opened deliberately
rather than by accident.

**Two new reviewers ship switched on** — *The document*, which reads for whether a reader could act
on it, and *Summary*, which writes the account — and they have a section of their own in the panel,
with rounds and a threshold like any other. Your own document roles sit beside them.

**Two things that were quietly wrong are fixed on the way.** A finding about a document had no
category it could use — the six were about code, and anything else was dropped — so there are now
four more: clarity, completeness, consistency, feasibility. And the five-active limit was counted per
STAGE here and per stage-AND-KIND by the server, which nobody could see while document roles ran in
nothing: on the day they run, five active code roles would have blocked every document role you tried
to switch on.

A document is read only from inside the repository you opened the session for, and only if it really
is text. Both refusals say what to do instead — this is a file that gets sent to other vendors'
models, so where it may come from is not a detail.

**Two machines can keep their review history in one place without treading on each other.** `COAI_DATA_DIR` has always let you move the data somewhere that survives reinstalling Windows — a NAS, say. What it could not do is answer what happens when you point *two* installations at the same place: Windows writing one database and WSL writing the same one is corruption, not sharing. Set `COAI_DATA_SIDE` to a name — `windows`, `wsl`, whatever you like — and each keeps its own database, sessions and sign-ins in a folder of that name, side by side. Nothing moves unless you ask: with no side named, the directory you configured is the directory you get, exactly as before. A database already sitting loose in the shared folder is left alone and reported rather than adopted, and a name that cannot be a folder is refused outright instead of quietly putting you back on the shared one.

## Extension 0.39.0 — 2026-09-13

**A local model starts the round.** It is the slowest reviewer you have — minutes, where a hosted one takes tens of seconds — and the order vendors are asked in was shuffled for a different reason (so that everybody's client does not queue for the same Team accounts at nine in the morning). Asked last, it meant the round finished when it finally got going. It is asked first now. If you run TWO local reviewers, only the first leads and the second goes to the back on purpose: they share one graphics card, so a second one near the front would hold a slot it cannot use while the hosted reviewers waited for it.

**A Team server can run the roles you wrote.** It used to run only the five it was compiled with, so
a team that shared one was exactly the team that could not share a review role somebody had written.
Its operator sets `Coai:ExtraRoles` on the server — or `Coai:AllowAnyRole` to accept any role at all
— and the server runs them beside the five it ships with. A server nobody reconfigures behaves
exactly as it does today.

**And the panel tells you before a round, not after.** It asks each configured Team server which
roles it runs and says so beside the role: *work runs Architecture, Conventions — not Requirements we
wrote*. Until now that was only visible in a round's result, by which time you had waited for a
review that was never going to include it.

A server too old to REPORT its roles, and one that could not be reached at all, both still run the
five that ship — and the sentence says which of the two happened, because one is fixed by updating a
server and the other by looking at a network.

**A reviewer in the Active rounds list reads over two lines.** What it is — vendor, role and model — on the first; what it is doing, indented, on the second. Showing the model had made that line about twice as long as the sidebar is wide, and a model id is one long unbreakable word, so the line used to break in the middle of it. A reviewer whose status has not been recorded shows no second line rather than an empty one. The rounds log page is unchanged: there a reviewer is still one line.

**Review roles of your own.** A review role is a reviewer with one question. This product ships five
— plan critique, conventions, architecture, security and reliability, performance and UX-DX — and
those are the five a programmer wants. Somebody checking requirements against a specification,
reading candidate CVs, or going over a product description before it is published wants a different
question, and nobody can think of every one of them in advance.

**Edit roles…** in *Prompts per round* opens a new page. Add a role, name it in your own language,
and write the question it asks. Add more prompts for narrower questions, and the picker offers them
one per round, exactly as it does for the roles that ship.

The five shipped roles are on that page too. You can rewrite the text of any of their prompts and add
prompts of your own to them. You cannot rename them, move them to the other stage, or delete what
they ship with: their names are already in your settings, in sessions that are open, and in every
round this product has recorded for you — and the review server reads none of those from your
configuration, so a page that let you change them would be showing you something no round would do.

Everything saves itself a moment after you stop typing. At most five roles are active per stage — a
role you add while five are already active arrives switched off, so what the page shows is what will
run — and the last active one in a stage cannot be switched off, because a stage with nothing in it
would produce a review with no reviewer. **Removing a role asks first**, and takes the prompts you
wrote in it away with the role.

With *This side* on, your roles belong to the side you are on, like your rounds and thresholds. The
prompt text does not: a question you wrote is one question, wherever you ask it.

**This needs coai-mcp 0.19.0 or later.** An older one never reads roles at all: they would sit in the
panel and run in nothing. Both the page and the panel say so, naming the version you have.

**Each stage box now sits beside the price it pays for.** *reviews plans* is next to the in rate and *reviews code* next to the out rate, instead of the two sharing a line directly under the model — four lines below the vendor's own checkbox, where all three read as one group of three although the top one is a different kind of decision. A Team-server reviewer has no prices here (its CLI runs on the server, on the company's subscription), so its two boxes keep a line of their own.

**The spending tab's total says what its time actually is.** It used to end in a bare duration, which — read under cards that each say *38 s total · 12 s average* — looks like it might be how long the window lasted. It is not: it is every reviewer run added together, so three reviewers running at once for ten minutes put thirty minutes into it. The line now says it is a sum and across how many vendors, gives the average per run, and names the vendor that spent the longest. With one vendor there is no "longest" to name, so it is left out.

**The log names the model for every reviewer, not just two of them.** Codex, Gemini, Claude and Antigravity each passed the model to their CLI and then recorded nothing, so a round could say *who* reviewed but not *with what* — for exactly the vendors people ask about when a review is slow or weak. All six record it now. **And a local reviewer names the reasoning effort it ran at**, beside the model: `local/Architecture · qwen3.5:latest (effort: high)`. A reviewer that applied no effort says nothing rather than claiming one, which is every hosted vendor — none of them takes a reasoning flag here, and Antigravity's effort is part of its model name rather than a setting beside it. The round's own log line carries both as well, for when the panel is closed.

**The review roles come from one file now, and nothing you see has changed.** The five roles and
their twenty-five prompts used to be written out twice — once in the server's source, once in the
panel's — with a test that read one program's source with a regular expression to check it still
matched the other's. That kind of test breaks when somebody reformats a file, is blind to any field
it was not taught about, and goes quiet rather than red when it stops matching. Two lists of
twenty-five stay level that way for a while and then quietly do not.

There is one file now, `shared/builtin-roles.json`, belonging to neither half. The server embeds it;
the panel's copy is generated from it, and a test reads the file itself and fails if the two ever
differ — including the test that fails when somebody edits the file and forgets to regenerate. The
help page's prompt list is generated from the same place.

The same file is what lets a coai-mcp from `0.19.0` onward run review roles you define yourself. The
panel cannot write them yet; that is the next release, with the page to manage them.

**Today, All dates and Clear look like the buttons they are.** The three were painted with the secondary button colours, which in a dark theme are the tone of the text beside them — so they read as labels until somebody pressed one by accident. They take the same blue as every other action now. The pager's ◀ Newer / Older ▶ stay subtle on purpose: they move between pages, like the tabs, rather than changing what the table shows.

**And every button on that page answers the pointer.** It had no hover state at all — colour was the only thing saying a thing was pressable, which is exactly the signal a high-contrast theme flattens. Found by the review gate on the change above.

**The round limit's box lines up with the four above it.** Its explanation — *worked out: at most 4 waves × 10 min* — was sitting on the same line as the box, squeezing the number out of the column the other four settings make. The explanation is a line underneath now, where every other description in the panel already was.

## Server 0.20.0 — 2026-09-13

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the time; this is what its commits say shipped, not what somebody wrote while shipping it.

**The log names every model, and the effort it ran at.** A round used to record its vendor and its role and leave the model to be guessed — which was wrong twice over, since escalation and Team servers both change it.

The local reviewer now takes the first slot, because it is the slowest and the round is only as fast as its last answer.

## Extension 0.38.4 — 2026-09-12

**Chat cards are priced now.** The price table was built from the models your REVIEWER rows select, and a chat is switched between model presets that select their own — so a card read "no rate set for this model" for a model the published table prices perfectly well. Both lists are asked now.

**And the vendor a chat row belongs to is written down when the line is written.** It was resolved from the preset list when the page was drawn, which meant editing a preset moved a year of history to another vendor in a ledger that is supposed to be append-only. Lines already on disk carry no such field and are still resolved the old way, which is the best answer available for them.

## Extension 0.38.3 — 2026-09-12

**The spending tab uses the width it has.** Reviewers and Chat sit side by side when the panel is wide enough to hold both at the width the cards already had, and stack when it is not. The page decides, so dragging the panel narrow and wide again needs nobody to redraw it — and the rule between the two halves belongs to the stacked layout, since side by side the gap is the separator.

## Extension 0.38.2 — 2026-09-12

**The chat section reads like the reviewers above it.** It shipped as a table; it is cards now, with the same bar, and what a reviewer card has no equivalent of — the two rates, what the pair has cost all time, and the two counts — sits under it in the same quiet line the durations use there.

**And it names the vendor.** A chat records the id of the model preset in force, which is a generated string like `preset-mtwxbymp-4`; the section above it is per vendor, so the page named the same three vendors two different ways. The preset knows its runtime, and that is resolved when the page is drawn — so every line already on disk is named correctly too, and two presets on one vendor and model are one card.

**A second rule at the bottom, and one line under both.** *What has this cost me* is one question whichever half of the product spent it. The bill and the estimate stay apart across that join, as they do inside each half.

## Extension 0.38.1 — 2026-09-12

**A chat row that is part billed and part not now shows both numbers.** One turn the vendor priced used to make every unpriced turn beside it read as free — the row said $0.50 for $11.50 of work. The bill and the estimate are kept apart and shown as both, the way the reviewers section above already writes them.

**And the section is read in one pass.** It walked the whole ledger once per row and then did the entire sum again for the total, which on a year of history is seconds of a frozen panel on every window button.

## Extension 0.38.0 — 2026-09-12

**What each AI has used now counts the chat as well as the reviewers.** It read one ledger — the server's, one line per reviewer — so a day spent asking a second model cost nothing on the one page that adds money up. The tab has two named sections with a rule between them: **Reviewers**, the cards as they were, and **Chat**, a row per vendor AND model, since a conversation switches model and a rate belongs to a model. A chat row carries both rates, what it cost in the window, what it has cost **all time** whatever window is chosen above, and two counts. Each section totals itself: the two ledgers are written by different programs and must not be added up by eye.

**And two counts nothing recorded before.** *Asked* is how often **CoAI: take the question** and **CoAI: add the question** were used; *Opened* is how often a chat was opened at all, by any of its five doors. Neither could be worked out from what was on disk: a turn is written when a turn FINISHES, and *add the question* normally finishes none — it fills the composer and stops. So an invocation is now written down when the command is used, before anything can refuse it, in a ledger of its own.

## Extension 0.37.5 — 2026-09-12

**A preset replaces an instruction you edited by hand.** Type over the role or the question in the composer, press a preset, and the preset wins — it used to leave the box exactly as it was and say the box held something you had written. The swap matched the old instruction byte for byte at the front of the box, which is the whole box until somebody writes over it and nothing at all afterwards. It cuts at the service lines instead: everything above the language line is the instruction, whoever wrote it, and everything from there down is kept byte for byte — a passage captured a second time, a question added under the fence, a sentence edited into the material all survive the press.

## Extension 0.37.4 — 2026-09-12

**The first prompt press after a model change lights its button again.** Pressing a preset sends the new text of the composer first and the description of it — the marks, the lit button — second, and in between the box held new words under old marks: which is exactly what somebody deleting the instruction looks like. The page reported it gone and the panel un-lit the button it had just lit, so the first press did nothing visible and the second worked. A half of the instruction now counts as edited away only when the PERSON typed — the panel knows what it wrote itself. Emptying the composer still darkens both buttons, because an empty box holds neither half.

## Extension 0.37.3 — 2026-09-12

**A preset button is lit only while its words are the instruction in force.** Choose a model by hand in the two dropdowns and the model button above them goes dark unless it names that exact model — it used to stay lit for a vendor whichever of its models you picked. Edit the instruction out of the composer and the button that put it there goes dark too: the prompt button owns its words, and a model preset owns the role it added.

**A button to empty the composer**, next to Send and a clear gap away from it, and disabled while a turn is running. **And the two steppers have icons** — a magnifier for the size, a sun for the tone — so four identical buttons in a row are no longer a row you have to remember the order of.

## Extension 0.37.2 — 2026-09-12

**The line under a marked answer is dash-dot**, which is what was asked for — CSS has dashed and dotted and nothing between them, so it is painted rather than bordered. **And the controls above an answer and below it are the same size**: the row above shrinks and dims what it holds, the row below did not, and the two Copy buttons came out visibly different.

## Extension 0.37.1 — 2026-09-12

**Copy and Carry nothing above are under the answer as well as above it.** An answer can be a page and a half, and the top of it is not where you are when you finish reading.

## Extension 0.37.0 — 2026-09-12

**Carry nothing above.** A long conversation is re-sent in two places, and paid for in one: a Team
server holds nothing and is handed the whole thing every single turn, and switching model hands the
next one everything said so far. Ten turns about one subject followed by a question about another
means the second question arrives wrapped in the first.

The button is on the last answer. Press it and a dash-dot orange line is drawn under that answer: from
then on, a model you switch to and a Team server are given only what is below the line. **Nothing is
deleted** — the conversation stays where it is, whole, and you can scroll and copy it as before.

It is not "forget this", it is "do not carry this onward". The local model you are talking to holds
the conversation in its own process and keeps every word of it.

Press it again further down and the point moves there; there is nothing to undo, because the mark is
a position rather than a state, and only the current one is ever drawn. It survives a window reload
with the conversation — and after one, the first question carries only what is below the line.

## Extension 0.36.6 — 2026-09-12

**Three right-click items, each named for what it does.** **CoAI: default** asks the model you
ticked as main straight away. **CoAI: choose** puts the turn in the composer, so you can change the
model or the prompt and press Enter yourself. **CoAI: take the question** hands the question Claude
Code is asking YOU to a second model, and **CoAI: add the question** joins it to what your
composer already holds instead of replacing it. None of the three consults **When to send** — each says in its
own name what it will do. The keyboard shortcut keeps that setting, where its name promises nothing
either way.

**A chat tab knows which session it came from.** Claude Code writes the conversation's name into its
own session file, and a shortened form of that name is what you see on the tab — so the two can be
joined. Two sessions waiting for an answer in one folder used to be a flat refusal; now the one your
tab is showing wins. It still refuses everything it genuinely cannot tell apart, and says which: a
name that matches neither session, a name that matches two, and two workspace folders that each
have a session by that name.

**Asked — the button that remembers what you asked.** After a few hours a chat tab has lost the
thing it is about: the question that started the work has scrolled far above, and you end up asking
your assistant what it is working on. The words never went anywhere — Claude Code keeps every one of
them.

**Asked** is at the top right, beside the ± controls. Press it and what you wrote opens above the
conversation, pinned outside the scrolling part, so it stays where it is no matter where you are in
the thread, with an orange line under it so it does not blend into the answers. `‹` and `›` step
through every turn you typed, oldest first, and are not there at all when there is only one. Press
it again and it folds away over half a second rather than all at once. A chat opened from a file has
no session behind it, so it has no button.

It says why when there is nothing, rather than showing you an empty box: no session file, no folder
open, two sessions here sharing your tab's name, a conversation you have not written in yet, or a
session file that has since been deleted are five different situations and it names the one it
found. It reads afresh every time you open it, because the window this is for is still being typed
into. What it shows is your own words as you wrote them — a turn an extension prefilled is still
yours, and a slash command is unwrapped to what you typed.

**Both work in a window with no folder open**, where Claude Code runs in your home directory.
**Take the question** used to answer *"Open a folder first — a Claude Code session belongs to one"*,
which is not true; if that is how you work, it had never worked for you.

**And the question you are handed is the one your tab is asking.** When exactly one session had an
unanswered question it went to whichever tab asked, and a question you had INTERRUPTED counted as
answered — so you could be told nothing was waiting while the question sat on your screen with its
Submit button, and be handed another conversation's question instead. Of several questions in one
session it takes the newest one still open, never simply the newest.

**It stays out of the way while it works.** The session is streamed rather than read whole, and only
the file your tab belongs to is read past its name — a folder holding weeks of sessions is not
loaded into memory to compare a title. The two hundred earliest turns cross to the page, each cut at
eight thousand characters and saying where it was cut. Your tab finds its session file once, while
its name still matches, and keeps it: Claude renames a conversation as it goes on, and a file does
not move.

## Server 0.19.0 — 2026-09-12

> Reconstructed on 2026-09-17 from the commit record. No notes were written for this release at the time; this is what its commits say shipped, not what somebody wrote while shipping it.

**Your own review roles, composed onto the shipped ones.** `COAI_ROLES` adds roles this build has never heard of, with their own prompts. The built-in catalog became a seed file rather than a C# array, so a person's roles and the product's are the same kind of thing. A `COAI_ROLES` this build cannot read says so instead of falling back silently, a null inside it is a refusal rather than a crash, and a role id names an environment variable — so it carries no hyphen.

**A reviewer's launch can be confined to what it was handed.** With it: a renamed file still reaches the reviewer, a filename that is itself pathspec magic no longer decides which file's diff comes back, and one deadline covers the write, the read and the wait rather than three that could each be the one that fired.

## Extension 0.35.0 — 2026-09-11

**The chat opens from any file.** `Ctrl+Alt+A` and the right-click item used to work only inside
Claude Code's own panel. They work in an ordinary editor now — a `.md`, a `.cs`, anything you can
open. Select a passage and press the same keys, or right-click it.

There the selection is read straight out of the editor instead of being copied through the
clipboard, which is the whole difference: it is instant, your clipboard is left alone, and nothing
is synthesised that could land in another window. With nothing selected it sends the whole file,
and asks first when the file is a big one. The conversation is named after the file, and a second
question about the same file continues the same conversation — while two files that happen to share
a name never inherit each other's.

**A second stepper, for the tone of the text.** Beside the one that changes its size: `−` `+` with
the current step between them. Zero is your theme's own colour and changes nothing at all. Upwards
the text moves away from the background — whiter on a dark theme, blacker on a light one; downwards
it dims through a warm cream towards grey. It is one setting, `coai.textTone`, shared by every
ConnectOtherAIs page and synced to your other machines, like the text size beside it.

**Take the question Claude Code is asking.** When it stops and asks you something with options,
that box cannot be selected — so there was nothing to copy and a screenshot was the only way.
**Take the question to another AI**, in the right-click menu and the command palette, reads the
question out of the session file instead: every question in it, every option, every description, as
text, straight into the composer.

It refuses rather than guesses. When nothing is waiting for an answer it says the last question was
already answered, instead of handing a solved problem to a second model — and a question still
waiting is taken even if a later one has been answered since. If two sessions here are both waiting, it names that
rather than picking one. If it cannot read the file, or the session format has changed under it, it
says which and where — never silence.

## Extension 0.34.0 — 2026-09-11

**The chat is its own feature.** It used to run on the reviewer rows — the models you had configured
for the review gate — so switching a reviewer off took a conversation with it, renaming one orphaned
a preset, and every list in the chat read as a list of somebody's reviewers. A model preset now
carries everything it needs: the vendor, the model, where the CLI is, and the endpoint; for a Team
server it names the server and the vendor on it, and the address and the key come from the *Team
servers* section. Nothing in the chat reads a reviewer any more, and a test fails the build if
anything starts to.

**The composer shows what is in it.** A tab opened from a selection looked empty and was not — it
held the whole opening turn, drawn in a layer that was only painted when the extension pushed a
draft into it. Never on opening, and never as you typed. It is painted now whenever the words
change, and the two layers scroll together.

**You can read your own turn.** Who the model is being told to be is one colour, what it is being
asked to do is another, and the three lines that are neither — the language instruction, the note
about the text below, the fence — are underlined and dimmed so your eye steps over them. The same
marking stays on the question after you send it, in the colours it was asked with, even if you
switch model afterwards. A preset button wears the colour of the half it changes, so pressing one
shows you which words moved.

**A model button and a prompt button stop treading on each other.** Each swaps its own half of the
instruction in the text that is actually in the box, keeping everything after it exactly as it was —
the language line, the fence, the passage you captured, and anything you added under it. Choosing a
model changes who is answering; choosing a prompt changes what is asked; neither waits for a process
and neither disturbs the other. If the switch itself is refused, the button goes back to the model
that is answering and your words are left alone.

**The model you pick is applied at once.** The pressed button used to wait for the old process to be
disposed and a new one to start — seconds, sometimes, and longer while an answer was still arriving —
so pressing a model looked like nothing had happened. The button is your choice and it is drawn
immediately; the dropdown under it goes on naming the model that is actually answering.

**Models take a `main` tick, like prompts.** Exactly one, and the last one cannot be turned off. A
captured passage opens on the ticked model and the ticked prompt with both buttons already pressed,
and a ticked preset opens on its own model rather than on the one the panel remembered.

**Send moved** to the end of the line that names the model, so the box is the full width of the
panel.

**Switching the model in an open chat works again.** It had stopped the day the picker became two
steps: the page sends the provider and the model, and the half that receives them was still reading
the single value from before, so every switch was discarded in silence and the dropdown went back to
what it had been. Both halves were tested, each against its own idea of the message, and neither ever
met the other.

**Adding a model asks, instead of guessing.** *Add a model* opens the same kind of chooser as *Add a
reviewer*: which vendor answers — each named with what it reaches — then which of that vendor's
models, then a name for the button, then a starting prompt if you want one. Cancelling one of the
first three writes nothing at all; cancelling the last one means you did not want a starting prompt,
and the preset is saved without one.

**A model that is no longer offered is refused by name, not swapped.** Press a preset for a model a
vendor has since stopped offering and the chat says so, instead of quietly running a different one.

**A saved model this build cannot read is named.** Presets written before a model preset carried its
own vendor cannot be repaired without reading the reviewer list, which the chat no longer does — so
the presets tab says which ones they are and asks you to add them again, rather than passing over
them in silence.

## Extension 0.33.1 — 2026-09-11

**Add a model works.** It was not doing nothing — it was writing a preset with no reviewer named, and a preset that names no reviewer names nothing that can answer, so the list dropped it on the way back to the screen. Every press left a row in your settings that nothing could show, edit or remove. A new model preset now opens on the first reviewer that can chat, which you change on the row; with no such reviewer configured the button says so instead of writing something invisible, and the rows the old behaviour left behind are cleared when the tab opens.

**And only one prompt can look like the main one.** Ticking a second left both ticked on screen while the file held one — what was saved had been right all along, but the page is deliberately not redrawn while you type, and that rule had swallowed the one control whose whole effect is on the rows it is not in. A checkbox has no caret, so it is redrawn now.

## Extension 0.33.0 — 2026-09-10

**The chat section in the sidebar catches up with the tab.** Two of the plans behind the chat named the panel as a surface and shipped only their tab half, so the section had stood unchanged since the morning it was written while the tab gained a picker, presets and a CRUD tab of its own.

*What to ask about the selection* is a **picker of your saved prompts** rather than a box holding a copy of one — the words are edited in the presets tab, and a box here was a second place for them to live and a first place for them to disagree. Under it is the prompt that will actually be sent, because a prompt nobody can see is a prompt nobody corrects, and **Edit presets…** beside it opens that tab. The command had been registered since presets shipped, named in no menu and reachable only from the command palette.

*Which model answers* asks the **provider first, then which of its models** — the same two questions the chat tab asks, which is what its plan’s Definition of Done said and what its record did not mention was missing. The provider list is built from the panel’s OWN catalog: the codex and agy CLIs’ discovered models and a Team server’s allowlist are already in hand here, so a row whose models are discovered offers all of them rather than only the one it is set to. A saved value naming a model the provider no longer offers is shown and marked, never silently swapped; an empty second box means whatever that reviewer row is set to, which is what every chat used before.

**The model you pick in the sidebar is the model that answers.** Three of the four model lists are FETCHED — what the `codex` and `agy` CLIs list on this machine, and what a Team server allows — and every one of those fetches happens in the panel. The chat command cannot repeat them to open a tab, so it had been working from "the model each row is configured to" and nothing else. That was invisible while the sidebar offered a flat list of rows; the moment it offered a real choice, picking a discovered model would have opened the conversation on a different one. The panel now leaves what it found where the command reads it.

**And choosing a provider clears the model chosen under the one before it**, so the two halves cannot describe a pair nobody selected. A prompt deleted in the presets tab is shown in the picker as deleted, with what is being sent instead, rather than quietly reading as the main one. A dropdown also stops holding the panel still after you choose in it — that pause exists to protect text you are in the middle of typing, and a dropdown has none, which is why the model list beside the provider re-fills at once now instead of when you click away.

**A chat opens on a fresh installation again.** `coai.chatModel` is empty by default — the option reads *The first one that can answer* — and an empty value resolved to no provider at all, so the keybinding answered with a refusal that had a leading space and no name in it. It resolves to the first reviewer that can answer, which is what the option has always said.

**And a Claude model is no longer offered through Antigravity.** That subscription bundles Gemini, Claude and GPT-OSS behind one CLI, so Claude models are selectable there — and selecting one spends a metered quota to reach a model that is already on an unlimited plan through its own CLI. Fifty runs of the 2026-09-01 comparison campaign were lost that way, invisibly. The chat picker does not offer that combination now, on either surface.

**A provider that is gone no longer lends its models to the picker.** With a reviewer row removed while it was the chosen one, the first row’s models filled the box beside it and offered a pair nobody had chosen; the saved model is shown as unavailable instead.

## Extension 0.32.3 · Server 0.18.17 — 2026-09-10

> **0.32.0, 0.32.1 and 0.32.2 do not exist.** The change below landed with the manifest already at
> 0.32.3, and the number is left as it is rather than rewritten after the fact — a version that was
> in `main` for a day is not a number to reuse. Nothing is missing between 0.31.22 and this.

**Shared instructions work with Claude Code and Codex.** The panel recognizes the neutral rules
layout and still warns about an older local snippet. Distributed gate text is built from the pinned
canonical source; an interrupted generation recovers on the next build.

**The gate reads the neutral layout too, which is the half of that change the notes above did not
mention.** `coai-mcp` sampled a repository's rules from `.claude/rules` and `.cursor/rules` only, so
a repository that had moved to the shared layout looked to a code round like a repository with no
written rules — and a round with nothing to judge against correctly drops its *Conventions*
reviewers. It now also reads `.agents/rules` and the canonical `common`, `csharp`, `rust` and
`typescript` folders under `.agents/conventions`, and counts `.agents/PROJECT.md` alongside
`CLAUDE.md`, `AGENTS.md`, `GEMINI.md` and the Copilot instructions. A mount that carries research and
project text as well is not treated as a rules folder wholesale: only the canonical rule directories
are sampled, and *this mount is empty* is now decided by whether any rule file was actually found
under it rather than by whether the directory has bytes in it.

**Every build regenerates the distributed gate text.** `prepare-gate` runs before compiling, before
the typecheck, before the bundle and at the head of `npm test`, so the snippet the panel hands out
cannot drift from the pinned canonical source between one build and the next.

## Extension 0.31.22 · Server 0.18.16 — 2026-09-10

> This one carries **0.31.19, 0.31.20 and 0.31.21 as well**. Those three were written down and
> versioned but never tagged, so nobody outside this repository ever received them — Ctrl+F in the
> three webviews, the sidebar prompt that stays typed, and the chat tab's own icon are all in this
> release, and their sections below are kept as they were written rather than folded in here.

**A code round reviews what your branch changed, not what `main` did while you worked.** The diff
went to the reviewers against the TIP of the base branch, so anything merged after you branched
arrived as something YOUR branch had deleted. Measured on 2026-09-08: two vendors independently filed
the same Blocking finding saying a release branch had deleted three source files and reverted the
extension a version — none of it true, the branch had not touched them — and three of that round's 24
gating findings were about work somebody else had merged, in a round that had cost 932k input tokens.
It is a merge-base diff now, so a busy repository stops turning other people's commits into your
phantom deletions.

**A round that reviewed less than it was asked to says so, to the AI that asked.** A code round in a
repository with no written rules drops its *Conventions* reviewers, which is right — a conventions
pass with nothing to judge against invents a standard. It used to say that only in the server's own
log: the caller got a shorter round and no sentence explaining it. The reason travels back now, and
it is worded as a statement rather than a failure. Each omitted role carries its OWN reason, derived
from the rule that dropped it, so a filter added later cannot make the gate say the wrong thing with
complete confidence.

**A conversation says what it has cost.** Beside the model picker, updated as answers arrive — which
is where you decide whether to ask again or start fresh, and that decision is the one the number is
for: each question carries the whole conversation with it, so it is billed for the ones before it. A
figure worked out from tokens wears a tilde, because only one of the three vendors reports what it
actually charged.

**Paste a picture into a question.** A screenshot from the clipboard goes into the composer, shows
itself there, and travels with the next question you send. It works with the models that were
measured to read one — if the model you have chosen cannot, the tab says so by name instead of
quietly sending the words alone.

**Ask the other model the same thing.** Switch the model after an answer you did not like, and the
Send button becomes *Re-ask · <that model>* — press it, or press Enter on an empty box, and the
question goes to the new model with the conversation behind it and without the answer you rejected.

**Your prompts and your models, saved by name.** The single prompt in the sidebar has become a list
you build: give each one a name, tick the one to use when a capture sends by itself, and they appear
as buttons above the composer — models in their vendor's colour, prompts in another. **ConnectOtherAIs:
Edit chat presets** opens a tab with both lists and a prompt box big enough to read a prompt in;
everything there saves as you type. Whatever you had written in the old single prompt became your
first named preset the first time this version read it.

**`Ctrl+Alt+A` works in a WSL window.** It used to answer *copying the selection needs Windows* —
which was not true of the machine it said it on. The editor window is a Windows one; only the
extension lives inside the distro, and the helper that presses `Ctrl+C` for you is one hop away. It
is asked for now, and the round trip takes about a second. On macOS and on a Linux box that is not
WSL the keybinding still says so and points you at the right-click menu, which works everywhere.

**And when a copy does fail, the message says what actually happened.** Every failure used to read
*nothing was copied — select the text first*, including the ones where the helper never started or
never finished. A helper that could not be reached, one that was still running when we gave up, and
one that ended badly each say so in their own words now, with what the system itself said. The old
sentence is kept for the one case where it is true: the helper ran, and the selection was empty.

**With *Separate settings for each side* on, a chat uses the CLI that side has.** It was reading the
shared list, so a WSL window could launch a Windows shim — and on a machine where `codex` in WSL
resolves into the Windows npm folder, that is not a hypothetical. The same was true of the settings
file the review server reads, which decides what your *reviewers* are launched from.

**A vendor CLI left behind by a force-kill is cleaned up under WSL and on Linux.** The sweep that
runs at start-up only knew how to ask Windows; anywhere else it gave up and kept the record, so a
signed-in CLI could go on running with nobody to stop it and the same row was retried every time.
It asks this side now, re-checks that the process really is the one it wrote down, and leaves
anything it cannot prove alone.

**Choose the provider, then the model.** The list under a chat used to be your configured reviewers,
each showing the one model it happened to be set to — so picking a different model meant leaving the
conversation and editing a reviewer. There are two lists now: who answers, and which of their models.
Claude offers its three; a row whose model list has to be fetched still shows the one it is set to,
which is what the old list showed anyway.

**Every answer says which model gave it**, in that model's own colour — the same colour it has in the
rounds list and on its reviewer card. Switching models mid-conversation has always carried the
thread across, so a tab could hold answers from two of them looking identical; now the one you
switched away from and the one you switched to are told apart at a glance.

**A turn can be stopped.** While an answer is coming there is a *Stop* beside *Thinking…* — for the
question you saw was wrong the moment you sent it, and for the one that is taking far longer than it
should. It stops the turn it is showing and no other, so a press that lands late cannot end the
question you asked afterwards.

**What a conversation cost you is written down now.** Asking another AI has always spent real
money — a chat turn carries the whole conversation with it, so question five is billed for one
through four — and until now nothing recorded it anywhere. Every turn is written to a ledger of its
own: which model answered, its tokens, what it was billed, how long it took.

**And the review-rounds log shows them.** The table has a new **Kind** column and a matching filter:
*review* for a round, *conversation* for a chat turn, both priced through the same table, so the
question “what did today cost me” has one place to be answered. A conversation leaves the
repository, branch and stage columns empty, because a chat is not held against a branch. As
everywhere else here, `~$0.42` is what the tokens work out to and `$0.42` is what a vendor actually
charged.

**A turn you STOPPED is in the ledger too**, and so is one that failed. Those cost money as surely
as an answer does, and they are the ones worth finding. Where nobody told us what a turn cost, the
row says so with a dash rather than a zero — unreported and free are different things.

**Answers read like answers.** Headings were hashes, lists were dashes, code was backticks and a
link was its own address in brackets — everything a model wrote as Markdown arrived as Markdown. It
is rendered now: headings, numbered and bulleted lists that nest, code in a code face and in its own
scrolling box, tables, quotes.

**Links are blue and they work.** A web address opens in your browser; a file a model names opens in
the editor at the line it named, if that file is really in this workspace — and if it is not, the tab
says so instead of doing nothing. Anything else keeps the words and loses the link. An address a
model merely mentioned in a sentence is not turned into a link at all.

**You are on the right, the answer is on the left**, each behind an edge in its own colour, and a
line closes every answer — so finding where one ends no longer means reading to the end of it.

**Every answer can be copied as the Markdown it arrived as**, which is what you want when it goes
into a plan or an issue. Selecting the page still gives you what the page shows.

**The text is brighter and has room to breathe.** It was the colour of a button label, packed at the
editor's interface size.
**The box you type in stays where you put it.** It used to scroll away with the conversation, so
asking a second question meant scrolling back down to find it. The composer, the model picker and
the hint are pinned to the bottom of the tab now, the conversation scrolls above them, and there is
a **Send** button beside the box for anyone who would rather click than press Enter — locked at the
same moments the box is, because a second turn down the same pipe would interleave with the first.

**A new answer no longer drags you away from what you were reading.** The tab opens looking at the
last thing said rather than at the top, and an answer that arrives scrolls itself into view only if
you were already at the bottom. Scroll up to re-read something and the conversation stays where you
put it — including if the answer lands in the moment between your scroll and the screen redrawing.

**And when it stays put, it tells you something arrived.** A *Jump to newest* button appears over
the composer when an answer lands while you are reading further up, takes you there in one press,
and disappears again — either when you press it or when you scroll back down yourself.

**The box grows with your question.** It starts at three lines and stretches as you type, up to
about a third of the tab's height, and only then scrolls inside itself; it shrinks back when you send
or delete. If it grows while you are reading the last answer, the answer stays in view rather than
sliding behind the box.

**The captured text no longer has a scrollbar of its own.** There were two on the page. The passage
was boxed in because a long selection would otherwise push the composer off the screen when the tab
opened; with the composer pinned, nothing can push it anywhere.

**The chat tab had never used its own styles.** Its stylesheet began with a line that CSS does not
allow where it stood, and a browser reading it threw away the rule that followed — the tab's
margins, its font, its background and the text size you had chosen, all of it, on every open. The
size only appeared when something unrelated happened to push it. Fixed, with a test that fails the
build if any rule on that page is ever swallowed again.

**Reloading the window no longer throws away your conversations.** Every open chat tab comes back
with its questions and its answers, and a line saying it was closed by the reload. The model behind it
is genuinely gone, so nothing is running until you ask again — and that first question carries the
whole conversation across to a new session, which is said out loud because it is what it costs.

**The help describes the tab that shipped, in all five languages.** Everything above arrived over two
days, and *Chat with other AI* in the help still described the tab as it was before any of it. The
article now covers the picker, the presets, the re-ask, the picture, the running total, the rendered
answers and the Stop — in English, Русский, Українська, Deutsch and Español, rather than in English
with four translations quietly a version behind. The extension's README gained the section it never
had: the chat was the one thing this extension does that the README did not mention.

## Extension 0.31.21 — 2026-09-09

**A chat tab looks like a chat tab.** It wore the same generic icon as everything else in the editor,
which is no help at all when three conversations are open side by side. It carries this product's own
green glyph now, in a light and a dark version, because a tab icon cannot read your theme.

## Extension 0.31.20 — 2026-09-09

**The prompt you type into the sidebar now stays typed.** *What to ask about the selection* was
saving only when you clicked away, and the panel rebuilds itself whenever a probe, a version check or
any other setting moves — several times a minute, none of it your doing. Whatever you had typed died
with the page. It is written as you type now, and the panel will not rebuild itself underneath a box
you are working in.

## Extension 0.31.19 — 2026-09-09

**Ctrl+F works.** The chat tab, the rounds log and the help page each open with the editor's own find
bar now — a transcript of answers and a table built to be searched had both been pages nobody could
search, because a webview only gets that bar when it is asked for one.

## Extension 0.31.18 · Server 0.18.15 — 2026-09-09

**The log stopped sending every finding it has ever recorded, and started counting in SQL.** Reading
the rounds database answered **3.83 MB**, of which the rows themselves were 0.05 MB — the rest was
3 484 findings, shipped for every round although the page opens them one at a time. It now sends the
rounds and their counts, and fetches a round's findings when somebody opens its row.

**The table pages, two hundred rows at a time**, with Newer / Older under it and a line saying which
rows those are. Under that, what the database counted over the whole table: how many rounds, how many
findings, how many accepted, rejected and gating. Counted by SQL, not by the length of what was sent.

**An opened row is honest about all five things it can be.** It used to draw a blank for four of them,
and a blank reads as "this round was clean". Now it says whether it is reading, whether the read
failed and offers to try again, whether the round genuinely found nothing, and whether the database
has no record of it at all.

**Paging is keyed, not counted**, so a round finishing while you are on page two cannot make a row
appear twice or vanish — and the key is a pair, because two rounds can start in the same second.

**Either half can be older than the other.** A new extension asks a server that cannot page and gets
yesterday's answer — with the same three hundred rows it always had; a new server asked without the
flag answers yesterday's shape. Nothing goes silently empty in the field.

## Team server 0.5.6 — 2026-09-09

**Your spending page can now tell the gate apart from asking.** Reviews and conversations go to the
same vendors and cost the same money, so one total answered neither question. The *Team servers*
block shows both under its vendor rows — *reviews: 12 · 41k tokens · conversations: 3 · 2k tokens* —
and says nothing at all in a window that has only one of them, because "no conversations" is an
absence and a zero is a measurement.

**A conversation now says what it is, instead of being recognised by what it lacks.** Chat turns
have been telling this server apart from reviews by carrying no reviewer role, which worked and was
an accident: the day anybody tightened that check, every conversation on every machine would have
stopped with a message about roles. A turn carries `kind` now, the server reads it, and a client
too old to send one is still read as a review — which every one of them is.

**A review nobody is waiting for stops holding an account.** If the window that asked is killed —
the editor quits, the laptop closes — nothing can tell this server so, and the job went on sitting
in the queue, or ran to the end of its budget and answered into nothing. It is dropped now when
nobody has asked about it: three minutes for one still queued, which has cost nothing, and ten for
one already running, which has already been paid for and is not thrown away over a network blip. The
message says which, because "nobody was listening" and "the vendor was too slow" send you looking in
opposite directions.

**Pressing send twice after a lost connection no longer costs two slots.** When a request arrives and
its answer does not come back, the extension repeats it with the same name for that turn, and the
server hands back the review it already made rather than starting a second one on a shared account.

## Extension 0.31.17 — 2026-09-09

The client half of the above: every chat turn carries its own name so a retry is a retry, and the
*Team servers* spending block renders the conversations-against-reviews line when a server is new
enough to send it. A server that is not sends nothing, and the block looks exactly as it did.

## Extension 0.31.16 — 2026-09-09

**The Review rounds page has its findings back.** It had none — no list of what was found, no
accepted/rejected counts, and the Today/Week/Month buttons took eight seconds to do nothing. One
cause: the process fan-out rebuilt its whole buffer on every line nobody had subscribed to yet, so
reading the rounds database took 19.7 seconds for output that had arrived in 0.4, and the reader
gave up and threw the answer away. The buffer is appended to now. The read is 0.2 seconds, and the
page draws what every round found and what was decided about it.

## Extension 0.31.15 — 2026-09-09

**A Team server can answer a chat now.** Pick one of your Team server's models in *Chat other AIs*
and the passage goes to the company subscription instead of a CLI on this machine — the same queue
your reviews go through, the same accounting, and no vendor CLI to install.

It works differently from a local model and the page says so before you choose it. A server holds no
conversation: it answers one question and forgets it, so every follow-up carries the whole thread
across again and the bill for the third question is the bill for all three. **Three turns is the
limit**, and when you reach it the page offers the local model that does remember. While you wait,
it now tells you where you are — *waiting in the queue, 4 ahead* — because on a shared server most
of the wait is somebody else's round holding the vendor, and an unchanging spinner is the one thing
a busy server and a broken tab look identical as.

**Switching the model mid-conversation was carrying the wrong rules across.** Switching from a local
CLI to a Team server left the conversation thinking its model had a memory: the server was asked the
second question with none of the first behind it and answered as though the thread had restarted,
and the three-turn limit never applied at all. Switching back did the opposite — a local model that
remembers everything was refused a fourth question. Both are fixed, and the rules now travel with
the model rather than with the tab.

**A reviewer row saved before this spring could not chat at all.** Rows are named `<server>-<vendor>`
and the older ones do not record which half the server knows, so the whole name was being sent — and
the server answers *"'remsoftdev-codex' is not a vendor here"*, which reads exactly like a typo in a
setting you never typed. The name is now derived from the row, and older rows work.

**Closing a tab while your question was still being sent left the job running on the server**, using
a slot on the shared account to answer into a window that had gone. It is cancelled now, whichever
moment you close it in.

## Extension 0.31.14 — 2026-09-09

**The panel can tell when a Team server is older than it is.** The server has been putting its API
version on every response since the mechanism shipped — its own design note says the client's check
against that header is the right place to decide what to do about it — and the panel sent its own
number and threw the answer away. It reads it now, and says so in the *Team servers* row when a
server is behind what this extension needs.

It reports rather than refuses, and the asymmetry is deliberate: a server that keeps serving a client
it cannot satisfy corrupts state, so it refuses; a panel that stopped talking to a server it merely
suspects would turn a warning into an outage.

Three states, and the middle one is the reason this took care to get right. A number is what the
server said. Nothing said, on an answer that arrived, is a genuinely old server. Nothing known — no
answer at all, or an answer that is not a number — records nothing and stays quiet, so a dropped
connection cannot make a healthy server look ancient.

Nothing about this is visible while every server is current, which is the point: it exists so that
the day a response shape moves, the panels already installed can say what they are looking at.

## Extension 0.31.13 — 2026-09-09

**All three vendor CLIs can answer a chat now, not just one.** Set `coai.chatModel` — or pick in the
new *Chat other AIs* section — and the conversation goes to `claude`, `codex` or `antigravity`.

The one that could answer was the one whose protocol had been measured. The other two were written
off in a planning note as unable: *claude’s schema differs, codex has no multi-turn stdin*. Measured,
half of that was wrong. `codex` does hold a conversation — through a session it stores and resumes,
rather than a pipe it keeps open — and `claude` holds one exactly as `antigravity` does, and answers
faster than either: 4.5 seconds for the first turn and 1.6 for the next, against 8.0 and 1.4.

**And the panel has a place to set all this.** *Chat other AIs*, beside *Reviewers*: the prompt the
selection travels with as a box you can write a paragraph in (one word, `Explain`, until you change
it), the language the other AI answers in, who presses send, and which model. A reviewer on a runtime
the chat cannot speak to is listed underneath with the reason rather than quietly missing — and a
model you NAMED that cannot answer is shown as chosen and unable, instead of the panel quietly
reading back somebody else.

**Three things about other people’s programs, found by running them.** `claude` says nothing at all
until it is asked — given an empty input it exits without a word — so waiting for it to announce
itself reported a CLI that never started, for one that was working perfectly. A bare `codex` on
Windows means `codex.cmd`, which is not something a program can simply start: it now says *codex
could not be found* before a tab opens, instead of failing at the first question where it reads as
the model refusing. And `codex` conversations are resumed by their own id rather than by "the last
one" — which is the last one on the whole MACHINE, so two chat tabs would have answered each other.

## Server 0.18.14 — 2026-09-09

**A reviewer that waited out its deadline now tells you what to do about it.** A local reviewer that
never got the graphics card reported this:

```
local/Conventions FAILED after 290.0s: exit 69: l Qwen3.5-35B-A3B-Q5_vk128:latest, pid 52068)
```

A sentence beginning mid-word. Nothing had crashed — the reviewer waited its whole five-minute
deadline for an engine that was busy with somebody else's round, which is a normal thing to happen
and has three cures: give the reviewers more time, run fewer local roles per round, or point that
vendor at a second engine. All three were written, printed, and thrown away.

Three things were losing them. The shim writes its progress notes to the same place as its verdict,
and the note came first; the kept portion of that output was cut by character count, so it began in
the middle of a line; and the sentence a person reads was capped at 160 characters, which is shorter
than the verdict — so even when the right line won, everything you could act on was past the cut.
Our own sentences are no longer cut, the kept portion is whole lines, and a progress note is never
mistaken for a reason. A reviewer killed while it was still queuing now says it was still waiting,
instead of quoting a stack frame.

**A review that found nothing keeps its evidence.** An `ok` outcome with zero findings used to drop
the vendor's raw answer, so a round where eight reviewers all answered `{"findings": []}` on a diff
another reviewer found eleven things in could not be asked about afterwards. That answer is kept
now, the reviewer's audit line names the file, and both stages log what they assembled AND what each
reviewer was handed — two numbers that are the same only while nothing between them is broken.

## Extension 0.31.12 — 2026-09-08

**Switching the model in a chat tab now takes the conversation with it.** Both the questions and
the answers: the model you switch to carries on from where the last one stopped, instead of
starting again with nothing.

A vendor CLI keeps its context inside its own process — there is no transcript to hand over and no
session to resume — so the only way across is to say it all again. That happens once, inside your
next question, and never again: from there the new process remembers exactly as the old one did.
Nothing is sent at the moment you switch, so moving a conversation and then not continuing it costs
nothing at all.

What travels is bounded at 60 000 characters, newest first, and if a conversation is longer than
that the turn says so rather than being silently cut by the vendor. A single answer bigger than the
whole budget is cut with a marker instead of dropped. And because the conversation being carried is
another AI's text, it is fenced with a one-time delimiter and every line is indented under whoever
said it: a line inside an answer that reads like a new question cannot become one.

A switch that cannot be made says so instead of leaving you on the old model quietly, and a switch
asked for while an answer is still arriving tells you it is waiting for that answer first.

## Extension 0.31.11 — 2026-09-08

**The rounds log gets its findings back.** The *What it keeps missing* tab was empty and the table
had stopped showing how many findings were accepted and rejected. Nothing was wrong with the data,
and that was checked at every step: the server emitted 207 rounds, 24 blind spots and 205 decisions
in 143 ms, the parser read all of it, and the tab's HTML was built correctly from it — 2968
characters of it, going nowhere.

**One lost message did it, and it stayed lost.** The page is painted without reading the database on
purpose: reading it starts a process, and nobody should wait on one to see their log. The findings
arrive a moment later in a push — and that push was sent blind. VS Code answers *delivered* for a
page that merely EXISTS, which one does from the moment its HTML is set and before its script is
running, and the extension recorded the push as delivered before it had even made it. Every later
tick compared against that record, found nothing changed, and sent nothing. Closing and reopening the
tab was the only cure, and the same race could take that one too.

Now the page says when it is listening and is answered with everything; a push is recorded only when
it actually arrived, so a lost one is simply sent again on the next tick. If a page never speaks up,
the extension keeps pushing at it anyway rather than leaving it blank — and both tabs open on
*Reading the log…* rather than on nothing, so a section that never receives its data says so, on the
page, instead of looking like a section with nothing to show.

This one went through the product's own gate twice, and the code round is worth naming: fifteen
reviewers found that the fix had reintroduced its own defect in its fallback path — pushes at a page
that could not receive them were still being recorded as delivered. Four of them said so
independently, from three different roles.

**Ask another vendor’s model about a passage, without leaving the editor.** Select a paragraph in
your assistant’s answer, press `Ctrl+Alt+A`, and a tab opens — named after that assistant session —
where a different vendor’s model explains it in your language, in a conversation you can carry on.
The same thing sits in the panel’s right-click menu as **Chat with other AI**.

A dense English answer is not always a clear one, and asking the model that wrote it to explain
itself gets you the same words again. Doing this by hand is five steps — select, copy, switch to a
browser, new chat, paste — several times an hour.

**The two doors behave differently, and they have to.** From the keybinding the panel still holds
the keyboard, so the selection is copied for you and the question is asked at once. The menu cannot
do that — closing it takes the selection out of the panel — so it takes what you last copied and
puts it in the composer for you to send. `coai.chatAutoSend` overrules that in either direction, and
the passage is shown at the top of the tab so you can see what is about to be asked.

Four settings are yours: `coai.chatPrompt` (the prompt the passage travels with, one word `Explain`
by default), `coai.chatLanguage` (the language the other AI answers in — English by default, and
deliberately not the language of the help pages), `coai.chatAutoSend`, and `coai.chatModel`. They
are edited in `settings.json` for now; a section beside *Reviewers* comes next.

**What it will not do yet.** Only a reviewer on the `antigravity` runtime can answer a chat, and a
row on any other runtime is refused BY NAME rather than quietly missing from the picker — a model
you NAMED and which cannot answer is never silently replaced by another vendor’s. Copying the
selection needs Windows; elsewhere the keybinding says so and points at the menu, which works
everywhere. Picking a different model in an open tab takes the whole conversation with it — the
questions and the answers both — so the new model carries on rather than starting again; a vendor CLI
keeps its context inside its own process, so the only way across is to say it all again, which the
next question does once and then never again.

The whole thing went through this product’s own gate three times — a plan round and two code rounds,
eighteen reviewers between them — and what those rounds changed is worth naming: the copy helper
now WAITS for your own modifiers to come up instead of forcing them up under your fingers; a
clipboard it could not read (an image, a file) is never written to, because it could never be given
back; and the clipboard it borrows is put back only if nothing else wrote to it while you waited.

## Extension 0.31.9 — 2026-09-08

**A code-review role can be switched off.** Each of the four boxes — Conventions, Architecture,
Security & reliability, Performance & UX-DX — now carries a tick box on its own heading. Unticked,
that role takes no part in the round at all: no reviewer is launched for it, nothing it would have
found is counted, and it lends the stage neither its rounds nor its threshold.

Until now the only way to keep a role out was to lie to a control that means something else — set
its rounds low enough that it never gets a turn. That is not the same statement, it is not readable
as one, and it threw away the number you would want back. The switch keeps the role's rounds, its
threshold and its prompt picks, and returns them unchanged when you tick it again.

The last ticked role cannot be unticked. A code round with no reviewer in it is not an empty round —
a round nobody answered is counted as unresolved, so it would sit open and the next review would be
refused for the wrong reason. The server refuses that round too, because a Team server and a
hand-written config block have no checkbox to look at.

Plan review is not affected: it has one role and no tick box.

**Wants `coai-mcp` 0.18.13.** An older server does not look for the new setting and runs the role
anyway — a failure that reads backwards, because the box says off while the reviewer is the one thing
still working. The Code stage section says so out loud, naming the roles it would run, while that is
true.

## Server 0.18.13 — 2026-09-08

**A role switched off in the panel is a role the round does not launch.** `COAI_ENABLED_<ROLE>`
disables one code role; absent means on, and only the four spellings of false switch anything off —
absent, empty, `no`, a typo and a shell-mangled value all leave the reviewer working. A role wrongly
on costs one extra pass; a role wrongly off is a review nobody performed with nothing saying so.

A disabled role lends the stage neither its rounds nor its threshold, so it cannot keep a stage
running rounds nobody reviews or hold the gate open against a number no reviewer can bring down.
With every code role off, `review_code` is refused before the scope check and before any worktree,
naming the four boxes and the variable. `COAI_ENABLED_PLANCRITIQUE` is refused: this is code review
only.

## Extension 0.31.8 — 2026-09-08

**No two reviewers wear the same colour any more.** With six reviewers configured — three here and
one Team server's three — `local` and `remsoftdev-codex` had the same orange edge, and `claude` and
`antigravity` would have shared a purple the moment both were added.

That was not an unlucky hash, it was the shape of the answer. A name was hashed into six chart
colours; six names into six buckets collide more often than they do not, and a colour worked out
from ONE name cannot know what the other five took. So the promise moved to the list: the palette is
now decided for every configured reviewer at once.

There are twelve colours instead of six, contributed by the extension itself, so each carries a
dark, a light and two high-contrast variant rather than being whatever the theme happens to mean by
"orange". `codex`, `gemini` and `local` keep the blue, green and orange they already had — a mapping
you have learned is not worth invalidating — and `claude` and `antigravity` are pinned before anybody
learns something else. Those five hold their slots whether or not they are configured, so a stranger
never takes blue while `codex` is away.

Every view colours from the same list, the reviewers in your settings, rather than from whoever
happens to appear in the rounds it is drawing. That is what keeps a card, its running round, its
spending card and the log agreeing. A reviewer you have since removed still gets a colour, from its
own name, and it is the only one allowed to look like somebody else's.

Past twelve reviewers the thirteenth repeats. Twelve colours cannot dress thirteen people, and a
grey nobody can tell from an ordinary row would cost more than the repeat does.

**The rounds log names the model.** A reviewer row that has one now reads
`remsoftdev-claude/Architecture · claude-haiku-4-5 — done (3 findings)` instead of stopping at the
role. A reviewer launched without a model — a local engine with none configured — reads exactly as
it did. It is also searchable: the log page's filter reads these rows, so typing a model name finds
the rounds that used it.

**Read it as the model that was ASKED for.** For a local CLI that is the model that ran. For a Team
server it is what your panel requested — the server picks the account, and it does not yet report
back which model answered, so an escalation or a server-side substitution is not visible here. That
gap is the next piece of work, and this entry exists so the number is not read as more than it is.

Rounds recorded before this release name no model, which is the truth about them.

## Extension 0.31.7 — 2026-09-08

**Conventions is its own reviewer now.** There is a fourth box in the code stage, above
Architecture, with its own rounds and its own "passes at or under" — and `Conventions` is gone from
the other roles' dropdowns.

It used to be a prompt that borrowed somebody else's round: round 1 of every code role, and since
yesterday round 1 of Architecture alone. Borrowing was always the complaint — a role with one round
spent it on the written rules and never asked its own question, and whatever the conventions pass
found counted against that role's threshold. Now it has a budget of its own.

**Architecture drops to one round.** It had two because the first was the conventions pass and the
second its own question; take the pass away and the second is the only real round it had.

A repository that wrote no rules down — nothing in `CLAUDE.md`, `AGENTS.md`, `GEMINI.md`,
`.github/copilot-instructions.md`, `.claude/rules` or `.cursor/rules` — has these reviewers skipped,
and the server says so, naming those six so you know where to put some. A pass with nothing to judge against would
invent a standard, which is worse than the review it displaced.

**Wants `coai-mcp` 0.18.10.** An older server has four roles and does not know the fifth, so it
simply will not run it: your code rounds are three code roles instead of four, with the box still
drawn in the panel. Nothing fails — the server reads its gate from its own list of roles and ignores
a key naming one it has never heard of — but a conventions check you can see and cannot get is worth
a sentence, and the Prompts section carries it while it is true.

**Each reviewer now wears its own colour.** The card in *Reviewers* has a coloured left edge, and it
is the same colour that reviewer’s name has in *Active rounds* and in the rounds log — so you can
follow one vendor from where you set it up to where it is running without reading either.

**The gate you see is the gate that runs.** The panel writes a setting into the server's
configuration only where it differs from the default, so that putting a control back removes the
line instead of pinning a stale value. That quietly requires the panel's default and the server's
fallback to be the same number, and for one day they were not: yesterday's release moved every round
and threshold in the panel and left the server's own where they were. A fresh install read *1 round,
threshold 6* off the screen and ran three rounds at threshold 2.

They are the same number again — one round everywhere, six open findings allowed on a plan and five
on a diff. **If you never touched these sliders, your rounds change with this release**: they become
the ones the panel has been showing you. A test now reads the server's two constants out of its
source rather than copying them, so this cannot drift again without going red.

**If you are an admin on a Team server, its row now tells you what is published.** One line under
the status: the newest released `coai-server` version, and a `⬆` when it is newer than the one your
server is running.

Nothing to press. A Team server is deployed rather than downloaded, so updating it is somebody
going to that machine — this only tells you there is a reason to. Everybody who is not an admin
sees nothing new, and so does an admin whose server has no published release to compare against.

## Extension 0.31.6 — 2026-09-07

**New installs start on a budget somebody actually ran.** The shipped defaults were set before this
gate had reviewed much; they are now the ones this project runs on its own work.

| | was | now |
|---|---|---|
| Plan review — rounds | 3 | **1** |
| Plan review — passes at or under | 2 | **6** |
| Architecture — rounds · threshold | 2 · 3 | 2 · **5** |
| Security & reliability — rounds · threshold | 2 · 3 | **1** · **5** |
| Performance & UX-DX — rounds · threshold | 2 · 3 | **1** · **5** |

One plan round because the second and third mostly re-raise what the first found. Higher thresholds
because the old ones sat where a real change could not pass, and a gate that blocks everything is a
gate people learn to ignore.

**Round 1 is the Conventions pass for Architecture only.** It used to be round 1 of all three code
roles, which meant the same written rules read three times in one round — and now that two of those
roles get a single round, that round would have been spent on conventions instead of on security or
performance. Architecture keeps it because it has two rounds: the rules, then the broad question.
Every role can still be *given* the Conventions prompt; only the default changed. **This half needs
`coai-mcp` 0.18.9** — the panel and the server decide it together, and a mismatched pair would show
one thing and run another.

Nothing you had set changes: these are defaults, and your own choices in the panel win.

## Extension 0.31.5 — 2026-09-07

**A reviewer you added from a Team server now actually reviews.** It did not, for anybody, since
Team servers shipped: the row sat in *Reviewers* with both stage boxes ticked, and every round ran
without it. Nothing said so — the panel called it configured, which was true, and the round reported
"all 3 reviewers answered", which was true about what it asked.

Two things were wrong, and both are fixed.

The extension never sent the one field a Team server needs. A reviewer row is named
`<server>-<vendor>` so two servers offering `codex` cannot collide, and the name the SERVER knows it
by travels separately — that second name was missing from everything the extension wrote, so your
server was asked for a vendor called `remsoftdev-claude` and answered, truthfully, that it offers no
such thing.

And a second VS Code window could undo your settings. Every window writes the file the server reads,
including a window still running the build it was opened with — and an older build rewrites a
reviewer type it does not recognise. Two windows, 0.4 seconds apart, and the newer one lost. The
file now records which build wrote it, an older one stands down and tells you to reload that window,
and the write happens under a lock and by rename, so a crash cannot leave half a file behind.

**And when a reviewer cannot run, you are told.** Its card says so, with the reason — not signed in,
no key, no such vendor — and a round that leaves one out names it in the log and in what it hands
your AI. The reason comes from the server, so the panel never has a second opinion about it.

Smaller: a Team-server card no longer claims its models come from the Codex CLI, and a refusal says
which of the row's two names was tried instead of reading like a typo you never made.

## Extension 0.31.4 — 2026-09-07

**The *Server* section is now *MCP server*, and it is about that.** It carried the Team server's
address and the version answering on it as well, from 0.31.1 — the idea being that *what am I
talking to* is one question with two answers. Seen in the panel it was two subjects sharing a box.
The section is named for one thing and describes that thing; your Team server's address, its
version and the account you are signed in as are in **Team servers**, where you manage it, and
always were.

Nothing about signing in changed. A sign-in still belongs to one side of your machine and behaves
the way the side switch says.

## Extension 0.31.3 — 2026-09-07

**Nothing you can see changed.** Install it or don't; the panel behaves exactly as 0.31.2 did.
This release exists because the version string had to move: 0.31.2 is published, and the code
behind it has since gained one field — a successful server result now carries the HTTP status it
came back with, so a caller can tell `201 Created` from any other success. Two different builds
answering to one version string is how "fixed in 0.31.2" and "still broken in 0.31.2" become both
true.

Behind it: one test suite that drives this extension's real client against a real `coai-server` and
fails when the two disagree about a wire format — which is what shipped a sign-in nobody could use
in 0.31.1.

## Extension 0.31.2 — 2026-09-07

**Signing in to a Team server works.** It could not in 0.31.1, for anybody: the extension sent your
Microsoft token in the request *body*, and the server reads it from the `Authorization` header and
nowhere else. So the server answered `401` before it had looked at the token at all — which is why
the panel could only say *the server answered 401*, with no reason attached. The token now travels
in the header, which is where every other call already put it.

Nothing else changed, and no configuration needs changing: this was one line on the client side of
a contract whose two halves were each tested on their own.

## Extension 0.31.1 — 2026-09-06

**Team servers.** A company buys ONE subscription per vendor, installs the CLIs on ONE machine, and
everybody reviews through it with their work account. Nobody needs codex, claude or agy installed,
and nobody needs their own subscription.

The panel gains a **Team servers** section: add a server by name and address, sign in with Microsoft,
and it shows the account you signed in as, the server's version, and — per vendor — how many accounts
are free. That last line distinguishes the two states that need different people: *all signed out*
is the operator's job, *all rate-limited* comes back by itself.

**＋ Add a reviewer** then offers each signed-in server, and picking one lists the vendors that server
actually has, with their free accounts beside them. The models offered are the ones that server
allows — discovered from it, never a list shipped in this extension — and a model it stops allowing
is kept and marked rather than silently swapped. A Team-server row asks for no endpoint, no CLI path
and no price: all three are decided on the server.

Your spending page gains a block per server, beside this machine's own totals rather than added to
them — the two ledgers are separate and a combined figure would be a number neither of them holds.
An admin additionally sees the whole company's.

**Where your code goes is said on every row.** Being the company's own server makes it no less true
that the plan, the diffs and the file contents around them leave this machine, so the same disclosure
a remote local engine gets is shown here too.

The sign-in is your work Microsoft account, restricted to the domain the server allows; an account
outside it is told that, rather than told to try again. The session renews itself before it expires,
without asking. The token is kept in a file only you can read — never in `settings.json`, never in a
command line, never in a log.

**The Server section now says what this side is talking to — both halves of it.** Under the
`coai-mcp` lines it shows your Team server's address, read-only, and `coai-server <version> — signed
in as you@company` once it answers. Read-only because pointing a live session somewhere else is a
sign-out rather than a text edit; the section says where to do that instead.

**A sign-in belongs to one SIDE of your machine, and behaves the way the side switch says.** A
Windows window and each WSL distro keep their own token file — they always did — so the panel now
reports what THIS side actually holds rather than a record shared between them. With
*Separate settings for each side* off, a WSL window opened after a Windows sign-in signs itself in
with the same account, without a prompt and without the token ever leaving the side that minted it.
With it on, each side starts signed out and can hold a different account. Either way a sign-out
reaches the other sides: until now, signing out in Windows left a working token inside the distro.

If a side cannot sign itself in — no Microsoft session there, or the account active on it is a
different one — it says so and offers the button, instead of showing an account no review can use.
Signing yourself in there once is all it takes; nothing is minted behind your back for an account you
did not approve, and a session that comes back as somebody else is ended again rather than used.

*Requires a Team server: `coai-server`, deployed by whoever runs your company's subscriptions.*

## Server 0.18.4 — 2026-09-06

**Every `review_code` in every repository was failing.** It threw
`Value cannot be null. (Parameter 'first')` while `review_plan`, `status`, `resolve`, `open` and
`providers` all answered normally — which made it look like a regression in the code path. It was
data: the `usedPrompts` field arrived on 2026-09-01, a session file written before that has no such
member, and the deserializer does not run a property initializer for an absent one. So an old
session loaded with a null list and the next round over it died. New sessions were fine, which is
why the plan stage looked healthy — it had just created one.

Every collection that comes off disk is normalised where it is declared now, an absent member and an
explicit null alike, and the startup sweep — which reads the same files through its own
deserialisation — normalises them through the same method. That one would have taken down the sweep
in every window rather than one round.

If you hit this before updating: deleting the session file for the branch and calling `open` again
was the way through, because a new session is written with the field.

## 0.31.0 — 2026-09-06 (server 0.18.3)

**A reviewer can now be set per STAGE, and a stage nobody serves is refused.** Each vendor row has
two boxes — *reviews plans*, *reviews code* — ticked unless you untick one, with the master switch
above them still turning the vendor off everywhere. Asked for by a measurement rather than by taste:
over fourteen judged runs a local model was **19 % useful on a plan and 3 % on code**, while writing
more findings than codex and gemini together. So "on for the plan, off for the code" is a setting
somebody actually wants, and until now there was nowhere to say it.

An existing configuration keeps exactly the gate it had — absent means both, everywhere — and the
flags ride inside the vendor list, so a pristine configuration still writes no extra configuration
at all.

And the dangerous half: a stage no vendor serves used to build an empty work list, run no reviewer,
merge nothing and **pass the gate** — a round reporting `proceed` having reviewed nothing. It is
refused now, at both stages, with a sentence naming the stage.

**Each side of the machine can keep its own settings.** `coai.perSideSettings` (off by default) gives
a local window, and each WSL distro or remote host, its own vendors, models, proxies, CLI paths and
vault key — seeded from what that side had when you switched it on, so nothing changes until you edit
something. One machine, several companies, is what this is for. VS Code hands the same
`settings.json` to every extension host, which is why it could not be configured before. Your text
size and help language stay shared: they belong to you, not to the work.

**A round says whether anybody has decided about its findings.** The rounds log's Status column had
`done` next to a `good_enough` verdict while thirteen findings underneath were still open — both true,
and together they read as finished. `done` is about the reviewers having answered; whether the gate
was closed is a different fact, and the server already recorded it. The column now shows **awaiting
decisions** until a resolve lands, and `9 ✓ 4 ✗` once it has.

**`--log` no longer dies when the SQLite library is missing.** 0.18.2 claimed this and did not do it:
the real exception chain has a layer the fix did not know about (`TypeInitializationException` →
`TargetInvocationException` → `DllNotFoundException`), and the test had built the chain by hand
without it, so the code agreed with the fixture rather than with reality. Found by deleting the
library from the published archive and running it.

## 0.30.4 — 2026-09-06 (server 0.18.2)

**The server shipped unable to open its own database, on every platform.** 0.18.1 carried the
executable alone. Native AOT compiles managed code; the call into SQLite still resolves at run time
through the OS loader, which searches the directory the executable sits in — so the installed server
threw `DllNotFoundException` the first time anything touched the rounds database. That write is
best-effort by design, so it failed in silence: rounds ran, findings were answered, nothing was
recorded, and the log page had nothing to show.

It answered `--version`, `--help` and a full `tools/list` exchange throughout, which is why every
check passed. Found by running the installed build against a real round rather than by reading it.

What ships in the fix:

- **The release archive carries the native library**, the job fails when the publish output has none,
  and — the part the review gate added — the **archive itself** is listed after it is made and the
  library must be at its top level, beside the binary. A publish directory proves the library was
  built; an include filter sits between that and what ships.
- **The release smoke makes the published binary open a database** for every RID whose binary its
  runner can execute. That is the check that would have caught this.
- **The installer copies everything the archive brought**, rather than the one file it knows by name,
  so the next native dependency needs no change there. The SQLite library itself is **required**: one
  the archive brought and the installer could not place stops the install with a message naming the
  reason, because on an upgrade a running server holds the old file open, the copy fails, and a new
  binary beside an old library is this same incident again. Every copy gets one retry after 400 ms,
  since that failure is transient by nature.
- **`--log` no longer dies when the library is missing.** The fault arrives as a
  `TypeInitializationException` wrapping `DllNotFoundException`, thrown from SQLite's type
  initializer, which the handler's filter never saw — so the one command a person runs to find out
  what happened was the one that crashed. It answers with an empty log and names the missing library.

Also: the rounds log page had a guard against rendering an empty page, and that guard was green only
on the day it was written — the page opens on **today**, the fixture was dated, and the row fell out
of the default filter the next morning. The page's clock is frozen in the test now, so what is
asserted is the page rather than the calendar.

## 0.30.3 — 2026-09-05 (server 0.18.1)

**The antigravity model list is asked for, not remembered.** The dropdown offered Gemini 3.7 Flash
and nothing newer while `agy models` on the same machine listed **3.8 first** — along with 3.6 and a
Pro (Low) the panel had never heard of. The list was a hand-written constant, and the line under it
said *"what `agy models` lists for this subscription"*, which made a snapshot look like an answer.
The test that guarded that line asserted the sentence and carried a comment claiming the provenance
was admitted; the two disagreed, and the constant went a model generation stale behind them.

`agy models` is now read the way the CLI versions are — at most once an hour, only when a vendor is
actually set to that runtime, and never fatally: if it does not answer, the old list is offered and
the line says so instead of claiming the CLI said it.

## 0.30.2 — 2026-09-05 (server 0.18.1)

**A rate you typed in prices the round.** The Cost column works a round out from the usage ledger and
a public price list, and a local engine appears in no public list — so its rounds read as a floor,
whatever it actually costs. The per-vendor rate the panel has always had now reaches that
calculation, through the same rule the spending tab already used: **the specific statement wins over
the general one**, per field, so filling in only the input rate keeps it and lets the output rate
fall back rather than the vendor going dark.

## 0.30.1 — 2026-09-05 (server 0.18.1)

**The log shows the findings themselves, not only how many.** Expand a round and the sentences are
there — severity, file and line, what the reviewer said, what it proposed, and **what was decided
about it, with the reason a rejection carried**. A finding that repeats one already rejected is
marked *raised again*.

**A third tab: what it keeps missing.** The two questions this data exists to answer.
*What the caller ACCEPTS*, by category, by reviewer role and by vendor — an accepted finding is by
definition something the AI had not seen and then agreed was worth having, which is the blind-spot
corpus. Shown as accepted **over total**, because a category that produces eleven findings and gets
none taken says something quite different from one that produces nine and gets seven. And *rejected,
and raised again anyway*: the shorter, sharper list of disagreements the caller is defending.

**No SQLite in the extension.** The alternative was a WebAssembly build in the VSIX or a native
module per platform, to ask questions of a file the server already writes and whose schema it owns.
The server answers `--log` with JSON instead. A server older than the flag answers nothing, which
reads to the page exactly like a machine that has run no rounds — everything built from the session
files carries on as before.

## Server 0.18.3 — 2026-09-06

Per-stage vendor selection (the flags travel inside `COAI_VENDORS`, only when a vendor is narrowed),
a refusal when no reviewer serves the stage being run, and `--log` explaining a missing SQLite
library instead of crashing — which 0.18.2 promised and did not deliver.

## Server 0.18.2 — 2026-09-06

Ships `e_sqlite3` beside the binary, for win-x64/arm64, linux-x64/arm64 and osx-x64/arm64.

## Server 0.18.1 — 2026-09-05

`--log [--limit N]` prints the rounds database as JSON and leaves: rounds with their findings and
resolutions, what the caller accepted and rejected grouped three ways, and the findings raised again
over a standing rejection. Read-only, and an empty answer for a machine with no database rather than
an error.
## 0.30.0 — 2026-09-05 (server 0.18.0)

**The gate's own rule stopped being a paste, and the panel can see where it went.** The block that
teaches a repository's main AI to call this gate used to be copied into each repository's
`CLAUDE.md`, and a copy does not move when its source does: `dew_flow_creds_for_devs` was found
carrying **v2** while this extension handed out **v5** — three revisions behind, missing the whole
COMMANDS block, the "reject in round 1" rule and the enforced stop after `call_human`. It lives once
now, as `common/coai-review-gate.md` in `dew_flow_conventions`, and reaches six repositories through
the submodule they already mount.

So the panel reads two more places after the four instruction files: the mounted rule and its
unmounted twin. A repository whose only copy is the mount now reports **current** instead of the
*absent* it would have reported before. The instruction files stay FIRST on that list deliberately —
a paste in `CLAUDE.md` is what the AI there actually reads, so a stale one has to be the sentence
the panel says; answering with the mounted rule's version instead would be a green light over text
still being obeyed.

**A drift between the two is a red build.** A test asserts the mounted rule is byte-identical to
what the ⋯ menu hands out. It skips on a fresh clone without the submodule and **fails under CI**,
where the workflow now checks that one submodule out — a skip there is exactly how a changed snippet
would merge behind a green tick. `gate-snippet-check.mjs` fails the build of any consumer that keeps
its own copy of the block, which is the half a panel can never do: a panel only sees a repository
somebody has opened.

**Server 0.18.0** carries the other half — a round's worktree now actually contains the shared rules
it is meant to be judged against, instead of the empty directory git leaves in a linked worktree.

## 0.29.13 — 2026-09-05 (server 0.17.5)

**The Review rounds page came up empty again, saying `R is not defined`.** The same class of defect
as 0.29.10's `rowMatches is not defined`, and the guard written for that one could not see it: the
page embeds some functions by their SOURCE TEXT, and `cost3` — added in 0.29.12 — *called* `money`.
Minified, `money` becomes `R` inside the bundle, and the text of `cost3` goes to the page still
calling `R`, which the page has never heard of. The page defined `money` under its own name, so
nothing looked missing until a row asked for its cost.

So an embedded function now carries what it needs. And the check for it is no longer a runtime
error waiting to happen:

- the bundled-page test renders a page **with a row in it** — the old one rendered an empty page,
  and an empty page never calls anything that formats a row, which is precisely why it passed while
  the installed extension died;
- a new test reads each embedded function out of the shipped page and fails if it calls any name
  short enough to be a minifier's and not declared inside it. `cost3 calls a name that only exists
  inside the bundle` is what it says, before anybody installs anything.

## 0.29.12 — 2026-09-05 (server 0.17.5)

**The Cost column says three numbers: in / out / total.** It was empty on every row, because it
rendered the figure only a vendor that prices its own runs ever reports — and none of the three
here does. It is now worked out from the tokens each reviewer actually read and wrote and the same
two public price lists the spending section already reads. A `~` marks a total derived from a price
list rather than billed; a `+` marks one that is a floor because something in it could not be
priced; a `—` means nobody knows, which is a different claim from nothing. Hovering the cell spells
all of that out in a sentence.

**Priced from the usage ledger, at the price of the model that answered.** The first cut of this
priced each of the round's reviewer states, and the column stayed empty in the installed extension:
a reviewer state records `{provider, role, status, findings, note, seconds}` and no tokens at all.
The ledger has one line per reviewer run with its tokens AND its model, so a round is priced from
the lines that fall inside it — which also means a finished round keeps the cost it had when it ran,
instead of moving the next time somebody points a vendor at a different model. A round whose lines
do not add up to the tokens it recorded says so with the `+`, because two rounds of one stage
running at once can each match the other's lines by time alone. Found by this product's own gate,
nine reviewers over the diff.

**The date range takes a time, and the page opens on today.** The two pickers are date **and**
time now, and the log opens showing today from its first minute to its last — the question somebody
has when they open it is almost always what happened today. **All dates** clears the range in one
click. Storage stays UTC per the family rule; the conversion is the UI's, so the pickers speak your
wall clock and the filtering happens on instants.

**Long cells can be read.** The subject, the branch and the reviewer summary carry their full text
as a tooltip, so a column that is cut with an ellipsis no longer hides the rest of it.

## Server 0.17.5 — 2026-09-05

**A round no longer dies because a neighbour was writing the schema file.** Every round rewrote
`finding-schema.json` before launching its reviewers; the data directory belongs to every window on
the machine; on Windows two writers is an exception rather than a queue. Found by the seven-lane
matrix in its first minute — `the round failed: The process cannot access the file
'finding-schema.json' because it is being used by another process` — for a file whose content is a
compile-time constant and was already correct on disk. It is written now only when it is missing or
different, and a lost race is not an error: the neighbour is writing the same bytes. It fails open,
because a reviewer that cannot read the schema answers unshaped JSON, which a round already handles,
while a round that never launches over a locked constant is strictly worse.

**This is the release to have when several VS Code windows review at once.**

## Server 0.17.4 — 2026-09-05

**A local review cannot list findings until the token ceiling cuts it off.** The third way the local
model fails, found by the five-window campaign once the strings were bounded: forty-three findings in
385 lines, and `max_tokens` inside the forty-third's `why`. Every string was finite; the array was
not. The schema the local route sends now bounds `findings` at ten — the count at which a review with
every string at its bound still fits the ceiling, so a schema-valid answer can always finish. Ten is
also more than any local reviewer here has returned and been worth resolving; a review with forty
findings is a review nobody reads.

## 0.29.11 — 2026-09-05 (server 0.17.3)

**The Review rounds page draws its rows in the installed extension, not only on a developer's
machine.** 0.29.10's error trap reported it within a minute of release: *rowMatches is not
defined*. The page embeds its sort and filter functions by their source text so the tested
function is the one that runs — and the extension ships bundled and minified, where a function that
is not a top-level export is renamed: the page received `function m(a, b, c, d)` and called
`rowMatches()`. The unbundled build in node and in headless Chromium rendered every row, which is
why no test caught it. The functions are now bound by assignment, and a test refuses a bare
declaration.

## 0.29.10 — 2026-09-05 (server 0.17.3)

**The spending section is a tab of the Review rounds page, and Today means since midnight.** *What
each AI has used* is no longer in the sidebar: it is the second tab of *Show review rounds*, with the
same per-vendor rows, the same Today / Week / Month / Year buttons and the same ✕ to forget a vendor.
The default window is Today, and Today now starts at local midnight — "what did today cost" is a
question about the calendar day — while Week, Month and Year stay rolling. One section fewer in the
sidebar; one place for numbers.

**The Review rounds page says so when it fails, and filters by date.** The first release of the
page came up as a header row over nothing in VS Code's webview, while the same HTML rendered every
row in node and in headless Chromium — whatever failed, it said nothing. The page now traps its own
errors and writes them onto the page: what failed, where, and what to do. Two date inputs and a
*Today* button narrow the table to a range of days, inclusive; every column sorts, both ways.

**Server 0.17.3 — *Work autonomously* is six orders, not a mood.** Ruled by the operator over the
checkbox: an assistant told only to work autonomously fills in its own idea of the word, and the idea
that gets filled in is the cheapest one. The order it hands back now says what autonomous means:
every bug gets a red-green-red test; documentation, README, manifest and module docs are updated
with every change; ALL the tests run before a release; a release or pull request is made where the
repository has one, and a pull request's automatic comments are read five minutes later and fixed;
an automatic deploy is verified against dev, stage or test and its logs read; the code is re-read
against the repository's rules; and it says that it is working autonomously, and what it is writing
right now. The batching of questions — non-blocking ones at the end, blocking ones once and all
together — stays as it was.

## Server 0.17.2 — 2026-09-05

**A local reasoning model can no longer think inside a JSON string until the token ceiling.**
Observed twice on 2026-09-05: the answer opened as good JSON and then the `why` field became the
model's chain of thought — *"The plan *is* the instruction… Is there a violation? Maybe… No. Wait"*
— for thirty kilobytes, until `max_tokens` cut it mid-string; one repair launch, the same again, a
reviewer lost and three minutes of the GPU with it. The frequency penalty of 0.17.1 cannot touch
this: it is not a repeated sentence. The grammar can. The schema the LOCAL route sends now bounds
`title` (200), `why` (1000) and `fix` (1000) characters, and says so in each description.

Measured before release, on Ollama 0.33.3 with `Qwen3.5-35B-A3B-Q5`: a prompt demanding a
3000-character `why` came back in 16 s with `why` at exactly 1000 characters, `finish_reason: stop`,
valid JSON. The shared schema is untouched — OpenAI's strict structured outputs, which codex feeds,
reject `maxLength` with a 400 — and a test holds that line. The same measurement showed why the
local route defaults `reasoning_effort` to `none`: with the engine's own default, the same model
spent all 4096 tokens thinking and returned no content at all.

## 0.29.9 — 2026-09-05 (server 0.17.1)

**The rounds log is a page with a table.** *Show review rounds* used to write `rounds.md` under the
data directory and open it as a text document: fifty-three lines of markdown tables, one block per
session, each row one unwrapped line running off the right edge, nothing to sort, filter or search,
and a rewrite every five seconds while the tab was open that reloaded the editor each time. It now
opens a page with one table over every round of every session — when, repository, branch, stage,
round, what, status, verdict, gating, findings, duration, tokens in and out, cost, reviewers. Click a
column to sort it either way; narrow by repository, branch, stage, status, verdict or vendor; type
into the search box to match the subject, the branch, the repository or a reviewer line; click a row
to see its reviewers. Open questions stay at the top with their *Answer…* button.

The table advances by itself while a round runs, and your sort, filters, search text, scroll
position and expanded rows survive that — the page is only ever pushed rows, and only when they
changed. The markdown renderer and the tab-tracking that fed the rewrite are gone.

## 0.29.8 — 2026-09-05 (server 0.17.1)

**The sidebar shows what is running, and nothing else.** *Recent rounds* is now *Active rounds*: a
round in flight is shown whole — its reviewers, their durations, what each has found so far — because
that is what somebody is waiting on. A finished round is not in the sidebar at all. The history it used
to carry, 72 hours of disclosures, is a log, and a log wants a table with filters, sorting and search:
that page is the next release (`todo/PLAN_rounds_log_view.md`); until then *Show review rounds* still
opens `rounds.md`.

**And that is what stops the flicker.** Reported as "works on the first click, then shows what it
should and disappears" and, after 0.29.7 made the click fast, as "it flickers". One loop, two speeds:
the rounds list is replaced through `innerHTML` on every live patch, inserting a `<details open>` that
way fires `toggle` exactly as a click does, the document-level listener posted it to the provider, and
the provider answered with another patch. While a toggle cost a twenty-second repaint the loop crawled;
at a millisecond a patch it ran at the speed of a message round-trip. There are no disclosures, no
open-set policy and no toggle listener now, so there is nothing for the loop to be made of. The
open-set module and its nine tests are deleted rather than guarded.

**A live patch that changes nothing touches nothing.** The page compares each region's HTML with what
it showed last and skips identical markup — replacing it recreated every element and dropped the
scroll position on every five-second tick where nothing had happened, which is most of them.

**Server 0.17.1** carries the local reviewer's frequency penalty from 0.29.7's notes; its release was
held up two attempts by a test-harness race that only a two-core Windows runner could hit (the fake
reviewer read gemini's `-o json` as codex's `-o <file>` and three reviewers fought over a file called
`json`). Nothing in the product changed for it.

## 0.29.7 — 2026-09-04 (server 0.17.1)

**Opening a round no longer takes twenty seconds.** A card's reviewers are only built when it is
open, so the click had to repaint — and the repaint read the configuration, stat-ed the server
binary, ran every vendor CLI to ask its version, asked GitHub what was published and fetched two
public price tables. None of that can have changed because somebody clicked a triangle. The toggle
now redraws the rounds list alone, off a few small session files, and an opened card that has not
got its rows yet says *Reading this round…* instead of looking empty.

**Switching Today / Week / Month / Year is arithmetic again.** It was doing the same full repaint,
including both price fetches, to answer a question about rows the panel already had in hand. It now
patches the spending region and reuses the prices from the last real repaint — a list price does not
change because you asked about a different week.

**A card that cannot be opened no longer offers to open.** Rounds recorded before the server kept
per-reviewer detail have nothing to show and never will; they were disclosures all the same, with
the hand cursor and the marker, and clicking one opened a card containing a sentence apologising for
having nothing. They are plain lines now, with the same summary and no pointer. The ones that do
expand still show the hand.

**A local reviewer can no longer spend the GPU repeating one sentence** *(server 0.17.1)*. Greedy
decoding has no guard against a loop, and a schema is none either: a sentence repeated inside a
string value stays schema-valid right up to the token that runs out. Observed on 2026-09-04 — a
reviewer opened with a good finding, collapsed into *"The client retries again."* for forty
kilobytes, and spent 6.7 minutes of the one card while every other window queued behind it; the
round then reported "not the schema's JSON", which was true and nothing like the story. Requests now
carry a small, deterministic frequency penalty, so `temperature: 0` and the seed still mean what
they meant.

## 0.29.6 — 2026-09-04 (server 0.16.0)

**The vendor names in the rounds list are no longer struck through.** They were not struck through:
each one was wearing the border of a settings card. The colour added in 0.29.4 was hung on
`class="vendor"`, and `.vendor` already meant the reviewer's configuration box in this stylesheet —
a border, a radius and eight pixels of padding. On a single word inside a tight line, the top and
bottom edges of that box read as lines through the text. The word has its own class now, and a test
asks the general question rather than the specific one: whatever class the reviewer row puts on a
vendor, the stylesheet must not give it a border, padding, margin or a text decoration.

**A round that did not finish no longer claims to have run for hours.** Rounds were showing `361m 40s`
and `103m 44s` beside an *interrupted* badge on a machine whose reviewer timeout is ten
minutes. None of them ran that long: a round that dies is never written a completion time, so the
panel fell back to `now` and displayed how long ago it STARTED — and once a restart swept it, the
sweep stamped the moment it noticed, which measures how long nobody looked. An interrupted round now
shows no duration at all. The per-reviewer times beside it are real and stay.

## 0.29.5 — 2026-09-04 (server 0.16.0)

**The three switches in *The gate* now stay ticked.** They were never registered as settings, and VS
Code refuses to save a key no extension has declared — so the box lit up, nothing was written, and
the next honest read of your configuration found nothing there. The refusal was swallowed on top of
that, which is why it looked like the boxes were falling off by themselves rather than failing. They
are declared now, they default to off, and a setting that cannot be saved says so instead of going
quiet.

**A round no longer dies with "Access to the path is denied" — properly this time.** Six code rounds
were killed by it, one of them on the final save with every reviewer already answered: the findings
were in memory and were thrown away because a file could not be renamed. Two causes, and the first
is the one nobody looks for. Reading a session file *forbade writing it*, and five copies of the
server were running — one per window — each polling that directory. And the failure arrived as an
exception that the one catch written for exactly this case did not match, so it walked straight past
and took the round down.

Readers and writers now take turns through a lock the operating system releases even if a process is
killed. A missed repaint is dropped, the record of a finished round is best-effort, and the answer
comes back either way — a file that will not rename is not worth a review that has already happened.

## 0.29.4 — 2026-09-04 (server 0.16.0)

**A round that has finished closes itself again.** Rounds open while they run, which is what you want
to watch — and then they stayed open forever, so the list became a wall of expanded cards. Now:
running is open, finished is closed, and **a card you opened yourself is never touched**. Open one to
read it and it stays open when the round ends; close a running one and the five-second repaint leaves
it shut. The rule this replaces kept finished rounds open on the argument that this is the moment
their reviewers are worth reading — true of one round and wrong of a list.

**Each vendor's name now has its own colour, and it is the same colour everywhere.** `codex` is the
same blue in the round cards, in the live section and in the spending chart, this window and the
next, because the colour comes from the NAME rather than from the order rows happen to arrive in.
Only the vendor word is coloured; the rest of the row reads exactly as before. The colours are the
editor's own chart palette, so they hold in a light theme too.

**Split with Fable now works at all.** The order was withheld unless a Fable *reviewer* was
configured in the panel — and Fable is not a reviewer, it is a model of the assistant that calls the
gate. Nobody configures it as a vendor here and nobody should, so the switch did nothing on every
real machine, including the one it was built on. The box is the whole decision now: tick it if your
assistant can run Fable.

**A round no longer dies with "Access to the path is denied".** Two windows means two servers sharing
one data directory, and a nine-reviewer round saves its progress on every reviewer that moves. Every
one of those saves used a scratch file with the same fixed name, so two servers wrote the same
scratch path and both tried to move it — and the loser took its round down with it. Seen twice in one
morning, and once while this very change was being reviewed. Each save now has a scratch name of its
own, and the move is retried briefly for the case a unique name cannot fix: something else holding
the file for a moment.

## 0.29.3 — 2026-09-04 (server 0.15.0)

**The help now says that the split order is given once.** The tooltip on *Split the plan into epics
and stories*, and the article in all five languages, describe what an epic is told when it comes back
for its own plan review: that it is a piece of a split already under way, to be built as one unit and
closed properly, rather than split again. Behaviour that shipped in 0.29.2 with the help still
describing the version before it.

## 0.29.2 — 2026-09-04 (server 0.15.0)

**The order to split a plan is now given once, and an epic is told it is an epic.** With *Split the
plan* switched on, the assistant is told to break a plan into epics and stories — and each epic then
comes back for its own plan review, which is the right thing to do. Until now the gate had no memory
of the first order and told each epic to split into epics as well. Epics of epics, with no floor.
Reported by the operator before it could happen.

The gate now remembers which assistant it has already ordered to split, using the session id Claude
Code hands to the processes it starts, and tells a piece what it is: build it as one unit, review its
diff through this gate, fix, document, test and commit — and if it really is too big for one unit,
say so rather than starting a second round of splitting on your own. A different assistant, or the
same one a day later, is a new task and is owed its own order.

**A plan's split verdict was measured from the wrong plan.** It read the plan of the PREVIOUS round,
which on a first plan round is nothing at all — so the numbers that came back with the order read
`0 lines, 0 build step(s), 0 file(s) named` and a four-hundred-line plan was told it was small
enough to build as it stands. Found by a test that runs a real round rather than the function alone.

**Measured, not asserted.** 66 calls over eleven of this repository's own plans, two local models,
three arms — no orders, the split order, and the you-are-a-piece order. The full report, including
what the measurement got wrong about itself, is in `research/RESULTS_commands_campaign.md`.

## 0.29.1 — 2026-09-04 (server 0.14.0)

**The ⋯ menu names the snippet's version.** The snippet had been at v5 for a release while the menu
item still read *Copy the CLAUDE.md snippet* — so a repository carrying v4 had no way to learn there
was anything newer, and no reason to click. The item is now *Copy the CLAUDE.md snippet (v5)*, and a
test holds the manifest title to the version, so it cannot drift back out of the menu without a red
suite.

**The message after the click says what you have.** It compares the snippet you just took with the
copy in your repository: an older one is told which block to replace, a current one is told there is
nothing to replace, and a repository AHEAD of this build is told to keep what it has — the one case
where pasting is the wrong move.

## 0.29.0 — 2026-09-03 (server 0.14.0)

**The gate can now give orders.** It has always answered one question — are these findings gating,
may you proceed — and left everything else to the assistant: how the work is broken up, when you are
interrupted, which model does the expensive half. Those are your decisions, and the panel is where
you are. Three switches in *The gate*, all off until you turn them on:

- **Work autonomously.** A question that does not block is written down and asked at the END, all
  together; one that does block is asked at once — but only after the assistant has gathered every
  other blocking question it can foresee, so you are interrupted once instead of five times.
- **Split the plan into epics and stories.** After a plan passes, the assistant is told to break it
  into 2-4 epics and each into 2-4 logically complete stories, and to close every story properly:
  review its diff through this gate, fix what it accepts, update the documentation and the tests,
  commit — then start the next. A plan that did NOT pass is never told to go and build.
- **Split with Fable.** When a Fable reviewer is configured here, the split itself goes to Fable at
  its highest version — deciding what the epics and stories ARE is the judgement that shapes
  everything after it — and so do the stories where being wrong is expensive: payments, money,
  authentication, security, architecture, migrations. The ordinary ones go to Opus. Nothing is said
  about Fable when no Fable vendor is configured.

**Whether a plan needs splitting is measured, and the numbers come back with the verdict.** The gate
counts the plan's length, its build steps, the files it names and the subsystems it touches, and says
epics, stories or nothing — while saying out loud that this is a heuristic the assistant may argue
with. The rule was fitted to the 23 plans in this product's own repository, and to the one case they
can answer for: the plan that actually became six epics has no build order at all, so a rule that
only counted steps would have missed it.

**The commands reach your assistant because the CLAUDE.md snippet now tells it they exist** — that a
reply may carry them, that they come from the person who owns the gate, and that they outrank its own
habits. Copy the snippet again from the ⋯ menu; the panel already tells you when the copy in a
repository is older than this one.

**Every switch takes effect on the next call.** A box ticked one second before your assistant calls
the gate governs that call — in both directions, and the tests say so rather than assuming it.

## 0.28.0 — 2026-09-03 (server 0.13.0)

**A round is no longer a single line you cannot ask anything of, and one GPU is no longer shared by
every window you have open.**

- **Every round opens.** Click one and it lists the reviewers it ran: vendor and role, what it did,
  how many findings it filed, **how long it took** and what it read. A round is as slow as its
  slowest reviewer, so "11m 2s" across nine of them could not say which one cost the eleven minutes;
  now each says for itself. A round in flight opens itself once so you can watch it, and stays as you
  leave it afterwards — including when it finishes, which is the moment its reviewers are most worth
  reading. The list of rounds is twice as tall.
- **One caller on a local engine, across every process on the machine.** The previous release
  serialised the reviewers of one server; this machine runs several windows at once, each with a
  server of its own, and three requests on one card is what turned a 30-second reviewer into two
  cancelled at 590 s. The lease is now held by the process that talks to the engine, and the lock is
  the operating system's — released by the kernel even when a process is killed. Measured with five
  parallel processes: **5 of 5 answered, in 0.9 / 1.7 / 2.4 / 3.4 / 4.3 seconds**, no failures.
- **A queued reviewer says what it is waiting for**: how many callers are ahead on that engine and,
  once there are three runs of that model to average, roughly how long. Never a time it cannot
  support — the count alone is always true.
- **A local request now carries a token ceiling** (`COAI_LOCAL_MAX_TOKENS`, default 8192). Measured
  while testing the queue: with no ceiling this engine did not finish a one-line question in 90
  seconds and returned empty content with a full `reasoning` field — a reasoning model spending every
  budget it is given on thinking. The same review at the ceiling and at twelve times the ceiling
  produces the same six findings.
- **Two failures that used to read the same now read differently**: the engine was busy for your
  whole deadline and your question was never asked, or the engine had it and did not finish. They
  need different cures, and both carry their numbers.
- **"What a reviewer gets" was rendered twice**, and the two copies disagreed — two radio groups
  sharing a name are one group to a browser, so selecting in the first cleared the second.

## 0.27.0 — 2026-09-03 (server 0.12.3)

**The Server section said "0.12.2 is installed — you are up to date" on a side where 0.12.1 was
running, and hid the only button that could have fixed it.** One machine, one profile, a Windows
window and a `WSL: Ubuntu` window. `globalState` — where the version was remembered — is the
CLIENT's storage and is shared by both; `globalStorageUri`, where the binary actually goes, is a
path on the extension host that is running. One record, two disks: a WSL install wrote 0.12.1 into
the Windows-side database and a Windows press overwrote it with 0.12.2. The panel never looked at
either disk, and since the Update button only appears when the published version differs from the
remembered one, there was no way left, from inside the product, to update the server WSL was
running.

- **"Installed" is now the disk, and the version is the binary's own answer.** `coai-mcp --version`
  is new in server 0.12.3; the panel asks the file it is about to describe. A file that cannot
  answer — every release up to 0.12.2 — reads *"A coai-mcp is installed in WSL: Ubuntu, but it
  cannot report its version"* and offers the update, instead of claiming currency.
- **The Server section names the side** whenever there is one, because a machine with two of them
  had one sentence describing whichever pressed the button last. A local window is unchanged.
- **The record is per side**, folding the remote kind, the distro and the storage path — and it is
  only a fallback now, for a binary the OS refuses to spawn. The old shared key is never read: its
  value cannot be attributed to a side, which was the defect.
- **A release that misreports its own version fails.** The workflow stamps the tag into the binary
  and the smoke step compares the two.
- **Vendor CLI versions are readable again on Windows, and were worse than missing.** Every npm
  global is a `.cmd` shim, node refuses to launch one without a shell, and it refuses with a
  synchronous throw — which left `render` and stopped the panel repainting rather than showing the
  grey "could not be read" state. codex now reports 0.152.0 and gemini 0.57.0 where both showed
  nothing. A shim is the one case that gets a shell, on Windows only, resolved on the PATH first,
  with its path refused rather than escaped if it could break the quoting.
- A path pasted from Explorer's *Copy as Path* (wrapped in quotes) is accepted.

## 0.26.2 — 2026-09-03 (server 0.12.2)

**A local reviewer in WSL failed ten rounds in a row against an engine one hop away, and nothing said
so.** One machine, the same version installed on both sides, the two settings files byte-identical:
from Windows the local reviewer answered; from a VS Code attached to WSL every round died in zero
seconds with *"the local engine at http://127.0.0.1:11434/v1 could not be reached: Connection
refused"* — while a Windows Ollama sat there holding fifteen models. Two barriers, and fixing one is
not enough: a Windows engine binds `127.0.0.1` only, and a WSL distro's own `127.0.0.1` is not the
Windows host's.

- **The round carries a cure, not only a reason.** The panel had this sentence since 0.25.x; the
  round — the surface somebody actually watches during a review — had nothing. The diagnosis now
  answers for the server's own failure message, keeps the address that was already useful, and asks
  `/proc/version` rather than assuming Linux means WSL: a native Linux box was being handed
  instructions for a machine it is not.
- **The panel tells "you have no engine" apart from "your engine is one hop away".** When every
  candidate refuses, a WSL distro asks the Windows side of the same machine through interop — a
  Windows process asking `127.0.0.1` reaches the loopback this side cannot — and the note names what
  answered instead of showing an empty list.
- **`⇄` fixes it, and takes it back.** It merges `networkingMode=mirrored` into the Windows
  `.wslconfig`: inside `[wsl2]`, in the file's own line endings, keeping every other key, refusing a
  file that is not UTF-8 rather than corrupting one, and showing the whole merged file before writing
  it. The write is atomic and read back. It cannot restart WSL — that would terminate the distro the
  extension runs in — so it hands you `wsl --shutdown`, and pressing it again explains the restart
  instead of silently undoing the fix.

Measured after the change, from the distro against the Windows engine: `exit 0`, 249/142 tokens, a
valid findings object, 31 s. What this product's own gate removed from the plan before any of it was
written: probing WSL's default gateway for the engine — three reviewers, three separate reasons, all
correct.

## 0.25.2 — 2026-09-02 (server 0.11.2)

**Two rows on one runtime no longer kill the round.** The built-in runtimes hard-coded the name they
answered to — `CodexRuntime` said *codex*, `ClaudeRuntime` said *claude* — whatever row had selected
them. So `claude` beside `my-claude`, or `codex` beside a `local` row an older parser had rewritten to
codex, produced two reviewers with one provider/role key, and the round's dictionary threw on the
duplicate before any model was reached: *"every round dies on a duplicate reviewer key"*, from a
colleague's machine. A lone `my-claude` did not crash; it quietly filed its usage, its findings and
its vault-key lookup under `claude`, the name of a different row. Every runtime now carries the
VENDOR's id, the way the local and custom ones always did, and a settings file naming one id twice
keeps the first row rather than colliding.

**A local reviewer is told not to think, by default.** Measured: Gemma4 26B on Ollama answered the
planted-defect plan once in 171 s and, on the identical request, once spent 1056 s filling a 64k
context with 110 000 characters of `reasoning` and returned an empty `content`. Its thinking is
unbounded and not reproducible, and a reviewer that answers one time in two is worth less than one
that never runs. The escape had already been found in `dew_flow_rag_qln` three weeks earlier, against
the same model family: on Ollama's OpenAI route `think:false` is ignored and `reasoning_effort:"low"`
still burns the whole budget — only **`"none"`** returns an answer. Re-verified here (23 s, zero
reasoning characters, a valid findings object) and now the default; `COAI_LOCAL_REASONING_EFFORT`
sets a level, or `engine` to send nothing and take the engine's own behaviour. Measured on the same plan afterwards: **4 and 5 of eight planted defects in 31 s and 11 s**, both runs answering — against 4 and nothing in 171 s and 1056 s with thinking on. The thinking bought no defects and cost one review in two.

## 0.25.1 — 2026-09-02 (server 0.11.1)

**A configured local reviewer never ran, and nothing said so.** Found by running a local model
against the same baseline the thirteen hosted models were measured on: the round opened with
`0 reviewer(s)`, answered `call_human` with *"no reviewer answered — nothing was reviewed"*, and took
0.0 seconds. Meanwhile `providers` reported the same vendor as perfectly healthy, because it has its
own local arm — the panel said the reviewer was fine while every round silently ran without it.

Two copies of one mistake, both of them a hand-written list of "the runtimes this build knows":

- **The parser.** `RuntimeOf` mapped gemini, claude and antigravity to themselves and everything else
  to `codex`. A local vendor therefore arrived as a CODEX vendor carrying a base URL — which is the
  shape that means "a custom OpenAI endpoint needing a vault key". No key exists for a local engine,
  so the auth check answered `unavailable`, and unavailable vendors are dropped from the round.
- **The auth check itself.** Three methods decide what a vendor is from the same two fields, and two
  had already been taught that a local vendor is not a codex one — each with a comment saying "a
  local vendor IS a vendor with a base url". The third was never updated.

The 0.25.0 release fixed the extension's own copy of exactly this list, three hours earlier. The
server had the same one and nobody looked. Both sides now derive the set from where a vendor is
actually added, and a test fails if a fourth copy appears.

## 0.25.0 — 2026-09-02

**A local reviewer was silently running as a codex one.** The `Runtime` type gained `'local'` and
the list `vendorsFrom` validates against did not — and an unknown runtime is deliberately rewritten
to `codex`, because that is the one that takes a base URL. So every saved local reviewer came back
as codex: the row kept the name `local`, listed GPT-5.6 in its model dropdown, offered codex's run
and install buttons, and a round would have gone through the Codex CLI — the one thing the local
runtime exists to avoid, and the thing measured as spending 21k tokens of someone else's system
prompt before any review content.

The comment beside that check already said the two lists had to be kept in step. That is the
argument against fixing it with a longer comment: the type is now DERIVED from the list, so there
is nothing left to keep in step, and a test walks every runtime and every preset through a save and
a read.

**`call_human` now stops the review, which it did not.** A round budget was never a budget: nothing
asked how many rounds had been spent before opening one — the number was read only at the END, to
choose between `revise` and `call_human` — and recording decisions cleared the human gate
unconditionally. So the loop after exhaustion was: run a full round, be told to ask a person,
resolve, run a full round, be told to ask a person, forever.

It is not hypothetical. On a three-round budget a stage reached round **ten**, and the AI running it
judged its own work: rounds 1–3 found real defects, 4–9 chased "progressively narrower crash
windows", and round 10 **introduced a bug**. Now `review_plan` and `review_code` refuse after
`call_human` until a person answers, and the answers are the ones the panel already offered — *keep
going* and *stop and act on the findings* grant a fresh set of rounds, *stop and talk to me*
advances nothing, and shipping with the findings open is still `humanDecision: "proceed"`. The
snippet says so too (v4), so a pasted copy that predates this reports itself as behind.

**Reviewers left running by a server that died are collected.** The timeout kill is performed by the
parent, so when `coai-mcp` goes away — which is what happens every time an MCP client restarts —
its in-flight reviewers keep running with nothing left to stop them. Reported from a macOS checkout:
an Antigravity child started at 00:03 was still alive at 10:00, its vendor removed from the
configuration, its server long gone.

Every reviewer launch is now recorded with the process that owns it, and a later server collects the
orphans at startup. The care is all in the refusals, because the vendor CLIs are programs a person
also runs by hand: a process is killed only when this product recorded starting it, its recorded
start time still matches so the PID cannot have been reused, and the owning server is provably gone.
A live second server's reviewers are never touched.

**Pasting into `~/.claude.json` says which entry wins.** Claude Code reads that file at two levels,
and a per-project `projects["…"].mcpServers` entry silently outranks the top-level one. Somebody who
pastes at the top level and restarts gets no signal at all that their paste was read and overruled.

## 0.24.0 — 2026-09-02

**Settings reach the server even if you never open the panel.** This one came from a colleague on
macOS, and the report was precise: they set `onExhausted` to `good_enough`, restarted everything,
and the server launched by Claude Code went on answering `call_human` an hour later — ten third
rounds in a row, every one rubber-stamped by a person who had already decided otherwise.

The mechanism that was supposed to carry the setting has existed since `mcp-v0.3.1`: the extension
writes `settings.json` into the data directory and the server reads it underneath the environment,
which is what makes the pasted config block a one-time paste. **It simply never ran.** The write sat
in the panel's `render()`, behind `if (this.view === undefined) return`, and the configuration
listener was registered inside `resolveWebviewView` — which VS Code calls LAZILY, only when somebody
first opens the view. In a window where nobody had opened the ConnectOtherAIs panel, nothing watched
the settings and nothing mirrored them, so the server kept running on an `env` block pasted months
earlier.

The fix is not a bigger guard. Mirroring settings to the server was never the panel's job — the
server needs them whether a person is looking at a webview or not — so it moved to activation, holds
no VS Code type, and has tests that fail if it goes back. It also stopped rewriting the file with
identical content on every repaint, which was asking the server to reload its settings several times
a minute for nothing, and it no longer registers a second configuration listener each time the view
is closed and reopened.

**The pasted instructions gained the rule that keeps a review loop converging** (snippet v3, so an
older copy in a repository now says so). Reject a finding that is wrong, out of scope or already
covered the FIRST time it appears, not only when the rounds run out. Accepting everything to be
agreeable is what stops the count falling: each accepted finding rewrites the plan, and the next
round is handed fresh text with new things to find in it. Also from the same colleague, who worked
it out from ten rounds that never converged.

## 0.23.0 — 2026-09-02

**A model on your own machine can be a reviewer.** *＋ Add a reviewer → Local model (Ollama / vLLM)*
adds a row called `local` whose dropdown is what THIS machine has installed — each with its parameter
size, quantisation and disk size, read from the engine rather than from a list shipped here. Nothing
found says where it looked and why, because an empty dropdown with no reason is indistinguishable
from “you have no models”.

It is deliberately **not** the Codex CLI pointed at a local endpoint. That was tried first and it
answers — but codex's own system prompt is 21k tokens before any review content, measured, so a small
model is refused outright and a large one pays for a prompt unrelated to the review. A local reviewer
is a direct call to the engine's OpenAI-compatible endpoint with the finding schema, `temperature`
and `seed` pinned, run as a process like every other reviewer so the timeouts, the kill and the usage
parsing are the ones that were already there.

**An endpoint that is not on this machine says so in the row**, naming the host and what is sent to
it — the plan, the diffs, and the file contents around them. `localhost`, `::1` and the whole
127.0.0.0/8 block are this machine, decided by parsing the host, so `127.0.0.1.evil.test` is
somebody else's.

**Local tokens are real; local money is a dash.** The engine reports what it used, so a local round
appears in the spending chart with real numbers. Cost stays null rather than 0, because free and
unpriced are different facts: what a local run costs is electricity and a busy card.

**A setting value the server does not understand now says so at startup** instead of quietly doing
something else. This one came from a bug report that was not one — “I set this and it still keeps
asking me” — where the setting was applied, the value was read, and the running server was a build
from the day before that value existed. The fallback stays; what changed is that it is audible, and
that the message says which half to update.

## 0.22.0 — 2026-09-01

**The pasted CLAUDE.md snippet carries a version, and the panel says when a copy has fallen behind.**
Handing somebody text to paste means the source moves and the copy does not — and the copy is the one
being obeyed. That is not hypothetical: a block pasted into one repository here predated the SCOPE
rule, so the AI following it would call `review_code` with a commit subject and meet a refusal that
nothing in its instructions explained.

The snippet now emits a marker, and the Server section reads it back out of this workspace's
`CLAUDE.md`, `AGENTS.md`, `GEMINI.md` or `.github/copilot-instructions.md` — the same four files the
server reads for its conventions pass. Older says both numbers and what to do; a copy from before
versioning says so without inventing a number for it; a copy NEWER than this extension says to update
the extension rather than paste over the repository. Current and absent say nothing, because a
repository that has not adopted the gate is entitled not to.

**The version cannot silently go stale**, which is the part that makes it worth having: a test pins
it to the snippet's own hash, so editing the text fails the build until the number moves with it —
and the failure message carries the next number and the new hash, ready to paste.

## 0.21.0 — 2026-09-01

**The review gate says out loud that it is ADDITIONAL.** The `feature-dev` plugin's quality phase
launches three Claude reviewers in parallel at exactly the moment the CLAUDE.md snippet says to call
`review_code` — and nothing in that snippet forbade the phase or protected it. Between a numbered
CONTRACT that "the server enforces" and one phase of a workflow, the emphatic text wins, so this one
now says what it means: run your own reviewers exactly as you would have, start them and this gate at
the same time, and neither replaces the other. Your reviewers read the whole change with the
repository in context; this gate asks a different vendor's model the questions your own model is
worst placed to answer. The same sentence is in the server's advertised instructions, which reach
every client whether or not anybody pasted the snippet. A `call_human` verdict stops the SHIPPING,
not the task.

**The snippet also shipped one paragraph twice**, verbatim. Everybody who pasted it got it twice. A
test now fails when any paragraph appears more than once.

**A model's price is looked up instead of typed.** The two rate fields were empty on every machine
this shipped to, so the money column was dashes — and both public price sources turn out to carry
every model this build offers: OpenRouter's model list, and LiteLLM's price file for the models
OpenRouter does not list. The published rate shows as the field's placeholder and feeds the money
when the field is empty; anything typed wins over it, per field. It is a LIST price, not a bill —
reviews run on your subscription — so it keeps the tilde that already means "worked out, not
charged", and the tooltip names which list it came from.

**`agy update` exists, and this product said it did not.** `agy --help` lists four subcommands and
update is not among them; the command works. It went into a comment, a changelog, a plan and a module
doc as "no update subcommand at all" — inferred from an incomplete list instead of run. The update
button now uses each vendor's own command, verified one at a time: `claude update`, `agy update`,
and re-installing for codex and gemini, which is what their own docs prescribe.

**Two defects in the update button, reported within the hour of 0.20.0.** It looked green on an
up-to-date CLI — not the state logic but the HOVER: `.upd` inherits `.run`, whose hover paints a
green border, and the grey rule sat earlier at equal specificity. Hovering is how you read a tooltip,
so the wrong colour was the only colour anybody saw. And codex reported "could not be read" on a
machine where `codex --version` answers: on Windows an npm global is a `.cmd` shim and `spawn`
without a shell does no PATHEXT resolution.

**Recent rounds is a 72-hour window that scrolls**, rather than the six newest whatever their age —
a quiet week left last month on screen looking current, and a busy afternoon hid the morning. A round
still running is always shown. The rounds markdown file gained a **When** column and sorts newest
first; an undated round sorts last rather than floating to the top.

**A vendor's spending row can be forgotten**, after a confirmation. It clears the counters without
touching the ledger on disk — a watermark on this side, not a rewrite of a file the server is
appending to — so nothing is destroyed and the row returns the next time that vendor runs.

## 0.20.0 — 2026-09-01

**Every reviewer row has an update button, and it says by its colour whether there is anything to
update.** Green when the vendor publishes a version newer than the one on this machine, grey when you
are on the newest — and grey again when either number could not be read, because a button that
lights up on a failed fetch is worse than one that never lights up. Both versions are in the tooltip
and in the accessible label, so the colour is the fast signal and never the only one.

Pressing it opens a terminal with the same command the install button uses. **That is the vendors'
own answer, not a shortcut**: OpenAI's quickstart prints the identical `curl … install.sh | sh` under
*Install Codex* and under *Update Codex*, Anthropic's native install is the same script, and `agy`
has no `update` subcommand at all. Re-running the installer IS the update for every CLI here.

Where the published version is read from, checked at each vendor's own site rather than recalled:
npm's registry for `@openai/codex`, `@google/gemini-cli` and `@anthropic-ai/claude-code`; for
Antigravity, the release manifest Google's own `install.sh` reads. A vendor this build has no
official source for gets no guess — its button stays grey.

**The collapsible headers carry the panel's colours.** Eight identical grey words were a column you
had to read; each one now has its own tone from the same palette the role boxes use, and the chevron
follows for free. Every tone is a `--vscode-charts-*` token with a hex fallback, so a theme that
defines the charts palette moves these with it.

## 0.19.1 — 2026-09-01

**A role's Rounds number would not stick, and the prompt pickers would not follow it.** Type 3 into
Architecture's *Rounds*, switch to another view and back, and the old number was there again — and the
round pickers never changed count either. Two symptoms of one defect: the input travelled as
`data-vendor="Architecture"`, and `data-vendor` means A VENDOR. The provider looked for a vendor with
that id, found none, wrote the vendor list back unchanged, and never touched `coai.rounds` at all.

The rendering had been right the whole time — it sizes the pickers from that role's own rounds — and it
was reading a value nothing could change. What was wrong is that one attribute carried two different
KINDS of key with nothing to tell them apart, so the routing is now a decision with three named
outcomes (a plain setting, one vendor's property, one role's entry) that is tested without VS Code,
and the record is merged rather than replaced so writing one role keeps the other three.

Two tests in this repository had pinned the broken markup in place — they asserted the control existed,
which it did, while it could not save anything. A test that copies markup can only confirm it; the new
one asks where the value LANDS.

**Two translator leftovers went with it**, found by the compiler on the way through: a
`customModel` branch still writing `coai.translator.model`, a setting the manifest no longer has, and a
webview id that still nominated `__translator__` for a model box with no vendor. Neither was reachable.

## 0.19.0 — 2026-09-01

**Rounds and a threshold PER ROLE.** They were per stage, and one number for both before that — the
same discovery each time: a budget shared by things that are not alike makes the cheapest of them pay
for the most expensive. Architecture may be worth two passes with different lenses while performance
is worth one. Each role now carries its own two numbers, beside its own prompts, in one box; a finding
counts against the threshold of the role that RAISED it, so a noisy role cannot spend another role's
tolerance; and a stage passes when every role is at or under its own number rather than when one total
is small enough. A role whose rounds are spent simply stops being asked.

A threshold of **zero** survives the trip to the server now. The panel had always accepted it and had a
test saying so, while the server required a positive number and silently substituted its own default —
the two halves disagreeing about a number somebody had deliberately set to nothing.

**Deal the prompts across vendors** — one switch per stage, off by default. Off, every vendor answers
every question, and two vendors filing the same finding is a fact the gate can use. On, the round's
prompts are dealt out one per vendor: a code round costs three launches instead of six, and that
agreement is gone. Measured on a real commit: 3 reviewers against 6, 39 % of the tokens, 59 % of the
wall clock. It is a real trade and the default is the conservative half of it.

**A fourth answer when the rounds run out: *Good enough — take what's true and move on*.** Between
"ask a human" and "continue anyway", which touches nothing: the AI reads what is still open, applies
the findings that are true and useful, rejects the rest with reasons, and proceeds. Observed end to
end in the pre-delivery campaign.

**The prompt picker no longer names a prompt the server will not run.** It passed the DEAL switch into
the mirror function's ROTATING slot, so ticking *Deal the lenses across vendors* displayed
`arch-boundaries` for round 2 of Architecture while the server ran `architecture`. The server's
rotation read only `COAI_ROTATE_PROMPTS`, which this extension stopped writing when the Prompts and
Gate sections were merged — so rotation had no way in from the product at all, and its only surviving
effect was that lie in a dropdown. Rotation is removed from both halves; two different lenses on one
change are still available by picking them on two rounds. `COAI_ROTATE_PROMPTS` keeps working as the
alias for the two dealing switches. Nothing was lost: rotation was measured worse than asking the
universal question twice — 17 distinct findings against 25, for less money.

**The translator is gone.** A `call_human` question is one fixed English sentence and three buttons,
so there was nothing left to translate. `Ask and answer in`, `Translated by` and the settings behind
them are removed, along with three tooltips describing controls that no longer existed — now caught by
a test that fails when help describes a control the panel does not render. **The help's own five
languages are untouched**: that is the reading side, and every article that changed in this release was
rewritten in all five.

**Help brought level with the product**, in English, Русский, Українська, Deutsch and Español: the
per-role gate, the dealing switch, the conventions pass that owns round 1 of every code role, money and
the tilde that separates a billed figure from a computed one, and the ⤤ button that installs a
vendor's CLI with the command for the OS the terminal will actually run in.

## 0.18.0 — 2026-09-01

**Money, for the vendors that do not report any.** Only Claude prices its own runs, so every other
row read a dash — true, and useless against the question you actually have. Each reviewer now takes
two rates, `$ / 1M in` and `$ / 1M out`, and the spending section shows what a vendor cost. The rates
come from YOU, never from a table shipped here: a price list would be wrong for anyone on a flat
subscription, wrong the first time a vendor changes a price, and wrong silently both times.

What is worked out from a rate is marked with a tilde — `~$0.42` — and what a vendor actually billed
is not. The totals keep the two apart for the same reason. The rates never leave the panel: the
ledger records tokens, which are facts, so correcting a rate re-prices your whole history.

**Rounding fixed while in there.** There were two `money` functions, and the one the spending section
used rounded to cents — so a round costing $0.0004 displayed as `$0.00`, which reads as free. Its
twin, four lines away in another file, carried a comment warning about exactly that. One now.

**The markdown rounds view renders as a table again.** Its delimiter row had eight cells against a
nine-column header after the `What` column was added, and markdown answers a mismatch by not
treating the block as a table at all — hence a preview full of pipes. The columns are declared once
and the header, the delimiter and every row are built from them; cells are flattened, so a reviewer
sentence carrying a newline can no longer end the table mid-row.

**The code stage says its own arithmetic.** "Three reviewers per vendor" made a reader ask whether
each reviewer runs six times. It does not — six is the number of reviewers in a round — so the
section now multiplies it out in your own numbers: *2 vendors × 3 roles = 6 reviewers per round, each
runs once per round, up to 2 rounds*.

**And the panel no longer lies about round 1.** It showed `Universal` for a round the server would
run `Conventions` in, because the conventions rule had been added on the server side only.

## 0.17.0 — 2026-09-01

**WSL works, and this is the release that makes it possible.** Three separate blockers, measured
rather than assumed:

- **Every reviewer row now has a CLI path field.** It had none, and the environment variable that
  used to serve the purpose was read only in a branch the panel never uses — so from the moment
  anybody opened this panel, saying WHERE a CLI lives was impossible. In WSL that is fatal: `codex`
  and `gemini` resolve there to the WINDOWS npm shims through the interop PATH, which run Linux node
  against a Windows install and die. Empty still means "look it up on PATH", which is right almost
  everywhere.
- **The install button offers only what a vendor itself publishes.** Codex, Gemini and Claude have
  official npm packages and the button gives you the exact line. Antigravity does not: `agy` ships
  with the Antigravity app and npm has no package for it. There IS a convenient `antigravity-cli`
  snap at Google's own version — published by a third party — and it is deliberately NOT offered. A
  button that installs software gets pressed without reading, so it may only ever offer an official
  source, and a test now holds every command against that rule.
- **On Linux, an Antigravity reviewer says so plainly** instead of reporting a missing file: Google
  publishes no Linux CLI, so use codex or claude there — or, on WSL, point the reviewer's new CLI
  path field at a Windows `agy.exe`, which does run through interop (measured).
- **A round now tells you when a CLI is installed but not signed in.** A fresh codex answers with
  five reconnect attempts and two 401s; nothing in that wall says to run its login. Same for a
  directory the CLI has never been trusted in, which every review worktree is.

## 0.16.0 — 2026-09-01

**The gate reads your project's own rules, and spends the first code round on nothing else.** Every
repository carries written conventions — `CLAUDE.md`, `AGENTS.md`, `GEMINI.md`, `.claude/rules` — and
the reviewers had never been shown a line of them, so the gate could call a change well written by
its own standards while it broke four rules the project enforces on its humans. Round 1 of all three
code reviewers now judges the diff against those rules and nothing else, quoting the sentence it
breaks. Pick something else for round 1 and that still wins.

The prompt for it was chosen by measurement — three variants, two vendors, plus a variance control —
and the measurement decided nothing: they were indistinguishable, and across 56 findings not one
cited a rule that did not exist. What mattered was putting the rules in the prompt at all. The record,
including the violation all eight cells missed, is in `research/RESULTS_conventions_prompt.md`.

**Rounds and threshold are set per stage.** Plan review defaults to 3 rounds and 2 findings; code
review to 3 and 3. One number for both was strict on a page of text and impossible on a diff of a
dozen files — measured here, where the plan stage passed at two and the code stage never passed.

**A `call_human` verdict is answered with three buttons**, not a text box: keep going with another
set of rounds, stop and act on the findings, or stop and talk to me. Each says what it will cause.
And they now DO something — a typed answer to that card used to be written to a file nothing read, so
you could decide, watch the card disappear, and have changed nothing. None of the three ships a
change over open findings; an override meaning "ignore all this" is an off switch on the gate.

**The Prompts and Gate sections are reframed**: the plan role in its own frame, the three code roles
in one, each with a coloured edge from the sibling product's palette — and each showing only the
rounds its own stage will actually run.

## 0.15.0 — 2026-09-01

**Install a reviewer's CLI from its own row.** The new `⤓` button beside `▶` opens a terminal with
the install command typed and waiting. A fresh WSL box has none of these CLIs and the panel is where
you are standing when you find that out; the answer living on somebody else's docs page is why a
reviewer never gets added. The command is the same in PowerShell and bash — npm does not care — so
what is chosen per shell is how to get node first, read from your terminal profile rather than from
the platform. The Antigravity CLI ships with its app rather than through npm, so that row opens the
instructions instead of a command that would fail.

**`▶` opens the right CLI.** Its executable came from a two-step chain that fell through to
`codex`, so an Antigravity row started a different vendor's CLI under that vendor's name — on the
button whose whole purpose is signing that vendor in.

**An update from the ⋯ menu repaints the panel too.** Only the panel's own button did, so an update
started from the menu left the Server section showing the version it had just replaced — the very
symptom the button was fixed for. Both doors repaint now.

**A blocked update tells the truth about which failure it was.** A sharing violation (something has
the file open) and an access denial (a read-only attribute, an ACL) are different problems with
different cures, and collapsing them sent people to close a program that was never the reason. They
are classified by error code now, and the ambiguous one names both possibilities instead of
asserting one.

**Two clicks are one install**, and a failed one leaves the next click free to retry.

Every fix above except the first came out of a real review round through the gate itself, on one of
this extension's own commits. Two of them were findings both vendors raised independently.

## 0.14.3 — 2026-09-01

**The spending section is legible.** It looked switched off, and nothing was broken: `.usage` was
defined twice in the panel's stylesheet — once for the per-round line in Recent rounds, once for
the spending card. CSS does not care which was meant, so every card rendered at 70% opacity and the
lines inside it at 45%.

The card is `.spend` now, with the vendor and its cost at opposite ends of the row instead of
reading as `antigravity—`, and with the tokens at full strength: they are what the section exists
to show, so they are no longer styled as a hint. The window tabs got a hover, so a live control
stops looking like a label. A test walks the emitted CSS and fails on any selector defined twice —
dimming has no other symptom, and nobody goes looking for a stylesheet collision.

## 0.14.2 — 2026-09-01

**The Update button works.** It posted `installServer`; the panel's message handler had no case for
that name, so every click fell into `default: return` — no error, no notification, nothing in a
log. A button wired to nothing looks exactly like a button whose work failed silently, which is why
it took somebody reporting it rather than a test.

The panel's command vocabulary is now declared once, beside the markup that emits it, and the
handler switches over it with an exhaustiveness check: a command without a case no longer
compiles. A test covers the other direction — a button posting a name nobody declared.

**An update blocked by the running server says what to close.** Windows refuses to overwrite a
binary that is executing, and the MCP client holding `coai-mcp.exe` open is the normal case at the
moment you press Update, because that client is what started it. The message names the cure
instead of an errno.

## 0.14.1 — 2026-09-01

**The rounds view refreshes while it is open behind another tab.** "Open" was asked of
`workspace.textDocuments`, which is the editor's own cache — VS Code is free to drop an entry for
a file nobody is currently looking at, and it does. So a rounds view left open behind another tab
quietly stopped being rewritten, and the only symptom was a number that would not move. It now
asks about a TAB, which is what the person actually sees. A loaded document with unsaved edits
still wins: an automatic rewrite must never discard something somebody typed.

## 0.14.0 — 2026-09-01

**Antigravity is the reviewer you get, not one you have to know about.** The adapter shipped a day
earlier and nothing used it: no preset offered it, every default still named `gemini`, and a saved
reviewer list therefore went on naming a CLI that Google had closed. Supporting a vendor and
DEFAULTING to it turn out to be different changes, and only the first had been made.

Antigravity is now a preset and a shipped default. A reviewer saved with `runtime: "gemini"` is
migrated to it, keeping its id — the id names the row, its usage history and its vault key, so
renaming it would orphan all three. A vendor with its own base URL is never touched: that is not
Google's CLI at all. Gemini remains in the list, marked retired, for a Workspace account that still
has Code Assist.

**A `call_human` verdict now reaches you** — see the server's 0.7.0 notes; the panel showed *No
ConnectOtherAIs review is waiting on an answer* while a gate sat blocked, twice in one day.

**The spending window buttons work.** Today, Month and Year recorded the choice and repainted
nothing, so the section sat on Week for good. The panel repaints on a key over its state, and
anything missing from that key is a control that can never change; `usageWindow` is in it now. The
spending rows became a live region instead, so they advance mid-round without closing a dropdown —
and the tabs deliberately stay outside that region, because a button inside a patched one loses its
click listener on the next tick.

**`rounds.md` refreshes for a restored tab too.** "Is it open" compared two Windows paths exactly,
and VS Code answers a lower-case drive letter for a tab it restored and an upper-case one for a tab
the extension opened — so a restored tab silently stopped being refreshed and the file went stale
while rounds kept running.

**The help speaks five languages.** English, Русский, Українська, Deutsch and Español, one module
per language, with a visible English fallback for anything not yet translated. Two new tests keep
it that way: one fails when an article exists in no translation, one fails when a "translation" is
the English text pasted across.

## 0.13.1 — 2026-09-01

**macOS is a supported platform.** The release now builds `osx-arm64` and `osx-x64` beside the
Windows and Linux ones, and the extension maps node's `darwin` onto .NET's `osx` — the missing
line that told a Mac there was no build while the runtime had supported one all along.

The "no build for your platform" message is now built from the RID list instead of being typed,
so it cannot name a matrix that has moved on, and a test holds the extension's list against the
workflow's own matrix.

## 0.13.0 — 2026-09-01

**A help page, behind the yellow ? in the title bar.** Searchable, in English or Russian, with the
± text size every page of its sibling product carries. Seventeen articles in one fixed shape —
what it is, why, how to set it up, how to use it, what can go wrong.

The first four are the first four things you do: install the server, choose reviewers, tell your AI
to use the gate, set the gate. Then one article per panel control, then the machinery you cannot
see from the panel: where a reviewer actually runs, what happens when one fails, how a setting
reaches the server, and what the audit trail holds.

**The prompts, in full.** Every prompt the product sends, verbatim, held byte-for-byte against the
server's own files by a test — so the page cannot quietly describe a question the product stopped
asking. Overriding one is a file in the server's data directory, and the article says how.

Two tests keep the help alive: one fails the build when a command or setting has nothing written
about it, and it found two gaps on its first run.

## 0.12.0 — 2026-09-01

**A `call_human` verdict now reaches the human.** It used to be an instruction to the calling AI,
and whether a person ever heard about it depended on what that AI did next — so a gate could
exhaust its rounds and the panel would sit empty all day. The server raises a notice with the open
findings; it appears where every other question does, and answering it works the same way.

**The rounds file and the panel tell the same story.** Two renderers over one file had drifted:
`PlanReview` in one and `plan review` in the other, the round's subject in one and not the other.
Same columns, same words, one function.

**A billion-minute round is gone.** Rounds written before the start time existed carry .NET's
default date — year one — and the subtraction rendered `1065396701m 44s`. A duration longer than a
day is a missing start, not a long review.

**Gemini is marked retired in the picker**, because it is: Google closed Code Assist for
individuals and the CLI now refuses before reaching a model. Pair with **coai-mcp 0.5.3**, which
reports that failure — and four others — as what to DO rather than as a stack frame.

## 0.11.1 — 2026-09-01

**A round says what it was about.** Recent rounds led with `main · PlanReview 4`, which names the
gate and nothing that went through it — a week of work read as a column of numbers. Each round now
carries the plan's title, or its file name when a path was passed, and the stage is spoken the way
a person says it: *plan review 4 · main · call_human · 3 gating*.

Needs **coai-mcp 0.5.2**, which is what derives and records the subject; rounds written by an
older server simply have none.

## 0.11.0 — 2026-09-01

**The Server section tells you what is published.** It shows the installed version, the newest
published one, and an Update button when they differ — plus *Check again* for an answer right now.
The published version is shown even when it matches, because "up to date" and "the check never
ran" look identical when only a mismatch is displayed.

And the check really never ran: it asked GitHub for the newest release of ANY kind, and this
repository publishes extension releases too, so an extension tag was answering the question "is
there a newer server" and the comparison concluded no. Every time, since the extension line
started.

## 0.10.1 — 2026-09-01

**Antigravity is a runtime the panel actually knows.** It was in the server and missing from the
extension's own list, so a vendor configured as `antigravity` was stored as `codex` — the panel
would have run the wrong vendor's model and reported the answer under the right vendor's name. Its
model list is there too: `agy models` on a Pro subscription reaches Gemini, Claude and GPT-OSS.

**The chart's time tabs work.** The repaint key left out which window was showing, so clicking
Today or Month changed the state and repainted nothing. One missing number in a ledger line no
longer turns every total into `NaN` either.

Pair with **coai-mcp 0.5.1**: failed reviewers are now counted in the spending record with what
they actually consumed (they used to read as free, under-reporting a round by about half), an
answer that cannot be parsed leaves the vendor's real transcript on disk instead of an empty file,
the ledger survives a second server writing beside it, and the repair launch no longer hands an
agentic reviewer a checkout — which is what made one code round in three lose a reviewer.

## 0.10.0 — 2026-09-01

**Prompts per round.** Each reviewer role now has a universal prompt and two narrow lenses, and the
new *Prompts per round* section picks which one each round uses — or rotates through them
automatically. Rotation is off by default, and the README says plainly what the measurement behind
the lenses does and does not establish: the same prompt on the same text three times produced 6, 4
and 5 findings whose overlaps were 3, 1 and zero, so the lenses are an aim rather than a proven
improvement.

**What each AI has used.** A new section charts tokens, money and time per vendor over a day, a
week, a month or a year, with totals and averages. Failed reviewers are counted too: a run that
burned ninety seconds and answered nothing is exactly what a spending record must not hide. A
vendor that does not price its own runs shows a dash, never `$0.00`.

Pair it with **coai-mcp 0.5.0**, which adds the Antigravity CLI as a vendor — Google retired Gemini
Code Assist for individuals, and `agy` is the migration — reads each vendor's token accounting the
way that vendor actually reports it, and writes the spending ledger this chart reads.

## 0.9.1 — 2026-08-31

**The packaged extension is the extension you built.** `vsce package` was bundling after it had
already collected the files, so a release could ship a stale `dist/`. Ordered properly now — this
is the first build where the version on the Marketplace is guaranteed to be the code in the tag.

Pair it with **coai-mcp 0.4.0**, which is where this release's real news is: a per-reviewer audit
trail, settings that apply to the next round instead of the next restart, and six defects a real
end-to-end run found — including a vendor configured as `claude` that was silently running codex.

## 0.9.0 — 2026-08-31

**A round tells you what it is doing while it does it.** The server now writes a round to disk the
moment it starts, not when it ends, and updates it as each reviewer moves — so a ten-minute code
gate shows "4 of 6 answered, 2 running" with every reviewer named, in the panel and in the rounds
view, instead of showing nothing at all until it finished. A round abandoned by a crashed server
reads as *interrupted* rather than running forever.

**Tokens and money, per round.** Each round reports what it consumed, read out of each vendor's own
reporting: tokens from every CLI that says, and money only from a CLI that prices its own run
(Claude does). A vendor that reports no price is shown as "no cost reported" — never as $0.00,
because unknown is not free.

**The rounds view is a real file.** It is written to `rounds.md` in the server's data directory and
opened from there, so closing it no longer asks whether to save. It is rewritten while it is open,
so a running round advances on screen.

**The dropdowns stay open.** The panel repainted itself on a timer, and a repaint closed whatever
picker you had open after two or three seconds. Now only a change you make repaints; the live parts
are patched in place.

**A ▶ beside each reviewer** opens that vendor's own CLI in a terminal with its usage command ready
at the prompt — for checking an account, reading what you have spent, or signing a CLI in.

**Removing a reviewer asks first**, and every reviewer that ships as a default can now be added back
from the presets — Gemini could not be, which made removing it permanent.

**Fixed.** `resolve` failed with an invocation error unless the human-override argument was passed,
which broke the ordinary path of every round. Every prompt reaching a vendor carried a stray
byte-order mark, and a CLI that exited before reading its input could crash the launch instead of
failing as one reviewer. The human "proceed" override could skip a configured escalation ladder.

## 0.7.0 — 2026-08-31

First public release.

**The gate.** Two stages, both driven by your own AI through the `coai` MCP server: the plan before
anything is implemented, the diff after. Three independent reviewers per vendor on the code stage —
architecture, security and reliability, UX-DX and code performance.

**A count you can trust.** Only blocking and major findings gate. The same defect from two vendors
merges into one finding carrying both names, resolving toward the worse severity when they disagree.
A finding rejected with a reason stops counting unless it is raised again with a new argument, and a
rejection without a reason is refused. A partial round says which reviewers were missing and why.

**When a decision is yours.** The question appears in VS Code — dialog, status-bar item, and the
panel — with the findings that still gate, and blocks until you answer. After the timeout it tells
the AI to ask you in the chat; the question stays open. Nothing is decided by your silence.

**Your language.** English, Español, Deutsch, Русский, Українська. A question already in your
language is left alone; anything else is translated by a small fast model, and your answer is
translated back for the AI that asked. If the translator cannot run you get the original with the
reason, never an error in its place.

**Reviewers are a list, not a fixed set.** Add a vendor from a preset or by name and base URL,
remove one, switch one off, choose its model. Codex's model list comes from the CLI's own cache;
Gemini's and Claude's are curated, and the panel says which is which.

**Nothing to leak.** No port is opened — the halves talk through files they both already use. No
secret is stored: keys live in one CredsForDevs entry, and the extension holds only a revocable pass
to it. Reviewers run read-only in a worktree pinned to one commit, with the write tools denied.

**Known limits.** macOS server builds are not published yet, and the installer says so rather than
downloading something that cannot run. De-duplication compares wording, so two vendors describing
one defect in entirely different words can still be counted twice — it errs toward gating, which is
the safe direction.
