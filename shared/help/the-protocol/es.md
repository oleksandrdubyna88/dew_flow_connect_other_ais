<!-- en: 67096818567a -->
# Bajo el capó: el protocolo que sigue su IA

## whatItIs

Doce herramientas en orden estricto. `open` abre una sesión para un repositorio y una rama. `review_plan` envía el plan a todos los revisores. `resolve` registra la aceptación o el rechazo de CADA hallazgo. `review_code` hace lo mismo con el diff, con cuatro roles por proveedor. `review_document` es la otra puerta: un DOCUMENTO en lugar de un diff, sin ronda de plan antes y con su propia sesión por documento. `review_feature` es la cuarta puerta, que se llama una vez al final de un plan de tres o más épicas, antes del lanzamiento: cada ronda anterior vio una porción, y esta envía la funcionalidad entera a los revisores que usted marcó para funcionalidades — un plan de menos épicas se registra como *skipped* y no bloquea. `providers` muestra el estado, `status` devuelve al contexto una conversación reanudada, y `ask_human` le trae las preguntas propias de la puerta y devuelve las del asistente a su chat. Y antes de él, `consask`: el consultor de preguntas, en el que cada fila-modelo que usted configuró responde a la pregunta del asistente a la vez, de modo que a usted solo se le pregunta lo que ellos no pudieron resolver (tras los dos primeros lotes de preguntas del plan aceptado, hasta el release; ante un riesgo para producción se les pregunta primero, y sus respuestas llegan con la pregunta). `cons` y `cons_close` son las dos que no bloquean nada: con `cons` un asistente atascado pregunta al modelo de otro proveedor sobre su árbol de trabajo tal como está, y recibe una respuesta en lugar de un veredicto; con `cons_close` registra cómo terminó esa consulta — *solved*, *not solved* o *abandoned* — una vez que ha verificado el consejo.

## why

El orden se sostiene por rechazo, no por buena conducta: `review_code` se niega mientras ninguna ronda de plan haya llegado a *proceed*, de modo que saltarse una etapa es imposible, no «desaconsejable».

## setup

Nada que configurar: esto lo maneja su IA. El orden se lo dice justo el fragmento que usted pegó en el repositorio.

## usage

Un rechazo exige un motivo, y el motivo se conserva: un hallazgo rechazado no cuenta en las siguientes rondas hasta que un revisor lo vuelva a plantear con un argumento nuevo. Eso es lo que impide que el bucle reabra una decisión que usted ya tomó.

## whatCanGoWrong

Una ronda en la que no respondió NADIE no pasa nunca. Un resultado vacío es ausencia de evidencia, no evidencia de ausencia: la puerta llama a una persona en su lugar. Es el único caso en el que «sin hallazgos» no debe significar «aprobado».
