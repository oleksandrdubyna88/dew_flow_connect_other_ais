<!-- en: cdfc8cde47ee -->
<!-- words: Schlüssel, API-Schlüssel, API-Key, Geheimnis, Token, Passwort, Tresor, Passwortspeicher, creds, CredsForDevs, Eintrag, deepseek, openrouter, xai, grok, qwen, Endpunkt, Schlüssel wechseln, nicht verfügbar, vendor keys, key -->
# Schlüssel der Anbieter: für Modelle ohne eigene Anmeldung

## whatItIs

Manche Modelle erreicht man nur mit einem API-Schlüssel. coai liest diese Schlüssel aus einem einzigen Eintrag in CredsForDevs, dem Passwortspeicher für Entwickler. Die Schlüssel selbst stehen nie in Ihren Einstellungen.

**Setup › Vendor keys** (Schlüssel der Anbieter) in den Settings zeigt, welche Ihrer Modelle einen Schlüssel brauchen. Dort stehen auch die CLIs, also die Terminalprogramme, die Ihre Modelle benutzen.

![keys] Ein Modell braucht einen Schlüssel. Die anderen melden sich mit ihrer eigenen CLI an.

## why

Die meisten Modelle brauchen keinen Schlüssel: Codex, Claude Code, Antigravity, Mistral Vibe und Kimi Code melden sich selbst an, und bei einem lokalen Modell gibt es nichts anzumelden. Einen Schlüssel brauchen DeepSeek, OpenRouter, xAI, Alibaba Model Studio und jeder andere Dienst, den Sie mit einer Adresse hinzufügen. Lokale Modelle und Team-Server brauchen keinen.

Einstellungen werden von Rechner zu Rechner kopiert und auf Bildschirmen gezeigt. Ein Schlüssel darin wäre bald auch für andere zu sehen.

## setup

- Legen Sie in CredsForDevs einen Eintrag der Art `config` an. Sein Text ist ein JSON-Objekt mit einer Zeile für jeden Schlüssel, zum Beispiel `{"deepseek": "…", "grok": "…"}`.
- Der Name eines Schlüssels ist die ID des Modells. Sie steht auf der Karte des Modells unter dem Namen. Die Kopie einer Karte benutzt weiter den Schlüssel der ursprünglichen Karte.
- Schalten Sie für den Eintrag **Enable Code Access…** (Zugriff für Programme erlauben) ein. CredsForDevs gibt Ihnen einen Schlüssel für diesen Eintrag.
- Fügen Sie ihn unter **Setup › Vendor keys** in **CredsForDevs config key** (Schlüssel für diesen Eintrag) ein.
- Starten Sie Ihren KI-Client neu, damit `coai-mcp` neu startet und den Eintrag liest.

Der CredsForDevs config key öffnet nur diesen einen Eintrag, und nur solange der Speicher in einem VS-Code-Fenster geöffnet ist. Sie können ihn in CredsForDevs jederzeit widerrufen.

Um den Eintrag zu lesen, benutzt coai das Programm `creds`. Zum Installieren führen Sie den Befehl **CredsForDevs: Install `creds` (terminal CLI)…** aus. Läuft Ihr KI-Client in WSL oder auf einem anderen Host, muss `creds` dort im `PATH` sein.

## usage

Danach ist nichts mehr zu tun. `coai-mcp` liest den Eintrag einmal beim Start und gibt jedem Anbieter nur seinen eigenen Schlüssel. Die Schlüssel stehen nie in einer Befehlszeile.

**Ein Modell über einen Schlüssel hinzufügen.** **＋ Add a model** (Modell hinzufügen) unter **Models** zeigt jeden Schlüssel des Eintrags mit `!` vor dem Namen, zum Beispiel `!grok`. Wählen Sie ihn aus. Für `grok` und `qwen` kennt coai die Adresse; bei jedem anderen Namen fragt es Sie danach. Dann holt es die Liste der Modelle, die der Schlüssel benutzen darf. Klappt das nicht, geben Sie den Namen des Modells ein.

**Einen Schlüssel ändern.** Ändern Sie ihn im Eintrag, und starten Sie dann Ihren KI-Client neu.

**CLIs your models run on** (CLIs Ihrer Modelle) zeigt jede CLI mit ihrer Version. `▶` öffnet sie, `⤓` installiert sie, `⟳` aktualisiert sie.

## whatCanGoWrong

**Ein Modell fehlt in den Runden.** Zeigen Sie mit der Maus auf das Schild **cannot review** (kann nicht prüfen) auf seiner Karte, um den Grund zu lesen. Fehlt der Schlüssel, sehen Sie sich seinen Namen an: Er muss genau der ID des Modells entsprechen.

**Der Tresor konnte nicht gelesen werden.** Öffnen Sie das VS-Code-Fenster mit CredsForDevs, und entsperren Sie den Speicher. Starten Sie dann den KI-Client neu. Haben Sie den Schlüssel widerrufen, erstellen Sie einen neuen und fügen Sie ihn ein.

**Als Grund steht da, dass die creds-CLI nicht installiert oder zu alt ist.** Installieren Sie sie mit dem Befehl oben noch einmal, und starten Sie den KI-Client neu.

**Als Grund steht da, dass der Eintrag kein gültiges JSON ist.** Dann wird keiner seiner Schlüssel benutzt. Suchen Sie nach einem fehlenden Anführungszeichen oder Komma.

**Auf einem anderen PC fehlt der Schlüssel.** Wenn Sie Ihre Einstellungen exportieren, ist der CredsForDevs config key nicht dabei. Fügen Sie ihn dort noch einmal ein.
