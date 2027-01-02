<!-- en: 2b78b2d58552 -->
<!-- words: fehlgeschlagen, Fehler, Ausfall, Zeitüberschreitung, timeout, rate limited, zu viele Anfragen, Kontingent, wiederholen, exit, not started, nicht gestartet, unparseable, unlesbar, cancelled, abgebrochen, keine Antwort, abgemeldet, resets -->
# Unter der Haube: was passiert, wenn ein Prüfer ausfällt

## whatItIs

Ein Prüfer ist ein anderes Programm oder ein Modell im Netz. Er kann also ausfallen. Dann geht die Runde mit den anderen weiter und meldet, wer ausgefallen ist und warum.

![round] Eine Runde im Protokoll. Einem Prüfer ging die Zeit aus, und einer ist nicht angemeldet.

## why

Schweigen ist keine Zustimmung. Eine Runde mit zwei von vier Antworten darf nicht aussehen, als hätten alle vier zugestimmt. Antwortet überhaupt niemand, wird die Runde mit `not_reviewed` (nicht geprüft) gekennzeichnet. Die Arbeit darf weitergehen, aber jeder sieht, dass niemand sie geprüft hat. Bei einer Feature-Prüfung gibt es vorher noch einen zweiten Versuch.

## setup

Hier ist nichts einzurichten. Grenzen, die hier eine Rolle spielen, stehen an zwei Stellen: unter **Reviews › Limits** und auf der Karte jedes Modells unter **Models**.

## usage

Öffnen Sie eine Runde in **Show review rounds** (Prüfrunden anzeigen). Jeder Prüfer hat eine Zeile mit seinem Zustand. Ihre KI bekommt dieselben Gründe.

- **timeout** (Zeit abgelaufen): Er wurde nicht rechtzeitig fertig. Geben Sie ihm unter **Reviews › Limits** oder auf der Karte mehr Zeit, oder senken Sie den Denkaufwand des Modells. Sehen Sie sich auch das Limit der Runde an: Es kann einen Prüfer früher beenden.
- **rate limited** (zu viele Anfragen): Der Anbieter hat abgelehnt. Nach zu vielen Anfragen in kurzer Zeit macht coai bis zu vier weitere Versuche, mit immer längeren Pausen. Ist das Kontingent aufgebraucht, versucht es coai nicht noch einmal.
- **exit** (beendet) mit einer Zahl: Das Programm endete mit einem Fehler. Der Grund steht dahinter.
- **not started** (nicht gestartet): Das Programm fehlt, coai hat den Start abgelehnt, oder die Runde war zu Ende, bevor es an der Reihe war. Der Grund steht dahinter.
- **unparseable** (nicht lesbar): Er hat geantwortet, aber nicht in der Form, die coai braucht. War noch Zeit, hat coai schon ein zweites Mal um die richtige Form gebeten.
- **cancelled** (abgebrochen): Die Runde wurde angehalten, bevor dieser Prüfer fertig war. Lag das am Limit der Runde, erhöhen Sie **Round limit, minutes** (Limit der Runde in Minuten), oder setzen Sie es auf 0.

**Sagt der Anbieter, wann es wieder Kontingent gibt**, zeigt die Karte des Modells „quota out — resets in …“ (Kontingent aufgebraucht, neues in …), bis es so weit ist oder das Modell wieder antwortet.

Bei bekannten Fehlern sagt coai auch, was zu tun ist: zum Beispiel anmelden, das Programm neu installieren oder es aktualisieren.

## whatCanGoWrong

**Als Grund steht da, dass die CLI nicht angemeldet ist.** Die CLI ist das Terminalprogramm des Modells. Klicken Sie auf der Karte des Modells auf `▶`, und melden Sie sich an. Windows und WSL brauchen jeweils eine eigene Anmeldung.

**Als Grund steht da, dass die CLI nicht im `PATH` ist.** Klicken Sie auf der Karte auf `⤓`, um sie zu installieren, oder tragen Sie ihren Pfad unter **Connection** (Verbindung) ein.

**Als Grund steht da, dass die CLI eine Option nicht kennt.** Sie ist zu alt. Klicken Sie auf der Karte auf `⟳`.

**Ein Prüfer ist immer wieder „unparseable“.** Seine Antwort wird meistens im Ordner `unparseable` des Datenordners von coai aufbewahrt, und der Grund nennt die Datei. Oft hilft ein stärkeres Modell oder eine kleinere Änderung.

**Als Grund steht da, dass keine lokale Engine erreichbar ist.** Starten Sie die Engine, zum Beispiel Ollama. Was in WSL zu tun ist, steht im Artikel über ein Modell auf Ihrem eigenen Rechner.

**Dasselbe Modell fällt in jeder Runde aus.** Klicken Sie auf seiner Karte auf **✓ Check** (prüfen): Damit stellen Sie dem Modell eine echte Frage, die Geld kostet. Brauchen Sie das Modell nicht, schalten Sie es aus, damit keine Runde auf es wartet.
