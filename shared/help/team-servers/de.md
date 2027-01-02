<!-- en: 1ebe1faf30d1 -->
# Team servers: Reviewer auf dem Abonnement der Firma

## whatItIs

**Setup › Team servers** in den Settings listet die Team server, die dieser Rechner kennt, je einer pro Zeile, und **＋ Add a Team server** fügt einen weiteren hinzu. Eine Zeile besteht aus Name und Adresse des Servers, dem Konto, mit dem Sie angemeldet sind — oder *no account* —, einem Satz, der sagt, wie es steht, wie viele Konten jeder seiner Anbieter frei hat, einer Zeile, die den Host nennt, an den jedes dorthin geschickte Review geht, und zwei Schaltflächen: **Sign in** oder **Sign out**, und **Remove**.

## why

Ein Team server führt die Hersteller-CLIs auf einem Rechner aus, auf einem Firmenabonnement, sodass niemand ein eigenes Abonnement braucht. Alles, was Sie wissen müssen, bevor Sie ihm ein Review anvertrauen — wer Sie für ihn sind, ob er läuft, ob er ein Konto frei hat und wohin Ihr Code geht —, ist eine Eigenschaft dieses Servers und nicht eines einzelnen Modells. Deshalb wird es einmal gesagt, hier, statt auf jeder Karte in Models wiederholt zu werden.

## setup

**＋ Add a Team server** fragt nach zwei Dingen: einem kurzen Namen, der Ihnen gehört und nur der Anzeige dient, und seiner Adresse. Dann drücken Sie **Sign in** und melden sich mit Ihrem Arbeitskonto an; währenddessen sagt die Zeile *Signing in…*, und ihre Schaltflächen sind gesperrt, damit eine langsame Anmeldung nicht für eine gehalten wird, die nichts getan hat. Sobald Sie angemeldet sind, fragt die Zeile den Server, was er anbietet, und seine Anbieter erscheinen in **＋ Add a model** auf Models.

## usage

**Der Satz unter dem Konto sagt, wie es steht.** *Not signed in.* ist der schlichte Fall. *<account> is signed in on another side of this machine — press Sign in to use it here* heißt, dass zum Beispiel ein Windows-Fenster und ein WSL-Fenster offen sind und diese Seite sich noch nicht selbst angemeldet hat. *Signed in. Asking what it offers…* wird zu *Signed in. Server <version>.*, sobald er geantwortet hat. Ein Problem wird in den eigenen Worten des Servers gesagt, und zeigt die Zeile eine ältere Antwort, endet sie mit *— showing what it last said*.

**Eine Zeile pro Anbieter zählt seine Konten**: *codex: 2 of 3 ready, 1 cooling down*; *no accounts — ask the operator*; *all 3 signed out — the operator must sign them in*; *all 3 rate-limited, they come back by themselves*. Das ist der Unterschied zwischen einem Warten und einem Fehler, bevor eine Runde es für Sie herausfindet.

**Sign out** beendet Ihre Sitzung auf dem Server. **Remove** fragt vorher: es meldet Sie ab, löscht das Token von diesem Rechner und vergisst den Server, und laufen noch Modelle auf Models über ihn, nennt es sie und bietet **Remove it and N reviewers** oder **Remove the server only** an — ihre Ausgabenhistorie bleibt in beiden Fällen erhalten.

Ein Administrator des Servers sieht eine Zeile mehr: welches Team-server-Release veröffentlicht ist und ob dieser es ausführt. Es gibt keine Update-Schaltfläche, und es kann keine geben — ein Team server wird auf seinem eigenen Rechner bereitgestellt, nicht auf diesen heruntergeladen. Was ein Team server ausgegeben hat, steht in **What each AI has used**, in einem eigenen Block — und für seinen Administrator im Tab **Team server** derselben Seite, Person für Person.

**Abopreise.** Unter den Servern hat *Subscription prices* ein Feld pro Anbieter jedes Servers, bei dem Sie angemeldet sind: was Sie der Plan dieses Kontos im Monat kostet, in US-Dollar — einmal eingegeben, weil ein Abo jedes Modell darauf bedient. **Save price** speichert ihn, 0 entfernt ihn. Alles außer einer Dollarzahl von null oder mehr wird direkt unter seinem Feld mit dem Grund abgelehnt, das Eingegebene bleibt im Feld, und nichts wird gespeichert. Der Preis wird nur an einer Stelle verwendet: im Tab **Team server**, als *≈ $0.11 of your plan per round* neben der eigenen Anzeige des Anbieters — ein Anteil an einem Pauschalplan, nie eine Rechnung und nie zur ~$-Schätzung addiert — und nur, solange daneben die Zahl der Runden pro 1 % gezeigt wird. Der Plan-Anteil erscheint nur neben der WÖCHENTLICHEN Zahl der Runden pro 1 % (dem 7-Tage-Fenster), nie neben der 5-h- oder 24-h-Zahl, und er ist verborgen, sobald die wöchentliche Zahl verborgen ist.

## whatCanGoWrong

**Jedes an einen Team server geschickte Review verlässt diesen Rechner**, und die Zeile sagt das in einem Satz, der den Host nennt — Ihr Plan, Ihre Diffs und die Dateiinhalte drumherum. Dass es der eigene Server der Firma ist, macht das nicht weniger wahr.

**Eine Warnung, dass der Server eine ältere Version der API spricht,** heißt, dass diese Erweiterung einen neueren Team server braucht als den, der antwortet. Es ist eine Warnung und keine Ablehnung — Reviews gehen weiterhin durch —, aber die eine Hälfte kann die andere falsch lesen, und die Abhilfe ist ein Update des Team servers, was Sache seines Betreibers ist.

Einen Server zu entfernen entfernt die Modelle, die über ihn laufen, nur dann, wenn Sie das wählen; ein Modell, das auf einen verschwundenen Server zeigt, kann nur scheitern. Schlägt die Abmeldung fehl, erfahren Sie es, und das Entfernen läuft weiter: eine Token-Datei, die ein Entfernen überlebt hat, ist ein Zugang, auf den niemand achtet.
