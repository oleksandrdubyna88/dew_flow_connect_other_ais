<!-- en: 1ebe1faf30d1 -->
# Team servers: revisores con la suscripción de la empresa

## whatItIs

**Setup › Team servers**, en Settings, enumera los Team servers que conoce esta máquina, una fila por cada uno, y **＋ Add a Team server** añade otro. Una fila es el nombre y la dirección del servidor, la cuenta con la que ha iniciado sesión — o *no account* —, una frase que dice cómo están las cosas, cuántas cuentas tiene libres cada uno de sus proveedores, una línea que nombra el host al que va cada revisión enviada allí, y dos botones: **Sign in** o **Sign out**, y **Remove**.

## why

Un Team server ejecuta las CLI de los proveedores en una sola máquina, con una sola suscripción de la empresa, de modo que nadie necesita una suscripción propia. Todo lo que necesita saber antes de confiarle una revisión — quién es usted para él, si está en marcha, si tiene una cuenta libre y adónde va su código — es una propiedad de ese servidor y no de un modelo concreto, así que se dice una vez, aquí, en lugar de repetirse en cada tarjeta de Models.

## setup

**＋ Add a Team server** pregunta dos cosas: un nombre corto, que es suyo y solo sirve para mostrarse, y su dirección. Después pulse **Sign in** e inicie sesión con su cuenta de trabajo; mientras eso ocurre, la fila dice *Signing in…* y sus botones están desactivados, para que un inicio de sesión lento no pueda confundirse con uno que no hizo nada. Una vez dentro, la fila pregunta al servidor qué ofrece, y sus proveedores aparecen en **＋ Add a model**, en Models.

## usage

**La frase bajo la cuenta dice cómo están las cosas.** *Not signed in.* es el caso simple. *<account> is signed in on another side of this machine — press Sign in to use it here* significa, por ejemplo, una ventana de Windows y otra de WSL, y que este lado todavía no ha iniciado sesión por sí mismo. *Signed in. Asking what it offers…* pasa a ser *Signed in. Server <version>.* en cuanto el servidor ha respondido. Un problema se dice con las propias palabras del servidor, y cuando la fila muestra una respuesta anterior termina en *— showing what it last said*.

**Una línea por proveedor cuenta sus cuentas**: *codex: 2 of 3 ready, 1 cooling down*; *no accounts — ask the operator*; *all 3 signed out — the operator must sign them in*; *all 3 rate-limited, they come back by themselves*. Esa es la diferencia entre una espera y una avería, antes de que una ronda la descubra por usted.

**Sign out** termina su sesión en el servidor. **Remove** pregunta primero: cierra su sesión, borra el token de esta máquina y olvida el servidor, y cuando todavía hay modelos de Models que se ejecutan en él, los nombra y ofrece **Remove it and N reviewers** o **Remove the server only**; su historial de gasto se conserva en ambos casos.

Un administrador del servidor ve una línea más: qué versión de Team server está publicada y si este la ejecuta. No hay botón de actualizar ni puede haberlo: un Team server se despliega en su propia máquina, no se descarga en esta. Lo que ha gastado un Team server está en **What each AI has used**, en un bloque propio — y, para su administrador, en la pestaña **Team server** de la misma página, persona por persona.

**Precios de suscripción.** Bajo los servidores, *Subscription prices* tiene una casilla por proveedor de cada servidor en el que ha iniciado sesión: lo que le cuesta al mes el plan de esa cuenta, en dólares estadounidenses — se escribe una vez, porque una suscripción sirve a todos los modelos que lleva. **Save price** lo guarda y 0 lo quita. Cualquier cosa que no sea un número de dólares, cero o más, se rechaza justo bajo su casilla con el motivo, lo escrito se queda en la casilla y no se guarda nada. El precio se usa en un solo lugar: en la pestaña **Team server**, como *≈ $0.11 of your plan per round* junto al propio indicador del proveedor — una parte de un plan fijo, nunca una factura y nunca sumada a la estimación ~$ — y solo mientras se muestre a su lado la cifra de rondas por 1 %. La parte del plan aparece solo junto a la cifra SEMANAL de rondas por 1 % (la ventana de 7 días), nunca junto a las cifras de 5 h o 24 h, y queda oculta siempre que la cifra semanal esté oculta.

## whatCanGoWrong

**Cada revisión enviada a un Team server sale de esta máquina**, y la fila lo dice en una frase que nombra el host: su plan, sus diffs y el contenido de los archivos que los rodean. Que sea el servidor de la propia empresa no lo hace menos cierto.

**Un aviso de que el servidor habla una versión más antigua de la API** significa que esta extensión necesita un Team server más nuevo que el que responde. Es un aviso y no un rechazo — las revisiones siguen saliendo —, pero una mitad puede leer mal a la otra, y el remedio es actualizar el Team server, que es trabajo de su operador.

Quitar un servidor no quita los modelos que se ejecutan en él salvo que usted lo elija; un modelo que sigue apuntando a un servidor que ya no está solo puede fallar. Si el cierre de sesión falla, se le dice, y la eliminación sigue adelante: un archivo de token que sobrevivió a una eliminación es una credencial que nadie vigila.
