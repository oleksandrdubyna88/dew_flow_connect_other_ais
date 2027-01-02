<!-- en: 715f4eda2c84 -->
# Bugz: die Fehler, die Ihr Gate bereits gefunden hat

## whatItIs

Jeder ANGENOMMENE Befund ist ein Fehler, den ein Mensch bestätigt hat. **Bugz** liest sie als Material zurück, nicht als Protokoll: es findet die Methode, um die es ging, findet den Commit, der sie behoben hat, und behält das Paar. **Collect** sucht; **Review bugs** ist der Ort, an dem Sie entscheiden, was bleibt.

## why

Ein Review-Gate erzeugt etwas, das die meisten Werkzeuge wegwerfen: Paare von Code, der falsch war und dann richtig, jedes von einem Menschen bestätigt statt geraten. Gemessen an einer echten Datenbank am 15.09.2026 — 8 687 Befunde verengen sich auf 462 brauchbare über 115 Stories und 15 Repositories.

**Gelesen wird nur, was ohnehin auf Ihrer Maschine liegt.** Die Befunde stammen aus Ihren eigenen Runden, der Code aus Ihrer eigenen git-Historie. Das Sammeln sendet nichts irgendwohin.

## setup

Wählen Sie ein **Ranking-Modell** — angeboten werden nur Engines, die auf dieser Maschine laufen, und das ist eine Entscheidung, keine Vorsicht: Titel und Beschreibung eines Befundes sind die eigenen Worte der Reviewer über Ihren Code, und sie sind NICHT anonymisiert. Die Anonymisierung läuft später und nur über Quelltext. Dieser Schritt liest sie also hier — oder gar nicht.

Dann **Collect** drücken. Der Abschnitt zeigt den Lauf, während er läuft, und am Ende, was aus jedem Kandidaten wurde.

## usage

Ein Lauf entscheidet jeden unbearbeiteten Befund und schreibt auf, was er entschieden hat: **collected** mit dem behebenden Commit, **skipped** mit einem Grund, oder **failed**. Skipped ist gewöhnlich — eine Sprache, die hier niemand parst; ein Commit, den kein Branch mehr erreicht; eine Behebung, die nicht in diesem Repository liegt — und der Grund bleibt erhalten, damit die Quote eine Messung ist und kein Achselzucken.

Der Lauf wird erinnert; das Fenster zu schließen oder F5 zu drücken ändert, was Sie SEHEN, und nie, was geschehen ist. Drücken Sie später wieder Collect, und er nimmt die, die noch niemand angesehen hat.

**Who holds a key** ist die andere Hälfte: die Beitragenden-Schlüssel, die Ihr Ingest-Server ausgegeben hat, was jeder gesendet hat, und die Schaltfläche, die einen beendet. Führen Sie zuerst **Set the bugs admin key** aus — er liegt im Secret Storage des Editors auf diesem Rechner, nie in den Einstellungen: Einstellungen synchronisieren, und ein Administrationsschlüssel, der Ihnen auf einen anderen Rechner folgt, ist einer, für den niemand geradesteht.

Ein Schlüssel wird EINMAL angezeigt, bei der Ausgabe. Schließen Sie das Fenster, bevor Sie ihn kopiert haben, bietet ihn der Tab beim nächsten Öffnen erneut an und kann ihn für Sie widerrufen — der Server zeigt ihn kein zweites Mal. Das Widerrufen fragt vorher und nennt die Notiz des Schlüssels und den Monat der letzten Nutzung, denn die Kennungen sind hexadezimal und sehen einander ähnlich.

**Send** ist der letzte Schritt — und der, den dieser Abschnitt bisher gar nicht konnte: er lädt die von Ihnen behaltenen Paare hoch, über denselben Einmal-Modus, den jemand früher von Hand im Terminal aufrief. Führen Sie zuerst **Set the bugs contributor key** aus — ein anderer Schlüssel als der Administrationsschlüssel, am selben Ort und aus demselben Grund verwahrt.

