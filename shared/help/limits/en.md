<!-- words: limit, timeout, minutes, at once, parallel, concurrency, per vendor, round limit, cancelled, rate limit, slow, waves -->
# Limits: how many at once, how long each may take

## whatItIs

**Reviews › Limits** has four numbers. They say how many reviewers run at the same time, and how long they may take.

![limits] The four limits with their first values.

## why

One round can start many reviewers: every model, times every review role. Four code roles and two models are eight. If all eight started at once, your machine would be slow, and the vendors would refuse some of them.

## setup

The first values are good for most people.

- **Reviewers at once**: 3. How many run at the same time, all vendors together.
- **Per vendor**: 2. How many of them may belong to one vendor. So one slow vendor cannot take all the places.
- **Reviewer timeout, minutes**: 10. After this time a reviewer is stopped, and the round goes on without it.
- **Round limit, minutes**: 0. The limit for the whole round. 0 means that coai works it out. The line under the field shows the result.

coai counts in waves. Eight reviewers with three at once are three waves. Each wave may take as long as the reviewer timeout, so the limit is three times ten minutes. Most rounds are done much earlier.

A change counts from the next round.

## usage

- **Raise Reviewers at once** on a strong machine, if rounds take too long.
- **Lower it** if your machine becomes slow during a round.
- **Lower Per vendor** if a vendor often answers that there are too many requests.
- **Raise Reviewer timeout** if a good model is often stopped before it is done.

A model may have its own time limit: **Give up on one answer after, minutes** on its card in **Models**. It wins over the reviewer timeout.

Models on your own graphics card have a rule of their own: one reviewer at a time for each engine, whatever stands here.

## whatCanGoWrong

**The result says that a reviewer timed out.** The round still gives a verdict and names who was missing. Raise the time for this model on its card, or give it less effort.

**Under the round limit stands "shorter than one reviewer's … min — reviewers will be cut off".** Your number is too small. Reviewers that are not done are stopped, and what they found is lost. Set it to 0 again.

**A round takes very long.** Look at the log to see which model is slow. Switch it off, or give it a time limit of its own.
