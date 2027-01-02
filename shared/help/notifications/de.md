<!-- en: 0f16df45b2cb -->
<!-- words: Meldungen, Nachrichten, Benachrichtigung, Hinweis, Warnung, Fehler, verpasste Meldung, Geheimnis, gefundene Geheimnisse, ungelesen, notifications, secret findings -->
# Notifications: Meldungen später lesen

## whatItIs

VS Code zeigt eine Meldung ein paar Sekunden lang, dann ist sie weg. Die Seite Notifications (Meldungen) bewahrt die Meldungen von ConnectOtherAIs auf: was geschehen ist, wann und was man dagegen tun kann.

Auch die Meldungen des Servers stehen dort, sogar solche, die nie auf dem Bildschirm erschienen sind.

## why

Eine Meldung, die Sie verpasst haben, kann erklären, warum etwas nicht funktioniert. Hier können Sie sie später lesen.

## setup

Einzurichten ist nichts. Die Meldungen liegen in zwei Dateien im Datenordner von coai: `notifications.jsonl` für die Erweiterung und `server-notices.jsonl` für den Server.

## usage

Der Abschnitt **Notifications** in der Seitenleiste sagt, wie viele Meldungen neu sind. Klicken Sie auf **Read them** (lesen), oder auf **Open notifications** (Meldungen öffnen), wenn nichts neu ist. Sie können auch in der Befehlspalette **ConnectOtherAIs: Show notifications** (Meldungen anzeigen) ausführen.

![section] Drei neue Meldungen in der Seitenleiste

Die Seite hat einen Tab für jede Art von Meldung, zum Beispiel failure (Fehler), refusal (Ablehnung), confirmation (Bestätigung) oder outcome (Ergebnis). Eine Zeile ist ein Problem. Ist es oft aufgetreten, sagt die Spalte **Repeats** (Wiederholungen), wie oft. **Where** (wo) nennt das Modell oder die Sache, um die es geht.

![page] Die Seite Notifications mit dem geöffneten Tab der Fehler

- **What to do** (was zu tun ist) sagt Ihnen, wie Sie es beheben.
- Suchen Sie nach einem Wort, wählen Sie eine **Source** (Quelle), oder stellen Sie **From** (von) und **To** (bis) ein. **Clear** (leeren) entfernt die Filter.
- Klicken Sie auf den Namen einer Spalte, um zu sortieren. Mit **Previous** (zurück) und **Next** (weiter) blättern Sie.

Wenn sich die Seite öffnet, gelten alle Meldungen, die sie geladen hat, als gelesen, auch die in den anderen Tabs. Neue haben links eine farbige Linie. **Mark everything read** (alles als gelesen markieren) erfasst auch die alten Meldungen, die die Seite nicht zeigt.

**Secret findings** (gefundene Geheimnisse) ist ein Tab für einen besonderen Fall. Ein Projekt kann Befehle haben, die laufen, bevor ein Modell anfängt, Code zu schreiben. Gibt ein solcher Befehl etwas aus, das wie ein Passwort oder ein Schlüssel aussieht, steht hier eine Zeile. Sie nennt die Art des Geheimnisses und, wenn bekannt, seine Zeile und die Wörter davor. Der Wert selbst wird weggelassen.

![secrets] Secret findings: die Art und die Zeile, ohne das Geheimnis selbst

## whatCanGoWrong

- **Die Seite ist leer, aber Sie haben eine Meldung gesehen.** Auf einem PC kann es zwei Datenordner geben, einen für Windows und einen für WSL. Oben auf der Seite steht, welchen Ordner sie liest. Arbeiten Sie in beiden, öffnen Sie die Seite in einem Windows-Fenster und in einem WSL-Fenster.
- **In einer Zeile steht `1000+`.** Ist dieselbe Meldung in einem Fenster 1000-mal aufgetreten, wird sie nicht mehr aufgeschrieben. Beheben Sie zuerst ihre Ursache.
- **Ältere Meldungen fehlen.** Die Seite lädt nur die neuesten und sagt das auch. Die älteren stehen noch in der Datei.
- **Die Seitenleiste meldet, dass die Meldungen nicht gelesen werden konnten.** Der Datenordner ist nicht erreichbar, oder er antwortet zu langsam. Prüfen Sie, ob das Laufwerk angeschlossen ist und ob Sie den Ordner lesen dürfen.
- **Es wurde ein Geheimnis gefunden.** Der Auftrag wurde nicht angehalten, und die Modelle haben gesehen, was der Befehl ausgegeben hat. Die Ausgabe liegt auch im Ordner des Auftrags. Ist das Geheimnis echt, ändern Sie das Passwort oder den Schlüssel. Ändern Sie dann den Befehl so, dass er es nicht mehr ausgibt.
