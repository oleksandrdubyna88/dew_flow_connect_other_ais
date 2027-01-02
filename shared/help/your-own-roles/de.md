<!-- en: 42965dd496e7 -->
# Eigene Rollen: prüfen, was kein Code ist

## whatItIs

Eine Review-Rolle ist ein Prüfer mit einer Frage. Fünf liefert dieses Produkt mit: Plankritik, Konventionen, Architektur, Sicherheit und Zuverlässigkeit, Performance und UX-DX. **Die Rollen, die Sie hinzufügen, gehören Ihnen** — mit Namen in Ihrer Sprache und den Fragen, die Sie gestellt haben wollen.

Das Gate ringsherum ändert sich nicht. Dieselben Runden, dieselbe Schwelle, dieselben Funde mit denselben Kategorien, dasselbe Urteil. Was sich ändert, ist, wonach ein Prüfer gefragt wird — und das ist der Prompt, den Sie schreiben.

## why

Die fünf mitgelieferten sind die fünf, die ein Programmierer will. Wer Anforderungen gegen eine Spezifikation prüft, Bewerbungen liest oder eine Produktbeschreibung vor der Veröffentlichung durchgeht, braucht eine andere Frage — und niemand kann sie alle im Voraus kennen. Deshalb ist es eine Liste, die Sie bearbeiten, und keine, die wir ausliefern.

## setup

Die Rollen werden in **Reviews › Roles & prompts** bearbeitet; **Edit roles…**, unter den Stufen in **Reviews › Stages**, springt dorthin. Drücken Sie **Add a role**, unter der Code-Stufe, geben Sie ihr einen Namen und schreiben Sie ihren allgemeinen Prompt — die Frage, die gestellt wird, wenn nichts anderes gewählt ist. Weitere Prompts für engere Fragen kommen dazu; in **Reviews › Prompts per round** wird pro Runde einer davon angeboten.

Die fünf mitgelieferten Rollen stehen am selben Ort. Den Text jedes ihrer Prompts können Sie neu schreiben und eigene Prompts hinzufügen; umbenennen, auf die andere Stufe verschieben oder Mitgeliefertes löschen können Sie sie nicht — ihre Namen sind bereits Schlüssel in Ihren Einstellungen, in offenen Sitzungen und in jeder aufgezeichneten Runde, und der Review-Server liest nichts davon aus Ihrer Konfiguration: ein Ort, der das ändern ließe, zeigte etwas, das keine Runde je tut.

**Eine Kennung wird für Sie erzeugt** und unter dem Namen angezeigt. So heißt Ihre Rolle in der Einstellung, in der Sitzungsdatei und in der Datenbank, deshalb ändert sie sich danach nicht mehr — benennen Sie die Rolle um, so oft Sie wollen.

**Höchstens fünf Rollen sind pro Stufe aktiv.** Eine sechste lässt sich nicht anhaken; schalten Sie zuerst eine ab. Eine Rolle, die Sie anlegen, entsteht abgeschaltet — sie hat noch keine Frage —, und sie lässt sich nicht einschalten, solange bereits fünf aktiv sind; was Roles & prompts zeigt, ist damit das, was läuft. Eine abgeschaltete Rolle bleibt mit allem, was Sie hineingeschrieben haben, in Roles & prompts.

## usage

Alles in Roles & prompts speichert sich einen Moment, nachdem Sie aufgehört haben zu tippen. Der TEXT eines Prompts landet in einer Datei neben Ihren übrigen coai-Daten — genau dort hat der Server Prompt-Überschreibungen schon immer gelesen. Ein neu geschriebener Prompt übersteht daher ein Update, und das Löschen der Datei stellt das Mitgelieferte wieder her.

**Eine Rolle für etwas, das keine Programmieraufgabe ist,** wird von `review_document` ausgeführt, dem Dokument-Gate, wenn ihre Stufe *Code review* ist: sie liest ein DOKUMENT statt eines Diffs, und Roles & prompts führt sie unter **Document stage**. Auf der Plan- oder der Feature-Stufe wird eine solche Rolle aufbewahrt und nimmt an keiner Runde teil — für Arbeit, die kein Programmieren ist, gibt es kein Plan-Gate, und ein Feature-Review liest Code. Roles & prompts sagt das an der Rolle.

