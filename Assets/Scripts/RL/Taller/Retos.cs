// Retos de fabrica: cada uno ensena una idea y propone un experimento. Todos se comprueban con TallerCheck.
using System.Collections.Generic;

namespace LaboratorioIA.RL
{
    public class Reto
    {
        public string id, idea, prueba; public Mapa mapa;
        /// Lo que ensena: el tema, la pregunta de la portada, la conclusion y donde pasa eso de verdad.
        public string tema, pregunta, aprendido, real;
        /// La pregunta antes del experimento, para que la persona se moje antes de mirar.
        public string duda;
        /// Lo que suele pasar con el experimento, medido (work/medidas-personajes.txt): 1 antes, 2 parecido, 3 tarda mas, 4 no aprende. Sirve para decir si lo que ha salido es lo normal o es suerte.
        public int espera; public string normal;
        /// Aplica el experimento propuesto (el boton «Pruebalo»).
        public System.Action<Mapa> cambio;
    }

    public static class Retos
    {
        static List<Reto> lista;
        public static List<Reto> Todos => lista ??= Crear();

        static List<Reto> Crear()
        {
            var r = new List<Reto>();
            void Add(string id, string idea, string prueba, System.Action<Mapa> cambio, Mapa m, System.Action<Mapa> ajustes = null)
            { m.id = id; ajustes?.Invoke(m); r.Add(new Reto { id = id, idea = idea, prueba = prueba, cambio = cambio, mapa = m }); }

            Add("primeros-pasos", "Nadie le dice cómo llegar. Solo recibe un premio cuando se acerca.",
                "Quítale el premio por acercarse", m => m.acercarse = 0,
                Mapa.DeTexto("Primeros pasos",
                    "..........",
                    "........B.",
                    "..........",
                    "..........",
                    "..........",
                    ".A........",
                    ".........."), m => { m.olfato = false; });

            Add("el-muro", "La brújula apunta a la meta, pero hay una pared en medio.",
                "Déjale solo los ojos", m => m.brujula = m.olfato = false,
                Mapa.DeTexto("El muro",
                    "............",
                    "......#...B.",
                    "......#.....",
                    "......#.....",
                    "......#.....",
                    "......#.....",
                    ".A....#.....",
                    "............"));

            Add("pasillos", "Aquí ir recto no sirve: hay que alejarse para poder llegar.",
                "Apágale el olfato", m => m.olfato = false,
                Mapa.DeTexto("Pasillos",
                    "...........B",
                    ".###########",
                    "............",
                    "###########.",
                    "............",
                    ".###########",
                    "A..........."));

            Add("suelo-de-lava", "Si pisa la lava, se acabó. ¿Se arriesga o da un rodeo?",
                "Prueba con el coche", m => m.quien = CharacterKind.Coche,
                Mapa.DeTexto("Suelo de lava",
                    "............",
                    ".A...~~...B.",
                    ".....~~.....",
                    ".....~~.....",
                    ".....~~.....",
                    ".....~~.....",
                    "............",
                    "............"));

            Add("la-tentacion", "El queso da premio, pero la meta está en otro sitio.",
                "Prémiale solo el queso", m => { m.queso = 1f; m.acercarse = 0f; m.llegar = 0f; m.prisa = 0f; },
                Mapa.DeTexto("La tentación",
                    "o.o........",
                    "...........",
                    ".o..##.....",
                    "....##.....",
                    ".A......B..",
                    "...........",
                    "..........."));

            Add("la-ronda", "Los zombis van y vienen. Tiene que esperar su momento.",
                "Ciérrale los ojos", m => m.ojos = false,
                Mapa.DeTexto("La ronda",
                    "...........",
                    ".........B.",
                    "...........",
                    "##..z....##",
                    "...........",
                    "...........",
                    "##....z..##",
                    "...........",
                    ".A........."));

            Add("luz-roja", "Cuando el semáforo se pone rojo, el que se mueve pierde.",
                "Quítale el castigo", m => m.peligro = 0,
                Mapa.DeTexto("Luz roja",
                    "....S....",
                    ".........",
                    "....B....",
                    ".........",
                    ".........",
                    ".........",
                    ".........",
                    ".........",
                    ".........",
                    "....A...."));

            Add("laberinto", "Callejones, atajos y un solo premio al final.",
                "Prueba con otro personaje", m => m.quien = CharacterKind.Rata,
                Mapa.DeTexto("El laberinto",
                    "........#.....B",
                    ".######.#.#.###",
                    ".#......#.#....",
                    ".#.######.####.",
                    ".#......#....#.",
                    ".######.####.#.",
                    "......#......#.",
                    "#####.########.",
                    "A.............."));
            void Ensena(string id, string tema, string pregunta, string aprendido, string real) { var x = r.Find(q => q.id == id); x.tema = tema; x.pregunta = pregunta; x.aprendido = aprendido; x.real = real; }
            Ensena("primeros-pasos", "El premio", "¿Cómo aprende si nadie le explica nada?", "Una IA así no recibe instrucciones: recibe premios.", "Así se enseña a andar a muchos robots: puntos por avanzar, no explicaciones.");
            Ensena("el-muro", "Los sentidos", "¿Qué pasa si lo que siente no le basta?", "Una IA solo puede decidir con lo que siente.", "Un coche autónomo sin una de sus cámaras no sabe qué hay en ese lado.");
            Ensena("pasillos", "El rodeo", "¿Se alejará de la meta para poder llegar?", "A veces hay que alejarse para llegar, y eso cuesta descubrirlo.", "En el ajedrez también conviene a veces perder una pieza para ganar la partida.");
            Ensena("suelo-de-lava", "El riesgo", "¿Se arriesga o da un rodeo?", "El castigo le enseña dónde no pisar. Cada cerebro aprende eso a su manera.", "A un robot caro se le castigan los golpes en la simulación, antes de dejarlo suelto.");
            Ensena("la-tentacion", "El premio que engaña", "¿Y si prefiere el queso?", "Una IA aprende lo que premias, no lo que tú querías.", "En 2016, una IA que jugaba a carreras de barcos prefería dar vueltas recogiendo puntos a acabar la carrera.");
            Ensena("la-ronda", "La paciencia", "¿Sabrá esperar su momento?", "Para esquivar algo que se mueve, primero hay que poder verlo.", "Un robot de almacén hace lo mismo cuando se le cruza una persona: mirar, esperar y pasar.");
            Ensena("luz-roja", "El castigo", "¿Por qué iba a pararse en rojo?", "No entiende las normas: aprende que saltárselas le sale caro.", "Las IA que conversan también se ajustan así: hay personas que puntúan sus respuestas.");
            Ensena("laberinto", "Cada cerebro, a lo suyo", "¿Qué cerebro ganará aquí?", "No hay un cerebro mejor que todos: depende del problema.", "Por eso existen tantos tipos de IA. Para jugar, traducir o conducir no sirve la misma.");
            foreach (var (id, d) in new[] { ("primeros-pasos", "¿Y si solo le das premio al llegar, y nada por acercarse?"), ("el-muro", "¿Y si solo le quedan los ojos, sin brújula ni olfato?"), ("pasillos", "¿Y si aquí también pierde el olfato?"), ("suelo-de-lava", "¿Y si en vez del cubo lo intenta el coche?"),
                ("la-tentacion", "¿Y si solo le das premio por comer queso?"), ("la-ronda", "¿Y si no puede ver a los zombis?"), ("luz-roja", "¿Y si perder no le quitara puntos?"), ("laberinto", "¿Y si lo intenta la rata?") }) r.Find(x => x.id == id).duda = d;
            foreach (var (id, e, n) in new[] { ("primeros-pasos", 3, "sin ese premio suele tardar 3 o 4 veces más"), ("el-muro", 3, "solo con los ojos suele tardar más de 10 veces más, o no conseguirlo"), ("pasillos", 3, "sin olfato suele tardar unas 4 veces más, o no conseguirlo"),
                ("suelo-de-lava", 3, "al coche le suele costar unas 5 veces más"), ("la-tentacion", 3, "premiando solo el queso suele tardar más de 10 veces más, o no conseguirlo"), ("la-ronda", 4, "sin ojos casi nunca lo consigue"), ("luz-roja", 3, "sin castigo suele tardar unas 10 veces más"),
                ("laberinto", 1, "la rata suele necesitar aquí menos de la mitad de prácticas que el cubo") }) { var x = r.Find(q => q.id == id); x.espera = e; x.normal = n; }
            return r;
        }

