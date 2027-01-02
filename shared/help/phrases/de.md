<!-- en: 1d9ea8a3fb29 -->
# Phrases: die Sätze, die Sie nicht mehr abtippen

## whatItIs

Eine Liste von Sätzen, die Sie aufbewahren — als Schaltflächen im Abschnitt **Phrases** des Panels. Eine davon drücken, und sie liegt in der Zwischenablage; eingefügt wird sie dort, wo Sie sie sonst getippt hätten, meist im Eingabefeld von Claude Code. Bearbeitet wird die Liste in einem eigenen Tab: **ConnectOtherAIs: Edit phrases**.

## why

Manche Anweisungen tippt man mehrmals am Tag — *mach einen Pull Request, nimm ihn an, deploye, prüf dass es läuft*. Sie erneut zu tippen ist keine Arbeit, sondern Reibung, und ein aus dem Gedächtnis wiederholter Satz verändert sich jedes Mal ein wenig.

**Es wird kopiert und nicht für Sie ins Feld geschrieben, und das war eine Entscheidung, keine Abkürzung.** Claude Code hat keinen Befehl, der beliebigen Text annimmt: der eine, der einen Prompt annimmt, füllt nur eine NEUE Unterhaltung, nie die, in der Sie gerade sind. Übrig blieb ein synthetischer Tastendruck über die Windows-API — nur Windows, etwa eine Sekunde lang, und in diese Richtung nie gemessen. Ein `Ctrl+V` ist der bessere Preis als ein Mechanismus, der auf einem fremden Rechner stillschweigend scheitern kann.

## setup

**Edit phrases** aus dem Abschnitt *Phrases* des Panels oder aus der Befehlspalette. **Add a phrase** drücken, einen Namen für die Schaltfläche vergeben und den Satz in das große Feld schreiben. Alles wird kurz nach dem letzten Tastendruck gespeichert.

Der Name ist nur eine Beschriftung; in die Zwischenablage geht der Satz selbst. Lassen Sie den Namen leer, trägt die Schaltfläche die erste Zeile des Satzes.

**Eine neue Installation beginnt mit sieben Beispielsätzen** — den Sätzen, die eine Person am häufigsten in Claude Code tippt. Bearbeiten, entfernen oder eigene hinzufügen; sobald Sie eine Liste gespeichert haben, gehört sie Ihnen, und eine geleerte Liste bleibt leer.

## usage

Der Abschnitt **Phrases** zeigt eine Schaltfläche je Satz. Drücken, einfügen, weiterarbeiten. Die Liste gehört Ihnen allein: Sie geht nie an `coai-mcp` und wird nie auf einen Team server gespiegelt, und sie ist bei eingeschaltetem *This side* auf beiden Seiten dieselbe — ein Satz, den Sie geschrieben haben, ist keine Eigenschaft des Rechners, auf dem Sie ihn geschrieben haben.

Ein Satz wird genau so gespeichert, wie Sie ihn geschrieben haben, mit Leerzeichen und Zeilenumbrüchen: ein eingerückter Schnipsel wird eingerückt eingefügt, und ein abschließender Zeilenumbruch bleibt, wo Sie ihn hingesetzt haben.

## whatCanGoWrong

**Eine Zeile ohne Text wird verworfen.** Der Name ist die Beschriftung, der Text ist die Sache — eine Zeile ohne Inhalt ist kein Satz. Eine Zeile, die Sie in `settings.json` vertippt haben, wird für sich verworfen, und der Rest der Liste funktioniert weiter: alle Sätze wegen eines falschen zu verlieren wäre das schlimmere Versagen.

**Ein Speichern, das nicht gelingt, sagt es — und sagt warum.** Der Tab behält das Getippte und zeigt den Grund der Ablehnung in den Worten dessen, der sie ausgesprochen hat, statt die Liste ohne Ihre Worte neu zu zeichnen. Der häufigste Grund ist ein Fenster, das einer Aktualisierung nicht gefolgt ist: VS Code kennt weiterhin nur die Einstellungen, die es beim Öffnen des Fensters registriert hat, ein Satz lässt sich also erst nach dem Neuladen speichern — die Zeile sagt genau das, mit der Schaltfläche dafür.

**Nichts wird für Sie gedrückt.** Der Satz erreicht die Zwischenablage und hört dort auf; ihn einzufügen und abzuschicken bleibt Ihre Sache.
