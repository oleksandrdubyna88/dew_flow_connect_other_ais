<!-- en: 1544e2b972ef -->
# Die Prompts, vollständig

## whatItIs

Der vollständige Text jedes Prompts, den dieses Produkt an einen Prüfer sendet — die vier universellen, die zwanzig engen Linsen, der Konventionsdurchgang, die drei Dokument-Prompts, die Dokument-Zusammenfassung und das Feature-Review. Hier ist nichts umschrieben; das liest das Modell.

## why

Eine Prüfung, die man nicht nachprüfen kann, muss man glauben. Genau zu wissen, was gefragt wurde, erlaubt zu beurteilen, ob eine Antwort fair war — und ob ein Befund, dem Sie widersprechen, von einem schlechten Modell oder einer schlechten Frage kam.

## setup

Nichts einzurichten. Was unten steht, wird von einem Test gegen die eigenen Prompt-Dateien des Servers geprüft, kann also nicht von dem abweichen, was wirklich läuft.

Der Prompt **conventions** steht für sich, weil er der einzige Prompt einer eigenen Code-Rolle ist, Conventions: keine Linse auf die Frage einer anderen Rolle, sondern eine andere Frage, gestellt in jeder Runde, die diese Rolle hat. Die Regeln kommen mit ihm — die eigenen `CLAUDE.md`, `AGENTS.md`, `GEMINI.md` und `.claude/rules` des Projekts, gelesen aus dem Worktree des geprüften Commits und wörtlich zitiert, bis 40 KB, wobei alles Ausgelassene benannt und nicht still verworfen wird. Die gemeinsamen Konventionen kommen ebenfalls, getrennt von den eigenen Regeln des Projekts beschriftet und nur dort angewandt, wo sie passen: ein CLI-Reviewer, der Dateien liest, bekommt einen einzeiligen Verweis auf eine eingefrorene Kopie, die anderen den Text.

## usage

Jeder Prompt endet mit derselben Disziplin: ein Befund muss eine konkrete Situation und das falsche Ergebnis nennen, das sie erzeugt; vier Arten von Nicht-Befunden sind benannt und verboten; und es steht ausdrücklich da, dass eine leere Befundliste eine gültige Antwort ist — ein Prüfer, dem man sagt, immer etwas zu finden, wird immer etwas finden.

Jeden davon können Sie überschreiben: legen Sie eine Datei mit dem Namen des Prompts in `prompts/` im Datenverzeichnis des Servers ab, und sie gewinnt, solange sie existiert. Löschen Sie sie, gilt wieder der ausgelieferte Text.

## whatCanGoWrong

Eine Überschreibung wird nicht geprüft. Ein Prompt, der das Befundschema nicht verlangt, erzeugt Antworten, die nicht geparst werden können, und die Runde meldet diesen Prüfer als nicht parsbar — mit seiner Rohantwort auf der Platte, damit Sie sehen, wonach Sie gefragt haben.
