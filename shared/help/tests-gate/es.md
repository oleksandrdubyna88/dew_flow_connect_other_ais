<!-- en: f0ea9c82d39d -->
<!-- words: pruebas, tests, pruebas críticas, pruebas adicionales, critical, additional, definition of done, criterios de terminado, aceptación, review_tests, revisión de pruebas -->
# El control de pruebas: ¿son estas las pruebas correctas?

## whatItIs

El control de pruebas hace una sola pregunta a modelos de otras empresas: ¿son estas las mínimas pruebas con las que el trabajo sigue siendo seguro? Viene después de revisar el código y antes del pull request.

Su IA envía tres cosas: las pruebas, la definición de terminado y las comprobaciones de aceptación. Cada prueba está en uno de dos grupos. Una prueba **Critical** (crítica) protege algo que no debe romperse. Una prueba **Additional** (adicional) es útil, pero el trabajo es seguro sin ella.

## why

Una IA escribe a menudo muchas pruebas que comprueban lo mismo, y olvida la que importa. Demasiadas pruebas tardan mucho en ejecutarse y cuesta cambiarlas. Este control busca las pruebas que faltan y las que nadie necesita.

## setup

No hay que instalar nada. Los modelos que revisan código también revisan las pruebas. Un Team server no participa en este control.

Abra **Settings**, después **Reviews** y después **Stages** (etapas), y busque **Tests stage** (etapa de las pruebas).

![stage] La Tests stage con su único rol, The tests

- **Rounds** (rondas): cuántas rondas tiene el control. Es 1 mientras no lo cambie.
- **Passes at or under** (se supera con este número o menos): cuántos hallazgos importantes pueden quedar. Es 5 mientras no lo cambie.

La marca **Active** (activo) de este rol no se puede quitar mientras sea el único rol de su etapa. Si no quiere este control, dígale a su IA que no lo llame. Nada más lo espera.

## usage

Su IA llama al control con la herramienta `review_tests` cuando las pruebas están escritas y en un commit. También puede pedirlo usted con sus propias palabras, por ejemplo «pasa el control de pruebas». Necesita:

- **Las pruebas**: el nombre de cada prueba, su grupo y el archivo en el que está, si lo hay.
- **La definición de terminado**: qué debe cumplirse cuando el trabajo esté acabado, en 200 caracteres o más.
- **Las comprobaciones de aceptación**: qué más se comprueba al final y quién lo hace, su IA o usted. Si la comprobación le toca a usted, hace falta un motivo de por qué no puede hacerla una IA. La lista puede estar vacía.

El servidor cuenta las pruebas antes de preguntar a ningún modelo:

- Nunca hay más pruebas Additional que Critical.
- Con seis o más pruebas Critical, las Additional son la mitad como máximo. Siete pruebas Critical permiten tres Additional.

Si la cuenta no sale, la llamada se rechaza con el motivo. No se gasta ninguna ronda. Si sale, los revisores miran las tres cosas y el cambio que está en el commit. Dicen qué prueba Critical no es crítica, qué falta y qué comprobación no aporta nada.

Su IA responde a cada hallazgo. El artículo sobre el control explica los veredictos. Con `revise`, cambia las pruebas, hace commit y llama al control una vez más.

![round] Una ronda del control de pruebas en el registro, con un hallazgo aceptado (took) y otro rechazado (declined)

## whatCanGoWrong

- **La llamada se rechaza porque la etapa del código está abierta.** Primero hay que terminar la revisión del código: que no quede ningún `revise` y que sus hallazgos tengan respuesta.
- **La llamada se rechaza por la cuenta.** Su IA tiene que borrar o unir pruebas Additional, en los archivos y en la lista. Si una prueba está en el grupo equivocado, corrige la lista.
- **El código cambió mientras se corregían las pruebas.** La ronda del código no vio ese cambio. Su IA responde a los hallazgos sobre las pruebas y después llama a `review_code` con `again: true`.
- **El veredicto es `not_reviewed`.** No respondió ningún modelo. Nadie comprobó las pruebas. La ronda en el registro dice por qué.
