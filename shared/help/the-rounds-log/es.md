<!-- en: b0259d14c5e1 -->
<!-- words: registro, log, historial, rondas, filtro, buscar, exportar, csv, conversaciones, consultas, preguntas, lo que pasa por alto, puntos ciegos, team server, administrador, base de datos, rondas recientes, estadísticas, pruebas manuales, show review rounds -->
# El registro: Show review rounds

## whatItIs

Show review rounds (mostrar las rondas de revisión) es la página con todo lo que otros modelos hicieron para usted: revisiones, chats, consejos, respuestas y costes. También aparece lo que está en marcha ahora.

Tiene siete pestañas. El administrador de un Team server ve una más.

## why

Una revisión tarda minutos, y su IA solo le cuenta el resultado. En el registro ve quién comprobó el trabajo, qué se encontró, qué aceptó su IA y cuánto costó.

## setup

No hay nada que configurar. Para abrir el registro, pulse el botón de la lista en la parte superior de la barra lateral de ConnectOtherAIs. También puede ejecutar **ConnectOtherAIs: Show review rounds** desde la paleta de comandos.

## usage

**Rounds** (rondas) muestra una fila por cada revisión. Se abre con las revisiones de hoy.

![rounds] La pestaña Rounds después de pulsar All dates. La revisión más nueva sigue en marcha. A la derecha hay más columnas

- **All dates** (todas las fechas) muestra también las anteriores. **From** (desde) y **To** (hasta) aceptan un día y una hora.
- Busque, o elija un repositorio, una rama, una etapa, un estado, un veredicto o un proveedor. **Clear** (limpiar) lo quita todo.
- Desplace la tabla hacia la derecha para ver el tiempo, los tokens, el coste y los revisores.
- Pulse el nombre de una columna para ordenar. Pulse una fila para ver sus revisores y lo que encontraron.
- **took** (aceptado), debajo de un hallazgo, significa que su IA lo aceptó. **declined** (rechazado) significa que se rechazó, y el motivo está al lado. **open** (abierto) significa que nadie lo ha respondido todavía.
- **Status** (estado) dice en qué quedó una revisión. Por ejemplo, `1 ✓ 1 ✗` significa un hallazgo aceptado y uno rechazado. **awaiting decisions** (a la espera de decisiones) significa que su IA aún no ha respondido a los hallazgos.
- **Took** (duración) es el tiempo que necesitaron los revisores. Cuando los hallazgos tienen respuesta aparece un segundo tiempo: cuánto se tardó en responderlos.
- **Cost** (coste) muestra el coste de la entrada, el de la salida y el de las dos juntas. `~` es una estimación según una lista de precios, y `+` significa que es más, porque falta conocer algún precio.

![opened] Una revisión abierta: dos revisores, un hallazgo aceptado y uno rechazado

**Conversations** (conversaciones) muestra sus chats con otros modelos, una fila por cada turno.

**Consultations** (consultas) muestra cada vez que su IA pidió consejo a otro modelo: porque estaba atascada o porque un paso de su trabajo lo necesita. Una tabla por trabajo dice qué paso tiene ya su consejo y dónde no respondió nadie. La lista de debajo muestra quién preguntó a quién, el problema, el consejo y el coste. Pulse **record…** (anotar) para escribir cómo terminó, si su IA no lo hizo. El artículo sobre cons explica cada palabra de la tabla.

**Questions** (preguntas) muestra las preguntas de su IA que se hicieron primero a otros modelos, y qué pasó después. Pulse el número de modelos en una fila para ver cada respuesta.

**Gates** (controles) muestra los dibujos de diseño y de arquitectura sobre los que se eligió: qué variante, cuándo y quién. También están allí las pruebas manuales que usted respondió, una fila para cada trabajo. Pulse el título de una fila para ver más.

**What each AI has used** (lo que ha usado cada IA) muestra tokens, dinero y tiempo. Tiene su propio artículo.

**What it keeps missing** (lo que pasa por alto una y otra vez) cuenta los hallazgos que su IA aceptó, por tipo, por rol y por proveedor. Un proveedor es una fila de sus modelos, como codex. Un hallazgo aceptado es algo que su IA no vio por sí misma. Debajo están los hallazgos que se rechazaron y después volvieron a aparecer. Úselo para mejorar las instrucciones de su proyecto.

![missing] Lo que la IA pasa por alto, contado durante un mes

**Conversations**, **Consultations**, **What each AI has used** y **What it keeps missing** tienen botones para el periodo, de **Today** (hoy) a **Year** (año). Se abren en el día de hoy.

**Para exportar rondas,** pulse **Export** (exportar) al final de una fila. Para varias filas, márquelas y pulse **Export selected…** (exportar las seleccionadas). La casilla de la cabecera de la tabla marca todas las filas que cumplen los filtros. Las marcas se conservan cuando cambia un filtro. **Clear selection** (quitar la selección) las borra. Obtiene un archivo CSV con una línea por cada hallazgo, para un programa como Excel.

**Las bases de datos.** En **Rounds**, **Consultations**, **Questions** y **What it keeps missing** hay una tarjeta por cada base de datos de rondas: esta ventana, el otro lado de este PC (Windows o WSL) y los servidores que están abiertos en sus terminales. Pulse una tarjeta para ver sus rondas. A un servidor solo se le pregunta cuando pulsa su tarjeta. Solo se puede cambiar la base de datos de esta ventana. Las demás están marcadas como **read only** (solo lectura).

![databases] Tres bases de datos. Se muestra la que tiene la marca

**Team server** es para el administrador de un Team server. Muestra cuánto usó cada persona del equipo: una tarjeta por persona, una tarjeta por proveedor, las revisiones, cuánto se ha gastado de un plan y las ejecuciones de los últimos 30 días. Elija **Today** (hoy), **Week** (semana), **Month** (mes) o **Year** (año), busque a una persona y pulse **Refresh** (actualizar) para preguntar de nuevo. Las demás personas no ven esta pestaña.

![team] La parte superior de la pestaña Team server, tal como la ve un administrador

## whatCanGoWrong

- **La tabla está vacía.** Se abre en el día de hoy. Pulse **All dates**.
- **Su IA dice que está revisando, pero aquí no hay ninguna ronda en marcha.** Puede que escriba en otra base de datos. Mire las tarjetas encima de la tabla y pulse la otra.
- **«Claude Code does not use this folder.» (Claude Code no usa esta carpeta).** Esta ventana lee una carpeta antigua. Pulse **Where the data is…** (dónde están los datos) y después **Use one folder…** (usar una sola carpeta) en la tabla que se abre.
- **Una ronda dice interrupted (interrumpida).** El servidor se detuvo mientras la ronda estaba en marcha. Pídale a su IA que repita la revisión.
- **Una ronda dice «skipped — did not block» (omitida, no bloqueó).** No se hizo ninguna revisión, y el trabajo siguió. Abra la fila para leer por qué.
- **No se puede pulsar una tarjeta.** El otro lado no está en marcha, su servidor es demasiado antiguo o esta ventana no puede acceder a él. La tarjeta indica el motivo, y su texto emergente dice qué hacer.
- **La exportación no escribió nada.** No se pudo leer ninguno de los hallazgos. El mensaje indica las rondas. Abra una e inténtelo de nuevo. Si solo fallan algunas rondas, el archivo se escribe y dice `failed` en ellas.
