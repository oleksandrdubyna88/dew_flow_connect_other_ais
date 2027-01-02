<!-- en: 75b7e04511d4 -->
<!-- words: Modell, Anbieter, Prüfer, Katalog, Karte, hinzufügen, codex, claude, antigravity, gemini, mistral, vibe, kimi, grok, qwen, deepseek, openrouter, api, Endpunkt, Preis, Denkaufwand, effort, thinking, schneller Modus, fast mode, streaming, Zeitlimit, Promptgröße, cli, anmelden, installieren, aktualisieren, umstellen, wiederherstellen, add a model -->
# Dann: die Modelle wählen, die prüfen

## whatItIs

**Models**, der erste Tab der Settings (Einstellungen), zeigt jedes Modell, das coai benutzen darf. Jedes Modell ist eine Karte, und die Karte sagt, wofür das Modell benutzt wird.

![card] Eine Karte: wofür das Modell benutzt wird und wie es antwortet.

Dieselbe Liste dient allem: den Prüfungen, dem Rat für eine KI, die nicht weiterkommt (`cons`), den Fragen, bevor sie bei Ihnen ankommen (`consask`), dem Chat und Bugz. Sie können ein Modell auch mehrmals mit verschiedenen Einstellungen hinzufügen.

## why

Ein Modell sieht seine eigenen Fehler nicht. Ein Modell eines anderen Anbieters sieht sie oft. Melden zwei Anbieter dasselbe Problem, gibt es das Problem sehr wahrscheinlich wirklich. Nehmen Sie also mindestens zwei Anbieter.

## setup

Nach der Installation sind zwei Modelle da: Codex und Antigravity. Um eines hinzuzufügen, klicken Sie auf **＋ Add a model** (Modell hinzufügen) und wählen, wo es läuft:

- **A CLI on this machine** (ein Terminalprogramm auf diesem Rechner): Codex, Antigravity, Claude Code, Mistral Vibe, Kimi Code. Es benutzt Ihr eigenes Abo und Ihre eigene Anmeldung. Auch DeepSeek und OpenRouter stehen in dieser Gruppe: Beide laufen über die CLI von Codex, aber mit einem Schlüssel.
- **An API key** (ein API-Schlüssel): xAI, Alibaba Model Studio oder jeder andere Dienst, der wie die API von OpenAI arbeitet. Der Schlüssel bleibt in CredsForDevs. Wie das geht, steht im Artikel über die Schlüssel der Anbieter.
- **This machine's GPU** (die Grafikkarte dieses Rechners): ein Modell, das in Ollama oder vLLM läuft.
- **A Team server** (ein Team-Server): das Abo Ihrer Firma.

Setzen Sie dann unter **Use for** (verwenden für) die Häkchen für das, was das Modell tun soll: **reviews plans** (prüft Pläne), **reviews code** (Code), **reviews documents** (Dokumente), **reviews features** (Features), **cons**, **consask**, **chat**, **Bugz ranking** (ordnet die Befunde in Bugz). Kann ein Modell eine Aufgabe nicht übernehmen, ist das Kästchen grau, und die Karte sagt, warum. Ein Modell, das Code prüft, prüft auch Tests. Ein Modell, das Pläne prüft, prüft auch die Zeichnungen der Design- und Architektur-Gates. Modelle auf einem Team-Server tun keines von beidem.

**Eine CLI vorbereiten.** Dafür gibt es drei Knöpfe auf ihrer Karte. Jeder öffnet ein Terminal. Zum Installieren oder Aktualisieren drücken Sie dort Enter: Der Befehl steht schon da.

- `▶` öffnet die CLI. Melden Sie sich dort an.
- `⤓` installiert die CLI. Starten Sie unter Windows danach VS Code neu, damit es das neue Programm findet.
- `⟳` aktualisiert sie. Ein Schild auf der Karte sagt, wenn eine neuere Version veröffentlicht ist.

## usage

**Ein Modell ausprobieren.** **✓ Check** (prüfen) schickt dem Modell eine echte Frage. Das kostet Geld, darum fragt coai Sie vorher. Ein Schild auf der Karte sagt danach, ob es geantwortet hat, und wenn nicht, warum.

**Eine Karte kopieren** Sie mit **⧉ Duplicate** (duplizieren), zum Beispiel um dasselbe Modell auch mit anderem Denkaufwand zu haben. Klicken Sie oben auf den Namen einer Karte, um ihn zu ändern. Der Schalter links vom Namen schaltet ein Modell aus und behält seine Einstellungen. `✕` entfernt es.

**Eine Karte finden** Sie mit dem Suchfeld, mit **Runs on** (läuft auf) und mit den Filterknöpfen. Ausgeschaltete Modelle sind verborgen, bis Sie das Häkchen bei **Show switched-off models** (ausgeschaltete Modelle zeigen) setzen.

![filters] Das Suchfeld und die Filter über den Karten.

**Einstellen, wie es antwortet.** Was eine Karte anbietet, hängt vom Modell ab.

