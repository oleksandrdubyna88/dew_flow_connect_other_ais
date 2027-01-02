<!-- en: cec774f49726 -->
# Unter der Haube: das Audit-Log

## whatItIs

Eine Logdatei pro Serverlauf, unter `logs/<Tag>/` in demselben Ordner, in dem der Server alles andere hält — siehe *Wo Ihre Daten liegen*. Darin die Besetzung jeder Runde, Start und Antwort jedes Reviewers mit Tokens und Geld, jede Absage als Warnung mit Grund, und jeder Befund mit seiner Herkunft.

## why

Die Rundenzusammenfassung ist bewusst ein Satz, und ein Satz beantwortet nicht „warum ist dieser Reviewer gescheitert“. Diese Frage kam an einem echten Gate zweimal auf, und beide Male gab es nichts zu antworten.

## setup

Nichts einzustellen. Die Stufen kommen aus der Konfiguration statt aus Aufrufstellen, und je Lauf entsteht eine neue Datei — nicht je Tag, weil fast immer gefragt wird, was JENER Lauf getan hat.

## usage

Auf Debug-Stufe wird die exakte Kommandozeile jedes Reviewers geschrieben — das ist der Unterschied zwischen „wissen, dass der Hersteller gefragt wurde“ und „den Befehl ins Terminal einfügen und dieselbe Absage sehen“.

## whatCanGoWrong

Das Log ist der einzige Ort, an dem manches überhaupt festgehalten wird. Es rotiert nicht und wird nicht beschnitten: ein Jahr dichter Arbeit ist ein Ordner kleiner Dateien — kein Problem, aber aufräumen müssen Sie ihn.
