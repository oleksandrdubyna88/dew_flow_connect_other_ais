<!-- en: 04cc8e9c9ef0 -->
<!-- words: Gate, Kontrollpunkt, Urteil, Runde, Schwelle, Runden, Befunde, proceed, revise, good enough, not reviewed, gut genug, nicht geprüft, Planprüfung, Code-Prüfung, ablehnen, verdict -->
# Das Gate: Runden, Urteile und Schwellen

## whatItIs

Das Gate ist der Kontrollpunkt, an dem Modelle anderer Firmen die Arbeit Ihrer KI prüfen. Es sieht sich den Plan an, bevor die Arbeit beginnt, und den Code, bevor Sie ihn bekommen.

Eine solche Prüfung ist eine Runde. In einer Runde lesen alle gewählten Prüfer dasselbe Material, mehrere davon gleichzeitig. Jeder antwortet mit einer Liste von Befunden. Dann beantwortet Ihre KI jeden Befund: Sie nimmt ihn an, oder sie lehnt ihn mit einem Grund ab.

Jede Runde endet mit einem Urteil:

- `proceed` (weiter): Es sind nur noch wenige wichtige Befunde übrig, nicht mehr als erlaubt. Die Stufe ist bestanden.
- `revise` (überarbeiten): Es sind zu viele wichtige Befunde übrig. Ihre KI behebt die angenommenen und startet die Runde noch einmal.
- `good_enough` (gut genug): Die Runden sind aufgebraucht, und es sind noch Befunde übrig. Die Arbeit geht weiter. Ihre KI übernimmt die Befunde, die stimmen, lehnt die anderen ab und soll Ihnen sagen, welche und warum.
- `not_reviewed` (nicht geprüft): Kein Prüfer hat geantwortet. Die Arbeit geht weiter, aber sie wurde nicht geprüft. Das gilt nie als bestanden.

Diese Prüfungen warten nie auf Sie. Das Urteil steht im Protokoll. Nach `good_enough` und `not_reviewed` ist Ihre KI angewiesen, das in ihrer Zusammenfassung zu sagen.

## why

Ihre KI kann ihren eigenen Plan schlecht beurteilen. Ein Modell einer anderen Firma macht andere Fehler und sieht darum andere Probleme.

Eine Prüfung könnte ewig weitergehen, denn irgendein Befund findet sich immer. Darum legen Sie vorher zwei Zahlen fest: wie viele Runden eine Rolle bekommt und wie viele Befunde noch in Ordnung sind.

## setup

Das Gate funktioniert ohne jede Einstellung, sobald bei einem Modell ein Häkchen für Prüfungen gesetzt ist. Um die Zahlen zu ändern, öffnen Sie **Settings** (die Einstellungen), dann **Reviews** (Prüfungen), dann **Stages** (Stufen). Jede Stufe hat für jede ihrer Rollen einen Kasten. Eine Rolle ist eine Frage an die Prüfer, zum Beispiel Architecture (Architektur) oder Security & reliability (Sicherheit und Zuverlässigkeit).

![stages] Die Code-Stufe im Tab Stages. Jede Rolle hat ihre eigenen zwei Zahlen

- **Rounds** (Runden): wie viele Runden diese Rolle bekommt, von 1 bis 6. Wenn Sie nichts ändern, ist es 1, bei der Feature-Prüfung 2.
- **Passes at or under** (bestanden bis zu dieser Zahl): wie viele wichtige Befunde dieser Rolle übrig bleiben dürfen. Wenn Sie nichts ändern, sind es 6 für den Plan und 5 für jede andere Rolle. Bei 0 besteht die Rolle nur, wenn nichts Wichtiges übrig ist.
- **What a reviewer gets** (was ein Prüfer bekommt) gilt für die Runden über Code und Tests: **Fast — diffs only** (schnell, nur die Änderungen) schickt die Änderung, den Plan und die Regeln des Projekts. **Full — with the code** (vollständig, mit dem Code) gibt einem Prüfer, der als Terminalprogramm läuft, zusätzlich eine Kopie der committeten Dateien nur zum Lesen.

Um eine Rolle auszuschalten, öffnen Sie **Reviews**, dann **Roles & prompts** (Rollen und Prompts), und entfernen Sie ihr Häkchen bei **Active** (aktiv). Eine ausgeschaltete Rolle wird nicht gefragt und zählt nicht. Die Zahlen der Rolle bleiben gespeichert. Die letzte aktive Rolle einer Stufe lässt sich nicht ausschalten, weil die Stufe dann keinen Prüfer hätte.

