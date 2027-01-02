<!-- en: c95555251da1 -->
# Und: Ihrer KI sagen, das Gate zu benutzen

## whatItIs

Das ⋯-Menü der ConnectOtherAIs-Seitenleiste → **Copy the coai snippet** liefert einen kurzen Block für die `AGENTS.md` des Repositorys, das Sie reviewen lassen wollen. Er sagt der KI, die dort arbeitet, dass ihre Arbeit durch die Gates geht — Plan, dann Code, dann Tests, dann der Pull Request; ein Dokument, das selbst das Ergebnis ist, geht an `review_document`, ein Plan aus drei oder mehr Epics einmal an `review_feature` —, was Sie immer gefragt werden und was zu berichten ist. Eine Zeile verweist auf die gemeinsamen Konventionen: einmal pro Aufgabe ruft die KI das coai-Werkzeug `conventions` auf, liest die lokale Kopie, die es nennt, und wendet die Regeln an, die zum Projekt passen; die eigenen Anweisungsdateien des Repositorys haben Vorrang.

## why

Ein Assistent mit Werkzeugen, aber ohne Anweisung, kommt nicht von selbst darauf, eine Review-Sitzung zu öffnen oder gemeinsame Regeln zu lesen. Dieser Block IST die Anweisung, und er lebt im Repository statt in dieser Erweiterung, weil er eine Eigenschaft des Projekts ist, nicht Ihres Editors. Wie jedes Werkzeug aufgerufen wird, steht in den Anweisungen des Servers und in den Werkzeugbeschreibungen, deshalb bleibt der Block wenige Zeilen lang.

## setup

Kopieren, in die `AGENTS.md` jenes Repositorys einfügen und committen. Codex liest diese Datei selbst; Claude Code liest sie über eine Zeile `@AGENTS.md` in der `CLAUDE.md`. Die Konventions-URL darin ist Ihre Einstellung **Conventions git URL** (Settings › Reviews › The gate): das öffentliche Standard-Repository kommt ohne Rückfrage hinein, eine andere URL erst, wenn Sie zustimmen, dass sie committet und von allen gelesen wird, die dort arbeiten, und ein lokaler Ordner oder `off` nie — ein Pfad auf Ihrem Rechner gehört nicht in ein Repository.

## usage

Danach öffnet der Assistent eine Sitzung, schickt den Plan, arbeitet die Befunde ab, implementiert, schickt das Diff und arbeitet erneut ab. Sie sehen es unter **Show review rounds**.

Die Konventionen sind nicht gepinnt. coai hält eine Kopie des neuesten `main` der Quelle in seinem Datenordner und frischt sie auf (beim Start und vor einer Runde, wenn der letzte Versuch eine Stunde alt ist); `coai-mcp --conventions-path` gibt aus, wo sie liegt. Reviewer bekommen sie einmal pro Inhaltsrevision: ein CLI-Reviewer, der Dateien lesen kann, einen einzeiligen Verweis auf eine eingefrorene Kopie, ein API-, lokaler oder Team-Server-Reviewer den Text, und eine Runde sagt, wenn sich die Konventionen seit der letzten geändert haben.

## whatCanGoWrong

Nichts erzwingt diesen Block. Der Assistent kann ihn ignorieren, und das Gate kann sich nicht selbst aufrufen. Was es KANN: sich weigern, Code zu reviewen, bevor ein Plan durch ist — und das tut es.

**Ein eingefügter Block veraltet still**, weil er in jemandes Repository lebt und diese Erweiterung weiterzieht. Der Tab **Setup › MCP server** in den Settings liest jede Anweisungsdatei, die einen enthält, und nennt jede, die zurückliegt — oder NEUER als dieser Build ist; dann ist es dieser Build, der ein Update braucht. Ab v21 hat der Block eine schließende Markierung, deshalb ersetzt **Update the snippet** dort genau diesen Block an Ort und Stelle, in jeder Datei, die einen enthält, als eine Änderung, die Sie prüfen und speichern. Ein älterer Block hat keine schließende Markierung: kopieren Sie ihn neu und ersetzen Sie den ganzen alten coai-Block. Der Tab sagt auch, wenn der `CLAUDE.md` die Zeile `@AGENTS.md` fehlt und wenn der Block eine andere Konventionsquelle nennt als Ihre Einstellung.

Ohne Kopie — erster Start ohne Netz, eine unerreichbare Quelle — sagen das Werkzeug `conventions` und die Runde es, statt zu schweigen; ein fehlgeschlagenes Auffrischen behält die vorige Kopie und nennt ihr Alter.
