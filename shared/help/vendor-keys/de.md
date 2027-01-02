<!-- en: b7f16165889f -->
# Hersteller-Schlüssel: nur, wenn eine CLI sich nicht selbst anmelden kann

## whatItIs

Ein einzelner `config`-Eintrag in CredsForDevs, der je einen Schlüssel für jeden Hersteller hält, der einen braucht. **Setup › Vendor keys** zeigt, welches Ihrer Modelle ihn wirklich benötigt — jedes Modell auf Models, nicht nur die Reviewer —, und darunter listet **CLIs your models run on** jede CLI einmal, mit ihrer Version und ihrem ▶ ⤓ ⟳.

## why

Die meisten Reviewer-CLIs sind auf Ihrer Maschine bereits angemeldet und brauchen gar keinen Schlüssel. Wer einen braucht — ein eigener Endpunkt, DeepSeek, OpenRouter — sollte ihn nicht in eine Einstellungsdatei tippen.

## setup

Nur nötig, wenn **Setup › Vendor keys** sagt, dass eines Ihrer Modelle einen Schlüssel braucht. Legen Sie in CredsForDevs einen `config`-Eintrag an, hinterlegen Sie die Schlüssel als `{"deepseek": "sk-…"}` und tragen Sie dessen Kennung unter **CredsForDevs config key** ein.

## usage

Der Server liest den Eintrag beim Start und reicht jeden Schlüssel über die Umgebung an seinen Hersteller weiter, nie über die Kommandozeile. Ein gewechselter Schlüssel gilt ab dem nächsten Serverstart.

## whatCanGoWrong

Ein Hersteller, der einen Schlüssel braucht und keinen hat, erscheint in **providers** als `unavailable` mit Grund und fällt aus dem Fächer — er wird nicht stillschweigend übersprungen.
