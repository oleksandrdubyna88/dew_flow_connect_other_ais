<!-- en: 7e5a4c06602c -->
<!-- words: Bugz-Server, Admin-Schlüssel, Schlüssel zum Senden, widerrufen, sperren, ausstellen, neuer Schlüssel, Administrator, Verwaltung, alte Schlüssel, klären, Sammelserver, contributor key, admin key, revoke, issue -->
# Who holds a key: wer einen Schlüssel für den Bugz-Server hat

## whatItIs

Diese Seite ist für alle, die einen Bugz-Server verwalten. Sie zeigt die Schlüssel, mit denen Menschen Fehler an ihn schicken. Hier können Sie einen neuen Schlüssel ausstellen und einen alten widerrufen.

## why

Mit einem Schlüssel kann jemand Paare in Ihre Sammlung legen. Sie sollten wissen, welche Schlüssel es gibt und wofür jeder da ist, und einen Schlüssel widerrufen, den niemand mehr braucht.

## setup

Sie brauchen die Adresse des Servers und den Admin-Schlüssel:

- Öffnen Sie in der Seitenleiste den Abschnitt **Bugz**, und klicken Sie auf **Set the ingest server…** (Sammelserver festlegen).
- Führen Sie in der Befehlspalette **ConnectOtherAIs: Set the bugs admin key** (Admin-Schlüssel eingeben) aus, und geben Sie den Schlüssel ein. Wer den Server betreibt, legt dort seine Admin-Schlüssel fest und kann Ihnen einen geben.

Der Admin-Schlüssel bleibt im geschützten Speicher von VS Code auf diesem PC.

## usage

Klicken Sie im Abschnitt **Bugz** auf **Who holds a key** (wer einen Schlüssel hat).

![keys] Drei Schlüssel: zwei gültige und ein widerrufener

Jede Zeile zeigt, wofür der Schlüssel da ist, ob er gültig oder widerrufen ist, in welchem Monat er zuletzt benutzt wurde, wie viele Paare er geschickt hat und wie viele davon auf dem Server noch niemand geprüft hat (**Waiting**, wartend). Admin-Schlüssel stehen nicht in der Liste.

- **Um einen Schlüssel auszustellen,** klicken Sie auf **Issue a key** (Schlüssel ausstellen) und schreiben, wofür er ist, zum Beispiel „Workshop am Dienstag“. Die Notiz wird auf dem Server gespeichert, schreiben Sie also keinen Namen und keine Adresse einer Person hinein. Klicken Sie auf **Copy the key** (Schlüssel kopieren), und geben Sie ihn der Person auf einem sicheren Weg.
- **Um einen Schlüssel zu widerrufen,** klicken Sie in seiner Zeile auf **Revoke** (widerrufen). Sie werden noch einmal gefragt. Es wirkt sofort und lässt sich nicht rückgängig machen. Die Paare, die der Schlüssel geschickt hat, bleiben.
- **Refresh** (aktualisieren) liest die Liste neu und geht zu den neuesten Schlüsseln. Mit **Next** (weiter) und **Back** (zurück) blättern Sie.

Ein neuer Schlüssel bleibt auf der Seite, bis Sie ihn kopieren, auch wenn Sie VS Code schließen. Vorher können Sie keinen weiteren ausstellen. Haben Sie ihn kopiert, kann ihn niemand mehr sehen. Brauchen Sie ihn doch nicht, klicken Sie auf **Discard and revoke it** (verwerfen und widerrufen).

![new-key] Ein neuer Schlüssel, der noch nicht kopiert wurde

**Schlüssel aus einer älteren Version.** Jeder Schlüssel gehört zu einem Server. Ältere Versionen haben den Admin-Schlüssel und den Schlüssel zum Senden ohne die Adresse des Servers gespeichert. Solche Schlüssel werden nicht benutzt und nicht geschickt. Eine Meldung weist Sie darauf hin. Führen Sie **ConnectOtherAIs: Settle old Bugz keys** (alte Bugz-Schlüssel klären) aus, und wählen Sie:

- **Adopt them for** (übernehmen für) Ihren Server, wenn dieser Server sie ausgestellt hat und Sie nie einen anderen benutzt haben.
- **Discard them** (verwerfen), wenn Sie nicht sicher sind. Das löscht sie nur auf diesem PC. Auf dem Server gelten sie weiter, bis sie dort widerrufen werden. Bitten Sie die Person, die den Server betreibt, um einen neuen Admin-Schlüssel.

## whatCanGoWrong

- **„The server did not accept this key.“ (der Server hat diesen Schlüssel nicht angenommen)** Der Schlüssel ist falsch, er wurde widerrufen, oder auf dem Server ist kein Admin-Schlüssel festgelegt. Was davon zutrifft, sagt der Server nicht. Prüfen Sie den Schlüssel, und sehen Sie dann im Protokoll des Servers nach.
- **„The server could not be reached.“ (der Server war nicht erreichbar)** Prüfen Sie die Adresse und Ihr Netz, und klicken Sie auf **Try again** (noch einmal versuchen).
- **„The key was not sent anywhere.“ (der Schlüssel wurde nicht abgeschickt)** Die Adresse fehlt, oder sie ist nicht sicher. Sie muss mit `https://` beginnen, damit unterwegs niemand den Schlüssel lesen kann. Legen Sie im Abschnitt **Bugz** die richtige Adresse fest, und öffnen Sie die Seite noch einmal.
- **„A key may have been issued and never reached this machine.“ (vielleicht wurde ein Schlüssel ausgestellt, der hier nie ankam)** Die Verbindung brach ab, während der Schlüssel entstand. Sehen Sie sich die neueste Zeile an. Steht dort Ihre Notiz und hat niemand diesen Schlüssel, widerrufen Sie ihn. Klicken Sie auf **I have checked the list** (ich habe die Liste geprüft), und stellen Sie einen neuen Schlüssel aus.
- **„Too many requests.“ (zu viele Anfragen)** Der Server begrenzt, wie oft Sie fragen dürfen. Warten Sie so lange, wie die Seite sagt, und klicken Sie auf **Try again**.
- **Die alten Schlüssel lassen sich nicht übernehmen.** In diesem Fenster ist kein Server festgelegt. Legen Sie ihn zuerst fest, und führen Sie den Befehl noch einmal aus.
