<!-- en: 6427c117eecd -->
# El workspace que vuelve al iniciar VS Code

## whatItIs

La primera fila de **Saved sessions**, *When VS Code starts: …*, indica la carpeta o el workspace que coai abre por sí solo cuando VS Code se inicia con una ventana vacía. Mientras no elija nada, no se abre nada.

## why

Después de encender el PC, VS Code puede iniciarse con una ventana vacía. Los terminales de sus sesiones en WSL y en este ordenador pertenecen al workspace, así que solo vuelven con él.

## setup

Pulse la fila (o ejecute **Choose the workspace that comes back when VS Code starts** en la paleta de comandos). La lista contiene los workspaces abiertos por última vez en este VS Code, en una ventana de Windows y en una de WSL; con **Browse for a folder…** y **Browse for a workspace file…** indica cualquier otro. **Nothing** lo desactiva. La elección se queda en este PC. No se puede elegir un workspace de un host SSH ni de un contenedor.

## usage

Inicie VS Code. Si su primera ventana está vacía, el workspace elegido se abre en ella, una vez. Se abre en una ventana nueva si en la vacía hay algo suyo: un archivo sin guardar, una pestaña que no sea Welcome, un terminal o sesiones que estaban abiertas allí. Una segunda ventana, **Close Folder**, **Close Remote**, una recarga y una ventana nueva que abra usted nunca lo abren. Si VS Code recupera por sí mismo sus últimas ventanas y la primera tiene una carpeta, coai no abre nada.

## whatCanGoWrong

*… was not opened: … is not there*: la unidad no está conectada o la carpeta se movió. La elección se mantiene; **Choose another** abre la lista. Si VS Code recupera una ventana vacía junto con una de WSL o SSH, el workspace puede quedarse cerrado: coai no siempre distingue esto de una ventana remota que usted cerró. Si la descripción de la fila dice que coai no puede reconocer un inicio de este VS Code, nada se abre por sí solo. Las preguntas de VS Code y de Claude sobre confiar en una carpeta las responde usted.
