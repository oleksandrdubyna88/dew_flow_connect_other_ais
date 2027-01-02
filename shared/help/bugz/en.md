<!-- words: bugs, corpus, collect, send, pairs, before and after, ranking model, ingest server, contributor key, anonymised -->
# Bugz: collect the bugs that reviews found

## whatItIs

Bugz makes a collection of real bugs from your reviews. For each finding that your AI accepted it looks for the code before and after the repair, and keeps both as a pair.

You decide which pairs are good. Only then can you send them to a server that collects them for your team.

## why

A bug with its repair is a good example. You can learn from it, test a model with it or train one. Your reviews already found such bugs, so nobody has to write the examples by hand.

## setup

Collecting needs a model that runs on this PC. The findings name your real code, so they are not given to any other company.

- Open **Settings**, then **Models**, and tick **Bugz** on the card of a local model.
- Open the section **Bugz** in the sidebar and pick the model under **Ranking model**.

Sending is a second step, and you can leave it out. It needs the address of a server and a key:

- Press **Set the ingest server…** and enter the address. Later the button shows this address.
- Press **Set the contributor key…** and enter the key that the administrator of the server gave you. In the command palette it is **ConnectOtherAIs: Set the bugs contributor key**.

The key is kept in the secret storage of VS Code on this PC, not in the settings.

![section] The section Bugz after one run

## usage

- Press **Collect**. The line above the button shows how far it is. You can close the window; what is done is kept.
- Press **Review bugs**. Read the pairs, and keep or drop each one.
- Press **Send**. Only the pairs that you kept are sent.

In a pair that is sent, the code is anonymised: names are replaced. Your comment is not. It is sent as you typed it.

After new reviews press **Collect again**. It takes only what was not looked at before.

**Who holds a key** is for the administrator of the server. It has an article of its own.

## whatCanGoWrong

- **No model can be picked.** No model is ticked for **Bugz**, or the ticked one does not run on this PC. A model of another company is refused here.
- **Many findings are skipped.** This is normal. Only C#, TypeScript and JavaScript are read. Often the repair cannot be found, or the finding is not about one method.
- **The last run was interrupted.** The window was closed or the PC went to sleep. Press **Collect again**.
- **Send is grey.** No kept pair waits. Press **Review bugs** and keep some.
- **The send stopped without finishing.** Press **Send** again. Pairs that arrived are not stored twice.
- **The server does not take the key.** Each server has its own key. Ask its administrator for one and enter it again.
