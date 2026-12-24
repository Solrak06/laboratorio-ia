// Plantillas de la arena multiagente.
using System;
using System.Collections.Generic;

namespace LaboratorioIA.RL
{
    public class ArenaTemplate
    {
        public string id, title, description, icon;
        public Func<ArenaConfig> make;
        public CharacterKind brain1; public CharacterKind? brain2;
        public bool experimental;   // aprendizaje no verificado todavia
    }

    public static class ArenaTemplates
    {
        public static ArenaConfig Sumo(string rival) => new ArenaConfig
        {
            mode = ArenaMode.Sumo, title = $"Sumo: Jimmy contra {ArenaKind.All[rival].nombre.ToLower()}",
            ringRadius = 3f, timeLimit = 15f, shapingWeight = 0.6f,
            objectiveText = "Saca al rival del ring sin salirte", rewardWin = 1f, rewardLoss = -1f, rewardTimeout = -0.5f, kinds = new[] { "cubo", rival }, teams = new[] { 0, 1 }, controllers = new[] { "cerebro", rival },
        };

        // ------------------------------------------------------------------ episodios nuevos
        /// Mapa de tanques (estilo Wii Play): bloques que tapan la vision y en los que rebotan las balas.
        public static readonly float[] TankMap =
        {
            0f, 0f, 0.35f, 1.5f,      -3f, 2f, 1.1f, 0.3f,     3f, -2f, 1.1f, 0.3f,
            -3.2f, -2.3f, 0.3f, 0.8f,  3.2f, 2.3f, 0.3f, 0.8f,
        };
        public static ArenaConfig Tank(string rival) => new ArenaConfig
        {
            mode = ArenaMode.Tanques, title = "Tanques: Jimmy contra el " + ArenaKind.All[rival].nombre.ToLower(), halfX = 6.5f, halfY = 4.5f, timeLimit = 30f, drawReward = -0.3f,
            objectiveText = "Destruye el tanque rival", rewardWin = 1f, rewardLoss = -1f, rewardTimeout = -0.5f,
            shapingWeight = 0.4f, boxes = TankMap, kinds = new[] { "tanque_jimmy", rival }, teams = new[] { 0, 1 }, controllers = new[] { "cerebro", rival },
        };

        public static ArenaConfig Boxing(string kind, string ctrl) => new ArenaConfig
        {
            mode = ArenaMode.Boxeo, title = "Boxeo: Jimmy contra el " + ArenaKind.All[kind].nombre.ToLower(), halfX = 2.6f, halfY = 2.6f, timeLimit = 30f, drawReward = -0.2f,
            objectiveText = "Gana el combate: por KO (mejor) o a los puntos", rewardWin = 1f, rewardLoss = -1f, rewardTimeout = -0.5f, rewardTimeoutWin = 0.6f, rewardTimeoutLoss = -0.6f,
            shapingWeight = 0.3f, kinds = new[] { "cubo", kind }, teams = new[] { 0, 1 }, controllers = new[] { "cerebro", ctrl },
        };

        /// Casa con muebles para esconderse.
        public static readonly float[] HideMap =
        {
            -3f, 1.5f, 0.9f, 0.35f,   -3f, -1.6f, 0.35f, 0.9f,   0f, 0f, 1.2f, 0.35f,   0f, 2.7f, 0.35f, 0.9f,
            3f, -1.3f, 0.9f, 0.35f,   3.1f, 2f, 0.35f, 0.7f,   -1.2f, -2.9f, 0.7f, 0.35f,   4.6f, 0.3f, 0.35f, 0.9f,
        };
        public static ArenaConfig HideSeek(string[] seekers, float time)
        {
            var kinds = new List<string> { "cubo" }; kinds.AddRange(seekers);
            var teams = new List<int> { 0 }; foreach (var _ in seekers) teams.Add(1);
            var ctrls = new List<string> { "cerebro" }; foreach (var _ in seekers) ctrls.Add("buscador");
            return new ArenaConfig
            {
                mode = ArenaMode.Escondite, title = "Escondite", halfX = 6f, halfY = 4.5f, timeLimit = time, prepTime = 3f, shapingWeight = 0.3f,
                objectiveText = "Que no te encuentren hasta que se acabe el tiempo", timeoutIsSuccess = true, rewardWin = 1f, rewardTimeoutWin = 1f, rewardLoss = -1f,
                boxes = HideMap, kinds = kinds.ToArray(), teams = teams.ToArray(), controllers = ctrls.ToArray(),
            };
        }

