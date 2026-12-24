// Episodios de Jimmy: un unico cerebro PPO aprende un juego por etapas (rivales o dificultades crecientes).
// Etapas, mezcla de etapas ya superadas (contra el olvido), repaso final, puntos de control, evaluacion
// congelada con semillas separadas y repeticiones grabadas. Nada aqui decide resultados: salen de la simulacion.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaboratorioIA.RL
{
    public class EpisodeStage
    {
        public string id;          // identificador (en mezclas: el controlador del rival)
        public string name;        // como se nombra en pantalla ("el perro", "3 zombis"...)
        public string rivalKind;   // tipo del rival (agente 1) si la etapa es "otro rival"; null si cambia el escenario
        public bool help;          // la ayuda declarada actua en esta etapa
        public Func<ArenaConfig> make;
    }

    public class EpisodeDef
    {
        public string id, number, title, subtitle, file, learnerKind = "cubo", helpText = "";
        public EpisodeStage[] stages;
        public bool mixable;       // las etapas solo cambian el rival (se pueden mezclar en una misma partida)
        public bool helpDefault = true;
        public float reviewWinFraction = 0.6f;
        public float testPassFraction = 0.8f;   // victorias necesarias en cada prueba de etapa
        public string goalWord = "vence";   // "vence a los tres", "escapa"...
        public string defaultObjective = "ganar";
        public EpisodeStage Stage(string id) => stages.First(s => s.id == id);
        public string StageName(string id) => stages.FirstOrDefault(s => s.id == id)?.name ?? id;
    }

    public class JimmyProgram
    {
        public readonly EpisodeDef def;
        public string[] Stages => def.stages.Select(s => s.id).ToArray();
        /// Semillas de evaluacion: rango propio, lejos de las de entrenamiento y pruebas.
        public const int EvalSeedBase = 7_000_000;
        /// Semillas del repaso final (distintas de entrenamiento, pruebas y evaluacion).
        public const int ReviewSeedBase = 5_000_000;
        public readonly MatchSession session;
        public int stage;
        public bool shaping;                    // ayuda declarada (solo en las etapas que la piden)
        public bool mixPrevious = true;         // mezclar etapas ya superadas (contra el olvido), si el episodio lo permite
        public readonly int seed;
        public readonly List<CheckpointInfo> checkpoints = new List<CheckpointInfo>();
        public readonly Dictionary<int, byte[]> checkpointData = new Dictionary<int, byte[]>();
        public readonly int[] stageGoalAt;
        public readonly List<string> notes = new List<string>();
        public int reviewMatches = 5;
        /// Objetivo del cerebro (ganar / sobrevivir / no_perder): que cuenta como exito.
        public string objective;
        public bool consolidating; public string focus;
        public int finishedAt = -1;
        public List<EvalResult> lastReview = new List<EvalResult>();

        public JimmyProgram(int seed) : this(Episodes.Sumo, seed) { }

        public JimmyProgram(EpisodeDef def, int seed, bool? shaping = null)
        {
            this.def = def; this.seed = seed; this.shaping = shaping ?? def.helpDefault; objective = def.defaultObjective;
            stageGoalAt = Enumerable.Repeat(-1, def.stages.Length).ToArray();
            session = new MatchSession(def.stages[0].make(), CharacterKind.Cubo, null, seed);
            if (session.brains[0] is PpoLearner p) p.UpdateEveryAttempt = true;    // aprende al terminar cada intento (una partida)
            session.testPassFraction = def.testPassFraction;
            ApplyStage();
            SaveCheckpoint("politica inicial (sin entrenar)");
        }

        public string Rival => consolidating && focus != null ? focus : Stages[stage];
        public string RivalName => def.StageName(Rival);
        public bool Finished => finishedAt >= 0;
        int StageIndex(string id) => Array.IndexOf(Stages, id);

        public ArenaConfig TrainConfig()
        {
            var st = def.Stage(Rival);
            var c = Make(Rival); c.objective = objective;
            if (def.mixable)
            {
                IEnumerable<EpisodeStage> others = consolidating && focus != null ? def.stages.Where(s => s.id != focus)
                                                 : mixPrevious ? def.stages.Take(stage) : Enumerable.Empty<EpisodeStage>();
                var pool = new[] { st }.Concat(others).ToArray();
                if (pool.Length > 1) { c.rivalPool = pool.Select(s => s.id).ToArray(); c.rivalPoolKinds = pool.Select(s => s.rivalKind).ToArray(); c.rivalPoolCurrent = consolidating ? 0.5f : MixCurrent; }
                c.shaping = shaping && def.stages.Any(s => s.help);
                c.helpAgainst = def.stages.Where(s => s.help).Select(s => s.rivalKind).ToArray();   // la ayuda solo en esas partidas
            }
            else c.shaping = shaping && st.help;
            return c;
        }

        /// Episodios cuyas etapas no se pueden mezclar en una partida (cambia el numero de participantes):
        /// antes de cada intento de entrenamiento, el 30 % de las veces se repasa una etapa ya superada.
        public float alternateFraction = 0.3f;
        readonly Random altRng = new Random(12345);
        ArenaConfig currentTrain;
        readonly Dictionary<string, ArenaConfig> altCache = new Dictionary<string, ArenaConfig>();

        public void BeforeTrainingAttempt()
        {
            if (def.mixable || !mixPrevious) return;
            var others = consolidating && focus != null ? Stages.Where(x => x != focus).ToArray() : Stages.Take(stage).ToArray();
            if (others.Length == 0 || altRng.NextDouble() >= alternateFraction) { session.SwapTrainConfig(currentTrain); return; }
            var pick = others[altRng.Next(others.Length)];
            if (!altCache.TryGetValue(pick, out var c)) { c = Make(pick); c.shaping = shaping && def.Stage(pick).help; c.objective = objective; altCache[pick] = c; }
            session.SwapTrainConfig(c);
        }

        /// Las pruebas del objetivo son SIEMPRE de la etapa actual, sin ayudas ni mezcla.
        ArenaConfig TestConfig(string id) { var c = Make(id); c.shaping = false; c.objective = objective; return c; }

        /// Obstaculos editados por el usuario (editor de escenario). null = el mapa original. Son obstaculos reales:
        /// cambian la partida para el cerebro y para los rivales, en el entrenamiento, las pruebas y la evaluacion.
        public float[] boxOverride;
        public ArenaConfig Make(string id)
        {
            var c = def.Stage(id).make();
            if (boxOverride != null && c.boxes != null && c.boxes.Length > 0) c.boxes = (float[])boxOverride.Clone();
            return c;
        }
        public void ApplyStage() { currentTrain = TrainConfig(); altCache.Clear(); session.SetConfig(currentTrain, TestConfig(Rival)); }

        public void SetStage(int s) { stage = Math.Max(0, Math.Min(Stages.Length - 1, s)); consolidating = false; focus = null; ApplyStage(); }

        /// Llamar tras cada prueba: si se consiguio el objetivo de la etapa, guarda punto de control y pasa a la siguiente.
        /// Al pasar de etapa se reaviva la exploracion (ver PpoLearner.BoostExploration).
        public static bool BoostOnStage = true;
        /// Al aprender una etapa nueva, fraccion de partidas contra el rival nuevo (el resto, repaso de los anteriores).
        public static float MixCurrent = 0.8f;   // con 0,5 el sumo se atascaba contra el cerdo (empates); con 0,8 + exploracion: episodio en 586 intentos

        public bool TryAdvance()
        {
            if (!session.goalReached || Finished) return false;
            if (!consolidating)
            {
                if (stageGoalAt[stage] >= 0) return false;
                stageGoalAt[stage] = session.trainingAttempts;
                SaveCheckpoint($"objetivo: {RivalName}");
                if (stage < Stages.Length - 1)
                {
                    stage++; ApplyStage();
                    if (BoostOnStage && session.brains[0] is PpoLearner pl) pl.BoostExploration(150, 0.05f);
                    return true;
                }
            }
            // ultima etapa superada (o repaso terminado): repaso de todas con semillas propias
            // partidas nuevas en cada repaso (antes eran siempre las mismas 5: si fallaba en una concreta, no lo superaba nunca)
            // y tantas como copias, para que no dependa de la suerte de pocas partidas
            int rm = Math.Max(reviewMatches, session.testMatches);
            lastReview = Stages.Select((r, i) =>
            {
                int sb = ReviewSeedBase + 10_000 * i + 7_919 * session.trainingAttempts;
                var log = session.Evaluate(TestConfig(r), rm, sb, false, out _);
                return new EvalResult { rival = r, matches = rm, wins = log.wins, draws = log.draws, losses = log.losses, meanDuration = log.meanDuration, seedBase = sb, checkpoint = -1 };
            }).ToList();
            var worst = lastReview.OrderBy(e => e.wins).First();
            if (worst.wins >= Math.Ceiling(def.reviewWinFraction * rm))
            {
                finishedAt = session.trainingAttempts; consolidating = false; focus = null;
                SaveCheckpoint("final: supera todas las etapas");
                ApplyStage();
                return true;
            }
            notes.Add($"Repaso tras {session.trainingAttempts} intentos: {string.Join(", ", lastReview.Select(e => $"{def.StageName(e.rival)} {e.Summary}"))}. Olvido en «{def.StageName(worst.rival)}»: se entrena centrado en esa etapa.");
            consolidating = true; focus = worst.rival; ApplyStage();
            return true;
        }

        public CheckpointInfo SaveCheckpoint(string label)
        {
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms)) session.brains[0].Write(bw);
            var c = new CheckpointInfo { id = checkpoints.Count, label = label, attempts = session.trainingAttempts, stage = stage, createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") };
            checkpoints.Add(c); checkpointData[c.id] = ms.ToArray();
            return c;
        }

        /// Ejecuta fn con los pesos de un punto de control (en un cerebro aparte) y deja intacto el cerebro en vivo.
        public T WithCheckpoint<T>(int id, Func<T> fn)
        {
            if (id < 0) return fn();
            var live = session.brains[0];
            var tmp = Learners.For(CharacterKind.Cubo, seed, ArenaEnv.ObsSizeFor(session.cfg.mode), null, 0);
            using (var br = new BinaryReader(new MemoryStream(checkpointData[id]))) tmp.Read(br);
            session.brains[0] = tmp;
            try { return fn(); }
            finally { session.brains[0] = live; }
        }

        /// Evaluacion congelada de una etapa (sin exploracion, sin aprendizaje, semillas de evaluacion).
        public EvalResult Evaluate(string rival, int matches, int checkpoint = -1)
        {
            int sb = EvalSeedBase + 10_000 * Math.Max(0, StageIndex(rival));
            return WithCheckpoint(checkpoint, () =>
            {
                var log = session.Evaluate(TestConfig(rival), matches, sb, false, out _);
                return new EvalResult { rival = rival, matches = matches, wins = log.wins, draws = log.draws, losses = log.losses, meanDuration = log.meanDuration, seedBase = sb, checkpoint = checkpoint };
            });
        }

        public List<EvalResult> EvaluateAll(int matches, int checkpoint = -1) => Stages.Select(r => Evaluate(r, matches, checkpoint)).ToList();

        /// Graba una partida de evaluacion concreta (semilla) con un punto de control: toma "evaluacion".
        public ArenaReplay RecordEvaluation(string rival, int episodeSeed, int checkpoint)
        {
            return WithCheckpoint(checkpoint, () =>
            {
                session.Evaluate(TestConfig(rival), 1, episodeSeed, true, out var envs);
                var rep = ArenaReplay.From(envs[0], "evaluacion", def.id, checkpoint, checkpoints.Count > 0 && checkpoint >= 0 ? checkpoints[checkpoint].attempts : session.trainingAttempts);
                rep.stage = rival;
                return rep;
            });
        }

        // --------------------------------------------------------------- guardado
        public void Write(BinaryWriter w)
        {
            w.Write("JIMMY3"); w.Write(def.id); w.Write(seed); w.Write(stage); w.Write(shaping); w.Write(mixPrevious);
            w.Write(consolidating); w.Write(focus ?? ""); w.Write(finishedAt);
            w.Write(session.trainingAttempts); w.Write(session.testAttempts);
            w.Write(stageGoalAt.Length); foreach (var g in stageGoalAt) w.Write(g);
            session.brains[0].Write(w);
            w.Write(checkpoints.Count);
            foreach (var c in checkpoints)
            {
                w.Write(c.id); w.Write(c.label); w.Write(c.attempts); w.Write(c.stage); w.Write(c.createdAt);
                w.Write(c.evals.Count);
                foreach (var e in c.evals) { w.Write(e.rival); w.Write(e.matches); w.Write(e.wins); w.Write(e.draws); w.Write(e.losses); w.Write(e.meanDuration); w.Write(e.seedBase); w.Write(e.checkpoint); }
                var d = checkpointData[c.id]; w.Write(d.Length); w.Write(d);
            }
            w.Write(session.history.Count);
            foreach (var h in session.history) { w.Write(h.attempt); w.Write(h.test); w.Write(h.matches); w.Write(h.wins); w.Write(h.draws); w.Write(h.losses); w.Write(h.meanReturn); w.Write(h.meanDuration); w.Write(h.rival ?? ""); }
            w.Write(notes.Count); foreach (var n in notes) w.Write(n);
            w.Write(objective ?? "ganar");
        }

        public static JimmyProgram Read(BinaryReader r)
        {
            string tag = r.ReadString();
            if (tag != "JIMMY3" && tag != "JIMMY2") throw new InvalidDataException("No es un programa de Jimmy (o version antigua)");
            var def = tag == "JIMMY2" ? Episodes.Sumo : Episodes.Get(r.ReadString());
            int seed = r.ReadInt32();
            var p = new JimmyProgram(def, seed);
            p.checkpoints.Clear(); p.checkpointData.Clear();
            p.stage = r.ReadInt32(); p.shaping = r.ReadBoolean(); p.mixPrevious = r.ReadBoolean();
            p.consolidating = r.ReadBoolean(); p.focus = r.ReadString(); if (p.focus == "") p.focus = null; p.finishedAt = r.ReadInt32();
            p.session.trainingAttempts = r.ReadInt32(); p.session.testAttempts = r.ReadInt32();
            int ng = tag == "JIMMY2" ? 3 : r.ReadInt32();
            for (int i = 0; i < ng; i++) { int g = r.ReadInt32(); if (i < p.stageGoalAt.Length) p.stageGoalAt[i] = g; }
            p.session.brains[0].Read(r);
            int nc = r.ReadInt32();
            for (int k = 0; k < nc; k++)
            {
                var c = new CheckpointInfo { id = r.ReadInt32(), label = r.ReadString(), attempts = r.ReadInt32(), stage = r.ReadInt32(), createdAt = r.ReadString() };
                int ne = r.ReadInt32();
                for (int i = 0; i < ne; i++) c.evals.Add(new EvalResult { rival = r.ReadString(), matches = r.ReadInt32(), wins = r.ReadInt32(), draws = r.ReadInt32(), losses = r.ReadInt32(), meanDuration = r.ReadSingle(), seedBase = r.ReadInt32(), checkpoint = r.ReadInt32() });
                int len = r.ReadInt32(); p.checkpointData[c.id] = r.ReadBytes(len);
                p.checkpoints.Add(c);
            }
            int nh = r.ReadInt32();
            for (int k = 0; k < nh; k++)
                p.session.history.Add(new MatchLog { attempt = r.ReadInt32(), test = r.ReadBoolean(), matches = r.ReadInt32(), wins = r.ReadInt32(), draws = r.ReadInt32(), losses = r.ReadInt32(), meanReturn = r.ReadSingle(), meanDuration = r.ReadSingle(), rival = r.ReadString() });
            int nn = r.ReadInt32(); for (int k = 0; k < nn; k++) p.notes.Add(r.ReadString());
            try { if (r.BaseStream.Position < r.BaseStream.Length) p.objective = r.ReadString(); } catch { }
            p.ApplyStage();
            p.session.goalReached = false;
            return p;
        }
    }

    /// Los episodios (videos) preparados.
    public static class Episodes
    {
        static EpisodeStage S(string id, string name, string kind, bool help, Func<ArenaConfig> make) => new EpisodeStage { id = id, name = name, rivalKind = kind, help = help, make = make };

        public static readonly EpisodeDef Sumo = new EpisodeDef
        {
            id = "jimmy-sumo", number = "01", title = "Hemos enseñado sumo a un cubo", subtitle = "Sumo contra el perro, el cerdo y el ganso", file = "jimmy-episodio01.bin",
            mixable = true, goalWord = "vence a los tres",
            helpText = "Ayuda declarada solo contra el perro: sin ella Jimmy aprendia a plantarse y empatar (0 de 9 semillas ganaban); con ella, 4 de 4.",
            stages = new[]
            {
                S("perro", "el perro", "perro", true, () => ArenaTemplates.Sumo("perro")),
                S("cerdo", "el cerdo", "cerdo", false, () => ArenaTemplates.Sumo("cerdo")),
                S("ganso", "el ganso", "ganso", false, () => ArenaTemplates.Sumo("ganso")),
            },
        };

        public static readonly EpisodeDef Tanques = new EpisodeDef
        {
            id = "jimmy-tanques", number = "02", title = "Jimmy contra los tanques", subtitle = "Batalla de tanques como en Wii Play", file = "jimmy-episodio02-tanques.bin",
            mixable = true, goalWord = "derrota a los tres tanques",
            helpText = "Ayuda declarada: recompensa por apuntar al rival cuando hay linea de vision (no por disparar ni por acertar).",
            stages = new[]
            {
                S("tanque_marron", "el tanque marron (quieto)", "tanque_marron", true, () => ArenaTemplates.Tank("tanque_marron")),
                S("tanque_gris", "el tanque gris (se mueve)", "tanque_gris", true, () => ArenaTemplates.Tank("tanque_gris")),
                S("tanque_verde", "el tanque verde (balas rapidas)", "tanque_verde", true, () => ArenaTemplates.Tank("tanque_verde")),
            },
        };

        public static readonly EpisodeDef Boxeo = new EpisodeDef
        {
            id = "jimmy-boxeo", number = "03", title = "Jimmy aprende a boxear", subtitle = "Del saco al combate: KO o a los puntos", file = "jimmy-episodio03-boxeo.bin",
            mixable = true, goalWord = "gana los tres combates", reviewWinFraction = 0.75f,
            helpText = "Ayuda declarada solo contra el saco: recompensa por acercarse y mirar al rival. Los golpes y el KO puntuan en todas las etapas.",
            stages = new[]
            {
                S("saco", "el saco de boxeo", "saco", true, () => ArenaTemplates.Boxing("saco", "saco")),
                S("boxeador_perro", "el perro boxeador", "perro", false, () => ArenaTemplates.Boxing("perro", "boxeador_perro")),
                S("boxeador_cerdo", "el cerdo boxeador", "cerdo", false, () => ArenaTemplates.Boxing("cerdo", "boxeador_cerdo")),
            },
        };

        public static readonly EpisodeDef Escondite = new EpisodeDef
        {
            id = "jimmy-escondite", number = "04", title = "Jimmy juega al escondite", subtitle = "Que no te vea el perro", file = "jimmy-episodio04-escondite.bin",
            mixable = false, goalWord = "no lo encuentran", defaultObjective = "sobrevivir",
            helpText = "Ayuda declarada: recompensa por quedar fuera de la linea de vision del buscador (tapado por un obstaculo).",
            stages = new[]
            {
                S("perro", "un perro buscador", "perro", true, () => ArenaTemplates.HideSeek(new[] { "perro" }, 25f)),
                S("ganso", "un ganso buscador (muy rapido)", "ganso", true, () => ArenaTemplates.HideSeek(new[] { "ganso" }, 25f)),
                S("dos", "dos perros buscadores", null, true, () => ArenaTemplates.HideSeek(new[] { "perro", "perro" }, 25f)),
            },
        };

        public static readonly EpisodeDef Apocalipsis = new EpisodeDef
        {
            id = "jimmy-apocalipsis", number = "05", title = "Jimmy escapa del apocalipsis zombi", subtitle = "Llega a la puerta sin que te atrapen", file = "jimmy-episodio05-apocalipsis.bin",
            mixable = false, goalWord = "escapa", testPassFraction = 0.7f,
            helpText = "Ayuda declarada: recompensa por acercarse a la salida por el camino libre (distancia calculada rodeando los obstaculos).",
            stages = new[]
            {
                S("z3", "3 zombis", null, true, () => ArenaTemplates.Zombies(3)),
                S("z6", "6 zombis", null, true, () => ArenaTemplates.Zombies(6)),
                S("z10", "10 zombis", null, true, () => ArenaTemplates.Zombies(10)),
            },
        };

        public static readonly EpisodeDef Futbol = new EpisodeDef
        {
            id = "jimmy-futbol", number = "06", title = "Jimmy aprende a jugar al futbol", subtitle = "Porteria vacia, portero y defensa", file = "jimmy-episodio06-futbol.bin",
            mixable = false, goalWord = "marca a todos",
            helpText = "Ayuda declarada: recompensa por acercarse al balon y por acercar el balon a la porteria rival.",
            stages = new[]
            {
                S("vacia", "la porteria vacia", null, true, () => ArenaTemplates.FootballStage(new string[0], new string[0])),
                S("portero", "el perro portero", null, true, () => ArenaTemplates.FootballStage(new[] { "perro" }, new[] { "portero" })),
                S("defensa", "el portero y el cerdo defensa", null, true, () => ArenaTemplates.FootballStage(new[] { "perro", "cerdo" }, new[] { "portero", "defensa" })),
            },
        };

        public static readonly EpisodeDef[] All = { Sumo, Tanques, Boxeo, Escondite, Apocalipsis, Futbol };
        public static EpisodeDef Get(string id) => All.FirstOrDefault(e => e.id == id) ?? Sumo;
    }
}
