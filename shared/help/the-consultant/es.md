<!-- en: 65227cec0e36 -->
# El consultor: un segundo proveedor para una IA atascada

## whatItIs

Una herramienta, `cons`, que su asistente llama ÉL MISMO cuando lleva dos vueltas alrededor del mismo fallo. Entrega el problema al modelo de otro proveedor junto con esta copia de trabajo y los cambios que aún no ha confirmado, y ese modelo lee el árbol SÓLO EN LECTURA y responde con un consejo.

Nada de lo que diga se aplica. La respuesta vuelve dentro de una valla y marcada como consultiva, al asistente se le dice con todas las letras que es una opinión sobre código que el consultor no puede tocar, y la corrección se sigue escribiendo y verificando aquí. Es una conversación y no una pregunta: unos pocos turnos, para que el segundo modelo pueda decir «pruebe esto y dígame qué imprimió» — y oír la respuesta.

## why

Dos rondas de la misma corrección equivocada es lo más caro que hace un asistente, y el modelo que produjo el punto ciego es precisamente el que no puede verlo. Otro proveedor lee el mismo árbol sin ideas previas.

A mano esto significa describir el problema otra vez a una segunda IA — sin el repositorio, sin el diff y normalmente sin lo que ya se intentó —, que es por lo que la segunda respuesta es tantas veces la primera. Aquí el servidor reúne las tres partes por su cuenta: el asistente envía sólo el problema con sus propias palabras.

## setup

**Let an AI use cons** es el interruptor, en **Cons & consask › Cons**. Está encendido y no hace nada hasta que un asistente pregunta.

Debajo, un selector por cada clase de llamante — **Claude Code asks**, **Codex asks**, **Gemini asks**, **Another client asks** —, porque a quién pregunta una IA atascada depende de qué IA se ha atascado. Cada uno ofrece **The shipped pair** — Claude Code pregunta a `codex`, Codex a `claude`, Gemini y todo lo demás a `codex`, nunca a sí mismos — y cada modelo marcado **cons** en **Models**. La línea de arriba de este lugar nombra los modelos marcados, y **Change on Models** le lleva a ellos. Una marca solo ofrece un modelo: quien llama le pregunta cuando usted lo elige aquí, y mientras siga en el par de serie, la línea bajo su selector nombra los modelos marcados a los que no pregunta. Un modelo cuyo runtime no puede mantener una conversación no puede marcarse consultant — su casilla está desactivada, con el motivo —, y un modelo de Team server nunca se ofrece: una consulta nunca sale por uno. Bajo cada selector, una línea dice sobre qué se ejecuta el consultor de ese llamante, y debajo está su estado: lo que el servidor sabe de él y un **Check** de pago para este lado.

**El modelo, el esfuerzo y el prompt del consultor son los de su tarjeta**, en Models: una elección es una referencia a esa tarjeta, así que editar la tarjeta edita el consultor, y un mismo modelo puede revisar y consultar a la vez. La elección de un modelo que ya no está marcado consultant, o que ya no existe, sigue mostrándose y nombrándose hasta que usted la cambie: nunca se borra a sus espaldas. Elegir un modelo del proveedor del propio llamante está permitido, y el selector dice qué pensar de ello: solo merece la pena con un modelo más fuerte, porque el servidor ve qué proveedor pregunta y nunca su modelo.

**What the consultant is asked to do** es el cuadro para las instrucciones que recibe antes del problema. Vacío es el prompt con el que viene esta compilación: la pestaña no puede mostrarle esas palabras, porque están compiladas dentro del servidor. Lo que usted escriba se guarda como sustitución de prompt del servidor y se lee en la siguiente consulta. **Restore default** quita la sustitución, y vaciar el cuadro hace lo mismo: no existe un prompt que no diga nada.

**Vibe and Kimi homes folder**, en **Cons & consask › Cons**, es donde coai guarda los homes de **Mistral Vibe** y **Kimi Code**: una carpeta corta por ronda, pregunta o comprobación (`coai-vh`), y una por conversación (`coai-vibe` para Vibe, `coai-kimi` para Kimi). La CLI escribe allí las transcripciones de sus sesiones del código revisado, y la copia que coai hace de su repositorio queda a su lado (`coai-vibe\<id>\tree`); por eso coai deja las carpetas de debajo legibles solo para usted (y SYSTEM y Administradores) y rechaza una que otra cuenta pueda abrir. Un home de Kimi guarda además un enlace a su inicio de sesión de Kimi: coai quita primero el enlace cuando borra el home, así que su inicio de sesión nunca se borra. Vacío usa `%LOCALAPPDATA%`. Una carpeta que usted indique debe **existir** —coai nunca la crea— y ser **corta y local**: Vibe escribe 156 caracteres por debajo de su home y Windows corta una ruta en 259, así que un home más largo se rechaza antes de pagar un lanzamiento de Vibe, con una frase que lo dice; Kimi escribe rutas largas sin problema. Un recurso de red se rechaza. Tras cambiarla, el `coai-vibe`, el `coai-kimi` y el `coai-vh` de la carpeta anterior ya no se barren: bórrelos cuando no haya ninguna consulta abierta.

