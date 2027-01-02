<!-- en: b486a8584bc8 -->
<!-- words: Team-Server, Firma, Abo, gemeinsam, anmelden, abmelden, Konto, microsoft, Betreiber, Administrator, freie Plätze, Limit, Abopreis, entfernt, team server, sign in, rate limited, CLI-Version, CLI aktualisieren, neue Version, zurück zur alten Version, angebotene Modelle, Standardmodell, cli version, update cli, offered models -->
# Team-Server: Prüfer über das Abo der Firma

## whatItIs

Ein Team-Server ist ein Computer Ihrer Firma, auf dem Codex, Claude Code und andere Werkzeuge mit einem Firmenabo laufen. Ihre Prüfungen gehen dorthin, und niemand braucht ein eigenes Abo.

**Setup › Team servers** in den Settings (Einstellungen) zeigt die Server, die Sie benutzen.

![servers] Ein Team-Server mit zwei Anbietern und den Preisen seiner Abos.

## why

Ein Abo reicht für das ganze Team. Sie melden sich mit Ihrem Firmenkonto an. Auf Ihrem eigenen Rechner muss kein Werkzeug eines Anbieters installiert sein.

## setup

- Fragen Sie die Person, die den Server betreibt, nach seiner Adresse.
- Klicken Sie auf **＋ Add a Team server** (Team-Server hinzufügen). Geben Sie ihm einen kurzen eigenen Namen und dann die Adresse. Sie beginnt mit `https://`.
- Klicken Sie auf **Sign in** (anmelden), und melden Sie sich mit Ihrem Firmenkonto von Microsoft an. Beim ersten Mal bittet coai Sie, die Anwendung zu bestätigen, die der Server benutzt.
- Gehen Sie zu **Models**, und klicken Sie auf **＋ Add a model** (Modell hinzufügen). Wählen Sie unter **A Team server** den Server und dann den gewünschten Anbieter.

Ist der Server beim Hinzufügen nicht erreichbar, sagt coai das und bietet **Add it anyway** (trotzdem hinzufügen) an.

## usage

Bei jedem Server sehen Sie Ihr Konto, den Zustand des Servers und wie viele Konten jedes Anbieters frei sind:

- „codex: 2 of 3 ready, 1 cooling down“ (2 von 3 bereit, 1 macht Pause): Prüfungen laufen jetzt.
- „claude: all 2 rate-limited, they come back by themselves“ (beide am Limit, sie kommen von selbst zurück): Warten Sie. Ist die Zeit bekannt, steht sie auch da.
- „all 2 signed out — the operator must sign them in“ (beide abgemeldet) oder „no accounts — ask the operator“ (keine Konten): Sagen Sie der Person Bescheid, die den Server betreibt.

**Sign out** (abmelden) beendet Ihre Sitzung und löscht die Anmeldung von diesem Rechner. **Remove** (entfernen) tut dasselbe und vergisst den Server. Laufen einige Ihrer Modelle darauf, fragt coai, ob es sie auch entfernen soll.

**Wenn Sie den Server verwalten**, sagt eine Zeile, welche Version veröffentlicht ist und ob Ihre älter ist. Der Team-Server selbst wird auf seinem eigenen Rechner aktualisiert, nicht von hier aus. In **Show review rounds** (Prüfrunden anzeigen) gibt es dann auch den Tab **Team server** mit dem Verbrauch jeder Person.

**Die CLIs des Servers.** Die Karte zeigt die Version jeder CLI, die auf dem Server läuft. Ein gelber Pfeil nennt eine neuere Version, die der Anbieter veröffentlicht hat.

Wer den Server verwaltet, sieht sie in einer Tabelle mit dem Knopf **Update** (aktualisieren). Der Server installiert die neue Version neben der alten und probiert sie mit einer echten Prüfung aus; das verbraucht ein wenig vom Abo. Andere Prüfungen laufen so lange mit der alten Version weiter. Geht etwas schief, bleibt die alte. **Go back to** (zurück zu) holt die vorige Version zurück. Sie können die Seite schließen: Die Aktualisierung läuft weiter, und Sie sehen ihre Schritte, wenn Sie wiederkommen.

![clis] Codex wird gerade aktualisiert. Prüfungen laufen mit der alten Version weiter.