- **Model**: das Modell dieses Anbieters. Mit **another model…** (anderes Modell) geben Sie selbst eine ID ein. Ein Modell mit API-Schlüssel hat den Knopf `≡`; er holt die Liste der Modelle, die Ihr Schlüssel benutzen darf.
- **Effort** (Denkaufwand): wie lange das Modell nachdenkt. Bei Antigravity steckt der Denkaufwand im Namen des Modells. Manche Modelle mit API-Schlüssel haben auch einen Schalter **thinking** (nachdenken) und einen Link zurück zum Standard.
- **Give up on one answer after, minutes** (nach so vielen Minuten nicht mehr auf eine Antwort warten): ein Zeitlimit nur für dieses Modell. Leer heißt: Es gilt das Limit aus **Reviews › Limits**. Ein Modell mit API-Schlüssel hat stattdessen **max review time (minutes)** (längste Prüfzeit in Minuten). Eine solche Karte zeigt diese Felder erst, wenn `coai-mcp` Angaben zu dem Modell geliefert hat.
- **Largest prompt it reads, KiB** (größter Prompt, den es liest): Ist der Text einer Runde größer, wird dieses Modell in der Runde ausgelassen, und die Antwort sagt das. Leer heißt: kein Limit.
- **Fast mode** (schneller Modus): für Codex auf seinem eigenen Dienst und für einige Opus-Modelle von Claude. **Off** (aus) verlangt den normalen Tarif. **On** (ein) verlangt den schnellen Tarif; er kostet das Zwei- bis Zweieinhalbfache. **As the CLI is set** (wie in der CLI eingestellt) überlässt es der CLI.
- **stream the answer** (Antwort laufend übertragen): nur für ein Modell mit API-Schlüssel. Manche Modelle antworten nur so. Es hilft auch, wenn ein Server auf dem Weg eine Verbindung trennt, auf der lange nichts kommt.
- **System prompt**: Ihre eigenen Anweisungen für dieses Modell, höchstens 8192 Byte. Normalerweise bleibt das Feld leer.

**Connection** (Verbindung) enthält die Adresse eines Dienstes, seinen **dialect** (die Art der Schnittstelle) und den Pfad einer CLI. Lassen Sie den Pfad leer, dann findet coai das Programm selbst. Unter WSL kann es aus Versehen das Windows-Programm finden; geben Sie dann den Pfad des Linux-Programms ein.

**Price** (Preis) enthält Dollar pro Million Token. Leer heißt: Es gilt der veröffentlichte Listenpreis, wenn es einen gibt. coai braucht ihn nur, um Kosten auszurechnen, und kennzeichnet eine solche Summe mit `~`. Meldet der Anbieter die Kosten selbst, steht diese Zahl da. Bei einem Team-Server gibt es hier keinen Preis.

**Ihre Einstellungen aus der Zeit vor dem Katalog.** Ältere Versionen hatten getrennte Listen für Prüfer, Berater und Chat-Modelle. coai hat sie von selbst nach **Models** übernommen. Um das rückgängig zu machen, führen Sie **ConnectOtherAIs: Restore settings from before the catalog** (Einstellungen aus der Zeit vor dem Katalog wiederherstellen) aus. Der Befehl nennt die Einstellungen, die er ändert, und fragt einmal nach.

## whatCanGoWrong

![refused] `coai-mcp` kann dieses Modell nicht ausführen. Zeigen Sie mit der Maus auf das Schild **cannot review** (kann nicht prüfen), um den Grund zu lesen.

**Auf der Karte steht „cannot review“.** Meistens ist die CLI nicht installiert oder nicht angemeldet, oder ein Schlüssel fehlt.

**Ein Modell lässt sich nicht ausschalten oder entfernen.** Es ist das einzige, das Pläne oder Code prüft. Schalten Sie zuerst ein anderes dafür ein. Wenn Sie ein Modell entfernen, das von `cons` oder `consask` benutzt wird, wählen Sie dort ein anderes.

**✓ Check ist grau.** Eine Probe läuft noch, oder das Modell lässt sich so nicht ausprobieren: ein Modell auf einem Team-Server oder die alte Gemini CLI, die es nicht mehr gibt. Ist Ihr `coai-mcp` zu alt für diese Art von Modell, nennt der Tooltip die Version, die Sie brauchen.

**Vibe oder Kimi läuft nicht.** coai führt beide nur unter Windows und unter WSL2 aus.

**Kimi antwortet, dass es beschäftigt ist.** Schließen Sie das Kimi, das Sie selbst offen haben. Alle Prüfungen einer Kimi-Karte laufen nacheinander. Zeigt die Karte **Clear the stuck Kimi marker** (hängen gebliebene Kimi-Markierung löschen) und läuft kein Kimi, klicken Sie darauf.

**Vibe meldet unter Windows, dass sein Ordnerpfad zu lang ist.** Vibe und Kimi legen ihre Sitzungsdateien in einem eigenen Ordner ab. Legen Sie auf einem lokalen Laufwerk einen Ordner mit kurzem Pfad an, zum Beispiel `C:\vh`, und tragen Sie ihn in **Vibe and Kimi homes folder** (Ordner für Vibe und Kimi) unter **Cons & consask › Cons** ein.

**Kimi startet nicht, weil sein Anmeldeordner auf einem Netzlaufwerk liegt.** Ein anderer Rechner könnte Sie dort abmelden. Verschieben Sie den Ordner auf ein lokales Laufwerk. Wenn Sie Kimi nie auf einem anderen Rechner benutzen, setzen Sie auf der Karte unter **Connection** das Häkchen bei **Allow a Kimi sign-in on network storage** (Kimi-Anmeldung auf Netzlaufwerk erlauben).

**Es lassen sich keine Modelle mehr hinzufügen.** Die Liste fasst höchstens 64.
