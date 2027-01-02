<!-- en: b68631011dff -->
<!-- words: cons, consulta obligatoria, antes del plan, estadísticas, quién respondió, responde ahora, cuota, mandatory, answers now, hello, atascado, atascada, consejo, segunda opinión, el mismo fallo, consulta, consultor, comprobación, check, vibe, kimi, turnos -->
# Cons: consejo de otro modelo

## whatItIs

Su IA puede pedir consejo a un modelo de otra empresa. Esto se llama cons. Lo hace cuando falla dos veces en el mismo problema, y siempre en unos pocos momentos fijos de su trabajo.

El otro modelo es el consultor. Lee su proyecto, también los cambios que todavía no están en un commit, y responde.

Solo da consejos. Tiene la instrucción de no cambiar nada, y coai compara sus archivos antes y después. Su propia IA comprueba el consejo y hace el trabajo.

Una consulta es una conversación corta. Su IA prueba lo que se le aconsejó, cuenta qué pasó y puede volver a preguntar.

## why

Un modelo que cometió un error a menudo no puede verlo, y repite la misma corrección. Otro modelo mira el mismo código sin esa costumbre. Usted no tiene que copiar el problema en un segundo programa.

Los momentos fijos existen porque el consejo es más barato al principio. Una idea equivocada cuesta un minuto antes del plan, y un día en el código terminado.

## setup

Cons funciona desde el principio si, además de la herramienta con la que trabaja, hay otra herramienta de línea de comandos con la sesión iniciada. El proyecto debe ser un repositorio de git. De forma predeterminada, Claude Code, Gemini y otros clientes preguntan a `codex`, y Codex pregunta a `claude`.

Para elegir usted:

- Abra **Settings**, después **Models**, y marque **cons** en la tarjeta de cada modelo al que se pueda preguntar. La marca solo pone el modelo en las listas del paso siguiente.
- Abra **Cons & consask** y después **Cons**.
- Elija un modelo en **Claude Code asks** (Claude Code pregunta a), **Codex asks**, **Gemini asks** o **Another client asks** (otro cliente pregunta a). Cada línea se refiere a la IA que pregunta.

![settings] Los dos interruptores y, debajo, a quién pregunta Claude Code. Debajo de cada modelo está lo que se sabe de él

En la misma página:

- **Let an AI use cons** (permitir que una IA use cons) activa y desactiva cons.
- **cons is mandatory before a plan, after it, and before every gate page** (cons es obligatorio antes de un plan, después del plan y antes de cada página de un control): su IA tiene que preguntar en los momentos fijos. Está activado de forma predeterminada. Si lo desactiva, pregunta solo cuando está atascada o cuando usted se lo pide.
- **Check that the consultants answer, every so many minutes** (comprobar que los consultores responden, cada tantos minutos): cada cuánto pregunta coai a cada consultor si puede responder. El valor predeterminado es 5 minutos, y 0 lo desactiva.
- **Also ask** (preguntar también a) añade un segundo y un tercer modelo. Se pregunta a todos a la vez, y cada uno responde por su cuenta. Su IA espera al más lento. Juntos cuentan como una sola llamada. **Ask first** (preguntar primero) pone un modelo al principio de la lista, **Remove** (quitar) quita uno.
- **Turns per consultation** (turnos por consulta): cuántas veces puede preguntar su IA en una consulta. El valor predeterminado es 5.
- **Calls per session** (llamadas por sesión): cuántas llamadas puede hacer una sesión de su IA en 24 horas. El valor predeterminado es 100, y cada pregunta posterior de una consulta también cuenta.
- **Close an idle consultation after, minutes** (minutos hasta cerrar una consulta inactiva): una consulta que nadie continúa se cierra. El valor predeterminado es 15 minutos.
- **What the consultant is asked to do** (qué se le pide al consultor): sus propias instrucciones para el otro modelo. Déjelo vacío para usar el texto incorporado. **Restore default** (restaurar el valor predeterminado) vacía el cuadro.
- **Vibe and Kimi homes folder** (carpeta de Vibe y Kimi): solo para Mistral Vibe y Kimi Code. coai guarda allí sus archivos de trabajo. Déjelo vacío, o indique una carpeta de este PC que ya exista y tenga una ruta corta.

![limits] Los límites y el cuadro para sus propias instrucciones

Debajo de cada modelo ve la versión de su herramienta, la línea **Answers now** (responde ahora) y, si algo falló, el último fallo. **Check** (comprobar) crea un pequeño proyecto de prueba, le pide al modelo que lea un archivo de él y comprueba si el modelo puede leer archivos de fuera. Cuesta lo mismo que una pregunta corta.

## usage

Usted no pulsa nada. Su IA llama a cons por sí misma. También puede pedírselo, por ejemplo: «Pregunta a cons por este fallo».

**Cuando está atascada,** va así:

- Su IA describe el problema y lo que ya ha probado.
- El otro modelo lee los archivos. Esto tarda unos minutos.
- Su IA prueba el consejo. Si no ayudó, escribe qué pasó y pregunta otra vez en la misma consulta.
- Al final anota cómo fue con `cons_close`: resuelto, no resuelto o abandonado.

**Los momentos fijos.** Su IA tiene que preguntar:

- antes de escribir un plan
- cuando el plan está escrito, antes de la revisión del plan. El consultor recibe el propio plan
- antes de mostrarle dibujos de la arquitectura o del diseño
- antes de mostrarle una ronda nueva de pruebas manuales

