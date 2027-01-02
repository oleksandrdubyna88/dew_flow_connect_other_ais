<!-- en: 65bb17f4d5b3 -->
<!-- words: frase, frases, phrases, portapapeles, botón, fragmento, texto repetido, copiar, pegar, volver a escribir, prompt -->
# Phrases: las frases que ya no tiene que volver a escribir

## whatItIs

Una lista de frases que usted guarda. Cada una es un botón en la sección **Phrases** de la barra lateral de coai. Púlselo, y la frase queda en el portapapeles.

![section] La sección Phrases. Cada botón copia su propia frase; el último abre la lista.

## why

Hay instrucciones que se escriben muchas veces al día: explica esto, ejecuta las pruebas, crea un pull request. Un botón es más rápido, y las palabras son siempre las mismas.

## setup

Pulse **Edit phrases…** (editar frases) en la sección, o ejecute **ConnectOtherAIs: Edit phrases** desde la paleta de comandos.

- **Add a phrase** (añadir una frase) crea una fila nueva.
- **Name** (nombre) es lo que dice el botón. Si lo deja vacío, el botón muestra la primera línea de la frase.
- **What it copies** (lo que copia) es la frase misma. Puede tener muchas líneas.
- **Remove** quita una fila.

Todo se guarda mientras escribe. Una instalación nueva trae siete ejemplos: cámbielos o quítelos.

![editor] La pestaña donde se edita la lista. El color de una fila es el color de su botón.

## usage

Pulse una frase, haga clic en el cuadro donde escribe y pegue con `Ctrl+V`. La frase se pega exactamente como usted la escribió, con sus espacios y sus saltos de línea.

La lista es uno de sus ajustes de VS Code, `coai.phrases`. coai guarda una copia en su carpeta de datos, y por eso las mismas frases aparecen también en la franja de coai, encima del cuadro de escritura de Claude Code. No se envían a ningún revisor ni a ningún Team server.

## whatCanGoWrong

**Falta una frase.** Una fila sin texto en **What it copies** no se guarda, aunque tenga nombre.

**La página dice que la frase no se pudo guardar.** Muestra el motivo y conserva lo que escribió. Lo más habitual es que la ventana sea más antigua que la extensión: recargue la ventana e inténtelo de nuevo.

**No aparece nada en Claude Code después de pulsar.** El botón solo copia. Pegue usted el texto: coai nunca escribe en su sesión.
