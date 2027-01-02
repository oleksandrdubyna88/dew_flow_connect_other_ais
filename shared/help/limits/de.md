<!-- en: df1c48a51649 -->
# Grenzen: wie viele gleichzeitig und wie lange auf jeden gewartet wird

## whatItIs

**Reviewers at once** begrenzt den ganzen Fächer. **Per vendor** begrenzt einen Hersteller. **Reviewer timeout** — wie lange ein Reviewer laufen darf. **Round limit** — wie lange sie alle zusammen bekommen.

## why

Eine Code-Runde mit zwei Herstellern sind acht Prozesse, die in derselben Sekunde starten wollen: die vier mitgelieferten Code-Rollen mal zwei Hersteller. Ohne Grenze treffen genau hier Prozesslimits des Systems, die Lock-Dateien der CLIs und die Herstellerlimits gleichzeitig ein — und jedes sieht aus wie ein Timeout, solange es nicht beim Namen genannt wird.

## setup

Voreinstellung: drei gleichzeitig, zwei je Hersteller. Die Grenze je Hersteller existiert, weil ein Ratenlimit pro Hersteller gilt: eine einzige gemeinsame Grenze würde alle Plätze bereitwillig an einen vergeben.

Das Reviewer-Timeout sind zehn Minuten. Eine Code-Runde auf einem großen Diff braucht drei bis fünf.

Das Round limit begrenzt eine ganze Runde statt eines einzelnen Reviewers, und es steht standardmäßig auf 0 — das heißt, es wird ausgerechnet statt geraten. Eine Runde schickt Ihre Hersteller mal ihre Rollen durch die Grenze oben, braucht also so viele Wellen, wie diese Division ergibt, und jede Welle darf ehrlich ein volles Reviewer-Timeout dauern: drei Hersteller, vier Code-Rollen und eine Grenze von drei sind vier Wellen, vierzig Minuten. Setzen Sie eine Zahl, überschreiben Sie das. Setzen Sie eine kleine, schneiden Sie in Reviewer, die noch nicht fertig sind — sie werden abgebrochen, ihre Befunde gehen verloren, und die Runde wird ohne sie entschieden.

## usage

Erhöhen Sie die gemeinsame Grenze auf einer Maschine mit freien Kernen und senken Sie sie auf dem Notebook, auf dem Sie nebenher arbeiten. Wer in Herstellerlimits läuft, senkt die Grenze JE HERSTELLER.

## whatCanGoWrong

Das Timeout tötet den ganzen Prozessbaum, nicht nur die CLI: die Kindprozesse eines Reviewers überleben ihn nicht.