Jeder Schlüssel wird unter dem Ingest-Server abgelegt, zu dem er gehört; eine Seite, die einen anderen Server nennt, hat also keinen Schlüssel, bis Sie dort einen setzen. Schlüssel, die gespeichert wurden, bevor Schlüssel je Server abgelegt wurden, liegen beiseite und werden nirgendwohin gesendet: **Settle old Bugz keys** übernimmt sie für den Server dieser Seite — nur wenn dieser sie ausgestellt hat — oder verwirft sie.

**Wohin die Paare gehen** ist die letzte Schaltfläche des Abschnitts. **Set the ingest server…** fragt nach der Adresse des Bug-Ingest-Servers; ist eine gesetzt, lautet die Schaltfläche **Ingest server: <address>**, sodass das Ziel bei jedem Druck auf Send auf dem Bildschirm steht, und ein Druck darauf ändert es. Eine leere Adresse sendet nirgendwohin.

Ein Paar gilt erst dann als gesendet, wenn der Server sagt, dass er es hat; ein abgebrochener Sendelauf verliert daher nichts: drücken Sie erneut Send, und die bereits angekommenen werden erkannt statt ein zweites Mal gespeichert. Während eines Laufs sagt die Schaltfläche das — auch nach einem Neuladen, denn der Lauf steht dort geschrieben, wo beide Hälften ihn sehen.

**Review checkouts on this machine** ist ein Befehl in der Palette und die andere Hälfte der Schaltfläche *Check out <sha> in a new window* in einer Zeile. Er listet jedes Checkout auf, das diese Schaltfläche hier angelegt hat — welches Repository, welcher Commit, wann, und ob es noch brauchbar ist —, öffnet jedes davon und gibt eines zurück.

Eine Entfernung wird ABGELEHNT, mit Namen, wenn im Checkout etwas von Ihnen liegt: eine geänderte Datei, eine nie committete Datei, oder beides innerhalb eines Submoduls — was ein einfaches status zwar sieht, aber nie benennt. Ignorierte Dateien sind der Fall, mit dem niemand rechnet (`.env`, eine lokale Konfiguration): sie werden gezählt, einige gezeigt, und sie gehen nur mit, wenn Sie ein zweites Mal fragen.

**CoAI: choose** in jeder Zeile legt dieses Paar in einen Chat — Where, Why, Fix, Complexity, Before, After und Ihren Kommentar, auch den noch nicht gespeicherten — und sendet nichts: Modell und Frage wählen Sie im Chat, wie nach *CoAI: choose* per Rechtsklick. Jeder Fehler bekommt eine eigene Unterhaltung mit dem Namen seiner Methode; ein zweiter Druck holt sie zurück, ohne anzutasten, was Sie dort schon zu schreiben begonnen haben.

**Jede Zeile in Before und After ist nummeriert.** Ein Skelett zählt ab der ersten Zeile seiner Methode, weil nur die Methode aufbewahrt wurde; der echte Code zählt, wie seine Datei in diesem Commit. Die Nummer und das +, − oder ~ daneben werden gezeichnet, nicht in den Code geschrieben — eine Kopie des Codes enthält also nur den Code.

## whatCanGoWrong

**Ein unterbrochener Lauf sagt das auch.** Schließen Sie das Fenster mittendrin, hört die Zeile auf zu melden, dass sie lebt; beim nächsten Nachfragen wird sie als unterbrochen markiert, statt weiter laufend auszusehen. Was bereits entschieden war, bleibt: jeder Kandidat wurde geschrieben, sobald er entschieden war.

**Mehr als die Hälfte der Commits ist unerreichbar, und das ist normal.** Squash-Merge löscht den Branch, auf dem eine Runde lief — 55,7 % der gemessenen Kandidaten — aber die Objekte überleben, also lässt sich die Methode weiterhin lesen und die Suche weiterhin durch die nächste Runde derselben Sitzung begrenzen.

**Ein nicht lokales Modell wird abgelehnt, woher es auch kommt.** Das Panel bietet keines an, und der Collector lehnt es ohnehin ab, bevor er einen einzigen Befund liest — eine Auswahlliste ist keine Garantie.
