<!-- en: 04cc8e9c9ef0 -->
<!-- words: puerta, puertas, control, gate, veredicto, ronda, rondas, umbral, límite de hallazgos, hallazgos, proceed, revise, good enough, not reviewed, revisión del plan, revisión del código, rechazar -->
# El control: rondas, veredictos y umbrales

## whatItIs

El control («gate») es el punto donde modelos de otras empresas comprueban el trabajo de su IA. Mira el plan antes de que empiece el trabajo, y el código antes de que usted lo reciba.

Cada comprobación es una ronda. En una ronda, todos los revisores elegidos leen el mismo material, varios al mismo tiempo. Cada uno responde con una lista de hallazgos. Después su IA responde a cada hallazgo: lo acepta, o lo rechaza con un motivo.

Cada ronda termina con un veredicto:

- `proceed`: los hallazgos importantes que quedan no pasan del límite. La etapa está superada.
- `revise`: quedan demasiados hallazgos importantes. Su IA corrige los aceptados y repite la ronda.
- `good_enough`: las rondas se agotaron y todavía quedan hallazgos. El trabajo sigue. Su IA aprovecha los hallazgos correctos, rechaza los demás y debería decirle cuáles y por qué.
- `not_reviewed`: no respondió ningún revisor. El trabajo sigue, pero nadie lo comprobó. Esto nunca es un aprobado.

Estas revisiones nunca le esperan a usted. El veredicto queda en el registro. Después de `good_enough` y de `not_reviewed`, su IA tiene la instrucción de decirlo en su resumen.

## why

Su IA no juzga bien su propio plan. Un modelo de otra empresa comete otros errores, y por eso ve otros problemas.

Una revisión podría no acabar nunca, porque siempre hay un hallazgo más. Por eso usted fija dos números antes de empezar: cuántas rondas tiene un rol y cuántos hallazgos son todavía aceptables.

## setup

El control funciona sin ningún ajuste en cuanto hay un modelo marcado para revisiones. Para cambiar los números, abra **Settings**, después **Reviews** y después **Stages** (etapas). Cada etapa tiene un recuadro para cada uno de sus roles. Un rol es una pregunta a los revisores, como Architecture (arquitectura) o Security & reliability (seguridad y fiabilidad).

![stages] La etapa del código en la pestaña Stages. Cada rol tiene sus dos números

- **Rounds** (rondas): cuántas rondas tiene este rol, de 1 a 6. Si no cambia nada es 1, y 2 para la revisión de una funcionalidad.
- **Passes at or under** (se supera con este número de hallazgos o menos): cuántos hallazgos importantes de este rol pueden quedar. Si no cambia nada es 6 para el plan y 5 para todos los demás roles. Con 0, el rol solo se supera cuando no queda nada importante.
- **What a reviewer gets** (qué recibe un revisor) es para las rondas sobre código y pruebas: **Fast — diffs only** (rápido, solo los cambios) envía el cambio, el plan y las reglas del proyecto. **Full — with the code** (completo, con el código) da además, a un revisor que funciona como herramienta de línea de comandos, una copia de solo lectura de los archivos que están en un commit.

Para desactivar un rol, abra **Reviews**, después **Roles & prompts**, y quite su marca **Active** (activo). A un rol desactivado no se le pregunta, y no cuenta. Sus números se conservan. El último rol activo de una etapa no se puede desactivar, porque la etapa no tendría ningún revisor.

En la pestaña **The gate** hay una lista llamada **When the rounds run out** (cuando se agotan las rondas). Por ahora no tiene ningún efecto. El coai-mcp actual no la lee. Elija lo que elija allí, el control se comporta como dice este artículo.

![when-rounds-run-out] La pestaña The gate. La primera lista no tiene efecto; el segundo campo indica de dónde vienen las reglas compartidas de su equipo

## usage

Usted no pulsa nada. Su IA llama al control por sí misma cuando se lo indican sus instrucciones. El orden es siempre el mismo:

- Escribe un plan y llama a `review_plan`. El plan debe decir, en dos líneas, si el trabajo cambia la pantalla y si cambia la estructura. Un plan sin estas líneas se rechaza.
- Responde a cada hallazgo con `resolve`. Un rechazo sin motivo no se admite. Aunque no haya ningún hallazgo, la etapa solo termina con esta llamada.
- Si el plan cambia lo que ven las personas, o cómo encajan entre sí las partes del producto, su IA dibuja dos o tres variantes y usted elige una. Vea el artículo sobre los controles de diseño y de arquitectura.
- Hace el trabajo, hace commit y llama a `review_code`. Solo se leen los cambios que están en un commit. La llamada se rechaza mientras la etapa del plan siga abierta.
- Responde de nuevo a los hallazgos. Con `revise`, corrige el código, hace commit y llama a `review_code` una vez más.

Cómo se cuentan los hallazgos:

- Solo cuentan los hallazgos marcados como blocking (bloqueante) o major (importante). Los marcados como minor (menor) o nit (pequeño detalle) nunca detienen una etapa.
- Un mismo problema señalado por dos revisores cuenta una vez.
- Un hallazgo cuenta para el rol que lo encontró. Una etapa se supera cuando ningún rol pasa de su propio número.
- Un hallazgo que se rechazó con un motivo no vuelve a contar, salvo que un revisor traiga un argumento nuevo.

Puede leer cada ronda, sus hallazgos y las respuestas en **Show review rounds** (mostrar las rondas de revisión).

## whatCanGoWrong

- **Se rechaza `review_code`.** La respuesta dice por qué. Lo más habitual es que falte responder a los hallazgos de la última ronda, que todavía no se haya elegido una variante, que el cambio no esté en un commit o que el texto sobre el propósito sea demasiado corto.
- **El veredicto es `not_reviewed`.** No respondió ningún modelo. Mire la ronda en el registro: muestra cada revisor y por qué falló. Una causa habitual es un inicio de sesión caducado: vuelva a iniciar sesión. La ronda siguiente vuelve a usar el modelo. Para que se compruebe otra vez el mismo código, pídale a su IA que llame a `review_code` con `again: true`. Si se trata de un plan, pídale que abra una sesión nueva en una rama nueva.
- **Todas las revisiones terminan con `good_enough`.** Con una sola ronda no hay segundo intento. Dele al rol una ronda más, o un número mayor en **Passes at or under**. Pídale también a su IA que rechace los hallazgos incorrectos en la primera ronda. Si lo acepta todo, el plan o el código cambia cada vez y aparecen hallazgos nuevos.
- **No se leyó el código añadido después de la última ronda.** Cuando la etapa está terminada, su IA puede hacer commit del código nuevo y llamar a `review_code` con `again: true`.
- **No se ejecutó el rol Conventions (convenciones).** Se omite cuando el repositorio no tiene reglas escritas y tampoco se pueden leer las reglas compartidas de su equipo.
