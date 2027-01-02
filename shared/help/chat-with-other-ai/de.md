<!-- en: ca56a85a5462 -->
<!-- words: erklären, fragen, zweite Meinung, anderes Modell, Chat, übersetzen, Auswahl, markierter Text, Frage, Antwort, gemini, codex, claude, Screenshot, Bildschirmfoto, Prompt, Vorlage, Sprache, Agent mode, senden, Zwischenablage, Ask other AI -->
# Chat mit anderer KI: ein zweites Modell zu einem Text fragen

## whatItIs

Markieren Sie einen Text in der Antwort von Claude Code, drücken Sie `Ctrl+Alt+A` (Strg+Alt+A), und ein anderes Modell erklärt ihn in einem Tab von VS Code. Dort können Sie weiterfragen.

![chat] Ein Chat. Oben steht der Text, den Sie markiert haben. Rechts stehen Ihre Fragen.

Das geht auch mit einer Datei im Editor, mit Text aus einem Terminal und mit der Frage, die Claude Code Ihnen gerade stellt.

## why

Eine lange Antwort ist nicht immer eine klare. Das Modell, das sie geschrieben hat, würde sie mit denselben Worten erklären. Ein anderes Modell liest sie mit frischem Blick und in Ihrer Sprache, und Sie müssen den Text nicht in einen Browser kopieren.

## setup

Setzen Sie in den Settings (Einstellungen) unter **Models** bei mindestens einem Modell das Häkchen **chat**. Ein Chat kann mit Claude, Codex oder Antigravity laufen. Bei einem Modell eines Team-Servers lässt sich das Häkchen nicht setzen. Ein solches Modell antwortet nur, wenn es Ihr Chat-Modell war, bevor es in den Settings den Tab **Models** gab.

Alles andere steht in den Settings im Tab **Chat**. Dort wird alles beim Tippen gespeichert.

![settings] Der Tab Chat in den Settings.

- **Which model a chat opens on** (mit welchem Modell ein Chat beginnt): Wählen Sie eines. Der Text in seinem Feld **Opens with** (beginnt mit) steht bei diesem Modell im Eingabefeld jedes neuen Chats.
- **What to ask about the selection** (was zum markierten Text gefragt wird): welcher Ihrer gespeicherten Prompts mit dem Text mitgeht.
- **Answer in** (Sprache der Antwort): die Sprache der Antworten. Sie ist Englisch, bis Sie sie ändern.
- **Who presses send** (wer abschickt): ob die Frage sofort abgeschickt wird oder auf Ihr Enter wartet. Wenn Sie nichts ändern, schickt die Tastenkombination sie sofort ab.
- **Prompt presets** (Vorlagen): Ihre gespeicherten Prompts. **Add a prompt** (Prompt hinzufügen) legt einen neuen an. Der mit **main** gekennzeichnete wird benutzt, wenn nichts anderes gewählt ist.

**ConnectOtherAIs: Edit chat presets** (Vorlagen bearbeiten) in der Befehlspalette öffnet denselben Tab.

## usage

**Aus Claude Code oder einer Datei.** Markieren Sie den Text, und drücken Sie `Ctrl+Alt+A` oder die rechte Maustaste:

- **CoAI: default** (Standard) schickt den Text sofort an das Modell, das Sie in den Settings gewählt haben.
- **CoAI: choose** (auswählen) fügt den Text in den Chat ein und wartet. Ändern Sie das Modell oder den Prompt, und drücken Sie dann Enter.

Kopieren Sie im Panel von Claude Code den Text, bevor Sie die rechte Maustaste drücken. In einer Datei nimmt coai die ganze Datei, wenn Sie nichts markieren. Ist sie lang, fragt es vorher.

**Aus einem Terminal.** Kopieren Sie den Text. Klicken Sie dann in der Titelleiste des Terminal-Panels auf **Ask other AI** (andere KI fragen), oder drücken Sie `Ctrl+Alt+A`.

**Eine Frage, die Claude Ihnen stellt.** Drücken Sie im Panel von Claude Code die rechte Maustaste:

- **CoAI: take the question** (Frage übernehmen) fügt die Frage mit allen Antwortmöglichkeiten in den Chat ein.
- **CoAI: add the question** (Frage anhängen) hängt sie unter das an, was Sie dort schon geschrieben haben.

