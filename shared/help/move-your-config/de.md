<!-- en: d9b2f15c7f9f -->
# Die Einrichtung mitnehmen: Export config und Import config

## whatItIs

Das ⋯-Menü der ConnectOtherAIs-Seitenleiste → **Export config** schreibt alles, was Sie geändert haben, in eine JSON-Datei: jede Einstellung, deren Wert vom Standard abweicht, und den Text jedes Prompts, den Sie geschrieben haben. **Import config** liest eine solche Datei zurück und wendet sie nach einer Bestätigung an.

## why

Ein über Wochen abgestimmtes Panel — Prüfer, Modelle, Schwellen, Rollen und ihre Prompts — wird sonst auf jedem neuen Rechner von Hand neu gebaut und per Screenshot mit Kollegen geteilt.

## setup

Nichts einzurichten. Die Datei ist lesbares JSON, das Sie in einem Repository ablegen oder weitergeben können.

## usage

Der Import sagt vorher, was er tun wird: wie viele Einstellungen und Prompt-Texte, wie viele dieser Texte vorhandenen Text ersetzen, und alles, was er NICHT anwendet, jeweils mit Grund. Einstellungen, die die Datei nicht nennt, bleiben, wie sie sind, und nichts wird gelöscht. Ein CLI-Pfad, den dieser Rechner für einen Prüfer schon hat, bleibt erhalten, weil der Export jeden Pfad weglässt.

## whatCanGoWrong

**Ein Geheimnis und der Aufbau dieses Rechners reisen nie mit**: der Zugangsschlüssel zum Tresor, das Datenverzeichnis, welche Seite des Rechners dieses Fenster ist, die Ordner, die eine Festplatten-Zeile des Fragen-Konsultanten lesen darf, und jeder CLI-Pfad. Token sind gar keine Einstellungen und werden nie gelesen. Überschreibungen pro Seite werden weder exportiert noch geändert — nur der gemeinsame Wert.

Eine Datei einer anderen Version dieser Erweiterung wird mit einem Satz abgelehnt statt halb gelesen, und eine Einstellung, die dieser Build nicht kennt, wird namentlich abgelehnt, während der Rest angewendet wird. Scheitert ein Schreibvorgang mittendrin, wird alles, was der Import schon geändert hatte, zurückgesetzt, und die Meldung sagt es — oder nennt, was nicht zurückging.
