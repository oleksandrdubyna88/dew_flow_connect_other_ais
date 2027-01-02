<!-- en: 5eb2464a5931 -->
# Ihre Modelle ziehen in einen Katalog um: Models

## whatItIs

Diese Version verschiebt jedes Modell, das Sie definiert haben, in einen einzigen Katalog, gezeichnet als **Models**, der erste Tab der Settings: Ihre Reviewer, die Modelle des Beraters und des Fragen-Beraters (jedes, das sie verschieben kann — siehe unten) und Ihre gespeicherten Chat-Modelle. Eine Berater- oder Fragenzeile nennt danach ein Modell dort, statt Laufzeit, Modell, Endpunkt und CLI-Pfad zu wiederholen, und jedes Modell ist auf seiner Karte für das angehakt, wofür es verwendet wird. Eine umgezogene Installation öffnet die Settings auf Models, mit jedem alten Reviewer, Berater und Chat-Modell darauf, und der Umzug selbst ändert keine Runde: coai-mcp führt dieselben Modelle aus wie vorher.

## why

Bisher konnte ein Modell dreimal definiert sein — als Reviewer, als Berater und als Zeile des Fragen-Beraters —, und wer eine Kopie änderte, ließ die anderen zurück. Eine Liste, mit einem Häkchen für jede Verwendung, ist die Abhilfe.

## setup

Nichts einzurichten. Es läuft einmal beim Start der Erweiterung: für Ihre eigenen Einstellungen und für die eigenen Einstellungen dieser Seite, wenn **separate settings for each side** eingeschaltet ist. Eine Kopie im vorherigen Zustand liegt in `coai.migratedFrom`, und `coai.catalogMigration` hält fest, dass die Einstellungen umgezogen sind. Ihre Chat-Modell-Presets ziehen genauso um: Jedes wird ein eigenes Modell mit Häkchen bei Chat, und `coai.chatPresetsMoved` merkt sich, welche umgezogen sind — ein Chat-Modell, das Sie von Models entfernen, bleibt also entfernt.

## usage

Zum Rückgängigmachen führen Sie **ConnectOtherAIs: Restore settings from before the catalog** aus der Befehlspalette aus. Der Befehl nennt die Einstellungen, die er ändert, fragt einmal nach und stellt Reviewer, Berater und Zeilen des Fragen-Beraters genau so wieder her, wie sie waren. Wiederhergestellte Einstellungen werden nicht von selbst erneut verschoben.

## whatCanGoWrong

Ein Berater, dessen Name keine gültige Modell-ID ist (Kleinbuchstaben, Ziffern und Bindestriche), bleibt, wo er ist, und eine Meldung nennt ihn. Ein Umzug, der die Liste über 64 Modelle brächte, wird gar nicht ausgeführt, und die Meldung sagt, wie viele er gebraucht hätte. Eine Modelleinstellung in der eigenen `.vscode/settings.json` eines Repositorys wird nie angewendet und nie verschoben: Die Modelle eines Reviews werden nur aus Ihren eigenen Einstellungen gelesen.

Eine ältere Version dieser Erweiterung, die die Liste der Modelle speichert, verliert die zusätzlichen Felder der neuen Zeilen; diese Version gibt die benötigten beim nächsten Start zurück. **Zu einer älteren Version zurückzugehen ist kein Rückweg:** sie überschreibt die Einstellungsdatei nicht, die diese Version für coai-mcp gestempelt hat, sodass, was Sie darin bearbeiten, coai-mcp nie erreicht — der Rückweg ist wieder diese Version. Die alten Chat-Vorlagen bleiben, wo sie waren, sodass eine ältere Version sie weiterhin liest, und **Restore settings from before the catalog** stellt die alten Einstellungen wieder her. Die Wiederherstellung ersetzt alles, was sich seit dem Umzug in diesen drei Einstellungen geändert hat.
