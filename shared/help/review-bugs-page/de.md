<!-- en: 2d05c218c7bf -->
<!-- words: Fehler, Bugs, Paare, behalten, verwerfen, vorher, nachher, Kommentar, echter Code, Checkout, Aufrufer, review bugs, keep, drop -->
# Die Seite Review bugs: gefundene Fehler durchsehen

## whatItIs

Auf dieser Seite sehen Sie die Fehler durch, die Bugz gesammelt hat, und entscheiden, welche Sie behalten. Jede Zeile ist eine Methode mit ihrem Code vor und nach der Reparatur.

## why

Ein Programm hat diese Paare gefunden, und einige davon sind falsch oder nutzlos. Gesendet werden kann nur, was Sie behalten.

## setup

Klicken Sie zuerst in der Seitenleiste im Abschnitt **Bugz** auf **Collect** (sammeln). Gibt es mindestens ein Paar, klicken Sie auf **Review bugs** (Fehler durchsehen).

## usage

![list] Die Liste der Paare. Eines wurde behalten, eines verworfen, und zwei warten auf eine Entscheidung

- Klicken Sie auf eine Zeile, um sie zu öffnen. Sie sehen, wo der Fehler war, warum es ein Fehler ist, welche Reparatur die Prüfer vorgeschlagen haben, und den Code.
- Setzen Sie bei den Zeilen, die Sie gelesen haben, ein Häkchen, und klicken Sie auf **Keep selected** (ausgewählte behalten) oder **Drop selected** (ausgewählte verwerfen).
- Gibt es mehrere Projekte oder Sprachen, klicken Sie oben auf einen Tab, um nur eines davon zu sehen.
- **Expand all** (alle aufklappen) und **Collapse all** (alle zuklappen) öffnen und schließen jede Zeile.

![pair] Ein geöffnetes Paar mit dem Code vorher und nachher und dem Feld für einen Kommentar

**Real code** (echter Code) zeigt den Code mit seinen echten Namen. Sonst sehen Sie, was gesendet würde: denselben Code mit ersetzten Namen, Texten und Zahlen. Der Knopf ändert nur die Ansicht, nie das, was gesendet wird.

So sehen Sie den Code in seiner Datei:

- Der Knopf, der mit **Open at** (öffnen bei) beginnt, öffnet die Datei so, wie die Prüfer sie gesehen haben.
- **Open CURRENT (may differ)** (jetzigen Stand öffnen, kann abweichen) öffnet die Datei, wie sie jetzt ist. Das Projekt, zu dem sie gehört, muss in diesem Fenster offen sein.
- Der Knopf, der mit **Check out** (auschecken) beginnt, öffnet das ganze Projekt von damals in einem neuen Fenster. Das dauert länger und braucht Speicherplatz. Um solche Kopien zu entfernen, führen Sie **ConnectOtherAIs: Review checkouts on this machine** (Kopien für Prüfungen auf diesem Rechner) aus.
- **Who calls this?** (wer ruft das auf?) zeigt, welche Methoden diese Methode jetzt benutzen und welche sie selbst benutzt.

**CoAI: choose** (auswählen) fügt das Paar in einen Chat ein, immer mit den ersetzten Namen. Das Modell und die Frage wählen Sie dort.

**Your comment on this pair** (Ihr Kommentar zu diesem Paar) wird beim Tippen von selbst gespeichert und zusammen mit dem Paar gesendet. Er ist öffentlich und nicht anonymisiert, schreiben Sie also keine Namen und keine Passwörter hinein. Er darf bis zu 1000 Zeichen lang sein.

## whatCanGoWrong

- **„Nothing has been collected yet.“ (noch nichts gesammelt)** Klicken Sie im Abschnitt **Bugz** auf **Collect**.
- **Die Paare konnten nicht gelesen werden.** Der Grund steht daneben. Schließen Sie die Seite, und öffnen Sie sie wieder. Hilft das nicht, aktualisieren Sie coai-mcp unter **Settings** (Einstellungen), **Setup**, **MCP server**.
- **Der Knopf „Open at …“ fehlt.** Der Commit, die Datei oder das ganze Projekt ist nicht mehr da oder wurde nie notiert. Die Zeile sagt, warum. Ist **Open CURRENT (may differ)** da, versuchen Sie es damit.
- **Der Kommentar lässt sich nicht ändern.** Das Paar wurde schon gesendet. Die Zeile unter dem Kommentar sagt, wann. Dort steht auch, wenn der Server Ihren Kommentar nicht gespeichert hat.
