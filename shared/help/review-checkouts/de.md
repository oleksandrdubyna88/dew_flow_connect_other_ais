<!-- en: 80c45d9a03f9 -->
<!-- words: Checkout, Worktree, Review-Checkout, Commit, Code eines Commits, Speicherplatz, Checkout entfernen, aufräumen, zehn, Grenze, neues Fenster, review checkouts -->
# Review-Checkouts auf diesem Rechner

## whatItIs

Ein Review-Checkout (eine Kopie für die Prüfung) ist ein Ordner mit Ihrem ganzen Repository, so wie es bei einem bestimmten Commit war. Der Befehl **Review checkouts on this machine** (Review-Checkouts auf diesem Rechner) zeigt diese Ordner und öffnet oder entfernt einen davon.

![list] Zeichnung: die Liste, die der Befehl zeigt.

## why

Auf der Seite **Review bugs** (Fehler durchsehen) können Sie einen Befund in dem Code ansehen, den die Prüfer gesehen haben. Dafür legt coai diesen Commit in einen eigenen Ordner, damit Ihr Arbeitsordner unberührt bleibt. Diese Ordner belegen Speicherplatz, und sie verschwinden nie von selbst.

## setup

Nichts. Der Befehl benutzt den MCP-Server, den die Erweiterung installiert hat.

## usage

**Einen anlegen.** Öffnen Sie auf der Seite **Review bugs** einen Befund, und klicken Sie auf **Check out … in a new window** (diesen Stand in einem neuen Fenster öffnen). Beim ersten Mal dauert das für einen Commit eine Weile; später öffnet sich derselbe Ordner wieder. Den Inhalt der Submodule nimmt coai aus Ihrem eigenen Arbeitsordner. Ist eines dort leer, bleibt es leer, und coai nennt es.

**Nachsehen, was da ist.** Führen Sie in der Befehlspalette **ConnectOtherAIs: Review checkouts on this machine** aus. Jede Zeile zeigt das Repository, den Commit, den Tag und den Zustand. Wählen Sie eine Zeile:

- **Open it in a new window** (in einem neuen Fenster öffnen): nur bei einem, der fertig ist.
- **Remove it** (entfernen): Der Ordner wird gelöscht, und Ihr Repository bleibt, wie es ist.

**Dateien, die Sie geändert oder hinzugefügt haben, sind sicher.** Gibt es solche in dem Ordner, entfernt coai nichts und nennt sie. Sind nur ignorierte Dateien da, zum Beispiel Build-Ergebnisse, fragt es vorher, sagt, wie viele es sind, und zeigt einige Namen. Haben Sie in dem Ordner etwas committet? Legen Sie es auf einen Branch, bevor Sie den Ordner entfernen.

Die Liste zeigt den Pfad jedes Ordners. Normalerweise liegen sie in `~/.local/share/coai-mcp/review-worktrees`, unter Windows in `%LOCALAPPDATA%\coai-mcp\review-worktrees`.

## whatCanGoWrong

**„this machine already holds 10 review checkouts, which is the limit“ (mehr als 10 sind nicht erlaubt)** Entfernen Sie mit diesem Befehl einen davon, und klicken Sie dann noch einmal auf den Knopf. coai entfernt nie einen von selbst.

**In einer Zeile steht „never finished being made“ (nie fertig geworden).** Die Arbeit wurde unterbrochen, und **Remove it** funktioniert bei einer solchen Zeile nicht. Warten Sie zehn Minuten, und klicken Sie dann für denselben Commit noch einmal auf **Check out … in a new window**. coai räumt den halb fertigen Ordner weg und fängt neu an. Sind Änderungen darin, rührt coai ihn nicht an: Sehen Sie hinein, und löschen Sie ihn von Hand.

**In einer Zeile steht „git no longer knows it“ (git kennt ihn nicht mehr) oder „the checkout it came from is gone“ (der Checkout, aus dem er stammt, ist weg).** coai kann nicht feststellen, ob die Dateien Ihnen gehören, darum entfernt es sie nicht. Sehen Sie in dem Ordner nach, und löschen Sie ihn von Hand, wenn nichts darin von Ihnen ist.

**In einer Zeile steht „its folder is gone“ (sein Ordner ist weg).** Jemand hat den Ordner von Hand gelöscht. **Remove it** nimmt die Zeile weg.

**„this server is too old to list or remove review checkouts“ (der Server ist zu alt dafür)** Aktualisieren Sie den MCP-Server auf der Settings-Seite (Einstellungen) unter **Setup**, **MCP server**.
