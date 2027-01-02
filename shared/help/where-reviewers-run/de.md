<!-- en: 7343a7bf6fd2 -->
<!-- words: schnell, vollständig, Checkout, Kopie, Ordner, Dateien, Diff, Änderungen, Arbeitsordner, nur lesen, Geheimnisse, .env, temporär, was ein Prüfer sieht, Datenschutz, fast, full, What a reviewer gets -->
# Unter der Haube: was ein Prüfer sehen kann

## whatItIs

Ein Prüfer bekommt normalerweise einen Text und sonst nichts: den Plan oder die Änderungen und dazu die Regeln Ihres Projekts. Ihren Ordner sieht er nicht.

Für Code können Sie ihm mehr geben: mit **What a reviewer gets** (was ein Prüfer bekommt) unter **Reviews › Stages** (Prüfungen › Stufen).

![choice] Die Auswahl für Code-Prüfungen.

## why

In unserem Test mit einer Änderung fand jedes Modell, das bei einem Anbieter läuft, mit dem Text allein mehr und las dabei nur ein Drittel bis die Hälfte der Token. Liegt das ganze Projekt offen vor ihm, verwendet ein Modell zu viel Kraft darauf, sich umzusehen.

Manchmal lässt sich eine Änderung aber nur zusammen mit dem Code um sie herum beurteilen. Dann helfen die Dateien.

## setup

- **Fast — diffs only** (schnell, nur die Änderungen): der Standard. Der Prüfer bekommt die Änderungen, den Plan und die Regeln des Projekts.
- **Full — with the code** (vollständig, mit dem Code): Ein Prüfer, der über eine CLI läuft, also über ein Terminalprogramm wie Claude Code oder Codex, kann zusätzlich eine Kopie der committeten Dateien Ihres Branches lesen. Ein Modell mit API-Schlüssel, ein lokales Modell und ein Modell auf einem Team-Server bekommen immer nur den Text.

Die Auswahl gilt ab der nächsten Runde.

## usage

**Was in der Kopie ist.** Nur Dateien, die auf dem Branch committet sind. Was Sie nicht committet haben, ist nicht dabei. Weggelassen werden außerdem: die Git-Historie, `.env` und `.env.local` und die Dateien, die einem KI-Werkzeug Anweisungen geben, zum Beispiel `AGENTS.md`, `CLAUDE.md`, `.claude` und `.codex`. So kann ein Branch seinem eigenen Prüfer keine Anweisungen geben. Auch Verknüpfungen zu anderen Dateien und große Dateien, die Git LFS nicht geholt hat, fehlen.

Die Kopie ist nur zum Lesen da. coai legt sie im Ordner für temporäre Dateien Ihres Systems an und löscht sie nach der Runde. Ihre eigenen Dateien ändert ein Prüfer nie.

**Was jede Stufe bekommt:**

- Plan und Dokumente: nur den Text.
- Code und Tests: was Sie hier gewählt haben.
- Feature: eine Übersicht des Codes mit den geänderten Teilen. Sind Rückfragen eingeschaltet, kann der Prüfer mehr vom committeten Code anfordern.
- Design-Gate und Architektur-Gate: Ein Prüfer mit CLI bekommt die Kopie, egal was Sie gewählt haben, damit er die Zeichnungen mit dem Produkt vergleichen kann.

**Wählen Sie Full**, wenn eine Änderung von Code abhängt, den sie selbst nicht zeigt, zum Beispiel davon, wer eine Funktion aufruft.

## whatCanGoWrong

**Ein Prüfer sagt, dass er eine Datei nicht findet oder eine Zeile nicht prüfen kann.** Mit **Fast** hat er keine Dateien. Wählen Sie für eine solche Prüfung **Full**. In der Planstufe gibt es diese Wahl nicht: Wer den Plan prüft, kann nicht nachsehen, ob eine dort genannte Datei existiert.

**Die Runde meldet, dass die Prüfer keine Kopie bekommen haben.** Die Runde lief nur mit dem Text, und die Antwort nennt den Grund. Zum Beispiel wird ein Projekt mit mehr als 50.000 Dateien oder 512 MB nicht kopiert. Außerdem braucht der Datenträger für temporäre Dateien 5 GB freien Platz.

**Ein Geheimnis, zum Beispiel ein Passwort, ist in einer anderen Datei committet.** Dann kann es in den Änderungen oder in der Kopie stehen. coai sucht in Ihren Dateien nicht nach Geheimnissen. Committen Sie keine Geheimnisse.
