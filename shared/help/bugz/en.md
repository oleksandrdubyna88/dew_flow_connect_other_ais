<!-- words: bugs, corpus, collect, send, pairs, before and after, ranking model, ingest server, contributor key, anonymised -->
# Bugz: collect the bugs that reviews found

## whatItIs

Bugz makes a collection of real bugs from your reviews. It takes the important findings of code reviews that your AI accepted. They must be about reliability, performance or security. For each one it looks for the code before and after the repair, and keeps both as a pair.

You decide which pairs are good. Only then can you send them to a server that collects them for your team.

## why

A bug with its repair is a good example. You can learn from it, test a model with it or train one. Your reviews already found such bugs, so nobody has to write the examples by hand.

## setup

Collecting does not start without a model that runs on this PC. Today its name is only noted with the run. The model does not read anything yet.

- Open **Settings**, then **Models**, and tick **Bugz ranking** on the card of a local model.
- Open the section **Bugz** in the sidebar. The model stands under **Ranking model**. If your local program has more than one model, you can pick another one.

Sending is a second step, and you can leave it out. It needs the address of a server and a key:

- Press **Set the ingest server…** and enter the address. Do this before the key. The address must begin with `https://`. Later the button shows it.
- Press **Set the contributor key…** and enter the key that the administrator of the server gave you. In the command palette it is **ConnectOtherAIs: Set the bugs contributor key**.

The key is kept in the secret storage of VS Code on this PC, not in the settings.

![section] The section Bugz after one run. Six pairs are kept and wait to be sent

## usage

- Press **Collect**. The button shows how far it is. One run takes up to 200 findings. Every pair is stored as soon as it is ready.
- Press **Review bugs**. Read the pairs, and keep or drop each one. The page has an article of its own.
- Press **Send**. The button says how many pairs wait. Only the pairs that you kept are sent, up to 200 at once.

In a pair that is sent, the code is anonymised: names, texts and numbers are replaced. On the page **Review bugs** you can write a comment on a pair. The comment is not anonymised. It is sent as you typed it, and others can read it.

After new reviews press **Collect again**. It takes only what was not looked at before.

**Who holds a key** is for the administrator of the server. It has an article of its own.

## whatCanGoWrong

- **No model can be picked.** No model is ticked for **Bugz ranking**. Only a model that runs on this PC can be ticked.
- **Many findings are skipped.** This is normal. Only C#, TypeScript and JavaScript are read. Often the repair cannot be found, or the finding is not about one method.
- **The last run was interrupted.** The window was closed or the PC went to sleep. Press **Collect again**.
- **Send is grey.** There is no kept pair that was not sent yet. Press **Review bugs** and keep some.
- **The send stopped without finishing.** Press **Send** again. Pairs that arrived are not stored twice.
- **The send says that the server answered 401.** The server does not take your key. Each server has its own key. Ask its administrator for one and enter it again.
- **Your key is gone after an update.** Older versions kept the key without its server. Run **ConnectOtherAIs: Settle old Bugz keys**.