Beide warten auf Ihr Enter.

Bei einem Terminal mit dem Namen `Creds: <host> / <session>` stehen dieselben zwei im Menü **…** des Terminal-Panels. coai liest dafür die Sitzung auf diesem Host über ssh. Beim ersten Mal bittet coai Sie um Ihre Erlaubnis: Geben Sie sie, und wählen Sie den Menüpunkt dann noch einmal.

**Im Chat:**

- Enter schickt ab, Shift+Enter beginnt eine neue Zeile. Sie können einen Screenshot einfügen.
- Sie können schon die nächste Frage stellen, während eine Antwort läuft. Sie wartet in einer Liste, und **✕** nimmt sie zurück. **Stop** beendet die laufende Antwort.
- Sie können jederzeit ein anderes Modell wählen. Es bekommt das bisherige Gespräch mit. Um ihm Ihre letzte Frage noch einmal zu stellen, lassen Sie das Feld leer und klicken Sie auf **Re-ask** (noch einmal fragen).
- **Copy answer** (Antwort kopieren) kopiert die ganze Antwort. **Copy block** (Block kopieren) kopiert einen Block daraus. Wenn Sie um einen Prompt bitten, den Sie in Claude einfügen können, sagen Sie dem Modell, dass es ihn in einen Codeblock mit der Kennzeichnung `reply` setzen soll. Auf dem Knopf steht dann **Copy the reply prompt** (Prompt für die Antwort kopieren).
- **Carry nothing above** (nichts von oben mitnehmen) an der letzten Antwort zieht einen Strich. Ein anderes Modell oder ein Team-Server bekommt dann nur, was danach kommt.
- **Asked** (gefragt) zeigt, was Sie in der Claude-Sitzung geschrieben haben, aus der der Chat stammt.
- **New chat** (neuer Chat) beginnt im selben Tab ein leeres Gespräch. Das alte bleibt erhalten.
- **Agent mode — full access** (Agentenmodus mit vollem Zugriff) lässt das Modell auf diesem Computer ohne Rückfrage jede Datei lesen und ändern und jeden Befehl ausführen. Lassen Sie das aus, wenn Sie nur eine Erklärung möchten. coai fragt, bevor es das einschaltet. In einem Chat aus einem Terminal, bei einem Modell eines Team-Servers und in einem Fenster ohne Ordner gibt es das nicht.

Der Chat zeigt, was das Gespräch bisher gekostet hat. Ein `~` bedeutet, dass die Zahl geschätzt ist.

## whatCanGoWrong

**„copying the selection needs Windows“ (das Kopieren der Auswahl braucht Windows).** Die Tastenkombination kann einen markierten Text aus dem Panel von Claude Code nur unter Windows oder in einem WSL-Fenster auf einem Windows-PC kopieren. Sonst kopieren Sie den Text selbst und benutzen die rechte Maustaste.

**`Ctrl+Alt+A` bewirkt in einem Terminal nichts.** Ihre eigene Einstellung `terminal.integrated.commandsToSkipShell` fängt die Tastenkombination ab. Fügen Sie `coai.askFromTerminal` in diese Liste ein. Steht sie in Ihren Benutzereinstellungen, bietet coai an, das zu erledigen.

**Die Frage wurde nicht übernommen.** Sie ist schon beantwortet, oder in diesem Ordner warten zwei Sitzungen auf eine Antwort. Die Meldung sagt, was davon zutrifft.

**Kein Modell kann antworten.** Setzen Sie im Tab **Models** bei einem Modell das Häkchen **chat**, und prüfen Sie, ob sein eigenes Programm angemeldet ist.

**Ein Chat mit einem Team-Server hört nach drei Fragen auf.** Ein solches Modell merkt sich nichts, darum wird jedes Mal das ganze Gespräch geschickt. Klicken Sie auf **Start a new conversation** (neues Gespräch beginnen), oder wählen Sie ein Modell Ihres eigenen Computers.

**Ein Bild wird abgelehnt.** Codex und Team-Server nehmen hier noch keine Bilder an. Wählen Sie Claude oder Antigravity.

**Eine Antwort ist fehlgeschlagen.** Das rote Feld sagt, warum. Klicken Sie auf **Try again** (noch einmal versuchen).
