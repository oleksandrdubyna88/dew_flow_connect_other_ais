<!-- en: bf38d20134b3 -->
<!-- words: team server, servidor de equipo, empresa, suscripción, compartido, iniciar sesión, cerrar sesión, cuenta, microsoft, operador, administrador, cuentas libres, límite alcanzado, precio del plan, remoto -->
# Team servers: revisores con la suscripción de la empresa

## whatItIs

Un Team server es una máquina de su empresa que ejecuta Codex, Claude Code y otras herramientas con una suscripción de la empresa. Sus revisiones van allí, y nadie necesita una suscripción propia.

**Setup › Team servers**, en Settings, muestra los servidores que usted usa.

![servers] Un Team server con dos proveedores y los precios de sus suscripciones.

## why

Una sola suscripción sirve para todos los compañeros de trabajo. Usted inicia sesión con su cuenta del trabajo. No tiene que instalar en su máquina ninguna herramienta de los proveedores.

## setup

- Pida la dirección a la persona de su empresa que lleva el servidor.
- Pulse **＋ Add a Team server** (añadir un Team server). Póngale un nombre corto a su gusto y después la dirección. Empieza por `https://`.
- Pulse **Sign in** (iniciar sesión) y entre con su cuenta de trabajo de Microsoft. La primera vez, coai le pide que confirme la aplicación que usa el servidor.
- Vaya a **Models** y pulse **＋ Add a model** (añadir un modelo). Elija el servidor en **A Team server** y después el proveedor que quiera.

Si no se puede conectar con el servidor mientras lo añade, coai se lo dice y ofrece **Add it anyway** (añadirlo de todos modos).

## usage

Cada servidor muestra su cuenta, el estado del servidor y cuántas cuentas de cada proveedor están libres:

- «codex: 2 of 3 ready, 1 cooling down» (2 de 3 listas, 1 en pausa): las revisiones funcionan ahora.
- «claude: all 2 rate-limited, they come back by themselves» (las 2 han llegado al límite y vuelven solas): espere. Si se sabe la hora, también aparece.
- «all 2 signed out — the operator must sign them in» (las 2 sin sesión; el operador debe iniciarla) o «no accounts — ask the operator» (no hay cuentas; pregunte al operador): avise a la persona que lleva el servidor.

**Sign out** (cerrar sesión) termina su sesión y borra de este equipo el inicio de sesión. **Remove** (quitar) hace lo mismo y olvida el servidor. Si algunos de sus modelos funcionan en él, coai pregunta si debe quitarlos también.

**Si usted es administrador del servidor**, una línea dice qué versión está publicada y si la suya es más antigua. Un Team server se actualiza en su propia máquina, no desde aquí. **Show review rounds** (mostrar las rondas de revisión) tiene entonces también la pestaña **Team server**, con el uso de cada persona.

**Precios de las suscripciones.** Después de iniciar sesión, puede escribir aquí cuánto cuesta al mes una suscripción del servidor, en dólares estadounidenses. Pulse **Save price** (guardar el precio). `0` lo quita. El precio solo se usa en la pestaña **Team server**, para mostrar qué parte de la suscripción consume una ronda. Solo aparece allí si coai puede contar a todos los que usan esa cuenta. Nunca se suma a otros costes.

## whatCanGoWrong

**Toda revisión que se envía allí sale de su equipo.** Lleva su plan, sus cambios y partes de sus archivos. La página indica el host de cada servidor. Pregunte en su empresa si eso está permitido para su proyecto.

**La línea dice «Not signed in» (sin sesión iniciada).** Pulse **Sign in**. Si a continuación aparece un motivo, por ejemplo que la sesión caducó, inicie sesión de nuevo. Use su cuenta del trabajo: una cuenta personal se rechaza.

**La línea dice que ha iniciado sesión en otro lado de este equipo.** Por ejemplo, inició sesión desde Windows y ahora usa VS Code en WSL. Pulse **Sign in** también en esta ventana.

**La página dice que el servidor usa una versión anterior de la API.** Las revisiones se siguen enviando, pero las respuestas pueden leerse mal. El servidor debe actualizarlo la persona que lo lleva.

**Un modelo de un servidor que ya quitó sigue en Models.** Usted eligió **Remove the server only** (quitar solo el servidor). Ese modelo ya solo puede fallar: quite su tarjeta, o añada el servidor de nuevo.

**Un modelo del servidor no lo hace todo.** Puede revisar planes, código y documentos. En su tarjeta no se puede marcar **chat**; en un chat solo responde si era su modelo de chat antes de que Settings tuviera la pestaña **Models**. No puede revisar las pruebas, una funcionalidad entera ni las variantes de los controles de diseño y de arquitectura, y no puede responder a `cons` ni a `consask`. Conserve otro modelo para eso.
