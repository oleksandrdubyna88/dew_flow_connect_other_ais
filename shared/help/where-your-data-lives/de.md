<!-- en: 81270487d182 -->
# Wo Ihre Daten liegen, und wie Sie sie behalten

## whatItIs

Ein Ordner enthält alles, woran sich dieses Produkt erinnert: die Runden-Datenbank, die Sitzungen, Ihre Chats mit ihren Bildern, die von Ihnen bearbeiteten Prompts, das Ausgabenbuch und die Prüfaufzeichnungen. Standardmäßig ist das `%LOCALAPPDATA%\coai-mcp` unter Windows und `~/.local/share/coai-mcp` sonst. Der Tab **Setup › MCP server** der Settings nennt den Ordner, den genau dieses Fenster liest.

## why

Der Standardordner liegt auf der Systemplatte, und die Systemplatte ist das, was formatiert wird. Zeigen Sie stattdessen auf ein Netzlaufwerk oder ein NAS, und Ihre Historie überlebt das Betriebssystem darüber: neu installieren, den MCP-Server erneut einrichten, denselben Ordner wählen — und jede Runde, die Sie je gefahren haben, ist noch da. Denselben Ordner können sich ein Windows-Fenster und ein WSL-Fenster derselben Maschine teilen.

## setup

Die Installation des MCP-Servers fragt, beim ersten Mal auf jeder Seite einer Maschine: den Standardordner behalten oder einen wählen. Einen Ordner zu wählen, in dem bereits eine Datenbank liegt, ÜBERNIMMT sie — genau darum geht es, und so nimmt eine neu aufgesetzte Maschine ihre eigene Historie wieder auf. Sie können es auch selbst in den Einstellungen setzen: `coai.dataDirectory` für den Ordner und `coai.dataSide` für den Namen dieser Installation darin. Beide werden pro Seite der Maschine gehalten, denn dasselbe NAS ist `Z:\coai` in einem Windows-Fenster und `/mnt/z/coai` in einem WSL-Fenster. Danach trägt der Tab **Setup › MCP server** der Settings **Change where your data lives…** und **Move what is here to another folder…**, und die Befehlspalette hat dieselben zwei Einträge.

## usage

Ein Server erfährt den Ordner nur aus dem Client-Eintrag, der ihn startet; deshalb trägt der Block, den *Install the MCP server…* in Ihre Zwischenablage legt, ihn bereits mit: einmal einfügen, den Assistenten neu starten — und beide Hälften lesen dieselbe Stelle.

Geben Sie einer Seite einen Namen, wenn sich zwei Installationen einen Ordner teilen; jede hält darin ihre eigene Datenbank, ihre Sitzungen und ihre Anmeldungen. Lassen Sie ihn leer, wenn nur diese Installation den Ordner benutzt.

## whatCanGoWrong

Panel und Server können am Ende verschiedene Ordner lesen — genau das bedeutet eine leere Rundenliste, während Ihr Assistent sagt, er prüfe gerade. Der Tab MCP server nennt den Ordner, den DIESES FENSTER liest, und reicht die zwei Zeilen heraus, mit denen ein Server ihm zustimmt.

Ein Seitenname darf Kleinbuchstaben, Ziffern, Punkt, Bindestrich und Unterstrich enthalten. Alles andere wird zurückgewiesen statt stillschweigend ignoriert, und der Server startet damit nicht: ein Rückfall auf den gemeinsamen Ordner setzte jede Installation auf eine Datenbank — das Gegenteil dessen, wofür eine Seite da ist.

Einen Ordner umzuziehen, in dem schon etwas liegt, ist eine Kopie, die Sie machen, während nichts läuft, und es ist mehr als die Datenbank: die Sitzungen, die Chats und ihre Bücher, die bearbeiteten Prompts, das Ausgabenbuch und die Prüfaufzeichnungen und die Logs ziehen mit um — mit einer Ausnahme: haben Sie dieser Installation einen Seitennamen gegeben, schreibt der Server seine Logs in den Ordner ÜBER der Seite, sodass ein Umzug sie nicht erreicht und das vorher sagt. Lassen Sie die flüchtigen Worktrees und die Anmelde-Token zurück — ein Token gehört der Seite, die ihn erworben hat.

**Move your data to another folder** — die Schaltfläche **Move what is here to another folder…** im selben Tab — erledigt diese Kopie für Sie: es verweigert, solange noch etwas schreibt, verweigert einen Ordner, der bereits eine eigene Historie hält, kopiert, und liest den neuen Ordner dann zurück und vergleicht ihn mit dem alten, bevor es dieses Fenster dorthin zeigen lässt. Es löscht nichts. **Delete the old data folder** ist eine eigene Aktion und bleibt verweigert, bis ein Umzug aufgegangen ist — eine Kopie, die nicht aufging, ist eine, für die der alte Ordner die einzige Stelle sein kann, an der etwas noch existiert.

**Ein Datenordner, den Sie BENANNT haben und der nicht existiert, ist rot** — in **Setup › MCP server**, im Zähler des Tabs Setup und bei jedem Fensterstart in einer Benachrichtigung mit **Open in Settings** — und nichts legt ihn an: nicht die Benachrichtigung, nicht die Einstellungsdatei, die die Erweiterung für den Server schreibt, kein Chat und kein Protokoll. Auch der MCP-Server nicht: **Check** auf dem Tab Consultant und auf Models wird nicht gestartet — es sagt, dass der Ordner fehlt und nichts gesendet wurde —, die eigenen schreibenden Aktionen des Servers (Fehler sammeln, Paare entscheiden und hochladen, einen API-Schlüssel prüfen) halten sofort an und nennen den Ordner, und ein MCP-Client, der den Server startet, während der Ordner fehlt, den `COAI_DATA_DIR` nennt, bekommt einen Server, der antwortet, aber jedes Werkzeug mit dem Namen dieses Ordners verweigert: stellen Sie ihn wieder her und starten Sie dann den MCP-Server neu. Ein Ordner, den die Platte nicht beschreiben will — eine schlafende Freigabe, ein verweigertes Lesen —, gilt nie als fehlend. Solange der Ordner fehlt, liest der Server seine vorige Einstellungsdatei weiter, und was dieses Fenster aufgeschrieben hätte, bleibt nur in seinem Gedächtnis — **Notifications** zeigt es und sagt, dass es im Gedächtnis dieses Fensters gehalten wird. Legen Sie den Ordner an, binden Sie das Laufwerk ein oder zeigen Sie mit `coai.dataDirectory` woandershin, und die Schreibvorgänge setzen binnen Sekunden wieder ein. Der Standardordner ist nie rot: er wird beim ersten Bedarf angelegt, ebenso ein Seitenordner in einem Ordner, der existiert.

**Ein Ordner für das Fenster und Claude Code.** **Where the data is** im Tab MCP server von Setup nennt jeden Ort mit seinem Ordner und seiner neuesten Runde. Benutzen dieses Fenster und Claude Code zwei Ordner, kopiert **Use one folder…** die Chats des Fensters in den Ordner von Claude Code, prüft jede Kopie und ändert erst dann die Einstellung. Nichts wird überschrieben, nichts gelöscht; die Runden des alten Ordners bleiben dort und sind auf der Seite Review rounds weiter lesbar. Solange ein Chat in einem Fenster offen ist, ändert sich nichts: schließen Sie ihn und drücken Sie noch einmal.
