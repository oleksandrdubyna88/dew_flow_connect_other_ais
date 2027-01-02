<!-- en: 65227cec0e36 -->
# Der Berater: ein zweiter Anbieter für eine festgefahrene KI

## whatItIs

Ein Werkzeug namens `cons`, das Ihr Assistent SELBST aufruft, wenn er zum zweiten Mal um denselben Fehler kreist. Es übergibt das Problem dem Modell eines anderen Anbieters, zusammen mit diesem Arbeitsverzeichnis und den noch nicht committeten Änderungen — jenes Modell liest den Baum NUR LESEND und antwortet mit einem Rat.

Nichts davon wird angewendet. Die Antwort kommt eingezäunt und als beratend markiert zurück, dem Assistenten wird ausdrücklich gesagt, dass es eine Meinung über Code ist, den der Berater nicht ändern kann, und die Korrektur wird weiterhin hier geschrieben und geprüft. Es ist ein Gespräch und keine Frage: ein paar Züge, damit das zweite Modell sagen kann „probieren Sie das, und sagen Sie mir, was ausgegeben wurde“ — und die Antwort auch hört.

## why

Zwei Runden derselben falschen Korrektur sind das Teuerste, was ein Assistent tut, und ausgerechnet das Modell, das den blinden Fleck erzeugt hat, kann ihn nicht sehen. Ein anderer Anbieter liest denselben Baum unvoreingenommen.

Von Hand hieße das: einer zweiten KI das Problem noch einmal beschreiben — ohne Repository, ohne Diff und meist ohne das, was schon versucht wurde. Genau deshalb ist die zweite Antwort so oft die erste. Hier stellt der Server alle drei Teile selbst zusammen; der Assistent schickt nur das Problem in eigenen Worten.

## setup

**Let an AI use cons** ist der Schalter, in **Cons & consask › Cons**. Er ist an und tut nichts, solange kein Assistent fragt.

Darunter eine Auswahl je Art von Aufrufer — **Claude Code asks**, **Codex asks**, **Gemini asks**, **Another client asks** —, denn wen eine festgefahrene KI fragt, hängt davon ab, welche KI feststeckt. Jede bietet **The shipped pair** an — Claude Code fragt `codex`, Codex fragt `claude`, Gemini und alles andere fragen `codex`, niemals sich selbst — und jedes Modell, das auf **Models** **cons** angehakt ist. Die Zeile oben an diesem Ort nennt die angehakten Modelle, und **Change on Models** bringt Sie zu ihnen. Ein Haken bietet ein Modell nur an: Ein Aufrufer fragt es, sobald Sie es hier wählen, und solange ein Aufrufer noch beim mitgelieferten Paar ist, nennt die Zeile unter seiner Auswahl die angehakten Modelle, die er nicht fragt. Ein Modell, dessen Laufzeit kein Gespräch führen kann, lässt sich nicht als consultant anhaken — sein Häkchen ist ausgegraut, mit dem Grund —, und ein Team-Server-Modell wird nie angeboten: eine Konsultation geht nie über einen. Unter jeder Auswahl sagt eine Zeile, worauf der Konsultant dieses Aufrufers läuft, und darunter steht sein Zustand: was der Server von ihm weiß, und ein bezahltes **Check** für diese Seite.

**Modell, Effort und Prompt des Konsultanten gehören seiner Karte**, auf Models: eine Wahl ist ein Verweis auf diese Karte, wer die Karte bearbeitet, bearbeitet also den Konsultanten, und ein Modell kann zugleich prüfen und beraten. Die Wahl eines Modells, das nicht mehr consultant angehakt oder gar nicht mehr da ist, bleibt sichtbar und benannt, bis Sie sie ändern — sie wird Ihnen nie unter der Hand gelöscht. Ein Modell vom eigenen Anbieter des Aufrufers zu wählen ist erlaubt, und die Auswahl sagt, was davon zu halten ist: es lohnt sich nur mit einem stärkeren Modell, denn der Server sieht, welcher Anbieter fragt, und nie dessen Modell.

