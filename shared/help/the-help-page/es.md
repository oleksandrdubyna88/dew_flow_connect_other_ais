<!-- en: 0659c46264e0 -->
# Esta página: búsqueda, idioma y tamaño del texto

## whatItIs

El ? amarillo del título del panel abre esta ayuda. La lista muestra cada artículo con su primera línea; el campo de arriba busca en todos; el desplegable cambia el idioma; los botones ± cambian el tamaño del texto, y el par de al lado el tono del texto: más claro, o más apagado y cálido. Cada página de ConnectOtherAIs lleva los mismos dos pares junto a su título, y una pulsación en cualquiera de ellos cambia todas las páginas que estén abiertas.

## why

Una pestaña Settings con decenas de controles necesita un sitio donde se diga con detalle qué hace cada uno: el pequeño ? junto a un control da una frase, y estas páginas dan las razones que hay detrás. El tamaño del texto está aquí porque la vista no es materia de discusión: cinco pasos en cada sentido son aproximadamente ×1,6 arriba o abajo.

## setup

Nada que configurar. El selector de idioma escribe `coai.helpLanguage` y solo afecta a estas páginas — no es el idioma en el que otra IA responde en un chat, que es **Answer in**, en la pestaña **Chat** de Settings. Los botones ± escriben `coai.uiScale` y `coai.textTone`; el cero del tono es el color de su propio tema, así que un control sin tocar no cambia nada. Ambos son ajustes reales, así que se sincronizan con sus otras máquinas.

## usage

La búsqueda recorre los títulos Y el texto completo de cada artículo en el idioma mostrado, así que una palabra que recuerde de un párrafo encuentra el artículo donde estaba. Escape cierra un artículo y vuelve a la lista, y Back conserva lo escrito.

Un artículo sin traducir muestra el inglés con una nota visible, no una página en blanco.

## whatCanGoWrong

Que una traducción vaya por detrás del inglés es normal y se señala. Lo que no puede pasar es que falte un artículo: un test de cobertura tumba la compilación cuando de un comando o un ajuste no hay nada escrito. Justo por eso esta página no puede convertirse en silencio en la descripción de un producto que ya no existe.
