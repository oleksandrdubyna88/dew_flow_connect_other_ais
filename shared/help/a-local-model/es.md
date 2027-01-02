<!-- en: f638f2d45d40 -->
# Un modelo en su propia máquina como revisor

## whatItIs

Un revisor llamado **local**, respaldado por un motor que corre en esta máquina — Ollama, un vLLM, o cualquier cosa que hable la misma forma compatible con OpenAI. Su lista de modelos es lo que USTED tiene instalado, con el tamaño de parámetros, la cuantización y el tamaño en disco: lo instalado es un hecho sobre su máquina, no una lista que esta extensión pudiera traer consigo.

## why

No cuesta nada por ronda y nada sale del edificio. Eso lo convierte en el revisor que puede permitirse en cada push — y el único que puede usar en un cambio que no tiene permiso de enviar a ninguna parte. Es un revisor de OTRA clase que los alojados, no uno más barato: el panel existe para que los mezcle.

## setup

Añádalo desde **＋ Add a model** en **Models** — se ejecuta en *this machine’s GPU*, la GPU de esta máquina — y la tarjeta se completa sola: el motor se busca en 11434 (Ollama) y 8000 (vLLM), y la lista muestra lo que tiene. Si no se encuentra nada, la tarjeta dice dónde buscó y por qué no salió — rechazado, agotó el tiempo, respondió algo raro — en vez de mostrar una lista vacía.

El campo del endpoint, bajo **Connection**, es para todo lo que la búsqueda no ve: un vLLM en otro puerto, una máquina en la red, un motor detrás de un proxy. Quiere la base compatible con OpenAI, terminada en `/v1` — que **no** es la dirección que abriría en un navegador: Ollama sirve su propia API en la raíz y la compatible bajo `/v1`, y una base sin eso falla en la primera revisión con un 404 que se lee como un problema del modelo.

⟳ vuelve a preguntar al motor. Una búsqueda exitosa se cachea un minuto para que el panel no liste modelos en cada repintado — así que un modelo recién descargado todavía no está ahí; ese botón es para eso.

## usage

**Déle sitio.** Una revisión es el prompt, el plan o el diff y el esquema, todo en una sola petición. Un modelo con una ventana de contexto pequeña rechaza en lugar de responder mal — honesto, y la ronda se gasta igual. Cuando pueda elegir, tome la variante con más contexto.

Esta tarjeta no tiene ▶ ni ⤓, y su ⟳ no es una actualización, porque esos son los botones de una CLI: aquí no hay nada en lo que iniciar sesión, nada que instalar ni actualizar. Aquí ⟳ vuelve a preguntar al motor qué tiene, y el ⇄ de al lado solo aparece en el caso de WSL descrito más abajo. Los tokens SÍ se cuentan — el motor los informa y aparecen en **What each AI has used**, dentro de **Show review rounds** — pero el dinero es un guion: un modelo en su propio hardware no tiene factura por tokens. Cuesta electricidad y una tarjeta ocupada, y este panel no ve ninguna de las dos.

## whatCanGoWrong

**Un endpoint que no está en esta máquina se anuncia en la tarjeta, en rojo.** Cada revisión envía allí el prompt — su plan, sus diffs y el contenido de los archivos alrededor. Para eso sirve un motor remoto, y así es también como el código fuente sale del edificio por accidente, por eso la tarjeta nombra el host y lo que va hacia él. Use solo uno que usted controle.

**En una ventana conectada a WSL, a un motor del lado Windows le estorban DOS cosas.** Está atado a `127.0.0.1` — arránquelo con `OLLAMA_HOST=0.0.0.0`; y `127.0.0.1` de este lado es el loopback propio de WSL, no el host Windows, así que el endpoint debe apuntar a la dirección del host Windows. Cuando el motor responde desde el lado Windows y esta distribución no puede alcanzarlo, a la tarjeta le sale un ⇄ — **Switch WSL to mirrored networking** —, que es la otra salida: le muestra exactamente lo que va a escribir y luego escribe `networkingMode=mirrored` en el `.wslconfig` de Windows, tras lo cual WSL comparte las interfaces del host y `127.0.0.1` es la dirección correcta sin configurar nada más. No puede reiniciar WSL por usted — eso es `wsl --shutdown` desde Windows, y terminaría la distribución en la que corre esta extensión. El ajuste es global para todas las distribuciones, a algunos clientes VPN no les gusta, y pulsar ⇄ otra vez lo deshace.

**Un modelo que el motor ya no lista** se queda en la lista marcado *NOT on this engine any more* — en vez de desaparecer (eso cambiaría su revisor en silencio) o parecer normal (eso enviaría una ronda a un modelo que responde 404).