**Hasta tres modelos por llamador.** Bajo el selector de un llamador, **Also ask** añade otro modelo — tres como máximo, cada uno una fila marcada **cons** que ese llamador aún no consulta; **Remove** quita uno, y **Ask first** convierte uno adicional en el primero del llamador. Una sola llamada a `cons` los consulta a todos a la vez y cada uno responde en su propio bloque, así que la llamada espera al más lento y cuenta una sola vez en **Calls per session**. Un modelo que falla o se queda sin tiempo no detiene a los demás. Cada selector tiene su propio bloque de estado y su propio **Check**. Un llamador con un solo modelo no nota ningún cambio, y un coai-mcp anterior a los varios modelos consulta solo el primero (la página lo dice y el **Check** de los demás aparece desactivado).

## usage

Usted no pulsa nada. La propia descripción de la herramienta `cons` le dice al asistente cuándo recurrir a esto — el mismo fallo dos veces, o usted diciendo que sigue sin arreglarse — y llama la herramienta solo.

Tres números lo acotan. **Turns per consultation** es cuántas veces puede preguntarse una consulta, cinco por defecto, y al consultor se le DICE en cada turno cuántos quedan, para que el último responda en vez de hacer una aclaración más. **Calls per session** es cuántas llamadas de tipo stuck puede hacer una sesión del asistente en 24 horas — la primera pregunta y cada seguimiento por igual —, diez por defecto. **Close an idle consultation after, minutes** cierra el hilo que nadie retomó — se comprueba cada minuto mientras el servidor funciona; una pregunta posterior es entonces una consulta nueva con todo el presupuesto.

**En curso o terminada, cada consulta es una fila en Show review rounds**, pestaña *Consultations*: quién preguntó a quién, cuántos turnos, en qué estaba atascado, qué se aconsejó y cuánto costó. Mientras una está en curso, la franja del Claude mod también la muestra.

No puede haber ping-pong: una pregunta ya hecha en esta consulta se rechaza, en el turno que fuera, así que el siguiente turno sólo ocurre después de que su asistente haya probado algo de verdad y tenga qué contar. Lo que costó cada una está en **Show review rounds**, junto a las rondas de revisión y los chats.

**Se pide una consulta cuando el asistente está atascado.** Para ella valen **Turns per consultation** y el cierre por inactividad, y **Calls per session** acota cuántas veces. El interruptor **Let an AI use cons** la apaga: al asistente se le dice que no hay consultor. Un consultor que no se puede alcanzar nunca atasca el trabajo.

## whatCanGoWrong

**El consultor no puede escribir en su repositorio, y el servidor comprueba en lugar de fiarse.** Toma una huella del árbol antes y después, y una consulta DURANTE LA CUAL el árbol haya CAMBIADO se da por fallida y se informa, en vez de responderse: la comprobación ve que algo se movió, nunca quién lo movió, así que su propia edición mientras esperaba también la activa. Nunca borra ni revierte lo que encuentra: un archivo que usted escribió mientras esperaba es suyo, y perderlo por una comprobación de seguridad sería peor que aquello para lo que existe la comprobación.

**Un consejo es material, no una instrucción.** Llega dentro de una valla que dice qué proveedor lo escribió y que es sólo consultivo, de modo que un texto del repositorio dirigido a una IA no consigue que se le obedezca por el hecho de leerse en voz alta a la suya.

**La conversación vive en el almacén del otro proveedor**, que es lo que hace posible una repregunta, y contiene los cambios sin confirmar de este repositorio. Ese es el precio de la función y no nos corresponde borrarlo. Apague la función y la herramienta rechaza POR SU NOMBRE, de modo que al asistente se le dice que está apagada en vez de dejarlo adivinando.

**Un consultor de Kimi espera su turno.** El inicio de sesión de Kimi cambia en cada renovación, así que dos lanzamientos de Kimi con un mismo inicio de sesión nunca corren a la vez: un turno de consulta, una fila del consultor de preguntas y los revisores de Kimi de una ronda se esperan unos a otros, y la espera cuenta dentro del límite de tiempo del turno. Por eso un turno de consulta que espera detrás de una ronda de revisión de Kimi puede agotar su tiempo. La consulta queda entonces *interrupted* — así lo muestra **Show review rounds** —, igual que cualquier turno detenido, y la IA puede volver a hacer ese turno.
