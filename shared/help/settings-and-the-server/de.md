<!-- en: d70b1960b87a -->
<!-- words: Einstellungen, settings.json, Server, neu laden, neu starten, nächste Runde, Umgebung, Umgebungsvariable, COAI_, Konfiguration, Standard, wirkt nicht, wird nicht übernommen, Datenordner, settings -->
# Unter der Haube: wie eine Einstellung zum Server kommt

## whatItIs

Die Erweiterung zeigt Ihre Einstellungen, aber geprüft wird von `coai-mcp`, einem anderen Programm. Darum schreibt die Erweiterung Ihre Einstellungen in die Datei `settings.json` im Datenordner von coai, und dort liest `coai-mcp` sie.

![file] Zeichnung: die Datei, nachdem unter **Reviews › Limits** zwei Zahlen geändert wurden.

## why

Sie ändern in den Settings (Einstellungen) eine Zahl, und die nächste Runde benutzt sie. Sie müssen nichts kopieren und Ihre KI nicht neu starten.

## setup

Einzurichten ist nichts. **Setup › MCP server** zeigt den Datenordner dieses VS-Code-Fensters.

## usage

**Ab wann eine Änderung gilt.** `coai-mcp` sieht sich die Datei jedes Mal an, wenn Ihre KI ein Werkzeug aufruft. Hat sich die Datei seit dem letzten Mal geändert, liest es die neuen Einstellungen, bevor es antwortet. Eine Runde, die schon läuft, behält ihre alten Einstellungen.

**Wofür Sie Ihren KI-Client neu starten müssen:** für ein neues `coai-mcp` nach einem Update, für einen geänderten Schlüssel in CredsForDevs oder einen geänderten **CredsForDevs config key** (Schlüssel für den Eintrag dort) und für einen anderen Datenordner. Das alles wird nur beim Start gelesen.

**Was in der Datei steht.** Nur das, was vom Standard abweicht, und die Version der Erweiterung, die sie geschrieben hat. Setzen Sie eine Zahl auf ihren Standard zurück, verschwindet ihre Zeile. Die API-Schlüssel der Anbieter stehen nie darin, nur der CredsForDevs config key. Bearbeiten Sie die Datei nicht von Hand: Die Erweiterung schreibt sie neu.

**Variablen des KI-Clients haben Vorrang.** In der Konfigurationsdatei Ihres KI-Clients kann der Eintrag `coai` Variablen enthalten, deren Namen mit `COAI_` beginnen. Eine solche Variable gilt dann anstelle derselben Einstellung in der Datei. Das ist praktisch für einen Rechner ohne VS Code.

**Windows und WSL.** Beide können sich die Einstellungen teilen oder jeweils eigene haben. Das wählen Sie unter **Setup › This side** (diese Umgebung).

## whatCanGoWrong

**Sie ändern eine Einstellung, und nichts geschieht.** Sehen Sie sich in der Konfigurationsdatei Ihres KI-Clients den Eintrag `coai` an. Enthält er eine Variable für diese Einstellung, entfernen Sie sie, und starten Sie den Client neu. In einem alten Konfigurationsblock können noch welche stehen.

Gibt es dort keine, liest das Programm vielleicht einen anderen Ordner. Bitten Sie Ihre KI, das Werkzeug `providers` aufzurufen: Seine Antwort nennt die Einstellungsdatei. Vergleichen Sie sie mit dem Datenordner unter **Setup › MCP server**. Sind es verschiedene Ordner, kopieren Sie den Konfigurationsblock noch einmal, fügen Sie ihn ein, und starten Sie den Client neu.

Ein dritter Grund ist ein altes Fenster. Bietet eine Meldung **Reload Window** (Fenster neu laden) an, klicken Sie darauf.

**Eine Meldung sagt, dass die Einstellungsdatei nicht gelesen werden konnte und alle Einstellungen auf ihren Standardwerten stehen.** Ist die Datei beschädigt, ändern Sie irgendeine Einstellung: Die Erweiterung schreibt sie dann neu. Darf ein Programm sie nicht öffnen, korrigieren Sie zuerst die Rechte der Datei. Beim nächsten Aufruf sieht `coai-mcp` wieder nach.

**Eine Meldung sagt, dass der Server einige Einstellungen nicht verstanden hat.** Er läuft ohne sie. Meistens ist `coai-mcp` älter als die Erweiterung. Aktualisieren Sie es unter **Setup › MCP server**, und starten Sie den KI-Client neu. Ist es aktuell, nennt die Meldung den Wert, den Sie korrigieren müssen.

**Die Erweiterung meldet, dass sie die Einstellungen nicht schreiben konnte.** Vielleicht benutzt gerade ein anderes Fenster die Datei, oder Sie dürfen in dem Ordner nicht schreiben. Schließen Sie das andere Fenster oder korrigieren Sie die Rechte, und klicken Sie dann auf **Try again** (noch einmal versuchen).
