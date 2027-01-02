<!-- en: fd6d70a18dfe -->
# Bajo el capó: qué pasa cuando un revisor falla

## whatItIs

Seis desenlaces con nombre, y nunca un cero silencioso: respondió, agotó el tiempo, terminó con código distinto de cero, chocó con un límite, no pudo arrancar, o respondió algo que no se puede parsear. Una ronda que pasó con cuatro revisores de seis lo dice así, con nombres.

## why

Un panel que no revisó no es un panel que aprobó. Cada ronda incompleta se informa como incompleta, y la frase sobre los revisores nombra quién falló y por qué.

## setup

Nada que configurar. Un revisor con límite de peticiones se reintenta una sola vez tras una pausa — salvo que el proveedor haya dicho que el límite es DIARIO, y eso no lo cura ningún reintento.

**Al proveedor que dice CUÁNDO vuelve su cuota se le cree.** Antigravity responde *Resets in 88h49m9s*: si eso queda más allá de lo que le resta al límite de tiempo del propio revisor, no se reintenta en absoluto — un lanzamiento, y el rechazo con las palabras del proveedor. Una espera corta dentro del límite se sigue esperando. El momento se escribe en el registro de gastos, y la fila del proveedor en el bloque **Rounds** y su tarjeta de modelo dicen *quota out — resets in 89 h (Wed 04:49)* hasta que pasa esa hora o una ejecución posterior de la fila responde. En un Team server la cuenta queda aparcada hasta entonces: la vista Team servers dice *all 2 rate-limited, they come back by themselves — the first in 89 h (…)*, y una revisión en cola detrás de ella dice, tras su puesto en la cola, cuándo vuelve la primera cuenta.

## usage

Un fallo lleva las propias palabras de la CLI, elegidas por contenido y no por posición: la primera línea que anuncia un error, saltándose los marcos de pila y los banners de versión. Para cinco fallos conocidos — CLI retirada, directorio no confiable, binario ausente para la plataforma — se dice QUÉ HACER y después la línea propia de la CLI que lo dijo, sin secretos (entera en el libro de registro y en el log, cortada a 160 caracteres en la frase del panel).

## whatCanGoWrong

Una respuesta que no se pudo parsear se guarda en disco bajo `unparseable/` dentro del directorio de datos, y el fallo nombra el fichero. Esto nació porque esa misma respuesta, reproducida a mano, pasaba sin problemas: el mensaje nombraba un síntoma imposible de investigar.
