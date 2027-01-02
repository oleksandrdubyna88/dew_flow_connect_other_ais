<!-- en: 3642d212d333 -->
# Bajo el capó: cómo llega un ajuste al servidor

## whatItIs

Lo que ajusta en la pestaña Settings se escribe en un fichero dentro del directorio de datos del servidor, y el servidor relee ese fichero cada vez que cambia.

## why

Antes los ajustes llegaban al servidor solo dentro del bloque de configuración pegado, y cambiar un umbral se convertía en un trámite: copiar el bloque, encontrar la configuración del cliente, pegar, reiniciar. Y solo se aplicaban al arrancar — una brecha invisible desde ambos lados, porque el panel guarda al instante y así lo dice.

## setup

Nada que configurar. Un cambio en la pestaña Settings rige desde la SIGUIENTE ronda: ni reinicio ni volver a pegar.

## usage

Una variable puesta en la configuración del propio asistente sigue ganando al fichero: es más específica que un fichero que cualquier ventana puede reescribir.

Solo se escribe lo que DIFIERE de los valores por defecto, así que devolver un ajuste a su valor por defecto lo quita del fichero en vez de fijarlo.

Ajustes separados por lado: una máquina puede tener varios entornos de trabajo - una ventana local y una o varias distribuciones de WSL - y VS Code les entrega el MISMO archivo de ajustes. Active **Separate settings for each side**, en Settings → This side, y cada lado conserva sus propios valores, sembrados con lo que tenía en ese momento, de modo que nada cambia hasta que edite algo. Para una persona que trabaja para dos empresas en una máquina, eso significa un proxy distinto, una ruta de CLI distinta y una clave de bóveda distinta por lado. El tamaño del texto y el idioma de la ayuda siguen siendo comunes: le pertenecen a usted, no al trabajo.

Los lados en los que se ha usado este perfil: cada ventana marca su lado una vez al día — Windows, o WSL / Linux para una distribución de WSL o un host remoto —, y Settings → This side los lista con el día en que se vio cada uno por última vez y un botón **Forget** para un lado que ya no usa; un lado que no se ha visto en 90 días se olvida solo. Cuando se han visto un lado Windows y un lado WSL / Linux, un ajuste con una ruta — la ruta de un CLI, una carpeta del consask, una carpeta de datos vigilada — puede guardar una ruta para cada uno, y **Path fields per side** lo decide: *Automatic* (dos campos cuando se han visto ambos lados), *Always two* o *Always one*. Ese interruptor es suyo y no de un lado, así que todas las ventanas leen el mismo valor, y *Export settings* nunca lo lleva.

La ruta del CLI de un revisor pertenece al lado que la guardó: `C:\tools\codex.cmd`, guardada en una ventana de Windows, es del lado Windows, y una ventana de WSL sigue ejecutando su propio `/usr/local/bin/codex` en vez de recibir la de Windows. Vaciar el campo significa *buscar el CLI en el PATH* en ese lado. En cuanto se conocen los dos lados (o con *Always two*), Settings → Models muestra dos campos de ruta del CLI: primero el de este lado, rotulado **This side — Windows** (o *This side — WSL / Linux* con el nombre de la distribución), y luego el del otro lado en un recuadro propio cuyo título nombra ese lado y el día en que se vio por última vez — *Used by the server on that side. This window does not check it.* Se escribe como texto (sin examinar: esta ventana no ve ese disco), y una ruta escrita para el sistema de este lado se rechaza junto al campo. Con **Separate settings for each side** activado, la ruta del CLI del otro lado y su campo de carpetas no se muestran: los ajustes de este lado son solo suyos y el otro lado nunca los lee — *This side keeps its own settings — set the other side's value from a window on that side.* Una ruta compartida escrita para el sistema de este lado tampoco se muestra como la del otro lado: ese campo queda vacío, con una nota de que el otro lado busca su CLI en el PATH. Las carpetas del consultor de preguntas se listan igual — las de este lado, las del otro lado (escriba una y pulse Intro) y *Both sides / unclear* —, y también las carpetas de datos vigiladas en Setup › MCP server, que además muestra el directorio de datos del otro lado en solo lectura: cámbielo desde una ventana de ese lado. Mientras falte una ruta del CLI guardada antes, **Restore** aparece también junto al campo. Un límite mientras se usen dos versiones de esta extensión (un remoto WSL instala su propia copia, que puede ir por detrás): una copia más antigua lee solo la única ruta compartida — la que dejó allí el último lado que guardó — y, cuando guarda, se pierde la ruta propia del otro lado, que buscará su CLI en el PATH hasta que vuelva a ponerla. Una ventana de esta versión lo dice entonces una vez, nombra el valor guardado antes y ofrece **Restore** para devolverlo — nunca lo restaura por su cuenta. Actualice la extensión en ambos lados.

## whatCanGoWrong

Un fichero a medio escribir deja en pie la última configuración que funcionaba. Una lectura rota que diera una lista de proveedores vacía haría fallar a todos los revisores y luego informaría de un panel de acuerdo consigo mismo.
