<!-- en: 6427c117eecd -->
# Der Workspace, der beim Start von VS Code zurückkommt

## whatItIs

Die erste Zeile von **Saved sessions**, *When VS Code starts: …*, nennt den Ordner oder Workspace, den coai von selbst öffnet, wenn VS Code mit einem leeren Fenster startet. Solange Sie nichts wählen, öffnet sich nichts.

## why

Nach dem Einschalten des PCs kann VS Code mit einem leeren Fenster starten. Die Terminals Ihrer Sitzungen in WSL und auf diesem Computer gehören zum Workspace und kommen deshalb nur mit ihm zurück.

## setup

Drücken Sie auf die Zeile (oder führen Sie **Choose the workspace that comes back when VS Code starts** in der Befehlspalette aus). Die Liste enthält die Workspaces, die in diesem VS Code zuletzt geöffnet waren, in einem Windows-Fenster und in einem WSL-Fenster; mit **Browse for a folder…** und **Browse for a workspace file…** nennen Sie jeden anderen. **Nothing** schaltet es aus. Die Wahl bleibt auf diesem PC. Ein Workspace auf einem SSH-Host oder in einem Container kann nicht gewählt werden.

## usage

Starten Sie VS Code. Ist das erste Fenster leer, öffnet sich der gewählte Workspace darin, einmal. Er öffnet sich in einem neuen Fenster, wenn im leeren etwas von Ihnen ist: eine ungespeicherte Datei, ein anderer Tab als Welcome, ein Terminal oder Sitzungen, die dort offen waren. Ein zweites Fenster, **Close Folder**, **Close Remote**, ein Neuladen und ein neues Fenster, das Sie selbst öffnen, öffnen ihn nie. Bringt VS Code Ihre letzten Fenster selbst zurück und hat das erste einen Ordner, öffnet coai nichts.

## whatCanGoWrong

*… was not opened: … is not there*: Das Laufwerk ist nicht verbunden, oder der Ordner wurde verschoben. Die Wahl bleibt; **Choose another** öffnet die Liste. Bringt VS Code ein leeres Fenster zusammen mit einem WSL- oder SSH-Fenster zurück, kann der Workspace geschlossen bleiben: coai kann das nicht immer von einem Remote-Fenster unterscheiden, das Sie geschlossen haben. Sagt der Tooltip der Zeile, dass coai einen Start dieses VS Code nicht erkennt, öffnet sich nichts von selbst. Die Fragen von VS Code und Claude, ob Sie einem Ordner vertrauen, beantworten Sie.
