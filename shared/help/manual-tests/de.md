<!-- en: a8cac3eca9dc -->
<!-- words: manuelle Tests, von Hand testen, selbst prüfen, Abnahme, Screenshot, Runde, vor der Veröffentlichung, nach der Veröffentlichung, Release, bestanden, nicht bestanden, überspringen, Build, Merge, manual tests, acceptance, passed, failed, skip -->
# Manuelle Tests: was nur Sie prüfen können

## whatItIs

Manches kann kein Programm prüfen: wie eine Seite aussieht, wie sich der Editor oder das Betriebssystem selbst verhält, ein echtes Konto, ein echtes Gerät, Ihren Geschmack. Braucht eine Änderung so eine Prüfung, bringt Ihre KI sie Ihnen als kurze Liste mit vollständiger Anleitung.

Die Liste steht im Abschnitt **Manual tests** (manuelle Tests) der coai-Seitenleiste. Sie beantworten jeden Test auf einer eigenen Seite, und Ihre KI liest die Antworten.

Es sind so wenige Tests wie möglich. Was Ihre KI selbst prüfen kann, darf nicht bei Ihnen landen.

## why

Eine Bitte im Terminal wie „Bitte von Hand prüfen“ sagt nicht, was zu prüfen ist, wo, in welcher Version und warum. Ihre Antwort geht dort auch schnell verloren. Hier steht das alles bei jedem Test, und die Antworten bleiben erhalten.

Außerdem hält es eine schlechte Version auf: Ihre KI hat die Anweisung, nichts zusammenzuführen (Merge) und nichts zu veröffentlichen, solange ein Test vor der Veröffentlichung auf Sie wartet.

## setup

Einzuschalten ist nichts, und eigene Einstellungen haben die manuellen Tests nicht. Ihre KI muss die Regel kennen. Sie steht im coai-Snippet für Ihr Repository: Ist Ihres älter als Version 24, kopieren Sie das neue.

Ihre KI schreibt die Tests in Ihrer Sprache, und die Knöpfe der Seite richten sich danach. Die Seite gibt es auf Englisch, Russisch, Ukrainisch, Deutsch und Spanisch.

Das geschieht, bevor Sie einen Test sehen:

- Ihre KI schickt die Tests für Sie an das Test-Gate, im Feld `acceptance` von `review_tests`. Jeder muss vollständig beschrieben sein: worauf er sich auswirkt, wo man nachsieht, höchstens acht Schritte, was Sie sehen müssen, wie ein Fehler aussieht und warum es einen Menschen braucht.
- Vor einer Veröffentlichung kommen höchstens 5 Tests, danach höchstens 2. Für mehr muss Ihre KI einen Grund nennen, und Sie können ihn auf der Seite lesen.
- Die Prüfer des Test-Gates sagen, wenn ein Test unnötig ist oder früher möglich wäre.
- Vor jeder neuen Runde fragt Ihre KI andere Modelle mit `cons`. Den Schalter dafür erklärt der Artikel über cons.

## usage

**Der Abschnitt in der Seitenleiste** hat eine Zeile für jede Runde, die auf Sie wartet. Sie zeigt den Namen des Repositorys, den Branch, ob die Runde vor oder nach der Veröffentlichung kommt, wie viele Tests sie hat und wie lange sie schon wartet. Darüber steht der Name der Terminal-Sitzung, die fragt, wenn coai ihn kennt. Klicken Sie auf ⟳, um noch einmal nachzusehen.

![section] Zwei Runden aus zwei Repositorys warten. Die letzte Zeile zählt die Tests, die auf eine Veröffentlichung warten

**Um die Tests zu machen,** klicken Sie auf **Open** (öffnen). Die Seite zeigt einen Schritt nach dem anderen.

- Der erste Schritt heißt **Open the build** (Build öffnen), nach einer Veröffentlichung **Find the version number** (Versionsnummer ansehen). Ein Build ist Ihr Produkt mit dieser Änderung darin. Der Schritt sagt, welche Version zu prüfen ist und woran Sie erkennen, dass es die richtige ist. Gibt es einen Befehl, legt **Copy** (kopieren) ihn in die Zwischenablage. Fügen Sie ihn in ein Terminal ein.
- Danach ist jeder Test ein Schritt. Tun Sie, was unter **Steps** (Schritte) steht, und vergleichen Sie mit **You must see** (so muss es sein) und **It is broken if** (kaputt, wenn).
- Klicken Sie auf Ihre Antwort, und gehen Sie mit **Next** (weiter) zum nächsten Schritt.
- Am Ende klicken Sie oben auf der Seite auf **Send** (senden).

![build] Der erste Schritt: das Problem und wie Sie die richtige Version öffnen

**Ihre Antwort** ist eine von fünf:

- **Passed** (bestanden): Es ist, wie es sein soll. Worte sind nicht nötig.
- **Failed** (nicht bestanden): Es ist nicht so. Schreiben Sie, was Sie gesehen haben. Ihre KI behebt es und fragt in der nächsten Runde wieder.
- **Skip** (überspringen): Sie möchten das nicht prüfen. Schreiben Sie den Grund. Nach diesem Test wird nicht wieder gefragt.
- **Does not start** (startet nicht): Der Build öffnet sich nicht, oder es ist eine andere Version. Schreiben Sie, was passiert ist. Ihre KI behebt das und fragt wieder.
- **Let the agent check** (der Agent soll prüfen): Hier ist kein Mensch nötig. Schreiben Sie, warum. Ihre KI prüft es selbst.

