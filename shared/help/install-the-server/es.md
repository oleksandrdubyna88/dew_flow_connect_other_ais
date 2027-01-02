<!-- en: 010aba87d21f -->
# Empiece aquí: instale el servidor MCP

## whatItIs

La extensión es la cara. Quien hace la revisión es `coai-mcp`, un programa pequeño que su asistente de IA arranca y con el que habla. Mientras no esté instalado, no revisa nadie.

## why

Una revisión tiene que ejecutarse donde está su código, lanzar las CLI de los proveedores y trabajar durante minutos. Una extensión de VS Code no puede hacerlo, y un servidor propiedad de una ventana de VS Code moriría con ella.

## setup

Abra **Setup › MCP server** en Settings. Ahí se ve qué hay instalado, qué hay publicado, y un botón cuando difieren: púlselo. **Install the MCP server…**, en el menú ⋯ de la barra lateral de ConnectOtherAIs, es la misma instalación por la otra puerta. La descarga se verifica contra el `.sha256` de la propia release, y el binario va al almacén privado de la extensión, nunca a su `PATH`.

La instalación deja el bloque de configuración MCP en su portapapeles; **Copy the MCP config block**, en el menú ⋯ de la barra lateral de ConnectOtherAIs, lo vuelve a copiar siempre que lo necesite. Péguelo en la configuración de su asistente. Esto se hace UNA vez. Reinicie el asistente para que arranque el servidor.

## usage

Después volverá poco a **Setup › MCP server**: la versión publicada se reconsulta como mucho cada media hora, y **Check again** pregunta ahora mismo.

Cada plataforma tiene su propio binario. En cada release se publican compilaciones para Windows, macOS y Linux; una máquina sin la suya lo dice con franqueza en vez de descargar la ajena.

## whatCanGoWrong

Si **Setup › MCP server** dice que no pudo leer la versión publicada, no se alcanzó GitHub. Nada está roto: el servidor instalado sigue funcionando.

Si dice *The installed coai-mcp could not report its reviewers*, al servidor se le preguntó qué revisores ejecutaría y no dio respuesta, así que ninguna tarjeta de **Models** puede decir si coai-mcp ejecutaría ese modelo. Es un hecho sobre el binario y no sobre un modelo concreto, por eso se dice aquí y no como insignia en cada tarjeta; una actualización suele arreglarlo.

Si tras pegar el bloque su asistente no muestra las herramientas, no se ha reiniciado. El bloque lleva la ruta exacta al binario; un bloque copiado de otra máquina apunta a una ruta que aquí no existe.