**Roles & prompts, Element für Element.** Vier Gruppen mit Überschrift — **Plan stage**, **Code stage**, **Document stage** und **Feature stage** — eine je Art von Runde, und jede Rolle steht in der, in die ihre Stufe und ihre Art sie stellen. Eine Rolle klappt auf zu ihrem **Name**, einer Auswahl **Stage** (Plan review, Code review oder Feature review), **A programming task** und **Active**. *Active* ist der EINE Schalter der Rolle: nicht angehakt, nimmt sie an keiner Runde teil, und ihr Kasten in **Reviews › Stages** sagt, wo der Schalter ist. Darunter ist jeder Prompt eine Zeile aus dreien: was die Auswahl zeigt, der Tooltip der Auswahl und der Text. Bei einem mitgelieferten Prompt stehen die ersten beiden fest, und **Restore** nimmt Ihren Text wieder weg; bei einem eigenen Prompt gehören Ihnen alle drei, und **Remove** entfernt ihn. **Add a prompt** fügt dieser Rolle einen hinzu, und **Remove this role** — nur bei einer eigenen Rolle angeboten — nimmt die Rolle weg.

**Das Entfernen einer Rolle fragt vorher nach** und nimmt die Prompts mit, die Sie darin geschrieben haben: die Zeile lässt sich neu tippen, die Absätze darunter nicht.

**Eine Löschung, von der der Server noch nichts weiß, steht oben in Roles & prompts**, mit dem Grund, und ihre Prompts bleiben erhalten, bis der Server sie hat. **Reload Window** wird angeboten, wenn der Grund ist, dass der Einstellungsspiegel dieses Fensters angehalten hat — ein neuerer Build besitzt die Einstellungsdatei, und durch das Neuladen wird dieses Fenster zu diesem Build. **Finish the deletion anyway** löscht die Prompts sofort und sagt, bevor Sie drücken, was das kostet: der Server kann die Rolle ohne ihren Text weiter ausführen, bis seine Einstellungen nachziehen, und Runden gegen sie beschweren sich jedes Mal.

## whatCanGoWrong

**Ein `coai-mcp` älter als 0.19.0 liest Ihre Rollen gar nicht.** Dieses Release hat es gelernt: darunter stehen die Rollen im Panel und in keiner Runde — nichts schlägt fehl und nichts sagt es, weshalb Roles & prompts eine Warnung mit Ihrer Version zeigt. Aktualisieren Sie den Server unter **Setup › MCP server**.

**Ein Team server führt die Rollen aus, die sein Betreiber eingerichtet hat.** Er bringt dieselben fünf mit, und sein Betreiber kann weitere hinzufügen: `Coai:ExtraRoles` auf dem Server, oder `Coai:AllowAnyRole`, um jede GÜLTIGE Rollenkennung anzunehmen, gleich wer sie benannt hat. Das Panel fragt jeden eingerichteten Server, welche Rollen er ausführt, und sagt es neben der Rolle — VOR einer Runde, nicht in ihrem Ergebnis: *work runs Architecture, Conventions — not Requirements we wrote*. Ein Server, der zu alt ist, um danach gefragt zu werden, oder einer, der nicht erreichbar war, führt weiterhin die fünf mitgelieferten aus — und der Satz sagt, welcher der beiden Fälle eintrat, denn der eine wird durch ein Server-Update behoben und der andere durch einen Blick aufs Netz.

**Zwei Seiten, zwei Rollensätze.** Mit *This side* gehören Ihre Rollen der Seite, auf der Sie arbeiten, wie Runden und Schwellen. Die Prompt-Dateien nicht: eine Frage, die Sie geschrieben haben, ist eine Frage, wo immer Sie sie stellen.
