<!-- en: a8cac3eca9dc -->
<!-- words: pruebas manuales, probar a mano, comprobar usted mismo, aceptación, captura de pantalla, ronda, antes de publicar, después de publicar, versión, correcto, falla, omitir, compilación, merge, manual tests, acceptance, passed, failed, skip, build -->
# Pruebas manuales: lo que solo usted puede comprobar

## whatItIs

Hay cosas que ningún programa puede comprobar: cómo se ve una página, cómo se comporta el propio editor o el sistema operativo, una cuenta real, un dispositivo real, su gusto. Cuando un cambio necesita una prueba así, su IA se la trae en una lista corta con instrucciones completas.

La lista está en la sección **Manual tests** (pruebas manuales) de la barra lateral de coai. Usted responde a cada prueba en una página propia, y su IA lee las respuestas.

Hay el menor número posible de pruebas. Lo que su IA puede comprobar sola no debe llegarle a usted.

## why

Una petición en el terminal como «compruébelo a mano, por favor» no dice qué comprobar, dónde, en qué versión ni por qué. Y su respuesta se pierde pronto allí. Aquí cada prueba dice todo eso, y las respuestas se guardan.

También evita que salga una versión mala: su IA tiene la instrucción de no fusionar (merge) ni publicar mientras le espere a usted una prueba anterior a la publicación.

## setup

No hay nada que activar, y las pruebas manuales no tienen ajustes propios. Su IA tiene que conocer la regla. Está en el fragmento de coai para su repositorio: si el suyo es anterior a la versión 24, copie el nuevo.

Su IA escribe las pruebas en el idioma que usa usted, y los botones de la página aparecen en el mismo. La página existe en inglés, ruso, ucraniano, alemán y español.

Esto ocurre antes de que usted vea una prueba:

- Su IA envía al control de pruebas las pruebas destinadas a usted, en `acceptance` de `review_tests`. Cada una tiene que estar completa: a qué afecta, dónde mirar, ocho pasos como mucho, qué debe ver usted, cómo se ve un fallo y por qué hace falta una persona.
- Antes de publicar una versión hay como mucho 5 pruebas, y después como mucho 2. Para más, su IA tiene que dar un motivo, y usted puede leerlo en la página.
- Los revisores del control de pruebas dicen si una prueba no hace falta o se podría hacer antes.
- Antes de cada ronda nueva, su IA pregunta a otros modelos con `cons`. El interruptor para esto está en el artículo sobre cons.

## usage

**La sección de la barra lateral** tiene una fila para cada ronda que le espera. Muestra el nombre del repositorio, la rama, si la ronda va antes o después de publicar, cuántas pruebas tiene y cuánto lleva esperando. Encima está el nombre de la sesión de terminal que pide las pruebas, si coai lo conoce. Pulse ⟳ para comprobarlo de nuevo.

![section] Esperan dos rondas de dos repositorios. La última línea cuenta las pruebas que esperan una publicación

**Para hacer las pruebas,** pulse **Open** (abrir). La página muestra un paso cada vez.

- El primer paso es **Open the build** (abra la compilación) o, después de publicar, **Find the version number** (busque el número de versión). Una compilación es su producto con este cambio dentro. El paso dice qué versión probar y cómo saber que es la correcta. Si hay un comando, **Copy** (copiar) lo pone en el portapapeles. Péguelo en un terminal.
- Después, cada prueba es un paso. Haga lo que dice **Steps** (pasos) y compare con **You must see** (debe verse) y **It is broken if** (está roto si).
- Pulse su respuesta y siga con **Next** (siguiente).
- Al final pulse **Send** (enviar), arriba en la página.

![build] El primer paso: el problema y cómo abrir la versión correcta

**Su respuesta** es una de cinco:

- **Passed** (correcto): está como debe. No hace falta escribir nada.
- **Failed** (falla): no está como debe. Escriba lo que vio. Su IA lo arregla y pregunta otra vez en la próxima ronda.
- **Skip** (omitir): no quiere comprobarlo. Escriba el motivo. No se vuelve a preguntar por esta prueba.
- **Does not start** (no arranca): la compilación no se abre o es otra versión. Escriba qué pasó. Su IA lo arregla y pregunta otra vez.
- **Let the agent check** (que lo pruebe el agente): aquí no hace falta una persona. Escriba por qué. Su IA lo comprueba sola.

