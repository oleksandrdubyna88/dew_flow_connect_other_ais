<!-- words: failed, error, timeout, rate limited, quota, retry, exit, not started, unparseable, cancelled, partial, no answer, resets, signed out -->
# Under the hood: what happens when a reviewer fails

## whatItIs

A reviewer is another program or a model on the network, so it can fail. Then the round goes on with the others and says who failed and why.

![round] A round in the log. One reviewer ran out of time, and one is not signed in.

## why

Silence is not approval. A round with two answers of four must not look like four approvals. If nobody answers at all, the round is marked `not_reviewed`. The work may go on, but everybody can see that nobody checked it. A feature review first tries one more round.

## setup

Nothing to set up. Two places hold limits that matter here: **Reviews › Limits**, and the card of each model in **Models**.

## usage

Open a round in **Show review rounds**. Each reviewer has one line with its state. Your AI gets the same reasons.

- **timeout**: it was not done in time. Raise the time in **Reviews › Limits** or on the card, or lower the effort of the model. Look at the round limit too: it can end a reviewer earlier.
- **rate limited**: the vendor refused. After too many requests in a short time, coai tries again up to four times, with longer and longer pauses. If the quota is used up, it does not try again.
- **exit** with a number: the program ended with an error. The reason follows.
- **not started**: the program is missing, coai refused to start it, or the round ended before its turn. The reason follows.
- **unparseable**: it answered, but not in the form that coai needs. If there was time left, coai has already asked once more for the right form.
- **cancelled**: the round was stopped before it was done. If the limit of the round did that, raise **Round limit, minutes** or set it to 0.

**If the vendor says when its quota comes back**, the card of the model shows "quota out — resets in …" until that time, or until the model answers again.

For well-known errors coai says what to do, for example to sign in, to install the program again, or to update it.

## whatCanGoWrong

**The reason says that the CLI is not signed in.** Press `▶` on the card of the model and sign in. Windows and WSL each need their own sign-in.

**The reason says that the CLI is not on the `PATH`.** Press `⤓` on the card to install it, or write its path under **Connection**.

**The reason says that the CLI does not know an option.** It is too old. Press `⟳` on the card.

**A reviewer is "unparseable" again and again.** Its answer is usually kept in the folder `unparseable` of the coai data folder, and the reason names the file. Often a stronger model or a smaller change helps.

**The reason says that no local engine can be reached.** Start the engine, for example Ollama. The article about a model on your own machine says what to do in WSL.

**The same model fails in every round.** Press **✓ Check** on its card: it asks the model one real question, which is paid. If you do not need the model, switch it off, so that no round waits for it.
