<!-- en: 9b4b79d382c1 -->
<!-- words: Rolle, Auftrag, Aufträge, start_role, role_status, role_cancel, roles, coder, scout, judge, ba, orchestrator, important, Modell, Ersatzmodell, Subagent, Helfer, COAI_ROLES_MODELS, im Hintergrund, role jobs, role models -->
# Aufträge für Rollen: andere Modelle erledigen einen Teil der Arbeit

## whatItIs

Ein Auftrag ist ein Stück Arbeit, das Ihre KI einem anderen Modell gibt: etwas im Code finden, einen Plan beurteilen oder eine Story schreiben. Der Auftrag läuft im Hintergrund, und Ihre KI bekommt das Ergebnis.

Ein Auftrag läuft weiter, auch wenn Sie Ihre KI oder VS Code schließen. Das sind die Rollen:

- **scout** (Kundschafter) findet etwas heraus. Er liest den Code und antwortet mit Datei und Zeile, und coai prüft, ob diese Zeile wirklich da ist.
- **judge** (Richter) entscheidet oder prüft eine Frage: zustimmen, überarbeiten oder ablehnen, mit den Gründen.
- **coder** (Programmierer) schreibt eine Story eines Arbeitsplans, auf einem eigenen Branch. coai führt Ihre Tests aus und committet. Der Coder tut das nie.
- **ba** (Analyse) plant: Er schreibt die Storys für ein Epic, das noch keine hat.

Scout und Judge lesen nur.

## why

Das Modell, mit dem Sie sprechen, ist oft das teuerste, und es muss nicht alles selbst machen. Suchen kann ein kleines Modell, urteilen ein starkes, und Ihr Hauptgespräch bleibt kurz.

## setup

Jede Rolle hat eine Liste von Modellen. Gefragt wird das erste, und wenn es abbricht, versucht coai es mit dem nächsten. Die Listen sind gefüllt, wenn Claude Code Ihre Haupt-KI ist. Bei Codex oder Antigravity sind sie leer, und Sie füllen sie selbst. Um die Listen zu sehen, öffnen Sie in den Settings (Einstellungen) den Tab **Setup** und wählen **Role models** (Modelle für die Rollen).

![table] Die Tabelle unter Settings › Setup › Role models, auch ein Codex-Modell hat ein Häkchen. Jede Zeile ist eine Rolle mit ihren Modellen, in der Reihenfolge, in der coai sie versucht.

- **orchestrator** (Koordinator) beantwortet in einem Arbeitslauf die Befunde der Prüfer, wenn es sonst niemand tut.
- **important** (wichtig) ist die Liste für den Judge und für Storys, bei denen es um Sicherheit geht oder die zu den schwersten gehören.
- Für andere Storys sagt die Zeile **Coder by task complexity** (Coder nach Schwierigkeit) unter der Tabelle, welches Modell zuerst gefragt wird.

Unter der Tabelle zeigt die Seite die Helfer, die Claude Code, Codex und Antigravity selbst haben. Diese ändern Sie in der jeweiligen App, nicht in coai.

**Um eine Liste zu ändern**, setzen Sie für Ihr Benutzerkonto die Umgebungsvariable `COAI_ROLES_MODELS`, und starten Sie dann VS Code und Ihre KI neu. Nennen Sie nur die Rollen, die Sie ändern möchten. Soll zum Beispiel immer Haiku der Scout sein:

`COAI_ROLES_MODELS={"scout":[{"vendor":"claude","model":"haiku"}]}`

**Aufträge mit Claude brauchen einen eigenen Schlüssel.** Ihre Anmeldung benutzen sie nicht, außer Sie erlauben es. Siehe „Toolchains“. Der Coder arbeitet nur unter Linux und in WSL und braucht dort `systemd`.

## usage

Bitten Sie Ihre KI einfach mit Ihren eigenen Worten darum. Sie benutzt diese Werkzeuge von coai:

- `start_role` startet einen Auftrag: „Frag einen coai-Scout, wo die Summe des Warenkorbs berechnet wird.“
- `role_status` sagt, wie weit ein Auftrag ist, welches Modell daran arbeitet und was herauskam.
- `role_cancel` beendet einen Auftrag.
- `roles` sagt Ihrer KI, welche Modelle sie für jede Rolle hat.

Sie können ein Modell nennen: „Nimm dafür Haiku.“ Ein Judge nimmt nur ein Modell aus der Liste **important**.

Ein Auftrag darf 30 Minuten dauern, der eines Coders 60. Sie können auch eine andere Zeit verlangen, bis zu 24 Stunden. Drei Aufträge können gleichzeitig laufen, in WSL zwei. Für Coder gibt es eine eigene Grenze, die vom Computer abhängt.

Ein Coder braucht eine Story eines Arbeitsplans, die Datei `story.yaml`. Einem Scout oder Judge reicht eine Frage. Ändern Sie keine Dateien im Projekt, solange ein Scout, ein Judge oder ein BA arbeitet: Der Auftrag würde sonst abbrechen.

Das Ergebnis eines Coders ist der Branch `coder/<ID of the job>`. Nichts wird gemergt oder gepusht. Bitten Sie Ihre KI, den Branch von coai prüfen zu lassen, und mergen Sie ihn, wenn Sie zufrieden sind. Für diese Prüfung muss der Plan schon genehmigt gewesen sein, bevor der Coder anfing.

## whatCanGoWrong

**„the claude key pool of this device is empty“ (es gibt keinen Claude-Schlüssel für Aufträge).** Fügen Sie einen Schlüssel hinzu, siehe „Toolchains“.

**Der Auftrag wird abgelehnt, weil zu viele Aufträge laufen.** Die Meldung nennt sie. Warten Sie auf einen davon, oder bitten Sie Ihre KI, einen zu beenden.

**Ein anderes Modell hat geantwortet.** Das erste hatte sein Limit erreicht, lehnte ab oder brach ab. coai sagt Ihnen, dass gewechselt wurde. `role_status` nennt jedes Modell, das gefragt wurde.

**Ein Coder endet mit `not-green`.** Die Tests schlagen noch fehl, obwohl der Coder versucht hat, seine Arbeit zu reparieren. Er versucht es höchstens dreimal, außer Sie haben das geändert. Seine Arbeit ist auf seinem Branch. Sehen Sie sie an, oder machen Sie die Story kleiner.

**Ein Coder endet mit `not-configured`.** coai weiß nicht, wie man Ihr Projekt testet. Siehe „Toolchains“.

**Der Zustand ist `lost` (verloren).** Der Auftrag brach ohne Ergebnis ab, zum Beispiel weil der Computer ausgeschaltet wurde. Starten Sie ihn noch einmal.

**„Not used (the default stands)“ (nicht benutzt, es gilt der Standard) über der Tabelle.** Eine Ihrer Einstellungen für die Rollen enthält einen Fehler, zum Beispiel `COAI_ROLES_MODELS`. Der Satz sagt, wo, und coai benutzt stattdessen seine eigene Liste.
