# The Review bugs page: keep, drop, and read the code

## whatItIs

**Review bugs**, in the Bugz section of the sidebar, opens a page with every pair Collect has made: one row per method, collapsed, with its severity, category, title and your decision so far — *undecided*, *kept* or *dropped*. The line above says how many are still waiting on you. Opened, a row shows where the finding was and what the reviewers said, the code Before and After, the buttons that open that code, and **Your comment on this pair**.

## why

A pair is sent only if a person kept it, and a person can only keep what they have read. Two hundred pairs each showing two skeletons is a page nobody scrolls, so what the page shows first is the LIST, and the code when you ask for it — and every way of reaching the real file says which revision it is.

## setup

Nothing to set up. The button is off until Collect has made at least one pair. **Which project** and **Which language**, above the list, narrow it to one of each.

## usage

**Tick rows, then decide them together.** **Keep selected** and **Drop selected** decide every ticked row, **Clear selection** unticks them all, and the box in the header ticks every row. **Expand all** and **Collapse all** open and fold every row; a click on a row's line opens that one.

**Real code** switches the Before and After from the anonymised skeletons to the methods as they really are. It is a view only: what a send transmits is the skeleton, whatever this shows.

**Three ways to the code, and each says which code it is.** **Open at <sha>** opens the file as it was at the commit the reviewers read, read-only, straight out of git — even when no branch reaches that commit any more, which after a squash-merge is the usual case. **Open CURRENT (may differ)** opens the file as it is in your working tree now, which is where a fix would be made and may no longer be the code the reviewers read. **Check out <sha> in a new window** checks the whole repository out at that commit into a folder of its own; it is slower, because it is a real checkout and the first one also fetches the submodules. **Who calls this?** asks the language support who calls the method and what it calls — in the CURRENT checkout, which the button says before you press it, because the row is about the commit the reviewers read.

**Your comment on this pair** travels with it: it is sent with the pair to the corpus server, in public and not anonymised, exactly as you typed it, up to a thousand characters. Once the server holds the pair the box is read-only and says when it was sent.

## whatCanGoWrong

**A page that could not read the pairs says so**, with the server's reason, and *Nothing has been collected yet* means something different — press Collect. The two send you to different places, which is why they are never the same sentence.

**A comment is public.** It is the one thing on this page that is sent as you wrote it rather than anonymised, and the line under every comment box says so. A comment the server did not store after the pair was sent is named on the row, with the reason.

**Open at <sha>** is not offered when the commit or the file at it cannot be read, and the row says why beside it rather than offering a button that opens nothing.
