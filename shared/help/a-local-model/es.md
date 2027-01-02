<!-- en: 78efcaa29132 -->
<!-- words: local, modelo local, ollama, vllm, lm studio, gpu, tarjeta gráfica, sin conexión, privado, equipo propio, gratis, endpoint, dirección, puerto, 11434, wsl, mirrored, ventana de contexto -->
# Un modelo en su propio equipo

## whatItIs

Un revisor que funciona en su propio equipo, en Ollama, vLLM u otro motor que entienda el formato de OpenAI. No necesita suscripción ni clave.

![card] Un modelo local en **Models**. coai ha encontrado Ollama y muestra lo que está instalado allí.

## why

Las revisiones no cuestan nada, y lo que el modelo lee no sale de su equipo. Los demás modelos de **Models** siguen enviando lo que leen a sus proveedores. Si hay código que no debe salir de su equipo, desactive todos esos otros modelos. Un modelo local suele ser más débil que los grandes modelos en la nube: sirve para acompañarlos, no para sustituirlos.

Puede revisar planes, código, documentos y funcionalidades, responder a `cons`, responder a las preguntas de `consask` que no necesitan ni sus archivos ni la web, y servir como modelo de **Bugz ranking**, sin el cual Bugz no empieza. No puede responder en un chat.

## setup

- Inicie su motor y descargue en él un modelo.
- Abra **Settings › Models** y pulse **＋ Add a model** (añadir un modelo).
- Elija **Local model (Ollama / vLLM)** en el grupo **This machine's GPU** (la tarjeta gráfica de este equipo).
- Elija el modelo en la tarjeta. La lista es la que da su motor.
- Marque en **Use for** (usar para) lo que hará el modelo.

La tarjeta busca Ollama en el puerto 11434 y vLLM en el puerto 8000 de este equipo. Una revisión sin dirección va al puerto 11434. Si allí no funciona nada, va al puerto 8000, pero solo cuando el motor de ese puerto ofrece el modelo de la tarjeta. Si los dos motores están en marcha, o si su motor usa otro puerto, abra **Connection** (conexión) en la tarjeta y escriba la dirección, por ejemplo `http://127.0.0.1:8000/v1`.

Pulse **✓ Check** (comprobar) para hacerle al modelo una pregunta real.

## usage

No hay que hacer nada más: el modelo participa en la ronda siguiente como cualquier otro.

- `⟳` vuelve a preguntar al motor qué modelos tiene. Púlselo después de descargar un modelo o de iniciar el motor. Si no lo pulsa, coai conserva la última lista durante un minuto.
- **Give up on one answer after, minutes** (minutos de espera por respuesta) le da a un modelo lento más tiempo que a los demás.

Elija un modelo que pueda leer un texto largo de una sola vez. El plan o los cambios, las reglas y el formato de la respuesta se envían en una sola petición. Si no cabe todo, el motor la rechaza. Con **Largest prompt it reads, KiB** (el prompt más grande que lee), en la tarjeta, el modelo queda fuera de las rondas demasiado grandes para él.

**What each AI has used**, en el registro, cuenta sus tokens. El coste aparece en blanco, salvo que escriba un precio propio en **Price**.

## whatCanGoWrong

**La tarjeta dice que no respondió ningún motor local.** Indica los puertos y el motivo. Inicie el motor y pulse `⟳`, o escriba su dirección en **Connection**.

**Todas las revisiones terminan con el error 404.** La dirección termina mal, o el motor no tiene ese modelo. La dirección debe terminar en `/v1`, sin nada detrás.

**Las revisiones se quedan sin tiempo.** Un motor recibe las revisiones de una en una, y las demás esperan. Dele más minutos al modelo, elija uno más pequeño o asígnele menos tareas.

**La tarjeta avisa de que la dirección no está en este equipo.** En ese caso, cada revisión envía a esa máquina su plan, sus cambios y partes de sus archivos. Úsela solo si la máquina está bajo su control.

![away] El aviso sobre una dirección que está en otra máquina.

**El motor funciona en Windows y VS Code está conectado a WSL.** WSL no puede llegar a él en `127.0.0.1`. La tarjeta lo dice y muestra el botón `⇄`. Este botón le enseña primero el resultado y después escribe `networkingMode=mirrored` en el archivo `.wslconfig` de su carpeta de usuario de Windows. Luego ejecute usted `wsl --shutdown` en Windows; esto cierra todas las sesiones de WSL. El ajuste vale para todas las distribuciones de WSL, y algunos programas de VPN no funcionan con él. Para deshacerlo más adelante, borre esa línea de `.wslconfig` y ejecute otra vez `wsl --shutdown`.

**Un modelo aparece marcado con «NOT on this engine any more» (ya no está en este motor).** El motor ya no lo tiene en su lista: se eliminó, o la tarjeta se conecta ahora a otro motor. Elija otro modelo, o descárguelo de nuevo y pulse `⟳`.
