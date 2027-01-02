# Design and architecture gates

## whatItIs

Two gates between the plan and the code, for a change you want to see before it is built. At a gate Claude draws 2–3 variants of the change beside *Today* — screens for design, diagrams for architecture — and you, or the models, pick one. The sidebar lists their files in **Design gates** and **Architecture gates**.

## why

A plan in words does not show what a screen will look like or how the parts will connect. Choosing between drawings before the code is written is cheaper than changing the code afterwards.

## setup

A plan sent to `review_plan` must carry two lines, `UI change: yes|no — <reason>` and `Architecture change: yes|no — <reason>`. A plan without them is refused before any round.

In Settings, **Reviews › Stages** has two selectors, **Design gate** and **Architecture gate**. **Wait for me**, the default, makes the agent wait for you. **Let the models pick** has each of the gate's reviewers pick with a reason: the pick is recorded only when every one answers and all agree, otherwise you get a notification and choose.

**Language of the gate texts** (`coai.gateLanguage`), below them, is English, Russian, Ukrainian, German or Spanish: the buttons, the headings and the explanations that the agent writes. Words inside a drawing stay as they are in the product. It counts from the next file that Claude draws, with no restart. A file that is already drawn keeps its language, but the buttons around it change when you open it again.

## usage

When the plan says yes, after the plan stage the session goes to the architecture gate (if architecture is yes), then to the design gate (if UI is yes), and only then to code review. At a gate Claude draws the variants, coai checks the file, other vendors' models review it once (`review_variants`), the agent fixes it and shows it (`show_variants`), and then you choose or the models pick.

Each sidebar section lists only the files that wait for you, under the name of the terminal session whose agent asks, newest first. The others, those decided last, are on the **Gates** tab of **Show review rounds**: when, title, what was chosen and by whom — you or the models — or *Redraw asked* or *Models picking*. Press a title there to see every variant that was offered, with its effort and risk, and your note. ⟳ on the tab looks again on every side, also on the servers that are open in your terminals. **Open** shows the file in a VS Code panel.

Both pages look the same. The row over the drawing has a tab for each variant (**1**, **2**, **3**), **Compare** for any two side by side and **All**, and **Today** when the thing exists already. A design opens on variant 1, an architecture on **All**, and a decided file on the chosen variant. Beside the tabs are the list of screens, **Interact** and **Move**, the change marks (added, changed, removed) and the zoom, which moves every drawing together. **Narrow** and **Wide** open the explanations at the right: the problem, what changes, the variants with good and bad, effort and risk, the comparison and the review. **Recommended** marks one variant, and its card says why. **Wide** puts the variants and the comparison in a column of their own; a narrow panel has one column. Press the width that is on to hide the texts. The gear beside them keeps how the texts are when a gate opens, and whether the screens of a drawing are a list or buttons in a row of their own. The same two are in Settings on **Reviews › Stages**. A file drawn by an older coai keeps its look. Every block of a diagram has a hover text.

The row on top of the panel has the title, one button per variant, **Neither** (it needs a note: what the new drawings must do differently), **Add a note** and **Send**; at its right are the number of the file, **Go to …** and the icons for a saved copy and for full screen. A press on the number copies it. **Go to …** copies it too and shows the terminal of the agent that asks, or attaches its saved session: paste the number there to talk about the file before you choose, or after. When coai does not know the terminal, the button is off. A long name is cut, and its tooltip has all of it. Nothing is preselected. After the choice the buttons stay, all off, the chosen one marked, with who chose and, when the server knows it, when; **Note** opens the note. The code reviewers then read the chosen variant and your note with the scope.

**Screenshots in the note.** Press **Add a note**: it opens as a column at the right. **Ctrl+V** there adds a screenshot, and a field under it is for what you mean on it. A note takes up to 5 pictures (PNG, JPEG, GIF or WebP), 5 MB each and 12 MB together. A press on a picture shows it large, ✕ takes it away and moves its words up to the note. The agent gets your words and the pictures as files; the reviewers get the words and how many pictures there are. Until you press **Send** the pictures are only in this panel: closing it drops them.

## whatCanGoWrong

**This file is no longer current** — a choice for a file that has been replaced is refused.

**Update coai-mcp to see gate files** in both sections means the installed `coai-mcp` is too old.

Nothing in a drawing can run: coai rebuilds it from an allow-list and shows it in sandboxed frames.

**Update coai-mcp on … to send pictures** means that the `coai-mcp` of that side is too old for them; a note in words still goes. A server that coai reaches only through CredsForDevs takes no pictures at all.
