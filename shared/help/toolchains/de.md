<!-- en: afebf034404a -->
<!-- words: toolchain.yaml, bauen, Build, Test, Prüfbefehle, dotnet, node, npm, validate_work, Plan, Fehler, Schlüssel, Claude-Schlüssel, Token, setup-token, Schlüsselvorrat, Limit, Anmeldung, COAI_ROLE_CLAUDE_PERSON_SIGN_IN, toolchain, key pool -->
# Toolchains: was coai braucht, um allein zu arbeiten

## whatItIs

Damit coai selbst Code schreiben kann, braucht es drei Dinge: die Befehle zum Bauen und Testen Ihres Projekts, einen Plan ohne Fehler und einen Claude-Schlüssel, wenn ein Auftrag mit Claude läuft.

- Eine **Toolchain** ist die Liste der Befehle, die Ihr Projekt bauen und testen.
- `validate_work` ist ein Werkzeug, das einen Arbeitsplan auf Fehler prüft.
- Der **Schlüsselvorrat** ist eine Liste von Claude-Schlüsseln, die nur die Aufträge von coai benutzen.

![file] Zeichnung: ein Beispiel für eine Toolchain-Datei.

Diese Seite brauchen Sie nur für Arbeitsläufe und für Aufträge an Rollen. Prüfungen, Beratungen und der Chat benutzen nichts davon.

## why

Ein Modell kann behaupten, dass sein Code funktioniert. coai glaubt das nicht einfach: Es führt Ihren eigenen Build und Ihre eigenen Tests aus. Und mit eigenen Schlüsseln laufen lange Aufträge nicht über die Anmeldung, mit der Sie selbst arbeiten.

## setup

**Die Toolchain.** Bei einem Projekt mit .NET oder mit Node und npm ist meistens nichts zu tun: coai findet die Projektdateien und kennt die Befehle. Node braucht eine `package.json` und eine Lock-Datei von npm.

Für jedes andere Projekt schreiben Sie die Datei `.coai/toolchain.yaml` im obersten Ordner des Projekts und committen sie:

- `version` ist immer `1`.
- `projects` ist eine Liste. Bei jedem Projekt steht in `path` sein Ordner und in `adapter` seine Art: `dotnet`, `node`, `php`, `rust`, `python` oder `java`.
- `build` und `test` sind die beiden Befehle, geschrieben als Liste mit einem Wort pro Zeile. Beide laufen im obersten Ordner, nicht in `path`, und Zeichen wie `&&` oder `|` funktionieren nicht.

Ihre KI kann die Datei für Sie schreiben. Ist die Datei committet, zeigt dieser Befehl, was coai ausführen würde, ohne es auszuführen: `coai-mcp --validate-toolchain <top folder>`.

**Die Claude-Schlüssel.** Nötig sind sie, wenn ein Auftrag mit Claude läuft.

`coai-mcp` ist der coai-Server. Er ist nicht im `PATH` Ihres Terminals. Schreiben Sie seinen vollen Pfad: Er steht in den Einstellungen Ihrer KI beim Eintrag `coai` hinter `command`.

- Führen Sie in einem Terminal `claude setup-token` aus, und melden Sie sich an. Der Befehl gibt einen Schlüssel aus.
- Führen Sie `coai-mcp --keys add --label work` aus, fügen Sie den Schlüssel ein, und drücken Sie Enter. Beim Einfügen sehen Sie ihn nicht. `work` ist ein Name, den Sie selbst wählen.
- Haben Sie ein weiteres Konto, machen Sie damit dasselbe. Die Aufträge benutzen die Schlüssel abwechselnd.

Wenn Sie gar keinen Schlüssel haben, können Sie den Aufträgen Ihre eigene Anmeldung erlauben: Setzen Sie die Umgebungsvariable `COAI_ROLE_CLAUDE_PERSON_SIGN_IN` auf `1`. Das wirkt nur, solange es überhaupt keinen Schlüssel gibt, auch keinen abgeschalteten.

## usage

**Einen Plan prüfen.** Bitten Sie Ihre KI: „Prüfe den Arbeitsplan für die neue Bezahlseite mit `validate_work` von coai.“ Das ändert nichts. Sie bekommen jeden Fehler mit der Datei, in der er steht, und die Liste der Storys, die Ihr stärkstes Modell brauchen.

**Die Schlüssel verwalten.** Diese Befehle laufen in einem Terminal:

- `coai-mcp --keys list` zeigt von jedem Schlüssel die ID und den Namen und ob er benutzt werden kann. Den Schlüssel selbst zeigt der Befehl nie.
- `coai-mcp --keys disable --id <id>` schaltet einen Schlüssel ab, und `enable` erlaubt ihn wieder.
- `coai-mcp --keys remove --id <id>` löscht ihn von diesem Computer. Soll er nirgends mehr gelten, widerrufen Sie ihn auch in Ihrem Claude-Konto.

Erreicht ein Schlüssel sein Limit, macht der Auftrag mit dem nächsten weiter, bis zu dreimal.

## whatCanGoWrong

**Ein Auftrag endet mit `not-configured`.** coai hat kein Projekt gefunden, das es testen kann. Schreiben Sie `.coai/toolchain.yaml`.

**Ein Auftrag endet mit `toolchain-refused`.** Die Datei enthält einen Fehler, oder coai hat ein Projekt gefunden, das es ohne die Datei nicht testen kann: zum Beispiel PHP, Python, Rust oder Java, oder Node mit pnpm, yarn oder bun oder ohne Lock-Datei. Die Meldung nennt den Ordner. Schreiben Sie die Befehle in `.coai/toolchain.yaml`.

**Ein Test schlägt nur in einem Auftrag fehl.** Dort laufen die Tests ohne Internet. Ein Test, der es braucht, schlägt fehl.

**Der Plan ist auf einem Computer richtig und auf einem anderen falsch.** Die Grenzen, zum Beispiel die Zahl der Storys in einem Epic, lassen sich auf jedem Computer ändern. Die Antwort nennt die Grenzen, die benutzt wurden.

**Ein Schlüssel ist `dead` (tot).** Sein Text ist in der Antwort eines Modells oder in einer geänderten Datei aufgetaucht. Er kann nicht wieder benutzt werden. Widerrufen Sie ihn in Ihrem Claude-Konto, entfernen Sie ihn, und fügen Sie einen neuen hinzu.
