# Bugz: the defects your gate already found

## whatItIs

Every finding you ACCEPTED is a defect a human confirmed. **Bugz** reads them back as material rather than as a log: it finds the method each one was about, finds the commit that fixed it, and keeps the pair. **Collect** does the finding; **Review bugs** is where you decide what to keep.

## why

A review gate produces something most tools throw away: pairs of code that were wrong and then right, each one confirmed by a person rather than guessed at. Measured on one real database on 2026-09-15 — 8 687 findings narrowing to 462 usable ones across 115 stories and 15 repositories.

**It reads only what is already on your machine.** The findings came from your own rounds and the code comes out of your own git history. Nothing is sent anywhere by collecting.

## setup

Choose a **ranking model** — only engines running on this machine are offered, and that is deliberate rather than cautious: a finding's title and description are the reviewers' own words about your code, and they are NOT anonymised. The anonymiser runs later and only on source. So that step reads them here or not at all.

Then press **Collect**. The section shows the run as it goes and what it made of each candidate when it ends.

## usage

A run decides every unprocessed finding and writes down what it decided: **collected** with the commit that fixed it, **skipped** with a reason, or **failed**. Skipped is ordinary — a language nobody parses here, a commit no branch reaches any more, a fix that is not in this repository — and the reason is kept so the rate is a measurement rather than a shrug.

The run is remembered, so closing the window or pressing F5 changes what you SEE and never what happened. Press Collect again later and it takes the ones nobody has looked at yet.

**Who holds a key** is the other half: the contributor keys your ingest server has issued, what each has sent, and the button that ends one. Run **Set the bugs admin key** first — it is kept in the editor's secret storage on this machine, never in settings, because settings sync and an admin credential that follows you to another machine is one nobody can account for.

A key is shown ONCE, when it is issued. If you close the window before copying it, the tab offers it again on the next open and can revoke it for you — the server will not show it a second time. Revoking asks first and names the key's note and the month it was last used, because the ids are hex and look alike.

**Send** is the last step, and the one this section could not do at all until now: it uploads the pairs you kept, through the same one-shot somebody used to run by hand in a terminal. Run **Set the bugs contributor key** first — a different key from the admin one, kept in the same place and for the same reason.

Each key is filed under the ingest server it belongs to, so a side that names another server has no key until you set one for it there. Keys saved before keys were filed per server are kept aside and sent nowhere: **Settle old Bugz keys** adopts them for this side's server — only if that server issued them — or discards them.

**Where the pairs go** is the last button of the section. **Set the ingest server…** asks for the address of the bug ingest server; once one is set the button reads **Ingest server: <address>**, so the destination is on screen every time you press Send, and pressing it changes it. An empty address sends nowhere.

A pair is marked as sent only when the server says it holds it, so an interrupted send loses nothing: press Send again and the ones that arrived are recognised rather than stored twice. While a send runs the button says so, and it still says so after a reload, because the run is written down where both halves can see it.

**Review checkouts on this machine** is a command in the palette, and the other half of the *Check out <sha> in a new window* button on a row. It lists every checkout that button has made here — which repository, which commit, when, and whether it is still usable — opens any of them, and gives one back.

A removal is REFUSED, by name, if the checkout holds anything of yours: a file you changed, a file you never committed, or either of those inside a submodule, which a plain status sees but never names. Ignored files are the case nobody expects — a `.env`, a local config — so they are counted, some are shown, and they go only if you ask a second time.

**CoAI: choose** on every row puts that pair into a chat — Where, Why, Fix, Complexity, Before, After and your comment, the words you are still typing included — and sends nothing: you choose the model and the question in the chat, as the right-click *CoAI: choose* leaves them. Each bug gets a conversation of its own, named after its method; pressing it again brings that conversation back without touching what you had started writing there.

**Every line of a Before and After is numbered.** A skeleton counts from its method's first line, because only the method was kept; the real code counts as its file does at that commit. The number and the +, − or ~ beside it are drawn, not written into the code, so a copy of the code carries the code alone.

## whatCanGoWrong

**A run that was interrupted says so.** Close the window mid-run and the row stops saying it is alive; the next time anything asks, it is marked interrupted rather than left looking like it is still going. What it had already decided is kept, because each candidate was written as it was decided.

**More than half of the commits are unreachable, and that is normal.** Squash-merge deletes the branch a round ran on — 55.7 % of measured candidates — but the objects survive, so the method can still be read and the search can still be bounded by the next round in the same session.

**A model that is not local is refused, wherever it came from.** The panel will not offer one, and the collector refuses one anyway before it reads a single finding — a picker is not a guarantee.
