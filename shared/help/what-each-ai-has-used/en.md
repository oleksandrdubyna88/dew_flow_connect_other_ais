<!-- words: cost, money, tokens, price, spending, subscription, plan, usage, dollars, budget, time -->
# What each AI has used

## whatItIs

This tab of the log shows how many tokens, how much money and how much time each model used. It counts reviews, consultations, questions and chats.

## why

Every review costs something. Here you see which model is expensive, which one fails often, and whether a second reviewer is worth its price.

## setup

You do not have to set anything. Tokens are counted by themselves. For money, coai uses the public price list of each model.

You can enter your own numbers:

- **The price of a model.** Open **Settings**, then **Models**, and open **Price** on the card of the model. Your price is used instead of the public one.
- **The price of a subscription on a Team server.** Open **Settings**, **Setup**, **Team servers**, and find **Subscription prices**. Enter what the plan costs in a month and press **Save price**. It is only used to show what share of the plan one round takes. `0` removes the price.

## usage

Open **Show review rounds** and press the tab **What each AI has used**.

![usage] The cards of two reviewers and one chat model, for one week

- **Today**, **Week**, **Month** and **Year** choose the time.
- **Reviewers** has a card for each model that reviewed for you: tokens in and out, money, runs, failed runs and time.
- **Chat** has a card for each model you talked to.
- The last line adds both together.

Read the money like this:

- `$0.42` is what the company charged.
- `~$0.42` is an estimate from the price list. With a subscription you do not pay this sum.
- `$0.18 + ~$0.31` is both: a part that was charged, and a part that is estimated.
- `≥` means at least this much. For a part of the runs no price is known.
- A dash means that nothing could be priced.

Above the cards there is the block **Rounds**. It shows for each model how many rounds it took part in during the last **5 h**, **24 h** and **7 d**, the tokens, the money and the cost of one round. Both sides of a PC, Windows and WSL, are counted together when both are known.

![rounds] The block Rounds, with one line for each model. Scroll it to the right for the money

To take a card out of the chart, press ✕ on it. The records stay on the disk. The card comes back when this model runs again.

## whatCanGoWrong

- **A model shows a dash instead of money.** No public list knows its price. Enter the price on its card on **Models**.
- **Claude shows a sum without `~`, and Codex does not.** Claude reports what a run cost. Other tools report only tokens, so their money is an estimate.
- **The estimate is higher than your bill.** You have a subscription, or a cheaper contract. Enter your own price.
- **“count unavailable” in the block Rounds.** The installed server is too old, or the database did not answer. Update coai-mcp in **Settings**, **Setup**.
- **The numbers of the team are missing.** This tab is about you. What the whole team used is on the tab **Team server** of the log, and only an administrator of the server sees it.
