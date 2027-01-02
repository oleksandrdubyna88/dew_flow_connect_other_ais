<!-- en: 75b7e04511d4 -->
<!-- words: modelo, proveedor, vendor, revisor, catálogo, tarjeta, añadir, codex, claude, antigravity, gemini, mistral, vibe, kimi, grok, qwen, deepseek, openrouter, api, endpoint, dirección, precio, esfuerzo, effort, thinking, modo rápido, fast mode, streaming, límite de tiempo, tamaño del prompt, cli, iniciar sesión, instalar, actualizar, migrar, restaurar -->
# Después: elija los modelos que revisan

## whatItIs

**Models**, la primera pestaña de Settings, muestra todos los modelos que coai puede usar. Cada modelo es una tarjeta, y la tarjeta dice para qué se usa.

![card] Una tarjeta: para qué se usa el modelo y cómo responde.

La misma lista sirve para todo: las revisiones, los consejos a una IA atascada (`cons`), las preguntas antes de que le lleguen a usted (`consask`), el chat y Bugz. Puede añadir un mismo modelo varias veces con ajustes distintos.

## why

Un modelo no ve sus propios errores. Un modelo de otro proveedor los ve a menudo. Si dos proveedores señalan el mismo problema, lo más probable es que sea real. Por eso conviene usar al menos dos.

## setup

Una instalación nueva tiene dos modelos: Codex y Antigravity. Para añadir otro, pulse **＋ Add a model** (añadir un modelo) y elija dónde funciona:

- **A CLI on this machine** (un programa de línea de comandos en este equipo): Codex, Antigravity, Claude Code, Mistral Vibe, Kimi Code. Usa su propia suscripción y su propio inicio de sesión. DeepSeek y OpenRouter también están en este grupo: funcionan a través del CLI de Codex, pero con una clave.
- **An API key** (una clave de API): xAI, Alibaba Model Studio o cualquier otro servicio que funcione como la API de OpenAI. La clave se queda en CredsForDevs. El artículo sobre las claves de proveedores explica cómo.
- **This machine's GPU** (la tarjeta gráfica de este equipo): un modelo que funciona en Ollama o vLLM.
- **A Team server**: la suscripción de su empresa.

Después marque en **Use for** (usar para) lo que hará el modelo: **reviews plans** (revisar planes), **reviews code** (código), **reviews documents** (documentos), **reviews features** (funcionalidades), **cons**, **consask**, **chat**, **Bugz ranking** (ordenar los hallazgos de Bugz). Si un modelo no puede hacer algo, la casilla está en gris y la tarjeta dice por qué. Un modelo que revisa código también revisa las pruebas. Un modelo que revisa planes también revisa los dibujos de los controles de diseño y de arquitectura. Los modelos de un Team server no hacen ninguna de estas dos cosas.

**Prepare un CLI** con los tres botones de su tarjeta. Cada uno abre un terminal. Para instalar o actualizar, pulse Enter allí: el comando ya está escrito.

- `▶` abre el CLI. Inicie sesión allí.
- `⤓` instala el CLI. En Windows, reinicie después VS Code para que encuentre el programa nuevo.
- `⟳` lo actualiza. Una etiqueta en la tarjeta avisa cuando hay publicada una versión más nueva.

## usage

**Pruebe un modelo.** **✓ Check** (comprobar) envía al modelo una pregunta real. Es una consulta que se paga, así que coai le pregunta antes. Después, una etiqueta en la tarjeta dice si respondió y, si no, por qué.

**Copie una tarjeta** con **⧉ Duplicate** (duplicar), por ejemplo para tener el mismo modelo con otro esfuerzo. Haga clic en el nombre, arriba en la tarjeta, para cambiarlo. El interruptor a la izquierda del nombre desactiva un modelo y conserva sus ajustes. `✕` lo quita.

**Encuentre una tarjeta** con el cuadro de búsqueda, **Runs on** (dónde funciona) y los botones de filtro. Los modelos desactivados están ocultos hasta que marque **Show switched-off models** (mostrar los modelos desactivados).

![filters] El cuadro de búsqueda y los filtros, encima de las tarjetas.

**Ajuste cómo responde.** Lo que ofrece una tarjeta depende del modelo.

