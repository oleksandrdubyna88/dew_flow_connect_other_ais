<!-- en: 67096818567a -->
# Unter der Haube: das Protokoll, dem Ihre KI folgt

## whatItIs

Zwölf Werkzeuge in fester Reihenfolge. `open` öffnet eine Sitzung für Repository und Branch. `review_plan` schickt den Plan an alle Reviewer. `resolve` hält für JEDEN Befund fest, ob er angenommen oder abgelehnt wurde. `review_code` tut dasselbe für das Diff, mit vier Rollen je Hersteller. `review_document` ist das andere Tor — ein DOKUMENT statt eines Diffs, ohne Planrunde davor und mit einer eigenen Sitzung je Dokument. `review_feature` ist das vierte Tor, einmal aufgerufen am Ende eines Plans mit drei oder mehr Epics, vor dem Release: jede frühere Runde sah einen Ausschnitt, und diese schickt das ganze Feature an die Reviewer, die Sie für Features angehakt haben — ein Plan mit weniger Epics wird als *skipped* festgehalten und blockiert nicht. `providers` zeigt den Zustand, `status` bringt ein wieder aufgenommenes Gespräch zurück in den Kontext, `ask_human` bringt die eigenen Fragen des Tors zu Ihnen und schickt die eigenen Fragen des Assistenten in seinen Chat zurück. Und davor `consask`: der Fragen-Konsultant, bei dem jede von Ihnen eingerichtete Modellzeile die Frage des Assistenten gleichzeitig beantwortet, sodass Sie nur gefragt werden, was sie nicht klären konnten (nach den ersten zwei Fragerunden zum angenommenen Plan, bis zum Release; bei einem Produktionsrisiko werden sie zuerst gefragt, und ihre Antworten kommen mit der Frage). `cons` und `cons_close` sind die beiden, die nichts abriegeln: mit `cons` fragt ein festgefahrener Assistent das Modell eines anderen Herstellers zu Ihrem Arbeitsbaum, wie er gerade ist, und bekommt eine Antwort statt eines Urteils; mit `cons_close` hält er fest, wie diese Konsultation ausging — *solved*, *not solved* oder *abandoned* —, sobald er den Rat überprüft hat.

## why

Die Reihenfolge hält durch Verweigerung, nicht durch gutes Benehmen: `review_code` verweigert, solange keine Planrunde *proceed* erreicht hat — eine Stufe zu überspringen ist also unmöglich und nicht bloß „nicht empfohlen“.

## setup

Nichts einzustellen — das steuert Ihre KI. Die Reihenfolge sagt ihr genau der Absatz, den Sie ins Repository eingefügt haben.

## usage

Eine Ablehnung verlangt eine Begründung, und die Begründung bleibt erhalten: ein abgelehnter Befund zählt in weiteren Runden nicht, bis ein Reviewer ihn mit einem neuen Argument erneut vorbringt. Genau das hindert die Schleife daran, eine Entscheidung neu aufzurollen, die Sie schon getroffen haben.

## whatCanGoWrong

Eine Runde, in der NIEMAND geantwortet hat, geht nie durch. Ein leeres Ergebnis ist das Fehlen von Belegen, nicht der Beleg für ein Fehlen: das Gate ruft stattdessen einen Menschen. Das ist der einzige Fall, in dem „keine Befunde“ nicht „freigegeben“ heißen darf.
