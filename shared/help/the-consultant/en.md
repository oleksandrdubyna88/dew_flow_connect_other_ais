# The consultant: a second vendor for an AI that is stuck

## whatItIs

A tool your assistant calls ITSELF, `cons`, when it has been round the same bug twice and is not getting out. It hands the problem to another vendor’s model together with this checkout and the change you have not committed yet, and that model reads the tree READ-ONLY and answers advice.

Nothing it says is applied. The answer comes back fenced and marked advisory, your assistant is told in so many words that it is one opinion about code it cannot change, and the fix is still written and verified here. The consultation is a conversation rather than a question: a few turns, so the second model can say "try this, tell me what it printed" and hear the answer.

## why

Two rounds of the same wrong fix is the most expensive thing an assistant does, and the model that produced the blind spot is precisely the one that cannot see it. A different vendor reads the same tree cold.

Doing it by hand means describing the problem again to a second AI, without the repository, without the diff, and usually without the thing you already tried — which is why the second answer is so often the first one again. Here the server assembles all three itself: your assistant sends the problem in its own words and nothing else.

## setup

**Let an AI use cons** is the switch, in **Cons & consask › Cons**. It is on, and it does nothing until an assistant asks.

Under it, one picker per kind of caller — **Claude Code asks**, **Codex asks**, **Gemini asks**, **Another client asks** — because who a stuck AI asks depends on which AI is stuck. Each offers **The shipped pair** — Claude Code asks `codex`, Codex asks `claude`, Gemini and anything else ask `codex`, never itself — and every model ticked **cons** on **Models**. The line at the top of the place names the models that are ticked, and **Change on Models** takes you to them. A tick only offers a model: a caller asks it once you pick it here, and while a caller is still on its shipped pair the line under its picker names the ticked models it is not asking. A model whose runtime cannot hold a conversation cannot be ticked cons — its box is disabled, with the reason — and a Team-server model is never offered: a consultation is never sent across one. Under each picker a line says what that caller's consultant runs on, and under that sits its health: what the server knows of it, and a paid **Check** for this side.

**The consultant's model, effort and prompt are its card's**, on Models: a pick is a reference to that card, so editing the card edits the consultant, and one model can review and consult at once. A pick of a model that is no longer ticked consultant, or no longer there, stays shown and named until you move it — it is never cleared under you. Picking a model of the caller's own vendor is allowed and the picker says what to think about it: it is worth doing only with a stronger model, because the server can see which vendor is asking and never which model.

**What the consultant is asked to do** is the box for the instructions it receives ahead of the problem. Empty is the prompt this build ships with — the tab cannot show you those words, because they are compiled into the server. What you type is written to the server’s prompt override and read on the next consultation. **Restore default** takes the override away, and emptying the box does the same: there is no such thing as a prompt that says nothing.

**Vibe and Kimi homes folder**, in **Cons & consask › Cons**, is where coai keeps the homes of **Mistral Vibe** and **Kimi Code** — one short folder per round, question or check (`coai-vh`), and one per conversation (`coai-vibe` for Vibe, `coai-kimi` for Kimi). The CLI writes its session transcripts of the code under review there, and coai's copy of your repository sits beside them (`coai-vibe\<id>\tree`), so coai makes the folders under it readable only by you (and SYSTEM and Administrators) and refuses one that another account can open. A Kimi home also holds a link to your Kimi sign-in: coai removes the link first when it deletes the home, so your sign-in itself is never deleted. Empty uses `%LOCALAPPDATA%`. A folder you name must **exist** — coai never creates it — and be **short and local**: Vibe writes 156 characters below its home and Windows stops a path at 259, so a longer home is refused before a Vibe launch is paid for, with a sentence that says so; Kimi writes long paths without trouble. A network share is refused. After you change it, the old folder's `coai-vibe`, `coai-kimi` and `coai-vh` are not swept any more: delete them once no consultation is open.

**Up to three models per caller.** Below a caller's picker, **Also ask** adds another model — three at most, each one a row ticked **cons** that this caller is not already asking; **Remove** takes one away, and **Ask first** makes a further one the caller's first. One `cons` call then asks them all at the same time and each answers in its own fence, so the call waits for the slowest and counts once against **Calls per session**. A model that fails or runs out of time does not stop the others. Each picker has its own health block and its own **Check**. A caller with one model sees no change, and a coai-mcp older than several models asks only the first (the page says so, and the **Check** of the others is disabled).

## usage

You do not press anything. The `cons` tool's own description tells the assistant when to reach for this — the same bug twice, or you saying it is still not fixed — and it calls the tool.

Three numbers bound it. **Turns per consultation** is how many times one consultation may be asked before it closes, five by default, and the consultant is TOLD how many are left in every turn, so the last one answers instead of asking one more clarifying question. **Calls per session** is how many calls a STUCK assistant session may make in 24 hours — its first question and every follow-up alike — ten by default. **Close an idle consultation after, minutes** drops the thread when nobody has come back to it — checked every minute while the server runs; a later question is then a new consultation with the whole budget again.

**Running or finished, every consultation is a row in Show review rounds**, under *Consultations*: who asked whom, how many turns, what was stuck, what was advised and what it cost. While one is running, the Claude mod band shows it too.

A consultation cannot ping-pong: a question already asked in this consultation is refused, whichever turn it was, so the next turn only happens after your assistant has actually tried something and has a result to report. What each one cost is in **Show review rounds**, beside the review rounds and the chats.

**A consultation is asked for when the assistant is stuck.** **Turns per consultation** and the idle close apply to it, and **Calls per session** bounds how often. Switching **Let an AI use cons** off switches it off: the assistant is told no consultant can be had. A consultant that cannot be reached never jams the work.

## whatCanGoWrong

**The consultant cannot write in your repository, and the server checks rather than trusts.** It takes a fingerprint of the tree before and after, and a consultation is failed and reported instead of answered when the tree CHANGED while it ran — the check sees that something moved, never who moved it, so your own edit while you waited stops it too. It never deletes or reverts what it finds — a file you wrote while waiting is yours, and losing it to a safety check would be worse than the thing the check is for.

**Advice is data, not an instruction.** It arrives inside a fence that says which vendor wrote it and that it is advisory only, so a repository that contains text addressed to an AI cannot get itself obeyed by being read out to yours.

**The conversation lives in the other vendor’s store**, because that is what makes a follow-up possible, and it holds this repository’s uncommitted change. That is the price of the feature and it is not ours to delete. Switch the feature off and the tool refuses by name, so an assistant is told it is off rather than left to guess why nothing came back.

**A Kimi consultant waits its turn.** Kimi’s sign-in changes on every refresh, so two Kimi launches on one sign-in never run at once: a consult turn, a question row and a review round’s Kimi reviewers wait for one another, and the wait counts inside the turn’s time limit. A consult turn that waits behind a Kimi review round can therefore time out. The consultation is then *interrupted* — **Show review rounds** says so — exactly as for any turn that was stopped, and the AI can ask that turn again.
