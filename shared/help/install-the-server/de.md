<!-- en: 20d5bc4cf0be -->
<!-- words: installieren, Installation, einrichten, Server, MCP-Server, coai-mcp, Programm, Konfigurationsblock, mcpServers, eintragen, registrieren, claude.json, config.toml, aktualisieren, Update, Version, deinstallieren, entfernen, neu starten, install, setup, register, restart, Exit-Code -->
# Hier anfangen: den MCP-Server installieren

## whatItIs

Die Prüfungen erledigt `coai-mcp`, ein kleines Programm, das Ihr KI-Assistent startet und mit dem er spricht. Diese Erweiterung ist die Oberfläche dazu. Solange `coai-mcp` nicht installiert ist, wird nichts geprüft.

coai besteht aus zwei Teilen mit je eigener Version: dieser Erweiterung und `coai-mcp`. Die Erweiterung wird von VS Code aktualisiert, `coai-mcp` mit einem Knopf in dieser Erweiterung.

## why

Eine Prüfung dauert Minuten, startet die Werkzeuge anderer Anbieter und darf nicht abbrechen, wenn Sie das Fenster schließen. Darum läuft sie in einem eigenen Programm.

## setup

**Installieren.** Öffnen Sie **Settings** (die Einstellungen), das Zahnrad oben in der ConnectOtherAIs-Seitenleiste, und dann **Setup › MCP server**. Klicken Sie auf **Install coai-mcp** (coai-mcp installieren). Der Befehl **ConnectOtherAIs: Install the MCP server…** macht dasselbe; Sie finden ihn auch im Menü `⋯` der Seitenleiste.

![menu] Zeichnung: das Menü ⋯ der ConnectOtherAIs-Seitenleiste.

Beim ersten Mal fragt coai, wo es seine Daten ablegen soll. Der Standardordner ist eine gute Wahl. Der Download wird mit der veröffentlichten Prüfsumme verglichen. Die Datei kommt in den eigenen Speicher der Erweiterung, nicht in Ihren `PATH`.

**Eintragen.** coai trägt `coai-mcp` von selbst in die KI-Clients ein, die es auf diesem Rechner findet. Das geschieht einmal in jedem VS-Code-Fenster, wenn Sie dort zum ersten Mal die coai-Seitenleiste öffnen oder einen Befehl von coai ausführen, und noch einmal nach einer Installation oder einem Update.

- Claude Code: der Eintrag `coai` in `~/.claude.json`, für alle Ihre Projekte. coai fügt auch einen Hook hinzu, damit andere Modelle eine Frage von Claude Code beantworten können, bevor sie bei Ihnen ankommt. Unter Linux, WSL und macOS kommt die coai-Leiste dazu, eine kleine Statusanzeige in Claude Code.
- Codex: der Eintrag `coai` in `~/.codex/config.toml`.
- In Antigravity und andere Clients schreibt coai nichts. Tragen Sie es dort von Hand ein.

Andere Einträge in diesen Dateien bleiben, wie sie sind. Vor jeder Änderung wird eine Kopie der Datei gemacht.

**Den KI-Client neu starten.** Er liest seine Liste der Server nur beim Start.

**Von Hand eintragen.** Nach einer Installation liegt ein Konfigurationsblock in Ihrer Zwischenablage. **ConnectOtherAIs: Copy the MCP config block** (Konfigurationsblock kopieren) kopiert ihn noch einmal. Fügen Sie ihn einmal in die Konfigurationsdatei Ihres Clients ein. In die `.mcp.json` eines Projekts passt er so, wie er ist. In `.vscode/mcp.json` muss der äußere Name `servers` heißen, nicht `mcpServers`.

## usage

**Setup › MCP server** zeigt, welche Version installiert und welche veröffentlicht ist. Gibt es eine neuere, erscheint der Knopf **Update coai-mcp** (coai-mcp aktualisieren). coai sucht höchstens alle halbe Stunde nach einer neuen Version; **Check again** (noch einmal nachsehen) sucht sofort. Wenn Sie coai in einem Fenster zum ersten Mal benutzen und es eine neuere Version gibt, bietet auch eine Meldung **Install it** (installieren) an.

