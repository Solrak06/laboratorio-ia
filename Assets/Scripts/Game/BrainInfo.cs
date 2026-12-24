// Explicacion completa de como aprende cada cerebro (se muestra al elegirlo).
// Los parametros citados son los que usa el codigo (Learners.cs / World.cs).
using LaboratorioIA.RL;

namespace LaboratorioIA.Game
{
    public class BrainInfo
    {
        public CharacterKind kind;
        public string title, tagline, family, idea;
        public string[] steps, strengths, weaknesses, parameters, tips;
        public string measured;

        public static BrainInfo For(CharacterKind k)
        {
            switch (k)
            {
                case CharacterKind.Cubo:
                    return new BrainInfo
                    {
                        kind = k, title = "Cubo · PPO", family = "Gradiente de política (red neuronal)",
                        tagline = "Una red neuronal que ajusta poco a poco las probabilidades de cada acción.",
                        idea = "Es el mismo tipo de algoritmo que usan los agentes de Unity ML-Agents. El cubo tiene una red «actor» que da la probabilidad de cada acción y una red «crítico» que estima cuanto premio espera conseguir desde cada situación.",
                        steps = new[]
                        {
                            "Observa 16 numeros y la red actor da probabilidades para avanzar/parar/retroceder y girar.",
                            "Elige una acción SORTEANDO segun esas probabilidades: al principio todas son parecidas, por eso parece aleatorio.",
                            "Guarda lo que vio, lo que hizo y la recompensa de cada decisión.",
                            "Al terminar el intento (o tras reunir unos 4096 pasos en modo automático) calcula la «ventaja»: si cada acción salió mejor o peor de lo que el crítico esperaba.",
                            "Sube un poco la probabilidad de las acciones que salieron mejor y baja las peores, sin cambiar demasiado de golpe (recorte PPO de 0,2).",
                            "Repite: con muchos intentos las buenas decisiones se vuelven casi seguras.",
                        },
                        strengths = new[] { "Aprende comportamientos finos y continuos.", "Generaliza bien a inicios distintos.", "Es el estandar en juegos y robótica simulada." },
                        weaknesses = new[] { "Necesita muchos pasos de experiencia.", "Si deja de explorar puede quedarse en «avanzar siempre» (por eso hay un bonus de exploración)." },
                        parameters = new[] { "Redes 16 → 64 → 64 → 6 (actor) y 16 → 64 → 64 → 1 (crítico), tanh", "Adam, tasa 0,0003", "γ = 0,99, λ (GAE) = 0,95", "Recorte 0,2 · 4 épocas · lotes de 256", "Bonus de entropía 0,02", "16 copias a la vez al entrenar" },
                        tips = new[] { "Pulsa Entrenar: con un solo intento casi no hay experiencia para aprender.", "Si se atasca, «Cerebro nuevo» y vuelve a probar: la semilla cambia." },
                        measured = "En nuestras pruebas: meta 6–11 intentos, muro 23–113, luz roja 96–156 (x16 copias).",
                    };
                case CharacterKind.Rata:
                    return new BrainInfo
                    {
                        kind = k, title = "Rata · Q-learning", family = "Aprendizaje por valor (tabla)",
                        tagline = "Una tabla gigante que apunta cuanto vale cada acción en cada situación.",
                        idea = "La rata simplifica lo que ve en 768 situaciones (hacia dónde está el objetivo, si está cerca, si hay paredes delante o a los lados, si se mueve y el color de la luz). Para cada situación guarda 9 numeros: el valor de cada combinación de avance y giro.",
                        steps = new[]
                        {
                            "Convierte las 16 observaciones en una de 768 situaciones.",
                            "Con probabilidad ε elige una acción al azar (explorar); si no, la de mayor valor en la tabla.",
                            "Tras cada decisión actualiza esa casilla: valor ← valor + 0,2 · (recompensa + 0,97 · mejor valor siguiente − valor).",
                            "Al acabar cada intento reduce ε (explora menos y aprovecha mas lo aprendido).",
                            "Poco a poco los valores se propagan hacia atrás: la casilla «delante de la meta» vale mucho, y las anteriores también.",
                        },
                        strengths = new[] { "Muy rápido y fácil de entender: puedes ver cuantas casillas ha aprendido.", "Aprende en cada paso, no solo al final." },
                        weaknesses = new[] { "Solo distingue lo que cabe en la tabla: situaciones parecidas cuentan igual.", "No escala a mundos con muchos detalles." },
                        parameters = new[] { "768 estados × 9 acciones", "α = 0,2 · γ = 0,97", "ε inicial 1,0 → x0,97 por intento → mínimo 0,03", "8 copias comparten la tabla al entrenar" },
                        tips = new[] { "Mira el panel: «celdas aprendidas» crece al explorar.", "En luz roja aprende a parar porque la luz forma parte de la situación." },
                        measured = "En nuestras pruebas: meta 8–14 intentos, muro 106–210, luz roja 111–175 (x8 copias).",
                    };
                case CharacterKind.Persona:
                    return new BrainInfo
                    {
                        kind = k, title = "Persona · Entropía cruzada", family = "Busqueda por población (evolutiva)",
                        tagline = "Una multitud prueba variantes del cerebro y se queda con lo mejor.",
                        idea = "No hay gradientes: se mantiene una «receta» media de cerebro (pesos de una red pequeña) y una incertidumbre por cada peso. Cada ronda se sacan 16 variantes al azar alrededor de la receta y cada una se juega 2 veces con inicios distintos.",
                        steps = new[]
                        {
                            "Genera 16 cerebros variando la receta media segun la incertidumbre.",
                            "Las 32 personas corren a la vez (2 por variante); cada una decide sin azar con su cerebro.",
                            "Puntua cada variante con la media de sus dos intentos (así la suerte pesa menos).",
                            "Toma el 25 % mejor y recalcula la receta media y la incertidumbre a partir de ellas.",
                            "Si deja de mejorar, vuelve a ampliar la busqueda; si en 150 rondas nadie llega, empieza una busqueda nueva.",
                        },
                        strengths = new[] { "Robusto y sencillo; no necesita derivadas.", "Muy visual: ves a toda la multitud mejorar." },
                        weaknesses = new[] { "Necesita poblaciones grandes.", "Puede atascarse en una solución mediocre (por eso reinicia)." },
                        parameters = new[] { "Red 16 → 12 → 6 (tanh)", "16 variantes x 2 intentos por ronda", "Elite 25 %, incertidumbre mínima 0,12", "Reexploración tras 60 rondas sin mejora; reinicio tras 150 sin éxito" },
                        tips = new[] { "Al principio verás caer a casi todos en rojo: es normal.", "El agente 0 de cada ronda usa la receta media actual." },
                        measured = "En nuestras pruebas: meta 2–15 rondas, muro 9–47, luz roja 13–442 (9/9 semillas).",
                    };
                default:
                    return new BrainInfo
                    {
                        kind = k, title = "Coche · Algoritmo genético", family = "Evolución (selección natural simulada)",
                        tagline = "Los mejores conductores tienen descendencia; los hijos mezclan y mutan sus cerebros.",
                        idea = "Hay una población de 30 conductores, cada uno con su propia red neuronal. Cada generación conducen todos a la vez; los que mas avanzan sobreviven y se cruzan.",
                        steps = new[]
                        {
                            "Los 30 coches recorren el nivel a la vez, cada uno con su cerebro.",
                            "Se ordenan por puntuación (progreso, meta, tiempo, eliminaciones).",
                            "Los 4 mejores pasan intactos a la siguiente generación (elite).",
                            "El resto nace de cruzar dos padres del 30 % mejor: cada peso viene de uno u otro.",
                            "Se aplica mutación: el 12 % de los pesos cambia un poco al azar.",
                            "El mejor de cada generación es el «campeon» que se usa en las pruebas sin azar.",
                        },
                        strengths = new[] { "Encuentra soluciones creativas.", "Funciona aunque el premio sea muy irregular." },
                        weaknesses = new[] { "Desperdicia mucha experiencia (solo cuenta la puntuación final).", "El coche necesita velocidad para girar: le cuesta mas maniobrar." },
                        parameters = new[] { "Red 16 → 16 → 6 por conductor", "Población 30 · elite 4", "Cruce uniforme entre el 30 % mejor", "Mutación 12 % con desviación 0,25" },
                        tips = new[] { "Usa Turbo: cada generación es rapida y el time-lapse se ve muy bien.", "En luz roja aprende a ir algo mas despacio para poder frenar." },
                        measured = "En nuestras pruebas: meta 6–61 generaciones, muro 5–19, luz roja 11–676.",
                    };
            }
        }
    }
}
