<!-- en: 010aba87d21f -->
# Hier anfangen: den MCP-Server installieren

## whatItIs

Die Erweiterung ist das Gesicht. Das Review macht `coai-mcp`, ein kleines Programm, das Ihr KI-Assistent startet und mit dem er spricht. Solange es nicht installiert ist, reviewt niemand.

## why

Ein Review muss dort laufen, wo Ihr Code liegt, Hersteller-CLIs starten und minutenlang arbeiten. Das kann eine VS-Code-Erweiterung nicht, und ein Server, der einem VS-Code-Fenster gehörte, würde mit ihm sterben.

## setup

Öffnen Sie **Setup › MCP server** in den Settings. Dort steht, was installiert und was veröffentlicht ist, und eine Schaltfläche, wenn beides auseinandergeht — drücken Sie sie. **Install the MCP server…** im ⋯-Menü der ConnectOtherAIs-Seitenleiste ist dieselbe Installation durch die andere Tür. Der Download wird gegen die `.sha256` des Releases geprüft, die Binärdatei landet im privaten Speicher der Erweiterung und kommt nicht in den `PATH`.

Die Installation legt den MCP-Konfigurationsblock in Ihre Zwischenablage; **Copy the MCP config block**, im ⋯-Menü der ConnectOtherAIs-Seitenleiste, kopiert ihn erneut, wann immer Sie ihn brauchen. Fügen Sie ihn in die Konfiguration Ihres Assistenten ein. Das passiert EINMAL. Starten Sie den Assistenten neu, damit er den Server hochfährt.

## usage

Danach kommen Sie selten zu **Setup › MCP server** zurück: die veröffentlichte Version wird höchstens halbstündlich neu abgefragt, **Check again** fragt sofort.

Jede Plattform hat ihre eigene Binärdatei. Zu jedem Release erscheinen Builds für Windows, macOS und Linux; eine Maschine ohne eigenen Build sagt das ehrlich, statt einen fremden zu laden.

## whatCanGoWrong

Steht in **Setup › MCP server**, die veröffentlichte Version sei nicht lesbar, wurde GitHub nicht erreicht. Nichts ist kaputt, der installierte Server läuft.

Steht dort *The installed coai-mcp could not report its reviewers*, wurde der Server gefragt, welche Reviewer er ausführen würde, und gab keine Antwort — also kann keine Karte auf **Models** sagen, ob coai-mcp dieses Modell ausführen würde. Das ist eine Tatsache über die Binärdatei, nicht über ein einzelnes Modell, und deshalb wird es hier gesagt und nicht als Abzeichen auf jeder Karte; ein Update behebt es meist.

Zeigt Ihr Assistent nach dem Einfügen keine Werkzeuge, wurde er nicht neu gestartet. Im Block steht der exakte Pfad zur Binärdatei; ein von einer anderen Maschine kopierter Block zeigt auf einen Pfad, den es hier nicht gibt.
