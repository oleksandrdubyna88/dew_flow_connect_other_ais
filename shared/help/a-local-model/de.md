<!-- en: f638f2d45d40 -->
# Ein Modell auf dem eigenen Rechner als Prüfer

## whatItIs

Ein Prüfer namens **local**, hinter dem eine Engine auf diesem Rechner steht — Ollama, ein vLLM oder alles, was dieselbe OpenAI-kompatible Form spricht. Seine Modellauswahl ist das, was SIE installiert haben, mit Parametergröße, Quantisierung und Größe auf der Platte: was installiert ist, ist eine Tatsache über Ihren Rechner und keine Liste, die diese Erweiterung mitbringen könnte.

## why

Er kostet pro Runde nichts, und nichts verlässt das Haus. Damit ist er der Prüfer, den man sich bei jedem Push leisten kann — und der einzige für eine Änderung, die nirgendwohin geschickt werden darf. Er ist eine ANDERE Art Prüfer als die gehosteten, nicht eine billigere: das Panel gibt es, damit man mischt.

## setup

Über **＋ Add a model** auf **Models** hinzufügen — es läuft auf *der GPU dieses Rechners* —, und die Karte füllt sich selbst: die Engine wird auf 11434 (Ollama) und 8000 (vLLM) gesucht, und die Auswahl zeigt, was sie hat. Wird nichts gefunden, sagt die Karte, wo gesucht wurde und warum es nicht ging — abgelehnt, Zeitüberschreitung, seltsame Antwort — statt eine leere Liste zu zeigen.

Das Endpunktfeld, unter **Connection**, ist für alles, was die Suche nicht sieht: ein vLLM auf einem anderen Port, ein Rechner im Netz, eine Engine hinter einem Proxy. Es will die OpenAI-kompatible Basis, endend auf `/v1` — **nicht** die Adresse, die man im Browser öffnet: Ollama bedient seine eigene API an der Wurzel und die kompatible unter `/v1`, und eine Basis ohne das scheitert bei der ersten Prüfung an einem 404, der wie ein Modellproblem aussieht.

⟳ fragt die Engine erneut. Eine erfolgreiche Suche wird eine Minute zwischengespeichert, damit das Panel nicht bei jedem Neuzeichnen Modelle auflistet — ein gerade geholtes Modell ist also noch nicht da; genau dafür ist der Knopf.

## usage

**Geben Sie ihm Platz.** Eine Prüfung ist der Prompt, der Plan oder das Diff und das Schema, alles in einer Anfrage. Ein Modell mit kleinem Kontextfenster lehnt ab, statt schlecht zu antworten — ehrlich, und die Runde ist trotzdem verbraucht. Wo Sie die Wahl haben, nehmen Sie die Variante mit dem größeren Kontext.

Diese Karte hat kein ▶ und kein ⤓, und ihr ⟳ ist kein Update, denn das sind die Knöpfe einer CLI: hier gibt es nichts anzumelden, zu installieren oder zu aktualisieren. Hier fragt ⟳ die Engine erneut, was sie hat, und ⇄ daneben erscheint nur im WSL-Fall unten. Token WERDEN gezählt — die Engine meldet sie und sie erscheinen in **What each AI has used** in **Show review rounds** — aber Geld ist ein Strich: ein Modell auf Ihrer eigenen Hardware hat keine Token-Rechnung. Es kostet Strom und eine belegte Karte, und beides sieht dieses Panel nicht.

## whatCanGoWrong

**Ein Endpunkt, der nicht auf diesem Rechner ist, wird auf der Karte angesagt, in Rot.** Jede Prüfung schickt den Prompt dorthin — Ihren Plan, Ihre Diffs und die Dateiinhalte drumherum. Genau dafür ist eine entfernte Engine da, und genau so verlässt Quelltext versehentlich das Haus, deshalb nennt die Karte den Host und was dorthin geht. Benutzen Sie nur einen, den Sie kontrollieren.

**In einem an WSL angebundenen Fenster stehen einer Engine auf der Windows-Seite ZWEI Dinge im Weg.** Sie ist an `127.0.0.1` gebunden — starten Sie sie mit `OLLAMA_HOST=0.0.0.0`; und `127.0.0.1` auf dieser Seite ist WSLs eigenes Loopback, nicht der Windows-Host, also muss der Endpunkt auf die Adresse des Windows-Hosts zeigen. Antwortet die Engine von der Windows-Seite und diese Distribution erreicht sie nicht, bekommt die Karte ein ⇄ — **Switch WSL to mirrored networking** —, den anderen Ausweg: es zeigt Ihnen genau, was es schreiben wird, und schreibt dann `networkingMode=mirrored` in die Windows-`.wslconfig`; danach teilt WSL die Schnittstellen des Hosts, und `127.0.0.1` ist ohne weitere Einrichtung die richtige Adresse. WSL neu starten kann es nicht für Sie — das ist `wsl --shutdown` unter Windows, und es würde die Distribution beenden, in der diese Erweiterung läuft. Die Einstellung gilt für alle Distributionen, manche VPN-Clients vertragen sie nicht, und ein erneuter Druck auf ⇄ nimmt sie zurück.

**Ein Modell, das die Engine nicht mehr führt,** bleibt mit *NOT on this engine any more* in der Liste — statt zu verschwinden (das würde Ihren Prüfer still austauschen) oder normal auszusehen (das würde eine Runde an ein Modell schicken, das 404 antwortet).
