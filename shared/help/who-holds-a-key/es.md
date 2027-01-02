<!-- en: 7e5a4c06602c -->
<!-- words: clave de administración, admin key, clave de contribuidor, contributor key, revocar, emitir, crear una clave, administrador, claves antiguas, settle, servidor de recogida, ingest server -->
# Quién tiene una clave del servidor de Bugz

## whatItIs

Esta página es para el administrador de un servidor de Bugz. Muestra las claves que usan las personas para enviar fallos a ese servidor. Aquí puede crear una clave nueva y anular una antigua.

## why

Con una clave, alguien puede añadir pares a su colección. Conviene saber qué claves existen y para qué es cada una, y anular la que ya no haga falta.

## setup

Necesita la dirección del servidor y la clave de administración:

- Abra la sección **Bugz** de la barra lateral y pulse **Set the ingest server…** (definir el servidor de recogida).
- Ejecute **ConnectOtherAIs: Set the bugs admin key** desde la paleta de comandos y escriba la clave. La persona que lleva el servidor define en él sus claves de administración y puede darle una.

La clave de administración se queda en el almacén de secretos de VS Code en este PC.

## usage

Pulse **Who holds a key** (quién tiene una clave) en la sección **Bugz**.

![keys] Tres claves: dos en vigor y una revocada

Cada fila muestra para qué es la clave, si está en vigor o revocada, el mes de su último uso, cuántos pares envió y cuántos de ellos no ha comprobado nadie todavía en el servidor (**Waiting**, en espera). Las claves de administración no están en la lista.

- **Para crear una clave,** pulse **Issue a key** (emitir una clave) y escriba para qué es, por ejemplo «taller del martes». La nota se guarda en el servidor, así que no escriba el nombre ni la dirección de una persona. Pulse **Copy the key** (copiar la clave) y désela a la persona de una forma segura.
- **Para anular una clave,** pulse **Revoke** (revocar) en su fila. Antes se le pide confirmación. Tiene efecto enseguida y no se puede deshacer. Los pares que se enviaron con la clave se conservan.
- **Refresh** (actualizar) lee la lista de nuevo y va a las claves más nuevas. **Next** (siguiente) y **Back** (atrás) pasan de página.

Una clave nueva se queda en la página hasta que la copie, incluso si cierra VS Code. Antes de eso no puede crear otra. Después de copiarla, nadie puede verla otra vez. Si al final no la necesita, pulse **Discard and revoke it** (descartarla y revocarla).

![new-key] Una clave nueva que todavía no se ha copiado

**Claves de una versión antigua.** Cada clave pertenece a un servidor. Las versiones antiguas guardaban las claves sin la dirección de su servidor, tanto la de administración como la de contribuidor. Esas claves no se usan ni se envían. Un mensaje le avisa de ellas. Ejecute **ConnectOtherAIs: Settle old Bugz keys** y elija:

- **Adopt them for** (asignarlas a) su servidor, si las emitió ese servidor y usted nunca usó otro.
- **Discard them** (descartarlas), en caso de duda. Esto solo las borra en este PC. En el servidor siguen siendo válidas hasta que se anulen allí. Pida una clave de administración nueva a quien lleve el servidor.

## whatCanGoWrong

- **The server did not accept this key.** (el servidor no aceptó esta clave). La clave es incorrecta, se revocó, o en el servidor no hay definida ninguna clave de administración. El servidor no dice cuál de las tres cosas ocurre. Compruebe la clave y después mire el registro del servidor.
- **The server could not be reached.** (no se pudo acceder al servidor). Compruebe la dirección y su red, y pulse **Try again** (intentar de nuevo).
- **The key was not sent anywhere.** (la clave no se envió a ningún sitio). Falta la dirección, o no es segura. Debe empezar por `https://`, para que nadie pueda leer la clave por el camino. Ponga la dirección correcta en la sección **Bugz** y abra la página de nuevo.
- **A key may have been issued and never reached this machine.** (puede que se haya emitido una clave que nunca llegó a este equipo). La conexión se cortó mientras se creaba la clave. Mire la fila más nueva. Si tiene su nota y nadie tiene esa clave, revóquela. Pulse **I have checked the list** (he comprobado la lista) y cree una clave nueva.
- **Too many requests.** (demasiadas peticiones). El servidor limita la frecuencia de las peticiones. Espere el tiempo que dice la página y pulse **Try again**.
- **No se pueden asignar las claves antiguas.** En esta ventana no hay ningún servidor definido. Defínalo primero y ejecute el comando otra vez.
