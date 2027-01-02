<!-- en: 7343a7bf6fd2 -->
<!-- words: rápido, fast, completo, full, checkout, copia, carpeta, archivos, diff, cambios, espacio de trabajo, solo lectura, secretos, .env, temporal, qué ve un revisor, privacidad -->
# Cómo funciona por dentro: qué puede ver un revisor

## whatItIs

Normalmente un revisor recibe un texto y nada más: el plan o los cambios, y las reglas de su proyecto. No ve su carpeta.

Para el código puede darle más con **What a reviewer gets** (qué recibe un revisor), en **Reviews › Stages**.

![choice] La elección para las revisiones de código.

## why

En nuestra prueba con un cambio, todos los modelos en la nube encontraron más cosas solo con el texto, y leyeron entre un tercio y la mitad de los tokens. Con el proyecto entero abierto, un modelo dedica su esfuerzo a explorarlo.

A veces un cambio solo se puede juzgar junto con el código que lo rodea. Entonces los archivos ayudan.

## setup

- **Fast — diffs only** (rápido, solo los cambios): el valor predeterminado. El revisor recibe los cambios, el plan y las reglas del proyecto.
- **Full — with the code** (completo, con el código): un revisor que funciona a través de un CLI, como Claude Code o Codex, puede leer además una copia de los archivos de su rama que están en un commit. Un modelo con clave de API, un modelo local y un modelo de un Team server reciben siempre solo el texto.

La elección se aplica desde la ronda siguiente.

## usage

**Qué hay en la copia.** Solo los archivos que están en un commit de la rama. Lo que no está en un commit no aparece. Se excluyen el historial de git, `.env` y `.env.local`, y los archivos que dan órdenes a una herramienta de IA, como `AGENTS.md`, `CLAUDE.md`, `.claude` y `.codex`. Así, una rama no puede dar órdenes a su propio revisor. También se excluyen los enlaces a otros archivos y los archivos grandes que Git LFS no ha descargado.

La copia es para leer. coai la crea en la carpeta de archivos temporales de su sistema y la borra después de la ronda. Un revisor nunca cambia los archivos de su proyecto.

**Qué recibe cada etapa:**

- Plan y documentos: solo el texto.
- Código y pruebas: lo que usted eligió aquí.
- Funcionalidad: un esquema del código con las partes cambiadas. Si están activadas las preguntas de seguimiento, el revisor puede pedir más partes del código que está en los commits.
- Control de diseño y control de arquitectura: un revisor con CLI recibe siempre la copia, elija usted lo que elija, para que pueda comparar los dibujos con el producto.

**Elija Full** cuando un cambio dependa de código que no se ve en él, por ejemplo de quién llama a una función.

## whatCanGoWrong

**Un revisor dice que no encuentra un archivo o que no puede comprobar una línea.** Con **Fast** no tiene archivos. Elija **Full** para una revisión así. En la etapa del plan no se puede elegir: un revisor de planes no puede comprobar si existe un archivo que menciona el plan.

**La ronda dice que los revisores no recibieron la copia.** La ronda se hizo solo con el texto, y la respuesta da el motivo. Por ejemplo, un proyecto con más de 50 000 archivos o 512 MB no se copia. Además, el disco de los archivos temporales necesita 5 GB libres.

**Hay un secreto en un commit, en otro archivo.** Entonces puede estar en los cambios o en la copia. coai no busca secretos en sus archivos. No haga commit de secretos.
