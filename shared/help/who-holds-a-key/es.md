<!-- en: 0d5f32435527 -->
# Who holds a key: las claves de contribuidor que emitió su servidor de ingesta

## whatItIs

**Who holds a key**, en la sección Bugz de la barra lateral, abre una página que enumera las claves de contribuidor que ha emitido su servidor de ingesta: la nota de cada clave, su id, cuándo se usó por última vez, cuántos pares ha enviado y cuántos están esperando, y **Revoke** en cada clave todavía viva. Sobre la lista: **Issue a key**, **Refresh**, y **Back** y **Next** para recorrerlas por páginas.

## why

Una clave de contribuidor permite a alguien enviar pares a su corpus. Una clave de la que nadie sabe dar cuenta es una puerta que nadie vigila, así que la página responde quién tiene una, qué ha enviado cada una, y termina con una de una pulsación.

## setup

Ejecute primero **Set the bugs admin key**. Se guarda en el almacén de secretos del editor de esta máquina, nunca en los ajustes, porque los ajustes se sincronizan y una credencial de administración que le sigue a otra máquina es una de la que nadie puede dar cuenta. Sin ella, la página lo dice y ofrece el mismo botón.

## usage

**Issue a key** pregunta para qué es la clave — su registro de por qué existe, *the tuesday workshop*, nunca el nombre ni la dirección de quien la tenga — y después muestra la clave UNA sola vez. **Copy the key** la pone en su portapapeles. **Discard and revoke it** es para una clave que al final no va a entregar: la revoca en el servidor, para que no quede viva ninguna clave que nadie tenga.

**Revoke** pregunta primero y nombra la nota de la clave y el mes en que se usó por última vez, porque los ids son hexadecimales y se parecen entre sí.

## whatCanGoWrong

**Una clave emitida y nunca copiada se queda en esta página**, sobre la lista, hasta que la copie o la descarte: el servidor no la mostrará una segunda vez. Si una ventana se cerró entre que el servidor creó una clave y esta máquina se enteró, la página dice que *puede* haberse emitido una clave: no puede mostrarla, sería la fila más reciente, y revocar esa fila es cómo se asegura de que nadie tiene una clave que usted no tiene. **I have checked the list** descarta ese aviso.

Una clave que no se acepta no se diagnostica: el servidor responde igual, a propósito, a una clave errónea, a una clave revocada y a un servidor sin administradores, así que la página no puede decirle cuál es — compruebe la clave que se guarda aquí y el log de arranque del servidor. Un servidor al que no se pudo llegar y uno que le está limitando lo dicen cada uno y ofrecen **Try again**; nada se reintenta solo. Una petición que el servidor rechazó ofrece **Back to the newest**, que es donde volver a empezar si estaba paginando. Un servidor de ingesta al que esta página no enviará una clave de administración se rechaza antes de enviar nada, y la página dice que la clave no fue a ninguna parte: cambie el servidor de ingesta en la sección Bugz y vuelva a abrir la página.
