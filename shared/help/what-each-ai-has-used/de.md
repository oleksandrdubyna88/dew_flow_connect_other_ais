<!-- en: 1a3d24129e49 -->
<!-- words: Kosten, Geld, Token, Preis, Ausgaben, Abo, Tarif, Verbrauch, Nutzung, Dollar, Budget, Zeit, was hat es gekostet, usage, cost -->
# What each AI has used: was jede KI verbraucht hat

## whatItIs

Dieser Tab des Protokolls zeigt, wie viele Token, wie viel Geld und wie viel Zeit Ihre Modelle verbraucht haben. Er zählt Prüfungen, Beratungen, Fragen und Chats.

## why

Jede Prüfung kostet etwas. Hier sehen Sie, welches Modell teuer ist, welches oft ausfällt und ob ein zweiter Prüfer seinen Preis wert ist.

## setup

Sie müssen nichts einstellen. Die Token zählt coai automatisch. Für die Kosten benutzt coai die öffentliche Preisliste jedes Modells.

Sie können eigene Zahlen eingeben:

- **Den Preis eines Modells.** Öffnen Sie **Settings** (die Einstellungen), dann **Models** (Modelle), und öffnen Sie auf der Karte des Modells **Price** (Preis). Für die Schätzungen dieser Karte gilt dann Ihr Preis statt des öffentlichen.
- **Den Preis eines Abos auf einem Team-Server.** Öffnen Sie **Settings**, **Setup**, **Team servers**, und suchen Sie **Subscription prices** (Abopreise). Tragen Sie ein, was das Abo im Monat kostet, und klicken Sie auf **Save price** (Preis speichern). Benutzt wird das nur im Tab **Team server** des Protokolls, um zu zeigen, welchen Anteil des Abos eine Runde verbraucht. `0` entfernt den Preis.

## usage

Öffnen Sie **Show review rounds** (Prüfrunden anzeigen), und klicken Sie auf den Tab **What each AI has used**.

![usage] Die Karten von zwei Prüfern und einem Chat-Modell, für eine Woche

- **Today** (heute) beginnt um Mitternacht. **Week** (Woche), **Month** (Monat) und **Year** (Jahr) sind die letzten 7, 30 und 365 Tage.
- **Reviewers** (Prüfer) hat eine Karte für jede Anbieterzeile aus **Models**, zum Beispiel codex: gelesene und geschriebene Token, Geld, Läufe, fehlgeschlagene Läufe und Zeit. Beratungen und Fragen sind mit dabei.
- **Chat** hat eine Karte für jedes Modell, mit dem Sie gesprochen haben. Sie zeigt keine Zeit, und für sie gilt immer der öffentliche Preis.
- Die letzte Zeile zählt beides zusammen.

So lesen Sie die Beträge:

- `$2.79` sind Kosten, die das Programm des Modells gemeldet hat.
- `~$7.14` ist eine Schätzung nach einer Preisliste.
- `$2.79 + ~$7.14` ist beides: ein gemeldeter Teil und ein geschätzter Teil.
- `≥` bedeutet: mindestens so viel. Bei einem Teil der Läufe ist der Preis oder die Zahl der Token nicht bekannt.
- Ein Strich bedeutet, dass sich keine Kosten ausrechnen ließen.

Mit einem Abo bezahlen Sie diese Beträge nicht. Die Beträge zeigen, was dieselbe Arbeit nach Preisliste kostet.

Über den Karten steht der Block **Rounds** (Runden). Er zeigt für jeden Anbieter und darunter für jedes Modell, an wie vielen Runden es in den letzten **5 h**, **24 h** und **7 d** (5 Stunden, 24 Stunden, 7 Tage) teilgenommen hat. Token, Geld und die Kosten einer Runde gelten für die letzten 7 Tage. Die Knöpfe für den Zeitraum ändern diesen Block nicht.

![rounds] Der Block Rounds mit den Modellen unter ihrem Anbieter. Scrollen Sie darin nach rechts, um die Token und das Geld zu sehen

Um eine Karte aus der Übersicht zu nehmen, klicken Sie auf ihr ✕. Die Aufzeichnungen bleiben auf dem Datenträger. Die Karte kommt zurück, wenn derselbe Anbieter wieder läuft. Der Block **Rounds** ändert sich dadurch nicht.

## whatCanGoWrong

- **Eine Karte zeigt einen Strich statt eines Betrags.** Keine öffentliche Liste kennt den Preis, oder die Läufe endeten, ohne dass die Token gezählt wurden. Im ersten Fall tragen Sie den Preis unter **Models** auf der Karte des Modells ein.
- **Claude zeigt eine Summe ohne `~`, Codex nicht.** Claude meldet, was ein Lauf gekostet hat. Codex meldet nur Token, darum ist der Betrag dort eine Schätzung.
- **Die Schätzung ist höher als Ihre Rechnung.** Sie haben ein Abo oder einen günstigeren Vertrag. Bezahlen Sie nach Token, tragen Sie Ihren eigenen Preis ein.
- **„count unavailable“ (Zahl nicht verfügbar) im Block Rounds.** Der installierte Server ist zu alt, oder die Datenbank hat nicht geantwortet. Aktualisieren Sie coai-mcp unter **Settings**, **Setup**, **MCP server**.
- **Die Zahlen des Teams fehlen.** In diesem Tab geht es um Sie. Was das ganze Team verbraucht hat, steht im Tab **Team server** des Protokolls, und den sieht nur, wer den Server verwaltet.
