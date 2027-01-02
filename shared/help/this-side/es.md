<!-- en: 285b06106052 -->
<!-- words: WSL, Windows, lado, this side, dos sistemas, distribución, distro, remoto, ajustes separados, por lado, ruta, carpeta, ruta del CLI, carpetas vigiladas, otra instalación, ajustes compartidos, empresa -->
# Windows y WSL en un mismo PC: ajustes para cada lado

## whatItIs

Un lado es un sitio donde VS Code ejecuta sus extensiones: el propio Windows, una distribución de WSL o un equipo remoto. Esta página decide si sus lados comparten los ajustes de coai y cuántos campos de ruta ve usted.

![this-side] Setup, This side: el interruptor, los lados que se usaron y cuántos campos de ruta se muestran.

## why

VS Code da un mismo archivo de ajustes a todas las ventanas de su PC. Es cómodo hasta que los lados necesitan cosas distintas. Puede que usted trabaje para dos empresas, o que un programa esté en `C:\tools` en Windows y en `/usr/local/bin` en WSL.

## setup

Abra la página Settings en **Setup** y después **This side** (este lado).

**Separate settings for each side** (ajustes separados para cada lado) está desactivado al principio: todos los lados comparten los mismos ajustes. Actívelo y, a partir de ese momento, cada lado conserva sus propios valores: modelos, roles, controles, límites, claves, consultores, Bugz y copia de seguridad. Cada lado empieza con los valores que tiene ahora, así que nada cambia hasta que usted edite algo. Si lo desactiva y lo vuelve a activar, cada lado encuentra de nuevo sus propios valores.

El tamaño y el tono del texto, el idioma de la ayuda, las frases y los prompts de chat siguen siendo compartidos.

**Path fields per side** (campos de ruta por lado) tiene tres opciones:

- **Automatic** (automático): dos campos, uno para Windows y otro para WSL / Linux, en cuanto se hayan visto los dos en los últimos 90 días.
- **Always two** (siempre dos).
- **Always one** (siempre uno).

Los ajustes correspondientes son `coai.perSideSettings` y `coai.pathFieldsPerSide`.

## usage

**Ver sus lados.** Cada ventana anota su lado en la lista una vez al día. Un lado que no se ha visto en 90 días desaparece solo de la lista. Pulse **Forget** (olvidar) para quitar ahora otro lado; sus ajustes y sus datos se conservan.

**Dar a cada lado su propia ruta.** Con dos campos, la tarjeta de un modelo muestra primero la ruta para este lado y, en un cuadro debajo, la ruta para el otro. Escriba la otra como texto: esta ventana no puede mirar en ese disco. Déjela vacía, y ese lado buscará el programa por sí mismo. Las carpetas que puede leer consask reciben dos campos de la misma manera.

![two-fields] La parte Connection de la tarjeta de un modelo con dos campos de ruta, vista desde una ventana de WSL.

**Tres valores van siempre por separado**, diga lo que diga el interruptor: la carpeta de datos, el nombre del lado dentro de ella y la carpeta de las copias de seguridad.

**Ver los números del otro lado.** `coai.alsoWatchDataDirectories` es una lista de carpetas de datos que pertenecen a otros lados o instalaciones. Esta ventana solo las lee. El estado de los consultores y el número de rondas de esos lados aparecen entonces junto a los de este. Escriba la lista en los ajustes de VS Code, con cada carpeta tal como la ve este lado. Un ejemplo para una ventana de Windows: `\\wsl.localhost\Debian\home\alex\.local\share\coai-mcp`. La página **Setup**, **MCP server** muestra la lista.

## whatCanGoWrong

**El cuadro del otro lado rechaza una ruta.** La ruta está escrita para el lado donde está usted, por ejemplo `/usr/local/bin` en el cuadro de Windows. Póngala en el campo de este lado, que está encima.

**No aparece el campo del otro lado.** Mire **Path fields per side**: puede estar en **Always one**. O ese lado no se ha visto en los últimos 90 días. O está activado **Separate settings for each side**; entonces abra una ventana en ese lado y ponga la ruta allí.

**El otro lado ejecuta un programa antiguo después de que usted guarde una ruta.** La extensión se instala por separado en cada lado, y una versión más antigua solo conoce una ruta. Actualice la extensión en los dos lados. Si la versión antigua eliminó una ruta que usted había guardado, la tarjeta del modelo ofrece **Restore** (restaurar).

**Una carpeta vigilada está en rojo.** No se encontró. Conecte la unidad o inicie la distribución de WSL. Si no, quite la carpeta de la lista.