**What the consultant is asked to do** ist das Feld für die Anweisungen, die er vor dem Problem erhält. Leer ist der Prompt, mit dem dieser Build ausgeliefert wird — der Tab kann Ihnen diese Worte nicht zeigen, weil sie in den Server einkompiliert sind. Was Sie tippen, wird in die Prompt-Überschreibung des Servers geschrieben und bei der nächsten Konsultation gelesen. **Restore default** nimmt die Überschreibung weg, und das Feld zu leeren tut dasselbe: einen Prompt, der nichts sagt, gibt es nicht.

**Vibe and Kimi homes folder** unter **Cons & consask › Cons** ist der Ordner, in dem coai die Homes von **Mistral Vibe** und **Kimi Code** hält — ein kurzer Ordner je Runde, Frage oder Prüfung (`coai-vh`) und einer je Konversation (`coai-vibe` für Vibe, `coai-kimi` für Kimi). Die CLI schreibt dort ihre Sitzungsprotokolle des geprüften Codes, und coais Kopie Ihres Repositorys liegt daneben (`coai-vibe\<id>\tree`); deshalb macht coai die Ordner darunter nur für Sie (sowie SYSTEM und Administratoren) lesbar und weist einen ab, den ein anderes Konto öffnen kann. Ein Kimi-Home enthält zusätzlich einen Link auf Ihre Kimi-Anmeldung: coai entfernt zuerst den Link, wenn es das Home löscht, sodass Ihre Anmeldung selbst nie gelöscht wird. Leer nimmt `%LOCALAPPDATA%`. Ein genannter Ordner muss **existieren** — coai legt ihn nie an — und **kurz und lokal** sein: Vibe schreibt 156 Zeichen unter sein Home, und Windows stoppt einen Pfad bei 259; ein längeres Home wird abgewiesen, bevor ein Vibe-Start bezahlt ist, mit einem Satz, der das sagt. Kimi schreibt lange Pfade ohne Probleme. Eine Netzfreigabe wird abgewiesen. Nach einer Änderung werden `coai-vibe`, `coai-kimi` und `coai-vh` des alten Ordners nicht mehr aufgeräumt: Löschen Sie sie, sobald keine Beratung offen ist.

**Bis zu drei Modelle pro Aufrufer.** Unter der Auswahl eines Aufrufers fügt **Also ask** ein weiteres Modell hinzu – höchstens drei, jeweils eine mit **cons** markierte Zeile, die dieser Aufrufer noch nicht fragt; **Remove** nimmt eines weg, und **Ask first** macht ein weiteres zum ersten des Aufrufers. Ein einziger `cons`-Aufruf fragt dann alle gleichzeitig, und jedes antwortet in einem eigenen Block; der Aufruf wartet also auf das langsamste und zählt nur einmal gegen **Calls per session**. Ein Modell, das scheitert oder die Zeit überschreitet, hält die anderen nicht auf. Jede Auswahl hat einen eigenen Zustandsblock und ein eigenes **Check**. Ein Aufrufer mit einem Modell merkt nichts davon, und ein coai-mcp, das mehrere Modelle noch nicht kennt, fragt nur das erste (die Seite sagt es, und das **Check** der übrigen ist deaktiviert).

## usage

Sie drücken nichts. Die Beschreibung des Werkzeugs `cons` selbst sagt dem Assistenten, wann es so weit ist — derselbe Fehler zweimal, oder Ihr Satz, dass es immer noch nicht behoben ist — und er ruft das Werkzeug selbst auf.

