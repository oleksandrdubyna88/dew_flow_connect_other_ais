<!-- en: c95555251da1 -->
# Y: dígale a su IA que use la puerta

## whatItIs

El menú ⋯ de la barra lateral de ConnectOtherAIs → **Copy the coai snippet** da un bloque corto para pegar en el `AGENTS.md` del repositorio que quiere revisar. Le dice a la IA que trabaja allí que su trabajo pasa por las puertas — plan, luego código, luego tests, luego el pull request; un documento que es en sí el entregable va a `review_document`, un plan de tres o más épicas una vez a `review_feature` —, qué se le pregunta siempre a usted y qué debe informar. Una línea apunta a las convenciones compartidas: una vez por tarea la IA llama a la herramienta `conventions` de coai, lee la copia local que esta nombra y aplica las reglas que encajan con el proyecto; los propios archivos de instrucciones del repositorio mandan.

## why

Un asistente con herramientas pero sin instrucción no piensa en abrir una sesión de revisión ni en leer reglas compartidas. El bloque ES la instrucción, y vive en el repositorio y no en esta extensión porque es una propiedad del proyecto, no de su editor. Cómo se llama cada herramienta está en las instrucciones del propio servidor y en las descripciones de las herramientas, así que el bloque ocupa unas pocas líneas.

## setup

Cópielo, péguelo en el `AGENTS.md` de ese repositorio y haga commit. Codex lee ese archivo por sí mismo; Claude Code lo lee mediante una línea `@AGENTS.md` en `CLAUDE.md`. La URL de las convenciones que lleva es su ajuste **Conventions git URL** (Settings › Reviews › The gate): el repositorio público por defecto entra sin preguntar, otra URL solo después de que acepte que se hará commit y la leerán todos los que trabajan allí, y una carpeta local u `off` nunca — una ruta de su máquina no pertenece a un repositorio.

## usage

A partir de ahí el asistente abre una sesión, envía el plan, resuelve los hallazgos, implementa, envía el diff y vuelve a resolver. Usted lo observa en **Show review rounds**.

Las convenciones no están fijadas a una versión. coai guarda una copia del `main` más reciente de la fuente en su carpeta de datos y la refresca (al arrancar y antes de una ronda si el último intento tiene una hora); `coai-mcp --conventions-path` imprime dónde está. Los revisores la reciben una vez por revisión del contenido: un revisor CLI que puede leer archivos recibe un puntero de una línea a una copia congelada, un revisor por API, local o de un servidor Team recibe el texto, y una ronda dice cuándo cambiaron las convenciones desde la anterior.

## whatCanGoWrong

Nada obliga a cumplir ese bloque. El asistente puede ignorarlo, y la puerta no puede llamarse a sí misma. Lo que SÍ puede es negarse a revisar código antes de que un plan haya pasado, y lo hace.

**Un bloque pegado se queda viejo en silencio**, porque vive en el repositorio de alguien y esta extensión avanza. La pestaña **Setup › MCP server** de Settings lee cada archivo de instrucciones que lo contiene y nombra cada uno que va por detrás — o que es MÁS NUEVO que esta compilación, y entonces es esta la que hay que actualizar. Desde la v21 el bloque tiene un marcador de cierre, así que **Update the snippet** allí reemplaza solo ese bloque en su sitio, en cada archivo que lo contiene, como una única edición que usted revisa y guarda. Un bloque más antiguo no tiene marcador de cierre: cópielo de nuevo y reemplace todo el bloque viejo de coai. La pestaña también avisa cuando a `CLAUDE.md` le falta la línea `@AGENTS.md` y cuando el bloque nombra otra fuente de convenciones distinta de su ajuste.

Sin copia todavía — un primer arranque sin red, una fuente inalcanzable — la herramienta `conventions` y la ronda lo dicen en vez de callar; un refresco fallido conserva la copia anterior y dice su antigüedad.
