<!-- en: ef3124448c10 -->
<!-- words: wechseln, Liste, Verlauf, alter Chat, Chat finden, Gespräch, zurück, hingehen, wieder öffnen, vergessen, löschen, Papierkorb, Erlaubnis, ssh, Hosts, springen, switch conversations, go to conversation -->
# Gespräche: einen Chat finden, hingehen und zurück

## whatItIs

coai bewahrt jeden Chat mit einer anderen KI auf. Mit denselben Tasten kommen Sie von einem Claude-Tab, einer Datei oder einem Terminal zum dazugehörigen Chat und wieder zurück.

![there-and-back] Zeichnung: `Ctrl+Alt+G` führt von einem Claude-Code-Tab zu seinem Chat und zurück.

Es gibt auch eine Liste aller Ihrer Gespräche.

![list] Zeichnung: die Liste, die **CoAI: switch conversations…** öffnet. VS Code zeichnet sie.

## why

Nach ein paar Stunden haben Sie mehrere Claude-Tabs und mehrere Chats. So müssen Sie nicht nach dem richtigen Tab suchen, und ein geschlossener Chat ist nicht verloren.

## setup

Nichts. Ein Chat wird gespeichert, sobald Sie darin etwas fragen. Er bleibt bis 90 Tage nach der letzten Änderung erhalten.

Ein Chat, der aus einem Terminal auf einem Server stammt, braucht vielleicht eine Erlaubnis. Siehe unten „Hosts über ssh lesen“.

## usage

**Zum Chat.** Drücken Sie in einem Claude-Code-Tab, in einer Datei oder in einem Terminal `Ctrl+Alt+G` (Strg+Alt+G; auf dem Mac `Cmd+Alt+G`). In einem Claude-Code-Tab und in einer Datei geht es auch mit der rechten Maustaste: **CoAI: go to conversation** (zum Gespräch). In einem Terminal ist es **CoAI: go to this terminal's conversation** (zum Gespräch dieses Terminals) im Menü **…** des Terminal-Panels.

- Ein offener Chat kommt nach vorn, ein geschlossener öffnet sich wieder.
- Hat dieser Tab noch keinen Chat, öffnet sich die Liste mit **New conversation for …** (neues Gespräch für …). Erst wenn Sie das wählen, wird etwas angelegt.
- In jedem anderen Tab, zum Beispiel Settings (Einstellungen), öffnet sich die ganze Liste.
- Kommen mehrere Chats in Frage, zeigt die Liste nur diese, und Sie wählen.

**Zurück.** Drücken Sie im Chat dieselben Tasten, oder nehmen Sie mit der rechten Maustaste **CoAI: back to where this chat came from** (zurück zur Herkunft des Chats). Der Claude-Code-Tab, die Datei oder das Terminal kommt nach vorn. Einen Claude-Code-Tab oder eine Datei, die Sie geschlossen haben, öffnet coai wieder.

**Die Liste.** Drücken Sie `Ctrl+Shift+Alt+G` (`Cmd+Shift+Alt+G` auf dem Mac), oder führen Sie **CoAI: switch conversations…** (Gespräch wechseln) aus.

- Tippen Sie ein Wort aus dem Titel, aus dem Modellnamen oder aus dem, was zuletzt gesagt wurde.
- **Open** (offen) zeigt die Chats dieses Fensters. **Recent** (zuletzt) zeigt die anderen Chats dieses Ordners, die neuesten zuerst. Dort stehen höchstens 100: Tippen Sie ein Wort, um einen älteren zu finden.
- Die Weltkugel zeigt die Chats aller Ordner, nicht nur die aus diesem.
- Der Papierkorb nimmt einen geschlossenen Chat aus der Liste. `Alt+Delete` (Alt+Entf; auf dem Mac `Cmd+Delete`) macht dasselbe mit der gewählten Zeile: **CoAI: forget the picked conversation** (gewähltes Gespräch vergessen). coai fragt vorher nicht. Bei einem offenen Chat geht das nicht: Schließen Sie zuerst seinen Tab.

Ein Chat, den Sie wieder öffnen, zeigt alles, was gesagt wurde. Kein Modell läuft, bis Sie etwas fragen. Die erste Frage schickt das Gespräch dann mit.

**Hosts über ssh lesen.** coai liest eine Claude-Sitzung auf einem Server nur mit Ihrer Erlaubnis. **CoAI: hosts read over ssh** (Hosts, die über ssh gelesen werden) im Menü **…** der ConnectOtherAIs-Seitenleiste zeigt die Erlaubnis und jeden Host:

- **Allow reading…** (Lesen erlauben) gibt die Erlaubnis für die Hosts Ihrer Terminals mit Namen wie `Creds: <host> / <session>` und Ihrer offenen gespeicherten Sitzungen.
- **Withdraw the permission** (Erlaubnis zurücknehmen) beendet alles Lesen.
- **Not this host** (diesen Host nicht) beendet es für einen Host, und **Read this host again** (diesen Host wieder lesen) erlaubt es wieder.
- **Forget** (vergessen) entfernt eine Antwort aus einer älteren Version. Was gelesen wird, ändert sich dadurch nicht.

Es ist dieselbe Erlaubnis, die auch **AI accounts and usage** (KI-Konten und Verbrauch) benutzt.

## whatCanGoWrong

**„… is already open in another VS Code window“ (schon in einem anderen Fenster offen).** Gehen Sie zu diesem Fenster. Derselbe Chat kann nicht in zwei Fenstern offen sein.

**„The terminal … is not open“ (das Terminal ist nicht offen).** Der Chat stammt aus einem Terminal, das Sie geschlossen haben. Öffnen Sie es wieder. Es muss denselben Namen haben, und kein anderes Terminal darf so heißen.

**„This conversation does not know where it came from“ (Herkunft unbekannt).** Über die Herkunft wurde nichts gespeichert. Öffnen Sie die Datei oder die Claude-Sitzung selbst.

**Die Liste ist noch nicht fertig.** Nach einem Start liest coai Ihre Chats im Hintergrund. Öffnen Sie die Liste gleich noch einmal.

**Die Tasten bewirken in einem Terminal nichts.** Ihre eigene Einstellung `terminal.integrated.commandsToSkipShell` fängt sie ab. Fügen Sie `coai.goToFromTerminal` in diese Liste ein.

**Sie haben den falschen Chat entfernt.** Er ist aus der Liste verschwunden, und es gibt keinen Knopf, um ihn zurückzuholen. Seine Datei wird erst später gelöscht, nach 90 Tagen.
