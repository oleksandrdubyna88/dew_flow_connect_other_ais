<!-- en: 2e863d451653 -->
# Design- und Architektur-Gates

## whatItIs

Zwei Gates zwischen Plan und Code, für eine Änderung, die Sie sehen möchten, bevor sie gebaut wird. An einem Gate zeichnet Claude 2–3 Varianten der Änderung neben *Today* — Bildschirme für Design, Diagramme für Architektur — und Sie oder die Modelle wählen eine. Die Seitenleiste führt ihre Dateien unter **Design gates** und **Architecture gates** auf.

## why

Ein Plan in Worten zeigt nicht, wie ein Bildschirm aussehen wird oder wie die Teile zusammenhängen. Zwischen Zeichnungen zu wählen, bevor der Code geschrieben ist, ist billiger, als den Code später zu ändern.

## setup

Ein Plan, der an `review_plan` geht, muss zwei Zeilen enthalten: `UI change: yes|no — <reason>` und `Architecture change: yes|no — <reason>`. Ein Plan ohne sie wird vor der ersten Runde abgelehnt.

In Settings hat **Reviews › Stages** zwei Auswahlen: **Design gate** und **Architecture gate**. Bei **Wait for me** (Standard) wartet der Agent auf Sie. Bei **Let the models pick** wählt jeder Prüfer des Gates mit einer Begründung: Die Wahl wird nur gespeichert, wenn alle antworten und sich einig sind; sonst bekommen Sie eine Benachrichtigung und wählen selbst.

Darunter steht **Language of the gate texts** (`coai.gateLanguage`): Englisch, Russisch, Ukrainisch, Deutsch oder Spanisch. Das ist die Sprache der Schaltflächen, der Überschriften und der Erklärungen des Agenten. Wörter in einer Zeichnung bleiben wie im Produkt. Die Einstellung gilt ab der nächsten Datei, die Claude zeichnet, ohne Neustart. Eine schon gezeichnete Datei behält ihre Sprache, aber die Schaltflächen um sie herum ändern sich, wenn Sie sie erneut öffnen.

## usage

Wenn der Plan yes sagt, geht die Sitzung nach der Planphase zum Architektur-Gate (wenn Architektur yes ist), dann zum Design-Gate (wenn UI yes ist) und erst danach zur Codeprüfung. An einem Gate zeichnet Claude die Varianten, coai prüft die Datei, Modelle anderer Anbieter prüfen sie einmal (`review_variants`), der Agent bessert sie nach und zeigt sie (`show_variants`), und dann wählen Sie oder die Modelle.

Jeder Abschnitt der Seitenleiste zeigt nur die Dateien, die auf Sie warten, unter dem Namen der Terminalsitzung, deren Agent fragt, die neuesten zuerst. Die übrigen, zuletzt entschiedenen, stehen im Tab **Gates** von **Show review rounds**: wann, Titel, was von wem gewählt wurde — von Ihnen oder den Modellen — oder *Redraw asked* oder *Models picking*. Klicken Sie dort auf einen Titel, um alle angebotenen Varianten mit Aufwand und Risiko und Ihre Notiz zu sehen. ⟳ im Tab liest alle Seiten neu, auch die Server, die in Ihren Terminals offen sind. **Open** zeigt die Datei in einem VS-Code-Panel.

Beide Seiten sehen gleich aus. Die Zeile über der Zeichnung hat einen Tab je Variante (**1**, **2**, **3**), **Compare** für zwei beliebige nebeneinander und **All** für alle, und **Today**, wenn es die Sache schon gibt. Ein Design öffnet sich mit Variante 1, eine Architektur mit **All**, eine entschiedene Datei mit der gewählten Variante. Neben den Tabs stehen die Liste der Bildschirme, **Interact** und **Move**, die Änderungsmarken (neu, geändert, entfernt) und der Zoom, der alle Zeichnungen gemeinsam bewegt. **Narrow** und **Wide** öffnen rechts die Erklärungen: das Problem, was sich ändert, die Varianten mit Vor- und Nachteilen, Aufwand und Risiko, den Vergleich und die Prüfung. **Recommended** markiert eine Variante, und ihre Karte sagt, warum. **Wide** stellt die Varianten und den Vergleich in eine eigene Spalte; ein schmales Panel hat eine Spalte. Die aktive Breite noch einmal drücken blendet die Texte aus. Das Zahnrad daneben merkt sich, wie die Texte beim Öffnen eines Gates sind und ob die Bildschirme einer Zeichnung eine Liste oder Knöpfe in einer eigenen Zeile sind. Dieselben zwei stehen in den Einstellungen unter **Reviews › Stages**. Eine Datei, die ein älteres coai gezeichnet hat, behält ihr Aussehen. Jeder Block eines Diagramms hat einen Hinweistext.

Die obere Zeile des Panels hat den Titel, eine Schaltfläche je Variante, **Neither** (braucht eine Notiz: was die neuen Zeichnungen anders machen müssen), **Add a note** und **Send**; rechts stehen die Nummer der Datei, **Go to …** und die Symbole für eine gespeicherte Kopie und für Vollbild. Ein Klick auf die Nummer kopiert sie. **Go to …** kopiert sie auch und zeigt das Terminal des Agenten, der fragt, oder verbindet seine gespeicherte Sitzung: Fügen Sie die Nummer dort ein, um vor oder nach der Wahl über die Datei zu sprechen. Kennt coai das Terminal nicht, ist die Schaltfläche aus. Ein langer Name wird gekürzt, ganz steht er im Tooltip. Nichts ist vorausgewählt. Nach der Wahl bleiben die Schaltflächen, alle aus, die gewählte markiert, dazu wer gewählt hat und, wenn der Server es weiß, wann; **Note** öffnet die Notiz. Danach lesen die Codeprüfer die gewählte Variante und Ihre Notiz zusammen mit dem Umfang der Aufgabe.

**Screenshots in der Notiz.** Klicken Sie auf **Notiz hinzufügen**: Sie öffnet sich als Spalte rechts. **Strg+V** fügt dort einen Screenshot ein, und das Feld darunter ist für das, was Sie damit meinen. Eine Notiz fasst bis zu 5 Bilder (PNG, JPEG, GIF oder WebP), je 5 MB und zusammen 12 MB. Ein Klick auf ein Bild zeigt es groß, ✕ entfernt es, und sein Text kommt in die Notiz. Der Agent bekommt Ihre Worte und die Bilder als Dateien, die Prüfer die Worte und die Anzahl der Bilder. Bis Sie auf **Senden** klicken, sind die Bilder nur in diesem Panel: Wenn Sie es schließen, sind sie weg.

## whatCanGoWrong

**This file is no longer current** — eine Wahl für eine Datei, die schon ersetzt wurde, wird abgelehnt.

**Update coai-mcp to see gate files** in beiden Abschnitten heißt, dass das installierte `coai-mcp` zu alt ist.

Nichts in einer Zeichnung kann ausgeführt werden: coai baut sie nach einer Positivliste neu auf und zeigt sie in isolierten Frames.

**Aktualisieren Sie coai-mcp auf …, um Bilder zu senden** heißt, dass das `coai-mcp` jener Seite für Bilder zu alt ist; eine Notiz in Worten geht trotzdem. Ein Server, den coai nur über CredsForDevs erreicht, nimmt keine Bilder an.