        /// Plantillas para empezar a construir: escenarios a medio hacer, con una idea cada uno.
        static List<Reto> plantillas;
        public static List<Reto> Plantillas => plantillas ??= new List<Reto>
        {
            P("En blanco", "Solo la salida y la meta. Todo lo demás, tuyo.", "............", "............", "..........B.", "............", "............", "............", ".A..........", "............"),
            P("Río de lava", "Con dos puentes: ¿cuál elegirá?", "............", ".A..........", "............", "~~.~~~~~~.~~", "~~.~~~~~~.~~", "............", "..........B.", "............"),
            P("Habitaciones", "Para ver si encuentra las puertas.", ".....#......", ".A...#......", "............", ".....#......", "##.#####.###", ".....#......", "..........B.", ".....#......"),
            P("Patio de zombis", "Tres rondas que hay que cruzar a tiempo.", "...........B", "............", "...z........", "............", "......z.....", "............", ".........z..", "............", "A..........."),
            P("Luz roja, luz verde", "Con paredes: no siempre ve el semáforo.", "....S....", "....B....", ".........", "..#...#..", ".........", "....#....", ".........", ".........", "....A...."),
            P("Banquete", "Queso por todas partes. ¿Llegará a la meta?", "............", ".o...o....o.", "............", "............", ".A...o....B.", "............", ".o...o....o.", "............"),
            P("Zigzag peligroso", "Paredes y lava: aquí un error sale caro.", "A.....~.....", "......~.....", "..#...~..#..", "..#......#..", "..#...~..#..", "......~.....", "......~....B"),
        };
        static Reto P(string nombre, string idea, params string[] filas) => new Reto { id = "plantilla", idea = idea, mapa = Mapa.DeTexto(nombre, filas) };

        public static Reto Por(string id) { foreach (var r in Todos) if (r.id == id) return r; return null; }
    }
}
