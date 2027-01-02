<!-- en: 2b04ac7ba853 -->
<!-- words: Varianten, Entwurf, Mockup, Zeichnung, Screenshot, Änderung der Oberfläche, Änderung der Architektur, keine davon, neu zeichnen, auswählen, Diagramm, Gate-Datei, Notiz, design gate, architecture gate, neither -->
# Design-Gate und Architektur-Gate

## whatItIs

An diesen beiden Gates (Kontrollpunkten) zeichnet Ihre KI zwei oder drei Varianten einer Änderung, bevor sie den Code schreibt, und Sie wählen eine aus. Das Design-Gate zeigt Ansichten der Oberfläche. Das Architektur-Gate zeigt Diagramme der Teile und wie sie verbunden sind.

Beide Gates liegen zwischen dem Plan und dem Code. Braucht eine Änderung beide, kommt die Architektur zuerst. Solange keine Variante gewählt ist, wird kein Code geprüft.

## why

Ein Plan in Worten zeigt nicht, wie die Oberfläche aussehen wird. Sehen Sie die Zeichnungen nebeneinander, können Sie in einer Minute wählen. Fertigen Code zu ändern dauert viel länger.

## setup

Die Gates öffnen sich von selbst. Jeder Plan muss in zwei Zeilen sagen, ob er etwas daran ändert, was man sieht, und ob er den Aufbau ändert:

- `UI change: yes` oder `no` und eine kurze Begründung
- `Architecture change: yes` oder `no` und eine kurze Begründung

Ein Plan ohne diese Zeilen wird abgelehnt. Die Anweisungen, die coai Ihrer KI gibt, verlangen diese Zeilen.

Um zu ändern, wie die Gates arbeiten, öffnen Sie **Settings** (die Einstellungen), dann **Reviews** (Prüfungen), dann **Stages** (Stufen), und suchen Sie dort **Design and architecture gates**.

![settings] Die Einstellungen beider Gates

- **Design gate** und **Architecture gate**: Mit **Wait for me** (auf mich warten) wählen Sie. Mit **Let the models pick** (die Modelle wählen lassen) wählen die Modelle, die das Häkchen **reviews plans** (prüft Pläne) haben. Dafür braucht es mindestens zwei Modelle, und alle müssen dieselbe Variante nehmen. In jedem anderen Fall wählen Sie.
- **Language of the gate texts** (Sprache der Gate-Texte): die Sprache der Knöpfe und der Erklärungen. Wörter in einer Zeichnung bleiben so, wie sie in Ihrem Produkt sind. Die Erklärungen einer Datei, die schon gezeichnet ist, behalten ihre Sprache.
- **Texts when a gate opens** (Texte beim Öffnen): **Hidden** (verborgen) zeigt nur die Zeichnung. **Narrow** (schmal) und **Wide** (breit) zeigen die Erklärungen daneben.
- **Screens of a drawing** (Ansichten einer Zeichnung): **A list** (eine Liste) oder **Buttons** (Knöpfe), für eine Zeichnung mit mehreren Ansichten. Das Zahnrad auf der Seite eines Gates ändert diese Einstellung und die davor.
- **Rounds** (Runden) und **Passes at or under** (bestanden bis zu dieser Zahl) sind die beiden Zahlen für die Prüfung der Zeichnungen.

## usage

Ihre KI zeichnet die Varianten, und die Modelle mit dem Häkchen **reviews plans** prüfen die Zeichnungen. Danach holt sie mit `cons` noch einmal Rat. Dann erscheint die Datei in der Seitenleiste, im Abschnitt **Design gates** oder **Architecture gates**. Die Zeile der Datei nennt das Repository und den Branch. Darüber steht der Name der Terminal-Sitzung, die fragt. Ist keine Datei da, klicken Sie auf ⟳, um noch einmal nachzusehen.

![sidebar] Zwei Dateien warten auf eine Auswahl, jede aus einer eigenen Sitzung

**So wählen Sie eine Variante:**

- Klicken Sie auf **Open** (öffnen). Die Zeichnung öffnet sich in einer Seite von VS Code. Nach einem Update von coai-mcp öffnet sich eine Datei, die noch auf Sie wartet, im neuen Aussehen. Ihre Zeichnungen und Texte bleiben gleich.
- Sehen Sie sich die Varianten an, mit den Tabs **1**, **2** und, falls es eine dritte gibt, **3**. **Today** (heute) zeigt den jetzigen Stand, außer bei etwas ganz Neuem. **Compare** (vergleichen) stellt zwei nebeneinander, **All** (alle) zeigt jede.
- Klicken Sie oben in der Reihe auf den Knopf der Variante, die Sie möchten. Vor diesem Klick ist nichts gewählt.
- Klicken Sie auf **Send** (senden). Ihre KI macht mit dieser Variante weiter.

