<!-- words: cost, money, tokens, price, spending, subscription, plan, usage, dollars, budget, time -->
# What each AI has used

## whatItIs

This tab of the log shows how many tokens, how much money and how much time your models used. It counts reviews, consultations, questions and chats.

## why

Every review costs something. Here you see which model is expensive, which one fails often, and whether a second reviewer is worth its price.

## setup

You do not have to set anything. coai counts tokens automatically. For money, coai uses the public price list of each model.

You can enter your own numbers:

- **The price of a model.** Open **Settings**, then **Models**, and open **Price** on the card of the model. Your price is used for the estimates of this card, instead of the public one.
- **The price of a subscription on a Team server.** Open **Settings**, **Setup**, **Team servers**, and find **Subscription prices**. Enter what the plan costs in a month and press **Save price**. It is used only on the tab **Team server** of the log, to show what share of the plan one round takes. `0` removes the price.

## usage

Open **Show review rounds** and press the tab **What each AI has used**.

![usage] The cards of two reviewers and one chat model, for one week

- **Today** begins at midnight. **Week**, **Month** and **Year** are the last 7, 30 and 365 days.
- **Reviewers** has a card for each vendor row of **Models**, such as codex: tokens in and out, money, runs, failed runs and time. Consultations and questions are in it too.
- **Chat** has a card for each model you talked to. It shows no time, and it always uses the public price.
- The last line adds both together.

Read the money like this:

- `$2.79` is the cost that the tool of the model reported.
- `~$7.14` is an estimate from a price list.
- `$2.79 + ~$7.14` is both: a reported part and an estimated part.
- `≥` means at least this much. For a part of the runs the price or the tokens are not known.
- A dash means that no cost could be worked out.

With a subscription you do not pay these sums. They show what the same work costs by price list.

Above the cards there is the block **Rounds**. It shows for each vendor, and under it for each model, how many rounds it took part in during the last **5 h**, **24 h** and **7 d**. Tokens, money and the cost of one round are for the last 7 days. The buttons for the time do not change this block.

![rounds] The block Rounds, with the models under their vendor. Scroll it to the right for the tokens and the money

To take a card out of the chart, press ✕ on it. The records stay on the disk. The card comes back when the same vendor runs again. The block **Rounds** does not change.

## whatCanGoWrong

- **A card shows a dash instead of money.** No public list knows the price, or the runs ended without a count of tokens. In the first case enter the price on the card of the model on **Models**.
- **Claude shows a sum without `~`, and Codex does not.** Claude reports what a run cost. Codex reports only tokens, so its money is an estimate.
- **The estimate is higher than your bill.** You have a subscription, or a cheaper contract. If you pay by token, enter your own price.
- **“count unavailable” in the block Rounds.** The installed server is too old, or the database did not answer. Update coai-mcp in **Settings**, **Setup**, **MCP server**.
- **The numbers of the team are missing.** This tab is about you. What the whole team used is on the tab **Team server** of the log, and only an administrator of the server sees it.
