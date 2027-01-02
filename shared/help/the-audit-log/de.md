<!-- en: cd1fc0bcff55 -->
<!-- words: Protokoll, Protokolldatei, Logdatei, Log, debug, Fehlersuche, warum fehlgeschlagen, Diagnose, Befehlszeile eines Prüfers, COAI_LOG_LEVEL, logs -->
# Die Protokolldateien des Servers

## whatItIs

Der MCP-Server schreibt auf, was er tut: eine Textdatei für jeden Start. Die Dateien zeigen jede Runde Schritt für Schritt und den vollständigen Grund, wenn ein Prüfer ausgefallen ist.

![file] Zeichnung: ein paar Zeilen aus einer solchen Datei. Namen und Zahlen sind erfunden.

## why

Eine Runde nennt ihr Ergebnis in einem Satz. Wenn Sie wissen möchten, warum ein Prüfer ausgefallen ist oder warum eine Runde so lange gedauert hat, reicht ein Satz nicht.

## setup

Nichts. Die Dateien liegen im Ordner `logs` des Datenordners, mit einem eigenen Ordner für jeden Tag:

- `logs/2027-01-14/coai-mcp-09-42-07-4127.log`

Im Namen stehen die Uhrzeit des Starts und die Nummer des Prozesses. Die Zeiten im Namen und in der Datei sind in UTC. Haben Sie keinen Datenordner gewählt, ist er unter Windows `%LOCALAPPDATA%\coai-mcp` und sonst `~/.local/share/coai-mcp`. Hat diese Umgebung (Windows oder WSL) im Datenordner einen Namen, liegt `logs` im Ordner dieser Umgebung.

Damit mehr oder weniger aufgeschrieben wird, tragen Sie `COAI_LOG_LEVEL` in den Eintrag `coai` Ihres KI-Clients ein und starten den Client neu. Möglich sind die Wörter `verbose`, `debug`, `information`, `warning` und `error`. Wenn Sie nichts wählen, gilt `information`. Mit `error` sehen Sie nicht, warum ein Prüfer ausgefallen ist: Diese Zeile ist eine Warnung (`warning`).

## usage

Öffnen Sie die neueste Datei in einem beliebigen Editor, und suchen Sie nach `FAILED`. Diese Zeilen gibt es:

- **opening**: welche Prüfer gestartet wurden, in welchem Ordner und wie lange sie brauchen dürfen.
- **left out** (ausgelassen): ein Prüfer, der eingeschaltet ist, aber nicht gefragt werden konnte, und warum.
- **started** (gestartet) und **answered** (geantwortet): für jeden Prüfer, mit der Zeit, der Zahl der Befunde, den Token und den Kosten.
- **FAILED** (fehlgeschlagen): mit dem vollständigen Grund.
- Das Urteil der Runde mit ihren Summen und danach eine Zeile für jeden Befund.

Mit `debug` zeigt die Datei auch, welches Programm coai für jeden Prüfer gestartet hat und mit welchen Argumenten. Aufträge und Sicherungen schreiben eigene Dateien in dieselben Ordner.

Sie müssen ein Protokoll nicht allein lesen: Geben Sie Ihrer KI den Pfad der Datei, und fragen Sie, was schiefgegangen ist.

## whatCanGoWrong

**Der Ordner wird immer größer.** coai entfernt alte Protokolldateien nie. Die Ordner früherer Tage dürfen Sie selbst löschen.

**Für heute gibt es keine Datei.** Ihr KI-Client hat den Server heute nicht gestartet, oder er schreibt in einen anderen Datenordner. Sehen Sie unter **Setup**, **MCP server** nach.

**Sie möchten jemandem ein Protokoll schicken.** Lesen Sie es vorher. Darin stehen die Namen Ihrer Ordner und Repositorys, und mit `debug` noch mehr.
