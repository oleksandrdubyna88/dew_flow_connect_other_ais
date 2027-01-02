<!-- en: 5a76db82e518 -->
<!-- words: Rolle, Prüfrolle, eigene Rolle, Prompt, eigene Frage, anpassen, Lebenslauf, Bewerbung, Anforderungen, Dokument, Stufe, Rollen bearbeiten, Tests, Gate, wiederherstellen, umschreiben, Frage an den Prüfer, role, edit roles, restore -->
# Prüfrollen: eigene Fragen stellen und unsere umschreiben

## whatItIs

Eine Prüfrolle ist eine Frage, die ein Prüfer bekommt, zum Beispiel „Ist diese Änderung sicher?“. coai bringt elf Rollen mit. Sie können deren Fragen umschreiben, Rollen ausschalten und eigene hinzufügen.

Sie finden die Rollen unter **Reviews › Roles & prompts** (Prüfungen › Rollen und Prompts). **Edit roles…** (Rollen bearbeiten) unter **Reviews › Stages** (Stufen) führt an dieselbe Stelle, ebenso der Befehl **ConnectOtherAIs: Edit review roles**.

![role] Eine selbst hinzugefügte Rolle mit ihrer eigenen Frage.

## why

Die Rollen, die coai mitbringt, fragen das, was man beim Programmieren meistens wissen möchte. Vielleicht brauchen Sie etwas anderes: einen Text mit einer Liste von Anforderungen vergleichen, Bewerbungen für eine Stelle vergleichen, eine Produktbeschreibung lesen lassen, bevor sie veröffentlicht wird. Dann schreiben Sie die Frage selbst.

Runden, Limits und Urteile funktionieren für Ihre Rollen genauso. Nur die Frage ist anders.

## setup

**Eine Rolle hinzufügen:**

- Klicken Sie unter **Code stage** (Code-Stufe) auf **Add a role** (Rolle hinzufügen). Die neue Rolle ist ausgeschaltet. Klicken Sie auf ihren Namen, um sie zu öffnen.
- Tragen Sie unter **Name** einen Namen ein.
- Wählen Sie unter **Stage** die Stufe.
- Lassen Sie das Häkchen bei **A programming task** (Programmieraufgabe) stehen, wenn die Rolle Code liest. Entfernen Sie es, wenn sie Dokumente liest.
- Schreiben Sie die Frage in das große Feld des ersten Prompts. Gibt es kein Feld, klicken Sie auf **Add a prompt** (Prompt hinzufügen).
- Setzen Sie das Häkchen bei **Active** (aktiv).

**Jede Stufe hat ihre Rollen:**

- **Plan stage** (Planstufe): Plan review (Prüfung des Plans).
- **Code stage**: Conventions (Konventionen), Architecture (Architektur), Security & reliability (Sicherheit und Zuverlässigkeit), Performance & UX-DX (Leistung und gute Bedienbarkeit).
- **Document stage** (Dokumentstufe): The document (das Dokument), Summary (Zusammenfassung). Hierher gehören Ihre Rollen für Dokumente: Wählen Sie die Stufe **Code review** (Code-Prüfung), und entfernen Sie das Häkchen bei **A programming task**. Die Rolle wandert dann in diese Stufe.
- **Feature stage** (Feature-Stufe): The feature (das Feature). Sie liest am Ende eine große Änderung als Ganzes.
- **Tests stage** (Teststufe): The tests (die Tests). Sie liest die Tests einer Änderung, nach der Code-Stufe.
- **Architecture gate** und **Design gate**: Hier prüfen die Rollen die Varianten, die Ihre KI gezeichnet hat, bevor Sie eine auswählen.

In jeder dieser Stufen dürfen höchstens fünf Rollen aktiv sein. Unter **Reviews › Stages** stehen für jede Rolle die Zahl der Runden und die Grenze für die Befunde.

## usage

Alles wird beim Tippen gespeichert. Einen Knopf zum Speichern gibt es nicht, und schon Ihre nächste Runde benutzt den neuen Stand.

**Eine unserer Fragen umschreiben.** Öffnen Sie die Rolle, und schreiben Sie in das leere Feld eines Prompts. Ihr Text ersetzt unseren. **Restore** (wiederherstellen) holt unseren zurück. **Name**, **Stage** und **A programming task** können Sie bei diesen Rollen nicht ändern.

**Mehrere Prompts für eine Rolle.** **Add a prompt** fügt eine weitere Frage mit Namen und Notiz hinzu. Eine Rolle benutzt immer ihren ersten Prompt. Die anderen werden nur aufbewahrt. **Remove** (entfernen) neben einem Prompt löscht ihn sofort, ohne Rückfrage.

**Eine Rolle ausschalten.** Entfernen Sie das Häkchen bei **Active**. Die Texte der Rolle bleiben erhalten.

**Eine eigene Rolle entfernen** Sie mit **Remove this role** (diese Rolle entfernen). coai fragt vorher, weil die Prompts mit gelöscht werden. Befunde aus alten Runden bleiben.

## whatCanGoWrong

**Eine Rolle lässt sich nicht einschalten.** Entweder sind in ihrer Stufe schon fünf aktiv, oder ihr erster Prompt ist leer. coai sagt, was davon zutrifft.

**Eine Rolle lässt sich nicht ausschalten, verschieben oder entfernen.** Sie ist die einzige aktive in ihrer Stufe. Eine Stufe ohne Rollen hätte keinen Prüfer. Schalten Sie zuerst eine andere ein.

**Eine Rolle ist aktiv und läuft nie.** Vielleicht ist ihr erster Prompt leer: Schreiben Sie die Frage noch einmal. Oder sie ist keine Programmieraufgabe: Eine solche Rolle arbeitet nur in der Dokumentstufe, darum muss bei **Stage** dann **Code review** stehen.

**Ein Team-Server führt Ihre Rolle nicht aus.** Wer ihn betreibt, muss sie erlauben. **Reviews › Stages** zeigt neben der Rolle, welche Server sie auslassen.

**Eine Zeile ganz oben sagt, dass Ihr `coai-mcp` keine Rollen liest.** Es ist zu alt. Aktualisieren Sie es unter **Setup › MCP server**.

**Eine entfernte Rolle bleibt oben in einer Liste stehen.** Ihr `coai-mcp` weiß noch nicht, dass es sie nicht mehr gibt. Klicken Sie auf **Reload Window** (Fenster neu laden), wenn der Knopf da ist. **Finish the deletion anyway** (Löschen trotzdem abschließen) löscht ihre Prompts sofort; `coai-mcp` führt die Rolle dann vielleicht noch eine Weile ohne ihren Text aus und beschwert sich darüber.
