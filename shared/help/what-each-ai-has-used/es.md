<!-- en: 1a3d24129e49 -->
<!-- words: coste, costo, dinero, tokens, precio, gasto, suscripción, plan, uso, consumo, dólares, presupuesto, tiempo, what each AI has used -->
# What each AI has used: lo que ha usado cada IA

## whatItIs

Esta pestaña del registro muestra cuántos tokens, cuánto dinero y cuánto tiempo usaron sus modelos. Cuenta las revisiones, las consultas, las preguntas y los chats.

## why

Cada revisión cuesta algo. Aquí ve qué modelo es caro, cuál falla a menudo y si un segundo revisor vale lo que cuesta.

## setup

No tiene que configurar nada. coai cuenta los tokens automáticamente. Para calcular el coste, coai usa la lista de precios pública de cada modelo.

Puede escribir sus propios números:

- **El precio de un modelo.** Abra **Settings**, después **Models**, y abra **Price** (precio) en la tarjeta del modelo. Su precio se usa para las estimaciones de esta tarjeta, en lugar del precio público.
- **El precio de una suscripción en un Team server.** Abra **Settings**, **Setup**, **Team servers**, y busque **Subscription prices** (precios de las suscripciones). Escriba cuánto cuesta el plan al mes y pulse **Save price** (guardar el precio). Solo se usa en la pestaña **Team server** del registro, para mostrar qué parte del plan consume una ronda. `0` quita el precio.

## usage

Abra **Show review rounds** (mostrar las rondas de revisión) y pulse la pestaña **What each AI has used**.

![usage] Las tarjetas de dos revisores y de un modelo de chat, con los datos de una semana

- **Today** (hoy) empieza a medianoche. **Week** (semana), **Month** (mes) y **Year** (año) son los últimos 7, 30 y 365 días.
- **Reviewers** (revisores) tiene una tarjeta por cada fila de proveedor de **Models**, como codex: tokens de entrada y de salida, dinero, ejecuciones, ejecuciones fallidas y tiempo. También incluye las consultas y las preguntas.
- **Chat** tiene una tarjeta por cada modelo con el que habló. No muestra el tiempo, y usa siempre el precio público.
- La última línea suma las dos cosas.

El dinero se lee así:

- `$2.79` es el coste que comunicó la herramienta del modelo.
- `~$7.14` es una estimación según una lista de precios.
- `$2.79 + ~$7.14` son las dos cosas: una parte comunicada y una parte estimada.
- `≥` significa como mínimo esta cantidad. En una parte de las ejecuciones no se conoce el precio o el número de tokens.
- Un guion significa que no se pudo calcular ningún coste.

Con una suscripción no paga estas cantidades. Muestran lo que cuesta el mismo trabajo según la lista de precios.

Encima de las tarjetas está el bloque **Rounds** (rondas). Muestra para cada proveedor y, debajo, para cada uno de sus modelos, en cuántas rondas participó en las últimas **5 h**, en las últimas **24 h** y en los últimos **7 d**. Los tokens, el dinero y el coste de una ronda son de los últimos 7 días. Los botones del periodo no cambian este bloque.

![rounds] El bloque Rounds, con los modelos debajo de su proveedor. Desplácelo hacia la derecha para ver los tokens y el dinero

Para quitar una tarjeta del gráfico, pulse ✕ en ella. Los registros se quedan en el disco. La tarjeta vuelve cuando el mismo proveedor trabaja otra vez. El bloque **Rounds** no cambia.

## whatCanGoWrong

- **Una tarjeta muestra un guion en lugar de dinero.** El precio no está en ninguna lista pública, o las ejecuciones terminaron sin un recuento de tokens. En el primer caso, escriba el precio en la tarjeta del modelo, en **Models**.
- **Claude muestra una cantidad sin `~`, y Codex no.** Claude comunica lo que costó una ejecución. Codex solo comunica tokens, así que su coste es una estimación.
- **La estimación es más alta que su factura.** Usted tiene una suscripción o un contrato más barato. Si paga por tokens, escriba su propio precio.
- **«count unavailable» (recuento no disponible) en el bloque Rounds.** El servidor instalado es demasiado antiguo, o la base de datos no respondió. Actualice coai-mcp en **Settings**, **Setup**, **MCP server**.
- **Faltan los números del equipo.** Esta pestaña muestra solo lo que ha usado usted. Lo que usó todo el equipo está en la pestaña **Team server** del registro, y solo la ve un administrador del servidor.
