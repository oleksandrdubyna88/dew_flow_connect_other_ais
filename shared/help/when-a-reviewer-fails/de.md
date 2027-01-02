<!-- en: fd6d70a18dfe -->
# Unter der Haube: was passiert, wenn ein Reviewer scheitert

## whatItIs

Sechs benannte Ausgänge und niemals eine stille Null: geantwortet, ins Timeout gelaufen, mit Fehlercode beendet, ins Ratenlimit gelaufen, nicht startbar, oder mit etwas geantwortet, das sich nicht parsen lässt. Eine Runde, die mit vier von sechs Reviewern durchlief, sagt genau das — mit Namen.

## why

Ein Panel, das nicht reviewt hat, ist kein Panel, das zugestimmt hat. Jede unvollständige Runde meldet sich als unvollständig, und der Reviewer-Satz im Panel nennt, wer scheiterte und warum.

## setup

Nichts einzustellen. Ein Reviewer im Ratenlimit wird nach einer Pause genau einmal wiederholt — es sei denn, der Hersteller hat gesagt, das Limit gelte für den TAG, und das heilt keine Wiederholung.

**Ein Hersteller, der sagt, WANN sein Kontingent zurückkommt, wird beim Wort genommen.** Antigravity antwortet *Resets in 88h49m9s*: Liegt das jenseits dessen, was vom eigenen Zeitlimit des Reviewers übrig ist, wird er gar nicht wiederholt — ein Start, und die Absage in den Worten des Herstellers. Eine kurze genannte Wartezeit innerhalb des Limits wird weiterhin abgewartet. Der Zeitpunkt wird ins Ausgabenprotokoll geschrieben, und die Zeile des Herstellers im Block **Rounds** sowie seine Modellkarte zeigen *quota out — resets in 89 h (Wed 04:49)*, bis die Zeit vorbei ist oder ein späterer Lauf der Zeile antwortet. Auf einem Team-Server wird das Konto bis dahin geparkt: die Ansicht Team servers sagt *all 2 rate-limited, they come back by themselves — the first in 89 h (…)*, und ein dahinter wartendes Review nennt nach seinem Platz in der Warteschlange, wann das erste Konto zurückkommt.

## usage

Eine Absage trägt die eigenen Worte der CLI, nach Inhalt gewählt und nicht nach Position: die erste Zeile, die einen Fehler ankündigt, vorbei an Stack-Frames und Versionsbannern. Für fünf bekannte Absagen — geschlossene CLI, nicht vertrautes Verzeichnis, fehlende Binärdatei für die Plattform — wird gesagt, WAS ZU TUN IST, und danach die eigene Zeile der CLI, die es sagte, ohne Geheimnisse (ganz im Ledger und im Log, im Satz des Panels auf 160 Zeichen gekürzt).

## whatCanGoWrong

Eine Antwort, die sich nicht parsen ließ, wird unter `unparseable/` im Datenverzeichnis gespeichert, und die Absage nennt die Datei. Das kam daher, dass dieselbe Antwort, von Hand nachgestellt, sauber durchlief — die Meldung nannte also ein Symptom, das sich nicht untersuchen ließ.
