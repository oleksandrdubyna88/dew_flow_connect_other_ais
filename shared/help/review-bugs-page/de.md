<!-- en: e8d08185a59f -->
# Die Seite Review bugs: behalten, verwerfen und den Code lesen

## whatItIs

**Review bugs**, im Abschnitt Bugz der Seitenleiste, öffnet eine Seite mit jedem Paar, das Collect erzeugt hat: eine Zeile pro Methode, eingeklappt, mit Schwere, Kategorie, Titel und Ihrer bisherigen Entscheidung — *undecided*, *kept* oder *dropped*. Die Zeile darüber sagt, wie viele noch auf Sie warten. Aufgeklappt zeigt eine Zeile, wo der Befund war und was die Reviewer gesagt haben, den Code Before und After, die Schaltflächen, die diesen Code öffnen, und **Your comment on this pair**.

## why

Ein Paar wird nur gesendet, wenn ein Mensch es behalten hat, und ein Mensch kann nur behalten, was er gelesen hat. Zweihundert Paare, jedes mit zwei Skeletten, sind eine Seite, die niemand durchscrollt — deshalb zeigt die Seite zuerst die LISTE und den Code, wenn Sie danach fragen, und jeder Weg zur echten Datei sagt, welche Revision es ist.

## setup

Nichts einzurichten. Die Schaltfläche ist gesperrt, bis Collect mindestens ein Paar erzeugt hat. **Which project** und **Which language**, über der Liste, grenzen sie auf je eines ein.

## usage

**Zeilen anhaken, dann gemeinsam entscheiden.** **Keep selected** und **Drop selected** entscheiden jede angehakte Zeile, **Clear selection** hakt alle ab, und das Kästchen in der Kopfzeile hakt jede Zeile an. **Expand all** und **Collapse all** klappen jede Zeile auf und zu; ein Klick auf die Kopfzeile eines Eintrags öffnet genau diesen.

**Real code** schaltet Before und After von den anonymisierten Skeletten auf die Methoden, wie sie wirklich sind. Das ist nur eine Ansicht: gesendet wird das Skelett, was immer dies zeigt.

**Drei Wege zum Code, und jeder sagt, welcher Code es ist.** **Open at <sha>** öffnet die Datei, wie sie in dem Commit war, den die Reviewer gelesen haben, nur lesbar, direkt aus git — auch wenn kein Branch diesen Commit mehr erreicht, was nach einem Squash-Merge der übliche Fall ist. **Open CURRENT (may differ)** öffnet die Datei, wie sie jetzt in Ihrem Arbeitsbaum ist — dort, wo eine Korrektur gemacht würde, und womöglich nicht mehr der Code, den die Reviewer gelesen haben. **Check out <sha> in a new window** checkt das ganze Repository in diesem Commit in einen eigenen Ordner aus; das ist langsamer, denn es ist ein echtes Checkout, und das erste holt auch die Submodule. **Who calls this?** fragt die Sprachunterstützung, wer die Methode aufruft und was sie aufruft — im CURRENT-Checkout, was die Schaltfläche sagt, bevor Sie sie drücken, denn die Zeile handelt von dem Commit, den die Reviewer gelesen haben.

**Your comment on this pair** reist mit dem Paar: er wird mit ihm an den Corpus-Server gesendet, öffentlich und nicht anonymisiert, genau so, wie Sie ihn getippt haben, bis zu tausend Zeichen. Sobald der Server das Paar hat, ist das Feld nur noch lesbar und sagt, wann es gesendet wurde.

## whatCanGoWrong

**Eine Seite, die die Paare nicht lesen konnte, sagt das**, mit dem Grund des Servers, und *Nothing has been collected yet* bedeutet etwas anderes — drücken Sie Collect. Die beiden schicken Sie an verschiedene Stellen, und deshalb sind sie nie derselbe Satz.

**Ein Kommentar ist öffentlich.** Er ist das Einzige auf dieser Seite, das so gesendet wird, wie Sie es geschrieben haben, statt anonymisiert, und die Zeile unter jedem Kommentarfeld sagt das. Ein Kommentar, den der Server nach dem Senden des Paares nicht gespeichert hat, wird an der Zeile benannt, mit dem Grund.

**Open at <sha>** wird nicht angeboten, wenn der Commit oder die Datei darin nicht gelesen werden kann, und die Zeile sagt daneben, warum, statt eine Schaltfläche anzubieten, die nichts öffnet.
