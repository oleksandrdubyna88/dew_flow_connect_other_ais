<!-- en: 2e1b016889a2 -->
<!-- words: mcp, herramientas, tools, prompts, protocolo, open, resolve, veredicto, proceed, revise, not_reviewed, good_enough, status, providers, help, orden, puerta, control, gate, hallazgo, aceptar, rechazar, pruebas manuales, consulta obligatoria -->
# Cómo funciona por dentro: cómo habla su IA con coai

## whatItIs

`coai-mcp` da a su IA un conjunto de herramientas. La IA las llama en un orden fijo, y coai responde con hallazgos y veredictos. Usted no llama a ninguna. Este artículo le ayuda a entender lo que su IA dice que está haciendo.

![talk] Dibujo: una IA pasa por el control del plan.

## why

coai no confía en que una IA respete el orden. Rechaza un paso equivocado. `review_code` se rechaza hasta que esté superada la etapa del plan. `review_tests` se rechaza hasta que esté superada la etapa del código. Después de cada ronda la IA debe llamar a `resolve`, también cuando no hay hallazgos. Hasta entonces nada avanza.

## setup

No hay que hacer nada. El fragmento de coai que está en su repositorio le dice a la IA el orden.

## usage

**El camino de un cambio:**

- `open` inicia la sesión de un repositorio y una rama. Un segundo `open` continúa la misma sesión.
- `review_plan` envía el plan a los revisores y trae sus hallazgos.
- `resolve` anota una respuesta para cada hallazgo: aceptado o rechazado. Un rechazo necesita un motivo.
- Si el veredicto lo pide, la IA corrige el plan y lo envía otra vez.
- `review_code` hace lo mismo con el código, y `review_tests` con las pruebas. Las dos leen solo lo que está en un commit de la rama.
- Si algo solo puede comprobarlo usted, `show_manual_tests` se lo presenta, y `manual_test_result` lee sus respuestas.

**Preguntas por el camino.** En momentos fijos la IA tiene que preguntar antes a otro modelo con `cons`: antes de un plan, cuando el plan está escrito, antes de mostrar dibujos y antes de una ronda de pruebas manuales. Las respuestas de `open`, `status` y `resolve` indican qué pregunta toca ahora. Sin ella se rechaza el paso siguiente. Basta con preguntar: un modelo que no responde no detiene nada. Puede desactivarlo en **Settings › Cons & consask › Cons**.

**Los veredictos:**

- `proceed`: los hallazgos son lo bastante pocos o leves. Se puede seguir.
- `revise`: hay que corregir el trabajo y volver a preguntar.
- `good_enough`: a la etapa no le quedan rondas, y hay hallazgos abiertos. El trabajo sigue, y la IA debe informarle de ellos.
- `not_reviewed`: los revisores habituales no dieron respuesta. El trabajo sigue, pero nadie lo comprobó. Esto no es un aprobado.
- `skipped`: esta revisión no se hizo, y coai da el motivo.

Ningún veredicto espera a una persona. El control de diseño y el de arquitectura pueden esperar a que usted elija una variante. Las pruebas manuales anteriores a una publicación esperan sus respuestas. Lea el informe que le da su IA al final.

**Un hallazgo rechazado** no vuelve a contar en rondas posteriores, salvo que un revisor traiga un argumento nuevo.

**Otras revisiones:** `review_document` es para un documento que es el resultado del trabajo, por ejemplo una especificación. `review_feature` es para una funcionalidad terminada en su conjunto, antes de la publicación. `review_variants`, `show_variants` y `variant_choice` pertenecen al control de diseño y al de arquitectura, en este orden.

**Pruebas manuales:** `record_manual_skip` anota que el motivo por el que usted omitió una prueba está en el issue. `close_manual_tests` cierra las pruebas de un trabajo que se abandona.

**Herramientas que no cambian nada:**

- `providers` dice qué revisores están listos, y por qué alguno no lo está.
- `status` muestra en qué punto está una sesión. También enumera los hallazgos que esperan respuesta. Una IA que perdió una respuesta los encuentra allí.
- `conventions` dice dónde está la copia de sus reglas compartidas.
- `roles` muestra los modelos para las tareas que inicia el propio coai, y los límites de un plan de trabajo.
- `help` es esta ayuda, en inglés. Pregunte a su IA «¿cómo hago … en coai?» o enséñele un mensaje de error, y ella puede buscar aquí. `help` funciona sin conexión, y también cuando sus ajustes están dañados.

**Consejos:** `cons` pregunta a otro modelo, en los momentos fijos y cuando la IA está atascada, y `cons_close` anota cómo terminó. `consask` pregunta a varios modelos antes de que la IA le pregunte a usted.

**Trabajo que inicia el propio coai:** `validate_work`, `start_work`, `work_status` y `work_cancel` comprueban y ejecutan un plan de trabajo entero. `start_role`, `role_status` y `role_cancel` son para un solo ayudante, por ejemplo un coder (el que escribe código).

`ask_human` ya no hace nada. Solo le dice a la IA que le pregunte a usted en su propia conversación.

**Prompts.** `cons` es además un comando que puede escribir usted. En Claude Code escriba `/mcp__coai__cons` y, si quiere, su problema a continuación. `gate-draw` le dice a la IA cómo dibujar las variantes para un control.

## whatCanGoWrong

**La IA dice que `review_code` se rechazó.** Hay cuatro motivos habituales: la etapa del plan no está superada, a la última ronda le falta `resolve`, un control de diseño o de arquitectura espera una elección, o los cambios no están en un commit. Dígale que llame a `status` y que termine eso primero.

**La IA dice que falta una consulta.** Olvidó preguntar a otro modelo en un momento fijo. Dígale que llame a `status`, que indica cuál es la pregunta, y que la haga con `cons`.

**La IA lo acepta todo, y las rondas no se acaban.** Cada cambio trae texto nuevo y hallazgos nuevos. Dígale que rechace lo que sea incorrecto, con un motivo, en la primera ronda.

**La IA no ve las herramientas.** El artículo sobre la instalación del servidor explica qué hacer.
