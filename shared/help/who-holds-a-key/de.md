<!-- en: 0d5f32435527 -->
# Who holds a key: die Beitragenden-Schlüssel, die Ihr Ingest-Server ausgegeben hat

## whatItIs

**Who holds a key**, im Abschnitt Bugz der Seitenleiste, öffnet eine Seite mit den Beitragenden-Schlüsseln, die Ihr Ingest-Server ausgegeben hat: die Notiz jedes Schlüssels, seine Kennung, wann er zuletzt benutzt wurde, wie viele Paare er gesendet hat und wie viele warten, und **Revoke** an jedem Schlüssel, der noch gilt. Über der Liste: **Issue a key**, **Refresh**, sowie **Back** und **Next** zum Blättern.

## why

Mit einem Beitragenden-Schlüssel kann jemand Paare an Ihren Corpus senden. Ein Schlüssel, für den niemand geradestehen kann, ist eine Tür, auf die niemand achtet — deshalb beantwortet die Seite, wer einen hält, was jeder gesendet hat, und beendet einen mit einem Druck.

## setup

Führen Sie zuerst **Set the bugs admin key** aus. Er liegt im Secret Storage des Editors auf diesem Rechner, nie in den Einstellungen: Einstellungen synchronisieren, und ein Administrationsschlüssel, der Ihnen auf einen anderen Rechner folgt, ist einer, für den niemand geradesteht. Ohne ihn sagt die Seite das und bietet dieselbe Schaltfläche an.

## usage

**Issue a key** fragt, wofür der Schlüssel ist — Ihre Notiz, warum es ihn gibt, *the tuesday workshop*, nie Name oder Adresse des Inhabers — und zeigt den Schlüssel dann EINMAL. **Copy the key** legt ihn in Ihre Zwischenablage. **Discard and revoke it** ist für einen Schlüssel, den Sie doch nicht herausgeben: es widerruft ihn auf dem Server, sodass kein Schlüssel gültig bleibt, den niemand hält.

**Revoke** fragt vorher und nennt die Notiz des Schlüssels und den Monat der letzten Nutzung, denn die Kennungen sind hexadezimal und sehen einander ähnlich.

## whatCanGoWrong

**Ein ausgegebener und nie kopierter Schlüssel bleibt auf dieser Seite**, über der Liste, bis Sie ihn kopieren oder verwerfen — der Server zeigt ihn kein zweites Mal. Hat sich ein Fenster geschlossen, nachdem der Server einen Schlüssel erzeugt hatte und bevor dieser Rechner davon erfuhr, sagt die Seite, dass ein Schlüssel ausgegeben worden sein *kann*: sie kann ihn nicht zeigen, er wäre die neueste Zeile, und diese Zeile zu widerrufen ist der Weg, sicherzugehen, dass niemand einen Schlüssel hält, den Sie nicht haben. **I have checked the list** schließt diesen Hinweis.

Ein Schlüssel, der nicht angenommen wird, wird nicht diagnostiziert: der Server beantwortet einen falschen Schlüssel, einen widerrufenen Schlüssel und einen Server ohne Administratoren absichtlich gleich, also kann die Seite Ihnen nicht sagen, welcher Fall es ist — prüfen Sie den hier hinterlegten Schlüssel und das Startprotokoll des Servers. Ein Server, der nicht erreichbar war, und einer, der Sie drosselt, sagen das jeweils und bieten **Try again** an; nichts wird von selbst wiederholt. Eine Anfrage, die der Server abgelehnt hat, bietet **Back to the newest** an — dort fangen Sie wieder an, wenn Sie geblättert haben. Ein Ingest-Server, an den diese Seite keinen Administrationsschlüssel schickt, wird abgelehnt, bevor irgendetwas gesendet wird, und die Seite sagt, dass der Schlüssel nirgendwohin ging — ändern Sie den Ingest-Server im Abschnitt Bugz und öffnen Sie die Seite erneut.
