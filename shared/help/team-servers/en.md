# Team servers: reviewers on the company's subscription

## whatItIs

**Setup › Team servers** in Settings lists the Team servers this machine knows about, one row each, and **＋ Add a Team server** adds another. A row is the server's name and address, the account you are signed in with — or *no account* — a sentence saying where things stand, how many accounts each of its vendors has free, a line naming the host every review sent there goes to, and two buttons: **Sign in** or **Sign out**, and **Remove**.

## why

A Team server runs the vendor CLIs on one machine, on one company subscription, so nobody needs a subscription of their own. Everything you need to know before trusting it with a review — who you are to it, whether it is up, whether it has an account free, and where your code goes — is a property of that server rather than of any one model, so it is said once, here, rather than repeated on every card on Models.

## setup

**＋ Add a Team server** asks two things: a short name, which is yours and only for display, and its address. Then press **Sign in** and sign in with your work account; while that runs the row says *Signing in…* and its buttons are disabled, so a slow sign-in cannot be mistaken for one that did nothing. Once you are in, the row asks the server what it offers, and its vendors appear in **＋ Add a model** on Models.

## usage

**The sentence under the account says where things stand.** *Not signed in.* is the plain case. *<account> is signed in on another side of this machine — press Sign in to use it here* means a Windows window and a WSL one, say, and this side has not signed itself in yet. *Signed in. Asking what it offers…* turns into *Signed in. Server <version>.* once it has answered. A problem is said in the server's own words, and where the row is showing an older answer it ends *— showing what it last said*.

**One line per vendor counts its accounts**: *codex: 2 of 3 ready, 1 cooling down*; *no accounts — ask the operator*; *all 3 signed out — the operator must sign them in*; *all 3 rate-limited, they come back by themselves*. That is the difference between a wait and a fault, before a round finds out for you.

**Sign out** ends your session on the server. **Remove** asks first: it signs you out, deletes the token from this machine and forgets the server, and when models on Models still run on it, it names them and offers **Remove it and N reviewers** or **Remove the server only** — their spending history is kept either way.

An administrator of the server sees one more line: which Team server release is published and whether this one runs it. There is no Update button and there cannot be one — a Team server is deployed on its own machine, not downloaded into this one. What a Team server has spent is in **What each AI has used**, in a block of its own — and, for an administrator of it, on the **Team server** tab of the same page, person by person.

**Subscription prices.** Under the servers, *Subscription prices* has a box per vendor of each server you are signed in to: what that account's plan costs you per month, in US dollars — typed once, because one subscription serves every model on it. **Save price** keeps it, and 0 removes it. Anything but a number of dollars, zero or more, is refused right under its box with the reason, what you typed stays in the box, and nothing is stored. The price is used in one place only: on the **Team server** tab, as *≈ $0.11 of your plan per round* beside that vendor's own gauge — a share of a flat plan, never a bill and never added to the ~$ estimate — and only while the rounds-per-1 % figure beside it is shown. The plan share appears only beside the WEEKLY rounds-per-1 % figure (the 7-day window), never beside the 5 h or 24 h figures, and it is hidden whenever the weekly figure is hidden.

## whatCanGoWrong

**Every review sent to a Team server leaves this machine**, and the row says so in a sentence naming the host — your plan, your diffs and the file contents around them. Being the company's own server makes that no less true.

**A warning that the server speaks an older version of the API** means this extension needs a newer Team server than the one answering. It is a warning rather than a refusal — reviews still go — but one half may read the other wrongly, and the cure is updating the Team server, which is its operator's job.

Removing a server does not remove the models that run on it unless you choose that; a model left pointing at a server that is gone can only fail. If signing out fails, you are told, and the removal carries on: a token file that survived a removal is a credential nobody is watching for.