- **Model**: el modelo de este proveedor. Elija **another model…** (otro modelo) para escribir usted un id. Un modelo con clave de API tiene el botón `≡`, que trae la lista de los modelos que su clave puede usar.
- **Effort** (esfuerzo): cuánto tiempo piensa el modelo. En Antigravity el esfuerzo forma parte del nombre del modelo. Algunos modelos con clave de API tienen además un interruptor **thinking** (razonamiento) y un enlace para volver al valor predeterminado.
- **Give up on one answer after, minutes** (minutos de espera por respuesta): un límite de tiempo solo para este modelo. Si lo deja vacío, se usa el límite de **Reviews › Limits**. Un modelo con clave de API tiene en su lugar **max review time (minutes)** (tiempo máximo de revisión). Una tarjeta de estas solo muestra estos campos cuando `coai-mcp` ya ha informado sobre el modelo.
- **Largest prompt it reads, KiB** (el prompt más grande que lee): si el texto de una ronda es mayor, este modelo no participa en ella, y la respuesta lo dice. Si lo deja vacío, no hay límite.
- **Fast mode** (modo rápido): para Codex en su propio servicio y para algunos modelos Opus de Claude. **Off** pide el nivel estándar. **On** pide el nivel rápido, que cuesta entre 2 y 2,5 veces el precio normal. **As the CLI is set** lo deja como esté en el CLI.
- **stream the answer** (recibir la respuesta poco a poco): solo para un modelo con clave de API. Algunos modelos solo responden así. También ayuda cuando un servidor intermedio corta las conexiones que pasan mucho tiempo en silencio.
- **System prompt**: sus propias instrucciones para este modelo, 8192 bytes como máximo. Lo normal es dejarlo vacío.

**Connection** (conexión) contiene la dirección de un servicio, su **dialect** (formato de la API) y la ruta de un CLI. Deje la ruta vacía y coai encontrará el programa por sí mismo. En WSL puede encontrar por error el programa de Windows; en ese caso, escriba la ruta del programa de Linux.

**Price** (precio) se indica en dólares por millón de tokens. Si lo deja vacío, se usa el precio de lista publicado, si lo hay. coai solo lo usa para calcular costes, y marca esas cantidades con `~`. Si el propio proveedor informa del coste, se muestra ese número. Un Team server no tiene precio aquí.

**Sus ajustes de antes del catálogo.** Las versiones antiguas guardaban los revisores, los consultores y los modelos de chat en listas separadas. coai los pasó a **Models** por sí mismo. Para deshacerlo, ejecute **ConnectOtherAIs: Restore settings from before the catalog**. Muestra los ajustes que va a cambiar y pide confirmación una sola vez.

## whatCanGoWrong

![refused] `coai-mcp` no puede usar este modelo. Ponga el puntero sobre la etiqueta **cannot review** para leer por qué.

**La tarjeta dice «cannot review» (no puede revisar).** Lo más habitual es que el CLI no esté instalado, que no tenga la sesión iniciada o que falte una clave.

**Un modelo no se puede desactivar ni quitar.** Es el único que revisa planes o código. Primero active otro para eso. Si quita un modelo que usan `cons` o `consask`, elija allí otro.

**✓ Check está en gris.** Todavía hay una comprobación en marcha, o el modelo no se puede comprobar así: un modelo de un Team server o el CLI de Gemini, ya retirado. Si su `coai-mcp` es demasiado antiguo para este tipo de modelo, el texto emergente dice qué versión necesita.

**Vibe o Kimi no funciona.** coai solo los usa en Windows y en WSL2.

**Kimi responde que está ocupado.** Cierre el Kimi que tenga abierto usted. Todas las revisiones de una misma tarjeta de Kimi van una tras otra. Si la tarjeta muestra **Clear the stuck Kimi marker** (borrar la marca atascada de Kimi) y no hay ningún Kimi en marcha, púlselo.

**Vibe dice en Windows que la ruta de su carpeta es demasiado larga.** Vibe y Kimi guardan los archivos de sus sesiones en una carpeta propia. Cree una carpeta con una ruta corta en un disco local, por ejemplo `C:\vh`, y escríbala en **Vibe and Kimi homes folder**, en **Cons & consask › Cons**.

**Kimi se niega a iniciarse porque la carpeta de su inicio de sesión está en un almacenamiento de red.** Otra máquina podría cerrarle la sesión. Mueva la carpeta a un disco local. Si nunca usa Kimi en otra máquina, marque **Allow a Kimi sign-in on network storage** (permitir que el inicio de sesión de Kimi se guarde en un almacenamiento de red) en **Connection**, en la tarjeta.

**No se pueden añadir más modelos.** En la lista caben 64 como máximo.
