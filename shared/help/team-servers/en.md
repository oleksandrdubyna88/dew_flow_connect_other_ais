<!-- words: team server, company, subscription, shared, sign in, sign out, account, microsoft, operator, admin, slots, rate limited, plan price, remote -->
# Team servers: reviewers on the company's subscription

## whatItIs

A Team server is a computer of your company that runs Codex, Claude Code and other tools on a company subscription. Your reviews go there, and nobody needs a subscription of their own.

**Setup › Team servers** in Settings lists the servers that you use.

![servers] One Team server with two vendors, and the prices of its subscriptions.

## why

One subscription serves the whole team. You sign in with your work account. No vendor tool has to be installed on your own machine.

## setup

- Ask your colleague who runs the server for its address.
- Press **＋ Add a Team server**. Give it a short name of your own, then the address.
- Press **Sign in** and sign in with your work account from Microsoft.
- Go to **Models** and press **＋ Add a model**. The vendors of the server now stand under **A Team server**. Add the ones that you want.

If the server cannot be reached while you add it, coai tells you and offers **Add it anyway**.

## usage

Each server shows your account, its state, and one line for each vendor. The line tells how many accounts are free:

- "codex: 2 of 3 ready, 1 cooling down": reviews run now.
- "claude: all 2 rate-limited, they come back by themselves": wait. If the time is known, it is there too.
- "all 2 signed out — the operator must sign them in" or "no accounts — ask the operator": tell the colleague who runs the server.

**Sign out** ends your session. **Remove** signs you out, deletes the sign-in from this machine and forgets the server. If some of your models run on it, coai asks whether to remove them too.

**If you are an administrator of the server**, a line says which version is published and whether yours is older. A Team server is updated on its own machine, not from here. The log also has the tab **Team server**, with the use of each person.

**Subscription prices.** Here you may write what a subscription of the server costs in a month, in US dollars. Press **Save price**. `0` removes it. The price is used only on the tab **Team server** of the log, to show what part of the subscription one round takes. It is never added to other costs.

## whatCanGoWrong

**Every review sent there leaves your machine.** It carries your plan, your changes and parts of your files. The page names the host for each server. Ask your company whether that is allowed for your project.

**The line says "Not signed in".** Press **Sign in**. If a reason stands after it, for example that the session has expired, sign in again. If another side of this PC is signed in, for example Windows and not WSL, sign in here too.

**The page says that the server speaks an older version of the API.** Reviews still go out, but the answers may be read wrongly. The server must be updated by the person who runs it.

**A model of a removed server stays in Models.** You chose **Remove the server only**. This model can only fail now: remove its card, or add the server again.

**A model of the server does not do everything.** It can review plans, code and documents. It cannot review a whole feature, answer `cons` and `consask`, or chat. **✓ Check** does not work for it.
