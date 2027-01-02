<!-- en: 1544e2b972ef -->
# Los prompts, completos

## whatItIs

El texto completo de cada prompt que este producto envía a un revisor — los cuatro universales, las veinte lentes estrechas, la pasada de convenciones, los tres prompts de documento, el resumen de documento y la revisión de la funcionalidad. Aquí no hay nada parafraseado; esto es lo que lee el modelo.

## why

Una revisión que no se puede auditar es una revisión que hay que creer. Saber exactamente qué se preguntó es lo que permite juzgar si una respuesta fue justa — y si un hallazgo con el que no está de acuerdo vino de un modelo malo o de una pregunta mala.

## setup

Nada que configurar. Lo impreso abajo se compara con los propios archivos de prompts del servidor mediante un test, así que no puede desviarse de lo que realmente se ejecuta.

El prompt **conventions** va en un grupo aparte porque es el único prompt de un rol de código propio, Conventions: no es una lente sobre la pregunta de otro rol, sino otra pregunta, que se hace en cada ronda que tenga ese rol. Las reglas llegan con él — los propios `CLAUDE.md`, `AGENTS.md`, `GEMINI.md` y `.claude/rules` del proyecto, leídos del worktree del commit revisado y citados literalmente, hasta 40 KB, y lo que quede fuera se nombra en vez de descartarse en silencio. Las convenciones compartidas llegan también, etiquetadas aparte de las reglas propias del proyecto y aplicadas solo donde encajan: un revisor CLI que lee archivos recibe un puntero de una línea a una copia congelada, los demás el texto.

## usage

Cada prompt termina con la misma disciplina: un hallazgo debe nombrar una situación concreta y el resultado equivocado que produce; cuatro clases de no-hallazgo están nombradas y prohibidas; y se dice expresamente que una lista de hallazgos vacía es una respuesta válida — a un revisor al que se le dice que siempre encuentre algo, siempre encontrará algo.

Puede sobrescribir cualquiera: deje un archivo con el nombre del prompt en `prompts/` dentro del directorio de datos del servidor y gana mientras exista. Bórrelo y vuelve el texto de fábrica.

## whatCanGoWrong

Una sobrescritura no se valida. Un prompt que no pide el esquema de hallazgos producirá respuestas que no se pueden parsear, y la ronda informará de ese revisor como no parseable — guardando su respuesta cruda en disco para que vea qué pidió.
