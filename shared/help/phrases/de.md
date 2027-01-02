<!-- en: 65bb17f4d5b3 -->
<!-- words: Phrase, Phrasen, Zwischenablage, Knopf, Textbaustein, Satz, kopieren, einfügen, immer wieder tippen, Prompt, phrases, snippet -->
# Phrases: Sätze, die Sie nicht mehr neu tippen

## whatItIs

Eine Liste von Sätzen, die Sie sich aufheben. Jeder ist ein Knopf im Abschnitt **Phrases** (Textbausteine) der coai-Seitenleiste. Ein Klick, und der Satz liegt in der Zwischenablage.

![section] Der Abschnitt Phrases. Jeder Knopf kopiert seinen eigenen Satz; der letzte öffnet die Liste.

## why

Manche Anweisungen tippt man viele Male am Tag: Erkläre das, führe die Tests aus, mach einen Pull Request. Ein Knopf ist schneller, und der Wortlaut ist jedes Mal derselbe.

## setup

Klicken Sie in dem Abschnitt auf **Edit phrases…** (Textbausteine bearbeiten), oder führen Sie in der Befehlspalette **ConnectOtherAIs: Edit phrases** aus.

- **Add a phrase** (Textbaustein hinzufügen) legt eine neue Zeile an.
- **Name** ist das, was auf dem Knopf steht. Bleibt das Feld leer, zeigt der Knopf die erste Zeile des Textes.
- **What it copies** (was kopiert wird) ist der Satz selbst. Er darf viele Zeilen haben.
- **Remove** (entfernen) nimmt eine Zeile weg.

Alles wird beim Tippen gespeichert. Nach der Installation sind sieben Beispiele da: Ändern oder entfernen Sie sie.

![editor] Der Tab, in dem Sie die Liste bearbeiten. Die Farbe einer Zeile ist die Farbe ihres Knopfes.

## usage

Klicken Sie auf einen Textbaustein, dann in das Feld, in dem Sie schreiben, und fügen Sie ihn mit `Ctrl+V` (Strg+V) ein. Der Text kommt genau so an, wie Sie ihn geschrieben haben, mit seinen Leerzeichen und Zeilen.

Die Liste ist eine Ihrer VS-Code-Einstellungen, `coai.phrases`. coai legt eine Kopie in seinem Datenordner ab, darum stehen dieselben Textbausteine auch in der coai-Leiste über dem Eingabefeld von Claude Code. An einen Prüfer oder einen Team-Server werden sie nicht geschickt.

## whatCanGoWrong

**Ein Textbaustein fehlt.** Steht in **What it copies** kein Text, wird die Zeile nicht gespeichert, auch wenn sie einen Namen hat.

**Die Seite meldet, dass der Textbaustein nicht gespeichert werden konnte.** Sie zeigt den Grund und behält, was Sie getippt haben. Meistens ist das Fenster älter als die Erweiterung: Laden Sie das Fenster neu, und versuchen Sie es noch einmal.

**Nach einem Klick erscheint in Claude Code nichts.** Der Knopf kopiert nur. Fügen Sie den Text selbst ein: coai tippt nie etwas in Ihre Sitzung.
