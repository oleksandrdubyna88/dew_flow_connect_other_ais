<!-- en: 679d6b2f70a0 -->
# Show review rounds: jede Runde und Beratung, laufend oder beendet

## whatItIs

**Show review rounds** — das Rounds-Protokoll — enthält jede Runde und jede Beratung, die laufenden und die beendeten. Eine laufende Runde ist eine Zeile wie jede andere, eine laufende Beratung ebenso. Die Seitenleiste listet sie nicht auf; das Band des Claude mod zeigt weiterhin die laufenden Beratungen.

## why

Ein Review dauert Minuten, und eine Beratung kann mehrere Züge brauchen. Ein Protokoll für Laufendes und Beendetes heißt: ein Ort zum Nachsehen, mit Tabelle, Filtern, Sortierung und Suche, für die in einer Seitenleiste kein Platz ist.

## setup

Nichts einzustellen. Der Server schreibt eine Runde beim Start auf die Platte und aktualisiert sie, während die Reviewer vorankommen — das Bild überlebt ein neu geladenes Fenster, einen Neustart der Erweiterung und einen abgeschossenen Server.

## usage

Geöffnet wird es über das Listensymbol in der Titelleiste der ConnectOtherAIs-Seitenleiste oder über die Befehlspalette. Eine laufende Runde ist eine Zeile unter **Rounds** — ein Klick zeigt ihre Reviewer —, und die Seite rückt von selbst vor, solange sie läuft. Jede Beratung, laufend oder beendet, ist eine Zeile unter **Consultations**. Eine, deren Prozess zwischen Fragen und Hören starb, liest sich *interrupted* — der Zug wurde nicht gezählt, und die KI nimmt sie mit ihrer Konsultationskennung wieder auf.

Dieses Protokoll enthält Ihre GESPRÄCHE ebenso wie Ihre Runden, jedes in einem eigenen Tab — **Rounds** und **Conversations** —, denn „was hat mich heute gekostet“ ist selten eine Frage nach nur einem davon. Ein Gespräch hat kein Repository, keinen Branch, keine Stufe und kein Urteil, also blendet sein Tab diese Spalten und ihre Filter aus, statt sie leer zu zeigen: ein Chat hängt an keinem Branch. *Das Protokoll: Show review rounds* geht die Seite Tab für Tab durch.

Die Spalte **Took** im Protokoll nennt zwei Zeitspannen, nicht eine: `2m 10s · 5m 0s` ist, wie lange die Reviewer liefen, und dann, wie lange das ENTSCHEIDEN dauerte — vom Ende der Runde bis zu ihrer letzten Entscheidung. Eine Runde, über die niemand entschieden hat, zeigt eine Zahl, ein Gespräch ebenso. Ein `resolve`-Aufruf stempelt alles, was er berührt, mit einem einzigen Zeitpunkt; bei einer gewöhnlichen Runde ist die zweite Zahl also das Entscheiden, bei einer Runde, zu der Sie nach dem Mittagessen zurückkamen, zählt das Mittagessen mit.

**Jede Zeile endet mit Export, und das ganze Protokoll kann als Datei herausgehen.** Der **Export** einer Runde schreibt eine CSV-Datei dorthin, wo Sie wollen: wann sie lief, auf welchem Branch und in welchem Repository, ihr Urteil, an wie vielen Befunden sie hing, beide Zeiten, die Token, die drei Kostenzahlen und eine Zeile je Reviewer — und danach eine Zeile je BEFUND, die die Spalten der Runde noch einmal trägt, dazu Ihre Entscheidung darüber, in denselben Worten wie auf der Seite (*took*, *declined*, *open*), mit dem Grund einer Ablehnung daneben.

