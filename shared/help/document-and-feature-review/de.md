<!-- en: ff7607684b6a -->
<!-- words: Dokument prüfen, Dokumentprüfung, Feature-Prüfung, ganzes Feature, Epic, Spezifikation, Richtlinie, Angebot, Konzept, review_document, review_feature, Lehren, Stufe, document review, feature review -->
# Ein Dokument oder ein ganzes Feature prüfen lassen

## whatItIs

Das sind zwei Prüfungen außerhalb der normalen Stufen für Plan und Code. Die eine prüft einen Text, der selbst das Ergebnis ist, zum Beispiel eine Spezifikation oder eine Richtlinie. Die andere prüft eine große Arbeit, wenn alle ihre Teile fertig sind.

## why

Ein Dokument hat keinen Code, den man prüfen könnte. Trotzdem kann ein Schritt fehlen, es kann sich widersprechen oder die falsche Frage beantworten. Andere Modelle lesen es so, wie seine Leser es lesen werden.

Eine Arbeit aus mehreren Teilen wird Teil für Teil geprüft. Jeder Teil kann richtig sein, und trotzdem passen die Teile nicht zusammen. Die Feature-Prüfung sucht nach dem, was zwischen den Teilen verloren geht, und nach dem, was der Plan versprochen, aber niemand gebaut hat.

## setup

Beide benutzen die Modelle, die Sie schon haben. Öffnen Sie **Settings** (die Einstellungen), dann **Models** (Modelle). Auf der Karte jedes Modells stehen Kästchen für die Prüfungen, die es machen darf:

- **reviews documents** (prüft Dokumente): Das Modell liest Dokumente. Am Anfang ist dieses Häkchen so gesetzt wie das bei **reviews plans** (prüft Pläne). Bei einem Team-Server ist es aus, bis Sie es setzen, denn das Dokument ginge an diesen Server.
- **reviews features** (prüft Features): Das Modell liest ganze Features. Das Häkchen ist aus, bis Sie es setzen. Ein Team-Server kann das nicht.

Wie viele Runden es gibt und wie viele Befunde übrig bleiben dürfen, stellen Sie unter **Settings**, **Reviews** (Prüfungen), **Stages** (Stufen) ein, bei **Document stage** (Dokumentstufe) und **Feature stage** (Feature-Stufe). Ein Dokument hat zwei Rollen, **The document** (das Dokument) und **Summary** (Zusammenfassung).

![stages] Die Document stage und die Feature stage im Tab Stages

## usage

**Ein Dokument.** Bitten Sie Ihre KI, das Dokument prüfen zu lassen. Sie ruft das Werkzeug `review_document` des Servers auf, mit der Datei oder mit dem Text und einem Namen, und sagt, wofür das Dokument da ist. Der Zweck ist Pflicht, mit mindestens 200 Zeichen. Ohne ihn kann niemand sagen, ob das Dokument seine Aufgabe erfüllt.

- Vorher ist keine Planprüfung nötig, und danach folgt keine Code-Prüfung. Ein Plan für Code gehört nicht hierher. Er geht in die normale Planstufe.
- Die Prüfer antworten mit Befunden und mit einer kurzen Zusammenfassung in eigenen Worten.
- Ihre KI nimmt jeden Befund an oder lehnt ihn ab, wie in jeder anderen Stufe.
- Ein Dokument, dessen Prüfung beendet ist, kann noch einmal von vorn geprüft werden. Ihre KI verlangt das mit `newReview: true`.

**Ein ganzes Feature.** Ein Feature ist ein Plan, und ein Plan ist ein Issue. Ist der letzte Pull Request gemergt, ruft Ihre KI vor dem Release `review_feature` auf. Sie schickt die Nummer des Issues, den Text des Plans, die gemergten Pull Requests mit ihren Storys und die Erfahrungen aus der Arbeit: was schiefging, was die Arbeit aufhielt und was die Prüfungen gefunden haben. Die Prüfer bekommen eine Übersicht des Codes, den diese Pull Requests geändert haben, in der heutigen Fassung. Dateien, die nur andere Arbeit geändert hat, fehlen darin. Hat andere Arbeit dieselbe Datei später geändert, sagt die Übersicht das, denn eine Zeile darin kann aus dieser Arbeit stammen. Den vollen Text der Teile, die sie brauchen, können sie anfordern.

- Welche Features geprüft werden, wählen Sie unter **Feature stage**. Am Anfang sind es die großen: drei Pull Requests oder drei Storys. Eines von beiden genügt. Beide Zahlen ändern Sie dort, und eine Zahl ohne Häkchen wird nicht gezählt. Die Beispiele unter den Zahlen zeigen das Ergebnis. **Every feature** (jedes Feature) prüft auch einen kleinen Pull Request. **Off** (aus) beginnt keine neue Prüfung. Ein Feature, das nicht dazugehört, wird als `skipped` (übersprungen) eingetragen, und die Arbeit geht weiter. Dann genügt die Code-Prüfung. Ein Plan in einer Datei wird an seinen Epics gemessen: ab drei.
- Enthält die Antwort von coai eine Zeile für das Issue, schreibt Ihre KI sie dorthin. Darin stehen das Urteil und die gesendeten Pull Requests, aber nichts aus dem Plan. Solange ein blockierender Befund auf den zweiten Blick wartet, gibt es keine Zeile.
- Wird später noch ein Pull Request des Features gemergt, verlangt Ihre KI eine neue Prüfung aller Pull Requests.
- Ein Plan kann auch eine Datei im Repository sein. Dann heißen seine Teile Epics, und gelesen wird alles seit dem ersten.
- Eine Prüfung ohne blockierenden Befund endet nach einer Runde. Das Urteil ist `proceed` (weiter) oder `good_enough` (gut genug), wenn mehr Befunde übrig sind, als Sie erlauben.
- Eine zweite Runde läuft nur nach einem blockierenden Befund. Eine dritte gibt es nie, auch wenn Sie eine höhere Zahl eintragen.
- Ein Prüfer, der nicht antwortet, wird im Protokoll genannt, und niemand wartet auf ihn. Hat keiner geantwortet, ist das Urteil `not_reviewed` (nicht geprüft), und das Release kann weitergehen. Ihre KI kann später noch einmal fragen.

![feature-round] Eine Feature-Prüfung im Protokoll

## whatCanGoWrong

- **Das Dokument wird abgelehnt.** Die Datei liegt außerhalb des Repositorys, ist kein reiner Text oder ist größer als 256 KB. Bitten Sie Ihre KI, den Text selbst zu schicken, und ein langes Dokument in Teilen. Vielleicht ist auch der Zweck zu kurz beschrieben.
- **Bei der Feature-Prüfung steht `skipped`.** Das Feature hat zu wenige Pull Requests und Storys, kein Modell hat das Häkchen **reviews features**, oder kein Modell mit Häkchen kann laufen. Was davon zutrifft, steht bei der Runde im Protokoll.
- **Die Feature-Prüfung hat die letzte Änderung nicht gesehen.** Sie liest nur, was committet ist. Committen Sie die Änderung, und fragen Sie noch einmal.
- **Eine Feature-Prüfung nennt eine Datei als ausgelassen.** Dateien, die aussehen, als enthielten sie Passwörter oder Schlüssel, werden nicht hingeschickt, und im Code selbst werden solche Stellen geschwärzt.
- **Ein Dokument enthält ein Passwort.** Der Text eines Dokuments wird so geschickt, wie er ist. Nehmen Sie Passwörter und Schlüssel heraus, bevor Sie um die Prüfung bitten.
