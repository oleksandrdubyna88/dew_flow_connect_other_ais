<!-- en: f92ccb367714 -->
<!-- words: Limit, Kontingent, Verbrauch, Nutzung, Prozent, zurücksetzen, Konto, E-Mail, Abo, welches Konto, wie viel übrig, claude, codex, antigravity, agy, ssh, Hosts, AI accounts and usage, quota -->
# AI accounts and usage: wer wo angemeldet ist und wie viel übrig ist

## whatItIs

Ein Tab, der zeigt, welche Konten von Claude Code, Codex und Antigravity auf Ihren Rechnern angemeldet sind und wie viel von jedem Limit noch übrig ist.

![tab] Der Tab, nach Server gruppiert. Jede Zeile ist ein Programm auf einem Host.

Er liest die Hosts der Terminals, die in VS Code offen sind: Terminals mit Namen wie `Creds: <host> / <session>` und Ihre offenen gespeicherten Sitzungen. Ist in einem Fenster unter Windows ein WSL-Terminal dieser beiden Arten offen, liest er auch WSL: in jeder laufenden Distribution alle Benutzer, auch root.

## why

Bei mehreren Rechnern und mehreren Konten merkt man sich schwer, welches Konto wo arbeitet. Ist ein Limit erreicht, steht die Arbeit auf diesem Rechner still. Hier sehen Sie vorher an einer Stelle, wie viel noch übrig ist.

## setup

Zu installieren ist nichts. Klicken Sie in der Titelleiste des Terminal-Panels auf das Konto-Symbol, oder führen Sie in der Befehlspalette **AI accounts and usage** (KI-Konten und Verbrauch) aus.

Beim ersten Mal stellt coai eine Frage: Darf es diese Hosts über ssh lesen, mit Ihren eigenen ssh-Einstellungen und Schlüsseln? Gelesen wird erst, wenn Sie **Allow reading** (Lesen erlauben) wählen. Danach liest es alle 10 Minuten, solange ein solches Terminal offen ist. Windows, jede WSL-Distribution und jeder entfernte Rechner fragen einzeln. Auch Hosts, die Sie später öffnen, werden gelesen.

Eine gespeicherte Sitzung auf einem Server zählt nur, wenn ihr Name in creds (die Erweiterung CredsForDevs, die Ihre Server verwahrt) genau dem Namen eines `Host` in Ihrer ssh-Konfiguration entspricht. Ein Name mit `*` oder `?` zählt nicht.

Gelesen werden die Version, das Konto, das Abo und der Verbrauch jedes Programms. Dafür startet coai auf dem Host kurz `claude`, `codex` und `agy`. Jedes davon fragt seinen eigenen Anbieter mit seiner eigenen Anmeldung. coai selbst liest Ihre Schlüssel und Token nicht aus und zeigt sie auch nicht an.

## usage

- Jede Zahl sagt, was noch **übrig** ist, nicht was verbraucht ist. Ein Strich bedeutet, dass der Host keine Zahl geliefert hat.
- Halten Sie die Maus über ein Alter oder über eine Zeit, zu der ein Limit zurückgesetzt wird. Dann sehen Sie das genaue Datum und die Uhrzeit.
- **Group by** (gruppieren nach) zeigt dieselben Zahlen nach **Server**, nach **Claude account** (Claude-Konto) oder nach **User** (Benutzer).
- **Sort by** (sortieren nach) oder ein Klick auf den Titel einer Spalte ändert die Reihenfolge.
- **Refresh now** (jetzt aktualisieren) liest sofort. In der ersten Minute nach dem Lesen liest es nicht noch einmal, und coai sagt Ihnen das.
- **Stop the round** (Durchgang anhalten) löscht die Zahlen und hört auf zu lesen, bis Sie auf **Start the round** (Durchgang starten) klicken. „Round“ meint hier einen Durchgang durch alle Ihre Server, keine Prüfrunde.
- **Not this host** (diesen Host nicht) beendet das Lesen eines Servers. **Read this host again** (diesen Host wieder lesen) schaltet es wieder ein.
- **Withdraw the permission** (Erlaubnis zurücknehmen) beendet alles Lesen auf diesem PC.

## whatCanGoWrong

**Kein Host zum Lesen.** Es ist kein passendes Terminal offen. Öffnen Sie eines, und klicken Sie auf **Refresh now**.

**Eine gespeicherte Sitzung auf einem Server fehlt.** Ihr Name in creds und der Name des `Host` in Ihrer ssh-Konfiguration sind verschieden. Machen Sie beide gleich.

**Nur die gespeicherten Sitzungen fehlen.** Sie haben das Lesen erlaubt, als gespeicherte Sitzungen noch nicht dazugehörten. Lassen Sie das Terminal einer solchen Sitzung offen, führen Sie **CoAI: hosts read over ssh** (über ssh gelesene Hosts) aus, und wählen Sie **Allow the saved sessions too…** (auch die gespeicherten Sitzungen erlauben).

**„jq is missing on this host“ (jq fehlt auf diesem Host).** Dort wird das Programm `jq` gebraucht. Klicken Sie auf **Copy install command** (Installationsbefehl kopieren), wenn der Knopf da ist, und führen Sie den Befehl selbst auf diesem Host aus.

**Das letzte Lesen ist fehlgeschlagen.** Der Host hat über ssh nicht geantwortet. Der Tab behält die älteren Zahlen und zeigt, wie alt sie sind. Prüfen Sie, ob `ssh` zu diesem Host in einem Terminal funktioniert.

**„Quota not read“ (Kontingent nicht gelesen) bei Antigravity.** Der Befehl für das Kontingent hat keine Zahlen geliefert, darum fragt coai diesen Host nicht mehr. Klicken Sie auf **Refresh now**, wenn die Meldung sagt, dass es dann wieder fragt. Sonst fragt es wieder, wenn Antigravity dort aktualisiert wurde, oder nach **Read this host again**.

**„runs as root although … is writable by another user“ (läuft als root, obwohl ein anderer Benutzer dort schreiben darf).** Ein anderer Benutzer dieses Rechners könnte ein Programm austauschen, das root startet. Korrigieren Sie den Besitzer und die Rechte dieses Ordners.

**Nach dem Neuladen des Fensters ist der Tab weg.** Er öffnet sich nicht von selbst wieder. Klicken Sie auf das Symbol.
