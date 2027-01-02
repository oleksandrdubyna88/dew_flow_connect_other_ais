<!-- en: 54a39f2d631f -->
<!-- words: Leiste, Band, Zeile, Statuszeile, Streifen, Claude Code, Mod, Plugin, Phrasen, Textbausteine, Knöpfe, über der Eingabe, ausschalten, abschalten, COAI_BAND, setup-clients, Fehler, Terminal, coai band -->
# Die coai-Leiste in Claude Code

## whatItIs

Ein paar Zeilen von coai direkt über der Eingabe von Claude Code: Ihre Textbausteine als Knöpfe, die Fragen, die andere Modelle gerade beantworten, und was in letzter Zeit schiefgegangen ist.

![band] Zeichnung: die Leiste über der Eingabe. Claude Code zeichnet sie im Terminal.

- **Textbausteine**: Ein Knopf zeigt den Anfang des Textes. Ein Klick setzt den ganzen Text in das Eingabefeld. Abgeschickt wird nichts: Enter drücken Sie selbst.
- **Fehler** des coai-Servers aus den letzten 24 Stunden, in Rot.
- **Beratungen** mit `cons` und `consask`, die noch nicht fertig sind. Eine Zeile zeigt den Ordner und den Branch. Bei `cons` zeigt sie auch das Modell, und jedes Modell hat eine eigene Zeile.

Gibt es nichts zu zeigen, ist auch keine Leiste da.

## why

Sie sehen, dass ein anderes Modell noch nachdenkt, ohne das Terminal zu verlassen. Und ein Textbaustein, den Sie viele Male am Tag brauchen, ist einen Klick entfernt.

## setup

Nichts, wenn der coai-Server installiert ist. Die Erweiterung richtet die Leiste von selbst ein, wenn Sie nach einem Start von VS Code zum ersten Mal die coai-Seitenleiste öffnen oder einen Befehl von coai ausführen. Beginnen Sie danach eine neue Claude-Code-Sitzung.

Die Leiste ist ein Mod, eine kleine Ergänzung für Claude Code. Sie funktioniert unter Linux und in WSL. Direkt unter Windows wird sie nicht installiert.

Die Textbausteine kommen aus dem Abschnitt **Phrases** der coai-Seitenleiste. Klicken Sie dort auf **Edit phrases…** (Textbausteine bearbeiten), um sie zu ändern. Textbausteine, die nur in den Einstellungen eines einzelnen Projekts stehen, werden nicht gezeigt. Die Leiste zeigt bis zu 30 Textbausteine; einen mit mehr als 2000 Zeichen lässt sie aus.

Ohne die Erweiterung macht der Befehl `coai-mcp --setup-clients` dasselbe. `coai-mcp` ist der coai-Server. Er ist nicht im `PATH` Ihres Terminals: Schreiben Sie seinen vollen Pfad. Der steht in den Einstellungen Ihrer KI beim Eintrag `coai` hinter `command`.

## usage

Es ist nichts zu tun. Die Leiste fragt coai alle 5 Sekunden und ändert sich von selbst. Bei vielen Zeilen zeigt sie die ersten und dann zum Beispiel `+3 more` (3 weitere).

**Um sie für eine Sitzung auszuschalten**, starten Sie Claude Code mit der Umgebungsvariablen `COAI_BAND=0`:

`COAI_BAND=0 claude`

Damit sie immer aus bleibt, schreiben Sie `export COAI_BAND=0` in die Startdatei Ihrer Shell, zum Beispiel `~/.bashrc`.

**Um sie zu entfernen**, führen Sie `coai-mcp --setup-clients --remove` aus. Das nimmt coai auch aus den Einstellungen Ihrer KIs heraus. Nach dem nächsten Start von VS Code trägt die Erweiterung alles wieder ein. Wenn Sie nur die Leiste loswerden möchten, ist also `COAI_BAND=0` der richtige Weg.

## whatCanGoWrong

Wenn die Leiste nichts von coai lesen kann, zeigt sie eine Zeile mit dem Grund und behält, was sie vorher gezeigt hat.

- **„this coai-mcp is too old for the band“** (coai-mcp ist zu alt): Wählen Sie im Menü **…** der coai-Seitenleiste **Install the MCP server…** (MCP-Server installieren).
- **„no coai-mcp path in the mod config“** (der Pfad von coai-mcp fehlt): Führen Sie `coai-mcp --setup-clients` aus, und beginnen Sie eine neue Sitzung.
- **„setsid is missing“** (setsid fehlt): Installieren Sie das Paket `util-linux`.
- **„coai-mcp took longer than 3 s“** (coai-mcp brauchte länger als 3 Sekunden): Der Computer ist beschäftigt. Die Leiste versucht es von selbst noch einmal.

**Es ist gar keine Leiste da.** Vielleicht gibt es nichts zu zeigen. Fügen Sie einen Textbaustein hinzu, dann erscheint sie. Steht `COAI_BAND` auf `0`, nehmen Sie diese Einstellung heraus. Hat die Sitzung schon vor dem Einrichten begonnen, starten Sie eine neue.

**Ein Fehler bleibt stehen, obwohl Sie ihn behoben haben.** Er verschwindet 24 Stunden, nachdem er passiert ist. Die Leiste hat keinen Knopf, um ihn zu schließen.
