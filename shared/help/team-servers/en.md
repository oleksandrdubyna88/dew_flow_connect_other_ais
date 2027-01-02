<!-- words: team server, company, subscription, shared, sign in, sign out, account, microsoft, operator, admin, slots, rate limited, plan price, remote, cli version, update cli, newest version, go back, offered models, default model -->
# Team servers: reviewers on the company's subscription

## whatItIs

A Team server is a computer of your company that runs Codex, Claude Code and other tools on a company subscription. Your reviews go there, and nobody needs a subscription of their own.

**Setup › Team servers** in Settings lists the servers that you use.

![servers] One Team server with two vendors, and the prices of its subscriptions.

## why

One subscription serves the whole team. You sign in with your work account. No vendor tool has to be installed on your own machine.

## setup

- Ask your colleague who runs the server for its address.
- Press **＋ Add a Team server**. Give it a short name of your own, then the address. It begins with `https://`.
- Press **Sign in** and sign in with your work account from Microsoft. The first time, coai asks you to confirm the application that the server uses.
- Go to **Models** and press **＋ Add a model**. Choose the server under **A Team server**, then the vendor that you want.

If the server cannot be reached while you add it, coai tells you and offers **Add it anyway**.

## usage

Each server shows your account, the state of the server, and how many accounts of each vendor are free:

- "codex: 2 of 3 ready, 1 cooling down": reviews run now.
- "claude: all 2 rate-limited, they come back by themselves": wait. If the time is known, it is there too.
- "all 2 signed out — the operator must sign them in" or "no accounts — ask the operator": tell the colleague who runs the server.

**Sign out** ends your session and deletes the sign-in from this machine. **Remove** does the same and forgets the server. If some of your models run on it, coai asks whether to remove them too.

**If you are an administrator of the server**, a line says which version is published and whether yours is older. The Team server itself is updated on its own machine, not from here. **Show review rounds** then also has the tab **Team server**, with the use of each person.

**The CLIs of the server.** The card shows the version of each CLI that runs on the server. A yellow arrow names a newer version that its vendor has published.

An administrator sees them in a table, with **Update**. The server installs the new version beside the old one and tries it with one real review, which uses a little of the subscription. Meanwhile reviews go on with the old version. If something fails, the old version stays. **Go back to** returns to the version before. You may close the page: the update goes on, and its steps are there when you come back.

![clis] An update of codex on its way. Reviews go on with the old version.

**The models that the server offers.** An administrator can press a line under **Models that this server offers**, for example **codex (GPT): 2 offered**. Tick the models that the team may use. A name that is missing can be typed and added with **Add**. The **default** is the model that somebody gets who adds this server to their models, and the one that tries a new CLI. Nothing changes before you press **Save the codex list**. Then the new list holds for everybody who uses the server.

![models] The list of codex, with one name added and not saved yet.

**Subscription prices.** After you signed in, you may write here what a subscription of the server costs in a month, in US dollars. Press **Save price**. `0` removes it. The price is used only on the tab **Team server**, to show what part of the subscription one round takes. It appears there only if coai can count everyone who uses that account. It is never added to other costs.

## whatCanGoWrong

**Every review sent there leaves your machine.** It carries your plan, your changes and parts of your files. The page names the host for each server. Ask your company whether that is allowed for your project.

**The line says "Not signed in".** Press **Sign in**. If a reason follows, for example that the session has expired, sign in again. Use your work account: a private one is refused.

**The line says that you are signed in on another side of this machine.** You signed in from Windows, for example, and now use VS Code in WSL. Press **Sign in** in this window too.

**The page says that the server speaks an older version of the API.** Reviews still go out, but the answers may be read wrongly. The server must be updated by the person who runs it.

**There is no Update button, or the models cannot be ticked.** The card says why. Perhaps you are no administrator of the server, or the server is too old. Or the person who runs the server has not allowed changes from here: they are off until somebody sets `Coai__RemoteManagement=true` on its machine. The file `deploy/README.md` of coai describes that, and the setup that updates need. Until then an administrator can copy the command and run it on the server.

**The card says "Not updated".** The reason stands beside it, and the old version is still in use. Press **Try again**, or send the reason to the person who runs the server.

**The card says that the list was changed after you opened it.** Somebody else saved it in the meantime. The card names what came and what went, and your ticks are kept. Look at them once more, then save.

**A model of a removed server stays in Models.** You chose **Remove the server only**. This model can only fail now: remove its card, or add the server again.

**A model of the server does not do everything.** It can review plans, code and documents. You cannot tick **chat** on its card; it answers in a chat only if it was your chat model before Settings had the tab **Models**. It cannot review tests, a whole feature, or the variants of the design and architecture gates, and it cannot answer `cons` and `consask`. Keep one other model for those.
