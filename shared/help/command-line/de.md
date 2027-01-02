<!-- en: 741327e175f7 -->
<!-- words: Terminal, Befehlszeile, Kommandozeile, coai-mcp, Exit-Code, Rückgabewert, 64, 65, 69, 70, 74, 75, 78, Skript, JSON, Version, Programm, Pfad, Hilfe-Text, command line, exit code -->
# coai-mcp im Terminal und seine Exit-Codes

## whatItIs

`coai-mcp` ist das Programm hinter allem in coai. Ohne Argument gestartet ist es der MCP-Server Ihres KI-Clients; mit einem Argument erledigt es eine Sache, gibt die Antwort aus und endet.

![terminal] Zeichnung: zwei Fragen an das Programm in einem Terminal und der Exit-Code einer dritten.

## why

Die meisten brauchen das nie. Es hilft, wenn etwas nicht funktioniert und Sie oder Ihre KI das Programm direkt fragen möchten, oder wenn ein Skript eine Zahl von coai braucht.

## setup

Um den Pfad des Programms zu finden, öffnen Sie in der Titelleiste der coai-Seitenleiste **⋯** und klicken auf **Copy the MCP config block** (Konfigurationsblock kopieren). Der Pfad steht in dem Block hinter `command`.

Haben Sie einen Datenordner gewählt, enthält der Block auch `COAI_DATA_DIR`, und mit einem Namen für die Umgebung auch `COAI_DATA_SIDE`. Setzen Sie im Terminal zuerst beides. Sonst liest das Programm den Standardordner.

## usage

**Diese Argumente können Sie jederzeit benutzen.** Dabei wird kein Modell aufgerufen, und weder Ihre Einstellungen noch Ihr Verlauf ändern sich:

- `--version` gibt die Version aus.
- `--help` gibt die eingebaute Hilfe mit den Argumenten aus.
- `--features` gibt aus, was diese Version kann.
- `--providers` gibt aus, welche Modelle eingeschaltet sind und welche davon laufen können.
- `--consultants` gibt aus, wer Rat gibt und ob das Programm dazu gefunden wurde.
- `--log --paged` gibt die neuesten Prüfrunden aus.
- `--findings --session <id> --stage <stage> --number <n>` gibt die Befunde einer Runde aus.
- `--round-counts` gibt aus, wie viele Runden in den letzten 5 Stunden, 24 Stunden und 7 Tagen liefen.
- `--gates-json` gibt die Design- und Architektur-Gates aus: alle, die auf eine Auswahl warten, und die zuletzt beendeten.
- `--roles` gibt die Modelle für jede Rolle aus.
- `--prompts-json` gibt alle Prompts aus.
- `--backup-status` gibt den Zustand der Sicherung aus.
- `--trees` gibt die Review-Checkouts aus (Ordner mit dem Stand eines Commits).
- `--validate-work <folder>` prüft die Dateien eines Arbeitsplans.
- `--validate-toolchain <repository>` gibt die Prüfbefehle aus, die ein Coder-Auftrag ausführen würde.
- `--setup-clients --dry-run` gibt aus, was es in Ihre KI-Clients schreiben würde.
- `--migrate-v2` gibt aus, was eine Umstellung des Datenordners tun würde.

**Diese ändern etwas oder kosten Geld.** Führen Sie sie nur aus, wenn Sie das wirklich wollen:

- `--backup` macht eine Sicherung, und `--backup-restore --from <backup> --to <empty folder>` stellt eine wieder her.
- `--setup-clients` ohne `--dry-run` schreibt den Eintrag `coai` in Ihre KI-Clients.
- `--migrate-v2 --apply` führt die Umstellung aus.
- `--check-consultant --caller <claude, codex, gemini or other>` stellt einem echten Modell eine Frage.

Fast jede Antwort ist JSON, damit ein Skript sie lesen kann. Die Erklärungen gehen in die Fehlerausgabe.

## whatCanGoWrong

Wenn das Programm endet, gibt es eine Zahl zurück, den Exit-Code. **0** heißt, dass es geklappt hat. Die anderen sind:

- **1**: Die Prüfung lief, aber das Ergebnis ist negativ. Zum Beispiel hat ein Arbeitsplan Fehler.
- **64**: Diese Version kennt das Argument nicht. Prüfen Sie die Schreibweise, und aktualisieren Sie dann den MCP-Server.
- **65**: Das Argument ist bekannt, aber sein Wert ist falsch.
- **66** und **73**: Eine Eingabedatei ließ sich nicht lesen, oder eine Ausgabe oder Sicherung ließ sich nicht schreiben.
- **69**: Was Sie verlangt haben, ist nicht da oder nicht erreichbar: keine solche Runde, kein Programm gefunden, keine Verbindung.
- **70**: ein Fehler im Programm selbst oder eine Antwort eines Modells, die nicht zu gebrauchen ist.
- **74**: Eine Datei, ein Ordner oder die Datenbank ließ sich nicht lesen oder schreiben. Oft ist der Datenordner nicht da.
- **75**: Jemand anderes arbeitet gerade damit, oder ein Limit ist erreicht. Versuchen Sie es später noch einmal.
- **76**: Die Verbindung brach mitten in einer Antwort ab.
- **77**: Ein Schlüssel oder eine Anmeldung wurde abgelehnt.
- **78**: Etwas ist noch nicht eingerichtet, zum Beispiel der Ordner für die Sicherungen.

**„command not found“ (Befehl nicht gefunden).** Das Programm ist nicht im Suchpfad des Terminals. Schreiben Sie seinen vollen Pfad.

**Das Terminal scheint zu hängen.** Sie haben das Programm ohne Argument gestartet, darum wartet es auf einen KI-Client. Drücken Sie `Ctrl+C` (Strg+C).
