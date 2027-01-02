<!-- en: 5d7dc3c786b3 -->
<!-- words: plan de trabajo, plans, feature.yaml, funcionalidad, época, épica, historia, árbol, progreso, avance, estado, terminado, tokens, coste, tiempo, informe, validador, definition of done, criterios de terminado -->
# Planes de trabajo: vea cuánto se ha avanzado

## whatItIs

Un plan de trabajo es una carpeta de su proyecto que dice, parte por parte, qué hay que construir. La pestaña **Plans** de Settings lo muestra como un árbol, con el estado de cada parte y lo que ha consumido.

![tree] La pestaña Plans. Una funcionalidad tiene épocas, una época tiene épicas y una épica tiene historias.

- Una **feature** (funcionalidad) es todo lo que usted quiere conseguir. Su carpeta contiene el archivo `feature.yaml`.
- Una **epoch** (época) es una parte que se puede usar por sí sola.
- Una **epic** (épica) es un grupo de historias.
- Una **story** (historia) es un trabajo concreto, para una sola IA. Es el último nivel.

## why

Cuando varias IA trabajan durante horas, usted quiere saber qué está terminado, qué no y cuánto ha consumido. coai lo lee del propio trabajo, así que nadie tiene que llevar una lista a mano.

## setup

No hay que activar nada. Necesita una carpeta con un plan, en un proyecto que use git. Su IA puede escribir uno: dígale qué quiere construir y pídale un plan de trabajo de coai. Después pídale que compruebe el plan con `validate_work`.

La pestaña necesita el servidor de coai (`coai-mcp`) en este equipo.

## usage

Abra Settings y elija la pestaña **Plans**, o ejecute **ConnectOtherAIs: Show the plans** desde la paleta de comandos.

- coai busca planes en las carpetas que están abiertas en VS Code. **Open a plan by path** (abrir un plan por su ruta) abre cualquier otro. Si hay más de un plan, cada uno tiene un botón en la parte superior.
- La flecha pequeña junto a un nombre pliega y despliega lo que hay debajo.
- Los botones encima de la tabla la filtran, por ejemplo **open** (abiertas) y **story** para ver las historias abiertas. Las filas aparecen entonces sin el árbol, hasta que desactive los filtros.
- **Progress** (avance) cuenta las historias terminadas. **Complexity** (complejidad) es el número del plan que dice cuán difícil es una historia, de 0 a 10. **security** (seguridad) marca una historia que requiere más cuidado.

Pulse el nombre de una parte para ver su informe debajo de la tabla. El informe de una épica o de una época suma todo lo que contiene.

![report] El informe de una historia.

- **Gates run** (controles por los que pasó) y **Rounds** (rondas): cuántas veces la revisaron otros modelos.
- **Consultations (cons)**, **Questions (consask)** y **Role jobs** (tareas de rol): cuántas veces ayudaron otros modelos.
- **Execution time** (tiempo de ejecución), **Tokens in** (tokens de entrada) y **Tokens out** (tokens de salida): lo que consumió. Es tiempo y tokens, no dinero.
- **Definition of done** (cuándo se da por terminado): lo que debe cumplirse al final.

Un guion significa que nadie anotó el número. La palabra **partial** (parcial) significa que falta una parte.

**¿Cuándo está terminada una historia?** Cuando se cumplen dos cosas. Su tarea de código terminó bien o, si no hubo tarea, su archivo dice `done`. Y después terminó una revisión del código con un resultado que permite seguir. Las palabras **not gated** (sin pasar por el control) significan que esa revisión todavía falta. **not reviewed** (sin revisar) significa que ningún modelo respondió a la revisión: aun así, la historia cuenta como terminada. Una épica o una época está terminada cuando lo están todas sus historias.

Mientras mira la pestaña, esta vuelve a leer el plan cada 30 segundos. Nunca cambia sus archivos.

## whatCanGoWrong

**«No plan was found in the open folders.» (no se encontró ningún plan en las carpetas abiertas).** coai busca `feature.yaml` hasta tres carpetas de profundidad, y muestra 20 planes como máximo. Omite las carpetas que git ignora. Si el plan está en otro sitio, pulse **Open a plan by path**.

**«The server is too old for the Plans page» (el servidor es demasiado antiguo para la página Plans).** Elija **Install the MCP server…** (instalar el servidor MCP) en el menú **…** de la barra lateral de coai y después abra la pestaña de nuevo.

**Una historia está terminada en su archivo, pero no aquí.** El informe muestra las dos cosas, con la palabra **declared** (declarado). coai se guía por el trabajo y las revisiones que registró, y el informe dice qué falta allí.

**«Errors of the validator» (errores del validador) en un informe.** El plan incumple una regla, por ejemplo, dos historias se esperan la una a la otra. Dele el texto a su IA y pídale que corrija el plan.

**«This plan may be out of date» (este plan puede estar desactualizado).** La última lectura falló, y la tabla muestra la anterior. El mensaje dice por qué.
