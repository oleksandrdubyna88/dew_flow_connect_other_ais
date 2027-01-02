<!-- en: cae4b6381e60 -->
<!-- words: Fehler, Bugs, Sammlung, sammeln, senden, schicken, Paare, vorher und nachher, Modell zum Ordnen, Sammelserver, Schlüssel, anonymisiert, bugz, ranking model, ingest server, contributor key -->
# Bugz: die Fehler sammeln, die Prüfungen gefunden haben

## whatItIs

Bugz macht aus Ihren Prüfungen eine Sammlung echter Fehler. Es nimmt die wichtigen Befunde, die Ihre KI bei Code-Prüfungen angenommen hat, aber nur, wenn es darin um Zuverlässigkeit, Leistung oder Sicherheit geht. Zu jedem sucht es den Code vor und nach der Reparatur und speichert beides als Paar.

Sie entscheiden, welche Paare gut sind. Erst dann können Sie sie an einen Server schicken, der sie für Ihr Team sammelt.

## why

Ein Fehler mit seiner Reparatur ist ein gutes Beispiel. Man kann daraus lernen, ein Modell damit testen oder eines damit trainieren. Ihre Prüfungen haben solche Fehler schon gefunden, darum muss niemand die Beispiele von Hand schreiben.

## setup

Ohne ein Modell, das auf diesem PC läuft, beginnt das Sammeln nicht. Derzeit wird nur sein Name beim Durchgang vermerkt. Das Modell liest noch nichts.

- Öffnen Sie **Settings** (die Einstellungen), dann **Models** (Modelle), und setzen Sie auf der Karte eines lokalen Modells das Häkchen bei **Bugz ranking** (Befunde ordnen).
- Öffnen Sie in der Seitenleiste den Abschnitt **Bugz**. Das Modell steht unter **Ranking model** (Modell zum Ordnen). Hat Ihr lokales Programm mehrere Modelle, können Sie ein anderes wählen.

Das Senden ist ein zweiter Schritt, den Sie weglassen können. Dafür brauchen Sie die Adresse eines Servers und einen Schlüssel:

- Klicken Sie auf **Set the ingest server…** (Sammelserver festlegen), und geben Sie die Adresse ein, und zwar vor dem Schlüssel. Die Adresse muss mit `https://` beginnen. Danach steht sie auf dem Knopf.
- Klicken Sie auf **Set the contributor key…** (Schlüssel zum Senden eingeben), und geben Sie den Schlüssel ein, den Sie von der Person bekommen haben, die den Server verwaltet. In der Befehlspalette heißt das **ConnectOtherAIs: Set the bugs contributor key** (Schlüssel zum Senden festlegen).

Der Schlüssel liegt im geschützten Speicher von VS Code auf diesem PC, nicht in den Einstellungen.

![section] Der Abschnitt Bugz nach einem Durchgang. Sechs Paare wurden behalten und warten auf das Senden

## usage

- Klicken Sie auf **Collect** (sammeln). Der Knopf zeigt, wie weit das Sammeln ist. Ein Durchgang nimmt bis zu 200 Befunde. Jedes Paar wird gespeichert, sobald es fertig ist.
- Klicken Sie auf **Review bugs** (Fehler durchsehen). Lesen Sie die Paare, und behalten oder verwerfen Sie jedes. Zu dieser Seite gibt es einen eigenen Artikel.
- Klicken Sie auf **Send** (senden). Der Knopf sagt, wie viele Paare warten. Gesendet werden nur die Paare, die Sie behalten haben, bis zu 200 auf einmal.

In einem gesendeten Paar ist der Code anonymisiert: Namen, Texte und Zahlen sind ersetzt. Auf der Seite **Review bugs** können Sie zu einem Paar einen Kommentar schreiben. Der Kommentar wird nicht anonymisiert. Er wird so gesendet, wie Sie ihn getippt haben, und andere können ihn lesen.

Nach neuen Prüfungen klicken Sie auf **Collect again** (noch einmal sammeln). Dann wird nur genommen, was noch nicht angesehen wurde.

**Who holds a key** (wer einen Schlüssel hat) ist für alle, die den Server verwalten. Auch dazu gibt es einen eigenen Artikel.

## whatCanGoWrong

- **Es lässt sich kein Modell wählen.** Bei keinem Modell ist das Häkchen **Bugz ranking** gesetzt. Setzen können Sie es nur bei einem Modell, das auf diesem PC läuft.
- **Viele Befunde werden übersprungen.** Das ist normal. Gelesen werden nur C#, TypeScript und JavaScript. Oft lässt sich die Reparatur nicht finden, oder der Befund betrifft nicht eine einzelne Methode.
- **Der letzte Durchgang wurde unterbrochen.** Das Fenster wurde geschlossen, oder der PC ging in den Ruhezustand. Klicken Sie auf **Collect again**.
- **Send ist grau.** Alle Paare, die Sie behalten haben, sind schon gesendet, oder Sie haben noch keines behalten. Klicken Sie auf **Review bugs**, und behalten Sie einige.
- **Das Senden brach vorzeitig ab.** Klicken Sie noch einmal auf **Send**. Paare, die schon angekommen sind, werden nicht doppelt gespeichert.
- **Beim Senden heißt es, der Server habe mit 401 geantwortet.** Der Server nimmt Ihren Schlüssel nicht an. Jeder Server hat eigene Schlüssel. Bitten Sie die Person, die den Server verwaltet, um einen, und geben Sie ihn neu ein.
- **Nach einem Update ist Ihr Schlüssel weg.** Ältere Versionen haben den Schlüssel ohne seinen Server gespeichert. Führen Sie **ConnectOtherAIs: Settle old Bugz keys** (alte Bugz-Schlüssel klären) aus.
