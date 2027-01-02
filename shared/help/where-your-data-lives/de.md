<!-- en: 642461cdc163 -->
<!-- words: Daten, Ordner, Datenordner, Speicherort, Datenbank, Verlauf, Laufwerk, NAS, Netzlaufwerk, neu installieren, umziehen, verschieben, löschen, ein Ordner, zwei Ordner, leere Liste, COAI_DATA_DIR, Name der Umgebung, data folder, side name -->
# Wo Ihre Daten liegen und wie Sie sie verschieben

## whatItIs

Alles, was coai sich merkt, liegt in einem Ordner, dem Datenordner: die Datenbank der Prüfrunden, die Sitzungen, Ihre Chats mit ihren Bildern, Ihre eigenen Prompt-Texte, die Kosten und die Protokolle.

![places] Setup, MCP server: der Ordner dieses Fensters und wer in welchen Ordner schreibt. Hier benutzt Claude Code einen anderen Ordner als das Fenster.

Wenn Sie nichts wählen, ist es unter Windows der Ordner `%LOCALAPPDATA%\coai-mcp` und sonst `~/.local/share/coai-mcp`.

## why

Der Standardordner liegt auf dem Systemlaufwerk. Wenn Sie das System neu installieren, ist Ihr Verlauf weg. Auf einem zweiten Laufwerk oder einem Netzlaufwerk bleibt er erhalten. Nach einer Neuinstallation wählen Sie denselben Ordner, und jede Runde ist wieder da.

## setup

Wenn Sie den MCP-Server zum ersten Mal installieren, fragt coai, wo es die Daten ablegen soll. Ändern können Sie das später. Öffnen Sie auf der Settings-Seite (Einstellungen) **Setup**, dann **MCP server**. Dieselben Aktionen gibt es in der Befehlspalette.

- **Change where your data lives…** (anderen Datenordner wählen) lässt dieses Fenster einen anderen Ordner benutzen. Kopiert wird dabei nichts. Nehmen Sie das, wenn in dem anderen Ordner schon Ihr Verlauf liegt oder wenn Sie zum Standardordner zurück möchten.
- **Move what is here to another folder…** (alles von hier in einen anderen Ordner verschieben) kopiert Ihren Verlauf in einen leeren Ordner, prüft die Kopie und benutzt dann den neuen Ordner. In der Palette heißt es **Move your data to another folder**.
- **Use one folder…** (einen gemeinsamen Ordner benutzen) ist für den Fall im Bild: Dieses Fenster und Claude Code benutzen zwei Ordner. In der Palette heißt es **Use one data folder with Claude Code**.

Der Ordner wird für jede Umgebung Ihres PCs (Windows, WSL) einzeln in `coai.dataDirectory` gespeichert, weil Windows und WSL für denselben Ordner verschiedene Pfade benutzen. Benutzen zwei Umgebungen denselben Ordner, geben Sie jeder in `coai.dataSide` einen Namen. Jede hat dann in diesem Ordner ihren eigenen Teil. Sonst lassen Sie den Namen leer. Hat jemand auf diesem PC `COAI_DATA_DIR` gesetzt, hat das Vorrang vor der Einstellung.

**Sagen Sie es nach einer Änderung Ihrem KI-Client.** Der MCP-Server nimmt den Ordner aus dem Eintrag `coai` Ihres Clients. coai legt den richtigen Eintrag in die Zwischenablage. Fügen Sie ihn in den Client ein, starten Sie den Client neu, und laden Sie Ihre VS-Code-Fenster neu.

## usage

**Ihre Daten verschieben.**

- Lassen Sie laufende Prüfungen fertig werden, und schließen Sie Ihren KI-Client.
- Klicken Sie auf **Move what is here to another folder…**, und wählen Sie einen leeren Ordner.
- coai zeigt, wie viele Runden und Sitzungen es kopieren wird. Klicken Sie auf **Copy it** (kopieren).
- Es vergleicht den neuen Ordner mit dem alten. Erst wenn beide gleich sind, wechselt das Fenster zum neuen.
- Fügen Sie den neuen Eintrag in Ihren KI-Client ein, starten Sie ihn neu, und laden Sie Ihre VS-Code-Fenster neu.

