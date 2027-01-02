<!-- en: f1c80421aa11 -->
<!-- words: Screenshot, Bildschirmfoto, Bild, Zwischenablage, einfügen, Terminal, ssh, wsl, tmux, png, Bild anhängen, paste image -->
# Ein Bild in eine Claude-Sitzung einfügen

## whatItIs

Ein Knopf, der einen Screenshot aus der Zwischenablage von Windows an Claude Code in einer gespeicherten Sitzung schickt, auf einem Server oder in WSL. Claude zeigt ihn als `[Image #1]`.

![paste] Zeichnung: der Knopf in der Titelleiste des Terminal-Panels und das Bild in der Eingabezeile von Claude Code.

## why

Claude Code auf einem Server sieht die Zwischenablage Ihres Computers nicht, darum findet seine eigene Tastenkombination zum Einfügen dort kein Bild. Ohne den Knopf müssten Sie die Datei von Hand auf den Server kopieren und dort ihren Pfad eintippen.

## setup

Das Terminal muss aus der Ansicht **Saved sessions** (gespeicherte Sitzungen) geöffnet sein.

- **Eine Sitzung in WSL** braucht sonst nichts.
- **Eine Sitzung auf einem Server** braucht eine Version von CredsForDevs, die ein Bild annehmen kann. Ist Ihre zu alt, sagt coai das, und nichts wird geschickt.

Der Knopf funktioniert in einem VS-Code-Fenster unter Windows und in einem WSL-Fenster dieses Computers. Unter Linux und macOS wird er nicht angezeigt.

## usage

- Machen Sie einen Screenshot, oder kopieren Sie eine Bilddatei: PNG, JPEG, GIF oder WebP.
- Klicken Sie in das Terminal der Sitzung.
- Klicken Sie in der Titelleiste des Terminal-Panels auf **Paste image into Claude session** (Bild einfügen), oder drücken Sie `Ctrl+Shift+Alt+V` (Strg+Umschalt+Alt+V). Auch in der Befehlspalette gibt es den Befehl.
- Schreiben Sie Ihren Text dazu, und drücken Sie selbst Enter. coai schickt die Nachricht nicht ab.

Bei einem Server bittet creds (die Erweiterung CredsForDevs, die Ihre Server verwaltet) Sie vielleicht um Erlaubnis.

**Wie groß es sein darf.** Ein Bild über 3 MB wird als JPEG geschickt. Es wird abgelehnt, wenn auch das JPEG über 3 MB groß ist oder die kopierte Datei über 32 MB. Ein WebP-Bild über 3 MB wird abgelehnt, weil Windows es nicht umwandeln kann.

**Wo das Bild liegt.** Es ist eine Datei in `.coai-images` im Home-Ordner des Benutzers auf dem Rechner, auf dem Claude läuft. Nur dieser Benutzer kann sie lesen. Jedes neue Bild löscht die Bilder, die älter als einen Tag sind. Wenn sie früher weg sollen, löschen Sie den Ordner.

## whatCanGoWrong

**„This terminal is not a saved session of coai“ (keine gespeicherte Sitzung von coai).** Öffnen Sie die Sitzung aus der Ansicht **Saved sessions**, und klicken Sie dort auf den Knopf. Läuft Claude Code direkt auf Ihrem eigenen Computer, nehmen Sie seine eigene Tastenkombination zum Einfügen.

**„coai cannot say for certain which saved session this terminal shows“ (coai weiß nicht sicher, welche Sitzung das ist).** Der Tab wurde umbenannt, der Host wurde in creds geändert, oder das Fenster wurde neu geladen. Schließen Sie das Terminal, und verbinden Sie sich wieder mit der Sitzung. Ihre Sitzung läuft dabei weiter. Ein Server hinter einem Jump-Host (`-J`) wird immer abgelehnt.

**„creds could not be read“ (creds ließ sich nicht lesen).** Öffnen Sie das Fenster von CredsForDevs, entsperren Sie den Tresor, und versuchen Sie es noch einmal.

**Es erscheint nur ein Pfad und kein Bild.** Prüfen Sie, ob in diesem Terminal Claude Code läuft und auf Ihre Eingabe wartet. Wenn nicht, löschen Sie den Pfad, starten Sie Claude Code, und klicken Sie noch einmal auf den Knopf.
