<!-- en: 81548de5d564 -->
<!-- words: tmux, sesión, sesiones guardadas, saved sessions, terminal, reanudar, resume, conectar, attach, reconectar, ssh, servidor, wsl, creds, reiniciar, reinicio, continuar, conversación, espacio de trabajo, workspace, inicio, ventana vacía -->
# Sesiones guardadas: sus sesiones de Claude Code, con una sola pulsación

## whatItIs

Una lista de sus sesiones de Claude Code que funcionan en `tmux`, en este PC, en WSL o en un servidor. Con una pulsación se abre de nuevo una sesión en un terminal, incluso después de reiniciar VS Code o el PC.

La lista es la vista **Saved sessions** de la barra lateral de ConnectOtherAIs. Al principio la vista está plegada: haga clic en su título para abrirla. Agrupa las sesiones por máquina y después por el usuario de esa máquina.

![tree] Dibujo: la vista Saved sessions. La primera fila es el espacio de trabajo que se abre solo. Una sesión excluida tiene el icono gris.

Dos palabras que usa esta página:

- Una **sesión de tmux** es un terminal que vive en la propia máquina. Sigue en marcha aunque usted cierre VS Code o pierda la conexión.
- **CredsForDevs** es otra extensión de VS Code que guarda sus servidores y sus contraseñas. coai le pide que abra la conexión, y nunca ve la contraseña.

## why

Usted trabaja con varias sesiones de Claude, algunas en servidores. Después de un reinicio tendría que buscar cada máquina, conectarse y recordar qué conversación había allí. Aquí cada una es una fila con un botón.

## setup

- **Una sesión en WSL o en este PC** necesita allí `tmux` y Claude Code, y nada más.
- **Una sesión en un servidor** necesita la extensión CredsForDevs. Ejecute allí una vez **Install the MCP Server…**, desbloquee el almacén y permita a los agentes usar la entrada de ese host. El servidor necesita `tmux` y Claude Code.

**Una sesión nueva.** Pulse **+** en el título de la vista, o ejecute **New saved session...** desde la paleta de comandos.

- Elija dónde funcionará: un destino local o un host de creds.
- Para un destino local, elija **New tmux session…** (nueva sesión de tmux), o una sesión que ya esté en marcha para añadirla a la lista. Añadirla no inicia nada.
- Dé un nombre a la sesión: letras, cifras, `_` y `-`, 64 caracteres como máximo, y el primero debe ser una letra o una cifra.
- Pegue el id de una sesión de Claude anterior, o deje el cuadro vacío para empezar una nueva.

creds puede pedirle que permita la conexión. Una sesión nueva recibe su fila cuando su terminal lleva 15 segundos abierto.

**El espacio de trabajo que vuelve.** Los terminales de las sesiones locales pertenecen a un espacio de trabajo de VS Code. Después de apagar el PC, VS Code puede empezar con una ventana vacía, sin ellos. Pulse la primera fila, **When VS Code starts** (cuando se inicia VS Code), o ejecute **Choose the workspace that comes back when VS Code starts**. Elija un espacio de trabajo de la lista, o bien **Browse for a folder…** (buscar una carpeta), **Browse for a workspace file…** (buscar un archivo de espacio de trabajo) o **Nothing** (nada). coai lo abre una vez al iniciarse VS Code, si la primera ventana está vacía. Si esa ventana ya tiene un archivo o un terminal suyo, el espacio de trabajo se abre en otra ventana.

## usage

Pase el puntero por una fila para ver sus botones.

![resume] Dibujo: cómo se reanuda una sesión. Pulse Resume en su fila, se abre un terminal y la conversación continúa.

- **Attach to the saved session** (conectarse a la sesión guardada) abre su terminal. Si la sesión de `tmux` ya no está en marcha, se crea una nueva con el mismo nombre.
- **Resume the Claude session** (reanudar la sesión de Claude) también abre el terminal. Si la sesión de `tmux` sigue en marcha, coai solo le conecta a ella. Si no, una nueva continúa su conversación anterior con Claude. Si coai no sabe qué conversación era, lo dice.
- **Resume the sessions under this row** (reanudar las sesiones que hay debajo de esta fila) está en la fila de cada máquina y de cada usuario. Las reanuda una tras otra, y puede cancelarlo. Omite las que ya están abiertas aquí y las excluidas.
- **Exclude from resume all** hace que ese botón omita la sesión. **Include in resume all** la vuelve a incluir. El botón Resume de la propia fila de la sesión funciona siempre.

Haga clic con el botón derecho en una sesión para ver dos más:

- **End the tmux session** (terminar la sesión de tmux) detiene todos los programas que hay en ella, también Claude Code. El trabajo sin guardar se pierde. La fila se queda.
- **Remove the session** (quitar la sesión) termina la sesión de `tmux` y quita la fila.

Los dos preguntan antes. coai nunca borra una entrada de creds: una sesión guardada en creds sigue en la lista y en marcha hasta que usted la quite en creds. Cuando coai no puede conectarse a la máquina, ofrece **Remove from coai only** (quitar solo de coai): la fila desaparece y la sesión de `tmux` continúa.

**Refresh the saved sessions** (actualizar las sesiones guardadas), en el título de la vista, vuelve a leer la lista de creds. Si una fila dice que espera su respuesta en creds, responda allí al diálogo, o pulse **Cancel the wait for creds** en esa fila.

**Cuando se pierde la conexión con un servidor**, coai vuelve a conectarse a la sesión por sí mismo, hasta 10 veces. Después de recargar o reiniciar VS Code, se conecta a las sesiones de servidor que estaban abiertas en esta ventana. Los terminales locales los recupera el propio VS Code.

## whatCanGoWrong

**Una sesión no está en la lista.** Solo aparecen las sesiones guardadas en creds y las que se crearon o añadieron aquí. Añada una local con **+**. Si está en un servidor, pulse **+**, elija el host y escriba el nombre de la sesión en marcha: coai le conecta a ella.

**«Nothing is opened to agents in creds yet» (en creds todavía no hay nada abierto a los agentes).** En creds, abra la entrada del host a los agentes y después actualice la vista.

**«The creds MCP was not found» (no se encontró el MCP de creds).** Instale la extensión CredsForDevs, ejecute allí **Install the MCP Server…** y después actualice la vista. Las sesiones locales funcionan sin ella.

**«host not found on this machine» (host no encontrado en este equipo).** La lista viaja con la sincronización de ajustes de VS Code, así que puede mostrar un host que este PC no tiene. Abra ese host en creds, o quite la fila. Una sesión de WSL muestra esto en una ventana de otra distribución: ábrala desde una ventana de VS Code en Windows.

**Resume dice que no se encontró ningún id de sesión de Claude.** coai no sabe qué conversación había allí, así que abrió la sesión sin ninguna. Si Claude está en marcha allí, ciérrelo; ejecute `claude --resume` en el terminal y elija la conversación.

**La sesión terminó con un código de salida.** Fue un error, no una conexión perdida, así que coai no vuelve a conectarse por sí mismo. El mensaje indica la causa, por ejemplo que `claude` o `tmux` no está instalado allí.

**No se abrió el espacio de trabajo.** La unidad no está conectada, o alguien movió la carpeta. Su elección se conserva: pulse **Choose another** (elegir otro). No se puede elegir un espacio de trabajo que esté en un servidor o en un contenedor. Si VS Code abrió por sí mismo una ventana con una carpeta, coai no abre nada.
