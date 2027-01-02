<!-- en: ac8a6d0ac3ae -->
<!-- words: mapa, mapa de las revisiones, puertas, camino, etapas, resumen, orden, a qué modelo se pregunta, cuántas veces, números, límites, plan, arquitectura, diseño, revisión del código, revisión de las pruebas, map, gates, count, cons, consask -->
# El mapa de las revisiones (puertas)

## whatItIs

El mapa es una página que muestra las revisiones de coai y el camino que sigue un trabajo a través de ellas, desde el plan hasta la publicación. Cada revisión es una parada que puede pulsar.

En el camino hay seis paradas: **Plan**, **Architecture** (arquitectura), **Design** (diseño), **Code review** (revisión del código), **Tests review** (revisión de las pruebas) y **Feature review** (revisión de la función). Al lado hay tres que pueden aparecer en cualquier momento: **cons**, **consask** y **Document** (documento).

![map] El mapa entero. Debajo del nombre de cada parada está cuántas veces se usó en 30 días

## why

La mayoría de estas revisiones ocurre sin usted, así que no ve cuáles hay. El mapa muestra cuándo llega cada una, a cuál de sus modelos pregunta, qué viene después de la respuesta y cuántas veces se hizo de verdad.

## setup

No hay nada que configurar. Los números vienen de `coai-mcp`, así que tiene que estar instalado. Sin él, el mapa se ve sin números.

## usage

Pase el puntero por la barra lateral de coai y pulse en la línea de su título el icono **Map of the gates** (mapa de las revisiones). O ejecute **ConnectOtherAIs: Map of the gates** desde la paleta de comandos.

**Lea el mapa de arriba abajo.** Las líneas dicen cómo sigue el trabajo:

- Una línea verde va adelante: la revisión está superada o se eligió una variante.
- Una línea gris va adelante sin aprobación: se acabaron las rondas o nadie respondió.
- Una línea naranja va atrás: algo se corrige y se mira otra vez.
- Una línea discontinua pasa de largo por una parada que este trabajo no necesita, por ejemplo cuando las pantallas no cambian.

En las paradas **Architecture** y **Design** puede haber una de dos palabras. **you** (usted) significa que la parada espera su elección. **models** (modelos) significa que eligen los modelos.

**Pulse una parada,** y su tarjeta se abre junto al mapa. En una ventana estrecha se abre debajo.

![card] La tarjeta de la revisión del código: a quién se pregunta, los pasos, adónde lleva cada respuesta y los límites

- La primera línea dice cuándo llega la revisión.
- **Who is asked** (a quién se pregunta) nombra los modelos que sus ajustes eligen ahora para ella, y los roles si hay varios. Si el nombre de un modelo está tachado, el modelo está activado, pero aquí nunca se le pregunta, porque está en un Team server (servidor de equipo).
- **What they see** (qué ven) y **Step by step** (paso a paso) dicen qué reciben los modelos y qué ocurre.
- **What comes next** (qué viene después) tiene una línea para cada final posible. Una palabra como `good_enough` es la misma que usa el registro.
- **Limits** (límites) muestra cuántas rondas, respuestas o preguntas permiten ahora sus ajustes.
- **Use** (uso) dice cuántas veces se hizo la revisión en los últimos 30 días, cuándo fue la última y cuántas veces se omitió.

**Settings** (ajustes), en la tarjeta, abre el lugar donde se configura esta revisión. **Show in the log** (mostrar en el registro) abre **Show review rounds** en la pestaña de esta revisión, con la misma base de datos y con todas las fechas.

**La línea sobre el mapa** nombra la base de datos que se contó. Si **Show review rounds** está abierta, es la que ve allí. Si no, es la base de datos de este PC que se usó la última. **Count again** (contar de nuevo) vuelve a contar.

La lista con el nombre de un idioma cambia el idioma del mapa. La ayuda cambia con él.

Si cambia un ajuste mientras el mapa está abierto, la tarjeta también cambia.

## whatCanGoWrong

- **No hay números.** La línea sobre el mapa dice por qué: `coai-mcp` no está instalado, es más antiguo que la página o no respondió a tiempo. Pulse **Install the new one** (instalar el nuevo) o **Count again**, lo que aparezca allí. El mapa en sí funciona.
- **Una parada dice “not tracked in this database” (no se cuenta en esta base).** Un `coai-mcp` más antiguo creó esta base de datos y no anotaba esta revisión. No significa que nunca se haya hecho.
- **Faltan los números de un servidor.** El mapa nunca cuenta un servidor. Si en **Show review rounds** hay un servidor abierto, el mapa cuenta la base de datos de esta ventana.
- **“Nobody is switched on for this.” (no hay nadie activado para esto).** Ningún modelo está marcado para este trabajo. Abra **Settings**, después **Models** (modelos), y marque uno.
- **“This check is switched off in the settings.” (esta revisión está desactivada en los ajustes).** Pulse **Settings** en la tarjeta para ver su interruptor o sus roles.
- **Las pruebas manuales no están en el mapa.** Vienen después de la revisión de las pruebas y tienen su propio artículo.
