<!-- words: manual tests, test by hand, acceptance, check it yourself, screenshot, round, before release, after release, passed, failed, skip, build, merge, person check -->
# Manual tests: what only you can check

## whatItIs

Some things no program can check: how a page looks, an editor or the operating system itself, a real account, a real device, your taste. When a change needs such a check, your AI brings it to you as a short list with full instructions.

The list stands in the section **Manual tests** of the coai sidebar. You answer each test on a page of its own, and your AI reads the answers.

There are as few tests as possible. What your AI can check itself must not come to you.

## why

A question in the terminal such as “please check it by hand” does not say what to check, where, in which version, and why. Your answer is soon lost there too. Here each test says all of this, and the answers are kept.

It also keeps a bad version from going out: your AI is told not to merge and not to release while a test before the release waits for you.

## setup

There is nothing to switch on, and the manual tests have no settings of their own. Your AI must know the rule. It stands in the coai snippet for your repository: copy the new one if yours is older than version 24.

Your AI writes the tests in your language, and the buttons of the page follow it. The page exists in English, Russian, Ukrainian, German and Spanish.

These things happen before you see a test:

- Your AI sends its tests for you to the tests gate, in `acceptance` of `review_tests`. Each one must be whole: what it affects, where to look, at most eight steps, what you must see, what a failure looks like, and why it needs a person.
- At most 5 tests come before a release and 2 after it. For more, your AI must give a reason, and you can read it on the page.
- The reviewers of the tests gate say if a test is not needed, or could be done earlier.
- Before each new round your AI asks other models with `cons`. The switch for this is in the article about cons.

## usage

**The section in the sidebar** has a row for each round that waits for you. It shows the name of the repository, the branch, if the round is before or after the release, how many tests it has, and how long it waits. The name of the terminal session that asks stands above the row, if coai knows it. Press ⟳ to look again.

![section] Two rounds wait, from two repositories. The last line counts the tests that wait for a release

**To do the tests,** press **Open**. The page shows one step at a time.

- The first step is **Open the build**, or **Find the version number** after a release. A build is your product with the change in it. The step says which version to check and how you see that it is the right one. If there is a command, **Copy** puts it on the clipboard. Paste it into a terminal.
- Then each test is a step. Do what stands under **Steps** and compare with **You must see** and **It is broken if**.
- Press your answer, and go on with **Next**.
- At the end press **Send**, at the top of the page.

![build] The first step: the problem, and how to open the right version

**Your answer** is one of five:

- **Passed**: it is as it must be. No words are needed.
- **Failed**: it is not. Write what you saw. Your AI fixes it and asks again in the next round.
- **Skip**: you do not want to check it. Write the reason. This test is not asked again.
- **Does not start**: the build does not open, or it is another version. Write what happened. Your AI repairs that and asks again.
- **Let the agent check**: no person is needed for this. Write why. Your AI checks it itself.

**To show what you saw,** copy a screenshot and press **Ctrl+V** on the page. It goes to the test that is open. Or press **Add a screenshot…** and choose files. Write under the picture what is meant. Press the picture to see it large, and press × to take it away. An answer takes up to 5 pictures, each up to 5 MB, and all pictures of a round together up to 12 MB.

![answer] A test that failed, with a pasted screenshot and the words under it

**Send** works when every test has an answer. After **Failed**, **Does not start** or **Let the agent check** you can send at once. The open tests are then asked again.

Until you send them, your answers stay on this computer. You may close the page and go on tomorrow. coai keeps them for 30 days after the last change. **Clear** erases them.

**The next round** comes when something failed. It has only the tests that are still open. You see your own words and pictures from before, and **What was changed**. The tabs at the top lead to the earlier rounds.

![again] The second round: your words from the first one, and what was changed

**Before or after the release.** A test comes before the release whenever that is possible. Your AI is told to wait for it. A test comes after the release only if it cannot be done earlier, and it says why. Such a test holds nothing back. In the sidebar it first stands in the line **After a release**, and there is nothing to do yet. When the version is out, your AI shows it as a round.

**A skipped test and the issue.** If the work has an issue, your AI writes your reason there as a comment. Everybody who can read the issue can read it. Your pictures are not put there.

**Sent rounds** are in **Show review rounds**, on the tab **Gates**. Each piece of work is one row with the numbers of its answers. Press its title to see the rounds, and **Open** to read one again.

![log] Work with two rounds on the tab Gates, unfolded

**For your AI:** `show_manual_tests` shows a round, `manual_test_result` reads your answers, `record_manual_skip` notes that a reason stands in the issue, and `close_manual_tests` ends the tests of work that is given up. Closed tests never count as passed. The log says “Closed by the agent, not tested” with the reason.

## whatCanGoWrong

- **Send stays grey.** A test has no answer yet, or a picture is still being read.
- **“This answer needs words.”** Every answer but **Passed** needs them. For **Skip** write them in the box of the answer. For the others, words under a picture are enough.
- **“The agent showed a newer round in place of this one.”** Your answers here were not sent. You can still read them. Press **Open the newer round**.
- **Your AI does not go on after you sent the answers.** It may have ended its turn. Write to it that you have answered.
- **The page asks you to update coai-mcp.** The server on that side is too old. Nothing was sent, and your answers stay. Update it in **Settings**, **Setup**, **MCP server**, and send again.
- **A picture cannot be added.** A server that is reached only through CredsForDevs takes words and no pictures. Long answers can be too long for this way too. The page then says by how much to shorten them.
- **The work was merged although a test waited.** The waiting is a rule for your AI, not a lock. coai cannot stop a merge. If it must be impossible, protect the branch where your repository is kept.
- **No test ever comes.** That is normal if a program can check everything. If you miss one, ask your AI which checks it put into `acceptance`.
