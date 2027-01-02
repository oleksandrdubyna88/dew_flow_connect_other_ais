<!-- en: d9b2f15c7f9f -->
# Llevarse la configuración: Export config e Import config

## whatItIs

El menú ⋯ de la barra lateral de ConnectOtherAIs → **Export config** escribe en un archivo JSON todo lo que usted cambió: cada ajuste cuyo valor difiere del predeterminado y el texto de cada prompt que escribió. **Import config** lee un archivo así y lo aplica tras una confirmación.

## why

Un panel afinado durante semanas — revisores, modelos, umbrales, roles y sus prompts — se reconstruye si no a mano en cada máquina nueva y se comparte con un colega por captura de pantalla.

## setup

Nada que configurar. El archivo es JSON legible que puede guardar en un repositorio o enviar a alguien.

## usage

La importación dice antes lo que hará: cuántos ajustes y textos de prompt, cuántos de esos textos sustituyen texto que ya tiene, y todo lo que NO aplicará, cada cosa con su motivo. Los ajustes que el archivo no nombra quedan como están, y no se borra nada. Una ruta de CLI que esta máquina ya tiene para un revisor se conserva, porque la exportación omite todas las rutas.

## whatCanGoWrong

**Un secreto y la disposición de esta máquina nunca viajan**: la clave de acceso a la bóveda, el directorio de datos, qué lado de la máquina es esta ventana, las carpetas que puede leer una fila de disco del consultor de preguntas, y cada ruta de CLI. Los tokens no son ajustes y nunca se leen. Las sustituciones por lado ni se exportan ni se cambian — solo el valor compartido.

Un archivo de otra versión de esta extensión se rechaza con una frase en vez de leerse a medias, y un ajuste que esta compilación no conoce se rechaza por su nombre mientras el resto se aplica. Si una escritura falla a mitad, todo lo que la importación ya había cambiado se restaura, y el aviso lo dice — o nombra lo que no pudo restaurarse.