Sin esta pregunta no empieza la revisión del plan, y no se abre ninguna página con dibujos ni con pruebas manuales. Los documentos y la revisión de la funcionalidad no la necesitan. Tampoco la necesita el trabajo que ya estaba empezado cuando usted actualizó coai.

**El trabajo no se detiene aunque un consultor no responda.** La pregunta se hizo, y eso basta. El registro dice quién no respondió, por qué y desde cuándo. También lo dicen la ronda de la revisión del plan y la página con los dibujos. Si no respondió nadie, el trabajo sigue de todos modos.

**Quién puede responder ahora.** Mientras su IA trabaja con coai, coai envía de vez en cuando a cada consultor una pregunta muy corta, una especie de «hola». Así sabe, antes de una pregunta de verdad, si el modelo responde. **Answers now**, debajo de cada modelo en los ajustes, muestra el último resultado: por ejemplo, que la cuota está agotada y hasta cuándo. A un modelo que no respondió no se le hacen preguntas de verdad hasta que responda de nuevo a un «hola». Cada «hola» es una pequeña llamada real y gasta un poco de su cuota. Si ninguna IA ha trabajado con coai en 30 minutos, estas comprobaciones se pausan.

**El registro.** Cada consulta es una fila en **Show review rounds** (mostrar las rondas de revisión), en la pestaña **Consultations** (consultas). La pestaña se abre en el día de hoy, y los botones de arriba eligen un periodo más largo. Hay tres tablas.

![statistics] La pestaña Consultations con números inventados: por trabajo, la lista y quién respondió

**Consultations by work** (consultas por trabajo) tiene una fila para cada trabajo, con su repositorio y su rama. La primera fila los suma todos. Las columnas son los pasos del trabajo. En una celda puede aparecer:

- **✓ cons**: su IA preguntó, y respondieron todos los consultores.
- **cons, 1 of 2** (uno de dos) o **cons, not all** (no todos): preguntó, y algunos no respondieron.
- **✗ nobody answered** (nadie respondió): preguntó, y no llegó ninguna respuesta. El trabajo siguió.
- **not yet** (todavía no): a este paso le falta su pregunta.
- **not needed** (no hace falta): el plan dice que no hay nada de este tipo, por ejemplo ningún cambio en las pantallas.
- **cons +1**: una pregunta más de las que necesita el paso, por ejemplo porque su IA estaba atascada.
- **consask 2**: dos preguntas cortas a otros modelos. Nunca son obligatorias.
- **–**: en este paso no se preguntó nada.

En la primera fila, **mandatory** (obligatorias) cuenta las preguntas de los momentos fijos, **with nobody** (sin respuesta) las preguntas que nadie respondió, y **stopped** (detenidas) las que se interrumpieron.

Pulse un trabajo o una celda, y la lista de abajo muestra solo sus preguntas. **Show all** (mostrar todo) devuelve el resto.

**Consultations, newest first** (consultas, las más recientes primero) es la lista. Ve el paso, quién preguntó a quién, cómo terminó, el coste, el problema y el consejo. Si un consultor no respondió, allí está el motivo, como la cuota. Si su IA no anotó el final, pulse **record…** (anotar) en esa fila y hágalo usted.

**Who answered** (quién respondió) tiene una fila para cada consultor: cuántas veces se le preguntó, cuántas respondió, se negó o falló, y por qué. La última columna, **Checks by coai** (comprobaciones de coai), cuenta estas preguntas cortas de coai. Una raya allí significa que no se conoce ningún número, por ejemplo porque estas comprobaciones están desactivadas.

## whatCanGoWrong

- **No se puede preguntar a ningún consultor.** El interruptor está desactivado o se agotaron las llamadas de la sesión. Su IA recibe el motivo y puede decírselo. **Check**, debajo del modelo, muestra si su herramienta funciona.
- **El consejo se retuvo porque cambiaron los archivos.** Cambiaron archivos del proyecto mientras el otro modelo leía. No guarde archivos durante una consulta, y pregunte de nuevo.
- **En Answers now aparece «does not answer» (no responde).** Al lado está el motivo. Inicie sesión de nuevo en la herramienta de ese modelo, o espere a que vuelva su cuota. A un modelo así coai puede preguntarle solo cada 30 minutos, de modo que la línea a veces va un poco retrasada.
- **Hace días que nadie responde.** El trabajo sigue sin consejo, y el registro lo dice en cada paso. Elija otro modelo en **Cons & consask**.
- **La revisión del plan se rechaza porque falta una consulta.** Su IA olvidó preguntar. El rechazo le dice qué hacer, y usted no tiene que hacer nada.
- **Se rechaza la misma pregunta.** Su IA tiene que probar antes algo y contar un resultado nuevo. Una pregunta para un paso no vale para otro.
- **La pestaña muestra solo una lista, sin las tablas.** El coai-mcp instalado es demasiado antiguo. Actualícelo en **Settings**, **Setup**, **MCP server**.
- **Una consulta está marcada como interrupted (interrumpida).** El modelo se detuvo antes de responder. Su IA puede repetir el mismo turno.
- **No se puede marcar un modelo de un Team server.** Cons nunca usa un Team server.
- **La otra empresa ve su código.** El modelo lee su proyecto, también los cambios que no están en un commit, y su herramienta guarda la conversación. Desactive cons para un trabajo que no deba salir de su PC, o elija solo un modelo local.
