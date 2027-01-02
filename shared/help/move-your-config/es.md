<!-- en: a1f57159e68d -->
<!-- words: exportar, importar, export config, import config, archivo de ajustes, configuración, PC nuevo, ordenador nuevo, computadora nueva, compañero, compartir ajustes, copiar ajustes, JSON, trasladar, restaurar ajustes, deshacer la importación -->
# Export config e Import config: llévese su configuración

## whatItIs

**Export config** (exportar la configuración) escribe sus ajustes de coai y sus propios prompts en un solo archivo. **Import config** (importar la configuración) lee ese archivo en otro PC y lo aplica.

![menu] Dibujo: el menú ⋯ de la barra de título de la barra lateral de coai. Contiene Export config e Import config.

## why

Usted elige modelos, límites, roles y prompts a lo largo de semanas. En un PC nuevo, o para un compañero, no querrá repetirlo todo a mano.

## setup

Nada. El archivo es JSON normal. Léalo antes de enviarlo: contiene sus prompts palabra por palabra.

## usage

**Para exportar:** pulse **⋯** en la barra de título de la barra lateral de coai y después **Export config**. O ejecute **ConnectOtherAIs: Export config** desde la paleta de comandos. Elija dónde guardar el archivo. Contiene los ajustes que difieren del valor predeterminado y los prompts que usted escribió, excepto el del coder (el que escribe código) de Codex.

**Para importar:** elija **Import config** en el mismo menú, o ejecute **ConnectOtherAIs: Import config**, y elija el archivo. Antes de cambiar nada, coai le pregunta. Le dice:

- cuántos ajustes y prompts va a aplicar
- cuántos de sus prompts va a sustituir
- qué no va a aplicar, y por qué
- qué modelos necesitan una clave, si esa clave no está en este PC o coai no puede saberlo.

![question] Dibujo: la pregunta antes de importar. Nada cambia hasta que pulse Import.

Los ajustes que no aparecen en el archivo quedan como están. Si el archivo trae modelos o consultores, sustituyen a todos los suyos. Por eso, cuando pulsa **Import** (importar), coai guarda primero su configuración actual en la carpeta `config-backups` de la carpeta de datos. El aviso previo dice cómo se llama ese archivo. Impórtelo para recuperar sus modelos. Los prompts que añadió la importación se quedan.

**Esto no se exporta nunca:**

- la clave de acceso de CredsForDevs, y todo lo que no es un ajuste, como los inicios de sesión
- las rutas de este PC: la carpeta de datos, la de las copias de seguridad, las carpetas vigiladas, las carpetas que puede leer consask, las carpetas propias de Vibe y Kimi, y la ruta de cada programa
- lo que solo vale para este PC, como la frecuencia de las copias de seguridad
- los ajustes de un lado, si cada lado tiene los suyos. Solo se exportan los valores compartidos, y una importación no cambia los valores de un lado.

Si en este PC ya tiene la ruta de un programa, se conserva al importar.

## whatCanGoWrong

**«This is not a ConnectOtherAIs config file.» (este archivo no es de configuración de ConnectOtherAIs).** El archivo no se creó con **Export config**, o alguien cambió sus primeras líneas.

**El archivo es de otra versión.** Lo creó una extensión más nueva. Actualice la extensión aquí.

**Un ajuste no se aplicó.** Esta versión no lo conoce, su valor es de un tipo incorrecto, o es una ruta, que nunca se traslada. El aviso previo lo indica; lo demás se aplica.

**La importación se detuvo a la mitad.** Todo lo que había cambiado vuelve a como estaba. Si algo no se pudo restaurar, el mensaje lo indica.

**Un modelo falla después de importar.** Su clave, su inicio de sesión o su programa no está en este PC. Añada la clave en CredsForDevs y reinicie su cliente de IA, o inicie sesión con el programa de ese modelo.
