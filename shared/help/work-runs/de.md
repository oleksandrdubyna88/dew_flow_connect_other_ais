<!-- en: ed44bba8e961 -->
<!-- words: start_work, work_status, work_cancel, Arbeitslauf, Lauf, parallel, Storys, über Nacht, von selbst, automatisch, Branch, Zusammenführen, Merge, fortsetzen, anhalten, good_enough, partial, work run -->
# Arbeitsläufe: ein ganzer Plan, von selbst gebaut

## whatItIs

Sie geben coai einen fertigen Arbeitsplan, und es baut die Storys nacheinander oder einige zugleich. Es testet jede, lässt sie von anderen Modellen prüfen und führt die guten auf einem eigenen Branch zusammen.

![flow] Zeichnung: der Weg jeder Story in einem Lauf.

Ein Lauf geht weiter, auch wenn Sie VS Code oder Ihre KI schließen. Ihre KI startet ihn und fragt seinen Stand ab, mit drei Werkzeugen: `start_work`, `work_status` und `work_cancel`.

## why

Ein Plan mit zwanzig Storys dauert Stunden, und jemand müsste jede einzeln starten. Ein Lauf braucht niemanden. Am Morgen haben Sie einen Branch zum Ansehen und eine Liste dessen, was nicht geklappt hat.

## setup

- **Linux oder WSL**, mit `systemd` 254 oder neuer. Direkt unter Windows und unter macOS starten die Aufträge, die Code schreiben, nicht.
- **Ein Arbeitsplan** im Projekt, in git gespeichert, den `validate_work` für gültig hält. Siehe „Arbeitspläne“.
- **Ein genehmigter Plan.** Ihre KI schickt den Ordner mit dem Plan zuerst an `review_plan`. Eine Story, die nicht geprüft wurde, startet nicht.
- **Modelle für die Aufträge** und ein Schlüssel, wenn sie mit Claude laufen. Siehe „Aufträge für Rollen“ und „Toolchains“.
- **Tests ohne Fehler.** coai führt zuerst die Prüfbefehle Ihres Projekts aus. Schlagen sie schon fehl, bevor etwas geändert wurde, endet der Lauf sofort.

## usage

Bitten Sie Ihre KI einfach mit Ihren eigenen Worten darum.

![talk] Zeichnung: in Claude Code einen Lauf starten und nach ihm fragen.

- **Starten**: „Baue Epoche 1 dieses Plans mit `start_work` von coai.“ Es kann auch ein einzelnes Epic oder eine einzelne Story sein. Die Antwort enthält die ID des Laufs. Ihre KI braucht sie, um später nach dem Lauf zu fragen, heben Sie sie also auf.
- **Wie viele zugleich**: Sagen Sie „höchstens zwei gleichzeitig“. Möglich sind eine, zwei oder drei; in WSL laufen nie mehr als zwei. Sagen Sie nichts, entscheidet coai danach, wie leistungsfähig der Computer ist. Zwei Storys laufen nur dann zusammen, wenn der Plan beide als parallel kennzeichnet, keine die andere braucht, sie verschiedene Dateien ändern und der Computer noch genug Leistung frei hat.
- **Wie lange**: Ein Lauf darf 8 Stunden dauern. Sie können auch eine andere Zeit nennen, bis zu 24 Stunden.
- **Nachfragen**: „Wie weit ist der Lauf?“ Die KI ruft `work_status` auf. Das nennt den Stand jeder Story und warum eine nicht geklappt hat.
- **Anhalten**: „Halte den Lauf an.“ Die KI ruft `work_cancel` auf. Was schon gemergt ist, bleibt.

**Der Branch.** Das Ergebnis ist auf dem Branch `work/<feature>/<epoch>`. coai pusht ihn nicht, macht keinen Pull Request und rührt Ihren eigenen Branch nicht an. Sehen Sie ihn sich an, und mergen Sie ihn selbst.

**Was die Prüfer finden.** Ihre KI kann die Befunde beantworten, während der Lauf weitergeht. Antwortet eine Minute lang niemand, entscheidet stattdessen ein Modell der Rolle **orchestrator** (Koordinator). Nach drei vergeblichen Versuchen oder zehn Minuten geht die Story mit offenen Befunden weiter, und coai sagt Ihnen das.

**Nach einem Stopp weitermachen.** Bitten Sie Ihre KI, denselben Teil des Plans noch einmal zu starten. Storys, die schon auf dem Branch sind, werden nicht noch einmal gebaut. Der neue Lauf liest den Plan und den Code aus seinem eigenen Branch. Committen Sie eine Reparatur also auf diesen Branch, und wechseln Sie in Ihrem Ordner danach auf einen anderen.

## whatCanGoWrong

**Der Lauf endet mit `partial` (teilweise).** Einige Storys sind nicht gemergt. Auch die Storys, die auf sie warten, werden ausgelassen, alle anderen laufen trotzdem. Fragen Sie bei jeder nach dem Grund, beheben Sie ihn, und starten Sie denselben Teil noch einmal:

- `failed` (fehlgeschlagen): Der Code hat seine Tests nicht bestanden, oder der Auftrag brach ab.
- `merge-conflict`: Zwei Storys haben dieselben Zeilen geändert.
- `candidate-red`: Die Tests schlagen fehl, wenn die Story mit den anderen zusammengeführt wird.
- `findings-accepted`: Ein Prüfer hat ein echtes Problem gefunden, das zuerst behoben werden muss.
- `gate-refused`: Die Code-Prüfung konnte nicht stattfinden.
- `blocked` (blockiert): Sie wartet auf eine Story, die nicht gemergt ist.

**Der Lauf endet sofort mit `base-red`.** Die Prüfbefehle Ihres Projekts schlagen schon ohne jede Änderung fehl. Reparieren Sie das zuerst.

**„the integration branch … is checked out“ (der Branch des Laufs ist ausgecheckt).** In einem Ihrer Ordner ist der Branch des Laufs ausgecheckt. Wechseln Sie in diesem Ordner auf einen anderen Branch, und starten Sie noch einmal.

**„is not bound to an approved plan“ (gehört zu keinem genehmigten Plan).** Der Plan wurde nicht geprüft, oder er wurde nach der Prüfung geändert. Bitten Sie Ihre KI, den Ordner mit dem Plan noch einmal prüfen zu lassen.

**Die Zeit ist um.** Der Lauf endet mit `timeout`. Was gemergt ist, bleibt, und Sie können denselben Teil noch einmal starten.

**Der Computer wurde ausgeschaltet.** Fragen Sie nach dem Stand des Laufs. coai räumt auf und zeigt die offenen Storys als `interrupted` (unterbrochen). Starten Sie dann denselben Teil noch einmal.