Drei Zahlen begrenzen das. **Turns per consultation** ist, wie oft eine Beratung gefragt werden darf, standardmäßig fünf; dem Berater wird in JEDEM Zug gesagt, wie viele bleiben, damit der letzte antwortet statt eine weitere Rückfrage zu stellen. **Calls per session** ist, wie viele Aufrufe der Art stuck eine Assistentensitzung in 24 Stunden machen darf — die erste Frage und jede Nachfrage gleichermaßen —, standardmäßig zehn. **Close an idle consultation after, minutes** schließt einen liegengebliebenen Faden — geprüft jede Minute, solange der Server läuft; eine spätere Frage ist dann eine neue Beratung mit vollem Budget.

**Laufend oder beendet, jede Beratung ist eine Zeile in Show review rounds** unter *Consultations*: wer wen gefragt hat, wie viele Züge, woran es klemmte, was geraten wurde und was es gekostet hat. Solange eine läuft, zeigt sie auch das Band des Claude mod.

Ping-Pong ist ausgeschlossen: eine in dieser Beratung bereits gestellte Frage wird abgelehnt, gleich in welchem Zug, der nächste Zug geschieht also erst, wenn Ihr Assistent wirklich etwas probiert hat und berichten kann. Was jede Beratung gekostet hat, steht in **Show review rounds**, neben den Review-Runden und den Chats.

**Eine Beratung wird verlangt, wenn der Assistent festsitzt.** Für sie gelten **Turns per consultation** und das Schließen nach Leerlauf, und **Calls per session** begrenzt, wie oft. Der Schalter **Let an AI use cons** schaltet sie ab: Dem Assistenten wird gesagt, dass kein Berater zu haben ist. Ein Berater, der nicht erreichbar ist, blockiert die Arbeit nie.

## whatCanGoWrong

**Der Berater kann nicht in Ihr Repository schreiben, und der Server prüft, statt zu vertrauen.** Er nimmt vorher und nachher einen Fingerabdruck des Baums; eine Beratung, WÄHREND DER sich der Baum GEÄNDERT hat, schlägt fehl und wird gemeldet, statt beantwortet zu werden — die Prüfung sieht, DASS sich etwas bewegt hat, nie WER, sodass auch Ihre eigene Änderung während des Wartens sie auslöst. Gelöscht oder zurückgesetzt wird dabei nichts — eine Datei, die Sie beim Warten geschrieben haben, gehört Ihnen, und sie an eine Sicherheitsprüfung zu verlieren wäre schlimmer als das, wofür die Prüfung da ist.

**Ein Rat ist Material, keine Anweisung.** Er kommt in einem Zaun, der nennt, welcher Anbieter ihn geschrieben hat und dass er nur beratend ist — damit Text in einem Repository, der an eine KI gerichtet ist, nicht dadurch befolgt wird, dass er Ihrer vorgelesen wird.

**Das Gespräch liegt im Speicher des anderen Anbieters**, denn genau das macht eine Nachfrage möglich, und es enthält die uncommitteten Änderungen dieses Repositories. Das ist der Preis der Funktion, und es steht uns nicht zu, dort etwas zu löschen. Schalten Sie die Funktion ab, lehnt das Werkzeug namentlich ab: einem Assistenten wird gesagt, dass sie aus ist, statt ihn rätseln zu lassen, warum nichts zurückkam.

**Ein Kimi-Konsultant wartet, bis er dran ist.** Die Kimi-Anmeldung ändert sich bei jeder Erneuerung, darum laufen zwei Kimi-Starts mit einer Anmeldung nie gleichzeitig: ein Konsultationszug, eine Zeile des Fragen-Konsultanten und die Kimi-Prüfer einer Runde warten aufeinander, und das Warten zählt zum Zeitlimit des Zuges. Ein Konsultationszug, der hinter einer Kimi-Prüfrunde wartet, kann deshalb in die Zeitüberschreitung laufen. Die Konsultation ist dann *interrupted* — **Show review rounds** zeigt das —, genau wie bei jedem angehaltenen Zug, und die KI kann diesen Zug noch einmal stellen.
