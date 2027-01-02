<!-- en: b0259d14c5e1 -->
<!-- words: Protokoll, Verlauf, Runden, Prüfrunden, Filter, Suche, Export, csv, Gespräche, Beratungen, Fragen, übersehen, blinde Flecken, Team-Server, Administrator, Datenbank, letzte Runden, Statistik, manuelle Tests, show review rounds, log -->
# Das Protokoll: Show review rounds

## whatItIs

Show review rounds (Prüfrunden anzeigen) ist die Seite mit allem, was andere Modelle für Sie getan haben: Prüfungen, Chats, Rat, Antworten und Kosten. Auch was gerade läuft, steht dort.

Sie hat sieben Tabs. Wer einen Team-Server verwaltet, sieht einen mehr.

## why

Eine Prüfung dauert Minuten, und Ihre KI sagt Ihnen nur das Ergebnis. Im Protokoll sehen Sie, wer die Arbeit geprüft hat, was gefunden wurde, was Ihre KI angenommen hat und was es gekostet hat.

## setup

Einzurichten ist nichts. Um das Protokoll zu öffnen, klicken Sie oben in der ConnectOtherAIs-Seitenleiste auf den Knopf mit der Liste. Sie können auch in der Befehlspalette **ConnectOtherAIs: Show review rounds** ausführen.

## usage

**Rounds** (Runden) zeigt für jede Prüfung eine Zeile. Der Tab öffnet sich mit den Prüfungen von heute.

![rounds] Der Tab Rounds nach einem Klick auf All dates. Die neueste Prüfung läuft noch. Rechts gibt es weitere Spalten

- **All dates** (alle Tage) zeigt auch die älteren. Bei **From** (von) und **To** (bis) geben Sie einen Tag und eine Uhrzeit ein.
- Suchen Sie, oder wählen Sie ein Repository, einen Branch, eine Stufe, einen Status, ein Urteil oder einen Anbieter. **Clear** (leeren) hebt diese Auswahl wieder auf.
- Scrollen Sie in der Tabelle nach rechts, um die Zeit, die Token, die Kosten und die Prüfer zu sehen.
- Klicken Sie auf den Namen einer Spalte, um zu sortieren. Klicken Sie auf eine Zeile, um ihre Prüfer zu sehen und was sie gefunden haben.
- **took** unter einem Befund bedeutet, dass Ihre KI ihn angenommen hat. **declined** bedeutet, dass er abgelehnt wurde; der Grund steht daneben. **open** bedeutet, dass noch niemand ihn beantwortet hat.
- **Status** sagt, was aus einer Prüfung geworden ist. Zum Beispiel bedeutet `1 ✓ 1 ✗`, dass ein Befund angenommen und einer abgelehnt wurde. **awaiting decisions** (wartet auf Entscheidungen) bedeutet, dass Ihre KI die Befunde noch nicht beantwortet hat.
- **Took** (Dauer) ist die Zeit, die die Prüfer gebraucht haben. Sind die Befunde beantwortet, steht dort eine zweite Zeit: wie lange das gedauert hat.
- **Cost** (Kosten) steht für Eingabe, Ausgabe und beides zusammen. `~` ist eine Schätzung nach einer Preisliste, und `+` bedeutet, dass es mehr ist, weil ein Preis nicht bekannt ist.

![opened] Eine geöffnete Prüfung: zwei Prüfer, ein Befund angenommen und einer abgelehnt

**Conversations** (Gespräche) zeigt Ihre Chats mit anderen Modellen, eine Zeile für jede Frage mit ihrer Antwort.

**Consultations** (Beratungen) zeigt jeden Fall, in dem Ihre KI ein anderes Modell um Rat gefragt hat, weil sie nicht weiterkam oder weil ein Schritt ihrer Arbeit es verlangt. Eine Tabelle zeigt für jede Arbeit, welcher Schritt seinen Rat schon hat und wo niemand geantwortet hat. Die Liste darunter zeigt, wer wen gefragt hat, das Problem, den Rat und die Kosten. Mit **record…** (eintragen) halten Sie fest, wie es ausging, falls Ihre KI das nicht getan hat. Jedes Wort der Tabelle erklärt der Artikel über cons.

**Questions** (Fragen) zeigt die Fragen Ihrer KI, die zuerst anderen Modellen gestellt wurden, und was danach geschah. Klicken Sie in einer Zeile auf die Zahl der Modelle, um jede Antwort zu sehen.

**Gates** zeigt die Zeichnungen der Design- und Architektur-Gates, bei denen eine Wahl getroffen wurde: welche Variante, wann und von wem. Dort stehen auch die manuellen Tests, die Sie beantwortet haben, eine Zeile für jede Arbeit. Klicken Sie auf den Titel einer Zeile, um mehr zu sehen.

