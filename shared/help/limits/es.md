<!-- en: 92d9de28c0ff -->
<!-- words: límite, tiempo de espera, timeout, minutos, a la vez, al mismo tiempo, en paralelo, simultáneo, por proveedor, límite de la ronda, cancelado, demasiadas peticiones, lento, tandas, limits -->
# Límites: cuántos a la vez y cuánto puede tardar cada uno

## whatItIs

**Reviews › Limits** tiene cuatro números. Dicen cuántos revisores trabajan al mismo tiempo y cuánto pueden tardar.

![limits] Los cuatro límites con sus valores predeterminados.

## why

Una ronda puede poner en marcha muchos revisores: cada modelo, por cada rol de revisión. Cuatro roles de código y dos modelos son ocho. Si los ocho empezaran a la vez, su equipo iría lento y los proveedores rechazarían algunos.

## setup

Los valores predeterminados sirven para la mayoría de las personas.

- **Reviewers at once** (revisores a la vez): 3. Cuántos trabajan al mismo tiempo, sumando todos los proveedores.
- **Per vendor** (por proveedor): 2. Cuántos de ellos pueden ser de un mismo proveedor. Así, un proveedor lento no ocupa todos los puestos.
- **Reviewer timeout, minutes** (tiempo máximo de un revisor, en minutos): 10. Pasado ese tiempo se detiene al revisor, y la ronda sigue sin él.
- **Round limit, minutes** (límite de la ronda, en minutos): 0. El límite de la ronda entera. 0 significa que lo calcula coai. La línea debajo del campo muestra cuánto es, más o menos.

coai cuenta por tandas. Ocho revisores, de tres en tres, necesitan tres tandas. Cada tanda puede durar tanto como el tiempo máximo de un revisor, así que el límite es tres veces diez minutos. Un número bajo en **Per vendor** puede aumentar las tandas. La mayoría de las rondas termina mucho antes.

Un cambio se aplica desde la ronda siguiente.

## usage

- **Suba Reviewers at once** en un equipo potente, si las rondas tardan demasiado.
- **Bájelo** si su equipo va lento durante una ronda.
- **Baje Per vendor** si un proveedor responde a menudo que hay demasiadas peticiones.
- **Suba Reviewer timeout** si a un buen modelo se le suele acabar el tiempo antes de terminar.

Un modelo puede tener su propio límite de tiempo: **Give up on one answer after, minutes** (minutos de espera por respuesta), en su tarjeta de **Models**. Se usa en lugar del tiempo máximo de un revisor. Un modelo con clave de API tiene **max review time (minutes)** (tiempo máximo de revisión), que abarca todo su trabajo en la revisión de la funcionalidad; en las demás revisiones se usa el tiempo máximo de un revisor. Si **Round limit, minutes** está en 0, el límite de la ronda se calcula con el tiempo más largo que tenga un modelo de esa ronda, normalmente hasta ocho horas. Si escribió usted un límite, súbalo también. La línea debajo del campo no cuenta ese tiempo de un modelo con clave de API, así que no le avisa.

Los modelos en su propia tarjeta gráfica siguen otra regla: cada motor, por ejemplo Ollama, recibe los revisores de uno en uno. No les quitan el puesto a los demás. Kimi también recibe los revisores de uno en uno.

## whatCanGoWrong

**El resultado dice que a un revisor se le acabó el tiempo.** La ronda da un veredicto de todos modos y dice quién faltó. Suba **Reviewer timeout, minutes**, o baje el esfuerzo del modelo. Si nadie respondió a tiempo, el veredicto es `not_reviewed`. Eso no es un aprobado.

**La línea debajo de Round limit dice «shorter than one reviewer's … min — reviewers will be cut off» (más corto que el tiempo de un revisor: habrá revisores interrumpidos).** Su número es demasiado pequeño. A los revisores que no hayan terminado se les detiene, y lo que encontraron se pierde. Vuelva a poner 0.

**Una ronda tarda muchísimo.** Abra **Show review rounds** (mostrar las rondas de revisión) para ver qué modelo es lento. Desactívelo, o dele un límite de tiempo propio.
