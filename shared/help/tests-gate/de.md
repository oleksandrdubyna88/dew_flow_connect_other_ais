<!-- en: e29fdcb86568 -->
<!-- words: Tests, kritische Tests, zusätzliche Tests, Definition of done, fertig, Abnahme, review_tests, Testprüfung, manuelle Tests, manual tests, tests gate, critical, additional -->
# Das Test-Gate: Sind das die richtigen Tests?

## whatItIs

Das Test-Gate (der Kontrollpunkt für Tests) stellt Modellen anderer Firmen eine Frage: Ist das die kleinste Zahl von Tests, mit der die Arbeit noch sicher ist? Es kommt nach der Prüfung des Codes und vor dem Pull Request.

Ihre KI schickt drei Dinge: die Tests, die Definition of done (wann die Arbeit fertig ist) und die Abnahmeprüfungen. Jeder Test gehört zu einer von zwei Gruppen. Ein Test der Gruppe **Critical** (kritisch) schützt etwas, das nicht kaputtgehen darf. Ein Test der Gruppe **Additional** (zusätzlich) ist nützlich, aber die Arbeit ist auch ohne ihn sicher.

## why

Eine KI schreibt oft viele Tests, die dasselbe prüfen, und vergisst den einen, auf den es ankommt. Zu viele Tests laufen langsam und sind schwer zu ändern. Dieses Gate sucht nach fehlenden Tests und nach Tests, die niemand braucht.

## setup

Zu installieren ist nichts. Die Modelle, die Code prüfen, prüfen auch Tests. Ein Team-Server nimmt an diesem Gate nicht teil.

Öffnen Sie **Settings** (die Einstellungen), dann **Reviews** (Prüfungen), dann **Stages** (Stufen), und suchen Sie **Tests stage** (Teststufe).

![stage] Die Tests stage mit ihrer einzigen Rolle, The tests

- **Rounds** (Runden): wie viele Runden das Gate hat. Wenn Sie nichts ändern, ist es 1.
- **Passes at or under** (bestanden bis zu dieser Zahl): wie viele wichtige Befunde übrig bleiben dürfen. Wenn Sie nichts ändern, sind es 5.

Das Häkchen **Active** (aktiv) dieser Rolle lässt sich nicht entfernen, solange sie die einzige ihrer Stufe ist. Möchten Sie das Gate nicht, sagen Sie Ihrer KI, dass sie es nicht aufrufen soll. Nichts anderes wartet darauf.

## usage

Ihre KI ruft das Gate mit dem Werkzeug `review_tests` auf, wenn die Tests geschrieben und committet sind. Sie können auch mit eigenen Worten darum bitten, zum Beispiel: „Lass die Tests durch das Test-Gate laufen.“ Es braucht:

- **Die Tests**: von jedem Test den Namen, die Gruppe und die Datei, in der er steht, wenn es eine gibt.
- **Die Definition of done**: was erfüllt sein muss, wenn die Arbeit fertig ist, mit 200 Zeichen oder mehr.
- **Die Abnahmeprüfungen**: was am Ende sonst noch geprüft wird und von wem, Ihrer KI oder Ihnen. Die Liste darf leer sein. Eine Prüfung für Sie braucht einen Grund, warum kein Programm und keine KI sie machen kann. Sie sagt auch, was zu tun ist und was Sie sehen müssen. Vor einer Veröffentlichung sind höchstens 5 solche Prüfungen erlaubt, danach höchstens 2. Für mehr nennt Ihre KI einen Grund.

Der Server zählt die Tests, bevor ein Modell gefragt wird:

- Es gibt nie mehr Additional-Tests als Critical-Tests.
- Ab sechs Critical-Tests darf es höchstens halb so viele Additional-Tests geben. Sieben Critical-Tests erlauben drei Additional-Tests.

Stimmt die Zahl nicht, wird der Aufruf mit dem Grund abgelehnt. Eine Runde verbraucht das nicht. Stimmt die Zahl, sehen sich die Prüfer die drei Dinge und die committete Änderung an. Sie sagen, welcher Critical-Test nicht kritisch ist, was fehlt und welche Prüfung nichts bringt.

Ihre KI beantwortet jeden Befund. Die Urteile erklärt der Artikel über das Gate. Bei `revise` (überarbeiten) ändert sie die Tests, committet sie und ruft das Gate noch einmal auf.

Die Prüfungen für Sie kommen nach diesem Gate. Ihre KI zeigt sie im Abschnitt **Manual tests** (manuelle Tests) der Seitenleiste. Wie Sie sie beantworten, sagt der Artikel über manuelle Tests.

![round] Eine Runde des Test-Gates im Protokoll, mit einem angenommenen Befund (took) und einem abgelehnten (declined)

## whatCanGoWrong

- **Der Aufruf wird abgelehnt, weil die Code-Stufe offen ist.** Zuerst muss die Code-Prüfung beendet sein: Das letzte Urteil ist nicht mehr `revise`, und alle Befunde sind beantwortet.
- **Der Aufruf wird wegen einer Prüfung für Sie abgelehnt.** Ein Teil davon fehlt, zum Beispiel die Schritte oder der Grund. Ihre KI muss ihn ergänzen. Eine Prüfung, die schon auf Sie wartet, lässt sich nicht einfach aus der Liste weglassen.
- **Der Aufruf wird wegen der Zahl abgelehnt.** Ihre KI muss Additional-Tests löschen oder zusammenlegen, in den Dateien und in der Liste. Steht ein Test in der falschen Gruppe, korrigiert sie die Liste.
- **Beim Reparieren der Tests hat sich Code geändert.** Diese Änderung hat die Code-Runde nicht gesehen. Ihre KI beantwortet die Befunde zu den Tests und ruft dann `review_code` mit `again: true` auf.
- **Das Urteil ist `not_reviewed` (nicht geprüft).** Kein Modell hat geantwortet. Die Tests wurden nicht geprüft. Warum, steht bei der Runde im Protokoll. Beheben Sie die Ursache, und bitten Sie Ihre KI, `review_tests` noch einmal aufzurufen.
