<!-- en: 5a76db82e518 -->
<!-- words: rol, rol propio, prompt, pregunta, personalizado, currículum, requisitos, documento, etapa, editar roles, edit roles, pruebas, puerta, control, restaurar, reescribir, pregunta para un revisor -->
# Roles de revisión: sus propias preguntas, y sus propias palabras en las nuestras

## whatItIs

Un rol de revisión es una pregunta que recibe un revisor, por ejemplo «¿Es seguro este cambio?». coai trae once roles. Usted puede reescribir sus preguntas, desactivarlos y añadir roles propios.

Los roles están en **Reviews › Roles & prompts**. **Edit roles…** (editar roles), en **Reviews › Stages**, abre el mismo lugar, y también el comando **ConnectOtherAIs: Edit review roles**.

![role] Un rol que añadió una persona, con su propia pregunta.

## why

Los roles que trae coai preguntan lo que los programadores suelen querer saber. Usted puede necesitar otra cosa: comprobar si un texto cumple una lista de requisitos, comparar candidaturas para un puesto, leer la descripción de un producto antes de publicarla. Entonces escribe usted la pregunta.

Las rondas, los límites y los veredictos funcionan igual con sus roles. Solo cambia la pregunta.

## setup

**Añadir un rol:**

- Pulse **Add a role** (añadir un rol) en **Code stage** (etapa del código). El rol nuevo está desactivado. Haga clic en su nombre para abrirlo.
- Escriba su nombre en **Name**.
- Elija su etapa en **Stage**.
- Deje marcado **A programming task** (una tarea de programación) si el rol lee código. Desmárquelo si el rol lee documentos.
- Escriba la pregunta en el cuadro grande de su primer prompt. Si no hay ningún cuadro, pulse **Add a prompt** (añadir un prompt).
- Marque **Active** (activo).

**Cada etapa tiene sus roles:**

- **Plan stage** (etapa del plan): Plan review.
- **Code stage** (etapa del código): Conventions, Architecture, Security & reliability, Performance & UX-DX.
- **Document stage** (etapa de documentos): The document, Summary. Aquí van sus roles para documentos: elija la etapa **Code review** y desmarque **A programming task**. El rol pasa entonces a esta etapa.
- **Feature stage** (etapa de la funcionalidad): The feature. Lee un cambio grande en su conjunto, al final.
- **Tests stage** (etapa de las pruebas): The tests. Lee las pruebas de un cambio, después de la etapa del código.
- **Architecture gate** (puerta de arquitectura) y **Design gate** (puerta de diseño): leen las variantes que dibujó su IA, antes de que usted elija una.

En cada una de estas etapas puede haber cinco roles activos como máximo. En **Reviews › Stages** están el número de rondas y el límite de hallazgos de cada rol.

## usage

Todo se guarda mientras escribe. No hay botón para guardar, y su próxima ronda ya lo usa.

**Reescribir una pregunta nuestra.** Abra el rol y escriba en el cuadro vacío de un prompt. Su texto sustituye al nuestro. **Restore** (restaurar) recupera el nuestro. En estos roles no puede cambiar **Name**, **Stage** ni **A programming task**.

**Más prompts para un rol.** **Add a prompt** añade otra pregunta con un nombre y una nota. Un rol usa siempre su primer prompt. Los demás solo se guardan. **Remove** (quitar), junto a un prompt, lo borra enseguida, sin preguntar.

**Desactivar un rol** con **Active**. Sus textos se conservan.

**Quitar un rol suyo** con **Remove this role** (quitar este rol). coai pregunta antes, porque con él se borran los prompts. Los hallazgos de rondas antiguas se conservan.

## whatCanGoWrong

**No se puede activar un rol.** O ya hay cinco activos en su etapa, o su primer prompt está vacío. coai dice cuál es el caso.

**No se puede desactivar, mover ni quitar un rol.** Es el único activo de su etapa. Una etapa sin roles no tendría ningún revisor. Active primero otro.

**Un rol está activo y nunca se usa.** Puede que su primer prompt esté vacío: escriba la pregunta de nuevo. O no es una tarea de programación: un rol así solo funciona en la etapa de documentos, por lo que su **Stage** debe ser **Code review**.

**Un Team server no usa su rol.** Su operador debe permitirlo. **Reviews › Stages** muestra junto al rol qué servidores lo omiten.

**Una línea en la parte superior dice que su `coai-mcp` no lee los roles.** Es demasiado antiguo. Actualícelo en **Setup › MCP server**.

**Un rol que ya quitó sigue en una lista de la parte superior.** Su `coai-mcp` todavía no sabe que ya no existe. Pulse **Reload Window** (recargar la ventana) si aparece el botón. **Finish the deletion anyway** (terminar de borrarlo de todos modos) borra sus prompts enseguida; `coai-mcp` puede usar entonces el rol sin su texto durante un tiempo, y avisar de ello.
