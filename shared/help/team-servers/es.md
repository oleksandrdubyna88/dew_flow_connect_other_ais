<!-- en: b486a8584bc8 -->
<!-- words: team server, servidor de equipo, empresa, suscripción, compartido, iniciar sesión, cerrar sesión, cuenta, microsoft, operador, administrador, cuentas libres, límite alcanzado, precio del plan, remoto, versión de la cli, actualizar la cli, versión nueva, volver a la versión anterior, modelos ofrecidos, modelo predeterminado, cli version, update cli, offered models -->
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

**Si usted es administrador del servidor**, una línea dice qué versión está publicada y si la suya es más antigua. El Team server en sí se actualiza en su propia máquina, no desde aquí. **Show review rounds** (mostrar las rondas de revisión) tiene entonces también la pestaña **Team server**, con el uso de cada persona.

**Las CLI del servidor.** La tarjeta muestra la versión de cada CLI que funciona en el servidor. Una flecha amarilla indica una versión más nueva que el proveedor ya ha publicado.

Un administrador las ve en una tabla, con el botón **Update** (actualizar). El servidor instala la versión nueva junto a la anterior y la prueba con una revisión real, que gasta un poco de la suscripción. Mientras tanto, las demás revisiones siguen con la versión anterior. Si algo falla, se queda la anterior. **Go back to** (volver a) recupera la versión previa. Puede cerrar la página: la actualización continúa, y verá sus pasos cuando vuelva.

![clis] Se está actualizando codex. Las revisiones siguen con la versión anterior.

**Los modelos que ofrece el servidor.** Un administrador puede pulsar una línea debajo de **Models that this server offers** (modelos que ofrece este servidor), por ejemplo **codex (GPT): 2 offered**. Marque los modelos que puede usar el equipo. Si falta un nombre, escríbalo y pulse **Add** (añadir). El modelo señalado como **default** (predeterminado) es el que recibe quien añade este servidor a sus modelos, y también el que prueba una CLI nueva. Nada cambia hasta que pulse **Save the codex list** (guardar la lista de codex). Desde entonces, la lista nueva vale para todos los que usan el servidor.

![models] La lista de codex, con un nombre añadido y todavía sin guardar.

**Precios de las suscripciones.** Después de iniciar sesión, puede escribir aquí cuánto cuesta al mes una suscripción del servidor, en dólares estadounidenses. Pulse **Save price** (guardar el precio). `0` lo quita. El precio solo se usa en la pestaña **Team server**, para mostrar qué parte de la suscripción consume una ronda. Solo aparece allí si coai puede contar a todos los que usan esa cuenta. Nunca se suma a otros costes.

## whatCanGoWrong

**Toda revisión que se envía allí sale de su equipo.** Lleva su plan, sus cambios y partes de sus archivos. La página indica el host de cada servidor. Pregunte en su empresa si eso está permitido para su proyecto.

**La línea dice «Not signed in» (sin sesión iniciada).** Pulse **Sign in**. Si a continuación aparece un motivo, por ejemplo que la sesión caducó, inicie sesión de nuevo. Use su cuenta del trabajo: una cuenta personal se rechaza.

**La línea dice que ha iniciado sesión en otro lado de este equipo.** Por ejemplo, inició sesión desde Windows y ahora usa VS Code en WSL. Pulse **Sign in** también en esta ventana.

**La página dice que el servidor usa una versión anterior de la API.** Las revisiones se siguen enviando, pero las respuestas pueden leerse mal. El servidor debe actualizarlo la persona que lo lleva.

**No hay botón Update, o no se pueden marcar los modelos.** La tarjeta dice por qué. Quizá usted no es administrador del servidor, o el servidor es demasiado antiguo. O quien lleva el servidor no ha permitido cambios desde aquí: están desactivados hasta que en su máquina se ponga `Coai__RemoteManagement=true`. El archivo `deploy/README.md` de coai lo describe, junto con lo que necesitan las actualizaciones. Hasta entonces, un administrador puede copiar el comando y ejecutarlo en el servidor.

**La tarjeta dice «Not updated» (no actualizado).** Al lado está el motivo, y la versión anterior sigue en uso. Pulse **Try again** (intentarlo de nuevo), o envíe el motivo a la persona que lleva el servidor.

**La tarjeta dice que la lista cambió después de que usted la abriera.** Mientras tanto la guardó otra persona. La tarjeta indica qué se añadió y qué desapareció, y conserva sus marcas. Revíselas una vez más y guarde.

**Un modelo de un servidor que ya quitó sigue en Models.** Usted eligió **Remove the server only** (quitar solo el servidor). Ese modelo ya solo puede fallar: quite su tarjeta, o añada el servidor de nuevo.

**Un modelo del servidor no lo hace todo.** Puede revisar planes, código y documentos. En su tarjeta no se puede marcar **chat**; en un chat solo responde si era su modelo de chat antes de que Settings tuviera la pestaña **Models**. No puede revisar las pruebas, una funcionalidad entera ni las variantes de los controles de diseño y de arquitectura, y no puede responder a `cons` ni a `consask`. Conserve otro modelo para eso.
