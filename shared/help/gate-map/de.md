<!-- en: 2d845120907e -->
<!-- words: Karte, Karte der Prüfungen, Gates, Weg, Stufen, Übersicht, Reihenfolge, welches Modell gefragt wird, wie oft, Zahlen, Grenzen, Plan, Architektur, Design, Code-Prüfung, Test-Prüfung, Feature-Prüfung, map, count, cons, consask -->
# Die Karte der Prüfungen (Gates)

## whatItIs

Die Karte ist eine Seite, auf der Sie die Prüfungen von coai sehen und den Weg, den eine Arbeit durch sie nimmt, vom Plan bis zur Veröffentlichung. Jede Prüfung ist eine Station, die Sie anklicken können.

Auf dem Weg stehen sieben Stationen: **Plan**, **Architecture** (Architektur), **Design**, **Code review** (Code-Prüfung), **Tests review** (Test-Prüfung), **Manual tests** (manuelle Tests) und **Feature review** (Feature-Prüfung). Neben dem Weg stehen drei, die jederzeit vorkommen können: **cons**, **consask** und **Document** (Dokument).

![map] Die ganze Karte. Unter dem Namen jeder Station steht, wie oft sie in 30 Tagen an der Reihe war

## why

Die meisten dieser Prüfungen laufen ohne Sie. Darum sehen Sie nicht, welche es überhaupt gibt. Die Karte zeigt, wann jede kommt, welche Ihrer Modelle dabei gefragt werden, was auf die Antwort folgt und wie oft sie wirklich gelaufen ist.

## setup

Einzurichten ist nichts. Die Zahlen kommen von `coai-mcp`, darum muss es installiert sein. Fehlt es, sehen Sie die Karte ohne Zahlen.

## usage

Gehen Sie mit der Maus über die coai-Seitenleiste, und klicken Sie in ihrer Titelzeile auf das Symbol **Map of the gates** (Karte der Prüfungen). Oder führen Sie in der Befehlspalette **ConnectOtherAIs: Map of the gates** aus.

**Lesen Sie die Karte von oben nach unten.** Die Linien sagen, wie es weitergeht:

- Eine grüne Linie führt weiter: Die Prüfung ist bestanden, oder eine Variante ist gewählt.
- Eine graue Linie führt ohne Zustimmung weiter: Die Runden sind aufgebraucht, oder niemand hat geantwortet.
- Eine orangefarbene Linie führt zurück: Etwas wird verbessert und noch einmal angesehen.
- Eine gestrichelte Linie führt an einer Station vorbei, die diese Arbeit nicht braucht, zum Beispiel wenn die Oberfläche bleibt, wie sie ist.

An einer Station kann eines von zwei Wörtern stehen. **you** (Sie) heißt, dass die Station auf Sie wartet: bei **Architecture** und **Design** auf Ihre Wahl, bei **Manual tests** auf Ihre Antworten. **models** (Modelle) heißt, dass die Modelle wählen.

**Klicken Sie auf eine Station,** und neben der Karte öffnet sich ihr Kärtchen. In einem schmalen Fenster öffnet es sich unter der Karte.

![card] Das Kärtchen der Code-Prüfung: wer gefragt wird, die Schritte, wohin jede Antwort führt, und die Grenzen

- Die erste Zeile sagt, wann die Prüfung kommt.
- **Who is asked** (wer gefragt wird) nennt die Modelle, die Ihre Einstellungen jetzt dafür auswählen, und die Rollen, wenn es mehrere gibt. Ist der Name eines Modells durchgestrichen, ist es eingeschaltet, wird hier aber nie gefragt, weil es auf einem Team-Server liegt.
- **What they see** (was sie sehen) und **Step by step** (Schritt für Schritt) sagen, was die Modelle bekommen und was geschieht.
- **What comes next** (was danach kommt) hat eine Zeile für jeden möglichen Ausgang. Ein Wort wie `good_enough` ist dasselbe wie im Protokoll.
- **Limits** (Grenzen) zeigt, wie viele Runden, Antworten oder Fragen Ihre Einstellungen jetzt erlauben.
- **Use** (Nutzung) sagt, wie oft die Prüfung in den letzten 30 Tagen lief, wann zuletzt und wie oft sie übersprungen wurde.

**Settings** (Einstellungen) im Kärtchen öffnet die Stelle, an der diese Prüfung eingestellt wird. **Show in the log** (im Protokoll zeigen) öffnet **Show review rounds** (Prüfrunden anzeigen) im Tab dieser Prüfung, mit derselben Datenbank und für alle Tage.

**Die Zeile über der Karte** nennt die Datenbank, in der gezählt wurde. Ist **Show review rounds** offen, ist es die, die Sie dort sehen. Sonst ist es die Datenbank dieses PCs, die zuletzt benutzt wurde. **Count again** (neu zählen) zählt noch einmal.

Die Liste mit dem Namen einer Sprache ändert die Sprache der Karte. Die Hilfe wechselt mit.

Ändern Sie eine Einstellung, während die Karte offen ist, ändert sich auch das Kärtchen.

## whatCanGoWrong

- **Es gibt keine Zahlen.** Die Zeile über der Karte sagt, warum: `coai-mcp` ist nicht installiert, ist älter als die Seite oder hat nicht rechtzeitig geantwortet. Klicken Sie auf **Install the new one** (neue Version installieren) oder **Count again**, je nachdem, was dort steht. Die Karte selbst funktioniert.
- **An einer Station steht „not tracked in this database“ (in dieser Datenbank nicht erfasst).** Ein älteres `coai-mcp` hat diese Datenbank angelegt und diese Prüfung nicht aufgeschrieben. Das heißt nicht, dass sie nie gelaufen ist.
- **Die Zahlen eines Servers fehlen.** Einen Server zählt die Karte nie. Ist in **Show review rounds** ein Server offen, nimmt die Karte die Datenbank dieses Fensters.
- **„Nobody is switched on for this.“ (dafür ist niemand eingeschaltet).** Kein Modell hat ein Häkchen für diese Arbeit. Öffnen Sie **Settings**, dann **Models** (Modelle), und setzen Sie eines.
- **„This check is switched off in the settings.“ (diese Prüfung ist in den Einstellungen ausgeschaltet).** Klicken Sie im Kärtchen auf **Settings**, um den Schalter oder die Rollen zu sehen.
