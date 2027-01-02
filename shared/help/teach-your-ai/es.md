<!-- en: ac8ea5826b76 -->
<!-- words: fragmento, snippet, AGENTS.md, CLAUDE.md, GEMINI.md, instrucciones, reglas, convenciones, git url, enseñar, decir, pegar, desactualizado, puertas, controles, gates -->
# A continuación: diga a su IA que use los controles

## whatItIs

El fragmento de coai («coai snippet») es un texto corto para el archivo `AGENTS.md` de su repositorio. Le dice a la IA que trabaja allí que pida a coai que revise su trabajo.

![snippet] Dibujo: el fragmento en el `AGENTS.md` de un repositorio.

Dice lo siguiente:

- El trabajo pasa por los controles («gates») en este orden: plan, código, pruebas y después el pull request. La revisión de coai se suma a la que hace la propia IA.
- Si el resultado de un trabajo es un documento, la IA envía ese documento a `review_document`. Una funcionalidad terminada recibe una revisión del conjunto antes de la publicación, con `review_feature`. El ajuste de **Feature stage** decide cuáles omite el servidor.
- Cada plan dice si cambia la interfaz de usuario o la arquitectura. Un sí abre el control de diseño o el de arquitectura: la IA dibuja dos o tres variantes, y se elige una antes de escribir el código.
- En momentos fijos la IA pide consejo a otro modelo con `cons`: antes de un plan, cuando está escrito, antes de los dibujos y antes de las pruebas manuales.
- Lo que ningún programa puede comprobar, la IA se lo trae a usted como pruebas manuales. Mientras espera una prueba así anterior a la publicación, no fusiona nada (merge).
- Antes de hacerle una pregunta a usted, la IA pregunta a otros modelos, con `cons` o `consask`. A menudo ellos pueden responderla.
- Una vez por trabajo, la IA lee sus convenciones compartidas.
- Al final informa de cada veredicto, de lo que no se revisó, y de qué hallazgos rechazó y por qué.

## why

Una IA que tiene las herramientas no siempre las usa. El fragmento es la instrucción de usarlas. Se queda en el repositorio, así que vale para todos los que trabajan allí.

## setup

- Ejecute **ConnectOtherAIs: Copy the coai snippet (v25)**. También está en el menú `⋯` de la barra lateral de ConnectOtherAIs.
- Péguelo en `AGENTS.md`, en la carpeta principal del repositorio.
- Claude Code lee `CLAUDE.md`. Ponga en ese archivo la línea `@AGENTS.md`. Codex lee `AGENTS.md` por sí mismo. Para otra herramienta, use el archivo que ella lea, por ejemplo `GEMINI.md`.
- Haga commit de los dos archivos.

**Convenciones compartidas.** Son reglas para todos sus proyectos, guardadas en un repositorio de git. **Conventions git URL** (dirección git de las convenciones), en **Settings › Reviews › The gate**, dice dónde están. Acepta una dirección de git, la ruta completa de una carpeta local u `off`. El valor predeterminado es un repositorio público. Un repositorio propio necesita una rama `main` con las reglas en archivos `.md`.

El fragmento contiene esa dirección. La predeterminada se incluye sin preguntar. Si es otra, coai pregunta antes, porque la verán todos los que lean su repositorio. Una carpeta local, `off` o una dirección que contenga un usuario o una contraseña nunca se escribe en el fragmento.

## usage

Encargue a su IA un trabajo como siempre. Ella abre una sesión, envía su plan, responde a los hallazgos, escribe el código y lo envía también. Puede seguirlo con **Show review rounds** (mostrar las rondas de revisión), el botón `☰` de la parte superior de la barra lateral de coai.

coai guarda su propia copia de las convenciones en su carpeta de datos. Busca una versión nueva cuando se inicia el servidor, y antes de una ronda, si ha pasado una hora desde la última comprobación. La IA encuentra la copia con la herramienta `conventions`, que también funciona sin conexión. Los revisores reciben las mismas reglas.

**Mantenga el fragmento al día.** El texto de su repositorio no cambia solo. Abra el repositorio en VS Code y mire **Setup › MCP server**. Esa página revisa los archivos de instrucciones habituales de la primera carpeta de su espacio de trabajo, y dice cuáles tienen un fragmento antiguo. También avisa si a `CLAUDE.md` le falta la línea `@AGENTS.md`.

![stale] La línea sobre un fragmento antiguo y el botón que lo sustituye.

Pulse **Update the snippet** (actualizar el fragmento), o ejecute **ConnectOtherAIs: Update the coai snippet in this workspace**. Solo se sustituye el bloque que está entre sus dos marcas. El archivo queda cambiado, pero sin guardar: mire el cambio y después guárdelo.

## whatCanGoWrong

**La IA no usa los controles.** Nada puede obligarla. Mire si el fragmento está en el repositorio, si `CLAUDE.md` tiene la línea `@AGENTS.md` y si la IA muestra las herramientas de coai. Después empiece una conversación nueva.

**El fragmento es antiguo, pero no hay botón.** Un fragmento anterior a la versión 21 no tiene marca de cierre. Copie el nuevo y sustituya a mano todo el bloque antiguo.

**La página dice que el fragmento es más nuevo que esta versión.** Alguien lo actualizó con una extensión más nueva. Conserve el texto y actualice su extensión.

**La página dice que el fragmento indica otro origen de las convenciones.** No coincide con su **Conventions git URL**. Pulse **Update the snippet** si el correcto es el suyo. Sus compañeros pueden tener otro ajuste, así que pregúnteles primero.

**Todavía no hay convenciones.** En un primer inicio sin conexión no hay ninguna copia. La herramienta y la ronda lo dicen. Si más adelante falla una comprobación, coai conserva la copia anterior y dice de cuándo es. Si el repositorio es privado, el `git` de este equipo debe poder leerlo sin pedir contraseña.

**Eligió `off` o una carpeta local, y el fragmento sigue indicando la dirección anterior.** coai no avisa de esto. Copie el fragmento de nuevo y sustituya a mano el bloque antiguo.
