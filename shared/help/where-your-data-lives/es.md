<!-- en: 642461cdc163 -->
<!-- words: datos, carpeta, carpeta de datos, base de datos, historial, disco, NAS, unidad de red, reinstalar, mover, trasladar, borrar, una carpeta, dos carpetas, lista vacía, COAI_DATA_DIR, nombre del lado -->
# Dónde están sus datos y cómo moverlos

## whatItIs

coai guarda todo lo que recuerda en una sola carpeta, la carpeta de datos: la base de datos de las rondas de revisión, las sesiones, sus chats con sus imágenes, sus propios prompts, los costes y los registros.

![places] Setup, MCP server: la carpeta de esta ventana y quién escribe en cada carpeta. Aquí Claude Code usa una carpeta distinta de la de la ventana.

Si no elige nada, la carpeta es `%LOCALAPPDATA%\coai-mcp` en Windows y `~/.local/share/coai-mcp` en los demás sistemas.

## why

La carpeta predeterminada está en el disco del sistema. Si reinstala el sistema, su historial desaparece. En una segunda unidad o en una unidad de red se conserva. Después de una instalación nueva elige la misma carpeta, y todas las rondas están otra vez ahí.

## setup

Cuando instala el servidor MCP por primera vez, coai pregunta dónde guardar los datos. Puede cambiarlo más tarde. Abra la página Settings en **Setup** y después **MCP server**. Las mismas acciones están en la paleta de comandos.

- **Change where your data lives…** (cambiar dónde están sus datos) hace que esta ventana use otra carpeta. No copia nada. Elíjalo si esa carpeta ya contiene su historial, o para volver a la carpeta predeterminada.
- **Move what is here to another folder…** (mover lo que hay aquí a otra carpeta) copia su historial a una carpeta vacía, comprueba la copia y después usa la carpeta nueva. En la paleta se llama **Move your data to another folder**.
- **Use one folder…** (usar una sola carpeta) es para el caso de la imagen: esta ventana y Claude Code usan dos carpetas. En la paleta se llama **Use one data folder with Claude Code**.

La carpeta se guarda para cada lado de su PC en `coai.dataDirectory`, porque Windows y WSL usan rutas distintas para la misma carpeta. Si dos lados usan una misma carpeta, dé un nombre a cada uno en `coai.dataSide`. Cada uno tiene entonces su propia parte en esa carpeta. Si no, deje el nombre vacío. `COAI_DATA_DIR`, si alguien la definió en este PC, tiene prioridad sobre el ajuste.

**Después de un cambio, comuníqueselo a su cliente de IA.** El servidor MCP toma la carpeta de la entrada `coai` de su cliente. coai pone la entrada correcta en el portapapeles. Péguela en el cliente, reinicie el cliente y recargue sus ventanas de VS Code.

## usage

**Mover sus datos.**

- Deje que terminen las revisiones en marcha y cierre su cliente de IA.
- Pulse **Move what is here to another folder…** y elija una carpeta vacía.
- coai muestra cuántas rondas y sesiones va a copiar. Pulse **Copy it** (copiar).
- coai compara la carpeta nueva con la anterior. La ventana solo pasa a la nueva si las dos son iguales.
- Pegue la nueva entrada en su cliente de IA, reinícielo y recargue sus ventanas de VS Code.

Al mover los datos no se borra nada. Los inicios de sesión en los Team servers y las claves de Claude para tareas se quedan donde estaban: pertenecen al PC que los creó. Las tareas sin terminar también se quedan.

**Borrar la carpeta anterior.** Reinicie primero todos los clientes de IA, para que nadie escriba en ella. Mire si su historial está en la nueva. Después pulse **Delete the old folder…** (borrar la carpeta anterior) en la misma página, o ejecute **ConnectOtherAIs: Delete the old data folder**. coai pregunta una vez más. Se niega si la copia no se comprobó, si se escribió algo en la carpeta anterior después de la copia, o si su copia de seguridad está dentro. También se niega si esta ventana todavía usa la carpeta o si está en los ajustes guardados de este lado. No ve sus otras ventanas de VS Code, así que recárguelas todas antes. Si WSL, un equipo por SSH u otro PC usa la misma carpeta, elija allí otra antes. coai solo conoce los traslados hechos en este lado, y ninguno hecho con la versión 3.7.0 o anterior. Borre usted mismo la carpeta de un traslado así.

**Usar una sola carpeta con Claude Code.** Cierre los chats de coai y pulse **Use one folder…**. coai copia los chats de esta ventana a la carpeta de Claude Code, comprueba cada archivo y después cambia el ajuste. No sobrescribe ni borra nada. Después recargue sus ventanas de VS Code. Las rondas de la carpeta anterior no se copian. Puede seguir leyéndolas: elija la carpeta anterior encima de la lista, en **Show review rounds** (mostrar las rondas de revisión).

## whatCanGoWrong

**La lista de rondas está vacía, pero su IA dice que está revisando.** La ventana y el servidor usan dos carpetas. Mire **Where the data is** (dónde están los datos) en la página **MCP server**, y pulse **Use one folder…** si aparece el botón.

![missing] Una carpeta elegida que no se encontró está marcada en rojo y se cuenta en el número de las pestañas.

**La carpeta está en rojo.** Usted la eligió, pero no se encuentra: una unidad no está conectada, o la ruta es incorrecta. coai no la crea, y el servidor rechaza las llamadas a sus herramientas hasta que la carpeta esté otra vez disponible. Conecte la unidad, o elija otra carpeta. Después reinicie su cliente de IA.

**«… still running against this folder.» (todavía se está usando esta carpeta).** coai no mueve una carpeta mientras un revisor escribe en ella. Deje que termine la ronda y empiece otra vez el traslado.

**La carpeta nueva se rechaza.** Ya contiene un historial, está dentro de la carpeta anterior o la contiene. Elija una carpeta vacía en otro sitio. Para continuar con un historial que ya existe, use **Change where your data lives…**.

**El nombre del lado se rechaza.** Puede tener letras latinas minúsculas sin acentos, cifras, punto, guion y guion bajo.
