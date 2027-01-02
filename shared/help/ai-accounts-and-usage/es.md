<!-- en: f92ccb367714 -->
<!-- words: límite, cuota, uso, consumo, porcentaje, cuánto queda, reinicio, cuenta, correo, plan, suscripción, qué cuenta, AI accounts and usage, claude, codex, antigravity, agy, ssh, hosts -->
# AI accounts and usage: qué cuenta se usa en cada máquina y cuánto queda

## whatItIs

Una pestaña que muestra con qué cuentas de Claude Code, Codex y Antigravity se ha iniciado sesión en sus máquinas, y cuánto queda de cada límite.

![tab] La pestaña, agrupada por servidor. Cada fila es un programa en un host.

Lee los hosts de los terminales que están abiertos en VS Code: los terminales con un nombre como `Creds: <host> / <session>` y sus sesiones guardadas que estén abiertas. En una ventana de Windows, si hay abierto un terminal de WSL de uno de estos dos tipos, también lee WSL: todos los usuarios, incluido root, de cada distribución en marcha.

## why

Con varias máquinas y varias cuentas es difícil recordar qué cuenta se usa en cada sitio. Cuando se alcanza un límite, el trabajo en esa máquina se detiene. Aquí ve en un solo lugar cuánto queda, antes de que eso ocurra.

## setup

No hay que instalar nada. Pulse el icono de la cuenta en la barra de título del panel de terminales, o ejecute **AI accounts and usage** desde la paleta de comandos.

La primera vez, coai hace una pregunta: ¿puede leer estos hosts por ssh, con su configuración y sus claves de ssh? No se lee nada hasta que elija **Allow reading** (permitir la lectura). Después lee cada 10 minutos mientras haya abierto un terminal de esos. El permiso se pide por separado en Windows, en cada distribución de WSL y en cada máquina remota. Los hosts que abra más tarde también se leen.

Una sesión guardada en un servidor solo cuenta si su nombre en creds (la extensión CredsForDevs, que guarda sus servidores) es exactamente el nombre de un `Host` de su configuración de ssh. Un nombre con `*` o `?` no cuenta.

Qué se lee: la versión, la cuenta, el plan y el uso de cada programa. Para obtenerlos, coai inicia un momento `claude`, `codex` y `agy` en el host. Cada uno pregunta a su propio proveedor con su propio inicio de sesión. coai no toma ni muestra sus claves ni sus tokens.

## usage

- Cada número dice lo que **queda**, no lo que se ha gastado. Un guion significa que el host no dio ningún número.
- Deje el puntero sobre el tiempo transcurrido o sobre la hora de reinicio para ver la fecha y la hora exactas.
- **Group by** (agrupar por) muestra los mismos números por **Server** (servidor), por **Claude account** (cuenta de Claude) o por **User** (usuario).
- **Sort by** (ordenar por), o un clic en el título de una columna, cambia el orden.
- **Refresh now** (actualizar ahora) lee de inmediato. Durante el primer minuto después de una lectura no vuelve a leer, y coai se lo dice.
- **Stop the round** (detener las lecturas) borra los números y deja de leer hasta que pulse **Start the round** (reanudar las lecturas). Aquí, «round» es una pasada por todos sus servidores, no una ronda de revisión.
- **Not this host** (este host no) deja de leer un servidor. **Read this host again** vuelve a activarlo.
- **Withdraw the permission** (retirar el permiso) detiene toda la lectura en este PC.

## whatCanGoWrong

**No hay ningún host que leer.** No hay abierto ningún terminal de los que coai tiene en cuenta. Abra uno y pulse **Refresh now**.

**Falta una sesión guardada en un servidor.** Su nombre en creds y el nombre del `Host` en su configuración de ssh no son iguales. Haga que coincidan.

**Solo faltan las sesiones guardadas.** Usted permitió la lectura antes de que se incluyeran las sesiones guardadas. Mantenga abierto el terminal de una, ejecute **CoAI: hosts read over ssh** y elija **Allow the saved sessions too…** (permitir también las sesiones guardadas).

**«jq is missing on this host» (falta jq en este host).** Allí hace falta el programa `jq`. Pulse **Copy install command** (copiar el comando de instalación), si aparece, y ejecute usted el comando en ese host.

**La última lectura falló.** El host no respondió por ssh. La pestaña conserva los números anteriores y muestra de cuándo son. Compruebe que `ssh` a ese host funciona en un terminal.

**«Quota not read» (cuota no leída) en Antigravity.** El comando de la cuota no respondió con números, así que coai dejó de preguntar a ese host. Pulse **Refresh now** si el mensaje dice que entonces volverá a preguntar. Si no, volverá a preguntar cuando Antigravity se actualice allí, o después de pulsar **Read this host again**.

**«runs as root although … is writable by another user» (se ejecuta como root, aunque otro usuario puede escribir en …).** Otro usuario de esa máquina podría sustituir un programa que inicia root. Corrija el propietario y los permisos de esa carpeta.

**La pestaña desaparece después de recargar la ventana.** No vuelve a abrirse sola. Pulse el icono.
