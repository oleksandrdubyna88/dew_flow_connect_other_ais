<!-- en: 42965dd496e7 -->
# Roles propios: revisar algo que no es código

## whatItIs

Un rol de revisión es un revisor con una pregunta. Este producto trae cinco: crítica del plan, convenciones, arquitectura, seguridad y fiabilidad, rendimiento y UX-DX. **Los roles que usted añade son suyos**, con nombres en su idioma y las preguntas que usted quiere que se hagan.

La puerta a su alrededor no cambia. Las mismas rondas, el mismo umbral, los mismos hallazgos con las mismas categorías, el mismo veredicto. Lo que cambia es qué se le pregunta a un revisor, y eso es el prompt que usted escribe.

## why

Los cinco que vienen de fábrica son los cinco que quiere un programador. Quien contrasta requisitos con una especificación, lee currículos o repasa la descripción de un producto antes de publicarla necesita otra pregunta, y nadie puede preverlas todas de antemano. Por eso es una lista que usted edita y no una lista que nosotros entregamos.

## setup

Los roles se editan en **Reviews › Roles & prompts**; **Edit roles…**, bajo las etapas en **Reviews › Stages**, salta allí. Pulse **Add a role**, bajo la etapa de código, póngale nombre y escriba su prompt general: la pregunta que se hace cuando no se ha elegido otra cosa. Añada más prompts para preguntas más estrechas; el selector de **Reviews › Prompts per round** los ofrece uno por ronda.

Los cinco roles de fábrica están en el mismo sitio. Puede reescribir el texto de cualquiera de sus prompts y añadirles prompts propios; no puede renombrarlos, moverlos a la otra etapa ni borrar lo que traen, porque sus nombres ya son claves en sus ajustes, en las sesiones abiertas y en cada ronda registrada, y el servidor de revisión no lee ninguna de esas cosas de su configuración: un sitio que le dejara cambiarlas mostraría algo que ninguna ronda hará.

**El identificador se genera por usted** y se muestra bajo el nombre. Así se llama su rol en el ajuste, en el archivo de sesión y en la base de datos, de modo que después no cambia: renombre el rol tantas veces como quiera.

**Como mucho cinco roles activos por etapa.** Un sexto no se puede marcar; desactive uno antes. Un rol que añada nace desactivado —aún no tiene pregunta— y no se puede activar mientras haya cinco activos: lo que muestra Roles & prompts es lo que se ejecutará. Un rol desactivado permanece en Roles & prompts con todo lo que usted escribió en él.

## usage

Todo en Roles & prompts se guarda un momento después de que deje de escribir. El TEXTO de un prompt se escribe en un archivo junto a sus demás datos de coai, que es de donde el servidor siempre ha leído las sustituciones de prompts: un prompt reescrito sobrevive a una actualización, y borrar el archivo devuelve lo que el producto trae.

**Un rol para algo que no es una tarea de programación** lo ejecuta `review_document`, la puerta de documentos, cuando su etapa es *Code review*: lee un DOCUMENTO en lugar de un diff, y Roles & prompts lo archiva bajo **Document stage**. En la etapa de plan o en la de funcionalidad, un rol así se conserva y no participa en ninguna ronda: no hay puerta de plan para un trabajo que no es programación, y una revisión de funcionalidad lee código. Roles & prompts lo dice en el propio rol.

**Roles & prompts, control por control.** Cuatro grupos con encabezado — **Plan stage**, **Code stage**, **Document stage** y **Feature stage** —, uno por clase de ronda, y cada rol está en aquel donde lo ponen su etapa y su clase. Un rol se abre en su **Name**, un selector **Stage** (Plan review, Code review o Feature review), **A programming task** y **Active**. *Active* es el ÚNICO interruptor del rol: sin marcar, no participa en ninguna ronda, y su recuadro en **Reviews › Stages** dice dónde está el interruptor. Debajo, cada prompt es una fila de tres: lo que muestra el selector, la ayuda emergente del selector y el texto. En un prompt de fábrica los dos primeros son fijos y **Restore** vuelve a quitar su texto; en un prompt propio los tres son suyos y **Remove** lo quita. **Add a prompt** añade uno a ese rol, y **Remove this role** — ofrecido solo en un rol propio — quita el rol.

**Quitar un rol pregunta primero** y se lleva consigo los prompts que usted escribió en él: la fila se puede volver a teclear, los párrafos de debajo no.

**Un borrado del que el servidor aún no se ha enterado aparece arriba de Roles & prompts**, con el motivo, y sus prompts se conservan hasta que el servidor lo tenga. Se ofrece **Reload Window** cuando el motivo es que el espejo de ajustes de esta ventana se ha retirado: una compilación más nueva es dueña del archivo de ajustes, y recargar es cómo esta ventana pasa a ser esa compilación. **Finish the deletion anyway** borra los prompts ya, y dice lo que cuesta antes de que lo pulse: el servidor puede seguir ejecutando el rol sin su texto hasta que sus ajustes se pongan al día, y las rondas contra él se quejarán cada vez.

## whatCanGoWrong

**Un `coai-mcp` anterior a 0.19.0 no lee sus roles en absoluto.** Es la versión que aprendió a hacerlo: por debajo, los roles están en el panel y en ninguna ronda — nada falla y nada lo dice, por lo que Roles & prompts muestra un aviso con la versión que usted tiene. Actualice el servidor en **Setup › MCP server**.

**Un Team server ejecuta los roles que configuró su operador.** Trae los mismos cinco y su operador puede añadir más: `Coai:ExtraRoles` en el servidor, o `Coai:AllowAnyRole` para aceptar cualquier identificador de rol VÁLIDO, lo haya nombrado quien lo haya nombrado. El panel pregunta a cada servidor configurado qué roles ejecuta y lo dice junto al rol, ANTES de una ronda en lugar de en su resultado: *work runs Architecture, Conventions — not Requirements we wrote*. Un servidor demasiado antiguo para que se le pregunte, o uno al que no se pudo llegar, sigue ejecutando los cinco de fábrica; y la frase dice cuál de los dos casos ocurrió, porque uno se arregla actualizando un servidor y el otro mirando la red.

**Dos lados, dos conjuntos de roles.** Con *This side* activado, sus roles pertenecen al lado en el que trabaja, como las rondas y los umbrales. Los archivos de prompt no: una pregunta que usted escribió es una pregunta, la haga donde la haga.
