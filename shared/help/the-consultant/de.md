<!-- en: b68631011dff -->
<!-- words: cons, verpflichtende Beratung, vor dem Plan, Statistik, wer geantwortet hat, antwortet jetzt, Kontingent, mandatory, answers now, hello, steckt fest, kommt nicht weiter, Rat, zweite Meinung, derselbe Fehler, Beratung, Berater, Funktionsprobe, vibe, kimi, Nachfragen, consultant -->
# Cons: Rat von einem anderen Modell

## whatItIs

Ihre KI kann ein Modell einer anderen Firma um Rat fragen. Das heißt cons. Sie tut es, wenn sie zweimal am selben Problem scheitert, und immer an einigen festen Stellen ihrer Arbeit.

Das andere Modell ist der Berater. Es liest Ihr Projekt, auch die Änderungen, die noch nicht committet sind, und antwortet.

Es gibt nur Rat. Es hat die Anweisung, nichts zu ändern, und coai vergleicht Ihre Dateien vorher und nachher. Ihre eigene KI prüft den Rat und macht die Arbeit.

Eine Beratung ist ein kurzes Gespräch. Ihre KI probiert den Rat aus, berichtet, was geschah, und kann noch einmal fragen.

## why

Ein Modell, das einen Fehler gemacht hat, sieht ihn oft nicht und wiederholt dieselbe Reparatur. Ein anderes Modell sieht sich denselben Code mit frischem Blick an. Und Sie müssen das Problem nicht selbst in ein zweites Programm kopieren.

Die festen Stellen gibt es, weil früher Rat am wenigsten kostet. Ein falscher Gedanke kostet vor dem Plan eine Minute, im fertigen Code einen Tag.

## setup

Cons funktioniert von Anfang an, wenn neben dem Terminalprogramm, mit dem Sie arbeiten, noch ein weiteres angemeldet ist. Das Projekt muss ein Git-Repository sein. Wenn Sie nichts ändern, fragen Claude Code, Gemini und andere Clients `codex`, und Codex fragt `claude`.

Um selbst zu wählen:

- Öffnen Sie **Settings** (die Einstellungen), dann **Models** (Modelle), und setzen Sie auf der Karte jedes Modells, das gefragt werden darf, das Häkchen **cons**. Das Häkchen nimmt das Modell nur in die Listen des nächsten Schritts auf.
- Öffnen Sie **Cons & consask**, dann **Cons**.
- Wählen Sie ein Modell unter **Claude Code asks** (Claude Code fragt), **Codex asks**, **Gemini asks** oder **Another client asks** (ein anderer Client fragt). Jede Zeile gilt für die KI, die fragt.

![settings] Die beiden Schalter und darunter, wen Claude Code fragt. Unter jedem Modell steht, was über es bekannt ist

Auf derselben Seite:

- **Let an AI use cons** (einer KI cons erlauben) schaltet cons ein und aus.
- **cons is mandatory before a plan, after it, and before every gate page** (cons ist Pflicht vor einem Plan, danach und vor jeder Gate-Seite): Ihre KI muss an den festen Stellen fragen. Das ist von Anfang an eingeschaltet. Ist es aus, fragt sie nur, wenn sie nicht weiterkommt oder wenn Sie es ihr sagen.
- **Check that the consultants answer, every so many minutes** (Abstand in Minuten, in dem geprüft wird, ob die Berater antworten): wie oft coai jeden Berater fragt, ob er antworten kann. Der Standard ist 5 Minuten, und 0 schaltet es aus.
- **Also ask** (auch fragen) fügt ein zweites und ein drittes Modell hinzu. Alle werden gleichzeitig gefragt, und jedes antwortet für sich. Ihre KI wartet auf das langsamste. Zusammen zählen sie als ein Aufruf. **Ask first** (zuerst fragen) stellt ein Modell an den Anfang der Liste, **Remove** (entfernen) nimmt eines weg.
- **Turns per consultation** (Fragen pro Beratung): wie oft Ihre KI in einer Beratung fragen darf. Der Standard ist 5.
- **Calls per session** (Aufrufe pro Sitzung): wie viele Aufrufe eine Sitzung Ihrer KI in 24 Stunden machen darf. Der Standard ist 100, und jede weitere Frage einer Beratung zählt mit.
- **Close an idle consultation after, minutes** (ruhende Beratung schließen nach, in Minuten): Eine Beratung, die niemand fortsetzt, wird geschlossen. Der Standard ist 15 Minuten.
- **What the consultant is asked to do** (was der Berater tun soll): Ihre eigenen Anweisungen für das andere Modell. Lassen Sie das Feld leer, um den eingebauten Text zu benutzen. **Restore default** (Standard wiederherstellen) leert das Feld.
- **Vibe and Kimi homes folder** (Ordner für Vibe und Kimi): nur für Mistral Vibe und Kimi Code. coai legt dort ihre Arbeitsdateien ab. Lassen Sie das Feld leer, oder nennen Sie einen vorhandenen Ordner mit kurzem Pfad auf diesem PC.

