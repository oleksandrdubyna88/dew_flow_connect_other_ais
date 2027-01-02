<!-- en: 2e1b016889a2 -->
<!-- words: mcp, Werkzeuge, Tools, Prompts, Protokoll, Ablauf, Reihenfolge, open, resolve, Urteil, verdict, proceed, revise, not_reviewed, good_enough, status, providers, help, Gate, Befund, annehmen, ablehnen, manuelle Tests, verpflichtende Beratung -->
# Unter der Haube: wie Ihre KI mit coai spricht

## whatItIs

`coai-mcp` gibt Ihrer KI eine Reihe von Werkzeugen. Die KI ruft sie in einer festen Reihenfolge auf, und coai antwortet mit Befunden und Urteilen. Sie selbst rufen keines davon auf. Dieser Artikel hilft Ihnen zu verstehen, wovon Ihre KI spricht, wenn sie sagt, was sie gerade tut.

![talk] Zeichnung: Eine KI arbeitet sich durch das Plan-Gate.

## why

coai verlässt sich nicht darauf, dass eine KI die Reihenfolge einhält. Einen falschen Schritt lehnt es ab. `review_code` wird abgelehnt, solange die Planstufe nicht bestanden ist. `review_tests` wird abgelehnt, solange die Code-Stufe nicht bestanden ist. Nach jeder Runde muss die KI `resolve` aufrufen, auch wenn es keine Befunde gibt. Vorher geht nichts weiter.

## setup

Nichts zu tun. Das coai-Snippet in Ihrem Repository sagt der KI die Reihenfolge.

## usage

**Der Weg einer Änderung:**

- `open` beginnt die Sitzung für ein Repository und einen Branch. Ein zweites `open` setzt dieselbe Sitzung fort.
- `review_plan` schickt den Plan an die Prüfer und bringt ihre Befunde zurück.
- `resolve` hält zu jedem Befund eine Antwort fest: angenommen oder abgelehnt. Eine Ablehnung braucht einen Grund.
- Verlangt das Urteil es, verbessert die KI den Plan und schickt ihn noch einmal.
- `review_code` tut dasselbe für den Code und `review_tests` für die Tests. Beide lesen nur, was auf dem Branch committet ist.
- Können nur Sie etwas prüfen, zeigt `show_manual_tests` es Ihnen, und `manual_test_result` liest Ihre Antworten.

**Fragen unterwegs.** An festen Stellen muss die KI zuerst mit `cons` ein anderes Modell fragen: vor einem Plan, wenn der Plan geschrieben ist, bevor Zeichnungen gezeigt werden und vor einer Runde manueller Tests. Die Antworten von `open`, `status` und `resolve` nennen die Frage, die jetzt fällig ist. Ohne sie wird der nächste Schritt abgelehnt. Es genügt zu fragen: Ein Modell, das nicht antwortet, hält nichts auf. Ausschalten können Sie das unter **Settings › Cons & consask › Cons** (in den Einstellungen).

**Die Urteile:**

- `proceed` (weiter): Es sind wenige Befunde, oder sie wiegen nicht schwer. Es geht weiter.
- `revise` (überarbeiten): Die KI muss die Arbeit verbessern und noch einmal fragen.
- `good_enough` (gut genug): Die Stufe hat keine Runden mehr, und einige Befunde sind offen. Die Arbeit geht weiter, und die KI muss Ihnen davon berichten.
- `not_reviewed` (nicht geprüft): Die normalen Prüfer haben nicht geantwortet. Die Arbeit geht weiter, aber sie wurde nicht geprüft. Das gilt nicht als bestanden.
- `skipped` (übersprungen): Diese Prüfung lief nicht, und coai nennt den Grund.

Kein Urteil wartet auf einen Menschen. Das Design-Gate und das Architektur-Gate können warten, bis Sie eine Variante wählen. Die manuellen Tests vor einer Veröffentlichung warten auf Ihre Antworten. Lesen Sie, was Ihre KI am Ende berichtet.

**Ein abgelehnter Befund** zählt in späteren Runden nicht wieder, außer ein Prüfer bringt ein neues Argument.

**Andere Prüfungen:** `review_document` ist für ein Dokument, das das Ergebnis der Aufgabe ist, zum Beispiel eine Spezifikation. `review_feature` ist für ein fertiges Feature als Ganzes, vor dem Release. `review_variants`, `show_variants` und `variant_choice` gehören zum Design-Gate und zum Architektur-Gate, in dieser Reihenfolge.

**Manuelle Tests:** `record_manual_skip` hält fest, dass Ihr Grund für einen übersprungenen Test im Issue steht. `close_manual_tests` beendet die Tests einer Arbeit, die aufgegeben wird.

**Werkzeuge, die nichts ändern:**

- `providers` sagt, welche Prüfer bereit sind und warum einer es nicht ist.
- `status` zeigt, wo eine Sitzung steht. Es nennt auch die Befunde, die auf eine Antwort warten. Hat eine KI eine Antwort verloren, findet sie die Befunde dort.
- `conventions` sagt, wo die Kopie Ihrer gemeinsamen Regeln liegt.
- `roles` nennt die Modelle für die Aufträge, die coai selbst startet, und die Grenzen für einen Arbeitsplan.
- `help` ist diese Hilfe, auf Englisch. Fragen Sie Ihre KI „Wie mache ich … in coai?“, oder zeigen Sie ihr eine Fehlermeldung, dann kann sie hier nachsehen. `help` funktioniert ohne Netz und auch dann, wenn Ihre Einstellungen kaputt sind.

**Rat:** `cons` fragt ein anderes Modell, an den festen Stellen und wenn die KI nicht weiterkommt, und `cons_close` hält fest, wie das ausging. `consask` fragt mehrere Modelle, bevor die KI Sie fragt.

**Arbeit, die coai selbst startet:** `validate_work`, `start_work`, `work_status` und `work_cancel` prüfen einen ganzen Arbeitsplan und führen ihn aus. `start_role`, `role_status` und `role_cancel` sind für einen einzelnen Helfer, zum Beispiel einen Coder.

`ask_human` tut nichts mehr. Es sagt der KI nur, dass sie Sie direkt in Ihrem Gespräch fragen soll.

**Prompts.** `cons` ist auch ein Befehl, den Sie selbst eingeben können. In Claude Code tippen Sie `/mcp__coai__cons` und dahinter, wenn Sie möchten, Ihr Problem. `gate-draw` sagt der KI, wie sie die Varianten für ein Gate zeichnen soll.

## whatCanGoWrong

**Die KI sagt, dass `review_code` abgelehnt wurde.** Dafür gibt es vier häufige Gründe: Die Planstufe ist nicht bestanden, für die letzte Runde fehlt `resolve`, ein Design- oder Architektur-Gate wartet auf eine Auswahl, oder die Änderungen sind nicht committet. Sagen Sie ihr, dass sie `status` aufrufen und das zuerst erledigen soll.

**Die KI sagt, dass eine Beratung fehlt.** Sie hat vergessen, an einer festen Stelle ein anderes Modell zu fragen. Sagen Sie ihr, dass sie `status` aufrufen und die Frage, die dort steht, mit `cons` stellen soll.

**Die KI nimmt alles an, und die Runden hören nicht auf.** Jede Änderung bringt neuen Text und neue Befunde. Sagen Sie ihr, dass sie schon in der ersten Runde ablehnen soll, was falsch ist, und zwar mit Begründung.

**Die KI sieht die Werkzeuge nicht.** Was dann zu tun ist, steht im Artikel über die Installation des Servers.
