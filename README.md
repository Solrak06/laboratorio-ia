# Laboratorio IA

Aprende cómo funciona la inteligencia artificial viéndola aprender. Dibujas un circuito, sueltas a alguien que no sabe nada y pulsas Entrenar. Se equivoca cientos de veces en unos segundos y, al final, llega.

**[Descargar para Windows](https://github.com/Solrak06/laboratorio-ia/releases/latest/download/Laboratorio-IA-Windows.zip)** · 46 MB · gratis

![Inicio del programa, con las ocho lecciones en historieta](docs/lecciones.webp)

## Empezar

1. Descomprime el archivo en una carpeta.
2. Abre `Laboratorio IA.exe`. No hay que instalar nada.
3. Si Windows avisa de que no conoce el programa, pulsa **Más información** y **Ejecutar de todas formas**. Pasa porque no está firmado.

Necesita Windows 10 u 11 de 64 bits. Funciona sin conexión y lo que haces se queda en tu ordenador, en `%USERPROFILE%\AppData\LocalLow\Laboratorio IA`.

## Qué se puede hacer

- **Ocho lecciones.** Cada una plantea una pregunta en tres viñetas («¿Qué pasa si lo que siente no le basta?») y la respuesta se descubre probando.
- **Mirar dentro.** Se ven las neuronas encenderse mientras decide. Si apagas algunas, ves qué deja de saber.
- **Cambiar lo que siente y lo que le da premio**, y comparar cómo aprende antes y después.
- **Construir circuitos** con paredes, lava, queso, semáforos y zombis. El programa comprueba que se puede llegar.
- **Arena**, para enfrentar cerebros ya entrenados.

| | |
|---|---|
| ![Una lección contada en viñetas](docs/historieta.webp) | ![La red de neuronas del cubo mientras decide](docs/cerebro.webp) |

## Quién aprende y cómo

Nada está guionizado: los cuatro aprenden de verdad, en tu ordenador, con métodos que se usan fuera de aquí.

| Personaje | Cómo aprende | Nombre técnico |
|---|---|---|
| Cubo | Una red de neuronas repite más lo que le dio premio | PPO |
| Rata | Apunta en un cuaderno cuánto vale cada movimiento en cada situación | Q-learning |
| Persona | Salen 16, y el grupo siguiente imita a las 4 mejores | Entropía cruzada |
| Coche | Corren 30, y los 9 mejores tienen hijos con pequeños cambios | Algoritmo genético |

Prácticas que necesitó cada uno para dominar la lección. Son cuatro pruebas por casilla y el valor central:

| Lección | Cubo | Rata | Persona | Coche |
|---|---:|---:|---:|---:|
| El muro | 128 | 276 | 496 | 1.140 |
| Pasillos | 472 | 72 | 1.056 | 3.780 |
| La ronda | 576 | 376 | falla 2 de 4 | falla 3 de 4 |
| El laberinto | 312 | 44 | 1.472 | 2.520 |

Ninguno gana siempre, y el programa deja comprobar por qué.

![El editor de circuitos](docs/construir.webp)

## El código

Está hecho con Unity 6000.0.84f1 y C#. El aprendizaje está escrito desde cero, sin bibliotecas de inteligencia artificial, y no depende de Unity.

| Carpeta | Qué hay |
|---|---|
| `Assets/Scripts/RL/Learners.cs` | Los cuatro métodos de aprendizaje |
| `Assets/Scripts/RL/Mlp.cs` | La red de neuronas y su ajuste |
| `Assets/Scripts/RL/Taller/` | Circuitos, sentidos, premios, entrenamiento y lecciones |
| `Assets/Scripts/Game/` | Pantallas, escenario y sonido |
| `Assets/Scripts/UI/Lapiz.cs` | Los personajes de las historietas, dibujados con código |
| `TallerCheck/`, `RLCheck/`, `ArenaCheck/` | Pruebas de consola: cada personaje contra cada lección, sin abrir Unity |

Para compilarlo, abre la carpeta con esa versión de Unity y llama a `LaboratorioIA.BuildScript.Build`. El programa sale en `Build/`.

## Licencia

El código es [MIT](LICENSE). Los modelos, los dibujos y la música están hechos para este programa. Las letras son Familjen Grotesk, Fraunces y Nunito, con licencia OFL; sus textos están en `Assets/UI/Fonts/`.
