<!-- en: 81548de5d564 -->
<!-- words: tmux, Sitzung, gespeicherte Sitzung, Terminal, fortsetzen, verbinden, wieder verbinden, ssh, Server, wsl, creds, Neustart, neu starten, weitermachen, Gespräch, Arbeitsbereich, Start, leeres Fenster, saved sessions, resume, attach -->
# Gespeicherte Sitzungen: Ihre Claude-Code-Sitzungen, einen Klick entfernt

## whatItIs

Eine Liste Ihrer Claude-Code-Sitzungen, die in `tmux` laufen, auf diesem PC, in WSL oder auf einem Server. Ein Klick öffnet eine Sitzung wieder in einem Terminal, auch nachdem Sie VS Code oder den PC neu gestartet haben.

Die Liste ist die Ansicht **Saved sessions** (gespeicherte Sitzungen) in der ConnectOtherAIs-Seitenleiste. Am Anfang ist die Ansicht zugeklappt: Klicken Sie auf ihren Titel, um sie zu öffnen. Die Sitzungen sind nach Rechner geordnet und dann nach dem Benutzer auf diesem Rechner.

![tree] Zeichnung: die Ansicht Saved sessions. Die erste Zeile ist der Arbeitsbereich, der sich von selbst öffnet. Eine ausgeschlossene Sitzung hat ein graues Symbol.

Zwei Begriffe auf dieser Seite:

- Eine **tmux-Sitzung** ist ein Terminal, das auf dem Rechner selbst läuft. Es bleibt bestehen, auch wenn Sie VS Code schließen oder die Verbindung verlieren.
- **CredsForDevs** ist eine eigene VS-Code-Erweiterung, die Ihre Server und deren Passwörter verwaltet. coai bittet sie, die Verbindung zu öffnen, und sieht das Passwort nie.

## why

Sie arbeiten mit mehreren Claude-Sitzungen, einige davon auf Servern. Nach einem Neustart müssten Sie jeden Rechner suchen, sich verbinden und sich erinnern, welches Gespräch dort lief. Hier ist jede Sitzung eine Zeile mit einem Knopf.

## setup

- **Eine Sitzung in WSL oder auf diesem PC** braucht dort `tmux` und Claude Code und sonst nichts.
- **Eine Sitzung auf einem Server** braucht die Erweiterung CredsForDevs. Führen Sie dort einmal **Install the MCP Server…** (MCP-Server installieren) aus, entsperren Sie den Tresor, und erlauben Sie Agenten, den Eintrag dieses Hosts zu benutzen. Der Server braucht `tmux` und Claude Code.

**Eine neue Sitzung.** Klicken Sie im Titel der Ansicht auf **+**, oder führen Sie in der Befehlspalette **New saved session...** (neue gespeicherte Sitzung) aus.

- Wählen Sie, wo sie läuft: lokal oder auf einem Host aus creds.
- Bei einem lokalen Ziel wählen Sie **New tmux session…** (neue tmux-Sitzung) oder eine Sitzung, die schon läuft, um sie in die Liste aufzunehmen. Beim Aufnehmen wird nichts gestartet.
- Geben Sie der Sitzung einen Namen: Buchstaben, Ziffern, `_` und `-`, höchstens 64 Zeichen, das erste ein Buchstabe oder eine Ziffer.
- Fügen Sie die ID einer früheren Claude-Sitzung ein, oder lassen Sie das Feld für eine neue leer.

creds bittet Sie vielleicht, die Verbindung zu erlauben. Eine neue Sitzung bekommt ihre Zeile, wenn ihr Terminal 15 Sekunden lang offen geblieben ist.

**Der Arbeitsbereich, der wiederkommt.** Die Terminals lokaler Sitzungen gehören zu einem VS-Code-Arbeitsbereich. War der PC aus, startet VS Code manchmal mit einem leeren Fenster ohne sie. Klicken Sie auf die erste Zeile, **When VS Code starts** (wenn VS Code startet), oder führen Sie **Choose the workspace that comes back when VS Code starts** (Arbeitsbereich wählen, der wiederkommt) aus. Wählen Sie einen Arbeitsbereich aus der Liste oder **Browse for a folder…** (Ordner suchen), **Browse for a workspace file…** (Arbeitsbereichsdatei suchen) oder **Nothing** (nichts). coai öffnet ihn einmal beim Start von VS Code, wenn das erste Fenster leer ist. Ist in diesem Fenster schon eine Datei oder ein Terminal von Ihnen offen, öffnet sich der Arbeitsbereich in einem neuen Fenster.

## usage

Gehen Sie mit der Maus über eine Zeile, um ihre Knöpfe zu sehen.

![resume] Zeichnung: eine Sitzung fortsetzen. Klicken Sie in ihrer Zeile auf Resume, dann öffnet sich ein Terminal, und das Gespräch geht weiter.

