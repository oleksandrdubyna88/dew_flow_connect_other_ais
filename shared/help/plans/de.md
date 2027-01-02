<!-- en: 5d7dc3c786b3 -->
<!-- words: Arbeitsplan, Plan, feature.yaml, Epoche, Epic, Story, Baum, Fortschritt, Stand, Status, fertig, Token, Kosten, Zeit, Bericht, Prüfung des Plans, definition of done, plans, work plan -->
# Arbeitspläne: sehen, wie weit die Arbeit ist

## whatItIs

Ein Arbeitsplan ist ein Ordner in Ihrem Projekt, der Stück für Stück sagt, was gebaut werden soll. Der Tab **Plans** (Pläne) in den Settings (Einstellungen) zeigt ihn als Baum, mit dem Stand und dem Verbrauch jedes Stücks.

![tree] Der Tab Plans. Ein Feature hat Epochen, eine Epoche hat Epics, und ein Epic hat Storys.

- Ein **Feature** ist das Ganze, das Sie haben möchten. In seinem Ordner liegt die Datei `feature.yaml`.
- Eine **Epoche** ist ein Teil, den man für sich allein benutzen kann.
- Ein **Epic** ist eine Gruppe von Storys.
- Eine **Story** ist ein Stück Arbeit für eine KI. Sie ist die unterste Ebene.

## why

Wenn KIs stundenlang arbeiten, möchten Sie wissen, was fertig ist, was noch fehlt und was die Arbeit gebraucht hat. coai liest das aus der Arbeit selbst, darum muss niemand von Hand eine Liste führen.

## setup

Einzuschalten ist nichts. Sie brauchen einen Ordner mit einem Plan, in einem Projekt, das git benutzt. Ihre KI kann einen schreiben: Sagen Sie ihr, was Sie bauen möchten, und bitten Sie um einen coai-Arbeitsplan. Bitten Sie sie dann, den Plan mit `validate_work` zu prüfen.

Der Tab braucht den coai-Server (`coai-mcp`) auf diesem Computer.

## usage

Öffnen Sie die Settings und wählen Sie den Tab **Plans**, oder führen Sie in der Befehlspalette **ConnectOtherAIs: Show the plans** (Pläne anzeigen) aus.

- coai sucht Pläne in den Ordnern, die in VS Code offen sind. **Open a plan by path** (Plan über den Pfad öffnen) öffnet jeden anderen. Gibt es mehrere Pläne, hat jeder oben einen Knopf.
- Der kleine Pfeil neben einem Namen klappt auf und zu, was darunter liegt.
- Die Knöpfe über der Tabelle filtern sie, zum Beispiel **open** (offen) und **story** für die offenen Storys. Die Zeilen stehen dann ohne den Baum da, bis Sie die Filter ausschalten.
- **Progress** (Fortschritt) zählt die fertigen Storys. **Complexity** (Schwierigkeit) ist die Zahl im Plan, die sagt, wie schwer eine Story ist, von 0 bis 10. **security** (Sicherheit) kennzeichnet eine Story, die mehr Sorgfalt braucht.

Klicken Sie auf den Namen eines Stücks, um unter der Tabelle seinen Bericht zu sehen. Der Bericht eines Epics oder einer Epoche zählt alles darunter zusammen.

![report] Der Bericht einer Story.

- **Gates run** (durchlaufene Gates) und **Rounds** (Runden): wie oft andere Modelle sie geprüft haben.
- **Consultations (cons)** (Beratungen), **Questions (consask)** (Fragen) und **Role jobs** (Aufträge): wie oft andere Modelle geholfen haben.
- **Execution time** (Laufzeit), **Tokens in** und **Tokens out** (gelesene und geschriebene Token): was sie gebraucht hat. Das sind Zeit und Token, kein Geld.
- **Definition of done** (wann es fertig ist): was am Ende erfüllt sein muss.

Ein Strich bedeutet, dass niemand die Zahl aufgezeichnet hat. Das Wort **partial** (teilweise) bedeutet, dass ein Teil davon fehlt.

**Wann ist eine Story fertig?** Wenn zwei Bedingungen erfüllt sind. Erstens war der Coder-Auftrag der Story erfolgreich, oder, wenn es keinen gab, steht in der Datei der Story `done`. Zweitens wurde danach eine Code-Prüfung mit einem Ergebnis abgeschlossen, mit dem die Arbeit weitergehen darf. Die Worte **not gated** (Gate fehlt noch) bedeuten, dass diese Prüfung noch fehlt. **not reviewed** (nicht geprüft) bedeutet, dass kein Modell auf die Prüfung geantwortet hat: Die Story gilt trotzdem als fertig. Ein Epic oder eine Epoche ist fertig, wenn alle Storys darin fertig sind.

Solange Sie den Tab ansehen, liest er den Plan alle 30 Sekunden neu. Ihre Dateien ändert er nie.

## whatCanGoWrong

**„No plan was found in the open folders.“ (kein Plan in den offenen Ordnern)** coai sucht drei Ordner tief nach `feature.yaml` und zeigt höchstens 20 Pläne. Ordner, die git ignoriert, überspringt es. Liegt ein Plan woanders, klicken Sie auf **Open a plan by path**.

**„The server is too old for the Plans page“ (der Server ist zu alt für diese Seite).** Wählen Sie im Menü **…** der coai-Seitenleiste **Install the MCP server…** (MCP-Server installieren), und öffnen Sie dann den Tab noch einmal.

**Eine Story ist in ihrer Datei fertig, hier aber nicht.** Der Bericht zeigt beides, mit dem Wort **declared** (laut Datei). coai richtet sich nach der Arbeit und den Prüfungen, die es aufgezeichnet hat, und der Bericht sagt, was dort fehlt.

**„Errors of the validator“ (Fehler im Plan) in einem Bericht.** Der Plan verletzt eine Regel, zum Beispiel warten zwei Storys aufeinander. Geben Sie den Text Ihrer KI, und bitten Sie sie, den Plan zu reparieren.

**„This plan may be out of date“ (dieser Stand ist vielleicht veraltet).** Das letzte Lesen ist fehlgeschlagen, und die Tabelle zeigt den Stand davor. Die Meldung sagt, warum.
