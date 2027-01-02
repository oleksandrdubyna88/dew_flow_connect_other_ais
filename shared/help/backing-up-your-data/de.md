<!-- en: 27f5ba608559 -->
# Sicherung des Datenordners

## whatItIs

coai kopiert seinen Datenordner — die Rundendatenbank, die Sitzungen, die Chats und die von Ihnen bearbeiteten Prompts — in einen Sicherungsordner Ihrer Wahl, als Wiederherstellungspunkte: die neuesten sieben Ordner mit Datum, je mit einer `manifest.json`, die jede Datei und ihren SHA-256 nennt. `keys/` und `servers/` werden nie kopiert. Es ist eine Kopie, kein Spiegel: Ein Wiederherstellungspunkt ist ein Stand, zu dem Sie zurückkehren können.

## why

Ein Ordner auf einem NAS verschwindet mit dem NAS, und ein verschobener Datenordner liegt auf einer einzigen Platte. Eine Sicherung auf einem anderen Laufwerk übersteht das, und ein Wiederherstellungspunkt wird Datei für Datei geprüft: Eine falsche Kopie sagt das selbst, statt heil auszusehen.

## setup

Öffnen Sie **Setup › MCP server › Backup** (oder die Befehlspalette: **Choose the backup folder**) und drücken Sie **Choose…**. Wählen Sie einen Ordner auf einem ANDEREN Laufwerk als Ihre Daten. coai legt den genannten Ordner nie an, nur sein eigenes `coai-backups` darin; der erste Druck beginnt dort eine Serie und dann die erste Sicherung. Der Ordner wird pro Seite der Maschine als `coai.backupDirectory` gehalten (der Server liest ihn als `COAI_BACKUP_DIR`), der Zeitplan als `coai.backupSchedule`: off, daily (der erste Start nach 5 Uhr) oder alle 12 Stunden.

## usage

**Back up now** (Palette: **Back up your data now**) startet sofort eine Sicherung und zeigt die Antwort des Servers, auch einen Fehler in den ersten Sekunden; danach zeigt der Block den Fortschritt eines laufenden Durchgangs und anschließend Zeit, Größe und das Kopierte. **Restore a backup…** (Palette: **Restore a backup**) listet die Wiederherstellungspunkte, fragt nach einem LEEREN Ordner und stellt dort wieder her — nie in einen aktiven Datenordner; danach richtet **Change where your data lives…** coai darauf aus. Ein Ordner, der schon eine Serie enthält, wird nie neu begonnen: Der Block bietet **Continue this series here** an. Ein Ordner auf derselben Platte wie Ihre Daten wird abgelehnt, bis Sie **Use it anyway** drücken. Von Hand, ohne coai, kopieren `scripts/backup/restore-by-hand.sh` oder `restore-by-hand.ps1` (beide in der README beschrieben) genau die Dateien, die ein Manifest nennt; führen Sie danach `coai-mcp --backup-restore --repair-rounds <der wiederhergestellte Ordner>` aus, das die Runden nachträgt, die die Sitzungsdateien enthalten und die Datenbank nicht.

## whatCanGoWrong

Eine fehlgeschlagene Sicherung zeigt ihren Grund in Rot mit dem, was zu tun ist: Der Ordner fehlt (Laufwerk verbinden), ist nicht beschreibbar, überschneidet sich mit Ihren Daten, das Laufwerk nahm keine Daten mehr an (10 Minuten ohne ein Byte) oder der Lauf dauerte über 6 Stunden. Zwei unterbrochene Läufe hintereinander gelten als Fehler. Eine Sicherung läuft nur, solange coai-mcp oder diese Erweiterung läuft; es gibt keine Aufgabe im Betriebssystem. Sagt der Block, dieses coai-mcp kenne die Sicherung nicht, sind Ihre Einstellungen gespeichert, und die Schaltflächen warten auf ein Update des MCP-Servers.
