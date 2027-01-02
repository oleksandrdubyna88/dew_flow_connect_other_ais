<!-- en: 449f774a3d5c -->
# Bajo el capó: dónde se ejecuta realmente un revisor

## whatItIs

Por defecto, un revisor de plan o de código se ejecuta en un directorio vacío, tanto en la etapa de plan como en la de código. El interruptor de la etapa de código — lo que recibe un revisor — tiene dos posiciones: Fast le entrega el prompt compuesto y nada que explorar; Full da además a un revisor que lee archivos (una CLI) una copia de solo lectura de los archivos confirmados en la rama. La copia no lleva historial de git, ni archivos .env, ni los archivos que configuran una herramienta de IA (AGENTS.md, CLAUDE.md, .claude, .codex y similares), de modo que la rama revisada no puede configurar a su revisor; las reglas del proyecto van en el prompt. En la puerta de diseño y en la de arquitectura el interruptor no se aplica: ese revisor recibe la copia en las dos posiciones, para contrastar los dibujos con el producto. Si la copia no se puede crear, la ronda se ejecuta sin ella y dice por qué.

## why

Fast es el valor por defecto porque se midió, no porque se prefiriera. Sobre un commit, quitar la copia de trabajo hizo que cada modelo alojado encontrara MÁS defectos útiles — de cuatro a ocho, de seis a diez, de seis a siete — con entre la mitad y un tercio de los tokens de entrada, sin ningún hallazgo erróneo en ninguno de ellos, y salieron a la luz tres defectos reales a los que no había llegado ninguna ejecución CON copia de trabajo. Un revisor al que se le da un repositorio gasta su atención en decidir dónde mirar; un revisor al que se le da un diff lee el diff. En la etapa de plan el efecto fue aún más burdo: ocho minutos y todavía ejecutándose, para un documento de quince kilobytes.

## setup

Nada que configurar. Los worktrees viven bajo el directorio de datos del servidor y se limpian al abrir una sesión, así que una ronda abortada no deja nada detrás. Full cuesta una copia de los archivos por ronda; Fast no cuesta ninguna.

## usage

Lo que contiene el prompt no cambia entre los dos: el diff y las reglas escritas de este proyecto los reúne el servidor en ambos casos, así que la única diferencia es si hay un repositorio por el que perderse. Elija Full cuando el significado de un cambio dependa de llamadores que el diff no muestra — y sepa que, en el commit medido, encontró menos. La etapa de plan no tiene interruptor, y su coste dicho sin rodeos: un revisor de plan no puede comprobar que una referencia `file.cs:line` del plan sea real.

## whatCanGoWrong

El único reintento que tiene un revisor también se ejecuta en un directorio vacío, por la misma razón: una reparación pide la respuesta con el esquema, no más exploración. Volver a entregarle la copia de trabajo era lo que hacía que una de cada tres rondas de código perdiera un revisor.