Im Tab **The gate** gibt es eine Liste mit dem Namen **When the rounds run out** (wenn die Runden aufgebraucht sind). Sie hat derzeit keine Wirkung. Das aktuelle coai-mcp liest sie nicht. Egal was Sie dort wählen, das Gate verhält sich so, wie es in diesem Artikel steht.

![when-rounds-run-out] Der Tab The gate. Die erste Liste hat keine Wirkung, im zweiten Feld steht, woher die gemeinsamen Regeln Ihres Teams kommen

## usage

Sie müssen nichts anklicken. Ihre KI ruft das Gate selbst auf, wenn Ihre Anweisungen es ihr sagen. Die Reihenfolge ist immer dieselbe:

- Sie schreibt einen Plan und ruft `review_plan` auf. Der Plan muss in zwei Zeilen sagen, ob die Arbeit die Oberfläche ändert und ob sie den Aufbau ändert. Ein Plan ohne diese Zeilen wird abgelehnt.
- Sie beantwortet jeden Befund mit `resolve`. Eine Ablehnung ohne Grund wird nicht angenommen. Auch wenn es keinen Befund gab, endet die Stufe erst mit diesem Aufruf.
- Ändert der Plan etwas daran, was man sieht oder wie die Teile des Produkts zusammenpassen, zeichnet Ihre KI zwei oder drei Varianten, und Sie wählen eine. Siehe den Artikel über das Design-Gate und das Architektur-Gate.
- Sie macht die Arbeit, committet sie und ruft `review_code` auf. Gelesen werden nur committete Änderungen. Solange die Planstufe offen ist, wird der Aufruf abgelehnt.
- Sie beantwortet wieder die Befunde. Bei `revise` repariert sie den Code, committet und ruft `review_code` noch einmal auf.

So werden die Befunde gezählt:

- Es zählen nur Befunde mit dem Vermerk blocking (blockierend) oder major (wichtig). Befunde mit minor (gering) oder nit (Kleinigkeit) halten eine Stufe nie auf.
- Nennen zwei Prüfer dasselbe Problem, zählt es einmal.
- Ein Befund zählt für die Rolle, die ihn gemeldet hat. Eine Stufe ist bestanden, wenn keine Rolle über ihrer eigenen Zahl liegt.
- Ein Befund, der mit einem Grund abgelehnt wurde, zählt nicht noch einmal, außer ein Prüfer bringt ein neues Argument.

Jede Runde mit ihren Befunden und den Antworten können Sie in **Show review rounds** (Prüfrunden anzeigen) lesen.

## whatCanGoWrong

- **`review_code` wird abgelehnt.** Die Antwort sagt, warum. Meistens sind die Befunde der letzten Runde nicht beantwortet, eine Variante ist noch nicht gewählt, die Änderung ist nicht committet, oder der Text über den Zweck ist zu kurz.
- **Das Urteil ist `not_reviewed`.** Kein Modell hat geantwortet. Sehen Sie sich die Runde im Protokoll an: Dort steht jeder Prüfer und warum er ausgefallen ist. Ein häufiger Grund ist eine abgelaufene Anmeldung: Melden Sie sich neu an. Die nächste Runde benutzt das Modell wieder. Soll derselbe Code noch einmal geprüft werden, bitten Sie Ihre KI, `review_code` mit `again: true` aufzurufen. Bei einem Plan bitten Sie sie, eine neue Sitzung auf einem neuen Branch zu öffnen.
- **Jede Prüfung endet mit `good_enough`.** Bei nur einer Runde gibt es keinen zweiten Versuch. Geben Sie der Rolle eine Runde mehr oder eine höhere Zahl bei **Passes at or under**. Bitten Sie Ihre KI auch, falsche Befunde schon in der ersten Runde abzulehnen. Nimmt sie alles an, ändert sich der Plan oder der Code jedes Mal, und neue Befunde tauchen auf.
- **Code, der nach der letzten Runde kam, wurde nicht gelesen.** Ist die Stufe beendet, kann Ihre KI den neuen Code committen und `review_code` mit `again: true` aufrufen.
- **Die Rolle Conventions (Konventionen) lief nicht.** Sie wird übersprungen, wenn das Repository keine geschriebenen Regeln hat und auch die gemeinsamen Regeln Ihres Teams nicht gelesen werden können.
