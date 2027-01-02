<!-- words: failed, error, timeout, rate limited, quota, retry, exit, not started, unparseable, cancelled, partial, no answer, resets, signed out -->
# Under the hood: what happens when a reviewer fails

## whatItIs

A reviewer is another program or a model on the network, so it can fail. Then the round goes on with the others and says who failed and why.

![round] A round in the log. One reviewer ran out of time, and one is not signed in.

## why

Silence is not approval. A round with two answers of four must not look like four approvals. If nobody answers at all, the verdict is `not_reviewed`, and that is never a pass.

## setup

Nothing to set up. Two places hold limits that matter here: **Reviews › Limits**, and the card of each model in **Models**.

## usage

Open a round in **Show review rounds**. Each reviewer has one line with its state. Your AI gets the same reasons.

- **timeout**: it was not done in time. Raise the time in **Reviews › Limits** or on the card, or lower the effort of the model.
- **rate limited**: the vendor refused because of too many requests or a used-up quota. coai tries again up to four times, with longer and longer pauses, as long as the time of the reviewer lasts.
- **exit** with a number: the program ended with an error. The reason stands after it.
- **not started**: the program is missing, or coai refused to start it. The reason stands after it.
- **unparseable**: it answered, but not in the form that coai needs. coai has already asked once more for the right form.
- **cancelled**: the round was stopped, for example by its own limit.

**If the vendor says when its quota comes back**, coai believes it. If that is later than the reviewer can wait, coai does not try again. The card of the model then shows "quota out — resets in …" until that time.

For well-known errors coai says what to do, for example to sign in, to install the program again, or to update it.

## whatCanGoWrong

**The reason says that the CLI is not signed in.** Press `▶` on the card of the model and sign in. Windows and WSL each need their own sign-in.

**The reason says that the CLI is not on the `PATH`.** Press `⤓` on the card to install it, or write its path under **Connection**.

**The reason says that the CLI does not know an option.** It is too old. Press `⟳` on the card.

**A reviewer is "unparseable" again and again.** Its answer is kept in the folder `unparseable` of the coai data folder, and the reason names the file. Often a stronger model or a smaller change helps.

**The same model fails in every round.** Press **✓ Check** on its card. If you do not need it, switch it off, so that no round waits for it.
