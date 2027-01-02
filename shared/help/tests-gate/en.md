<!-- words: tests, critical tests, additional tests, definition of done, acceptance, review_tests, test review -->
# The tests gate: are these the right tests?

## whatItIs

The tests gate asks other companies' models one question: are these the fewest tests that still keep the work safe? It comes after the code is reviewed and before the pull request.

Your AI sends three lists: the tests, the definition of done and the acceptance checks. Every test is in one of two groups. A **Critical** test protects something that must not break. An **Additional** test is useful, but the work is safe without it.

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

Your AI calls the gate with the server tool `review_tests` when the tests are written. You can also ask for it in your own words, for example "run the tests gate". It needs:

- **The tests**: the name of each test, its group, and the file it is in when there is one.
- **The definition of done**: what must be true when the work is finished, in 200 characters or more.
- **The acceptance checks**: what has to be looked at by hand, and by whom. A check that only a person can do needs a reason.

The server counts the tests before any model is asked:

- There are never more Additional tests than Critical ones.
- From six Critical tests on, there are at most half as many Additional ones.

If the count is wrong, the call is refused with the reason. No round is used up. Then the reviewers look at the lists and at the code of the branch. They say which Critical test is not critical, what is missing and which check has no value.

Your AI answers each finding, just as in the other stages. With the verdict `revise` it changes the tests and calls the gate once more.

![round] One round of the tests gate in the log, with a finding that was accepted and one that was rejected

## whatCanGoWrong

- **The call is refused because the code stage is open.** The findings of the code round must be answered first.
- **The call is refused because of the count.** Your AI has to remove Additional tests, or move a test to the other group if it was listed in the wrong one.
- **Code changed while the tests were being fixed.** The code round did not see that change. Your AI can call `review_code` with `again: true`.
- **The verdict is `not_reviewed`.** No model answered. The tests were not checked. The round in the log says why.