        /// Ciudad abandonada: coches y cajas; la puerta de salida en el lado derecho.
        public static readonly float[] ZombieMap =
        {
            -3.5f, 1.6f, 0.9f, 0.5f,   -3.5f, -2f, 0.5f, 0.9f,   -0.5f, 0.2f, 1.1f, 0.5f,   1.5f, -2.6f, 0.6f, 0.6f,
            2.5f, 2.3f, 1.0f, 0.4f,    4.6f, -0.4f, 0.5f, 1.2f,
        };
        public static ArenaConfig Zombies(int n)
        {
            var kinds = new List<string> { "cubo" }; var teams = new List<int> { 0 }; var ctrls = new List<string> { "cerebro" };
            for (int i = 0; i < n; i++) { kinds.Add("zombi"); teams.Add(1); ctrls.Add("zombi"); }
            return new ArenaConfig
            {
                mode = ArenaMode.Apocalipsis, title = $"Apocalipsis: {n} zombis", halfX = 7f, halfY = 4.5f, timeLimit = 30f, drawReward = -0.5f, shapingWeight = 1.0f,
                objectiveText = "Llega a la puerta de salida sin que te atrape un zombi", rewardWin = 1f, rewardLoss = -1f, rewardTimeout = -0.5f,
                boxes = ZombieMap, exitX = 6.25f, exitY = 3.0f, exitR = 0.7f, kinds = kinds.ToArray(), teams = teams.ToArray(), controllers = ctrls.ToArray(),
            };
        }

        /// Futbol por etapas: Jimmy (equipo 0) ataca la porteria derecha; el primer gol decide.
        public static ArenaConfig FootballStage(string[] rivals, string[] ctrls)
        {
            var kinds = new List<string> { "cubo" }; kinds.AddRange(rivals);
            var teams = new List<int> { 0 }; foreach (var _ in rivals) teams.Add(1);
            var c = new List<string> { "cerebro" }; c.AddRange(ctrls);
            return new ArenaConfig
            {
                mode = ArenaMode.Futbol, title = "Futbol", halfX = 5f, halfY = 3.5f, goalHalfWidth = 1.2f, timeLimit = 25f, firstGoalWins = true, shaping = true,
                objectiveText = "Mete gol en la portería rival", rewardWin = 1f, rewardLoss = -1f, rewardTimeout = -0.5f,
                kinds = kinds.ToArray(), teams = teams.ToArray(), controllers = c.ToArray(),
            };
        }

        /// Curriculo: rival actual (50 %) mezclado con los anteriores para no olvidarlos.
        public static ArenaConfig SumoCurriculo(string current, string[] previous, bool shaping)
        {
            var c = Sumo(current); c.shaping = shaping;
            var pool = new System.Collections.Generic.List<string> { current }; pool.AddRange(previous);
            c.rivalPool = pool.ToArray();
            return c;
        }

