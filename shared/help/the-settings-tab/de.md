<!-- en: 199a10376eef -->
# Das Panel und der Settings-Tab

## whatItIs

Die Seitenleiste zeigt, was gerade passiert: **Active questions** — woran der Consask gerade arbeitet, —, dann **Notifications**, **Design gates** und **Architecture gates** — die Dateien der beiden Gates —,  **Phrases** und **Bugz**. Alles, was Sie einmal einrichten, liegt im Tab **Settings**, den das Zahnrad neben der Hilfe-Schaltfläche in der Titelleiste des Panels öffnet. Er hat sieben Tabs, in dieser Reihenfolge. **Models** ist jedes Modell, das diese Seite nutzen kann, einmal angelegt, jedes eine Karte, auf der angehakt ist, wofür es verwendet wird. **Reviews** enthält das Review-Gate in vier Unter-Tabs: **Stages** (Runden und Schwelle jeder Rolle, die Verteil-Schalter und was ein Reviewer bekommt), **Roles & prompts** (die Rollen, ihre Prompts und der eine Schalter jeder Rolle), **The gate** (was passiert, wenn die Runden aufgebraucht sind) und **Limits**. **Cons & consask** enthält **Cons** und **Consask**. **Chat** ist, auf welchem Modell ein Chat öffnet, wie eine Stelle gesendet wird, und die Prompt-Vorlagen. **Setup** enthält **Vendor keys**, **Team servers**, **MCP server** und **This side**. **Prompts & Commands** listet jeden Text, den coai an ein Modell sendet oder der Haupt-KI gibt, mit seiner Größe, und lässt dich einen eigenen Text für einen Prompt speichern, den der Server erlaubt. **Plans** zeigt jeden Plan der geöffneten Ordner als Baum mit Status und Fortschritt. Jeder Tab lädt sich beim ersten Öffnen, und die Befehle **CoAI: Prompts and Commands** und **CoAI: show the plans** öffnen die Einstellungen auf diesen Tabs.

## why

Vierzehn eingeklappte Abschnitte in einer schmalen Spalte hießen: an zehn einmal eingerichteten Dingen vorbeiscrollen, um die vier zu erreichen, für die man wiederkommt. Die Tabs enthalten dieselben Bedienelemente wie die Abschnitte, mit derselben Wirkung — geändert hat sich nur, wo sie gezeichnet werden —, eine Wahl im Tab wird also genau so gespeichert wie dieselbe Wahl in der Seitenleiste. **Models steht zuerst**, weil ein Modell einmal definiert wird und jede Funktion daraus wählt: ein Reviewer, ein Konsultant, eine Zeile des Consask, ein Sicherheitspaar, der Chat und Bugz nennen jeweils ein Modell auf Models, statt eine Kopie seiner Einstellungen zu halten — eine Karte zu bearbeiten ändert dieses Modell also überall, wo es verwendet wird.

## setup

Nichts einzurichten. **ConnectOtherAIs: Settings** in der Befehlspalette öffnet denselben Tab. Es gibt einen pro Fenster: ein erneuter Klick auf das Zahnrad holt ihn zurück, statt einen zweiten zu öffnen, und er öffnet sich an dem Ort, an dem Sie in diesem Fenster zuletzt waren.

**Dies ist die einzige Settings-Seite.** Die Seite, die sie ersetzt hat, ist fort, und mit ihr deren eigene Tabs für Reviewer, Rollen, Gate-Befehle und Chat-Vorlagen sowie der Schalter zwischen den beiden Seiten. Drei Befehle jener Seite — **Edit review roles**, **Edit the gate's commands** und **Edit chat presets** — bleiben noch ein Release lang in der Befehlspalette und öffnen diesen Tab bei **Reviews › Roles & prompts**, **Reviews › Commands** und **Chat**. Ein Link auf einen alten Ort öffnet den Ort, der ihn jetzt enthält.

## usage

Klicken Sie auf einen Tab oder nutzen Sie die Tastatur: Links und Rechts wandern die Leiste entlang und springen an den Enden auf die andere Seite, Pos1 und Ende gehen zum ersten und letzten Tab, Tab verlässt die Leiste. Ein Tab mit Unter-Tabs hat eine eigene Leiste, die genauso funktioniert, und sie öffnet sich auf dem Unter-Tab, auf dem Sie dort zuletzt waren. Jede Änderung wird sofort gespeichert, wie in der Seitenleiste, und eine neue Antwort — eine CLI-Version, eine Modellliste, ein Preis — erscheint, sobald sie eintrifft. Strg+F durchsucht den Ort, an dem Sie sind. Die beiden ±-Paare neben dem Titel ändern hier wie auf jeder anderen Seite die Textgröße und ihren Ton.

**Am Ort einer Funktion — Consultants, Security lane, Chat — nennt eine Zeile oben die Modelle, die für sie angehakt sind**, und **Change on Models** öffnet Models, eingegrenzt auf die Modelle, die für diese Funktion angehakt sind. **Edit roles…**, in Reviews › Stages, und **Edit commands…**, in Reviews › The gate, springen zu Reviews › Roles & prompts und Reviews › Commands.

**Ein kleines ? neben einer Einstellung sagt, was sie bedeutet**, wenn Sie mit der Maus darüberfahren: was die Einstellung tut und warum es sie gibt, in einem Satz, nach dem Sie handeln können. Diese Seiten sagen dasselbe ausführlich; das ? ist für den Moment, in dem Sie auf das Bedienelement schauen. Ein Tab, auf dessen Ort ein Pfad dieser Seite liegt, der jetzt nicht gefunden wird, trägt hinter seiner Beschriftung ein rotes ● mit der Anzahl — die Worte stehen in seinem Tooltip —, und die Zeile selbst ist darin markiert.

## whatCanGoWrong

Das Zahnrad erscheint, solange der Mauszeiger über dem Panel ist oder es den Fokus hat, wie jede Titelleisten-Schaltfläche in VS Code; der Eintrag in der Befehlspalette ist immer da. Nach einem Neuladen des Fensters kommt der Settings-Tab nicht von selbst zurück — klicken Sie erneut auf das Zahnrad, und er öffnet sich auf **Models**, denn welcher Ort offen war, wird nur so lange behalten, wie das Fenster lebt. Eine laufende Konsultation steht in **Show review rounds** unter *Consultations*, nicht in **Cons & consask › Cons**: Im Protokoll sehen Sie sie, und in Consultants entscheiden Sie, wer gefragt wird.
