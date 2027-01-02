<!-- en: 81270487d182 -->
# Dónde viven sus datos, y cómo conservarlos

## whatItIs

Una carpeta guarda todo lo que este producto recuerda: la base de datos de rondas, las sesiones, sus chats con sus imágenes, los prompts que editó, el libro de gastos y los registros de auditoría. Por defecto es `%LOCALAPPDATA%\coai-mcp` en Windows y `~/.local/share/coai-mcp` en el resto. La pestaña **Setup › MCP server** de Settings nombra la carpeta que lee esta ventana.

## why

La carpeta por defecto vive en el disco del sistema, y el disco del sistema es justo lo que se formatea. Apúntela a una unidad de red o a un NAS y su historial sobrevive al sistema operativo que tiene encima: reinstala, instala de nuevo el servidor MCP, elige la misma carpeta, y todas las rondas que ha hecho siguen ahí. La misma carpeta pueden compartirla una ventana de Windows y otra de WSL en la misma máquina.

## setup

La instalación del servidor MCP pregunta, la primera vez en cada lado de una máquina: conservar la carpeta por defecto o elegir una. Elegir una carpeta que ya contiene una base de datos la ADOPTA — de eso se trata, y así una máquina reinstalada recupera su propio historial. También puede fijarlo usted en Configuración: `coai.dataDirectory` para la carpeta y `coai.dataSide` para el nombre de esta instalación dentro de ella. Ambos se guardan por lado de la máquina, porque el mismo NAS es `Z:\coai` en una ventana de Windows y `/mnt/z/coai` en una de WSL. Después la pestaña **Setup › MCP server** de Settings lleva **Change where your data lives…** y **Move what is here to another folder…**, y la paleta de comandos tiene las mismas dos entradas.

## usage

Un servidor solo conoce la carpeta por la entrada de cliente que lo arranca, así que el bloque que *Install the MCP server…* copia a su portapapeles ya la lleva: péguelo una vez, reinicie su asistente, y ambas mitades leen el mismo sitio.

Dé un nombre a un lado cuando dos instalaciones comparten una carpeta: cada una guarda dentro su propia base de datos, sus sesiones y sus inicios de sesión. Déjelo vacío cuando solo esta instalación usa esa carpeta.

## whatCanGoWrong

El panel y el servidor pueden acabar leyendo carpetas distintas — eso es lo que significa una lista de rondas vacía mientras su asistente dice que está revisando. La pestaña MCP server nombra la carpeta que lee ESTA VENTANA y entrega las dos líneas que hacen que un servidor coincida con ella.

Un nombre de lado puede llevar minúsculas, dígitos, punto, guion y guion bajo. Cualquier otra cosa se rechaza en vez de ignorarse en silencio, y el servidor no arranca con ella: volver a la carpeta compartida pondría todas las instalaciones sobre una sola base de datos, lo contrario de para lo que sirve un lado.

Mudar una carpeta que ya tiene cosas es una copia que se hace con nada en marcha, y es más que la base de datos: las sesiones, los chats y sus libros, los prompts que editó, el libro de gastos y los registros de auditoría y los logs se mudan con ella — con una excepción: si le ha dado un nombre de lado a esta instalación, el servidor escribe sus logs en la carpeta SUPERIOR al lado, así que una mudanza no los alcanza y lo dice antes de empezar. Deje atrás los worktrees temporales y los tokens de sesión — un token pertenece al lado que lo obtuvo.

**Move your data to another folder** — el botón **Move what is here to another folder…** de la misma pestaña — hace esa copia por usted: se niega mientras algo siga escribiendo, se niega ante una carpeta que ya tiene una historia propia, copia, y luego vuelve a leer la carpeta nueva y la compara con la vieja antes de apuntar esta ventana allí. No borra nada. **Delete the old data folder** es una acción aparte, y sigue negada hasta que una mudanza cuadre: una copia que no cuadró es una copia para la que la carpeta vieja puede ser el único sitio donde algo aún existe.

**Una carpeta de datos que usted NOMBRÓ y que no existe está en rojo** — en **Setup › MCP server**, en el contador de la pestaña Setup y en un aviso en cada arranque de la ventana con **Open in Settings** — y nada la crea: ni el aviso, ni el archivo de ajustes que la extensión escribe para el servidor, ni un chat ni un registro. Tampoco el servidor MCP: **Check** en la pestaña Consultant y en Models no se inicia — dice que la carpeta falta y que no se envió nada —, las acciones del propio servidor que escriben (recoger fallos, decidir y subir parejas, probar una clave de API) se detienen al instante y nombran la carpeta, y un cliente MCP que arranca el servidor mientras falta la carpeta que nombra `COAI_DATA_DIR` recibe un servidor que responde pero rechaza cada herramienta con el nombre de esa carpeta: restáurela y luego reinicie el servidor MCP. Una carpeta que el disco no describe — un recurso compartido dormido, una lectura denegada — nunca se trata como ausente. Mientras la carpeta no exista, el servidor sigue leyendo su archivo de ajustes anterior, y lo que esta ventana habría anotado se guarda solo en su memoria — **Notifications** lo muestra y dice que está retenido en la memoria de esta ventana. Cree la carpeta, monte la unidad o apunte `coai.dataDirectory` a otro sitio, y las escrituras se reanudan en unos segundos. La carpeta por defecto nunca está en rojo: se crea la primera vez que hace falta, igual que una carpeta de lado dentro de una carpeta que existe.

**Una carpeta para la ventana y Claude Code.** **Where the data is**, en la pestaña MCP server de Setup, nombra cada lugar con su carpeta y su ronda más nueva. Cuando esta ventana y Claude Code usan dos carpetas, **Use one folder…** copia los chats de la ventana en la carpeta de Claude Code, comprueba cada copia y solo entonces cambia el ajuste. No se sobrescribe ni se borra nada; las rondas de la carpeta antigua se quedan allí y se pueden seguir leyendo en la página Review rounds. No cambia nada mientras haya un chat abierto en una ventana: ciérrelo y pulse otra vez.
