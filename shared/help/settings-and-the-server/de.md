<!-- en: 3642d212d333 -->
# Unter der Haube: wie eine Einstellung den Server erreicht

## whatItIs

Was Sie im Settings-Tab einstellen, wird in eine Datei im Datenverzeichnis des Servers geschrieben, und der Server liest diese Datei neu, sobald sie sich ändert.

## why

Früher erreichten Einstellungen den Server nur im eingefügten Konfigurationsblock, und jede Änderung einer Schwelle wurde zur Prozedur: Block kopieren, Client-Konfiguration finden, einfügen, neu starten. Und sie galten nur beim Start — ein Bruch, der von beiden Seiten unsichtbar war, weil das Panel sofort speichert und das auch so sagt.

## setup

Nichts einzustellen. Eine Änderung im Settings-Tab gilt ab der NÄCHSTEN Runde: kein Neustart, kein erneutes Einfügen.

## usage

Eine Variable in der Konfiguration des Assistenten schlägt die Datei weiterhin: sie ist spezifischer als eine Datei, die jedes Fenster überschreiben kann.

Geschrieben wird nur, was von den Voreinstellungen ABWEICHT — eine Einstellung auf ihre Voreinstellung zurückzusetzen entfernt sie also aus der Datei, statt sie festzuschreiben.

Getrennte Einstellungen je Seite: auf einem Rechner können mehrere Arbeitsumgebungen liegen - ein lokales Fenster und eine oder mehrere WSL-Distributionen - und VS Code gibt ihnen DIESELBE Einstellungsdatei. Schalten Sie **Separate settings for each side** ein, in Settings → This side, und jede Seite behält ihre eigenen Werte, angelegt aus dem, was sie in diesem Moment hatte, sodass sich bis zur ersten Änderung nichts ändert. Für eine Person, die auf einem Rechner für zwei Firmen arbeitet, heißt das: ein anderer Proxy, ein anderer CLI-Pfad und ein anderer Tresorschlüssel je Seite. Textgröße und Hilfesprache bleiben gemeinsam - sie gehören Ihnen und nicht der Arbeit.

Die Seiten, auf denen dieses Profil benutzt wurde: jedes Fenster vermerkt seine Seite einmal am Tag — Windows, oder WSL / Linux für eine WSL-Distribution oder einen entfernten Host —, und Settings → This side listet sie mit dem Tag, an dem jede zuletzt gesehen wurde, und einer Schaltfläche **Forget** für eine Seite, die Sie nicht mehr nutzen; eine Seite, die 90 Tage nicht gesehen wurde, wird von selbst vergessen. Sobald eine Windows-Seite und eine WSL / Linux-Seite beide gesehen wurden, kann eine Pfad-Einstellung — ein CLI-Pfad, ein Ordner des Consask, ein beobachteter Datenordner — für jede einen eigenen Pfad halten, und **Path fields per side** entscheidet das: *Automatic* (zwei Felder, sobald beide Seiten gesehen wurden), *Always two* oder *Always one*. Dieser Schalter gehört Ihnen und nicht einer Seite, also lesen alle Fenster denselben Wert, und *Export settings* nimmt ihn nie mit.

Der CLI-Pfad eines Reviewers gehört der Seite, die ihn gespeichert hat: `C:\tools\codex.cmd`, in einem Windows-Fenster gespeichert, gehört der Windows-Seite, und ein WSL-Fenster führt weiter sein eigenes `/usr/local/bin/codex` aus, statt den Windows-Pfad zu bekommen. Ein geleertes Feld heißt auf dieser Seite *das CLI über PATH suchen*. Sobald beide Seiten bekannt sind (oder mit *Always two*), zeigt Settings → Models zwei CLI-Pfad-Felder: zuerst das dieser Seite, beschriftet **This side — Windows** (oder *This side — WSL / Linux* mit dem Namen der Distribution), dann das der anderen Seite in einem eigenen Kasten, dessen Titel jene Seite und den Tag nennt, an dem sie zuletzt gesehen wurde — *Used by the server on that side. This window does not check it.* Sie tippen ihn als Text ein (ohne Durchsuchen: dieses Fenster sieht jene Festplatte nicht), und ein Pfad, der für das System dieser Seite geschrieben ist, wird neben dem Feld abgelehnt. Ist **Separate settings for each side** eingeschaltet, werden der CLI-Pfad der anderen Seite und ihr Ordnerfeld nicht gezeigt: die Einstellungen dieser Seite gehören ihr allein, und die andere Seite liest sie nie — *This side keeps its own settings — set the other side's value from a window on that side.* Ein gemeinsamer Pfad, der für das System dieser Seite geschrieben ist, erscheint auch nicht als der der anderen Seite: jenes Feld bleibt leer, mit einem Hinweis, dass die andere Seite ihr CLI über PATH sucht. Die Ordner des Frage-Konsultanten werden genauso aufgeteilt — die dieser Seite, die der anderen Seite (einen eintippen, dann Enter drücken) und *Both sides / unclear* —, ebenso die beobachteten Datenordner unter Setup › MCP server, wo auch das Datenverzeichnis der anderen Seite schreibgeschützt steht: ändern Sie es aus einem Fenster auf jener Seite. Solange ein zuvor gespeicherter CLI-Pfad fehlt, steht **Restore** auch neben dem Feld. Eine Grenze, solange zwei Versionen dieser Erweiterung in Gebrauch sind (ein WSL-Remote installiert seine eigene Kopie, die zurückliegen kann): eine ältere Kopie liest nur den einen gemeinsamen Pfad — den, den die zuletzt speichernde Seite dort hinterlassen hat —, und wenn sie speichert, geht der eigene Pfad der anderen Seite verloren; diese Seite sucht ihr CLI dann über PATH, bis Sie ihn neu setzen. Ein Fenster dieser Version sagt das dann einmal, nennt den zuvor gespeicherten Wert und bietet **Restore** an, um ihn zurückzuholen — von sich aus stellt es nichts wieder her. Aktualisieren Sie die Erweiterung auf beiden Seiten.

## whatCanGoWrong

Eine halb geschriebene Datei lässt die letzte funktionierende Konfiguration stehen. Ein zerrissener Lesevorgang mit leerer Herstellerliste hätte jeden Reviewer scheitern lassen und wäre von einem Panel gemeldet worden, das mit sich selbst einig ist.