**Um zu zeigen, was Sie gesehen haben,** kopieren Sie einen Screenshot, und drücken Sie auf der Seite **Ctrl+V** (Strg+V). Er kommt zu dem Test, der gerade offen ist. Oder klicken Sie auf **Add a screenshot…** (Screenshot hinzufügen), und wählen Sie Dateien. Schreiben Sie unter das Bild, was gemeint ist. Ein Klick auf das Bild zeigt es groß, ein Klick auf × entfernt es. Eine Antwort fasst bis zu 5 Bilder mit je bis zu 5 MB, alle Bilder einer Runde zusammen bis zu 12 MB.

![answer] Ein Test, der nicht bestanden ist, mit eingefügtem Screenshot und den Worten darunter

**Send** ist möglich, sobald jeder Test eine Antwort hat. Nach **Failed**, **Does not start** oder **Let the agent check** können Sie sofort senden. Nach den offenen Tests wird dann noch einmal gefragt.

Bis Sie senden, bleiben Ihre Antworten auf diesem Computer. Sie können die Seite schließen und morgen weitermachen. coai behält sie 30 Tage nach der letzten Änderung. **Clear** (leeren) löscht sie.

**Die nächste Runde** kommt, wenn etwas nicht bestanden ist. Darin sind nur die Tests, die noch offen sind. Sie sehen Ihre eigenen Worte und Bilder von vorher und **What was changed** (was geändert wurde). Die Tabs oben führen zu den früheren Runden.

![again] Die zweite Runde: Ihre Worte aus der ersten und was geändert wurde

**Vor oder nach der Veröffentlichung.** Ein Test kommt vor der Veröffentlichung, wann immer das möglich ist. Ihre KI hat die Anweisung, darauf zu warten. Danach kommt er nur, wenn es früher nicht geht, und dann sagt er, warum. So ein Test hält nichts auf. In der Seitenleiste steht er zuerst in der Zeile **After a release** (nach einer Veröffentlichung), und noch ist nichts zu tun. Ist die Version draußen, zeigt Ihre KI ihn als Runde.

**Ein übersprungener Test und das Issue.** Hat die Arbeit ein Issue, schreibt Ihre KI Ihren Grund dort als Kommentar hinein. Jeder, der das Issue lesen kann, kann auch ihn lesen. Ihre Bilder kommen nicht dorthin.

**Gesendete Runden** stehen in **Show review rounds** (Prüfrunden anzeigen), im Tab **Gates**. Jede Arbeit ist eine Zeile mit der Zahl der einzelnen Antworten. Klicken Sie auf ihren Titel, um die Runden zu sehen, und auf **Open**, um eine davon noch einmal zu lesen.

![log] Eine Arbeit mit zwei Runden im Tab Gates, aufgeklappt

**Für Ihre KI:** `show_manual_tests` zeigt eine Runde, `manual_test_result` liest Ihre Antworten, `record_manual_skip` hält fest, dass ein Grund im Issue steht, und `close_manual_tests` beendet die Tests einer Arbeit, die aufgegeben wird. Geschlossene Tests gelten nie als bestanden. Im Protokoll steht „Closed by the agent, not tested“ (vom Agenten geschlossen, nicht getestet) mit dem Grund.

## whatCanGoWrong

- **Send bleibt grau.** Ein Test hat noch keine Antwort, oder ein Bild wird noch gelesen.
- **„This answer needs words.“ (diese Antwort braucht Worte).** Jede Antwort außer **Passed** braucht einen Text. Bei **Skip** schreiben Sie ihn in das Feld der Antwort. Bei den anderen genügt ein Text unter einem Bild.
- **„The agent showed a newer round in place of this one.“ (der Agent hat statt dieser eine neuere Runde gezeigt).** Ihre Antworten hier wurden nicht gesendet. Lesen können Sie sie noch. Klicken Sie auf **Open the newer round** (neuere Runde öffnen).
- **Ihre KI macht nicht weiter, nachdem Sie gesendet haben.** Vielleicht hat sie schon aufgehört zu arbeiten. Schreiben Sie ihr, dass Sie geantwortet haben.
- **Die Seite bittet Sie, coai-mcp zu aktualisieren.** Der Server in der betroffenen Umgebung (Windows oder WSL) ist zu alt. Es wurde nichts gesendet, und Ihre Antworten bleiben. Aktualisieren Sie ihn unter **Settings** (Einstellungen), **Setup**, **MCP server**, und senden Sie noch einmal.
- **Ein Bild lässt sich nicht hinzufügen.** Ein Server, der nur über CredsForDevs erreichbar ist, nimmt nur Text an, keine Bilder. Auch lange Antworten können für diesen Weg zu lang sein. Dann sagt die Seite, um wie viel Sie kürzen müssen.
- **Die Arbeit wurde zusammengeführt, obwohl ein Test wartete.** Das Warten ist eine Regel für Ihre KI, keine Sperre. coai kann keinen Merge verhindern. Soll er unmöglich sein, schützen Sie den Branch dort, wo Ihr Repository liegt.
- **Es kommt nie ein Test.** Das ist normal, wenn ein Programm alles prüfen kann. Vermissen Sie einen, fragen Sie Ihre KI, welche Prüfungen sie in `acceptance` eingetragen hat.
