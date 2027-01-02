<!-- en: ff7607684b6a -->
<!-- words: revisión de un documento, revisión de una funcionalidad, feature, épica, especificación, política, normativa, propuesta, review_document, review_feature, lecciones, funcionalidad entera -->
# Revisiones de un documento y de una funcionalidad entera

## whatItIs

Son dos revisiones fuera de las etapas normales de plan y código. Una comprueba un texto que es en sí mismo el resultado, como una especificación o una normativa. La otra comprueba un trabajo grande cuando todas sus partes están terminadas.

## why

Un documento no tiene código que comprobar, pero aun así puede saltarse un paso, contradecirse o responder a la pregunta equivocada. Otros modelos lo leen como lo leerán sus lectores.

Un trabajo hecho de varias partes se revisa parte por parte. Cada parte puede estar bien y, aun así, las partes pueden no encajar entre sí. La revisión de la funcionalidad busca lo que se pierde entre ellas, y lo que el plan prometió y nadie construyó.

## setup

Las dos usan los modelos que usted ya tiene. Abra **Settings** y después **Models**. La tarjeta de cada modelo tiene casillas para las revisiones que puede hacer:

- **reviews documents** (revisa documentos): el modelo lee documentos. Al principio esta casilla está igual que **reviews plans** (revisa planes). Para un Team server está desactivada hasta que usted la marque, porque el documento iría a ese servidor.
- **reviews features** (revisa funcionalidades): el modelo lee funcionalidades enteras. Está desactivada hasta que usted la marque. Un Team server no puede hacerlo.

El número de rondas y el de hallazgos que pueden quedar se ajustan en **Settings**, **Reviews**, **Stages**, en **Document stage** (etapa de documentos) y **Feature stage** (etapa de la funcionalidad). Un documento tiene dos roles, **The document** (el documento) y **Summary** (resumen).

![stages] Document stage y Feature stage en la pestaña Stages

## usage

**Un documento.** Pídale a su IA una revisión del documento. La IA llama a la herramienta del servidor `review_document` con el archivo, o con el texto y un nombre, y dice para qué sirve el documento. El propósito es obligatorio, en 200 caracteres como mínimo. Sin él nadie puede decir si el documento cumple su función.

- No hace falta antes una revisión del plan, y después no viene ninguna revisión del código. Un plan para escribir código no va aquí. Va a la etapa normal del plan.
- Los revisores responden con hallazgos y con un resumen corto en sus propias palabras.
- Su IA acepta o rechaza cada hallazgo, como en todas las demás etapas.
- Un documento terminado se puede revisar otra vez desde el principio. Su IA lo pide con `newReview: true`.

**Una funcionalidad entera.** Una funcionalidad es un plan, y un plan es un issue. Cuando su último pull request está fusionado, y antes de la publicación, su IA llama a `review_feature`. Envía el número del issue, el texto del plan, los pull requests fusionados con sus historias y las lecciones: qué salió mal, qué bloqueó el trabajo y qué encontraron las revisiones. Los revisores reciben un esquema del código que cambiaron esos pull requests, con el texto de hoy. Los archivos que solo cambió otro trabajo quedan fuera. Si otro trabajo cambió después el mismo archivo, el esquema lo dice, porque una línea de ese archivo puede venir de ese trabajo. Pueden pedir el texto completo de las partes que necesiten.

- En **Feature stage** usted elige qué funcionalidades se revisan. Al principio son las grandes: tres pull requests o tres historias. Basta con una de las dos cosas. Allí se cambian los dos números, y un número sin su casilla marcada no se cuenta. Los ejemplos debajo de los números muestran el resultado. **Every feature** (todas) revisa también un pull request pequeño. **Off** (desactivado) no inicia revisiones nuevas. Una funcionalidad que queda fuera se registra como `skipped` (omitida) y el trabajo sigue. En ese caso basta la revisión del código. Un plan en un archivo se mide por sus épicas: tres o más.
- Si la respuesta de coai trae una línea para el issue, su IA la escribe allí. Dice el veredicto y los pull requests enviados, y nada del plan. Mientras un hallazgo que bloquea espera su segunda lectura, no hay línea.
- Si más tarde se fusiona otro pull request de la funcionalidad, su IA pide una revisión nueva de todos.
- Un plan también puede ser un archivo del repositorio. Entonces sus partes se llaman épicas, y se lee todo desde la primera.
- Una revisión sin ningún hallazgo bloqueante termina después de una ronda. Su veredicto es `proceed`, o `good_enough` si quedan más hallazgos de los que usted permite.
- Solo hay una segunda ronda después de un hallazgo bloqueante. Nunca hay una tercera, aunque usted escriba un número mayor.
- Un revisor que no responde aparece en el registro, y nadie lo espera. Si no respondió ninguno, el veredicto es `not_reviewed` (sin revisar) y la publicación puede seguir. Su IA puede pedirla otra vez más tarde.

![feature-round] Una revisión de una funcionalidad en el registro

## whatCanGoWrong

- **Se rechaza el documento.** El archivo está fuera del repositorio, no es texto sin formato o pasa de 256 KB. Pídale a su IA que envíe el texto mismo y, si es largo, por partes. También puede ser que el propósito sea demasiado corto.
- **La revisión de la funcionalidad dice `skipped`.** La funcionalidad tiene pocos pull requests y pocas historias, ningún modelo está marcado para **reviews features**, o ninguno de los marcados puede funcionar. La ronda en el registro indica el motivo.
- **La revisión de la funcionalidad no vio el último cambio.** Solo lee lo que está en un commit. Haga commit y pídala otra vez.
- **Una revisión de la funcionalidad dice que un archivo quedó fuera.** Los archivos que parecen contener contraseñas o claves no se envían, y los secretos dentro del código se ocultan.
- **Un documento contiene una contraseña.** El texto de un documento se envía tal cual. Quite las contraseñas y las claves antes de pedir la revisión.
