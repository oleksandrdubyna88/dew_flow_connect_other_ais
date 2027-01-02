<!-- en: d70b1960b87a -->
<!-- words: ajustes, configuración, settings.json, servidor, recargar, reiniciar, ronda siguiente, entorno, variable, COAI_, config, valor predeterminado, no se aplica, carpeta de datos -->
# Cómo funciona por dentro: cómo llega un ajuste al servidor

## whatItIs

La extensión muestra sus ajustes, pero las revisiones las hace `coai-mcp`, otro programa. Por eso la extensión escribe sus ajustes en el archivo `settings.json` de la carpeta de datos de coai, y `coai-mcp` los lee allí.

![file] Dibujo: el archivo después de cambiar dos números en **Reviews › Limits**.

## why

Usted cambia un número en Settings, y la ronda siguiente ya lo usa. No tiene que copiar nada ni reiniciar su IA.

## setup

No hay nada que configurar. **Setup › MCP server** muestra la carpeta de datos de esta ventana de VS Code.

## usage

**Cuándo se aplica un cambio.** `coai-mcp` mira el archivo cada vez que su IA llama a una herramienta. Si el archivo cambió desde la última vez, lee los ajustes nuevos antes de responder. Una ronda que ya está en marcha conserva sus ajustes anteriores.

**Qué exige reiniciar su cliente de IA:** un `coai-mcp` nuevo después de una actualización, una clave cambiada en CredsForDevs o un cambio en **CredsForDevs config key** (la clave de acceso a CredsForDevs), y otra carpeta de datos. Todo esto se lee solo al iniciar.

**Qué contiene el archivo.** Solo lo que difiere de los valores predeterminados, y la versión de la extensión que lo escribió. Si devuelve un número a su valor predeterminado, su línea desaparece. Las claves de API de los proveedores nunca están en él, solo la clave de acceso a CredsForDevs. No edite el archivo a mano: la extensión lo vuelve a escribir.

**Las variables del cliente de IA tienen prioridad.** En el archivo de configuración de su cliente de IA, la entrada `coai` puede tener variables cuyos nombres empiezan por `COAI_`. Una variable así se usa en lugar del mismo ajuste del archivo. Es útil en una máquina sin VS Code.

**Windows y WSL.** Pueden compartir unos mismos ajustes o tener unos para cada lado. Eso se elige en **Setup › This side** (este lado).

## whatCanGoWrong

**Cambia un ajuste y no pasa nada.** Mire la entrada `coai` en el archivo de configuración de su cliente de IA. Si tiene una variable para ese ajuste, quítela y reinicie el cliente. Un bloque de configuración antiguo todavía puede tener alguna.

Si no hay ninguna, puede que el programa lea otra carpeta. Pídale a su IA que llame a la herramienta `providers`: su respuesta indica el archivo de ajustes. Compárelo con la carpeta de datos de **Setup › MCP server**. Si no coinciden, copie otra vez el bloque de configuración, péguelo y reinicie el cliente.

Una tercera causa es una ventana antigua. Si un aviso ofrece **Reload Window** (recargar la ventana), púlselo.

**Un aviso dice que no se pudo leer el archivo de ajustes y que todos los ajustes están en su valor predeterminado.** Si el archivo está dañado, cambie cualquier ajuste: la extensión lo escribirá de nuevo. Si un programa no tiene permiso para abrirlo, corrija primero los permisos del archivo. `coai-mcp` vuelve a mirar en la llamada siguiente.

**Un aviso dice que el servidor no pudo entender algunos ajustes.** Funciona sin ellos. Lo más habitual es que `coai-mcp` sea más antiguo que la extensión. Actualícelo en **Setup › MCP server** y reinicie el cliente de IA. Si ya está actualizado, el aviso indica el valor que hay que corregir.

**La extensión dice que no pudo escribir los ajustes.** Puede que otra ventana tenga ocupado el archivo, o que usted no pueda escribir en la carpeta. Cierre la otra ventana o corrija los permisos, y después pulse **Try again** (intentar de nuevo).