Beim Umzug wird nichts gelöscht. Die Anmeldungen bei Team-Servern und die Claude-Schlüssel für Aufträge bleiben zurück: Beides gehört zu dem PC, auf dem es entstanden ist. Auch Aufträge, die nicht fertig sind, bleiben zurück.

**Den alten Ordner löschen.** Starten Sie zuerst jeden KI-Client neu, damit niemand mehr hineinschreibt. Sehen Sie nach, ob Ihr Verlauf im neuen Ordner ist. Klicken Sie dann auf derselben Seite auf **Delete the old folder…** (alten Ordner löschen), oder führen Sie **ConnectOtherAIs: Delete the old data folder** aus. coai fragt noch einmal. Es weigert sich, wenn die Kopie nicht geprüft wurde, wenn nach dem Kopieren etwas in den alten Ordner geschrieben wurde oder wenn Ihre Sicherung darin liegt. Es weigert sich auch, wenn dieses Fenster den Ordner noch benutzt oder er in den gespeicherten Einstellungen dieser Seite steht. Ihre anderen VS-Code-Fenster sieht es nicht; laden Sie deshalb zuerst alle neu. Benutzt WSL, ein SSH-Rechner oder ein anderer PC denselben Ordner, wählen Sie dort zuerst einen anderen. coai kennt nur Umzüge, die auf dieser Seite gemacht wurden, und keine, die mit Version 3.7.0 oder älter gemacht wurden. Den Ordner eines solchen Umzugs löschen Sie selbst.

**Einen Ordner gemeinsam mit Claude Code benutzen.** Schließen Sie die Chats von coai, und klicken Sie auf **Use one folder…**. coai kopiert die Chats dieses Fensters in den Ordner von Claude Code, prüft jede Datei und ändert dann die Einstellung. Es überschreibt nichts und löscht nichts. Laden Sie danach Ihre VS-Code-Fenster neu. Die Runden des alten Ordners werden nicht kopiert. Lesen können Sie sie weiterhin: Wählen Sie in **Show review rounds** (Prüfrunden anzeigen) über der Liste den alten Ordner.

## whatCanGoWrong

**Die Liste der Runden ist leer, aber Ihre KI sagt, dass sie prüfen lässt.** Das Fenster und der Server benutzen zwei Ordner. Sehen Sie auf der Seite **MCP server** unter **Where the data is** (wo die Daten sind) nach, und klicken Sie auf **Use one folder…**, wenn der Knopf da ist.

![missing] Ein gewählter Ordner, der nicht gefunden wurde, ist rot markiert, und die Zahl an den Tabs zählt ihn mit.

**Der Ordner ist rot.** Sie haben ihn gewählt, und er ist nicht da: Ein Laufwerk ist nicht angeschlossen, oder der Pfad ist falsch. coai legt ihn nicht an, und bis er wieder da ist, lehnt der Server jeden Aufruf seiner Werkzeuge ab. Schließen Sie das Laufwerk an, oder wählen Sie einen anderen Ordner. Starten Sie dann Ihren KI-Client neu.

**„… still running against this folder.“ (etwas arbeitet noch mit diesem Ordner)** coai verschiebt keinen Ordner, in den ein Prüfer gerade schreibt. Lassen Sie die Runde fertig werden, und beginnen Sie den Umzug noch einmal.

**Der neue Ordner wird abgelehnt.** Darin liegt schon ein Verlauf, oder er liegt im alten Ordner oder über ihm. Wählen Sie woanders einen leeren Ordner. Um mit einem Verlauf weiterzumachen, der dort schon liegt, nehmen Sie **Change where your data lives…**.

**Der Name der Umgebung wird abgelehnt.** Erlaubt sind lateinische Kleinbuchstaben ohne Umlaute, Ziffern, Punkt, Bindestrich und Unterstrich.
