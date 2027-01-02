<!-- en: dac23033c066 -->
<!-- words: Zahnrad, Seitenleiste, Panel, Menü, Tabs, Abschnitte, Schriftgröße, Zoom, größere Schrift, Kontrast, Helligkeit, Einstellungen, Einstellungsseite, Settings, sidebar, gear -->
# Die Seitenleiste und die Settings-Seite

## whatItIs

Die Seitenleiste zeigt, was Sie jeden Tag ansehen. Auf der Settings-Seite (den Einstellungen) steht alles, was Sie einmal einrichten.

![sidebar] Die Seitenleiste: sechs Abschnitte. Ein Klick auf eine Überschrift öffnet den Abschnitt.

Die Seitenleiste hat sechs Abschnitte: **Notifications** (Meldungen), **Design gates**, **Architecture gates**, **Manual tests** (manuelle Tests), **Phrases** (Textbausteine) und **Bugz**. Darunter steht eine zweite Ansicht, **Saved sessions** (gespeicherte Sitzungen).

Die Settings-Seite hat sieben Tabs:

- **Models**: jedes Modell, das coai benutzen darf, jedes auf einer eigenen Karte.
- **Reviews** (Prüfungen): das Gate, also die Prüfung durch andere Modelle, in vier Teilen: **Stages** (Stufen), **Roles & prompts** (Rollen und Prompts), **The gate** und **Limits**.
- **Cons & consask**: wer Rat gibt, in zwei Teilen: **Cons** und **Consask**.
- **Chat**: das Modell und die Prompts eines Chats.
- **Setup** (Einrichtung): **Vendor keys** (Schlüssel der Anbieter), **Team servers**, **MCP server**, **This side** (diese Umgebung, also Windows oder WSL) und **Role models** (Modelle für die Rollen).
- **Prompts & Commands** (Prompts und Befehle): die Texte, die coai an andere Modelle schickt, und die, die es Ihrer eigenen KI gibt.
- **Plans** (Pläne): die Arbeitspläne der geöffneten Ordner.

## why

Ein paar Dinge brauchen Sie ständig und den Rest fast nie. Darum bleibt die Seitenleiste kurz, und für alles, was Sie nur einmal wählen, gibt es eine Seite mit Platz für die Erklärung.

## setup

Nichts. Beides ist da, sobald die Erweiterung installiert ist.

## usage

**Die Settings-Seite öffnen.** Gehen Sie mit der Maus über die Seitenleiste, und klicken Sie in ihrer Titelleiste auf das Zahnrad. Oder führen Sie in der Befehlspalette **ConnectOtherAIs: Settings** aus. Es gibt eine Settings-Seite pro Fenster: Ein zweiter Klick zeigt dieselbe Seite wieder, an der Stelle, an der Sie sie verlassen haben. Das gilt auch, wenn Sie sie geschlossen hatten.

![settings-page] Die Settings-Seite bei Reviews, Limits. Oben die Tabs, darunter die Teile eines Tabs, neben dem Titel die Knöpfe für den Text.

**Etwas ändern.** Die meisten Einstellungen werden gespeichert, während Sie sie ändern. An zwei Stellen gibt es einen Knopf: **Save** (speichern) für einen Text unter **Prompts & Commands** und **Save price** (Preis speichern) für den Preis eines Abos. Seien Sie vorsichtig mit Knöpfen, die etwas entfernen: Nicht jeder fragt vorher.

**Herausfinden, was eine Einstellung tut.** Halten Sie die Maus über das kleine **?** daneben. Um auf der Seite, die Sie gerade sehen, ein Wort zu finden, drücken Sie `Ctrl+F` (Strg+F; auf dem Mac `Cmd+F`).

**Mit der Tastatur arbeiten.** In einer Reihe von Tabs gehen Sie mit den Pfeiltasten links und rechts zum nächsten Tab, mit Home (Pos1) und End (Ende) zum ersten und zum letzten.

**Den Text ändern.** Neben dem Titel stehen zwei Knopfpaare, **−** und **+**. Das Paar mit der Lupe ändert die Größe, das Paar mit der Sonne ändert, wie kräftig sich der Text abhebt. Jedes geht in beide Richtungen fünf Schritte weit. Beide wirken auf alle Seiten von coai zugleich, aber nicht auf die Seitenleiste. Die Werte stehen in den Einstellungen `coai.uiScale` und `coai.textTone`; null ist das normale Aussehen.

## whatCanGoWrong

**Das Zahnrad ist nicht da.** VS Code verbirgt die Knöpfe einer Ansicht, bis die Maus darüber ist. Der Befehl funktioniert immer.

**Ein Tab hat eine rote Markierung mit einer Zahl.** Ein Ordner oder ein Pfad darin wurde nicht gefunden. Öffnen Sie den Tab: Auch die Zeile mit dem Problem ist rot und sagt, was fehlt.

**Nach dem Neuladen des Fensters ist die Seite weg.** Klicken Sie noch einmal auf das Zahnrad. Die Seite öffnet sich bei **Models**, denn die letzte Stelle merkt sich coai nur, bis das Fenster geschlossen oder neu geladen wird.

**Eine Änderung bewirkt nichts.** Eine Runde, die schon läuft, behält den alten Wert; die nächste nimmt den neuen. Wirkt es dann immer noch nicht, sehen Sie sich in den Einstellungen Ihres KI-Clients den Eintrag `coai` an: Ein Wert, der dort steht, hat Vorrang vor der Seite.
