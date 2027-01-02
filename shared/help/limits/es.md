<!-- en: df1c48a51649 -->
# Límites: cuántos a la vez y cuánto se espera a cada uno

## whatItIs

**Reviewers at once** limita todo el abanico. **Per vendor** limita a un proveedor. **Reviewer timeout** es cuánto puede tardar un solo revisor. **Round limit** es cuánto tienen todos entre ellos.

## why

Una ronda de código con dos proveedores son ocho procesos que quieren arrancar en el mismo instante: los cuatro roles de código de fábrica por dos proveedores. Sin límite, es justo aquí donde llegan a la vez los límites de procesos del sistema, los ficheros de bloqueo de las propias CLI y los límites de los proveedores — y cada uno parece un timeout mientras no se le llame por su nombre.

## setup

Por defecto, tres a la vez y dos por proveedor. El límite por proveedor existe porque el límite de peticiones se cuenta por proveedor: un único límite global gastaría tranquilamente todas las plazas en uno solo.

El timeout del revisor es de diez minutos. Una ronda de código sobre un diff grande tarda de tres a cinco.

El límite de ronda acota una ronda entera y no a un revisor, y por defecto es 0, lo que significa que se calcula en vez de adivinarse. Una ronda pasa sus proveedores por sus roles a través del límite de arriba, así que necesita tantas oleadas como dé esa división, y cada oleada puede llevarse honradamente un timeout de revisor completo: tres proveedores, cuatro roles de código y un límite de tres son cuatro oleadas, cuarenta minutos. Ponga un número y anula ese cálculo. Ponga uno pequeño y estará cortando revisores que no han terminado: se cancelan, sus hallazgos se pierden y la ronda se decide sin ellos.

## usage

Suba el límite global en una máquina con núcleos libres y bájelo en el portátil en el que además está trabajando. Quien choque contra los límites del proveedor debe bajar precisamente el límite POR PROVEEDOR.

## whatCanGoWrong

El timeout mata todo el árbol de procesos, no solo la CLI: los hijos de un revisor no le sobreviven.
