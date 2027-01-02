<!-- en: 9b4b79d382c1 -->
<!-- words: rol, tarea, trabajo, job, start_role, role_status, role_cancel, roles, coder, scout, judge, ba, orchestrator, important, modelo, modelo de reserva, subagente, ayudante, COAI_ROLES_MODELS, segundo plano -->
# Tareas de rol: otros modelos que hacen una parte del trabajo

## whatItIs

Una tarea de rol es un trabajo concreto que su IA encarga a otro modelo: encontrar algo en el código, valorar un plan o escribir una historia. La tarea se hace en segundo plano, y su IA recibe el resultado.

Una tarea continúa aunque se cierre su IA o VS Code. Estos son los roles:

- **scout** (explorador) averigua cosas. Lee el código y responde con el archivo y la línea, y coai comprueba que esa línea está realmente ahí.
- **judge** (juez) decide o revisa una cuestión: aprueba, pide cambios o rechaza, con los motivos.
- **coder** (programador) escribe una historia de un plan de trabajo, en una rama propia. coai ejecuta las pruebas de su proyecto y hace el commit. El coder nunca lo hace.
- **ba** (analista) planifica: escribe las historias de una épica que todavía no tiene ninguna.

El scout y el judge solo leen.

## why

El modelo con el que usted habla suele ser el más caro, y no tiene por qué hacerlo todo él mismo. Un modelo pequeño puede buscar, uno potente puede juzgar, y su conversación principal se mantiene corta.

## setup

Cada rol tiene una lista de modelos. Se pregunta al primero y, si se detiene, coai prueba con el siguiente. Las listas ya vienen rellenas cuando Claude Code es su IA principal. Con Codex o Antigravity están vacías, y las rellena usted. Para ver las listas, abra Settings, pestaña **Setup**, y elija **Role models** (modelos por rol).

![table] La tabla de Settings › Setup › Role models, con un modelo de Codex marcado también. Cada línea es un rol y sus modelos, en el orden en que coai los prueba.

- **orchestrator** (coordinador) responde a los hallazgos de los revisores durante la ejecución de un plan, cuando nadie más lo hace.
- **important** (importante) es la lista para el judge, y para las historias que tratan de seguridad o son las más difíciles.
- Para las demás historias, la línea **Coder by task complexity** (coder según la complejidad), debajo de la tabla, dice a qué modelo se pregunta primero.

Debajo de la tabla, la página muestra los ayudantes que tienen los propios Claude Code, Codex y Antigravity. Esos se cambian en cada aplicación, no en coai.

**Para cambiar una lista**, defina la variable de entorno `COAI_ROLES_MODELS` en su cuenta de usuario y después vuelva a iniciar VS Code y su IA. Solo tiene que indicar los roles que quiere cambiar. Por ejemplo, un scout que siempre sea Haiku:

`COAI_ROLES_MODELS={"scout":[{"vendor":"claude","model":"haiku"}]}`

**Las tareas con Claude necesitan una clave propia.** No usan su inicio de sesión, salvo que usted lo permita. Vea «Toolchains». El coder solo funciona en Linux y en WSL, y allí necesita `systemd`.

## usage

Pídaselo a su IA con sus propias palabras. Ella usa estas herramientas de coai:

- `start_role` inicia una tarea: «Pregunta a un scout de coai dónde se calcula el total del carrito».
- `role_status` dice cómo va una tarea, qué modelo trabaja en ella y el resultado.
- `role_cancel` detiene una tarea.
- `roles` le dice a su IA qué modelos tiene para cada rol.

Puede pedir un modelo concreto: «Usa Haiku para eso». Un judge solo acepta un modelo de la lista **important**.

Una tarea puede durar 30 minutos, y un coder 60, salvo que usted pida otro tiempo, hasta 24 horas. Puede haber tres tareas a la vez; en WSL, dos. Los coders tienen un límite propio, que depende del equipo.

Un coder necesita una historia de un plan de trabajo, el archivo `story.yaml`. A un scout o a un judge le basta una pregunta. No cambie archivos del proyecto mientras trabaja un scout, un judge o un ba: la tarea se detendría.

El resultado de un coder es la rama `coder/<ID of the job>`, es decir, con el ID de la tarea. No se fusiona ni se sube nada. Pídale a su IA que mande la rama a coai para revisarla, y fusiónela cuando esté conforme. Para esa revisión, el plan debe haberse aprobado antes de que empezara el coder.

## whatCanGoWrong

**«the claude key pool of this device is empty» (el conjunto de claves de Claude de este equipo está vacío).** Añada una clave, vea «Toolchains».

**La tarea se rechaza porque hay demasiadas en marcha.** El mensaje dice cuáles son. Espere a que termine una, o pídale a su IA que detenga una.

**Respondió otro modelo.** El primero había llegado a su límite, se negó o se detuvo. coai le avisa del cambio. `role_status` muestra todos los modelos a los que se preguntó.

**Un coder termina con `not-green`.** Las pruebas siguen fallando después de que el coder intentara corregir su trabajo, tres veces como máximo, salvo que usted haya cambiado ese número. Lo que hizo está en su rama. Mírelo, o haga la historia más pequeña.

**Un coder termina con `not-configured`.** coai no sabe cómo probar su proyecto. Vea «Toolchains».

**El estado es `lost`.** La tarea se detuvo sin resultado, por ejemplo porque se apagó el equipo. Iníciela de nuevo.

**«Not used (the default stands)» (no se usa; se aplica el valor predeterminado) encima de la tabla.** Uno de sus ajustes de los roles tiene un error, por ejemplo `COAI_ROLES_MODELS`. La frase dice dónde, y coai usa en su lugar su propia lista.