Für mehr als eine Runde haken Sie sie an. Das Kästchen in der Kopfzeile wählt jede Runde, auf die die Filter gerade passen — über alle Seiten hinweg, nicht nur die Seite auf dem Bildschirm —, und die Schaltfläche sagt, wie viele Sie gewählt haben und wie viele davon außer Sicht sind (*Export 41 selected (3 hidden)…*). Filtern macht eine Auswahl nie rückgängig; **Clear selection** verwirft sie in einer Geste. Ein Massenexport meldet, wie viele Runden er gelesen hat, und lässt sich abbrechen — halten Sie ihn an, wird nichts geschrieben —, und über fünfhundert Runden fragt er vorher nach.

**Eine Runde kann übersprungen werden.** Das Feature-Review hält eine Runde, die niemand ausführen konnte — kein Anbieter für Features angehakt, das Gate ausgeschaltet, ein Plan mit weniger als drei Epics —, als **skipped — did not block** fest: ein neutrales Abzeichen, keine Dauer, und aufgeklappt der Grund des Servers (mit ×N, wenn sich dasselbe Überspringen wiederholt hat). Sie hat das Release nicht aufgehalten; sie steht da, damit das Fehlen eines Reviews festgehalten ist statt unsichtbar.

## whatCanGoWrong

Eine Runde, die ein abgestürzter Server zurückließ, wird beim nächsten Start auf *interrupted* gesetzt; im Protokoll bleibt sie. Zeigt das Protokoll keine laufende Runde, während Ihr Assistent sagt, er reviewe gerade, schreibt der Server, mit dem er spricht, woanders hin — ein `COAI_DATA_DIR` in seiner Konfiguration, das dieses Fenster nicht teilt.

In einer exportierten Datei bleibt eine fehlende Messung fehlend: eine Runde, deren Token niemand festgehalten hat, lässt die Zelle leer statt null — denn null ist eine Zahl, die jemand gemessen hat. Eine Runde, deren Befunde nicht GELESEN werden konnten, wird nie als Runde geschrieben, die nichts gefunden hat: die Spalte `findings_read` sagt für jede — *loaded*, *not recorded* oder *failed* —, die Befundspalten bleiben in den letzten beiden Fällen leer, und die Meldung nach dem Export nennt jede Runde, die nicht gelesen werden konnte. Konnte gar nichts gelesen werden, wird keine Datei geschrieben und der Speicherdialog öffnet sich nicht.

Nichts in der Datei kann beim Öffnen ausgeführt werden: ein Branch oder ein Titel, der mit `=`, `+`, `-` oder `@` beginnt, wird als Text geschrieben — auch dann, wenn er sich hinter einem Leerzeichen versteckt. Der Zeitpunkt wird zweimal geschrieben — wie gespeichert, in UTC, und nach der Uhr Ihrer Maschine mit angegebenem Versatz —, denn eine Datei kann nicht wissen, in welcher Zeitzone sie in einem Jahr gelesen wird. Den Speicherdialog abzubrechen tut nichts und sagt nichts; ein fehlgeschlagener Schreibvorgang sagt, was fehlschlug, und behauptet nie einen Erfolg. Gegen ein `coai-mcp`, das älter ist als dieses Release, funktioniert ein Massenexport weiterhin — eine Runde nach der anderen, vier auf einmal.

**Die Datenbanken über der Tabelle sagen, wessen Runden Sie sehen.** Die Seite fragt das coai-mcp dieser Seite, jeder laufenden WSL-Distribution und eines Servers, wenn Sie **Ask now** drücken, und öffnet sich mit der neuesten Runde; sobald Sie die Tabelle berührt haben, wird eine neuere nur noch angeboten. Eine andere Datenbank als die dieses Fensters ist nur lesbar: eine Konsultation schließen oder Ausgaben vergessen geht dort nicht. „Claude Code does not use this folder“ heißt, dass das Fenster einen alten Ordner liest: **Where the data is…** öffnet die Tabelle in Setup, in der Sie das ändern. Eine Runde, die auf einer anderen Seite läuft, erscheint, wenn sie zu Ende ist.
