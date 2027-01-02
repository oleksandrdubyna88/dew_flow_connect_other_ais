<!-- en: 2b6b6eef5e15 -->
<!-- words: Prompt, Prompts, Befehle, Text, Anweisungen, System-Prompt, überschreiben, eigener Text, wiederherstellen, Token, Größe, was wird gesendet, Frage an ein Modell, Prompts & Commands -->
# Prompts & Commands: jeder Text, den coai schickt

## whatItIs

Die Texte, die coai an andere Modelle schickt, und die Texte, die es Ihrer eigenen KI gibt, in zwei Listen. Sie können alle lesen und viele der Prompts durch eigene Worte ersetzen.

![page] Der Tab Prompts & Commands der Settings-Seite. Unter der Liste ist ein Prompt geöffnet, und er hat einen eigenen Text.

Unter diesem Artikel stehen die Prompts der eingebauten Prüfer in voller Länge, so wie coai sie mitbringt.

## why

Eine Antwort ist so gut wie ihre Frage. Wenn Sie die Frage lesen können, können Sie die Antwort beurteilen. Übersehen die Prüfer immer wieder, was Ihnen wichtig ist, ändern Sie den Wortlaut.

## setup

Nichts. Öffnen Sie auf der Settings-Seite **Prompts & Commands** (Prompts und Befehle), oder führen Sie in der Befehlspalette **ConnectOtherAIs: CoAI: Prompts and Commands** aus. Die Liste kommt vom installierten MCP-Server.

## usage

Es gibt zwei Listen:

- **Prompts**: was coai an andere Modelle schickt. Auch Ihre Chat-Prompts stehen hier.
- **Commands** (Befehle): was coai Ihrer eigenen KI gibt, zum Beispiel die Beschreibung jedes Werkzeugs. Diese Texte kann man nur lesen.

**Einen Text finden.** Tippen Sie in das Suchfeld, oder klicken Sie auf einen der Knöpfe über der Liste, zum Beispiel **gates** oder **documents**. **overridden** (ersetzt) zeigt nur die Prompts, die Sie geändert haben. Der längste Text steht oben. **Tokens (estimate)** (Token, geschätzt) ist eine grobe Zahl: Vier Byte zählen als ein Token.

**Einen Prompt ändern.**

- Klicken Sie auf seine Zeile. Der Text öffnet sich unter der Liste.
- Bearbeiten Sie ihn, und klicken Sie auf **Save** (speichern). Der Server benutzt ihn ab der nächsten Frage.
- **Cancel** (abbrechen) holt den Text zurück, den der Server jetzt benutzt.
- **Restore** (wiederherstellen) entfernt Ihren Text, und der Text, den coai mitgebracht hat, gilt wieder. Wenn Sie einen leeren Text speichern, geschieht dasselbe.

Solange Ihr eigener Text gilt, steht das Original darunter unter **Shipped text** (mitgelieferter Text). Wörter in doppelten geschweiften Klammern, zum Beispiel `{{task}}`, füllt coai aus. Lassen Sie sie, wie sie sind.

Ihr Text ist eine Datei im Ordner `prompts` des Datenordners. Er zieht mit dem Datenordner um, und **Export config** nimmt ihn mit. Nur der Text für den Codex-Coder wird nicht exportiert.

**Manche Prompts kann man nur lesen.** Die Seite sagt, warum. Die meisten davon sind enge Spezialfragen, die zurzeit keine Prüfung benutzt. Um einen Chat-Prompt zu bearbeiten, klicken Sie auf **Open the setting** (Einstellung öffnen).

**Zwei Arten stehen nicht in dieser Liste:** Die Prompts von Rollen, die Sie selbst angelegt haben, stehen unter **Reviews** (Prüfungen), **Roles & prompts** (Rollen und Prompts), und die consask-Prompts, die Sie selbst angelegt haben, unter **Cons & consask**, **Consask**.

**Die Regeln Ihres Projekts** bekommt jeder Prüfer zusammen mit dem Prompt. Das sind die Regeldateien des Repositorys, zum Beispiel `CLAUDE.md`, `AGENTS.md`, `GEMINI.md` und die Dateien in `.claude/rules`. Die gemeinsamen Konventionen kommen von der Stelle, die in `coai.conventionsSource` steht.

## whatCanGoWrong

**Ein Prüfer antwortet, aber coai kann die Antwort nicht lesen.** Ein Prüfer muss in einer festen Form antworten. Diese Forderung hängt coai selbst an Ihren Text an. Verlangt Ihr Text eine andere Form, zum Beispiel einen Brief oder eine Tabelle, geht die Antwort verloren. Nehmen Sie diesen Wunsch heraus, oder klicken Sie auf **Restore**.

**Der Text wurde nicht gespeichert.** Er darf höchstens 64 KiB lang sein. Die Seite sagt, wie lang Ihrer ist.

**Die Seite verlangt ein Update.** Der installierte MCP-Server ist zu alt für diese Seite. Aktualisieren Sie ihn unter **Setup**, **MCP server**.

**Sie haben einen Prompt bearbeitet und eine andere Zeile geöffnet.** Nicht gespeicherter Text ist dann weg. Speichern Sie zuerst.
