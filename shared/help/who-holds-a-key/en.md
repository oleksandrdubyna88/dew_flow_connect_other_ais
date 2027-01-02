# Who holds a key: the contributor keys your ingest server issued

## whatItIs

**Who holds a key**, in the Bugz section of the sidebar, opens a page listing the contributor keys your ingest server has issued: each key's note, its id, when it was last used, how many pairs it has sent and how many are waiting, and **Revoke** on every key still alive. Above the list: **Issue a key**, **Refresh**, and **Back** and **Next** to page through them.

## why

A contributor key lets somebody send pairs to your corpus. A key nobody can account for is a door nobody is watching, so the page answers who holds one, what each has sent, and ends one in a press.

## setup

Run **Set the bugs admin key** first. It is kept in the editor's secret storage on this machine, never in settings, because settings sync and an admin credential that follows you to another machine is one nobody can account for. Without it the page says so and offers the same button.

## usage

**Issue a key** asks what the key is for — your record of why it exists, *the tuesday workshop*, never the holder's name or address — and then shows the key ONCE. **Copy the key** puts it on your clipboard. **Discard and revoke it** is for a key you will not hand out after all: it revokes it on the server, so no key is left alive that nobody holds.

**Revoke** asks first and names the key's note and the month it was last used, because the ids are hex and look alike.

## whatCanGoWrong

**A key issued and never copied stays on this page**, above the list, until you copy it or discard it — the server will not show it a second time. If a window closed between the server creating a key and this machine hearing it, the page says a key *may* have been issued: it cannot show it, it would be the newest row, and revoking that row is how you make sure nobody holds a key you do not. **I have checked the list** dismisses that notice.

A key that is not accepted is not diagnosed: the server answers a wrong key, a revoked key and a server with no administrators the same way, on purpose, so the page cannot tell you which — check the key held here, and the server's startup log. A server that could not be reached, and one that is limiting you, each say so and offer **Try again**; nothing is retried by itself. A request the server refused offers **Back to the newest**, which is where to start again if you were paging. An ingest server this page will not send an admin key to is refused before anything is sent, and the page says the key went nowhere — change the ingest server in the Bugz section and open the page again.
