<!-- en: 715f4eda2c84 -->
# Bugz: los defectos que su puerta ya encontró

## whatItIs

Cada hallazgo ACEPTADO es un defecto que una persona confirmó. **Bugz** los vuelve a leer como material, no como registro: encuentra el método del que trataba, encuentra el commit que lo arregló y guarda el par. **Collect** busca; **Review bugs** es donde usted decide qué conservar.

## why

Una puerta de revisión produce algo que casi todas las herramientas tiran: pares de código que estuvo mal y luego bien, cada uno confirmado por una persona en vez de adivinado. Medido sobre una base real el 15-09-2026 — 8 687 hallazgos se estrechan a 462 utilizables en 115 historias y 15 repositorios.

**Solo se lee lo que ya está en su máquina.** Los hallazgos vienen de sus propias rondas y el código de su propio historial de git. Recolectar no envía nada a ninguna parte.

## setup

Elija un **modelo de clasificación** — solo se ofrecen motores que corren en esta máquina, y eso es una decisión, no cautela: el título y la descripción de un hallazgo son las palabras de los revisores sobre su código, y NO están anonimizadas. El anonimizador actúa después y solo sobre el código fuente. Así que ese paso las lee aquí o no las lee.

Luego pulse **Collect**. La sección muestra la ejecución mientras ocurre y, al terminar, qué hizo con cada candidato.

## usage

Una ejecución decide cada hallazgo sin procesar y anota qué decidió: **collected** con el commit que lo arregló, **skipped** con un motivo, o **failed**. Skipped es lo corriente — un lenguaje que aquí nadie analiza; un commit que ninguna rama alcanza ya; un arreglo que no está en este repositorio — y el motivo se conserva, de modo que la tasa es una medición y no un encogimiento de hombros.

La ejecución se recuerda, así que cerrar la ventana o pulsar F5 cambia lo que USTED VE y nunca lo que ocurrió. Pulse Collect más tarde y tomará los que nadie ha mirado todavía.

**Who holds a key** es la otra mitad: las claves de quienes contribuyen que su servidor de ingesta ha emitido, lo que cada una ha enviado y el botón que termina con una. Ejecute primero **Set the bugs admin key**: se guarda en el almacén de secretos del editor de esta máquina, nunca en la configuración, porque la configuración se sincroniza y una credencial de administración que le sigue a otra máquina es una de la que nadie responde.

Una clave se muestra UNA vez, al emitirse. Si cierra la ventana antes de copiarla, la pestaña se la vuelve a ofrecer la próxima vez y puede revocarla por usted: el servidor no la mostrará una segunda vez. Revocar pregunta antes y nombra la nota de la clave y el mes en que se usó por última vez, porque los identificadores son hexadecimales y se parecen entre sí.

**Send** es el último paso, y el que esta sección no podía dar en absoluto hasta ahora: sube los pares que usted conservó, por el mismo modo de una sola vez que antes se ejecutaba a mano en una terminal. Ejecute primero **Set the bugs contributor key**: una clave distinta de la de administración, guardada en el mismo sitio y por la misma razón.

Cada clave se guarda bajo el servidor de ingesta al que pertenece, así que un lado que nombra otro servidor no tiene clave hasta que usted le ponga una allí. Las claves guardadas antes de que las claves se archivaran por servidor quedan aparte y no se envían a ninguna parte: **Settle old Bugz keys** las adopta para el servidor de este lado —solo si ese servidor las emitió— o las descarta.

**Adónde van los pares** es el último botón de la sección. **Set the ingest server…** pide la dirección del servidor de ingesta de defectos; una vez fijada, el botón dice **Ingest server: <address>**, de modo que el destino está en pantalla cada vez que pulsa Send, y pulsarlo lo cambia. Una dirección vacía no envía a ninguna parte.

Un par se marca como enviado solo cuando el servidor dice que lo tiene, así que un envío interrumpido no pierde nada: pulse Send otra vez y los que llegaron se reconocen en lugar de guardarse dos veces. Mientras un envío corre, el botón lo dice, y lo sigue diciendo tras recargar, porque la ejecución queda escrita donde ambas mitades la ven.

**Review checkouts on this machine** es un comando de la paleta y la otra mitad del botón *Check out <sha> in a new window* de una fila. Enumera cada copia que ese botón ha hecho aquí — qué repositorio, qué commit, cuándo y si aún sirve —, abre cualquiera de ellas y permite devolver una.

Una eliminación se RECHAZA, con nombres, si la copia contiene algo suyo: un archivo modificado, un archivo nunca confirmado, o cualquiera de los dos dentro de un submódulo — que un status normal ve pero nunca nombra. Los archivos ignorados son el caso que nadie espera (`.env`, una configuración local): se cuentan, se muestran algunos, y solo se van si lo pide una segunda vez.

**CoAI: choose** en cada fila pone ese par en un chat — Where, Why, Fix, Complexity, Before, After y su comentario, incluido el que aún no se ha guardado — y no envía nada: el modelo y la pregunta los elige en el chat, como tras *CoAI: choose* con el clic derecho. Cada defecto tiene su propia conversación, con el nombre de su método; pulsarlo de nuevo la trae de vuelta sin tocar lo que ya había empezado a escribir allí.

**Cada línea de Before y After está numerada.** Un esqueleto cuenta desde la primera línea de su método, porque solo se guardó el método; el código real cuenta como su archivo en ese commit. El número y el +, − o ~ junto a él se dibujan, no se escriben en el código, así que una copia del código lleva solo el código.

## whatCanGoWrong

**Una ejecución interrumpida lo dice.** Cierre la ventana a mitad y la fila deja de decir que está viva; la próxima vez que alguien pregunte, queda marcada como interrumpida en lugar de parecer que sigue. Lo que ya había decidido se conserva, porque cada candidato se escribió al decidirse.

**Más de la mitad de los commits son inalcanzables, y es normal.** El squash-merge borra la rama en la que corrió una ronda — el 55,7 % de los candidatos medidos — pero los objetos sobreviven, así que el método aún se puede leer y la búsqueda aún se puede acotar con la ronda siguiente de la misma sesión.

**Un modelo que no sea local se rechaza, venga de donde venga.** El panel no ofrecerá ninguno, y el recolector lo rechaza igualmente antes de leer un solo hallazgo: una lista desplegable no es una garantía.
