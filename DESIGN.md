# Diseño del Laboratorio IA (Inicio y Taller)

## Encargo
Que cualquiera, sin saber nada de IA, abra el programa, dibuje un circuito y entienda por qué aprende o no aprende quien pone dentro.
Una acción principal por pantalla. Nada de siglas en los controles: el nombre técnico de cada forma de aprender sale solo en la ficha de su personaje.

## Mundo: el tapete de corte
Una maqueta sobre un tapete verde de modelista. Papel alrededor, cuadrícula y marcas de regla en el tapete, cartón pluma para las paredes.
Referencias de la galería: `ableton` (bloques de color planos, aprender tocando), `teenage-engineering` (objetos numerados en rejilla),
`fontshare` (interfaz de línea fina con los controles a la vista), `family` (personajes propios dibujados que llevan la explicación).

## Colores
| Papel | Valor | Uso |
|---|---|---|
| Papel | `#FBFAF7` | barras, panel y paredes de la maqueta |
| Tinta | `#17211D` | texto, elemento elegido |
| Tapete | `#1E5B4B` | escenario, sentidos encendidos |
| Línea de tapete | `#3C7F6C` | cuadrícula |
| Mesa | `#DDE3DC` | alrededor del tapete |
| Naranja | `#FF6A2B` | **solo** el botón principal, lo que aprende (la curva y sus neuronas) y la salida. Texto encima: tinta (5,8:1), nunca blanco |
| Amarillo | `#FFC93C` | la meta, el queso, «dominado» |
| Rojo | `#D93A2B` | lava y peligro (texto de aviso: `#B72A1D`) |

El modo oscuro cambia papel, tinta y mesa. El tapete y sus piezas no cambian.

## Letra
Familjen Grotesk (licencia OFL, en `Assets/UI/Fonts/OFL-Familjen.txt`), en 400, 500, 600 y 700.
Escala: 52 titular · 24 sección del tapete · 23 botón principal · 21 narrador · 18 apartado · 16–17 texto · 14–15 rótulos. Nada por debajo de 14.

## Formas
Esquinas de 3–5 px. Sin sombras, sin degradados, sin cristal. Espacios en múltiplos de 4. Transiciones de 0,12–0,14 s y solo al pasar o pulsar.

## Gesto de firma: la línea de vida
La curva de aciertos es también la línea de tiempo del cerebro. Al arrastrarla, el personaje se mueve como se movía en ese momento.
El experimento anterior se queda en gris debajo, con lo que cambió escrito al lado («Antes, con olfato»).

## Las historietas
Lo que antes era texto de ayuda ahora se cuenta en viñetas: tinta, color plano y trama de imprenta sobre el mismo papel y el mismo tapete.
- Todo se dibuja con código (`Lapiz`, `Vineta`, `Historietas`): no hay imágenes, no pesa y se ve nítido en cualquier tamaño.
- Una idea por viñeta y una frase por idea. Una lección son 3 viñetas; el personaje, 3; «Cómo aprende una IA», 4.
- Se mueve **una** viñeta cada vez, en orden de lectura. La que se señala con el ratón manda. En el inicio están quietas hasta que se señalan.
- Lo que cuentan es lo que hace el programa: 16 intentos por ronda, 4 modelos de 16, 9 padres de 30. Si cambia el algoritmo, cambia la viñeta.
- Un solo botón para saltárselas y ponerse a entrenar. En Ajustes, «Animaciones: No» las deja quietas y completas.
- Las plantillas llevan portada de cómic con el mapa de verdad pegado encima, como una foto. El mapa no puede tapar al personaje.
- Las caras de los cuatro son las mismas en todas partes: viñetas, «Quién aprende» y la tabla. Un personaje, un dibujo.
- Una viñeta tapada por otra pantalla no se mueve.

## Los personajes
Cada uno tiene su página: tres viñetas con cómo aprende y cuatro datos (su nombre de verdad, qué se le da bien, qué le cuesta, para qué se usa fuera de aquí).
«Cara a cara» los compara en las ocho lecciones. La barra corta es la buena; en naranja, el mejor; en rojo, quien falla. Cada número abre esa lección con ese personaje.
Los números salen de `work/medidas-personajes.txt`. Si cambia un algoritmo o un mapa, hay que repetir la medida antes de tocar la página.