        public static readonly List<ArenaTemplate> All = new List<ArenaTemplate>
        {
            new ArenaTemplate { id = "sumo-perro", title = "Sumo · Jimmy contra el perro", icon = "sumo", description = "Saca al perro del ring sin salirte. El perro está programado (persigue y empuja).", make = () => Sumo("perro"), brain1 = CharacterKind.Cubo },
            new ArenaTemplate { id = "sumo-cerdo", title = "Sumo · Jimmy contra el cerdo", icon = "sumo", description = "El cerdo pesa mas del doble y embiste en línea recta.", make = () => Sumo("cerdo"), brain1 = CharacterKind.Cubo },
            new ArenaTemplate { id = "sumo-ganso", title = "Sumo · Jimmy contra el ganso", icon = "sumo", description = "Ligero, rápido y en zigzag.", make = () => Sumo("ganso"), brain1 = CharacterKind.Cubo },
            new ArenaTemplate { id = "sumo-grupal", title = "Sumo · todos contra todos", icon = "sumo", description = "Jimmy contra el perro, el cerdo y el ganso a la vez: gana el último dentro.",
                make = () => new ArenaConfig { mode = ArenaMode.SumoGrupal, title = "Sumo todos contra todos", ringRadius = 3.6f, timeLimit = 20f,
                    kinds = new[] { "cubo", "perro", "cerdo", "ganso" }, teams = new[] { 0, 1, 2, 3 }, controllers = new[] { "cerebro", "perro", "cerdo", "ganso" } }, brain1 = CharacterKind.Cubo, experimental = true },
            new ArenaTemplate { id = "futbol-1v1", title = "Fútbol · cubo contra rata", icon = "futbol", description = "Dos cerebros distintos (PPO contra Q-learning) aprenden a la vez y se van anotando los puntos.",
                make = () => new ArenaConfig { mode = ArenaMode.Futbol, title = "Fútbol 1 contra 1", halfX = 6f, halfY = 4f, timeLimit = 30f, shaping = true,
                    kinds = new[] { "cubo", "rata" }, teams = new[] { 0, 1 }, controllers = new[] { "cerebro", "cerebro2" } }, brain1 = CharacterKind.Cubo, brain2 = CharacterKind.Rata, experimental = true },
            new ArenaTemplate { id = "futbol-2v2", title = "Fútbol · 2 contra 2", icon = "futbol", description = "Dos cubos (PPO) contra dos personas (entropía cruzada). Puntos por gol.",
                make = () => new ArenaConfig { mode = ArenaMode.Futbol, title = "Fútbol 2 contra 2", halfX = 7f, halfY = 4.5f, timeLimit = 30f, shaping = true,
                    kinds = new[] { "cubo", "cubo", "persona", "persona" }, teams = new[] { 0, 0, 1, 1 }, controllers = new[] { "cerebro", "cerebro", "cerebro2", "cerebro2" } },
                brain1 = CharacterKind.Cubo, brain2 = CharacterKind.Persona },
            new ArenaTemplate { id = "pilla", title = "Pilla-pilla · perro contra rata", icon = "pilla", description = "El cubo persigue (PPO) y la rata huye (Q-learning). Punto por cada pillada.",
                make = () => new ArenaConfig { mode = ArenaMode.Pilla, title = "Pilla-pilla", halfX = 5f, halfY = 5f, timeLimit = 25f, shaping = true,
                    kinds = new[] { "cubo", "rata" }, teams = new[] { 0, 1 }, controllers = new[] { "cerebro", "cerebro2" } }, brain1 = CharacterKind.Cubo, brain2 = CharacterKind.Rata },
            new ArenaTemplate { id = "quesos", title = "Quesos · duelo de recolectores", icon = "quesos", description = "Dos cerebros compiten por coger quesos que aparecen al azar.",
                make = () => new ArenaConfig { mode = ArenaMode.Quesos, title = "Duelo de quesos", halfX = 5f, halfY = 5f, timeLimit = 25f, shaping = true, cheeses = 3,
                    kinds = new[] { "rata", "persona" }, teams = new[] { 0, 1 }, controllers = new[] { "cerebro", "cerebro2" } }, brain1 = CharacterKind.Rata, brain2 = CharacterKind.Persona },
            new ArenaTemplate { id = "carrera", title = "Carrera · contra 3 corredores", icon = "carrera", description = "El cubo aprende a ganar a tres corredores programados (se puede empujar).",
                make = () => new ArenaConfig { mode = ArenaMode.Carrera, title = "Carrera", halfX = 3.5f, raceLength = 18f, timeLimit = 20f, shaping = true,
                    kinds = new[] { "cubo", "persona", "perro", "rata" }, teams = new[] { 0, 1, 2, 3 }, controllers = new[] { "cerebro", "corredor", "corredor", "corredor" } }, brain1 = CharacterKind.Cubo, experimental = true },
        };
    }
}