![server] Eine neuere Version ist veröffentlicht: Der Knopf installiert sie.

Die Tabelle **MCP clients** auf derselben Seite zeigt, wo `coai` eingetragen ist. Sie berücksichtigt Claude Code für diesen Rechner, Claude Code für dieses Projekt und VS Code für dieses Projekt. Claude Code kann einen Eintrag für ein einzelnes Projekt an zwei Stellen haben: in der `.mcp.json` des Projekts und unter `projects` in `~/.claude.json`. Auch Codex wird eingetragen, steht aber nicht in der Tabelle.

![clients] Die Tabelle der Clients. Die erste Zeile warnt vor einem Eintrag für ein einzelnes Projekt in `~/.claude.json`.

Starten Sie nach einem Update den KI-Client neu. Bis dahin arbeitet er mit der alten Version.

**Im Terminal.** Das Programm kann die Eintragung auch selbst anzeigen und rückgängig machen. Schreiben Sie in diesen Befehlen statt `coai-mcp` den vollen Pfad des Programms. Er steht im Konfigurationsblock hinter `command`. Nehmen Sie ein normales Terminal, keines in Claude Code.

- `coai-mcp --setup-clients --dry-run` zeigt, was sich ändern würde, und ändert nichts.
- `coai-mcp --setup-clients --remove` nimmt die Einträge von coai heraus. Die Erweiterung trägt sie wieder ein, sobald Sie coai in einem neuen Fenster benutzen. Wenn Sie die Einträge ganz loswerden möchten, deinstallieren Sie zuerst die Erweiterung.
- `coai-mcp --setup-clients --restore latest` stellt die Einträge so wieder her, wie sie vor der letzten Änderung waren. Ein Eintrag, der seitdem geändert wurde, bleibt unberührt.

Windows und WSL sind zwei Umgebungen auf einem PC. Jede hat ihr eigenes `coai-mcp`: Installieren Sie es in einem Fenster jeder Umgebung, die Sie benutzen.

## whatCanGoWrong

**Der Assistent zeigt die Werkzeuge von coai nicht an.** Starten Sie ihn neu. Hilft das nicht, sehen Sie in der Tabelle **MCP clients** nach. Ein Eintrag für ein einzelnes Projekt hat Vorrang vor dem Eintrag für den Rechner. Nennt er einen alten Pfad, korrigieren oder löschen Sie ihn, in `.mcp.json` oder unter `projects` in `~/.claude.json`.

**Eine Meldung sagt, dass coai-mcp einen KI-Client nicht einrichten konnte.** Sie nennt den Client und den Grund. Beheben Sie die Ursache, laden Sie dann das Fenster neu, und öffnen Sie die coai-Seitenleiste: coai versucht es noch einmal.

**Das Update meldet, dass die Datei in Benutzung ist.** Unter Windows hält ein laufender KI-Client `coai-mcp` geöffnet. Beenden Sie den Client, und klicken Sie noch einmal auf den Knopf.

**Die Installation ist fertig, aber kein Konfigurationsblock wurde kopiert.** Der Datenordner konnte nicht gespeichert werden. Führen Sie **ConnectOtherAIs: Change where your data lives** (anderen Datenordner wählen) aus, wählen Sie einen Ordner, und kopieren Sie dann den Block.

**Die Seite meldet, dass die veröffentlichte Version nicht gelesen werden konnte.** GitHub hat nicht geantwortet. Eine installierte Version arbeitet weiter. Ist noch keine installiert, erscheint der Knopf zum Installieren erst, wenn GitHub antwortet. Klicken Sie später auf **Check again**.

**Die Seite meldet, dass coai-mcp keine Angaben zu seinen Prüfern liefern konnte.** Dann kann keine Karte unter **Models** sagen, ob ihr Modell laufen würde. Meistens hilft ein Update.

**Für dieses System gibt es keine Version.** Es gibt Versionen für Windows, Linux und macOS, jeweils für `x64` und `arm64`. Auf jedem anderen System bricht die Installation ab und sagt das auch.
