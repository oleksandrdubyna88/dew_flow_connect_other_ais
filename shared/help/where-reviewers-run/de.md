<!-- en: 449f774a3d5c -->
# Unter der Haube: wo ein Reviewer wirklich läuft

## whatItIs

Ein Plan- oder Code-Reviewer läuft standardmäßig in einem leeren Verzeichnis, auf der Plan-Stufe wie auf der Code-Stufe. Der Schalter der Code-Stufe — was ein Reviewer bekommt — hat zwei Stellungen: Fast gibt ihm den zusammengesetzten Prompt und nichts zu erkunden; Full gibt einem Reviewer, der Dateien liest (eine CLI), zusätzlich eine nur lesbare Kopie der im Branch committeten Dateien. Die Kopie enthält keine git-Historie, keine .env-Dateien und keine Dateien, die ein KI-Werkzeug konfigurieren (AGENTS.md, CLAUDE.md, .claude, .codex und ähnliche); der geprüfte Branch kann seinen Reviewer also nicht konfigurieren, und die Regeln des Projekts stehen im Prompt. Am Design-Gate und am Architektur-Gate gilt der Schalter nicht: ein solcher Reviewer bekommt die Kopie in beiden Stellungen, um die Zeichnungen mit dem Produkt abzugleichen. Lässt sich die Kopie nicht anlegen, läuft die Runde ohne sie und nennt den Grund.

## why

Fast ist die Voreinstellung, weil es gemessen und nicht bevorzugt wurde. Auf einem Commit ließ das Wegnehmen des Checkouts jedes gehostete Modell MEHR nützliche Fehler finden — von vier auf acht, von sechs auf zehn, von sechs auf sieben —, bei der Hälfte bis einem Drittel der Eingabe-Token, ohne einen einzigen falschen Befund, und drei echte Fehler kamen zum Vorschein, die kein Lauf MIT Checkout erreicht hatte. Ein Reviewer, dem man ein Repository gibt, verwendet seine Aufmerksamkeit darauf, zu entscheiden, wo er hinsieht; ein Reviewer, dem man ein Diff gibt, liest das Diff. Auf der Plan-Stufe war die Wirkung noch krasser: acht Minuten und immer noch am Laufen, bei einem Dokument von fünfzehn Kilobyte.

## setup

Nichts einzustellen. Die Worktrees liegen im Datenverzeichnis des Servers und werden beim Öffnen einer Sitzung aufgeräumt, sodass eine abgebrochene Runde nichts hinterlässt. Full kostet eine Kopie der Dateien pro Runde; Fast keine.

## usage

Was der Prompt enthält, ändert sich zwischen beiden nicht: das Diff und die aufgeschriebenen Regeln dieses Projekts stellt der Server in jedem Fall zusammen, der einzige Unterschied ist also, ob es ein Repository gibt, in das man abschweifen kann. Wählen Sie Full, wenn die Bedeutung einer Änderung von Aufrufern abhängt, die das Diff nicht zeigt — und wissen Sie, dass es auf dem gemessenen Commit weniger fand. Die Plan-Stufe hat keinen Schalter, und ihr Preis, im Klartext: ein Plan-Reviewer kann nicht prüfen, ob ein Verweis der Form `file.cs:line` im Plan echt ist.

## whatCanGoWrong

Der eine Wiederholungsversuch, den ein Reviewer bekommt, läuft aus demselben Grund ebenfalls in einem leeren Verzeichnis: die Reparatur bittet um die Antwort im Schema, nicht um weitere Erkundung. Ihm das Checkout erneut auszuhändigen war das, was eine von drei Code-Runden einen Reviewer kostete.
