<!-- words: tests, critical tests, additional tests, definition of done, acceptance, review_tests, test review, manual tests -->
# The tests gate: are these the right tests?

## whatItIs

The tests gate asks other companies' models one question: are these the fewest tests that still keep the work safe? It comes after the code is reviewed and before the pull request.

Your AI sends three things: the tests, the definition of done and the acceptance checks. Every test is in one of two groups. A **Critical** test protects something that must not break. An **Additional** test is useful, but the work is safe without it.

## why

An AI often writes many tests that check the same thing, and forgets the one that matters. Too many tests are slow to run and hard to change. This gate looks for missing tests and for tests that nobody needs.

## setup

There is nothing to install. The models that review code also review tests. A Team server takes no part in this gate.

Open **Settings**, then **Reviews**, then **Stages**, and find **Tests stage**.

![stage] The Tests stage with its one role, The tests

- **Rounds**: how many rounds the gate has. It is 1 unless you change it.
- **Passes at or under**: how many important findings may be left. It is 5 unless you change it.

The **Active** tick of this role cannot be removed while it is the only role of its stage. If you do not want the gate, tell your AI not to call it. Nothing else waits for it.

## usage

Your AI calls the gate with the tool `review_tests` when the tests are written and committed. You can also ask for it in your own words, for example "run the tests gate". It needs:

- **The tests**: the name of each test, its group, and the file it is in when there is one.
- **The definition of done**: what must be true when the work is finished, in 200 characters or more.
- **The acceptance checks**: what else is checked at the end, and who does it, your AI or you. The list may be empty. A check for you needs a reason why no program and no AI can do it. It also says what to do and what you must see. At most 5 checks may come before a release and 2 after it. For more, your AI gives a reason.

The server counts the tests before any model is asked:

- There are never more Additional tests than Critical ones.
- With six or more Critical tests, there are at most half as many Additional ones. Seven Critical tests allow three Additional ones.

If the count is wrong, the call is refused with the reason. No round is used up. Then the reviewers look at the three things and at the committed change. They say which Critical test is not critical, what is missing and which check has no value.

Your AI answers each finding. The article on the gate explains the verdicts. With `revise` it changes the tests, commits them and calls the gate once more.

The checks for you come after this gate. Your AI shows them in the section **Manual tests** of the sidebar. The article on manual tests says how you answer them.

![round] One round of the tests gate in the log, with a finding that was accepted (took) and one that was rejected (declined)

## whatCanGoWrong

- **The call is refused because the code stage is open.** The code review has to be finished first: its last verdict is not `revise`, and all its findings are answered.
- **The call is refused because of a check for you.** A part of it is missing, for example the steps or the reason. Your AI has to complete it. A check that already waits for you cannot be left out of the list.
- **The call is refused because of the count.** Your AI has to delete or join Additional tests, in the files and in the list. If a test is in the wrong group, it corrects the list.
- **Code changed while the tests were being fixed.** The code round did not see that change. Your AI answers the findings about the tests, and then calls `review_code` with `again: true`.
- **The verdict is `not_reviewed`.** No model answered. The tests were not checked. The round in the log says why. Repair the cause, then ask your AI to call `review_tests` again.
