<!-- en: 65354ca8bf70 -->
<!-- words: cons, steckt fest, kommt nicht weiter, Rat, zweite Meinung, derselbe Fehler, Beratung, Berater, Funktionsprobe, vibe, kimi, Nachfragen, consultant -->
# Cons: Rat für eine KI, die nicht weiterkommt

## whatItIs

Scheitert Ihre KI zweimal am selben Problem, kann sie ein Modell einer anderen Firma um Rat fragen. Das heißt cons. Das andere Modell liest Ihr Projekt, auch die Änderungen, die noch nicht committet sind, und antwortet.

Es gibt nur Rat. Es hat die Anweisung, nichts zu ändern, und coai vergleicht Ihre Dateien vorher und nachher. Ihre eigene KI prüft den Rat und macht die Arbeit.

Eine Beratung ist ein kurzes Gespräch. Ihre KI probiert den Rat aus, berichtet, was geschah, und kann noch einmal fragen.

## why

Ein Modell, das einen Fehler gemacht hat, sieht ihn oft nicht und wiederholt dieselbe Reparatur. Ein anderes Modell sieht sich denselben Code ohne diese Gewohnheit an. Und Sie müssen das Problem nicht selbst in ein zweites Programm kopieren.

## setup

Cons funktioniert von Anfang an, wenn neben dem Terminalprogramm, mit dem Sie arbeiten, noch ein weiteres angemeldet ist. Das Projekt muss ein Git-Repository sein. Wenn Sie nichts ändern, fragen Claude Code, Gemini und andere Clients `codex`, und Codex fragt `claude`.

Um selbst zu wählen:

- Öffnen Sie **Settings** (die Einstellungen), dann **Models** (Modelle), und setzen Sie auf der Karte jedes Modells, das gefragt werden darf, das Häkchen **cons**. Das Häkchen nimmt das Modell nur in die Listen des nächsten Schritts auf.
- Öffnen Sie **Cons & consask**, dann **Cons**.
- Wählen Sie ein Modell unter **Claude Code asks** (Claude Code fragt), **Codex asks**, **Gemini asks** oder **Another client asks** (ein anderer Client fragt). Jede Zeile gilt für die KI, die nicht weiterkommt.

![settings] Claude Code fragt zwei Modelle zugleich. Unter jedem Modell steht, was über es bekannt ist

Auf derselben Seite:

- **Let an AI use cons** (einer KI cons erlauben) schaltet cons ein und aus.
- **Also ask** (auch fragen) fügt ein zweites und ein drittes Modell hinzu. Alle werden gleichzeitig gefragt, und jedes antwortet für sich. Ihre KI wartet auf das langsamste. Zusammen zählen sie als ein Aufruf. **Ask first** (zuerst fragen) stellt ein Modell an den Anfang der Liste, **Remove** (entfernen) nimmt eines weg.
- **Turns per consultation** (Fragen pro Beratung): wie oft Ihre KI in einer Beratung fragen darf. Der Standard ist 5.
- **Calls per session** (Aufrufe pro Sitzung): wie viele Aufrufe eine Sitzung Ihrer KI in 24 Stunden machen darf. Der Standard ist 100, und jede weitere Frage einer Beratung zählt mit.
- **Close an idle consultation after, minutes** (ruhende Beratung schließen nach, in Minuten): Eine Beratung, die niemand fortsetzt, wird geschlossen. Der Standard ist 15 Minuten.
- **What the consultant is asked to do** (was der Berater tun soll): Ihre eigenen Anweisungen für das andere Modell. Lassen Sie das Feld leer, um den eingebauten Text zu benutzen. **Restore default** (Standard wiederherstellen) leert das Feld.
- **Vibe and Kimi homes folder** (Ordner für Vibe und Kimi): nur für Mistral Vibe und Kimi Code. coai legt dort ihre Arbeitsdateien ab. Lassen Sie das Feld leer, oder nennen Sie einen vorhandenen Ordner mit kurzem Pfad auf diesem PC.

![limits] Die Grenzen und das Feld für Ihre eigenen Anweisungen

Unter jedem Modell sehen Sie die Version seines Programms und, wenn etwas fehlgeschlagen ist, den letzten Fehler. **Check** (prüfen) legt ein kleines Testprojekt an, lässt das Modell eine Datei darin lesen und testet, ob das Modell auch Dateien außerhalb lesen kann. Das kostet so viel wie eine kurze Frage.

## usage

Sie müssen nichts anklicken. Ihre KI ruft cons selbst auf, wenn sie nicht weiterkommt. Sie können es ihr auch sagen, zum Beispiel: „Frag cons zu diesem Fehler.“

- Ihre KI beschreibt das Problem und was sie schon versucht hat.
- Das andere Modell liest die Dateien. Das dauert ein paar Minuten.
- Ihre KI probiert den Rat aus. Hat er nicht geholfen, schreibt sie, was geschah, und fragt in derselben Beratung noch einmal.
- Am Ende hält sie mit `cons_close` fest, wie es ausging: gelöst, nicht gelöst oder abgebrochen.

Jede Beratung ist eine Zeile in **Show review rounds** (Prüfrunden anzeigen), im Tab **Consultations** (Beratungen). Der Tab öffnet sich mit dem heutigen Tag. Sie sehen, wer wen gefragt hat, das Problem, den Rat und die Kosten. Hat Ihre KI den Ausgang nicht festgehalten, klicken Sie in dieser Zeile auf **record…** (eintragen) und tun es selbst.

## whatCanGoWrong

- **Kein Berater kann gefragt werden.** Der Schalter ist aus, das andere Programm ist nicht angemeldet, oder die Aufrufe der Sitzung sind aufgebraucht. Ihre KI bekommt den Grund und kann ihn Ihnen sagen. **Check** unter dem Modell zeigt, ob sein Programm funktioniert.
- **Der Rat wurde zurückgehalten, weil sich die Dateien geändert haben.** Dateien des Projekts haben sich geändert, während das andere Modell las. Speichern Sie während einer Beratung keine Dateien, und fragen Sie noch einmal.
- **Dieselbe Frage wird abgelehnt.** Ihre KI muss zuerst etwas ausprobieren und ein neues Ergebnis berichten.
- **Eine Beratung ist als unterbrochen gekennzeichnet.** Das Modell wurde beendet, bevor es geantwortet hat. Ihre KI kann dieselbe Frage noch einmal stellen.
- **Bei einem Modell eines Team-Servers lässt sich das Häkchen nicht setzen.** Cons benutzt nie einen Team-Server.
- **Die andere Firma sieht Ihren Code.** Das Modell liest Ihr Projekt, auch nicht committete Änderungen, und sein Programm speichert das Gespräch. Schalten Sie cons für Arbeit aus, die auf Ihrem PC bleiben muss, oder wählen Sie nur ein lokales Modell.