## El recorrido de una lección
Siempre a la vista, abajo a la izquierda: Entrena, Cambia, Aprende.
Historieta con una pregunta → entrenar → **decir qué crees que pasará** al cambiar algo → ver si has acertado, con las prácticas medidas → qué has aprendido, con dónde pasa eso en la vida real → la siguiente.
- La pregunta va antes del experimento porque quien se moja se fija en el resultado.
- El resultado se decide con datos: menos del 60 % de prácticas es «antes», hasta el 160 % «parecido», más es «tardará más», y si no lo domina, «no lo consigue».
- Entrenar tiene azar. La conclusión dice qué suele pasar con ese experimento (medido) y, si ha salido otra cosa, que ha sido suerte y que lo repita. No se esconde ni se amaña el resultado.

## Construir
La pieza elegida se explica con una viñeta en movimiento y una frase. El camino más corto se ve punteado sobre el tapete, y abajo pone si se puede llegar y cuántas casillas son.
Crear empieza por elegir un dibujo a medio hacer, no por un tapete vacío (también se puede).

## Escenario
- Cámara con teleobjetivo (17°) a 55° de altura: el tapete se ve casi sin deformar, como una maqueta fotografiada.
- El tapete se encuadra siempre por debajo de los botones de arriba. Nada tapa la salida ni la meta.
- Paredes bajas (0,32) para que no escondan los pasillos.
- El semáforo se lee en todo el borde del tapete, que se pone verde o rojo a la vez que la luz.

## Por dentro
Panel de la derecha con dos pestañas. Abierto de serie en «Cómo aprende»; en ventanas estrechas empieza cerrado y el tapete se queda con todo el sitio.
**Cómo aprende**: los tres tiempos de ese personaje y, debajo, su última ronda de verdad, una barra por intento. Naranja, los que usa para aprender. Después, los diez puntos del último examen.
**Su cerebro**:
- Se lee de izquierda a derecha: lo que siente, sus neuronas, lo que decide. Es el cerebro de verdad calculado en ese instante, no una animación.
- Un solo código: cuanto más naranja, más trabaja. Solo se dibujan las conexiones que más pesan en ese momento.
- La rata no tiene neuronas: se ve su cuaderno, un cuadro por situación.
- Debajo, una frase con el sentido por el que se guía. Lo que decide ya se ve a la derecha: no se repite. Se calcula quitándole cada sentido y mirando cuánto cambia la decisión.
- Tocar una neurona la apaga. Se examina solo diez veces y dice cuántas llega. Al volver a entrenar, el cerebro empieza entero.

## Arena y laboratorio antiguo
- «Entrenar» es el botón principal y pasa a «Parar». «Un intento» y «Examen» son secundarios. Nada de «Run».
- Al elegir combate, «Empezar» va arriba, a la vista. Quién juega y dónde, debajo, para quien quiera cambiarlo.

## Reglas
- El botón naranja está siempre en el mismo sitio (abajo a la izquierda) y es el único.
- El narrador dice en una frase qué pasa. Solo usa datos medidos, y solo aconseja lo que de verdad está así en la configuración.
- Se cambia una cosa y se vuelve a aprender desde cero, sin preguntar. Lo anterior no se pierde: queda para comparar.
- Los mapas en miniatura son el mapa real dibujado con vectores, no imágenes.
- Al dominar un escenario siempre se ofrece **una** cosa que probar, nunca algo que ya esté puesto. En una lección, después de probarla, solo se ofrece «Qué has aprendido».
- La explicación de un sentido o de un premio sale siempre en la misma línea, debajo de su grupo, sin globos que tapen.
- Cada propuesta de un reto se comprueba con `work/tallercheck.sh propuestas`: si no cambia nada, no se propone.

## Lo que no se hace
Tarjetas con borde y sombra, letra serif, antetítulos en mayúsculas, paneles translúcidos, iconos sin palabra en las herramientas,
visitas guiadas con flechas y globos, muros de texto de ayuda, siglas (PPO, Q) en los controles.
