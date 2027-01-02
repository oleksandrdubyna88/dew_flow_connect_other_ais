<!-- en: ef58e11a7862 -->
# Idioma: las preguntas van en inglés

## whatItIs

Aquí ya no hay nada que ajustar. Una pregunta `call_human` le llega como una frase fija en inglés y los botones que enumera su tarjeta, y su respuesta vuelve exactamente como la dio.

## why

Antes había un traductor: la pregunta era prosa que había escrito una IA, había que leerla y usted respondía con sus palabras. Tres botones quitaron todo eso. Un subproceso por escalada que puede expirar, negarse o responder en el idioma equivocado es una pieza móvil que no gana nada.

## setup

Nada. Los controles **Ask and answer in** y **Translated by** ya no están, junto con los ajustes `COAI_LANGUAGE` y `COAI_TRANSLATOR_*` que había detrás.

## usage

El idioma de ESTA ayuda es aparte y sigue siendo suyo: el selector de la parte superior de estas páginas lo cambia, y se guarda como `coai.helpLanguage`. Lo que cambió es el lado de los revisores, no el de la lectura.

## whatCanGoWrong

Aquí ya no puede fallar nada, que era el punto. Si escribe texto libre en un botón que lo permite, llega a la IA sin mediación — vale más que las mismas palabras pasadas a otro idioma por un tercer modelo.