**Para mostrar lo que vio,** copie una captura y pulse **Ctrl+V** en la página. Va a la prueba que está abierta. O pulse **Add a screenshot…** (añadir una captura) y elija archivos. Escriba debajo de la imagen a qué se refiere. Pulse la imagen para verla grande y × para quitarla. Una respuesta admite hasta 5 imágenes de hasta 5 MB cada una, y todas las imágenes de una ronda juntas, hasta 12 MB.

![answer] Una prueba que falla, con una captura pegada y las palabras debajo

**Send** funciona cuando todas las pruebas tienen respuesta. Después de **Failed**, **Does not start** o **Let the agent check** puede enviar enseguida. Entonces se vuelve a preguntar por las pruebas pendientes.

Hasta que las envíe, sus respuestas se quedan en este equipo. Puede cerrar la página y seguir mañana. coai las conserva durante 30 días a partir del último cambio. **Clear** (borrar) las borra.

**La ronda siguiente** llega cuando algo falló. Solo tiene las pruebas que siguen pendientes. Ve sus propias palabras e imágenes de antes, y **What was changed** (qué se ha cambiado). Las pestañas de arriba llevan a las rondas anteriores.

![again] La segunda ronda: sus palabras de la primera y qué se cambió

**Antes o después de publicar.** Una prueba va antes de publicar siempre que sea posible. Su IA tiene la instrucción de esperarla. Va después solo si no se puede hacer antes, y entonces dice por qué. Una prueba así no retrasa nada. En la barra lateral está primero en la línea **After a release** (después de publicar), y todavía no hay nada que hacer. Cuando la versión ha salido, su IA la muestra como una ronda.

**Una prueba omitida y el issue.** Si el trabajo tiene un issue, su IA publica allí como comentario el motivo que usted dio. Lo puede leer todo el que pueda leer el issue. Sus imágenes no se ponen allí.

**Las rondas enviadas** están en **Show review rounds** (mostrar las rondas de revisión), en la pestaña **Gates** (controles). Cada trabajo es una fila con el número de respuestas de cada tipo. Pulse su título para ver las rondas, y **Open** para leer una de nuevo.

![log] Un trabajo con dos rondas en la pestaña Gates, desplegado

**Para su IA:** `show_manual_tests` muestra una ronda, `manual_test_result` lee sus respuestas, `record_manual_skip` anota que un motivo está en el issue, y `close_manual_tests` cierra las pruebas de un trabajo que se abandona. Las pruebas cerradas nunca cuentan como superadas. El registro dice «Closed by the agent, not tested» (cerrado por el agente, sin probar) y el motivo.

## whatCanGoWrong

- **Send sigue en gris.** Una prueba no tiene respuesta todavía, o una imagen se está leyendo aún.
- **«This answer needs words.» (esta respuesta necesita palabras).** Todas las respuestas salvo **Passed** necesitan un texto. Para **Skip**, escríbalo en el cuadro de la respuesta. Para las demás basta un texto debajo de una imagen.
- **«The agent showed a newer round in place of this one.» (el agente mostró una ronda más nueva en lugar de esta).** Sus respuestas de aquí no se enviaron. Todavía puede leerlas. Pulse **Open the newer round** (abrir la ronda nueva).
- **Su IA no sigue después de que usted enviara las respuestas.** Puede que su turno ya hubiera terminado. Escríbale que ha respondido.
- **La página le pide que actualice coai-mcp.** El servidor de ese lado es demasiado antiguo. No se envió nada, y sus respuestas se quedan. Actualícelo en **Settings**, **Setup**, **MCP server**, y envíe de nuevo.
- **No se puede añadir una imagen.** Un servidor al que solo se llega por CredsForDevs admite palabras, pero no imágenes. Además, una respuesta larga puede ser demasiado larga para esta vía. La página dice entonces cuánto hay que acortarla.
- **El trabajo se fusionó aunque esperaba una prueba.** Esperar es una regla para su IA, no un cerrojo. coai no puede impedir una fusión. Si tiene que ser imposible, proteja la rama en el sitio donde está su repositorio.
- **Nunca llega ninguna prueba.** Es normal si un programa puede comprobarlo todo. Si echa de menos una, pregunte a su IA qué comprobaciones puso en `acceptance`.
