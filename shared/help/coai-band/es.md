<!-- en: 54a39f2d631f -->
<!-- words: franja, banda, barra, línea, estado, claude code, mod, complemento, plugin, frases, phrases, botones, encima del prompt, desactivar, COAI_BAND, setup-clients, fallos, terminal -->
# La franja de coai en Claude Code

## whatItIs

Unas líneas de coai justo encima del cuadro donde escribe en Claude Code: sus frases como botones, las preguntas que otros modelos están respondiendo ahora y lo que ha fallado últimamente.

![band] Dibujo: la franja encima del cuadro de escritura. La dibuja Claude Code en el terminal.

- **Frases**: un botón muestra el principio de la frase. Al pulsarlo, el texto entero pasa al cuadro de escritura. No se envía nada: Enter lo pulsa usted.
- **Fallos** del servidor de coai en las últimas 24 horas, en rojo.
- **Consultas** con `cons` y `consask` que no han terminado. Una línea muestra la carpeta y la rama. En el caso de `cons` muestra también el modelo, y cada modelo tiene su línea.

Cuando no hay nada que mostrar, la franja no aparece.

## why

Ve que otro modelo sigue pensando sin salir del terminal. Y una frase que usa muchas veces al día se inserta con una sola pulsación.

## setup

Nada, si el servidor de coai está instalado. La extensión prepara la franja por sí misma la primera vez que usted abre la barra lateral de coai, o ejecuta un comando de coai, después de iniciar VS Code. Después empiece una sesión nueva de Claude Code.

La franja es un mod, un pequeño complemento de Claude Code. Funciona en Linux y en WSL. Directamente en Windows no se instala.

Las frases son las de la sección **Phrases** de la barra lateral de coai. Para cambiarlas, pulse allí **Edit phrases…** (editar frases). Las frases que solo están en los ajustes de un proyecto no se muestran. La franja muestra hasta 30 frases y omite las que pasan de 2000 caracteres.

Sin la extensión, el comando `coai-mcp --setup-clients` hace lo mismo. `coai-mcp` es el servidor de coai. No está en el `PATH` de su terminal: escriba su ruta completa, que es el valor `command` de la entrada `coai` en los ajustes de su IA.

## usage

No hay que hacer nada. La franja pregunta a coai cada 5 segundos y se actualiza sola. Si hay muchas líneas, muestra las primeras y después, por ejemplo, `+3 more` (3 más).

**Para desactivarla en una sesión**, inicie Claude Code con `COAI_BAND=0` en su entorno:

`COAI_BAND=0 claude`

Para tenerla siempre desactivada, añada `export COAI_BAND=0` al archivo de inicio de su shell, por ejemplo `~/.bashrc`.

**Para quitarla**, ejecute `coai-mcp --setup-clients --remove`. Esto también quita coai de los ajustes de sus IA. La extensión lo vuelve a poner todo después del siguiente inicio de VS Code, así que `COAI_BAND=0` es la forma de quitar solo la franja.

## whatCanGoWrong

Cuando la franja no puede leer datos de coai, muestra una línea con el motivo y conserva lo que mostraba antes.

- **«this coai-mcp is too old for the band»** (este coai-mcp es demasiado antiguo para la franja): elija **Install the MCP server…** (instalar el servidor MCP) en el menú **…** de la barra lateral de coai.
- **«no coai-mcp path in the mod config»** (falta la ruta de coai-mcp en la configuración del mod): ejecute `coai-mcp --setup-clients` y empiece una sesión nueva.
- **«setsid is missing»** (falta setsid): instale el paquete `util-linux`.
- **«coai-mcp took longer than 3 s»** (coai-mcp tardó más de 3 s): el equipo está ocupado. La franja vuelve a intentarlo sola.

**No aparece ninguna franja.** Puede que no haya nada que mostrar. Añada una frase para verla. Compruebe también que `COAI_BAND` no es `0` y que la sesión empezó después de la instalación de la franja.

**Un fallo sigue ahí después de corregirlo.** Desaparece 24 horas después de haber ocurrido. La franja no tiene ningún botón para cerrarlo.