![choose] Variante 1, dann Variante 2, dann der Klick auf Variante 1 und die Seite nach Send

Gefällt Ihnen keine, klicken Sie auf **Neither** (keine davon) und schreiben in die Notiz, was anders sein muss. Ihre KI zeichnet dann eine neue Datei.

**Was die Seite zeigt.** **Marks** (Markierungen) färbt ein, was neu, geändert und entfernt ist. **Narrow** und **Wide** öffnen die Texte: das Problem, jede Variante mit ihren guten und schlechten Seiten, den Aufwand und das Risiko. Eine Variante ist dort als **Recommended** (empfohlen) gekennzeichnet. Mit **Interact** (bedienen) können Sie die Knöpfe in einer Zeichnung anklicken. Mit **Move** (verschieben) bewegen Sie die Zeichnung. Der Zoom ändert alle Zeichnungen zusammen. Mit den beiden kleinen Knöpfen ganz rechts speichern Sie eine Kopie der Seite oder zeigen sie im Vollbild. Hat ein Modell, das Rat gibt, nicht geantwortet, sagt die Seite, welches und warum.

![texts] Die Zeichnung mit ihren Erklärungen rechts

**Um zu Ihrer Wahl mehr zu sagen,** klicken Sie auf **Add a note** (Notiz hinzufügen). Die Notiz öffnet sich rechts. Sie können auch zeigen, was Sie meinen:

- Kopieren Sie einen Screenshot, und drücken Sie auf der Seite **Ctrl+V** (Strg+V).
- Das Bild erscheint in der Notiz. Schreiben Sie darunter, was gemeint ist.
- Klicken Sie auf das Bild, um es groß zu sehen. Klicken Sie auf ✕, um es wegzunehmen. Sein Text rückt dann nach oben in die Notiz.

![screenshot] Eine Notiz, der eingefügte Screenshot, der Text darunter und der Screenshot in groß

Eine Notiz fasst bis zu 5 Bilder, jedes bis 5 MB und zusammen bis 12 MB. Erlaubt sind PNG, JPEG, GIF und WebP. Ihre KI bekommt den Text und die Bilder. Auch die Prüfer des Codes bekommen Ihre Notiz, aber nicht die Bilder.

**Um erst über die Zeichnungen zu sprechen,** klicken Sie auf den Knopf, der mit **Go to** (gehe zu) beginnt. Er kopiert die Nummer der Datei und öffnet das Terminal der KI, die fragt. Fügen Sie dort die Nummer ein, und schreiben Sie Ihre Frage.

**Später** finden Sie die Dateien, über die schon entschieden ist, in **Show review rounds** (Prüfrunden anzeigen) im Tab **Gates**. Dort steht, was gewählt wurde, wann und von wem. Klicken Sie auf einen Titel, um alle Varianten, die zur Wahl standen, und Ihre Notiz zu sehen. Im selben Tab stehen die manuellen Tests, die Sie gesendet haben.

Ihre KI benutzt dafür drei Werkzeuge des Servers: `review_variants` für die Prüfung der Zeichnungen, `show_variants`, um sie Ihnen zu zeigen, und `variant_choice`, um auf Ihre Antwort zu warten.

## whatCanGoWrong

- **Der Plan wird abgelehnt.** Eine der beiden Zeilen fehlt, steht doppelt da oder hat eine Begründung mit weniger als drei Wörtern. Das muss Ihre KI reparieren.
- **Send bleibt grau.** Sie haben noch keine Variante angeklickt, oder ein Bild wird noch gelesen.
- **„Neither“ braucht eine Notiz.** Schreiben Sie in die Notiz oder unter ein Bild, was sich ändern muss.
- **Ihre KI macht nach Ihrer Wahl nicht weiter.** Vielleicht hat sie aufgehört, während sie wartete. Schreiben Sie ihr, dass Sie gewählt haben.
- **Auf dem Knopf steht „Terminal not known“ (Terminal unbekannt).** Die Sitzung wurde geschlossen oder läuft auf einem anderen PC. Wählen können Sie trotzdem.
- **Update coai-mcp to see gate files (coai-mcp aktualisieren, um Gate-Dateien zu sehen).** Der installierte Server ist zu alt. Aktualisieren Sie ihn unter **Settings**, **Setup**, **MCP server**.
- **Ein Bild lässt sich nicht hinzufügen.** Programme, die Text und ein Bild zusammen kopieren, fügen nur den Text ein. Machen Sie stattdessen einen Screenshot. Ein altes coai-mcp und ein Server, den man nur über CredsForDevs erreicht, nehmen nur Text an, keine Bilder.
- **Sie haben die Seite vor Send geschlossen.** Die Notiz und die Bilder, die nicht gesendet wurden, sind verloren. Fügen Sie sie noch einmal hinzu.
