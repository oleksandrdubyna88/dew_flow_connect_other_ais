<!-- en: f684b3bece00 -->
# La puerta: rondas, el umbral y qué pasa cuando se agotan

## whatItIs

Tres ajustes que deciden cuándo termina una revisión. **Rounds**, en el recuadro de cada rol, es cuántos intentos tiene ese ROL. **Passes at or under**, a su lado, es cuántos hallazgos bloqueantes de ese rol son aceptables. **When the rounds run out**, en **Reviews › The gate**, es qué pasa si nunca llega ahí.

## why

Sin límite, un bucle de revisión no termina nunca: siempre hay un hallazgo más. El umbral dice con un número qué es «suficiente» antes de que empiece la discusión.

## setup

CADA rol tiene sus propias rondas y su propio umbral, que se ajustan en el recuadro de ese rol en **Reviews › Stages**: la arquitectura puede merecer dos pasadas con lentes distintas y el rendimiento una, y un presupuesto compartido hace que el rol más barato pague por el más caro. Cada rol de código tiene además **un solo interruptor**, su casilla **Active** en **Reviews › Roles & prompts**: sin marcar, el rol no participa en la ronda en absoluto — no se lanza ningún revisor para él, nada de lo que habría encontrado cuenta, y no le presta a la etapa ni sus rondas ni su umbral —, y su recuadro en Stages dice dónde está su interruptor. Sus números y sus prompts elegidos se conservan y vuelven sin cambios cuando lo marque de nuevo. El último no puede apagarse: una ronda sin ningún revisor nunca se resuelve. **Deal the lenses across vendors** también está en **Reviews › Stages**, en la etapa de plan: apagado, cada proveedor responde la misma pregunta y la coincidencia de dos proveedores en un hallazgo es un hecho que la puerta puede usar; encendido, cada lente se pregunta una vez, con la mitad de lanzamientos, y esa coincidencia desaparece. Su gemelo en la etapa de código es **Deal the roles across vendors**: encendido, cada rol de código se le pregunta a un proveedor en lugar de a todos, al mismo precio en coincidencia. Por omisión: una ronda para cada rol — dos para la revisión de la funcionalidad, cuya segunda ronda solo corre tras un fallo de revisor, un hallazgo bloqueante o que usted la pida —, un umbral de seis para el plan y de cinco para cada rol de código, de documento y de funcionalidad, reparto apagado y *Auto*. Al umbral solo cuentan los hallazgos **blocking** y **major**; minor y nit nunca bloquean.

Un hallazgo levantado por dos proveedores cuenta UNA vez. Un hallazgo que usted rechazó con motivo no vuelve a contar hasta que un revisor lo levante con un argumento realmente nuevo.

## usage

*Auto* (el valor por omisión) es la opción que nunca detiene el trabajo: la puerta no genera ninguna retención nueva, nunca le espera y no escribe ninguna tarjeta que usted deba responder. Una ronda en la que nadie respondió sigue como `not_reviewed` — nunca como aprobada, y a la IA se le dice que indique en su resumen que la etapa NO fue revisada y por qué —, y las rondas agotadas con hallazgos aún abiertos siguen como «suficientemente bueno». La excepción es la revisión de la funcionalidad: con sus dos rondas por omisión, una PRIMERA ronda sin respuesta se repite, y solo una ronda sin respuesta en su tope sigue como `not_reviewed`. Cada caso se registra, se anota en la ronda y se muestra en el registro de rondas. Una retención que esta versión impuso mientras regía *Ask a human* le toca a usted responderla. La impuesta por un build anterior que nadie ha respondido todavía se libera — cuando la puerta carga esa sesión la próxima vez (en una revisión, `resolve`, `status` o una pregunta), no en el momento en que usted cambia el ajuste; una liberación que falla la reintenta la llamada siguiente. Una retención cuyo aviso usted ya respondió, por ejemplo con *discuss*, sigue retenida y le toca a usted. Su IA aún puede hacerle una pregunta que sus consultores no pudieron resolver, o cuando no hay ningún consultor disponible; y una pregunta que declara riesgo de producción, con un motivo, le llega de inmediato en la fase de planificación o de publicación, sin consultar antes a ningún consultor. Esos son, bajo Auto, los únicos caminos hasta usted, y la IA decide hacer esas preguntas. *Ask a human* es la manera de mantener a una persona en el circuito: la puerta se detiene y pone la decisión delante de usted. *Continue, and say so* sigue y dice en voz alta que quedan hallazgos — y no toca ninguno, que es exactamente cómo una puerta se vuelve decoración. *Good enough — take what’s true and move on* es la intermedia: la IA lee los hallazgos abiertos, aplica los que son verdaderos y útiles, rechaza el resto con motivos y sigue. *Climb the ladder* escala — más esfuerzo del revisor, luego un modelo revisor más fuerte, luego un árbitro más fuerte — y da a la etapa un juego nuevo de rondas cada vez.

## whatCanGoWrong

Para un rol con umbral de cero, incluso un solo hallazgo **blocking** o **major** lo supera (minor y nit nunca cuentan); una etapa pasa cuando cada rol está en su propio umbral o por debajo.

Las rondas son por ROL: cada rol recibe su propia cuenta completa, y un hallazgo cuenta contra el umbral del rol que lo levantó, así que un rol ruidoso no puede gastarse la tolerancia de otro. Una etapa pasa cuando cada rol está en su propio número o por debajo.

**Un valor del espacio de trabajo gana a su propia elección.** Un `coai.onExhausted` en el `.vscode/settings.json` de un espacio de trabajo (o en el archivo `.code-workspace` de un espacio de trabajo multirraíz) gana a la elección que hizo en sus ajustes de usuario — salvo que este lado tenga un valor propio, que gana a ambos. La extensión nunca cambia el valor de un espacio de trabajo, y **Reviews › The gate** lo nombra siempre que sea el valor vigente, también con Auto.

**Un coai-mcp anterior a 0.66.0 no conoce Auto.** El panel envía entonces *Good enough*, que todavía pregunta a una persona cuando nadie respondió, y **Reviews › The gate** dice que el servidor «predates Auto» (es anterior a Auto).

**Un `COAI_ON_EXHAUSTED` en el bloque `env` de su cliente MCP gana al panel.** Las notas de arranque del servidor lo nombran cuando no es `auto`.

Un valor elegido antes de esta versión se restablece a Auto una sola vez, con una notificación; si elige de nuevo después, se conserva, salvo en casos raros que nombra la documentación del módulo de la extensión — en esta máquina y en las otras máquinas a las que Settings Sync lleva sus ajustes. Si otro valor sigue vigente, la notificación lo nombra y dice dónde está establecido. El ajuste `coai.onExhaustedResetToAuto` deja constancia de que el restablecimiento se ejecutó: lo escribe la extensión, no usted.
