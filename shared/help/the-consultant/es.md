<!-- en: 65354ca8bf70 -->
<!-- words: cons, atascado, atascada, consejo, segunda opinión, el mismo fallo, consulta, consultor, comprobación, check, vibe, kimi, turnos -->
# Cons: consejo para una IA atascada

## whatItIs

Cuando su IA falla dos veces en el mismo problema, puede pedir consejo a un modelo de otra empresa. Esto se llama cons. El otro modelo lee su proyecto, también los cambios que todavía no están en un commit, y responde.

Solo da consejos. Tiene la instrucción de no cambiar nada, y coai compara sus archivos antes y después. Su propia IA comprueba el consejo y hace el trabajo.

Una consulta es una conversación corta. Su IA prueba lo que se le aconsejó, cuenta qué pasó y puede volver a preguntar.

## why

Un modelo que cometió un error a menudo no puede verlo, y repite la misma corrección. Otro modelo mira el mismo código sin esa costumbre. Usted no tiene que copiar el problema en un segundo programa.

## setup

Cons funciona desde el principio si, además de la herramienta con la que trabaja, hay otra herramienta de línea de comandos con la sesión iniciada. El proyecto debe ser un repositorio de git. De forma predeterminada, Claude Code, Gemini y otros clientes preguntan a `codex`, y Codex pregunta a `claude`.

Para elegir usted:

- Abra **Settings**, después **Models**, y marque **cons** en la tarjeta de cada modelo al que se pueda preguntar. La marca solo pone el modelo en las listas del paso siguiente.
- Abra **Cons & consask** y después **Cons**.
- Elija un modelo en **Claude Code asks** (Claude Code pregunta a), **Codex asks**, **Gemini asks** o **Another client asks** (otro cliente pregunta a). Cada línea se refiere a la IA que está atascada.

![settings] Claude Code pregunta a dos modelos a la vez. Debajo de cada modelo está lo que se sabe de él

En la misma página:

- **Let an AI use cons** (permitir que una IA use cons) activa y desactiva cons.
- **Also ask** (preguntar también a) añade un segundo y un tercer modelo. Se pregunta a todos a la vez, y cada uno responde por su cuenta. Su IA espera al más lento. Juntos cuentan como una sola llamada. **Ask first** (preguntar primero) pone un modelo al principio de la lista, **Remove** (quitar) quita uno.
- **Turns per consultation** (turnos por consulta): cuántas veces puede preguntar su IA en una consulta. El valor predeterminado es 5.
- **Calls per session** (llamadas por sesión): cuántas llamadas puede hacer una sesión de su IA en 24 horas. El valor predeterminado es 100, y cada pregunta posterior de una consulta también cuenta.
- **Close an idle consultation after, minutes** (cerrar una consulta inactiva después de, minutos): una consulta que nadie continúa se cierra. El valor predeterminado es 15 minutos.
- **What the consultant is asked to do** (qué se le pide al consultor): sus propias instrucciones para el otro modelo. Déjelo vacío para usar el texto incorporado. **Restore default** (restaurar el valor predeterminado) vacía el cuadro.
- **Vibe and Kimi homes folder** (carpeta de Vibe y Kimi): solo para Mistral Vibe y Kimi Code. coai guarda allí sus archivos de trabajo. Déjelo vacío, o indique una carpeta de este PC que ya exista y tenga una ruta corta.

![limits] Los límites y el cuadro para sus propias instrucciones

Debajo de cada modelo ve la versión de su herramienta y, si algo falló, el último fallo. **Check** (comprobar) crea un pequeño proyecto de prueba, le pide al modelo que lea un archivo de él y comprueba si el modelo puede leer archivos de fuera. Cuesta lo mismo que una pregunta corta.

## usage

Usted no pulsa nada. Su IA llama a cons por sí misma cuando está atascada. También puede pedírselo, por ejemplo: «Pregunta a cons por este fallo».

- Su IA describe el problema y lo que ya ha probado.
- El otro modelo lee los archivos. Esto tarda unos minutos.
- Su IA prueba el consejo. Si no ayudó, escribe qué pasó y pregunta otra vez en la misma consulta.
- Al final anota cómo fue con `cons_close`: resuelto, no resuelto o abandonado.

Cada consulta es una fila en **Show review rounds** (mostrar las rondas de revisión), en la pestaña **Consultations** (consultas). La pestaña se abre en el día de hoy. Ve quién preguntó a quién, el problema, el consejo y el coste. Si su IA no anotó el final, pulse **record…** (anotar) en esa fila y hágalo usted.

## whatCanGoWrong

- **No se puede preguntar a ningún consultor.** El interruptor está desactivado, la otra herramienta no tiene la sesión iniciada o se agotaron las llamadas de la sesión. Su IA recibe el motivo y puede decírselo. **Check**, debajo del modelo, muestra si su herramienta funciona.
- **El consejo se retuvo porque cambiaron los archivos.** Cambiaron archivos del proyecto mientras el otro modelo leía. No guarde archivos durante una consulta, y pregunte de nuevo.
- **Se rechaza la misma pregunta.** Su IA tiene que probar antes algo y contar un resultado nuevo.
- **Una consulta está marcada como interrumpida.** El modelo se detuvo antes de responder. Su IA puede preguntar otra vez en el mismo turno.
- **No se puede marcar un modelo de un Team server.** Cons nunca usa un Team server.
- **La otra empresa ve su código.** El modelo lee su proyecto, también los cambios que no están en un commit, y su herramienta guarda la conversación. Desactive cons para un trabajo que no deba salir de su PC, o elija solo un modelo local.
