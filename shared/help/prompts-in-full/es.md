<!-- en: 2b6b6eef5e15 -->
<!-- words: prompt, prompts, comandos, commands, texto, instrucciones, system prompt, sustituir, texto propio, restaurar, tokens, tamaño, qué se envía, pregunta a un modelo, lente -->
# Prompts & Commands: todos los textos que envía coai

## whatItIs

Los textos que coai envía a otros modelos y los que da a su propia IA, en dos listas. Puede leerlos todos y sustituir muchos de los prompts por sus propias palabras.

![page] La pestaña Prompts & Commands de la página Settings. Debajo de la lista hay un prompt abierto, con un texto propio.

Debajo de este artículo, la ayuda muestra completos los prompts de los revisores incorporados, tal como vienen con coai.

## why

Una respuesta vale lo que vale su pregunta. Si puede leer la pregunta, puede juzgar la respuesta. Si los revisores pasan por alto una y otra vez lo que a usted le importa, cambie las palabras.

## setup

Nada. Abra la página Settings en **Prompts & Commands**, o ejecute **ConnectOtherAIs: CoAI: Prompts and Commands** desde la paleta de comandos. La lista viene del servidor MCP instalado.

## usage

Hay dos listas:

- **Prompts**: lo que coai envía a otros modelos. Aquí están también sus prompts de chat.
- **Commands** (comandos): lo que coai da a su propia IA, como la descripción de cada herramienta. Son solo de lectura.

**Encontrar un texto.** Escriba en el campo de búsqueda, o pulse uno de los botones encima de la lista, por ejemplo **gates** (puertas) o **documents** (documentos). **overridden** (sustituidos) muestra solo los prompts que usted cambió. El texto más largo va primero. **Tokens (estimate)** es un número aproximado: cuatro bytes cuentan como un token.

**Cambiar un prompt.**

- Pulse su fila. El texto se abre debajo de la lista.
- Edítelo y pulse **Save** (guardar). El servidor lo usa desde la pregunta siguiente.
- **Cancel** (cancelar) vuelve a poner el texto que el servidor usa ahora.
- **Restore** (restaurar) quita su texto, y se vuelve a usar el que vino con coai. Guardar un texto vacío hace lo mismo.

Mientras se usa su propio texto, el original aparece debajo, en **Shipped text** (texto original). Las palabras entre llaves dobles, como `{{task}}`, las rellena coai. Déjelas como están.

Su texto es un archivo en la carpeta `prompts` de la carpeta de datos. Se traslada con la carpeta de datos, y **Export config** se lo lleva. Lo único que no se exporta es el texto del coder (el que escribe código) de Codex.

**Algunos prompts son solo de lectura.** La página dice por qué. La mayoría son preguntas muy concretas que ninguna revisión usa por ahora. Para editar un prompt de chat, pulse **Open the setting** (abrir el ajuste).

**Dos tipos no están en esta lista:** los prompts de los roles que usted creó están en **Reviews**, **Roles & prompts**, y los prompts de consask que usted creó están en **Cons & consask**, **Consask**.

**Las reglas de su proyecto** llegan a cada revisor junto con el prompt. Son los archivos de reglas del repositorio, como `CLAUDE.md`, `AGENTS.md`, `GEMINI.md` y los archivos de `.claude/rules`. Las convenciones compartidas vienen del lugar indicado en `coai.conventionsSource`.

## whatCanGoWrong

**Un revisor responde, pero coai no puede leer la respuesta.** Un revisor debe responder en un formato fijo. coai añade por sí mismo esa exigencia al final de su texto. Si su texto pide otro formato, como una carta o una tabla, la respuesta se pierde. Quite esa petición, o pulse **Restore**.

**El texto no se guardó.** Puede tener 64 KiB como máximo. La página dice cuánto ocupa el suyo.

**La página pide una actualización.** El servidor MCP instalado es demasiado antiguo para esta página. Actualícelo en **Setup**, **MCP server**.

**Editó un prompt y abrió otra fila.** El texto que no se guardó se ha perdido. Guarde primero.
