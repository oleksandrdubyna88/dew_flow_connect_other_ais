<!-- en: ac8ea5826b76 -->
<!-- words: Snippet, Textbaustein, AGENTS.md, CLAUDE.md, GEMINI.md, Anweisungen, Regeln, Konventionen, git-URL, beibringen, sagen, einfügen, veraltet, Gates, snippet, conventions -->
# Als Nächstes: Ihrer KI sagen, dass sie die Gates benutzen soll

## whatItIs

Das coai-Snippet ist ein kurzer Text für die Datei `AGENTS.md` Ihres Repositorys. Er sagt der KI, die dort arbeitet, dass sie ihre Arbeit von coai prüfen lassen soll.

![snippet] Zeichnung: das Snippet in der `AGENTS.md` eines Repositorys.

Darin steht:

- Die Arbeit geht in dieser Reihenfolge durch die Gates, also die Kontrollpunkte: Plan, Code, Tests, dann der Pull Request. Die Prüfung durch coai kommt zur eigenen Prüfung der KI hinzu.
- Ist das Ergebnis einer Aufgabe ein Dokument, schickt die KI dieses Dokument an `review_document`. Ein fertiges Feature wird vor dem Release einmal als Ganzes geprüft, mit `review_feature`. Welche der Server überspringt, bestimmt die Einstellung unter **Feature stage**.
- Jeder Plan sagt, ob er die Oberfläche oder die Architektur ändert. Ein Ja öffnet das Design-Gate oder das Architektur-Gate: Die KI zeichnet zwei oder drei Varianten, und eine wird gewählt, bevor der Code geschrieben wird.
- An festen Stellen holt sich die KI mit `cons` Rat bei einem anderen Modell: vor einem Plan, wenn er geschrieben ist, vor Zeichnungen und vor manuellen Tests.
- Was kein Programm prüfen kann, legt die KI Ihnen als manuelle Tests vor. Solange ein Test offen ist, der vor die Veröffentlichung gehört, führt sie nichts zusammen (Merge).
- Bevor die KI Ihnen eine Frage stellt, fragt sie andere Modelle, mit `cons` oder `consask`. Oft wissen diese schon die Antwort.
- Einmal pro Aufgabe liest die KI Ihre gemeinsamen Konventionen.
- Am Ende nennt sie jedes Urteil, alles, was nicht geprüft wurde, und die Befunde, die sie abgelehnt hat, mit dem Grund.

## why

Eine KI, die die Werkzeuge hat, benutzt sie nicht immer. Das Snippet ist die Anweisung dazu. Es bleibt im Repository und wirkt darum für alle, die dort arbeiten.

## setup

- Führen Sie **ConnectOtherAIs: Copy the coai snippet (v25)** (Snippet kopieren) aus. Den Befehl gibt es auch im Menü `⋯` der ConnectOtherAIs-Seitenleiste.
- Fügen Sie den Text in `AGENTS.md` im obersten Ordner des Repositorys ein.
- Claude Code liest `CLAUDE.md`. Schreiben Sie die Zeile `@AGENTS.md` in diese Datei. Codex liest `AGENTS.md` von selbst. Bei einem anderen Werkzeug nehmen Sie die Datei, die es liest, zum Beispiel `GEMINI.md`.
- Committen Sie beide Dateien.

**Gemeinsame Konventionen.** Das sind Regeln für alle Ihre Projekte. Sie liegen zusammen in einem git-Repository. Wo es liegt, steht in **Conventions git URL** (git-URL der Konventionen) unter **Settings › Reviews › The gate** (in den Einstellungen). Möglich sind eine git-URL, der volle Pfad eines lokalen Ordners oder `off` (aus). Der Standard ist ein öffentliches Repository. Ein eigenes Repository braucht einen Branch `main` mit den Regeln in `.md`-Dateien.

Das Snippet nennt diese URL. Die Standard-URL kommt ohne Rückfrage hinein. Bei einer anderen URL fragt coai vorher, denn alle, die Ihr Repository lesen, werden sie sehen. Ein lokaler Ordner, `off` oder eine URL mit einem Benutzernamen oder Passwort darin wird nie in das Snippet geschrieben.

## usage

Geben Sie Ihrer KI eine Aufgabe wie gewohnt. Sie öffnet eine Sitzung, schickt ihren Plan, beantwortet die Befunde, schreibt den Code und schickt auch den. Verfolgen können Sie das mit **Show review rounds** (Prüfrunden anzeigen), dem Knopf `☰` oben in der coai-Seitenleiste.

coai hat in seinem Datenordner eine eigene Kopie der Konventionen. Beim Start des Servers sieht es nach, ob es eine neue Fassung gibt. Vor einer Runde sieht es wieder nach, wenn das letzte Mal eine Stunde her ist. Die KI findet die Kopie mit dem Werkzeug `conventions`, das auch ohne Netz funktioniert. Die Prüfer bekommen dieselben Regeln.

**Das Snippet aktuell halten.** Der Text in Ihrem Repository ändert sich nicht von selbst. Öffnen Sie das Repository in VS Code, und sehen Sie unter **Setup › MCP server** nach. Die Seite sieht sich die üblichen Anweisungsdateien im ersten Ordner Ihres Arbeitsbereichs an und nennt jede, deren Snippet alt ist. Sie sagt auch, wenn in `CLAUDE.md` die Zeile `@AGENTS.md` fehlt.

![stale] Die Zeile über ein altes Snippet und der Knopf, der es ersetzt.

Klicken Sie auf **Update the snippet** (Snippet aktualisieren), oder führen Sie **ConnectOtherAIs: Update the coai snippet in this workspace** (Snippet in diesem Projekt aktualisieren) aus. Ersetzt wird nur der Block zwischen seinen beiden Markierungen. Die Datei ist dann geändert, aber nicht gespeichert: Sehen Sie sich die Änderung an, und speichern Sie sie dann.

## whatCanGoWrong

**Die KI benutzt die Gates nicht.** Erzwingen lässt es sich nicht. Sehen Sie nach, ob das Snippet im Repository ist, ob in `CLAUDE.md` die Zeile `@AGENTS.md` steht und ob die KI die Werkzeuge von coai anzeigt. Beginnen Sie dann ein neues Gespräch.

**Das Snippet ist alt, aber es gibt keinen Knopf.** Ein Snippet von vor Version 21 hat keine Markierung am Ende. Kopieren Sie das neue, und ersetzen Sie den ganzen alten Block von Hand.

**Die Seite sagt, dass das Snippet neuer ist als diese Version.** Jemand hat es mit einer neueren Erweiterung aktualisiert. Behalten Sie den Text, und aktualisieren Sie Ihre Erweiterung.

**Die Seite sagt, dass das Snippet eine andere Quelle für die Konventionen nennt.** Sie weicht von Ihrer **Conventions git URL** ab. Klicken Sie auf **Update the snippet**, wenn Ihre die richtige ist. Andere im Team haben vielleicht etwas anderes eingestellt, fragen Sie sie also vorher.

**Es gibt noch keine Konventionen.** Beim ersten Start ohne Netz ist keine Kopie da. Das Werkzeug und die Runde sagen das. Klappt ein späteres Nachsehen nicht, behält coai die alte Kopie und sagt, wie alt sie ist. Bei einem privaten Repository muss `git` auf diesem Rechner es lesen können, ohne nach einem Passwort zu fragen.

**Sie haben `off` oder einen lokalen Ordner gewählt, und das Snippet nennt noch die alte URL.** Darauf weist coai nicht hin. Kopieren Sie das Snippet noch einmal, und ersetzen Sie den alten Block von Hand.
