<!-- en: 18d5f1c4dd96 -->
<!-- words: Sicherung, sichern, Backup, Kopie, speichern, wiederherstellen, zurückholen, Daten verloren, Zeitplan, täglich, Laufwerk, Festplatte kaputt, Wiederherstellungspunkt, Reihe, NAS, coai-backups, restore -->
# Ihre Daten sichern und wiederherstellen

## whatItIs

coai kann seinen Datenordner auf ein anderes Laufwerk kopieren, ein- oder zweimal am Tag oder wenn Sie auf einen Knopf klicken. Jede Kopie ist ein Wiederherstellungspunkt: Aus ihr bekommen Sie Ihren Verlauf so zurück, wie er zu dieser Zeit war.

![backup] Setup, MCP server: der Bereich Backup nach einer fertigen Sicherung.

## why

Ihre Prüfrunden, Chats und Prompt-Texte liegen in einem Ordner auf einem Datenträger. Eine Kopie auf einem zweiten Laufwerk übersteht eine kaputte Festplatte und ein Versehen.

## setup

- Öffnen Sie auf der Settings-Seite (Einstellungen) **Setup**, dann **MCP server**, und gehen Sie zu **Backup** (Sicherung).
- Wählen Sie unter **Schedule** (Zeitplan): **Off** (aus), **Daily** (täglich) oder **Every 12 hours** (alle 12 Stunden). Voreingestellt ist **Daily**, also einmal am Tag ab 5 Uhr morgens Ihrer Ortszeit.
- Klicken Sie auf **Choose…** (auswählen), und nehmen Sie einen Ordner auf einem anderen Laufwerk. coai legt darin den Ordner `coai-backups` an und beginnt mit der ersten Sicherung.
- Warten Sie, bis in der Zeile **Last backup** (letzte Sicherung) das Wort „complete“ (vollständig) steht.

Solange Sie keinen Ordner gewählt haben, wird nichts gesichert. Ihre Auswahl steht in den Einstellungen `coai.backupDirectory` und `coai.backupSchedule`. Dieselben Knöpfe gibt es in der Befehlspalette: **Choose the backup folder** (Ordner wählen), **Back up your data now** (jetzt sichern) und **Restore a backup** (Sicherung wiederherstellen).

## usage

**Im Alltag ist nichts zu tun.** Eine Sicherung startet von selbst, wenn sie fällig ist und VS Code oder Ihr KI-Client läuft. Sie kopiert nur geänderte Dateien und liest jede Datei, die sie geschrieben hat, zur Kontrolle noch einmal. Die neuesten 7 Wiederherstellungspunkte werden aufbewahrt. Die Uhrzeiten auf der Seite sind in UTC.

**Nicht enthalten sind** die Anmeldungen bei Team-Servern, die Claude-Schlüssel für Aufträge und Aufträge, die noch nicht fertig sind. Melden Sie sich nach einer Wiederherstellung neu an, und fügen Sie die Schlüssel wieder hinzu.

**Wiederherstellen.**

- Klicken Sie auf **Restore a backup…**, und wählen Sie einen Wiederherstellungspunkt. Auf einem neuen PC fragt coai zuerst nach dem Ordner der Sicherung: Er heißt `default` und liegt in `coai-backups`, oder er trägt den Namen der Umgebung.
- Wählen Sie einen leeren Ordner. coai stellt nie in den Ordner wieder her, der gerade benutzt wird.
- Warten Sie auf die Zeile, die sagt, wie viele Dateien wiederhergestellt wurden. Das Fenster dürfen Sie währenddessen schließen.
- Klicken Sie auf **Change where your data lives…** (anderen Datenordner wählen), und nehmen Sie den wiederhergestellten Ordner. coai kopiert einen neuen Eintrag für die Einstellungen Ihres KI-Clients. Fügen Sie ihn dort ein, starten Sie den Client neu, und laden Sie Ihre VS-Code-Fenster neu.
- Klicken Sie auf **Choose…**, und nehmen Sie wieder den Ordner für die Sicherungen. coai sieht dort die alten Sicherungen und bietet **Continue this series here** (diese Reihe hier fortsetzen) an. Klicken Sie darauf, dann kommen die nächsten Sicherungen an dieselbe Stelle.

## whatCanGoWrong

![missing] Der Ordner für die Sicherungen wurde nicht gefunden. Der Bereich sagt, was nicht geklappt hat und was zu tun ist.

**„The last attempt failed“ (der letzte Versuch ist fehlgeschlagen).** Die rote Zeile nennt den Grund und die Zeile darunter die Abhilfe. Meistens ist das Laufwerk nicht angeschlossen oder voll. Beheben Sie das, und klicken Sie auf **Back up now** (jetzt sichern); von selbst versucht coai es nach einer Stunde wieder. Die älteren Wiederherstellungspunkte sind weiterhin in Ordnung.

**„The folder … is saved, but the server has not read it yet.“ (gespeichert, aber vom Server noch nicht gelesen)** Der Server übernimmt einen neuen Ordner innerhalb von Sekunden. Warten Sie einen Moment, und klicken Sie auf **Start a new series here** (hier eine neue Reihe beginnen). Sagt die Seite immer noch, dass kein Ordner gewählt ist, klicken Sie noch einmal auf **Choose…**. Die Erweiterung bis einschließlich Version 3.6.0 verlor den Ordner an dieser Stelle; aktualisieren Sie also auch die Erweiterung.

**Der Ordner liegt auf demselben Laufwerk wie die Daten.** coai warnt Sie, denn eine solche Kopie übersteht keine kaputte Festplatte. Wählen Sie ein anderes Laufwerk, oder klicken Sie auf **Use it anyway** (trotzdem benutzen).

**Der Ordner wird abgelehnt.** Nicht erlaubt sind der Datenordner selbst, jeder Ordner darin und jeder Ordner, in dem er liegt.

**In dem Ordner liegen die Sicherungen einer anderen Installation.** Klicken Sie nur dann auf **Continue this series here**, wenn es diese Installation nicht mehr gibt, zum Beispiel weil Sie den PC neu aufgesetzt haben. Sonst wählen Sie einen anderen Ordner.

**Der MCP-Server kennt die Sicherung nicht.** Er ist zu alt. Aktualisieren Sie ihn auf derselben Seite.

**Keine Erweiterung lässt sich mehr starten.** Im Repository von coai gibt es die Skripte `scripts/backup/restore-by-hand.sh` und `scripts/backup/restore-by-hand.ps1`. Damit lassen sich die Daten ohne coai wiederherstellen.
