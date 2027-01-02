<!-- en: 7a841fa5d835 -->
<!-- words: consask, Fragen, zuerst fragen, AskUserQuestion, Hook, Zeilen, Prompt, Ordner, Meinung, Entscheidung, Rückfragen, andere Modelle antworten -->
# Consask: andere Modelle antworten, bevor Sie gefragt werden

## whatItIs

Bevor Ihre KI Ihnen eine Frage stellt, kann sie zuerst andere Modelle fragen. Das heißt consask. Danach entscheidet Ihre KI selbst, oder sie fragt Sie und weiß schon, was die anderen denken.

Jedes Modell beantwortet die Frage für sich. Die Antworten sind ein Rat. Ihre KI muss sie prüfen.

## why

Eine KI, die allein arbeitet, bleibt bei vielen kleinen Fragen stehen. Die meisten davon können andere Modelle in ein paar Minuten beantworten. Sie werden nur gefragt, wenn es wirklich auf Sie ankommt.

## setup

Consask braucht mindestens eine eingeschaltete Zeile. Eine Zeile ist ein Modell mit einem Prompt.

- Öffnen Sie **Settings** (die Einstellungen), dann **Models** (Modelle), und setzen Sie auf der Karte jedes Modells, das antworten darf, das Häkchen **consask**.
- Öffnen Sie **Cons & consask**, dann **Consask**.
- Klicken Sie auf **Add a row** (Zeile hinzufügen), und wählen Sie das **Model** (Modell) und den **Prompt**.
- Setzen Sie das Häkchen der Zeile. Eine neue Zeile ist immer ausgeschaltet. Ändern Sie das Modell oder den Prompt einer Zeile, schaltet sie sich aus. Höchstens sechs Zeilen können an sein.

![rows] Drei eingeschaltete Zeilen, jede mit ihrem Modell und ihrem Prompt

Drei Prompts stehen zur Wahl:

- **Projects on this disk** (Projekte auf diesem Laufwerk): Das Modell sieht in Ihren anderen Projekten nach, ob es dasselbe Problem dort gab. Nennen Sie unter **Folders a disk row may read** (Ordner, die eine solche Zeile lesen darf) die Ordner. Ohne einen Ordner wird die Zeile nicht gefragt.
- **The internet** (das Internet): Das Modell sucht im Web. Es bekommt nur die Frage. Eine Frage, in der Code, Pfade oder Geheimnisse wie Passwörter stehen, wird ihm nicht geschickt.
- **The best developer's opinion** (was der beste Entwickler meint): Das Modell antwortet aus dem, was es weiß.

Jeden Text können Sie unter **Base prompts** (Grundprompts) ändern. Danach holt **Restore default** (Standard wiederherstellen) den eingebauten Text zurück. **Add a prompt…** (Prompt hinzufügen) fügt einen eigenen hinzu. Prompts, die das Modell nicht benutzen kann, sind in der Liste grau. Ein Modell, das mit einem Schlüssel benutzt wird, kann zum Beispiel Ihre Ordner nicht lesen.

Die anderen Einstellungen:

- **Let an AI ask consask first** (eine KI zuerst consask fragen lassen) schaltet consask ein und aus.
- **Minutes one row may run** (Minuten, die eine Zeile laufen darf): Ein Modell, das länger braucht, wird ausgelassen. Der Standard ist 5.
- **Questions per session** (Fragen pro Sitzung): wie viele Fragen eine Sitzung in 24 Stunden stellen darf. Der Standard ist 10.

![prompts] Die Prompts, die Ordner und die Grenzen

## usage

Ihre KI ruft das Werkzeug `consask` des Servers selbst auf. Sie müssen nichts anklicken. Die KI schickt die Frage und was sie schon versucht hat. Alle Zeilen antworten gleichzeitig.

**Die erste Frage in Claude Code.** Claude Code kann Ihnen eine Frage mit Antworten zur Auswahl zeigen. Ist coai für Claude Code eingerichtet, beantworten Ihre Zeilen die erste solche Frage einer Sitzung. Die Zeilen bekommen die Frage und die letzte Nachricht Ihrer KI. Für die Antwort haben sie weniger als zwei Minuten. Die Antwort zählt nur, wenn mehr als die Hälfte aller gefragten Zeilen dieselbe wählt. Ihre KI macht dann ohne Sie weiter, und auf der Seite Notifications (Meldungen) steht, was geantwortet wurde.

Danach kommt 30 Minuten lang jede Frage dieser Sitzung zu Ihnen. Das gilt auch dann, wenn die Zeilen sich nicht einig waren. Anschließend dürfen die Zeilen wieder eine beantworten. Sie bekommen die Frage auch dann selbst, wenn die Zeilen sich nicht einig sind, wenn sie zu lange brauchen, wenn der Ordner kein Git-Repository ist oder wenn Claude Code läuft, ohne um Erlaubnis zu fragen.

Um das auszuschalten, setzen Sie dort, wo Claude Code gestartet wird, die Umgebungsvariable `COAI_ASK_HOOK` auf `0`. Ein Eintrag nur für den Server hat keine Wirkung. Consask selbst bleibt eingeschaltet.

Alle Fragen stehen in **Show review rounds** (Prüfrunden anzeigen), im Tab **Questions** (Fragen): die Frage, wie viele Modelle geantwortet haben, die Kosten, die Zeit und was danach geschah.

## whatCanGoWrong

- **Ihre KI sagt, dass niemand gefragt werden konnte.** Keine Zeile ist an, der Schalter ist aus, oder die Fragen der Sitzung sind aufgebraucht. Ihre KI fragt dann Sie.
- **Eine Zeile wird nicht gefragt.** Das Modell der Zeile wurde aus **Models** entfernt, oder der Prompt braucht einen Ordner, und keiner ist angegeben. Öffnen Sie die Frage im Tab **Questions**: Dort steht bei jedem Modell der Grund.
- **Ein Ordner ist als „missing“ (fehlt) markiert.** Er ist gerade nicht da. Ein nicht angeschlossenes Laufwerk sieht genauso aus. Schließen Sie es an, oder nehmen Sie den Ordner heraus.
- **Ein Ordner wird abgelehnt.** Nicht erlaubt sind ein ganzes Laufwerk, Ihr Home-Ordner selbst, ein Systemordner, ein Ordner mit Anmeldedaten wie `.ssh` und der Datenordner von coai. Nennen Sie den Ordner eines Projekts.
- **In einer Zeile steht „Can read this machine“ (kann Dateien auf diesem Rechner lesen).** coai kann nicht sicherstellen, dass das Programm dieses Modells in den genannten Ordnern bleibt. Schalten Sie eine solche Zeile nicht ein, wenn das für Sie ein Problem ist.
- **Die Modelle haben eine Frage beantwortet, die für Sie gedacht war.** Sagen Sie Ihrer KI im Chat Ihre eigene Antwort.
