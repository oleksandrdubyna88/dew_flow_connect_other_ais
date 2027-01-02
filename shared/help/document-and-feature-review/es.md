<!-- en: 6917a86120e1 -->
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

Cuántas rondas hay y cuántos hallazgos pueden quedar se ajusta en **Settings**, **Reviews**, **Stages**, en **Document stage** (etapa de documentos) y **Feature stage** (etapa de la funcionalidad). Un documento tiene dos roles, **The document** (el documento) y **Summary** (resumen).

![stages] Document stage y Feature stage en la pestaña Stages

## usage

**Un documento.** Pídale a su IA que haga revisar el documento. Ella llama a la herramienta del servidor `review_document` con el archivo, o con el texto y un nombre, y dice para qué sirve el documento. El propósito es obligatorio, en 200 caracteres como mínimo. Sin él nadie puede decir si el documento cumple su función.

- No hace falta antes una revisión del plan, y después no viene ninguna revisión del código. Un plan para escribir código no va aquí. Va a la etapa normal del plan.
- Los revisores responden con hallazgos y con un resumen corto en sus propias palabras.
- Su IA acepta o rechaza cada hallazgo, como en todas las demás etapas.
- Un documento terminado se puede revisar otra vez desde el principio. Su IA lo pide con `newReview: true`.

**Una funcionalidad entera.** Es para un plan de tres partes o más, que se llaman épicas. Cuando la última está en un commit, su IA llama a `review_feature`. Envía el plan, la lista de las épicas y las lecciones: qué salió mal, qué bloqueó el trabajo y qué encontraron las revisiones. Los revisores reciben un esquema del código. Pueden pedir el texto completo de las partes que necesiten.

- Con menos de tres épicas, la revisión se registra como `skipped` (omitida) y el trabajo sigue. En ese caso basta la revisión del código.
- Una revisión sin ningún hallazgo bloqueante termina después de una ronda. Su veredicto es `proceed`, o `good_enough` si quedan más hallazgos de los que usted permite.
- Solo hay una segunda ronda si falló un revisor o si hubo un hallazgo bloqueante. Nunca hay una tercera, aunque usted escriba un número mayor.

![feature-round] Una revisión de una funcionalidad en el registro

## whatCanGoWrong

- **Se rechaza el documento.** El archivo está fuera del repositorio, no es texto sin formato o pasa de 256 KB. Pídale a su IA que envíe el texto mismo y, si es largo, por partes. También puede ser que el propósito sea demasiado corto.
- **La revisión de la funcionalidad dice `skipped`.** El plan tiene menos de tres épicas, ningún modelo está marcado para **reviews features**, o ninguno de los marcados puede funcionar. La ronda en el registro dice cuál es el caso.
- **La revisión de la funcionalidad no vio el último cambio.** Solo lee lo que está en un commit. Haga commit y pídala otra vez.
- **Una revisión de la funcionalidad dice que un archivo quedó fuera.** Los archivos que parecen contener contraseñas o claves no se envían, y los secretos dentro del código se tachan.
- **Un documento contiene una contraseña.** El texto de un documento se envía tal cual. Quite las contraseñas y las claves antes de pedir la revisión.
