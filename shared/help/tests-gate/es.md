<!-- en: e29fdcb86568 -->
<!-- words: puerta, control, puerta de pruebas, control de pruebas, tests gate, pruebas, tests, pruebas críticas, pruebas adicionales, critical, additional, definition of done, criterios de terminado, aceptación, pruebas manuales, manual tests, review_tests, revisión de pruebas -->
# El control de pruebas: ¿son estas las pruebas correctas?

## whatItIs

El control de pruebas («tests gate») hace una sola pregunta a modelos de otras empresas: ¿es este el menor número de pruebas con el que el trabajo sigue siendo seguro? Viene después de revisar el código y antes del pull request.

Su IA envía tres cosas: las pruebas, los criterios para dar el trabajo por terminado y las comprobaciones de aceptación. Cada prueba está en uno de dos grupos. Una prueba **Critical** (crítica) protege algo que no debe romperse. Una prueba **Additional** (adicional) es útil, pero el trabajo es seguro sin ella.

## why

Una IA escribe a menudo muchas pruebas que comprueban lo mismo, y olvida la que importa. Demasiadas pruebas tardan mucho en ejecutarse y cuesta cambiarlas. Este control busca las pruebas que faltan y las que nadie necesita.

## setup

No hay que instalar nada. Los modelos que revisan código también revisan las pruebas. Un Team server no participa en este control.

Abra **Settings**, después **Reviews** y después **Stages** (etapas), y busque **Tests stage** (etapa de las pruebas).

![stage] La Tests stage con su único rol, The tests

- **Rounds** (rondas): cuántas rondas tiene el control. Es 1 si no lo cambia.
- **Passes at or under** (se supera con este número de hallazgos o menos): cuántos hallazgos importantes pueden quedar. Es 5 si no lo cambia.

La marca **Active** (activo) de este rol no se puede quitar mientras sea el único rol de su etapa. Si no quiere este control, dígale a su IA que no lo use. Ningún otro paso depende de él.

## usage

Su IA pasa por este control con la herramienta `review_tests` cuando las pruebas están escritas y en un commit. También puede pedirlo usted con sus propias palabras, por ejemplo «ejecuta el control de pruebas». Necesita:

- **Las pruebas**: el nombre de cada prueba, su grupo y el archivo en el que está, si lo hay.
- **Los criterios para dar el trabajo por terminado**: qué debe cumplirse al final, en 200 caracteres o más.
- **Las comprobaciones de aceptación**: qué más se comprueba al final y quién lo hace, su IA o usted. La lista puede estar vacía. Si una comprobación le toca a usted, hay que explicar por qué no pueden hacerla ni un programa ni una IA. También hay que indicar qué hacer y qué debe ver usted. Antes de publicar una versión puede haber como mucho 5 de estas comprobaciones, y después como mucho 2. Para más, su IA da un motivo.

El servidor cuenta las pruebas antes de preguntar a ningún modelo:

- Nunca hay más pruebas Additional que Critical.
- Con seis o más pruebas Critical, las Additional son la mitad como máximo. Siete pruebas Critical permiten tres Additional.

Si los números no cuadran, la llamada se rechaza con el motivo. No se gasta ninguna ronda. Si cuadran, los revisores miran las tres cosas y el cambio que está en el commit. Dicen qué prueba Critical no es crítica, qué falta y qué comprobación no aporta nada.

Su IA responde a cada hallazgo. El artículo sobre el control explica los veredictos. Con `revise`, cambia las pruebas, hace commit y pasa por el control una vez más.

Las comprobaciones para usted vienen después de este control. Su IA las muestra en la sección **Manual tests** (pruebas manuales) de la barra lateral. El artículo sobre las pruebas manuales dice cómo se responden.

![round] Una ronda del control de pruebas en el registro, con un hallazgo aceptado (took) y otro rechazado (declined)

## whatCanGoWrong

- **La llamada se rechaza porque la etapa del código está abierta.** Primero hay que terminar la revisión del código: que su último veredicto ya no sea `revise` y que todos sus hallazgos tengan respuesta.
- **La llamada se rechaza por una comprobación para usted.** Le falta una parte, por ejemplo los pasos o el motivo. Su IA tiene que completarla. Una comprobación que ya le espera a usted no se puede quitar de la lista.
- **La llamada se rechaza por el número de pruebas.** Su IA tiene que borrar o unir pruebas Additional, en los archivos y en la lista. Si una prueba está en el grupo equivocado, corrige la lista.
- **El código cambió mientras se corregían las pruebas.** La ronda del código no vio ese cambio. Su IA responde a los hallazgos sobre las pruebas y después llama a `review_code` con `again: true`.
- **El veredicto es `not_reviewed`.** No respondió ningún modelo. Nadie comprobó las pruebas. La ronda en el registro dice por qué. Corrija la causa y pida a su IA que llame otra vez a `review_tests`.
