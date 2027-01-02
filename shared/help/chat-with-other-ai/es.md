<!-- en: ca56a85a5462 -->
<!-- words: explicar, preguntar, segunda opinión, otro modelo, chat, traducir, selección, pregunta, respuesta, gemini, codex, claude, captura de pantalla, prompt, preset, idioma, agent mode, modo agente, enviar, portapapeles -->
# Chat con otra IA: pregunte a un segundo modelo sobre un texto

## whatItIs

Seleccione un texto en la respuesta de Claude Code, pulse `Ctrl+Alt+A`, y otro modelo se lo explica en una pestaña de VS Code. Allí puede seguir preguntando.

![chat] Un chat. El texto que seleccionó está arriba. Sus preguntas están a la derecha.

También funciona con un archivo en el editor, con texto de un terminal y con la pregunta que Claude Code le está haciendo.

## why

Una respuesta larga no siempre es clara. El modelo que la escribió la explicaría con las mismas palabras. Otro modelo la lee por primera vez, en su idioma, y usted no tiene que copiar el texto en un navegador.

## setup

En **Models**, dentro de Settings, marque **chat** en al menos un modelo. Un chat puede usar Claude, Codex o Antigravity. En un modelo de un Team server no se puede marcar. Un modelo así solo responde si era su modelo de chat antes de que Settings tuviera la pestaña **Models**.

Lo demás está en Settings, pestaña **Chat**. Allí todo se guarda mientras escribe.

![settings] La pestaña Chat de Settings.

- **Which model a chat opens on** (con qué modelo se abre un chat): elija uno. El texto de su cuadro **Opens with** aparece ya escrito en cada chat nuevo con ese modelo.
- **What to ask about the selection** (qué preguntar sobre la selección): cuál de sus prompts guardados acompaña al texto.
- **Answer in** (responder en): el idioma de las respuestas. Es el inglés hasta que lo cambie.
- **Who presses send** (quién envía): si la pregunta sale enseguida o espera a que pulse Enter. De entrada, el atajo de teclado la envía enseguida.
- **Prompt presets**: sus prompts guardados. **Add a prompt** crea uno nuevo. El marcado como **main** (principal) se usa cuando no se elige otro.

**ConnectOtherAIs: Edit chat presets**, en la paleta de comandos, abre la misma pestaña.

## usage

**Desde Claude Code o un archivo.** Seleccione el texto y pulse `Ctrl+Alt+A`, o haga clic con el botón derecho:

- **CoAI: default** envía el texto enseguida al modelo que eligió en Settings.
- **CoAI: choose** (elegir) pone el texto en el chat y espera. Cambie el modelo o el prompt y pulse Enter.

En el panel de Claude Code, copie el texto antes de usar el botón derecho. En un archivo, si no selecciona nada, coai toma el archivo entero. Si es largo, pregunta antes.

**Desde un terminal.** Copie el texto y pulse **Ask other AI** (preguntar a otra IA) en la barra de título del panel de terminales, o `Ctrl+Alt+A`.

**Una pregunta que le hace Claude.** Haga clic con el botón derecho en el panel de Claude Code:

- **CoAI: take the question** (tomar la pregunta) pone la pregunta, con todas sus opciones, en el chat.
- **CoAI: add the question** (añadir la pregunta) la pone debajo de lo que ya había escrito allí.

Las dos esperan a que pulse Enter.

Un terminal con un nombre como `Creds: <host> / <session>` tiene las mismas dos opciones en el menú **…** del panel de terminales. Leen la sesión de ese host por ssh. La primera vez, coai le pide permiso: concédalo y vuelva a pulsar la opción.

**En el chat:**

- Enter envía, Shift+Enter empieza una línea nueva. Puede pegar una captura de pantalla.
- Puede hacer la pregunta siguiente mientras llega una respuesta. Esa pregunta espera en una lista, y **✕** la retira. **Stop** detiene la respuesta en curso.
- Cambie de modelo cuando quiera: la conversación se conserva. Para hacerle al nuevo su última pregunta, deje el cuadro vacío y pulse **Re-ask** (volver a preguntar).
- **Copy answer** copia la respuesta entera. **Copy block** copia uno de sus bloques. Si pide un prompt para pegarlo en Claude, dígale al modelo que lo ponga en un bloque de código con la etiqueta `reply`. El botón del bloque dirá entonces **Copy the reply prompt**.
- **Carry nothing above** (no incluir nada de lo anterior), en la última respuesta, traza una línea. Otro modelo, o un Team server, solo recibe lo que viene después de ella.
- **Asked** (lo que preguntó) muestra lo que usted escribió en la sesión de Claude de la que salió el chat.
- **New chat** empieza una conversación vacía en la misma pestaña. La anterior se conserva.
- **Agent mode — full access** (modo agente, acceso total) permite al modelo leer y cambiar cualquier archivo y ejecutar cualquier comando en este equipo sin preguntar. Déjelo desactivado si solo quiere una explicación. coai pregunta antes de activarlo. No existe en un chat que viene de un terminal, con un modelo de un Team server ni en una ventana sin carpeta.

El chat muestra lo que ha costado la conversación hasta ahora. Un `~` indica que es una estimación.

## whatCanGoWrong

**«copying the selection needs Windows» (copiar la selección requiere Windows).** El atajo solo puede copiar una selección del panel de Claude Code en Windows, o en una ventana de WSL de Windows. En otros sistemas, copie usted el texto y use el botón derecho.

**`Ctrl+Alt+A` no hace nada en un terminal.** Su propio ajuste `terminal.integrated.commandsToSkipShell` impide que el atajo funcione. Añada `coai.askFromTerminal` a esa lista. Si es uno de sus ajustes de usuario, coai se ofrece a hacerlo.

**No se tomó la pregunta.** Ya está respondida, o dos sesiones de esta carpeta esperan una respuesta. El mensaje indica el motivo.

**Ningún modelo puede responder.** Marque **chat** en un modelo de la pestaña **Models**, y compruebe que su propio programa tiene la sesión iniciada.

**Un chat con un Team server se detiene después de tres preguntas.** Un modelo así no recuerda nada, así que cada vez se envía la conversación entera. Pulse **Start a new conversation** (empezar otra conversación), o elija un modelo de su propio equipo.

**Se rechaza una imagen.** Codex y los Team servers todavía no aceptan imágenes aquí. Elija Claude o Antigravity.

**Una respuesta falló.** El recuadro rojo dice por qué. Pulse **Try again** (intentar de nuevo).
