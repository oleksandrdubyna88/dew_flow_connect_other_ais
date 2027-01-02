<!-- en: 92d9de28c0ff -->
<!-- words: Limit, Grenze, Zeitlimit, Zeitüberschreitung, timeout, Minuten, gleichzeitig, parallel, pro Anbieter, Rundenlimit, abgebrochen, rate limit, zu viele Anfragen, langsam, Wellen, Reviewers at once, Per vendor -->
# Limits: wie viele Prüfer gleichzeitig laufen und wie lange jeder brauchen darf

## whatItIs

Unter **Reviews › Limits** stehen vier Zahlen. Sie legen fest, wie viele Prüfer gleichzeitig laufen und wie lange sie brauchen dürfen.

![limits] Die vier Limits mit ihren Standardwerten.

## why

Eine Runde kann viele Prüfer starten: jedes Modell mal jede Prüfrolle. Vier Rollen für Code und zwei Modelle ergeben acht. Würden alle acht auf einmal starten, wäre Ihr Rechner langsam, und die Anbieter würden einige davon ablehnen.

## setup

Für die meisten sind die Standardwerte richtig.

- **Reviewers at once** (Prüfer gleichzeitig): 3. So viele laufen zur selben Zeit, alle Anbieter zusammen.
- **Per vendor** (pro Anbieter): 2. So viele davon dürfen zu einem Anbieter gehören. Damit kann ein langsamer Anbieter nicht alle Plätze belegen.
- **Reviewer timeout, minutes** (Zeitlimit für einen Prüfer, in Minuten): 10. Nach dieser Zeit wird ein Prüfer beendet, und die Runde geht ohne ihn weiter.
- **Round limit, minutes** (Limit der Runde, in Minuten): 0. Das Limit für die ganze Runde. 0 heißt, dass coai es selbst ausrechnet. Die Zeile unter dem Feld zeigt, wie viel das ungefähr ist.

coai rechnet in Wellen. Acht Prüfer, drei auf einmal, ergeben drei Wellen. Jede Welle darf so lange dauern wie das Zeitlimit für einen Prüfer, also beträgt das Limit dreimal zehn Minuten. Eine kleine Zahl bei **Per vendor** kann mehr Wellen nötig machen. Die meisten Runden sind viel früher fertig.

Eine Änderung gilt ab der nächsten Runde.

## usage

- **Erhöhen Sie Reviewers at once** auf einem starken Rechner, wenn die Runden zu lange dauern.
- **Senken Sie diese Zahl**, wenn Ihr Rechner während einer Runde langsam wird.
- **Senken Sie Per vendor**, wenn ein Anbieter oft zu viele Anfragen meldet.
- **Erhöhen Sie Reviewer timeout**, wenn ein gutes Modell oft beendet wird, bevor es fertig ist.

Ein Modell kann ein eigenes Zeitlimit haben: **Give up on one answer after, minutes** (nach so vielen Minuten nicht mehr auf eine Antwort warten) auf seiner Karte unter **Models**. Es gilt dann anstelle von Reviewer timeout. Ein Modell mit API-Schlüssel hat **max review time (minutes)** (längste Prüfzeit in Minuten); diese Zeit umfasst seine ganze Arbeit in einer Feature-Prüfung; in anderen Prüfungen gilt Reviewer timeout. Steht in **Round limit, minutes** eine 0, richtet sich das Limit der Runde nach der längsten Zeit, die ein Modell der Runde hat, in der Regel bis höchstens acht Stunden. Haben Sie selbst ein Limit eingetragen, erhöhen Sie es ebenfalls. Die Zeile unter dem Feld rechnet diese Zeit eines Modells mit API-Schlüssel nicht mit und warnt Sie deshalb nicht.

Für Modelle auf Ihrer eigenen Grafikkarte gilt eine andere Regel: Jede Engine, zum Beispiel Ollama, bekommt immer nur einen Prüfer auf einmal. Den anderen nehmen diese Modelle keinen Platz weg. Auch Kimi bekommt nur einen Prüfer auf einmal.

## whatCanGoWrong

**Im Ergebnis steht, dass einem Prüfer die Zeit ausging.** Die Runde gibt trotzdem ein Urteil und nennt, wer gefehlt hat. Erhöhen Sie **Reviewer timeout, minutes**, oder senken Sie den Denkaufwand des Modells. Hat niemand rechtzeitig geantwortet, lautet das Urteil `not_reviewed` (nicht geprüft). Die Prüfung ist damit nicht bestanden.

**In der Zeile unter Round limit steht „shorter than one reviewer's … min — reviewers will be cut off“ (kürzer als das Zeitlimit eines Prüfers, Prüfer werden abgebrochen).** Ihre Zahl ist zu klein. Prüfer, die nicht fertig sind, werden beendet, und was sie gefunden haben, ist verloren. Setzen Sie das Limit wieder auf 0.

**Eine Runde dauert sehr lange.** Öffnen Sie **Show review rounds** (Prüfrunden anzeigen), um zu sehen, welches Modell langsam ist. Schalten Sie es aus, oder geben Sie ihm ein eigenes Zeitlimit.
