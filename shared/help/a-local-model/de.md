<!-- en: 78efcaa29132 -->
<!-- words: lokal, lokales Modell, ollama, vllm, lm studio, Grafikkarte, GPU, offline, privat, eigener Rechner, kostenlos, Endpunkt, Adresse, 11434, wsl, mirrored, Kontextfenster, local, endpoint -->
# Ein Modell auf Ihrem eigenen Rechner

## whatItIs

Ein Prüfer, der auf Ihrem eigenen Computer läuft: in Ollama, vLLM oder einer anderen Engine (dem Programm, das ein Modell ausführt), die das Format von OpenAI versteht. Er braucht kein Abo und keinen Schlüssel.

![card] Ein lokales Modell unter **Models**. coai hat Ollama gefunden und zeigt, was dort installiert ist.

## why

Eine Prüfung kostet nichts, und was das Modell liest, bleibt auf Ihrem Rechner. Die anderen Modelle unter **Models** schicken das, was sie lesen, aber weiter an ihre Anbieter. Wenn Code Ihren Rechner nicht verlassen darf, schalten Sie alle anderen aus. Ein lokales Modell ist meistens schwächer als die großen Modelle der Anbieter. Es ist also eine gute Ergänzung zu ihnen, aber kein Ersatz.

Es kann Pläne, Code, Dokumente und Features prüfen, bei `cons` antworten, solche Fragen von `consask` beantworten, für die man weder Ihre Dateien noch das Internet braucht, und als Modell für **Bugz ranking** (Befunde ordnen) dienen. Ohne ein solches Modell startet Bugz nicht. In einem Chat kann es nicht antworten.

## setup

- Starten Sie Ihre Engine, und laden Sie darin ein Modell herunter.
- Öffnen Sie **Settings › Models** (Einstellungen, Modelle), und klicken Sie auf **＋ Add a model** (Modell hinzufügen).
- Wählen Sie **Local model (Ollama / vLLM)** unter **This machine's GPU** (die Grafikkarte dieses Rechners).
- Wählen Sie auf der Karte das Modell. Die Liste zeigt, was Ihre Engine meldet.
- Setzen Sie unter **Use for** (verwenden für) die Häkchen für das, was das Modell tun soll.

Die Karte sucht auf diesem Rechner Ollama auf Port 11434 und vLLM auf Port 8000. Eine Prüfung ohne eingetragene Adresse geht an Port 11434. Läuft dort nichts, geht sie an Port 8000, aber nur, wenn die Engine dort das Modell der Karte anbietet. Laufen beide Engines oder läuft eine Engine auf einem anderen Port, öffnen Sie auf der Karte **Connection** (Verbindung) und geben die Adresse ein, zum Beispiel `http://127.0.0.1:8000/v1`.

Mit **✓ Check** (prüfen) stellen Sie dem Modell zur Probe eine echte Frage.

## usage

Mehr ist nicht zu tun: Das Modell nimmt wie jedes andere an der nächsten Runde teil.

- `⟳` fragt die Engine noch einmal, was sie hat. Klicken Sie darauf, wenn Sie ein Modell heruntergeladen oder die Engine gestartet haben. Sonst behält coai die letzte Liste eine Minute lang.
- **Give up on one answer after, minutes** (nach so vielen Minuten nicht mehr auf eine Antwort warten) gibt einem langsamen Modell mehr Zeit als den anderen.

Wählen Sie ein Modell, das einen langen Text auf einmal lesen kann. Der Plan oder die Änderungen, die Regeln und das Format der Antwort werden alle zusammen in einer Anfrage geschickt. Ist sie zu lang, lehnt die Engine sie ab. Mit **Largest prompt it reads, KiB** (größter Prompt, den es liest) auf der Karte lässt coai das Modell bei Runden aus, die zu groß dafür sind.

**What each AI has used** (was jede KI verbraucht hat) im Protokoll zählt seine Token. Die Kosten bleiben leer, außer Sie tragen unter **Price** (Preis) einen eigenen Preis ein.

## whatCanGoWrong

**Die Karte meldet, dass keine lokale Engine geantwortet hat.** Sie nennt die Ports und den Grund. Starten Sie die Engine und klicken Sie auf `⟳`, oder tragen Sie ihre Adresse unter **Connection** ein.

**Jede Prüfung endet mit dem Fehler 404.** Die Adresse endet falsch, oder die Engine hat dieses Modell nicht. Die Adresse endet auf `/v1`, danach kommt nichts mehr.

**Die Prüfungen werden nicht rechtzeitig fertig.** Eine Engine bekommt immer nur eine Prüfung auf einmal, und die anderen warten. Geben Sie dem Modell mehr Minuten, nehmen Sie ein kleineres Modell, oder geben Sie ihm weniger Aufgaben.

**Die Karte warnt, dass der Endpunkt nicht auf diesem Rechner liegt.** Dann schickt jede Prüfung Ihren Plan, Ihre Änderungen und Teile Ihrer Dateien an diesen Host. Benutzen Sie ihn nur, wenn Sie selbst die Kontrolle über ihn haben.

![away] Die Warnung vor einem Endpunkt auf einem anderen Rechner.

**Die Engine läuft in Windows, und VS Code ist mit WSL verbunden.** WSL erreicht sie unter `127.0.0.1` nicht. Die Karte sagt das und zeigt den Knopf `⇄`. Er zeigt Ihnen zuerst das Ergebnis und schreibt dann `networkingMode=mirrored` in die Datei `.wslconfig` in Ihrem Windows-Benutzerordner. Führen Sie danach direkt unter Windows `wsl --shutdown` aus; das beendet alle WSL-Sitzungen. Die Einstellung gilt für jede WSL-Distribution, und manche VPN-Programme vertragen sich nicht damit. Um sie später zurückzunehmen, löschen Sie diese Zeile aus `.wslconfig` und führen Sie noch einmal `wsl --shutdown` aus.

**Ein Modell trägt den Vermerk „NOT on this engine any more“ (nicht mehr auf dieser Engine).** Die Engine führt es nicht mehr auf: Es wurde entfernt, oder die Karte spricht jetzt mit einer anderen Engine. Wählen Sie ein anderes, oder laden Sie es noch einmal herunter und klicken Sie auf `⟳`.
