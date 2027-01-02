<!-- en: 285b06106052 -->
<!-- words: WSL, Windows, Umgebung, Seite, side, zwei Systeme, Distribution, remote, eigene Einstellungen, getrennte Einstellungen, Pfad, Ordner, CLI-Pfad, beobachtete Ordner, andere Installation, gemeinsame Einstellungen, Firma, this side -->
# Windows und WSL auf einem PC: Einstellungen für jede Umgebung

## whatItIs

Eine Umgebung (auf dem Bildschirm heißt sie „side“) ist ein Ort, an dem VS Code seine Erweiterungen ausführt: Windows selbst, eine WSL-Distribution oder ein entfernter Computer. Auf dieser Seite legen Sie fest, ob sich Ihre Umgebungen die coai-Einstellungen teilen und wie viele Felder für Pfade Sie sehen.

![this-side] Setup, This side: der Schalter, die benutzten Umgebungen und die Zahl der Pfadfelder.

## why

VS Code gibt jedem Fenster auf Ihrem PC dieselbe Einstellungsdatei. Das ist bequem, bis die Umgebungen Verschiedenes brauchen. Vielleicht arbeiten Sie für zwei Firmen, oder ein Programm liegt unter Windows in `C:\tools` und in WSL in `/usr/local/bin`.

## setup

Öffnen Sie auf der Settings-Seite (Einstellungen) **Setup** und dann **This side** (diese Umgebung).

**Separate settings for each side** (eigene Einstellungen für jede Umgebung) ist am Anfang aus: Alle Umgebungen teilen sich dieselben Einstellungen. Schalten Sie das ein, dann hat ab jetzt jede Umgebung ihre eigenen Werte: Modelle, Rollen, Gates, Limits, Schlüssel, Berater, Bugz und Sicherung. Jede beginnt mit den Werten, die sie gerade hat, es ändert sich also nichts, bis Sie etwas bearbeiten. Schalten Sie das aus und wieder ein, findet eine Umgebung ihre eigenen Werte wieder.

Textgröße, Helligkeit und Ton des Textes, Sprache der Hilfe, Textbausteine und Chat-Prompts bleiben gemeinsam.

**Path fields per side** (Pfadfelder pro Umgebung) hat drei Möglichkeiten:

- **Automatic** (automatisch): zwei Felder, eines für Windows und eines für WSL / Linux, sobald beide in den letzten 90 Tagen zu sehen waren.
- **Always two** (immer zwei).
- **Always one** (immer eines).

Die Einstellungen dahinter heißen `coai.perSideSettings` und `coai.pathFieldsPerSide`.

## usage

**Ihre Umgebungen sehen.** Jedes Fenster trägt seine Umgebung einmal am Tag in die Liste ein. Eine Umgebung, die 90 Tage lang nicht zu sehen war, verschwindet von selbst daraus. Klicken Sie auf **Forget** (vergessen), um eine andere Umgebung sofort herauszunehmen; ihre Einstellungen und ihre Daten bleiben.

**Jeder Umgebung ihren eigenen Pfad geben.** Bei zwei Feldern zeigt die Karte eines Modells zuerst den Pfad für diese Umgebung und in einem Feld darunter den Pfad für die andere. Den anderen tippen Sie als Text ein: Dieses Fenster kann auf dem anderen Laufwerk nicht nachsehen. Lassen Sie das Feld leer, dann sucht die andere Umgebung das Programm selbst. Auch für die Ordner, die consask lesen darf, gibt es dann zwei Felder.

![two-fields] Der Teil Connection (Verbindung) der Karte eines Modells mit zwei Pfadfeldern, aus einem WSL-Fenster gesehen.

**Drei Werte sind immer getrennt**, egal wie der Schalter steht: der Datenordner, der Name der Umgebung darin und der Ordner für die Sicherungen.

**Die Zahlen der anderen Umgebung sehen.** `coai.alsoWatchDataDirectories` ist eine Liste von Datenordnern, die zu anderen Umgebungen oder Installationen gehören. Dieses Fenster liest sie nur. Neben Ihren eigenen Zahlen stehen dann auch der Zustand der Berater und die Zahl der Runden von dort. Schreiben Sie die Liste in die Einstellungen von VS Code, jeden Ordner so, wie diese Umgebung ihn sieht. Ein Beispiel für ein Windows-Fenster: `\\wsl.localhost\Debian\home\alex\.local\share\coai-mcp`. Die Seite **Setup**, **MCP server** zeigt die Liste.

## whatCanGoWrong

**Das Feld der anderen Umgebung lehnt einen Pfad ab.** Der Pfad ist für die Umgebung geschrieben, in der Sie gerade sind, zum Beispiel `/usr/local/bin` im Feld für Windows. Tragen Sie ihn oben in das Feld für diese Umgebung ein.

**Das Feld für die andere Umgebung ist nicht da.** Sehen Sie bei **Path fields per side** nach: Vielleicht steht dort **Always one**. Oder die andere Umgebung war in den letzten 90 Tagen nicht zu sehen. Oder **Separate settings for each side** ist eingeschaltet; dann öffnen Sie ein Fenster in der anderen Umgebung und tragen den Pfad dort ein.

**Die andere Umgebung startet ein altes Programm, nachdem Sie einen Pfad gespeichert haben.** Die Erweiterung ist in jeder Umgebung einzeln installiert, und eine ältere kennt nur einen Pfad. Aktualisieren Sie die Erweiterung in beiden Umgebungen. Hat die alte Erweiterung einen Pfad verloren, den Sie gespeichert hatten, bietet die Karte des Modells **Restore** (wiederherstellen) an.

**Ein beobachteter Ordner ist rot.** Er wurde nicht gefunden. Schließen Sie das Laufwerk an, oder starten Sie die WSL-Distribution. Sonst nehmen Sie den Ordner aus der Liste.
