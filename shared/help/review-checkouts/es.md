<!-- en: 80c45d9a03f9 -->
<!-- words: checkout, copia del código, worktree, árbol de revisión, commit, código de un commit, espacio en disco, quitar, borrar, limpiar, diez, límite, ventana nueva, review checkouts -->
# Las copias del código para revisión en este equipo

## whatItIs

Una copia para revisión (en inglés, «review checkout») es una carpeta con todo su repositorio tal como estaba en un commit. El comando **Review checkouts on this machine** muestra la lista de estas carpetas, y abre o quita una.

![list] Dibujo: la lista que muestra el comando.

## why

En la página **Review bugs** puede mirar un hallazgo en el código que vieron los revisores. Para eso, coai pone ese commit en una carpeta propia, y así no toca su carpeta de trabajo. Estas carpetas ocupan espacio en disco y nunca se quitan solas.

## setup

Nada. El comando usa el servidor MCP que instaló la extensión.

## usage

**Crear una.** Abra un hallazgo en la página **Review bugs** y pulse **Check out … in a new window** (abrir esa copia en una ventana nueva). La primera vez que abre un commit tarda un rato; después se abre de nuevo la misma carpeta. Los submódulos se rellenan desde su propia copia de trabajo. Si uno está vacío allí, queda vacío, y coai dice cuál es.

**Ver las que tiene.** Ejecute **ConnectOtherAIs: Review checkouts on this machine** desde la paleta de comandos. Cada línea muestra el repositorio, el commit, el día y el estado. Elija una línea:

- **Open it in a new window** (abrirla en una ventana nueva): solo si está lista.
- **Remove it** (quitarla): la carpeta se borra, y su repositorio queda como está.

**Los archivos que cambió o añadió están a salvo.** Si hay alguno en la carpeta, coai no quita nada y dice cuáles son. Si solo hay archivos ignorados, como los resultados de una compilación, pregunta antes, dice cuántos son y muestra algunos nombres. ¿Hizo algún commit en la carpeta? Póngalo en una rama antes de quitarla.

La lista muestra la ruta de cada carpeta. Normalmente están en `~/.local/share/coai-mcp/review-worktrees` y, en Windows, en `%LOCALAPPDATA%\coai-mcp\review-worktrees`.

## whatCanGoWrong

**«this machine already holds 10 review checkouts, which is the limit» (este equipo ya tiene 10 copias para revisión, que es el límite).** Quite una con este comando y pulse otra vez el botón. coai nunca quita ninguna por sí mismo.

**Una línea dice «never finished being made» (nunca se terminó de crear).** El trabajo se interrumpió, y **Remove it** no sirve para una línea así. Espere diez minutos y pulse otra vez **Check out … in a new window** para el mismo commit. coai limpia la carpeta a medio hacer y empieza de nuevo. Si hay cambios en ella, coai no la toca: mire qué contiene y bórrela a mano.

**Una línea dice «git no longer knows it» (git ya no la conoce) o «the checkout it came from is gone» (ya no existe la copia de la que salió).** coai no puede saber si los archivos son suyos, así que no los quita. Mire qué hay en la carpeta, y bórrela a mano si no contiene nada suyo.

**Una línea dice «its folder is gone» (su carpeta ya no está).** Alguien borró la carpeta a mano. **Remove it** quita la línea.

**«this server is too old to list or remove review checkouts» (este servidor es demasiado antiguo para mostrar o quitar estas copias).** Actualice el servidor MCP en la página Settings, en **Setup**, **MCP server**.
