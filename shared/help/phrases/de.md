<!-- en: 7d59515b2d56 -->
<!-- words: Phrase, Phrasen, Zwischenablage, Knopf, Textbaustein, Satz, kopieren, einfügen, immer wieder tippen, Prompt, phrases, snippet -->
# Phrases: Sätze, die Sie nicht mehr neu tippen

## whatItIs

Eine Liste von Sätzen, die Sie sich aufheben. Jeder ist ein Knopf im Abschnitt **Phrases** (Phrasen) der coai-Seitenleiste. Ein Klick, und der Satz liegt in der Zwischenablage.

![section] Der Abschnitt Phrases. Jeder Knopf kopiert seinen eigenen Satz; der letzte öffnet die Liste.

## why

Manche Anweisungen tippt man viele Male am Tag: Erkläre das, führe die Tests aus, mach einen Pull Request. Ein Knopf ist schneller, und der Wortlaut ist jedes Mal derselbe.

## setup

Klicken Sie in dem Abschnitt auf **Edit phrases…** (Phrasen bearbeiten), oder führen Sie in der Befehlspalette **ConnectOtherAIs: Edit phrases** aus.

- **Add a phrase** (Phrase hinzufügen) legt eine neue Zeile an.
- **Name** ist das, was auf dem Knopf steht. Bleibt das Feld leer, zeigt der Knopf die erste Zeile der Phrase.
- **What it copies** (was kopiert wird) ist der Satz selbst. Er darf viele Zeilen haben.
- **Remove** (entfernen) nimmt eine Zeile weg.

Alles wird beim Tippen gespeichert. Nach der Installation sind sieben Beispiele da: Ändern oder entfernen Sie sie.

![editor] Der Tab, in dem Sie die Liste bearbeiten. Die Farbe einer Zeile ist die Farbe ihres Knopfes.

## usage

Klicken Sie auf eine Phrase, dann in das Feld, in dem Sie schreiben, und fügen Sie sie mit `Ctrl+V` ein. Die Phrase kommt genau so an, wie Sie sie geschrieben haben, mit ihren Leerzeichen und Zeilen.

Die Liste ist eine Ihrer VS-Code-Einstellungen, `coai.phrases`. coai hält eine Kopie in seinem Datenordner, darum stehen dieselben Phrasen auch in der coai-Leiste über dem Eingabefeld von Claude Code. An einen Prüfer oder einen Team-Server werden sie nicht geschickt.

## whatCanGoWrong

**Eine Phrase fehlt.** Eine Zeile ohne Text in **What it copies** wird nicht aufgehoben, auch wenn sie einen Namen hat.

**Die Seite meldet, dass die Phrase nicht gespeichert werden konnte.** Sie zeigt den Grund und behält, was Sie getippt haben. Meistens ist das Fenster älter als die Erweiterung: Laden Sie das Fenster neu, und versuchen Sie es noch einmal.

**Nach einem Klick erscheint in Claude Code nichts.** Der Knopf kopiert nur. Fügen Sie den Text selbst ein: coai tippt nie etwas in Ihre Sitzung.
