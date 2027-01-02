<!-- en: b7f16165889f -->
# Claves de proveedor: solo cuando una CLI no sabe autenticarse sola

## whatItIs

Una única entrada de tipo `config` en CredsForDevs que guarda una clave por cada proveedor que la necesite. **Setup › Vendor keys** muestra cuáles de sus modelos la necesitan de verdad — cada modelo de Models, no solo los revisores — y debajo **CLIs your models run on** enumera cada CLI una vez, con su versión y sus ▶ ⤓ ⟳.

## why

La mayoría de las CLI de revisor ya tienen sesión iniciada en su máquina y no necesitan clave alguna. Quienes sí la necesitan — un endpoint propio, DeepSeek, OpenRouter — no deberían teclearla en un fichero de ajustes.

## setup

Solo hace falta si **Setup › Vendor keys** dice que uno de sus modelos necesita una clave. Cree una entrada `config` en CredsForDevs, guarde ahí las claves como `{"deepseek": "sk-…"}` y pegue su identificador en **CredsForDevs config key**.

## usage

El servidor lee la entrada al arrancar y pasa cada clave a su proveedor por el entorno, nunca por la línea de comandos. Cambiar una clave surte efecto en el siguiente arranque del servidor.

## whatCanGoWrong

Un proveedor que necesita clave y no la tiene aparece en **providers** como `unavailable` con su motivo y se cae del abanico — no se salta en silencio.
