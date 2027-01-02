<!-- en: dac23033c066 -->
<!-- words: engranaje, barra lateral, panel, menú, pestañas, secciones, ajustes, settings, tamaño del texto, zoom, tono, contraste, letra, fuente, texto más grande, página de ajustes, lugar -->
# La barra lateral y la página Settings

## whatItIs

La barra lateral muestra lo que usted mira cada día. La página Settings contiene todo lo que se configura una sola vez.

![sidebar] La barra lateral: seis secciones. Al pulsar un título, se abre.

La barra lateral tiene seis secciones: **Notifications** (notificaciones), **Design gates** (controles de diseño), **Architecture gates** (controles de arquitectura), **Manual tests** (pruebas manuales), **Phrases** (frases) y **Bugz**. Debajo hay una segunda vista, **Saved sessions** (sesiones guardadas).

La página Settings tiene siete pestañas:

- **Models** (modelos): todos los modelos que coai puede usar, cada uno en su tarjeta.
- **Reviews** (revisiones): el control de revisión, en cuatro partes: **Stages** (etapas), **Roles & prompts** (roles y prompts), **The gate** (el control) y **Limits** (límites).
- **Cons & consask**: quién da consejos, en dos partes: **Cons** y **Consask**.
- **Chat**: el modelo y los prompts de un chat.
- **Setup** (configuración): **Vendor keys** (claves de proveedores), **Team servers**, **MCP server** (servidor MCP), **This side** (este lado) y **Role models** (modelos por rol).
- **Prompts & Commands** (prompts y comandos): los textos que coai envía a otros modelos y los que da a su propia IA.
- **Plans** (planes): los planes de trabajo de las carpetas abiertas.

## why

Unas pocas cosas las necesita continuamente, y las demás casi nunca. Por eso la barra lateral es corta, y lo que se elige una sola vez tiene una página con sitio para explicarlo.

## setup

Nada. Las dos están ahí cuando la extensión está instalada.

## usage

**Abra la página Settings.** Pase el puntero por la barra lateral y pulse el engranaje de su barra de título. O ejecute **ConnectOtherAIs: Settings** desde la paleta de comandos. Hay una sola página Settings por ventana: al pulsar por segunda vez aparece la misma página, en el lugar donde la dejó. También es así después de cerrarla.

![settings-page] La página Settings en Reviews, Limits. Las pestañas están arriba, las partes de una pestaña debajo, y los botones para el texto junto al título.

**Cambie algo.** La mayoría de los ajustes se guarda en cuanto los cambia. Dos lugares tienen un botón: **Save** (guardar) para un texto en **Prompts & Commands**, y **Save price** (guardar el precio) para el precio de una suscripción. Tenga cuidado con los botones que quitan algo: no todos preguntan antes.

**Averigüe qué hace un ajuste.** Deje el puntero sobre el pequeño **?** que tiene al lado. Para encontrar una palabra en la página que está viendo, pulse `Ctrl+F` (`Cmd+F` en un Mac).

**Use el teclado.** En una fila de pestañas, las flechas izquierda y derecha pasan a la pestaña de al lado, e Inicio y Fin van a la primera y a la última.

**Cambie el texto.** Junto al título hay dos pares de botones, **−** y **+**. El par de la lupa cambia el tamaño, y el par del sol cambia cuánto resalta el texto. Cada uno tiene cinco pasos en cada dirección. Cambian a la vez todas las páginas de coai, pero no la barra lateral. Los valores son los ajustes `coai.uiScale` y `coai.textTone`; cero es el aspecto normal.

## whatCanGoWrong

**No se ve el engranaje.** VS Code oculta los botones de una vista hasta que el puntero está sobre ella. El comando funciona siempre.

**Una pestaña tiene una marca roja con un número.** No se encontró una carpeta o una ruta que hay en ella. Abra la pestaña: la línea con el problema también está en rojo y dice qué falta.

**La página desaparece después de recargar la ventana.** Pulse otra vez el engranaje. Se abre en **Models**, porque el lugar solo se recuerda hasta que la ventana se recarga o se cierra.

**Un cambio no hace nada.** Una ronda que ya está en marcha conserva el valor anterior; la siguiente toma el nuevo. Si sigue sin tener efecto, mire la entrada `coai` en los ajustes de su cliente de IA: un valor que esté allí tiene prioridad sobre la página.
