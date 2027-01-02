<!-- words: bugs admin key, contributor key, revoke, issue, administrator, old keys, settle, ingest server -->
# Who holds a key for the Bugz server

## whatItIs

This page is for the administrator of a Bugz server. It lists the keys that people use to send bugs to it. You can make a new key here and end an old one.

## why

With a key somebody can add pairs to your collection. You should know which keys exist and what each one is for, and stop a key that is not needed any more.

## setup

You need the address of the server and the admin key:

- Open the section **Bugz** in the sidebar and press **Set the ingest server…**.
- Run **ConnectOtherAIs: Set the bugs admin key** from the command palette and enter the key. Whoever runs the server sets its admin keys there and can give you one.

The admin key stays in the secret storage of VS Code on this PC.

## usage

Press **Who holds a key** in the section **Bugz**.

![keys] Three keys: two in force and one revoked

Each row shows what the key is for, if it is in force or revoked, the month of its last use, how many pairs it sent, and how many of them nobody has checked on the server yet (**Waiting**). Admin keys are not in the list.

- **To make a key,** press **Issue a key** and write what it is for, for example “workshop on Tuesday”. The note is stored on the server, so do not write a name or an address of a person. Press **Copy the key** and give it to the person in a safe way.
- **To end a key,** press **Revoke** in its row. You are asked once more. It works at once and cannot be undone. The pairs that the key sent stay.
- **Refresh** reads the list again and goes to the newest keys. **Next** and **Back** turn the page.

A new key stays on the page until you copy it, also when you close VS Code. You cannot make another key before that. After you copied it, nobody can see it again. If you do not need it after all, press **Discard and revoke it**.

![new-key] A new key that was not copied yet

**Keys from an older version.** Each key belongs to one server. Older versions kept keys without the address of their server, the admin key and the contributor key. Such keys are not used and not sent. A message tells you about them. Run **ConnectOtherAIs: Settle old Bugz keys** and choose:

- **Adopt them for** your server, if this server issued them and you never used another one.
- **Discard them**, if you are not sure. This deletes them only on this PC. On the server they stay valid until they are ended there. Ask whoever runs the server for a new admin key.

## whatCanGoWrong

- **The server did not accept this key.** The key is wrong, it was revoked, or no admin key is set on the server. The server does not say which. Check the key, and then look into the log of the server.
- **The server could not be reached.** Check the address and your network, and press **Try again**.
- **The key was not sent anywhere.** The address is missing, or it is not safe. It must begin with `https://`, so that nobody can read the key on the way. Set the right address in the section **Bugz** and open the page again.
- **A key may have been issued and never reached this machine.** The connection broke while the key was made. Look at the newest row. If it has your note and nobody holds this key, revoke it. Press **I have checked the list** and make a new key.
- **Too many requests.** The server limits how often you can ask. Wait as long as the page says and press **Try again**.
- **The old keys cannot be adopted.** No server is set in this window. Set it first, and run the command again.