**Die Modelle, die der Server anbietet.** Wer den Server verwaltet, kann unter **Models that this server offers** (Modelle, die dieser Server anbietet) auf eine Zeile klicken, zum Beispiel **codex (GPT): 2 offered**. Setzen Sie Häkchen bei den Modellen, die das Team benutzen darf. Fehlt ein Name, geben Sie ihn ein, und klicken Sie auf **Add** (hinzufügen). Das Modell mit dem Vermerk **default** (Standard) bekommt, wer diesen Server zu seinen Modellen hinzufügt; mit ihm wird auch eine neue CLI ausprobiert. Erst wenn Sie auf **Save the codex list** (Liste von codex speichern) klicken, ändert sich etwas. Dann gilt die neue Liste für alle, die den Server benutzen.

![models] Die Liste von codex: Ein Name ist hinzugefügt, aber noch nicht gespeichert.

**Abopreise.** Nach der Anmeldung können Sie hier eintragen, was ein Abo des Servers im Monat kostet, in US-Dollar. Klicken Sie auf **Save price** (Preis speichern). `0` entfernt ihn. Der Preis wird nur im Tab **Team server** benutzt, um zu zeigen, welchen Teil des Abos eine Runde verbraucht. Dort erscheint er nur, wenn coai alle zählen kann, die dieses Konto benutzen. Zu anderen Kosten wird er nie addiert.

## whatCanGoWrong

**Jede Prüfung, die dorthin geht, verlässt Ihren Rechner.** Sie enthält Ihren Plan, Ihre Änderungen und Teile Ihrer Dateien. Die Seite nennt bei jedem Server den Host. Fragen Sie in Ihrer Firma, ob das für Ihr Projekt erlaubt ist.

**In der Zeile steht „Not signed in“ (nicht angemeldet).** Klicken Sie auf **Sign in**. Folgt ein Grund, zum Beispiel dass die Sitzung abgelaufen ist, melden Sie sich neu an. Nehmen Sie Ihr Firmenkonto: Ein privates wird abgelehnt.

**In der Zeile steht, dass Sie in einer anderen Umgebung dieses Rechners angemeldet sind.** Sie haben sich zum Beispiel unter Windows angemeldet und benutzen jetzt VS Code in WSL. Klicken Sie auch in diesem Fenster auf **Sign in**.

**Die Seite sagt, dass der Server eine ältere Version der API benutzt.** Prüfungen werden trotzdem dorthin geschickt, aber die Antworten werden vielleicht falsch gelesen. Wer den Server betreibt, muss ihn aktualisieren.

**Es gibt keinen Knopf Update, oder bei den Modellen lassen sich keine Häkchen setzen.** Der Grund steht auf der Karte. Vielleicht verwalten Sie den Server nicht, oder der Server ist zu alt. Oder wer ihn betreibt, hat Änderungen von hier aus nicht erlaubt: Sie sind ausgeschaltet, bis auf seinem Rechner `Coai__RemoteManagement=true` gesetzt ist. Die Datei `deploy/README.md` von coai beschreibt das und was für Aktualisierungen noch nötig ist. Bis dahin kann man als Verwalter den Befehl kopieren und auf dem Server ausführen.

**Auf der Karte steht „Not updated“ (nicht aktualisiert).** Der Grund steht daneben, und die alte Version ist weiter in Betrieb. Klicken Sie auf **Try again** (noch einmal versuchen), oder geben Sie den Grund an die Person weiter, die den Server betreibt.

**Auf der Karte steht, dass die Liste geändert wurde, nachdem Sie sie geöffnet haben.** Jemand anderes hat sie inzwischen gespeichert. Die Karte nennt, was dazugekommen und was weggefallen ist, und Ihre Häkchen bleiben erhalten. Sehen Sie sie noch einmal durch, und speichern Sie dann.

**Ein Modell eines entfernten Servers steht noch unter Models.** Sie haben **Remove the server only** (nur den Server entfernen) gewählt. Anfragen an dieses Modell schlagen jetzt immer fehl: Entfernen Sie seine Karte, oder fügen Sie den Server wieder hinzu.

**Ein Modell des Servers kann nicht alles.** Es kann Pläne, Code und Dokumente prüfen. Das Häkchen **chat** lässt sich auf seiner Karte nicht setzen; in einem Chat antwortet es nur, wenn es Ihr Chat-Modell war, bevor es in den Settings den Tab **Models** gab. Tests, ein ganzes Feature und die Varianten der Design- und Architektur-Gates kann es nicht prüfen, und bei `cons` und `consask` kann es nicht antworten. Behalten Sie dafür ein anderes Modell.
