<!-- en: 5b628dbb584f -->
# Notifications: alles, was die Erweiterung Ihnen gesagt hat

## whatItIs

Eine Seite mit allen Meldungen, die ConnectOtherAIs auf Ihrem Bildschirm gezeigt hat, aufbewahrt nachdem die Einblendung verschwunden ist: was sie sagte, wann, woher, was zu tun ist und wie oft es passiert ist. Der Abschnitt **Notifications** im Panel nennt die Zahl der neuen und öffnet sie.

## why

Eine Meldung, die Sie nicht angesehen haben, ist eine Meldung, die nie stattgefunden hat. Am 16.09.2026 wurde eine um 19:05 gelöschte Rolle noch elf Runden lang mitgeprüft, weil der Einstellungsspiegel um 18:27 angehalten hatte und das genau einmal sagte — in einer Einblendung, die niemand sah. Neunzig Minuten eines Arbeitstags gingen dafür drauf, das herauszufinden. Jetzt geht jede Meldung zuerst in eine Datei und erst dann auf den Bildschirm, damit die Antwort auf «was stand da?» woanders liegt als im Gedächtnis eines Menschen.

## setup

Nichts einzurichten. Diese Erweiterung schreibt in `notifications.jsonl`, im selben Datenordner wie alles andere. Die Seite liest daneben auch `server-notices.jsonl` — dorthin wird der MCP-Server schreiben, doch diese Hälfte ist noch nicht gebaut, sodass die Datei auf einer laufenden Installation heute schlicht fehlt. Wird der Ordner verschoben, ziehen sie mit um.

## usage

Der Abschnitt **Notifications** sagt, wie viel seit Ihrem letzten Blick neu ist, und öffnet die Seite. Dort ein Reiter je ART — ein Fehlschlag, eine Ablehnung, ein Anhalten, ein Sturm, eine Frage, die Sie beantwortet haben — und eine Zeile je Vorfall, so oft er auch aufgetreten ist.

**Eine Zeile ist ein Fehler, kein einzelnes Auftreten.** Ging etwas vierhundertmal schief, ist das eine Zeile mit der Vierhundert und daneben, wie schnell sie eintrafen. Sortieren nach jeder Spalte; Leerwerte stehen in beiden Richtungen hinten, damit eine nicht messbare Rate nie nach oben rutscht. Die Suche findet jedes Wort der Zeile, auch die Meldung selbst. **Source** grenzt auf das ein, was ein Teil der Erweiterung gesagt hat, **From** und **To** auf eine Zeitspanne, und **Clear** nimmt alle zugleich weg. **Previous** und **Next** blättern seitenweise durch die Zeilen.

Das Öffnen der Seite markiert die geladenen Einträge als gelesen. **Bei gesetztem Filter markiert sie nichts** — drei Zeilen auf dem Bildschirm dürfen nicht behaupten, dreitausend seien gelesen — und die Zeile über der Tabelle sagt, welches von beiden gerade gilt. **Mark everything read** ist die Schaltfläche für eine Historie, die Sie nicht rückwärts durchgehen wollen.

## whatCanGoWrong

**Ein sich wiederholender Fehler ist begrenzt und sagt das, statt so zu tun als ob.** Dieselbe Sache kann in einem Fensterlauf tausendmal festgehalten werden; danach hört die Datei auf, und die Zeile liest sich *1000+* — nie als Zahl, die niemand kennen kann. Drei Fenster, die das je erreichen, erscheinen als *1000+ in each of 3 runs*, denn drei Fenster in Not sind nicht ein dreifach so großer Vorfall.

**Die Seite zeigt die neuesten paar tausend Einträge, nicht die Datei.** Gibt es ältere, sagt sie das, und die bleiben ungelesen, bis Sie hingehen oder **Mark everything read** drücken.

**Eine Zählung, die nicht gelesen werden konnte, sagt das, statt null zu zeigen.** «Es wurde noch nichts aufgeschrieben», «die Benachrichtigungen konnten nicht gelesen werden» und «nichts Neues» sind absichtlich drei verschiedene Sätze: ein kaputter Lesevorgang, der als sauberes Null erscheint, bringt einen Menschen dazu, einem Zähler nicht mehr zu trauen — und dieser Zähler gibt es, weil jemandem eine Meldung entgangen ist.

**Geheimnisse werden beim Hineinschreiben entfernt.** Ein Passwort, ein Token oder ein Schlüssel in einer URL oder in einem Fehlertext wird ersetzt, bevor die Zeile die Datei erreicht; alles andere bleibt erhalten. Auf einer Maschine kann es zwei Datenordner geben, einen für Windows und einen für WSL; die Seite nennt den, den sie liest, denn «er ist leer» und «Sie sehen in den anderen» sind verschiedene Probleme.