- **Attach to the saved session** (mit der Sitzung verbinden) öffnet ihr Terminal. Läuft die `tmux`-Sitzung nicht mehr, wird eine neue mit demselben Namen angelegt.
- **Resume the Claude session** (Claude-Sitzung fortsetzen) öffnet ebenfalls das Terminal. Läuft die `tmux`-Sitzung noch, werden Sie nur mit ihr verbunden. Wenn nicht, macht eine neue mit Ihrem früheren Claude-Gespräch weiter. Weiß coai nicht, welches Gespräch das war, sagt es das.
- **Resume the sessions under this row** (alle Sitzungen unter dieser Zeile fortsetzen) steht in der Zeile jedes Rechners und jedes Benutzers. Damit werden sie nacheinander fortgesetzt, und Sie können das abbrechen. Sitzungen, die hier offen oder ausgeschlossen sind, werden übersprungen.
- **Exclude from resume all** (vom gemeinsamen Fortsetzen ausschließen) sorgt dafür, dass dieser Knopf die Sitzung überspringt. **Include in resume all** nimmt sie wieder mit auf. Resume in ihrer eigenen Zeile funktioniert immer.

Klicken Sie mit der rechten Maustaste auf eine Sitzung, dann gibt es zwei weitere Befehle:

- **End the tmux session** (tmux-Sitzung beenden) beendet jedes Programm darin, auch Claude Code. Nicht gespeicherte Arbeit geht verloren. Die Zeile bleibt.
- **Remove the session** (Sitzung entfernen) beendet die `tmux`-Sitzung und entfernt die Zeile.

Beide fragen Sie vorher. coai löscht nie einen Eintrag in creds: Eine Sitzung, die in creds gespeichert ist, bleibt in der Liste und läuft weiter, bis Sie sie in creds entfernen. Erreicht coai den Rechner nicht, bietet es **Remove from coai only** (nur aus coai entfernen) an: Die Zeile verschwindet, und die `tmux`-Sitzung läuft weiter.

**Refresh the saved sessions** (Liste aktualisieren) im Titel der Ansicht liest die Liste neu aus creds. Steht in einer Zeile, dass sie in creds auf Ihre Antwort wartet, beantworten Sie dort den Dialog, oder klicken Sie in dieser Zeile auf **Cancel the wait for creds** (nicht länger warten).

**Geht die Verbindung zu einem Server verloren**, verbindet coai die Sitzung von selbst wieder, bis zu 10-mal. Nach dem Neuladen des Fensters oder einem Neustart von VS Code verbindet es die Server-Sitzungen, die in diesem Fenster offen waren. Die lokalen Terminals bringt VS Code selbst zurück.

## whatCanGoWrong

**Eine Sitzung ist nicht in der Liste.** Dort stehen nur Sitzungen, die in creds gespeichert sind, und solche, die hier angelegt oder aufgenommen wurden. Eine lokale nehmen Sie mit **+** auf. Bei einem Server klicken Sie auf **+**, wählen den Host und geben den Namen der laufenden Sitzung ein: Sie werden dann mit ihr verbunden.

**„Nothing is opened to agents in creds yet“ (in creds ist für Agenten noch nichts freigegeben).** Geben Sie in creds den Eintrag des Hosts für Agenten frei, und aktualisieren Sie dann die Ansicht.

**„The creds MCP was not found“ (das MCP-Programm von creds fehlt).** Installieren Sie die Erweiterung CredsForDevs, führen Sie dort **Install the MCP Server…** aus, und aktualisieren Sie dann die Ansicht. Lokale Sitzungen funktionieren auch ohne.

**„host not found on this machine“ (Host auf diesem Rechner nicht gefunden).** VS Code überträgt die Liste zusammen mit Ihren Einstellungen auf Ihre anderen PCs. Darum kann sie einen Host zeigen, den dieser PC nicht hat. Öffnen Sie diesen Host in creds, oder entfernen Sie die Zeile. Bei einer WSL-Sitzung erscheint das im Fenster einer anderen Distribution: Öffnen Sie sie aus einem Fenster unter Windows.

**Resume meldet, dass keine ID einer Claude-Sitzung gefunden wurde.** coai weiß nicht, welches Gespräch dort lief, darum hat es die Sitzung ohne Gespräch geöffnet. Schließen Sie Claude, falls es dort läuft, führen Sie im Terminal `claude --resume` aus, und wählen Sie das Gespräch.

**Die Sitzung endete mit einem Exit-Code.** Das war ein Fehler und keine verlorene Verbindung, darum verbindet coai sie nicht von selbst wieder. Die Meldung nennt die Ursache, zum Beispiel dass `claude` oder `tmux` dort nicht installiert ist.

**Der Arbeitsbereich wurde nicht geöffnet.** Das Laufwerk ist nicht angeschlossen, oder der Ordner wurde verschoben. Ihre Auswahl bleibt: Klicken Sie auf **Choose another** (anderen wählen). Ein Arbeitsbereich auf einem Server oder in einem Container lässt sich nicht wählen. Hat VS Code von selbst ein Fenster mit einem Ordner geöffnet, öffnet coai nichts.
