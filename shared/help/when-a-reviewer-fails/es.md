<!-- en: 2b78b2d58552 -->
<!-- words: falló, fallo, error, tiempo agotado, timeout, límite de peticiones, rate limited, cuota, reintento, exit, not started, unparseable, cancelado, parcial, sin respuesta, reinicio de la cuota, sin sesión iniciada -->
# Cómo funciona por dentro: qué pasa cuando falla un revisor

## whatItIs

Un revisor es otro programa o un modelo en la red, así que puede fallar. En ese caso la ronda sigue con los demás y dice quién falló y por qué.

![round] Una ronda en el registro. A un revisor se le acabó el tiempo, y otro no tiene la sesión iniciada.

## why

El silencio no es un aprobado. Una ronda con dos respuestas de cuatro no debe parecer cuatro aprobados. Si no responde nadie, la ronda queda marcada como `not_reviewed`. El trabajo puede seguir, pero todos ven que nadie lo comprobó. Una revisión de funcionalidad intenta antes una ronda más.

## setup

No hay nada que configurar. Los límites que importan aquí están en dos sitios: **Reviews › Limits** y la tarjeta de cada modelo en **Models**.

## usage

Abra una ronda en **Show review rounds** (mostrar las rondas de revisión). Cada revisor tiene una línea con su estado. Su IA recibe los mismos motivos.

- **timeout** (tiempo agotado): no terminó a tiempo. Aumente el tiempo en **Reviews › Limits** o en la tarjeta, o baje el esfuerzo del modelo. Mire también el límite de la ronda: puede detener antes a un revisor.
- **rate limited** (límite de peticiones): el proveedor lo rechazó. Si hubo demasiadas peticiones en poco tiempo, coai lo intenta hasta cuatro veces más, con pausas cada vez más largas. Si la cuota se agotó, no lo intenta de nuevo.
- **exit** (código de salida) con un número: el programa terminó con un error. A continuación se indica el motivo.
- **not started** (no iniciado): falta el programa, coai se negó a iniciarlo, o la ronda terminó antes de su turno. A continuación se indica el motivo.
- **unparseable** (formato no reconocido): respondió, pero no en el formato que necesita coai. Si quedaba tiempo, coai ya le pidió una vez más el formato correcto.
- **cancelled** (cancelado): la ronda se detuvo antes de que terminara. Si fue por el límite de la ronda, suba **Round limit, minutes** o póngalo en 0.

**Si el proveedor dice cuándo vuelve su cuota**, la tarjeta del modelo muestra «quota out — resets in …» (cuota agotada, vuelve en …) hasta ese momento, o hasta que el modelo responda de nuevo.

En los errores conocidos, coai dice qué hacer, por ejemplo iniciar sesión, instalar de nuevo el programa o actualizarlo.

## whatCanGoWrong

**El motivo dice que el CLI no tiene la sesión iniciada.** Pulse `▶` en la tarjeta del modelo e inicie sesión. En Windows y en WSL hay que iniciarla por separado.

**El motivo dice que el CLI no está en el `PATH`.** Pulse `⤓` en la tarjeta para instalarlo, o escriba su ruta en **Connection**.

**El motivo dice que el CLI no conoce una opción.** Es demasiado antiguo. Pulse `⟳` en la tarjeta.

**Un revisor da «unparseable» una y otra vez.** Su respuesta suele guardarse en la carpeta `unparseable` de la carpeta de datos de coai, y el motivo indica el archivo. A menudo ayuda un modelo más potente o un cambio más pequeño.

**El motivo dice que no se puede acceder a ningún motor local.** Inicie el motor, por ejemplo Ollama. El artículo sobre un modelo en su propio equipo dice qué hacer en WSL.

**El mismo modelo falla en todas las rondas.** Pulse **✓ Check** (comprobar) en su tarjeta: le hace al modelo una pregunta real, que tiene un coste. Si no necesita el modelo, desactívelo, para que ninguna ronda lo espere.