**What each AI has used** (was jede KI verbraucht hat) zeigt Token, Geld und Zeit. Dazu gibt es einen eigenen Artikel.

**What it keeps missing** (was sie immer wieder übersieht) zählt die Befunde, die Ihre KI angenommen hat, nach Art, nach Rolle und nach Anbieter. Ein Anbieter ist eine Zeile Ihrer Modelle, zum Beispiel codex. Ein angenommener Befund ist etwas, das Ihre KI selbst nicht gesehen hat. Darunter stehen die Befunde, die abgelehnt und dann wieder gemeldet wurden. Nutzen Sie das, um die Anweisungen Ihres Projekts zu verbessern.

![missing] What it keeps missing, gezählt über einen Monat

**Conversations**, **Consultations**, **What each AI has used** und **What it keeps missing** haben Knöpfe für den Zeitraum, von **Today** (heute) bis **Year** (Jahr). Alle vier öffnen sich mit dem heutigen Tag.

**Um Runden zu exportieren,** klicken Sie am Ende einer Zeile auf **Export**. Für mehrere Zeilen setzen Sie dort Häkchen und klicken auf **Export selected…** (ausgewählte exportieren). Das Kästchen im Kopf der Tabelle setzt das Häkchen bei jeder Zeile, die zu den Filtern passt. Häkchen bleiben, wenn Sie einen Filter ändern. **Clear selection** (Auswahl aufheben) entfernt sie. Sie bekommen eine CSV-Datei mit einer Zeile für jeden Befund, für ein Programm wie Excel.

**Die Datenbanken.** In **Rounds**, **Consultations**, **Questions** und **What it keeps missing** gibt es eine Karte für jede Datenbank mit Runden: dieses Fenster, die andere Umgebung dieses PCs (Windows oder WSL) und die Server, die in Ihren Terminals offen sind. Klicken Sie auf eine Karte, um ihre Runden zu sehen. Ein Server wird nur gefragt, wenn Sie auf seine Karte klicken. Ändern lässt sich nur die Datenbank dieses Fensters. Die anderen tragen den Vermerk **read only** (nur lesen).

![databases] Drei Datenbanken. Gezeigt wird die mit dem Häkchen

**Team server** ist für alle, die einen Team-Server verwalten. Der Tab zeigt, wer im Team wie viel verbraucht hat: eine Karte für jede Person, eine Karte für jeden Anbieter, die Prüfungen, wie viel von einem Abo aufgebraucht ist, und die Läufe der letzten 30 Tage. Wählen Sie **Today**, **Week** (Woche), **Month** (Monat) oder **Year**, suchen Sie nach einer Person, und klicken Sie auf **Refresh** (aktualisieren), um die Zahlen neu zu holen. Andere sehen diesen Tab nicht.

![team] Der obere Teil des Tabs Team server, wie man ihn sieht, wenn man den Server verwaltet

## whatCanGoWrong

- **Die Tabelle ist leer.** Sie öffnet sich mit dem heutigen Tag. Klicken Sie auf **All dates**.
- **Ihre KI sagt, dass sie prüfen lässt, aber hier läuft keine Runde.** Vielleicht schreibt sie in eine andere Datenbank. Sehen Sie sich die Karten über der Tabelle an, und klicken Sie auf die andere.
- **„Claude Code does not use this folder.“ (Claude Code benutzt diesen Ordner nicht)** Dieses Fenster liest einen alten Ordner. Klicken Sie auf **Where the data is…** (wo die Daten sind) und dann in der Tabelle, die sich öffnet, auf **Use one folder…** (einen gemeinsamen Ordner benutzen).
- **Bei einer Runde steht interrupted (unterbrochen).** Der Server wurde beendet, während die Runde lief. Bitten Sie Ihre KI, die Prüfung noch einmal zu starten.
- **Bei einer Runde steht „skipped — did not block“ (übersprungen, hat nichts aufgehalten).** Es lief keine Prüfung, und die Arbeit ging weiter. Öffnen Sie die Zeile, um den Grund zu lesen.
- **Eine Karte lässt sich nicht anklicken.** Die andere Umgebung läuft nicht, ihr Server ist zu alt, oder dieses Fenster kann sie nicht erreichen. Die Karte sagt, was davon zutrifft, und ihr Tooltip sagt, was zu tun ist.
- **Der Export hat nichts geschrieben.** Keiner der Befunde ließ sich lesen. Die Meldung nennt die Runden. Öffnen Sie eine davon, und versuchen Sie es noch einmal. Klappt es nur bei einigen Runden nicht, wird die Datei geschrieben, und bei ihnen steht `failed` (fehlgeschlagen).
