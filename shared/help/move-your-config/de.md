<!-- en: a1f57159e68d -->
<!-- words: exportieren, importieren, Einstellungsdatei, neuer PC, neuer Computer, Umzug, Kollege, Kollegin, Einstellungen teilen, Einstellungen kopieren, JSON, übertragen, Einstellungen wiederherstellen, Import rückgängig, export config, import config -->
# Export config und Import config: Ihre Einrichtung mitnehmen

## whatItIs

**Export config** (Einstellungen exportieren) schreibt Ihre coai-Einstellungen und Ihre eigenen Prompt-Texte in eine Datei. **Import config** (Einstellungen importieren) liest eine solche Datei auf einem anderen PC und wendet sie an.

![menu] Zeichnung: das Menü ⋯ in der Titelleiste der coai-Seitenleiste. Darin stehen Export config und Import config.

## why

Modelle, Limits, Rollen und Prompts stellt man über Wochen zusammen. Auf einem neuen PC oder für jemanden aus dem Team möchten Sie das nicht noch einmal von Hand machen.

## setup

Nichts. Die Datei ist einfaches JSON. Lesen Sie sie, bevor Sie sie verschicken: Ihre Prompt-Texte stehen Wort für Wort darin.

## usage

**Exportieren:** Klicken Sie in der Titelleiste der coai-Seitenleiste auf **⋯** und dann auf **Export config**. Oder führen Sie in der Befehlspalette **ConnectOtherAIs: Export config** aus. Wählen Sie, wohin die Datei soll. Sie enthält die Einstellungen, die vom Standard abweichen, und die Prompt-Texte, die Sie geschrieben haben, außer dem für den Codex-Coder.

**Importieren:** Wählen Sie im selben Menü **Import config**, oder führen Sie **ConnectOtherAIs: Import config** aus, und wählen Sie die Datei. Bevor sich etwas ändert, fragt coai Sie. Dabei steht:

- wie viele Einstellungen und Prompt-Texte es anwenden wird
- wie viele Ihrer Prompt-Texte es ersetzen wird
- was es nicht anwenden wird und warum
- welche Modelle einen Schlüssel brauchen, falls dieser Schlüssel auf diesem PC fehlt oder coai es nicht feststellen kann.

![question] Zeichnung: die Frage vor einem Import. Bis Sie auf Import klicken, hat sich nichts geändert.

Einstellungen, die in der Datei nicht vorkommen, bleiben, wie sie sind. Bringt die Datei Modelle oder Berater mit, ersetzen sie alle Ihre eigenen. Darum speichert coai, wenn Sie auf **Import** klicken, zuerst Ihre jetzige Einrichtung im Ordner `config-backups` des Datenordners. Die Frage nennt diese Datei. Importieren Sie sie, um Ihre Modelle zurückzubekommen. Prompt-Texte, die der Import hinzugefügt hat, bleiben.

**Das wird nie mitgenommen:**

- der Zugriffsschlüssel von CredsForDevs und alles, was keine Einstellung ist, zum Beispiel Anmeldungen
- Pfade dieses PCs: der Datenordner, der Ordner für die Sicherungen, die beobachteten Ordner, die Ordner, die consask lesen darf, die eigenen Ordner von Vibe und Kimi und der Pfad jedes Programms
- Einstellungen, die nur für diesen PC gelten, zum Beispiel wie oft er sichert
- die Einstellungen einer einzelnen Umgebung, wenn jede Umgebung (Windows, WSL) ihre eigenen hat. Exportiert werden nur die gemeinsamen Werte, und ein Import ändert die Werte einer Umgebung nicht.

Ein Programmpfad, den Sie auf diesem PC schon haben, bleibt beim Importieren erhalten.

## whatCanGoWrong

**„This is not a ConnectOtherAIs config file.“ (keine Einstellungsdatei von ConnectOtherAIs)** Die Datei wurde nicht mit **Export config** erstellt, oder ihre ersten Zeilen wurden geändert.

**Die Datei gehört zu einer anderen Version.** Sie wurde mit einer neueren Erweiterung erstellt. Aktualisieren Sie die Erweiterung auf diesem PC.

**Eine Einstellung wurde nicht angewendet.** Diese Version kennt sie nicht, ihr Wert hat den falschen Typ, oder sie ist ein Pfad, der nie mitgenommen wird. Die Frage nennt sie; alles andere wird angewendet.

**Der Import brach mittendrin ab.** Alles, was er geändert hatte, wird zurückgesetzt. Lässt sich etwas nicht zurücksetzen, nennt die Meldung es.

**Ein Modell funktioniert nach dem Import nicht.** Sein Schlüssel, seine Anmeldung oder sein Programm fehlt auf diesem PC. Fügen Sie den Schlüssel in CredsForDevs hinzu und starten Sie Ihren KI-Client neu, oder melden Sie sich mit dem Programm dieses Modells an.
