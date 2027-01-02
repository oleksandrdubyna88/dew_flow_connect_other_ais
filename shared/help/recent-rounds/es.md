<!-- en: 679d6b2f70a0 -->
# Show review rounds: cada ronda y consulta, en curso o terminada

## whatItIs

**Show review rounds** — el registro Rounds — guarda cada ronda y cada consulta, las que están en curso y las terminadas. Una ronda en curso es una fila como las demás, y también una consulta que se está teniendo. La barra lateral no las enumera; la franja del Claude mod sigue mostrando las consultas en curso.

## why

Una revisión tarda minutos, y una consulta puede llevar varios turnos. Un solo registro para lo que está en curso y lo terminado significa un solo lugar donde mirar, con una tabla, filtros, ordenación y búsqueda para los que una barra lateral no tiene sitio.

## setup

Nada que configurar. El servidor escribe la ronda en disco al arrancarla y la actualiza a medida que avanzan los revisores, así que la imagen sobrevive a recargar la ventana, reiniciar la extensión y matar el servidor.

## usage

Se abre con el icono de lista en la barra de título de la barra lateral de ConnectOtherAIs, o desde la paleta de comandos. Una ronda en curso es una fila en **Rounds** — púlsela para ver sus revisores —, y la página avanza sola mientras corre. Cada consulta, en curso o terminada, es una fila en **Consultations**. Una cuyo proceso murió entre preguntar y oír la respuesta se lee *interrupted*: el turno no se contó, y la IA la retoma con su id de consulta.

Ese registro contiene sus CONVERSACIONES además de sus rondas, cada una en su propia pestaña — **Rounds** y **Conversations** —, porque «cuánto me ha costado hoy» rara vez es una pregunta sobre solo una de ellas. Una conversación no tiene repositorio, rama, etapa ni veredicto, así que su pestaña oculta esas columnas y sus filtros en vez de mostrarlos vacíos: un chat no está atado a una rama. *El registro: Show review rounds* recorre la página pestaña por pestaña.

La columna **Took** del registro informa de dos tramos de tiempo, no de uno: `2m 10s · 5m 0s` es cuánto corrieron los revisores y, después, cuánto llevó DECIDIR — desde que la ronda terminó hasta su última decisión. Una ronda que nadie ha decidido muestra un solo número, y una conversación también. Una llamada a `resolve` sella con un mismo instante todo lo que toca, así que en una ronda corriente la segunda cifra es la decisión; en una ronda que usted retomó después de comer, la comida cuenta.

**Cada fila termina en Export, y el registro entero puede salir como un fichero.** El **Export** de una ronda escribe un CSV donde usted elija: cuándo corrió, en qué rama y repositorio, su veredicto, de cuántos hallazgos dependía, ambos tiempos, los tokens, las tres cifras de coste y una línea por revisor — y después una línea por HALLAZGO, cada una repitiendo las columnas de la ronda y su decisión sobre él, con las mismas palabras que usa la página (*took*, *declined*, *open*), y el motivo del rechazo al lado.

Para más de una ronda, márquelas. La casilla de la cabecera selecciona todas las rondas que los filtros aceptan en ese momento — en todas las páginas, no solo la de la pantalla — y el botón de la barra dice cuántas ha elegido y cuántas de ellas quedan fuera de vista (*Export 41 selected (3 hidden)…*). Filtrar nunca deshace una selección; **Clear selection** la descarta de un gesto. Una exportación masiva informa de cuántas rondas ha leído y puede cancelarse — si la detiene no se escribe nada — y por encima de quinientas rondas pregunta antes.

**Una ronda puede omitirse.** La revisión de la funcionalidad registra una ronda que nadie pudo atender — ningún proveedor marcado para funcionalidades, la puerta apagada, un plan de menos de tres épicas — como **skipped — did not block**: una insignia neutra, sin duración y, al abrirla, el motivo del servidor (con ×N si la misma omisión se repitió). No retuvo el lanzamiento; está ahí para que la falta de una revisión quede registrada en vez de ser invisible.

## whatCanGoWrong

Una ronda abandonada por un servidor caído pasa a *interrupted* en el siguiente arranque; sigue en el registro. Si el registro no muestra nada en curso mientras su asistente dice que está revisando, el servidor con el que habla escribe en otro sitio — un `COAI_DATA_DIR` en su configuración que esta ventana no comparte.

En un fichero exportado, una medición ausente sigue ausente: una ronda cuyos tokens nadie registró deja la celda vacía en lugar de un cero, porque el cero es un número que alguien midió. Una ronda cuyos hallazgos no se pudieron LEER nunca se escribe como una ronda que no encontró nada: la columna `findings_read` lo dice para cada una — *loaded*, *not recorded* o *failed* —, las columnas de hallazgos quedan vacías en los dos últimos casos, y el mensaje posterior a la exportación nombra cada ronda que no pudo leer. Si no se pudo leer nada, no se escribe fichero y el diálogo de guardado no se abre.

Nada del fichero puede ejecutarse al abrirlo: una rama o un título que empiece por `=`, `+`, `-` o `@` se escribe como texto, incluso cuando se esconde tras un espacio. El instante se escribe dos veces — tal como se guardó, en UTC, y según el reloj de su máquina indicando el desfase — porque un fichero no puede saber en qué huso se leerá dentro de un año. Cancelar el diálogo de guardado no hace nada y no dice nada; una escritura que falla dice qué falló y nunca afirma haber tenido éxito. Con un `coai-mcp` anterior a esta versión, una exportación masiva sigue funcionando: una ronda cada vez, cuatro a la vez.

**Las bases de datos sobre la tabla dicen de quién son las rondas que ve.** La página pregunta al coai-mcp de este lado, de cada distribución WSL en marcha, y de un servidor cuando usted pulsa **Ask now**, y se abre en la que tiene la ronda más nueva; en cuanto usted toca la tabla, una más nueva solo se ofrece. Una base de datos que no es la de esta ventana es de solo lectura: cerrar una consulta u olvidar un gasto no se puede allí. «Claude Code does not use this folder» significa que la ventana lee una carpeta antigua: **Where the data is…** abre la tabla de Setup donde puede cambiarlo. Una ronda en marcha en otro lado aparece cuando termina.
