<!-- words: limit, timeout, minutes, at once, parallel, concurrency, per vendor, round limit, cancelled, rate limit, slow, waves -->
# Limits: how many at once, how long each may take

## whatItIs

**Reviews › Limits** has four numbers. They say how many reviewers run at the same time, and how long they may take.

![limits] The four limits with their default values.

## why

One round can start many reviewers: every model, times every review role. Four code roles and two models are eight. If all eight started at once, your machine would be slow, and the vendors would refuse some of them.

## setup

The default values are good for most people.

- **Reviewers at once**: 3. How many run at the same time, all vendors together.
- **Per vendor**: 2. How many of them may belong to one vendor. So one slow vendor cannot take all the places.
- **Reviewer timeout, minutes**: 10. After this time a reviewer is stopped, and the round goes on without it.
- **Round limit, minutes**: 0. The limit for the whole round. 0 means that coai works it out. The line under the field shows about how much that is.

coai counts in waves. Eight reviewers with three at once need three waves. Each wave may take as long as the reviewer timeout, so the limit is three times ten minutes. A low number in **Per vendor** can make it more waves. Most rounds are done much earlier.

A change counts from the next round.

## usage

- **Raise Reviewers at once** on a strong machine, if rounds take too long.
- **Lower it** if your machine becomes slow during a round.
- **Lower Per vendor** if a vendor often answers that there are too many requests.
- **Raise Reviewer timeout** if a good model is often stopped before it is done.

A model may have its own time limit: **Give up on one answer after, minutes** on its card in **Models**. It is used instead of the reviewer timeout. A model with an API key has **max review time (minutes)**, which covers its whole work in a feature review; in other reviews it gets the reviewer timeout. When **Round limit, minutes** is 0, the round limit follows the longest time a model of the round may take, normally up to eight hours. If you typed a limit, raise it too. The line under the field does not count that time of a model with an API key, so it does not warn you.

Models on your own graphics card follow another rule: each engine, for example Ollama, gets one reviewer at a time. They do not take a place from the others. Kimi also gets one reviewer at a time.

## whatCanGoWrong

**The result says that a reviewer timed out.** The round still gives a verdict and names who was missing. Raise **Reviewer timeout, minutes**, or give the model less effort. If nobody answered in time, the verdict is `not_reviewed`. That is not a pass.

**The line under Round limit says "shorter than one reviewer's … min — reviewers will be cut off".** Your number is too small. Reviewers that are not done are stopped, and what they found is lost. Set it to 0 again.

**A round takes very long.** Open **Show review rounds** to see which model is slow. Switch it off, or give it a time limit of its own.