![limits] Die Grenzen und das Feld für Ihre eigenen Anweisungen

Unter jedem Modell sehen Sie die Version seines Programms, die Zeile **Answers now** (antwortet jetzt) und, wenn etwas fehlgeschlagen ist, den letzten Fehler. **Check** (prüfen) legt ein kleines Testprojekt an, lässt das Modell eine Datei darin lesen und testet, ob das Modell auch Dateien außerhalb lesen kann. Das kostet so viel wie eine kurze Frage.

## usage

Sie müssen nichts anklicken. Ihre KI ruft cons selbst auf. Sie können es ihr auch sagen, zum Beispiel: „Frag cons zu diesem Fehler.“

**Kommt sie nicht weiter,** läuft es so:

- Ihre KI beschreibt das Problem und was sie schon versucht hat.
- Das andere Modell liest die Dateien. Das dauert ein paar Minuten.
- Ihre KI probiert den Rat aus. Hat er nicht geholfen, schreibt sie, was geschah, und fragt in derselben Beratung noch einmal.
- Am Ende hält sie mit `cons_close` fest, wie es ausging: gelöst, nicht gelöst oder abgebrochen.

**Die festen Stellen.** Ihre KI muss fragen:

- bevor sie einen Plan schreibt
- wenn der Plan geschrieben ist, vor der Prüfung des Plans. Der Berater bekommt den Plan selbst
- bevor sie Ihnen Zeichnungen der Architektur oder des Designs zeigt
- bevor sie Ihnen eine neue Runde manueller Tests zeigt

Ohne diese Frage beginnt keine Prüfung des Plans, und es öffnet sich keine Seite mit Zeichnungen oder mit manuellen Tests. Dokumente und die Feature-Prüfung brauchen sie nicht. Auch Arbeit, die schon offen war, als Sie coai aktualisiert haben, braucht sie nicht.

**Ein Berater, der nicht antwortet, hält die Arbeit nie auf.** Die Frage wurde gestellt, und das genügt. Im Protokoll steht, wer nicht geantwortet hat, warum und seit wann. Auch die Runde der Planprüfung und die Seite mit den Zeichnungen sagen es. Hat niemand geantwortet, geht die Arbeit trotzdem weiter.

**Wer jetzt antworten kann.** Während Ihre KI mit coai arbeitet, schickt coai jedem Berater ab und zu eine sehr kurze Frage, eine Art „Hallo“. So weiß es schon vor einer echten Frage, ob das Modell antwortet. **Answers now** unter jedem Modell in den Einstellungen zeigt das letzte Ergebnis, zum Beispiel dass das Kontingent aufgebraucht ist und bis wann. Ein Modell, das nicht geantwortet hat, bekommt keine echten Fragen, bis es wieder auf eine solche kurze Frage antwortet. Jede dieser kurzen Fragen ist ein kleiner echter Aufruf und verbraucht ein wenig von Ihrem Kontingent. Hat 30 Minuten lang keine KI mit coai gearbeitet, ruhen diese Prüfungen.

**Das Protokoll.** Jede Beratung ist eine Zeile in **Show review rounds** (Prüfrunden anzeigen), im Tab **Consultations** (Beratungen). Der Tab öffnet sich mit dem heutigen Tag, und die Knöpfe darüber wählen einen längeren Zeitraum. Es gibt drei Tabellen.

![statistics] Der Tab Consultations mit erfundenen Zahlen: nach Arbeit, die Liste, und wer geantwortet hat

**Consultations by work** (Beratungen nach Arbeit) hat eine Zeile für jede Arbeit, mit ihrem Repository und Branch. Die erste Zeile zählt alle zusammen. Die Spalten sind die Schritte der Arbeit. In einer Zelle steht:

- **✓ cons**: Ihre KI hat gefragt, und alle Berater haben geantwortet.
- **cons, 1 of 2** (einer von zweien) oder **cons, not all** (nicht alle): Sie hat gefragt, und einige haben nicht geantwortet.
- **✗ nobody answered** (niemand hat geantwortet): Sie hat gefragt, und es kam keine Antwort. Die Arbeit ging weiter.
- **not yet** (noch nicht): Dieser Schritt braucht seine Frage noch.
- **not needed** (nicht nötig): Der Plan sagt, dass es nichts dergleichen gibt, zum Beispiel keine Änderung der Oberfläche.
- **cons +1**: eine Frage mehr, als der Schritt braucht, zum Beispiel weil Ihre KI nicht weiterkam.
- **consask 2**: zwei kurze Fragen an andere Modelle. Sie sind nie Pflicht.
- **–**: In diesem Schritt wurde nichts gefragt.

In der ersten Zeile zählt **mandatory** (Pflicht) die Fragen der festen Stellen, **with nobody** (ohne Antwort) die Fragen, auf die niemand geantwortet hat, und **stopped** (gestoppt) die abgebrochenen.

Klicken Sie auf eine Arbeit oder eine Zelle, und die Liste darunter zeigt nur deren Fragen. **Show all** (alle zeigen) holt den Rest zurück.

**Consultations, newest first** (Beratungen, neueste zuerst) ist die Liste. Sie sehen den Schritt, wer wen gefragt hat, wie es ausging, die Kosten, das Problem und den Rat. Bei einem Berater, der nicht geantwortet hat, steht der Grund, etwa das Kontingent. Hat Ihre KI den Ausgang nicht festgehalten, klicken Sie in dieser Zeile auf **record…** (eintragen) und tun es selbst.

**Who answered** (wer geantwortet hat) hat eine Zeile für jeden Berater: wie oft er gefragt wurde, geantwortet hat, abgelehnt hat oder gescheitert ist, und warum. Die letzte Spalte, **Checks by coai** (Prüfungen durch coai), zählt diese kurzen Fragen von coai. Ein Strich dort heißt, dass keine Zahl bekannt ist, zum Beispiel weil diese Prüfungen aus sind.

## whatCanGoWrong

- **Kein Berater kann gefragt werden.** Der Schalter ist aus, oder die Aufrufe der Sitzung sind aufgebraucht. Ihre KI bekommt den Grund und kann ihn Ihnen sagen. **Check** unter dem Modell zeigt, ob sein Programm funktioniert.
- **Der Rat wurde zurückgehalten, weil sich die Dateien geändert haben.** Dateien des Projekts haben sich geändert, während das andere Modell las. Speichern Sie während einer Beratung keine Dateien, und fragen Sie noch einmal.
- **Bei Answers now steht „does not answer“ (antwortet nicht).** Der Grund steht daneben. Melden Sie sich im Programm dieses Modells neu an, oder warten Sie, bis sein Kontingent wieder da ist. So ein Modell fragt coai unter Umständen nur alle 30 Minuten, darum kann die Zeile etwas nachhinken.
- **Seit Tagen antwortet niemand.** Die Arbeit geht ohne Rat weiter, und das Protokoll sagt es bei jedem Schritt. Wählen Sie unter **Cons & consask** ein anderes Modell.
- **Die Prüfung des Plans wird abgelehnt, weil eine Beratung fehlt.** Ihre KI hat vergessen zu fragen. Die Ablehnung sagt ihr, was zu tun ist, und Sie müssen nichts tun.
- **Dieselbe Frage wird abgelehnt.** Ihre KI muss zuerst etwas ausprobieren und ein neues Ergebnis berichten. Eine Frage für einen Schritt zählt nicht für einen anderen.
- **Der Tab zeigt nur eine Liste, ohne die Tabellen.** Das installierte coai-mcp ist zu alt. Aktualisieren Sie es unter **Settings**, **Setup**, **MCP server**.
- **Eine Beratung ist als „interrupted“ (unterbrochen) gekennzeichnet.** Das Modell wurde beendet, bevor es geantwortet hat. Ihre KI kann dieselbe Frage noch einmal stellen.
- **Bei einem Modell eines Team-Servers lässt sich das Häkchen nicht setzen.** Cons benutzt nie einen Team-Server.
- **Die andere Firma sieht Ihren Code.** Das Modell liest Ihr Projekt, auch nicht committete Änderungen, und sein Programm speichert das Gespräch. Schalten Sie cons für Arbeit aus, die auf Ihrem PC bleiben muss, oder wählen Sie nur ein lokales Modell.
