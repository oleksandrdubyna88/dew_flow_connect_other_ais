<!-- words: bugs admin key, contributor key, revoke, issue, administrator, old keys, settle, ingest server -->
# Who holds a key for the Bugz server

## whatItIs

This page is for the administrator of a Bugz server. It lists the keys that people use to send bugs to it. You can make a new key here and end an old one.

## why

With a key somebody can add pairs to your collection. You should know which keys exist and who got them, and stop a key that is not needed any more.

## setup

You need the address of the server and the admin key:

- Open the section **Bugz** in the sidebar and press **Set the ingest server…**.
- Run **ConnectOtherAIs: Set the bugs admin key** from the command palette and enter the key. The server takes its admin keys from its own settings, so whoever runs the server can give you one.

The admin key stays in the secret storage of VS Code on this PC.

## usage

Press **Who holds a key** in the section **Bugz**.

![keys] Three keys: two in force and one revoked

Each row shows the note of the key, the month of its last use, and how many pairs it sent.

- **To make a key,** press **Issue a key** and write what it is for, for example “workshop on Tuesday”. Do not write a name or an address of a person. Press **Copy the key** and give it to the person in a safe way.
- **To end a key,** press **Revoke** in its row. You are asked once more. The pairs it sent stay.
- **Refresh** reads the list again. **Next** and **Back** turn the page.

A new key is shown only once. If you do not need it after all, press **Discard and revoke it**.

![new-key] A new key that was not copied yet

**Keys from an older version.** Each key belongs to one server. Older versions kept keys without the address of their server. Such keys are not used and not sent. A message tells you about them. Run **ConnectOtherAIs: Settle old Bugz keys** and choose:

- **Adopt them for** your server, if this server issued them.
- **Discard them**, if you are not sure. This deletes them only on this PC. On the server they stay valid until they are revoked there.

## whatCanGoWrong

- **The server did not accept this key.** The key is wrong, it was revoked, or the server has no administrator. The server does not say which. Check the key, and then look into the log of the server.
- **The server could not be reached.** Check the address and your network, and press **Try again**.
- **The key was not sent anywhere.** The address is not safe for a key. Set the right address in the section **Bugz** and open the page again.
- **A key may have been issued and never reached this machine.** The connection broke while the key was made. Nobody can read this key any more. Revoke the newest row, and make a new key.
- **The old keys cannot be adopted.** No server is set in this window. Set it first, and run the command again.
