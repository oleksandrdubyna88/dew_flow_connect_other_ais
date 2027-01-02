<!-- en: ef3124448c10 -->
<!-- words: cambiar, lista, historial, chat antiguo, encontrar un chat, conversación, volver, ir a, abrir de nuevo, switch conversations, olvidar, borrar, papelera, permiso, ssh, hosts, saltar -->
# Conversaciones: encuentre un chat, vaya a él y vuelva

## whatItIs

coai guarda cada chat con otra IA. Con las mismas teclas va de una pestaña de Claude, un archivo o un terminal a su chat, y vuelve.

![there-and-back] Dibujo: `Ctrl+Alt+G` lleva de una pestaña de Claude Code a su chat, y de vuelta.

También hay una lista de todas sus conversaciones.

![list] Dibujo: la lista que abre **CoAI: switch conversations…**. La dibuja VS Code.

## why

Después de unas horas tiene varias pestañas de Claude y varios chats. Aquí no tiene que buscar la pestaña correcta, y un chat cerrado no se pierde.

## setup

Nada. Un chat se guarda cuando usted pregunta algo en él, y se conserva 90 días después de su último cambio.

Un chat que viene de un terminal en un servidor puede necesitar un permiso; vea «Leer hosts por ssh» más abajo.

## usage

**Ir al chat.** En una pestaña de Claude Code, en un archivo o en un terminal, pulse `Ctrl+Alt+G` (`Cmd+Alt+G` en un Mac). En una pestaña de Claude Code y en un archivo también está **CoAI: go to conversation** (ir a la conversación) en el menú del botón derecho. En un terminal es **CoAI: go to this terminal's conversation**, en el menú **…** del panel de terminales.

- Un chat abierto pasa al frente, y uno cerrado se abre de nuevo.
- Si esta pestaña todavía no tiene chat, se abre la lista con **New conversation for …** (conversación nueva para …). No se crea nada hasta que lo elija.
- En cualquier otra pestaña, por ejemplo Settings, se abre la lista completa.
- Si puede tratarse de más de un chat, la lista muestra solo esos, y usted elige.

**Volver.** En el chat pulse las mismas teclas, o use **CoAI: back to where this chat came from** (volver al origen de este chat) en el menú del botón derecho. La pestaña de Claude Code, el archivo o el terminal pasa al frente. Si cerró la pestaña de Claude Code o el archivo, se abre de nuevo.

**La lista.** Pulse `Ctrl+Shift+Alt+G` (`Cmd+Shift+Alt+G` en un Mac), o ejecute **CoAI: switch conversations…** (cambiar de conversación).

- Escriba una palabra del título, del modelo o de lo último que se dijo.
- **Open** (abiertos) muestra los chats de esta ventana. **Recent** (recientes) muestra los demás chats de esta carpeta, primero los más nuevos. Caben 100: escriba una palabra para encontrar uno más antiguo.
- El icono del globo terráqueo muestra los chats de todas las carpetas, no solo los de esta.
- El botón de la papelera olvida un chat cerrado. `Alt+Delete` (`Cmd+Delete` en un Mac) hace lo mismo con la fila elegida: **CoAI: forget the picked conversation**. coai no pregunta antes. Un chat abierto no se puede olvidar: cierre primero su pestaña.

Un chat que abre de nuevo muestra todo lo que se dijo. Ningún modelo se pone en marcha hasta que usted pregunta algo. Con la primera pregunta se envía también la conversación.

**Leer hosts por ssh.** coai solo lee una sesión de Claude en un servidor con su permiso. **CoAI: hosts read over ssh**, en el menú **…** de la barra lateral de ConnectOtherAIs, muestra el permiso y todos los hosts:

- **Allow reading…** (permitir la lectura) da el permiso para los hosts de sus terminales `Creds: <host> / <session>` y de sus sesiones guardadas abiertas.
- **Withdraw the permission** (retirar el permiso) detiene toda la lectura.
- **Not this host** (este host no) excluye un host, y **Read this host again** vuelve a permitirlo.
- **Forget** (olvidar) quita una respuesta de una versión anterior. No cambia nada de lo que se lee.

Es el mismo permiso que usa **AI accounts and usage**.

## whatCanGoWrong

**«… is already open in another VS Code window» (ya está abierto en otra ventana de VS Code).** Vaya a esa ventana. El mismo chat no puede estar abierto en dos ventanas.

**«The terminal … is not open» (el terminal no está abierto).** El chat viene de un terminal que usted cerró. Abra el terminal otra vez. Debe tener el mismo nombre, y ningún otro terminal puede tenerlo.

**«This conversation does not know where it came from» (esta conversación no sabe de dónde viene).** No se guardó nada sobre su origen. Abra usted el archivo o la sesión de Claude.

**La lista aún no está disponible.** Después de iniciarse, coai lee sus chats en segundo plano. Abra la lista otra vez dentro de un momento.

**Las teclas no hacen nada en un terminal.** Su propio ajuste `terminal.integrated.commandsToSkipShell` impide que funcionen. Añada `coai.goToFromTerminal` a esa lista.

**Olvidó el chat equivocado.** Ya no está en la lista, y no hay ningún botón para recuperarlo. Su archivo se borra más tarde, a los 90 días.
