<!-- en: 7a841fa5d835 -->
<!-- words: consask, preguntas, preguntar primero, AskUserQuestion, hook, filas, rows, prompt, carpetas, opinión, decisión -->
# Consask: otros modelos responden antes de que le pregunten a usted

## whatItIs

Antes de hacerle una pregunta a usted, su IA puede preguntar a otros modelos. Esto se llama consask. Después su IA decide por sí misma, o le pregunta a usted sabiendo ya lo que piensan los demás.

Cada modelo responde a la pregunta por su cuenta. Las respuestas son consejos. Su IA tiene que comprobarlas.

## why

Una IA que trabaja sola se detiene a menudo por preguntas pequeñas. Otros modelos pueden responder la mayoría en unos minutos. A usted solo le llega lo que de verdad le toca decidir.

## setup

Consask necesita al menos una fila activada. Una fila es un modelo con un prompt.

- Abra **Settings**, después **Models**, y marque **consask** en la tarjeta de cada modelo que pueda responder.
- Abra **Cons & consask** y después **Consask**.
- Pulse **Add a row** (añadir una fila) y elija el modelo en **Model** y el prompt en **Prompt**.
- Marque la casilla de la fila. Una fila nueva está siempre desactivada, y una fila se desactiva cuando cambia su modelo o su prompt. Puede haber seis filas activadas como máximo.

![rows] Tres filas activadas, cada una con su modelo y su prompt

Hay tres prompts para elegir:

- **Projects on this disk** (proyectos de este disco): el modelo busca el mismo problema en sus otros proyectos. Indique las carpetas que puede leer en **Folders a disk row may read** (carpetas que puede leer una fila que busca en el disco). Sin ninguna carpeta, no se pregunta a esa fila.
- **The internet**: el modelo busca en la web. Solo recibe la pregunta. Una pregunta que contenga código, rutas o secretos no se le envía.
- **The best developer's opinion** (la opinión del mejor desarrollador): el modelo responde con lo que sabe.

Puede cambiar cada texto en **Base prompts** (prompts base). Después de un cambio, **Restore default** recupera el texto incorporado. **Add a prompt…** (añadir un prompt) añade uno propio. Los prompts que el modelo no puede usar están en gris en la lista. Por ejemplo, un modelo que se usa con una clave no puede leer sus carpetas.

Los demás ajustes:

- **Let an AI ask consask first** (permitir que una IA pregunte antes a consask) activa y desactiva consask.
- **Minutes one row may run** (tiempo máximo de una fila, en minutos): un modelo más lento queda fuera. El valor predeterminado es 5.
- **Questions per session** (preguntas por sesión): cuántas preguntas puede hacer una sesión en 24 horas. El valor predeterminado es 10.

![prompts] Los prompts, las carpetas y los límites

## usage

Su IA llama por sí misma a la herramienta del servidor `consask`. Usted no pulsa nada. Envía la pregunta y lo que ya ha probado. Todas las filas responden al mismo tiempo.

**La primera pregunta en Claude Code.** Claude Code puede mostrarle una pregunta con respuestas para elegir. Si coai está configurado para Claude Code, sus filas responden a la primera pregunta de este tipo en una sesión. Reciben la pregunta y el último mensaje de su IA. Tienen menos de dos minutos. La respuesta solo cuenta si más de la mitad de todas las filas a las que se preguntó eligen la misma. Entonces su IA sigue sin usted, y la página de notificaciones dice qué se respondió.

Después de eso, todas las preguntas de esta sesión le llegan a usted durante 30 minutos. También es así cuando las filas no se pusieron de acuerdo. Pasado ese tiempo, las filas pueden volver a responder a una pregunta. La pregunta también le llega a usted cuando las filas no están de acuerdo, cuando tardan demasiado, cuando la carpeta no es un repositorio de git o cuando Claude Code trabaja sin pedir permisos.

Para desactivar esto, ponga la variable de entorno `COAI_ASK_HOOK` en `0` en el lugar donde se inicia Claude Code. Definirla solo para el servidor no tiene efecto. Consask sigue activo.

Todas las preguntas están en **Show review rounds** (mostrar las rondas de revisión), en la pestaña **Questions** (preguntas): la pregunta, cuántos modelos respondieron, el coste, el tiempo y qué pasó después.

## whatCanGoWrong

- **Su IA dice que no pudo preguntar a nadie.** No hay ninguna fila activada, el interruptor está desactivado o se agotaron las preguntas de la sesión. Entonces su IA le pregunta a usted.
- **No se pregunta a una fila.** Su modelo se quitó de **Models**, o su prompt necesita una carpeta y no hay ninguna indicada. Abra la pregunta en la pestaña **Questions**: allí está el motivo de cada modelo.
- **Una carpeta está marcada como missing (no encontrada).** Ahora mismo no está. Una unidad que no está conectada se ve igual. Conéctela, o quite la carpeta.
- **Se rechaza una carpeta.** No puede indicar una unidad entera, su propia carpeta personal, una carpeta del sistema, una carpeta con credenciales como `.ssh`, ni la carpeta de datos de coai. Indique la carpeta de un proyecto.
- **Una fila dice «Can read this machine» (puede leer este equipo).** coai no puede garantizar que la herramienta de este modelo se quede en las carpetas indicadas. No active una fila así si eso es un problema para usted.
- **Los modelos respondieron a una pregunta que era para usted.** Dígale a su IA en el chat cuál es su propia respuesta.
