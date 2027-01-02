<!-- en: 9e0a26e46f28 -->
# Bild in die Claude-Sitzung einfügen: das Bildsymbol in der Titelleiste des Terminals

## whatItIs

Die Schaltfläche **Paste image into Claude session** (das Bildsymbol direkt nach **AI accounts and usage** in der Titelleiste des Terminalbereichs, in einem Fenster unter Windows; auch in der Befehlspalette und mit Ctrl+Shift+Alt+V, solange das Terminal den Fokus hat) nimmt das Bild aus der Zwischenablage Ihres Computers, speichert es auf der Maschine, auf der die gespeicherte Sitzung des aktiven Terminals läuft, und fügt seinen Pfad in Claude Code ein, das ihn als `[Image #1]` zeigt. Enter wird nicht gedrückt: Ergänzen Sie Ihren Text und senden Sie die Nachricht selbst.

## why

Claude Code auf einem Server oder in tmux innerhalb von WSL sieht die Zwischenablage Ihres Computers nicht, also findet seine eigene Einfügetaste dort kein Bild. Ohne die Schaltfläche würden Sie die Datei von Hand auf die Maschine kopieren und ihren Pfad eintippen.

## setup

Das Terminal muss eine Sitzung aus der Ansicht **Saved sessions** sein, geöffnet mit Attach oder Resume. Eine Sitzung in einer WSL-Distribution dieses Computers braucht sonst nichts. Eine Sitzung auf einem Server läuft über CredsForDevs und braucht eine creds-Version, die ein Bild annehmen kann; bei einer älteren sagt die Schaltfläche das, bevor sie die Zwischenablage liest, und nichts wird gesendet. creds kann nach Ihrer Zustimmung fragen.

## usage

Machen Sie einen Screenshot oder kopieren Sie EINE Bilddatei (PNG, JPEG, GIF oder WebP), klicken Sie in das Terminal der Sitzung und drücken Sie die Schaltfläche. Ein Bild über 3 MB wird als JPEG gesendet. Abgelehnt wird es, wenn auch das größer als 3 MB ist, wenn es ein WebP-Bild über 3 MB ist (Windows kann es nicht umwandeln) oder wenn die kopierte Datei größer als 32 MB ist.

Das Bild ist eine private Datei im Ordner `.coai-images` im Home-Verzeichnis des Benutzers der Sitzung: Nur dieser Benutzer kann sie lesen. Jedes neue Bild entfernt zuerst die Bilder, die älter als ein Tag sind, sonst entfernt sie nichts: Ein Bild bleibt, bis Sie einen Tag oder länger danach ein weiteres senden. Löschen Sie den Ordner, wenn es früher weg soll. Eine weitere Kopie wird nicht geschrieben: Bei einer WSL-Sitzung liegt die Datei in dieser Distribution, und unter Windows wird nichts gespeichert.

## whatCanGoWrong

*coai cannot say for certain which saved session this terminal shows*: Der Tab wurde umbenannt, der Host-Eintrag in creds wurde nach dem Öffnen des Tabs geändert oder das Fenster wurde neu geladen. Schließen Sie das Terminal und verbinden Sie die Sitzung erneut; die tmux-Sitzung läuft weiter. Läuft im Terminal kein Claude Code, steht der Pfad nur als Text an der Eingabe: Löschen Sie ihn. Unter macOS und Linux und in einem Remote-SSH-Fenster kann die Zwischenablage nicht gelesen werden.
