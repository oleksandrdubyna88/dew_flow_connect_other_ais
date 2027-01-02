<!-- en: cdfc8cde47ee -->
<!-- words: clave, clave de api, api key, secreto, token, contraseña, almacén, bóveda, vault, creds, CredsForDevs, entrada config, deepseek, openrouter, xai, grok, qwen, endpoint, dirección, cambiar la clave, no disponible -->
# Claves de proveedores: para modelos sin inicio de sesión propio

## whatItIs

Algunos modelos se usan con una clave de API. coai lee estas claves de una entrada de CredsForDevs, el almacén de contraseñas para desarrolladores. Las claves mismas nunca se guardan en sus ajustes.

**Setup › Vendor keys**, en Settings, dice cuáles de sus modelos necesitan una clave. También muestra los CLI que usan sus modelos.

![keys] Un modelo necesita una clave. Los demás inician sesión con su propio CLI.

## why

La mayoría de los modelos no necesita clave: Codex, Claude Code, Antigravity, Mistral Vibe y Kimi Code inician sesión por sí mismos, y un modelo local no requiere iniciar sesión. Hace falta una clave para DeepSeek, OpenRouter, xAI, Alibaba Model Studio y cualquier otro servicio que usted añada con una dirección. Los modelos locales y los Team servers no necesitan ninguna.

Los ajustes se copian de una máquina a otra y se ven en pantalla. Una clave guardada en ellos acabaría pronto a la vista de otros.

## setup

- En CredsForDevs, cree una entrada del tipo `config`. Su texto es un objeto JSON con una línea para cada clave, por ejemplo `{"deepseek": "…", "grok": "…"}`.
- El nombre de una clave es el id del modelo. El id está debajo del nombre en la tarjeta del modelo. Una copia de una tarjeta sigue usando la clave de la primera.
- Active **Enable Code Access…** (permitir el acceso desde código) en la entrada. CredsForDevs le da una clave para esa entrada.
- Péguela en **CredsForDevs config key** (clave de acceso a CredsForDevs), en **Setup › Vendor keys**.
- Reinicie su cliente de IA, para que `coai-mcp` se inicie de nuevo y lea la entrada.

La clave de acceso a CredsForDevs abre solo esa entrada, y solo mientras el almacén está abierto en una ventana de VS Code. Puede revocarla en CredsForDevs cuando quiera.

coai usa el programa `creds` para leer la entrada. Para instalarlo, ejecute el comando **CredsForDevs: Install `creds` (terminal CLI)…**. Si su cliente de IA funciona en WSL o en otro host, `creds` debe estar allí en el `PATH`.

## usage

Después no hay que hacer nada. `coai-mcp` lee la entrada una vez, al iniciarse, y da a cada proveedor solo su propia clave. Las claves nunca forman parte de una línea de comandos.

**Añadir un modelo a partir de una clave.** **＋ Add a model** (añadir un modelo), en **Models**, muestra cada clave de la entrada con un `!` delante del nombre, por ejemplo `!grok`. Elíjala. Para `grok` y `qwen` coai conoce la dirección; para cualquier otro nombre se la pide. Después obtiene la lista de los modelos que la clave puede usar. Si eso falla, escriba el nombre del modelo.

**Cambiar una clave.** Cámbiela en la entrada y después reinicie su cliente de IA.

**CLIs your models run on** (los CLI que usan sus modelos) muestra cada CLI con su versión. `▶` lo abre, `⤓` lo instala, `⟳` lo actualiza.

## whatCanGoWrong

**Un modelo se queda fuera de las rondas.** Ponga el puntero sobre la etiqueta **cannot review** (no puede revisar) de su tarjeta para leer por qué. Si falta la clave, mire su nombre: debe ser igual que el id del modelo.

**No se pudo leer el almacén.** Abra la ventana de VS Code que tiene CredsForDevs y desbloquee el almacén. Después reinicie el cliente de IA. Si revocó la clave, cree una nueva y péguela.

**El motivo dice que el CLI de creds no está instalado o es demasiado antiguo.** Instálelo de nuevo con el comando de arriba y reinicie el cliente de IA.

**El motivo dice que la entrada no es un JSON válido.** En ese caso no se usa ninguna de sus claves. Busque una comilla o una coma que falte.

**En otro PC falta la clave.** Una exportación de sus ajustes no lleva la clave de acceso a CredsForDevs. Péguela allí de nuevo.
