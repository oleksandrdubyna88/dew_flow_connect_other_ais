<!-- en: ed44bba8e961 -->
<!-- words: start_work, work_status, work_cancel, ejecución, ejecutar, en paralelo, historias, de noche, solo, automático, planificador, rama, integración, fusionar, merge, reanudar, detener, good_enough, partial -->
# Ejecuciones: un plan entero que se construye solo

## whatItIs

Usted le da a coai un plan de trabajo terminado, y coai construye las historias una tras otra, o varias a la vez. Prueba cada una, hace que otros modelos la revisen y reúne las buenas en una rama propia.

![flow] Dibujo: el camino de cada historia en una ejecución.

Una ejecución continúa aunque usted cierre VS Code o su IA. Su IA la inicia y consulta su estado con tres herramientas: `start_work`, `work_status` y `work_cancel`.

## why

Un plan con veinte historias lleva horas, y alguien tendría que iniciar cada una. Una ejecución no necesita a nadie. Por la mañana tiene una rama que mirar y una lista de lo que no funcionó.

## setup

- **Linux o WSL**, con `systemd` 254 o posterior. Las tareas que escriben código no se inician en el propio Windows ni en macOS.
- **Un plan de trabajo** en el proyecto, guardado en git, que `validate_work` dé por válido. Vea «Planes de trabajo».
- **Un plan aprobado.** Su IA envía primero la carpeta del plan a `review_plan`. Una historia que no se revisó no empieza.
- **Modelos para las tareas**, y una clave si usan Claude. Vea «Tareas de rol» y «Toolchains».
- **Pruebas que pasan.** coai ejecuta primero las comprobaciones de su proyecto. Si fallan antes de cambiar nada, la ejecución se detiene ahí.

## usage

Pídaselo a su IA con sus propias palabras.

![talk] Dibujo: cómo se inicia una ejecución en Claude Code y cómo se pregunta por ella.

- **Iniciar**: «Construye la época 1 de este plan con `start_work` de coai». También puede ser una épica o una historia. La respuesta contiene el ID de la ejecución. Su IA lo necesita para preguntar por ella más tarde, así que guárdelo.
- **Cuántas a la vez**: diga «como máximo dos al mismo tiempo». Puede pedir una, dos o tres; en WSL nunca se ejecutan más de dos. Si no dice nada, coai decide según la capacidad del equipo. Dos historias solo se construyen a la vez si el plan marca las dos como paralelas, ninguna necesita a la otra, cambian archivos distintos y al equipo le quedan recursos.
- **Cuánto tiempo**: una ejecución puede durar 8 horas, salvo que usted indique otro tiempo, como máximo 24 horas.
- **Preguntar**: «¿Cómo va la ejecución?». La IA llama a `work_status`. Dice el estado de cada historia y por qué alguna no funcionó.
- **Detener**: «Detén la ejecución». La IA llama a `work_cancel`. Lo que ya se fusionó se queda.

**La rama.** El resultado está en la rama `work/<feature>/<epoch>`. coai no la sube al servidor de git, no crea ningún pull request y no toca la rama en la que usted trabaja. Revise el resultado y fusiónelo usted.

**Lo que encuentran los revisores.** Su IA puede responder a los hallazgos mientras la ejecución continúa. Si nadie responde durante un minuto, decide en su lugar un modelo del rol **orchestrator** (coordinador). Después de tres intentos fallidos o diez minutos, la historia sigue con sus hallazgos abiertos, y coai se lo dice.

**Continuar después de una parada.** Pídale a su IA que inicie otra vez la misma parte del plan. Las historias que ya están en la rama no se construyen por segunda vez. La ejecución nueva lee el plan y el código de su propia rama. Por eso, haga commit de una corrección en esa rama y después cambie su carpeta a otra rama.

## whatCanGoWrong

**La ejecución termina en `partial`.** Algunas historias no se fusionaron. Las que dependen de ellas también quedan fuera, y todas las demás se hacen igualmente. Pregunte el motivo de cada una, corríjalo e inicie otra vez la misma parte:

- `failed`: el código no pasó sus pruebas, o la tarea se detuvo.
- `merge-conflict`: dos historias cambiaron las mismas líneas.
- `candidate-red`: las pruebas fallan cuando la historia se junta con las demás.
- `findings-accepted`: un revisor encontró un problema real, que hay que corregir primero.
- `gate-refused`: no se pudo hacer la revisión del código.
- `blocked`: espera a una historia que no se ha fusionado.

**La ejecución se detiene enseguida con `base-red`.** Las comprobaciones de su proyecto fallan sin ningún cambio. Corríjalas primero.

**«the integration branch … is checked out» (la rama de integración está activa en una carpeta).** Una de sus carpetas tiene activa la rama de la ejecución. Cambie esa carpeta a otra rama y empiece de nuevo.

**«is not bound to an approved plan» (no está ligada a un plan aprobado).** El plan no se revisó, o se cambió después de la revisión. Pídale a su IA que envíe otra vez a revisión la carpeta del plan.

**Se acabó el tiempo.** La ejecución termina con `timeout`. Lo que ya se fusionó se queda, y puede iniciar otra vez la misma parte.

**Se apagó el equipo.** Pregunte por el estado de la ejecución. coai limpia lo que quedó a medias y muestra las historias abiertas como `interrupted`. Después inicie otra vez la misma parte.
