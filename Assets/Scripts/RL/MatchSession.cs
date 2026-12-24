// Partidas multiagente: uno o dos cerebros que aprenden + rivales programados. Intentos (con exploracion)
// y pruebas (sin exploracion, sin aprendizaje), registro de resultados y criterio de objetivo.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LaboratorioIA.RL
{
    [Serializable]
    public class MatchLog
    {
        public int attempt; public bool test;
        public int matches, wins, draws, losses;       // desde el punto de vista del cerebro 1
        public int wins2, losses2;                      // cerebro 2 (si existe)
        public float meanReturn, meanReturn2, meanDuration;
        public int points1, points2;
        public string rival;
    }

    public static class ArenaStates
    {
        public static int Count(ArenaMode m) => m switch
        {
            ArenaMode.Sumo => 576, ArenaMode.SumoGrupal => 576, ArenaMode.Futbol => 288, _ => 192
        };

        static int Dir(float x, float y, int bins)
        {
            double a = Math.Atan2(y, x);
            return (int)Math.Floor((a + Math.PI + Math.PI / bins) / (2 * Math.PI) * bins) % bins;
        }

        /// Situacion discreta para Q-learning (la rata). Simplifica las observaciones del modo.
        public static Func<float[], int> For(ArenaMode m)
        {
            switch (m)
            {
                case ArenaMode.Sumo:
                case ArenaMode.SumoGrupal:
                    return o =>
                    {
                        int d = Dir(o[0], o[1], 8);
                        float rd = (float)Math.Sqrt(o[0] * o[0] + o[1] * o[1]);
                        int dist = rd < 0.15f ? 0 : rd < 0.4f ? 1 : 2;
                        int edge = o[7] < 0.5f ? 0 : o[7] < 0.8f ? 1 : 2;
                        int center = Dir(o[8], o[9], 4);
                        int contact = o[18] > 0.5f ? 1 : 0;
                        return (((d * 3 + dist) * 3 + edge) * 4 + center) * 2 + contact;
                    };
                case ArenaMode.Futbol:
                    return o =>
                    {
                        int bd = Dir(o[6], o[7], 8);
                        float r = (float)Math.Sqrt(o[6] * o[6] + o[7] * o[7]);
                        int dist = r < 0.05f ? 0 : r < 0.2f ? 1 : 2;
                        int goal = Dir(o[10], o[11], 4);
                        int px = o[0] < -0.33f ? 0 : o[0] < 0.33f ? 1 : 2;
                        return ((bd * 3 + dist) * 4 + goal) * 3 + px;
                    };
                default:
                    return o =>
                    {
                        int ed = Dir(o[4], o[5], 8);
                        float r = (float)Math.Sqrt(o[4] * o[4] + o[5] * o[5]);
                        int dist = r < 0.08f ? 0 : r < 0.25f ? 1 : 2;
                        int t = Dir(o[8] == 0 && o[9] == 0 ? 1 : o[8], o[9], 8);
                        return (ed * 3 + dist) * 8 + t;
                    };
            }
        }
    }

    public class MatchSession
    {
        public ArenaConfig cfg;
        /// Configuracion de las PRUEBAS (sin ayudas ni mezcla de rivales). Si es null se usa cfg.
        public ArenaConfig testCfg;
        ArenaConfig envCfg;
        public readonly ILearner[] brains;            // 1 o 2 cerebros
        public readonly CharacterKind[] brainKinds;
        public ArenaEnv[] envs = new ArenaEnv[0];
        public bool attemptRunning, currentIsTest;
        public int trainingAttempts, testAttempts, consecutiveTestSuccesses;
        /// Un intento = UNA partida visible; una prueba = UNA partida sin exploracion. Objetivo: 3 pruebas seguidas superadas.
        public int requiredTestSuccesses = 3, testMatches = 1;
        public float testPassFraction = 0.8f;          // victorias necesarias en una prueba
        public bool goalReached; public int goalReachedAtAttempt = -1;
        public readonly List<MatchLog> history = new List<MatchLog>();
        public int trainingParallel = 1;
        /// Graba fotograma a fotograma la partida 0 de cada intento (la que se ve en pantalla).
        public bool recordShown;
        /// Solo para experimentos de comparacion: trata el empate por tiempo como corte (comportamiento antiguo).
        public static bool LegacyTimeoutAsTruncation;
        bool evaluating;
        int seedCounter; readonly int baseSeed;

        // ranuras de cada cerebro: (entorno, agente)
        List<(int env, int agent)>[] slots;
        float[][][] obs;          // [env][agent]
        bool[][] slotDone;        // [brain][slot]
        int[][][] lastActions;
        ScriptedRivals.State[][] rivalState;
        readonly Dictionary<int, AttemptResult>[] results = { new Dictionary<int, AttemptResult>(), new Dictionary<int, AttemptResult>() };

        public MatchSession(ArenaConfig cfg, CharacterKind brain1, CharacterKind? brain2, int seed)
        {
            this.cfg = cfg; baseSeed = seed;
            var list = new List<CharacterKind> { brain1 }; if (brain2.HasValue) list.Add(brain2.Value);
            brainKinds = list.ToArray();
            brains = brainKinds.Select((k, i) => Learners.For(k, seed + 977 * i, ArenaEnv.ObsSizeFor(cfg.mode), ArenaStates.For(cfg.mode), ArenaStates.Count(cfg.mode))).ToArray();
        }

        public void ResetBrains()
        {
            seedCounter++;
            for (int i = 0; i < brains.Length; i++)
                brains[i] = Learners.For(brainKinds[i], baseSeed + 7919 * seedCounter + i, ArenaEnv.ObsSizeFor(cfg.mode), ArenaStates.For(cfg.mode), ArenaStates.Count(cfg.mode));
            trainingAttempts = testAttempts = consecutiveTestSuccesses = 0; goalReached = false; goalReachedAtAttempt = -1;
            history.Clear(); attemptRunning = false;
        }

        /// Cambia de plantilla/rival conservando los cerebros (curriculo). El objetivo vuelve a "pendiente".
        public void SetConfig(ArenaConfig c, ArenaConfig test = null)
        {
            cfg = c; testCfg = test; envs = new ArenaEnv[0]; envCfg = null;
            consecutiveTestSuccesses = 0; goalReached = false; goalReachedAtAttempt = -1;
        }

        /// Cambia solo la configuracion de ENTRENAMIENTO (no las pruebas ni el progreso del objetivo).
        public void SwapTrainConfig(ArenaConfig c) { if (c == cfg) return; cfg = c; envs = new ArenaEnv[0]; envCfg = null; }

        int BrainOf(string ctrl) => ctrl == "cerebro" ? 0 : ctrl == "cerebro2" ? 1 : -1;

        /// Copias que juegan a la vez en cada intento (se ve la primera; las demas se simulan en segundo plano) y
        /// partidas de cada prueba. Con una sola partida por intento PPO recibia muy poca experiencia (el sumo y los
        /// tanques no terminaban en 3.000 intentos) y una prueba de una partida se superaba por suerte.
        public void SetCopies(int n)
        {
            n = Math.Max(1, Math.Min(32, n));
            trainingParallel = n; testMatches = Math.Max(n, 1);
            envs = new ArenaEnv[0]; envCfg = null;
        }

        public int ParallelFor(bool explore)
        {
            // los cerebros de poblacion prueban una variante por intento (en orden) y aprenden al completar la generacion
            return explore ? trainingParallel : testMatches;
        }

        public void StartAttempt(int parallel, bool explore)
        {
            var useCfg = !explore && testCfg != null ? testCfg : this.cfg;
            if (envs.Length != parallel || envCfg != useCfg)
            {
                envs = new ArenaEnv[parallel];
                // la semilla incluye el numero de intento: antes las partidas se recreaban al alternar entrenamiento y
                // prueba con la MISMA semilla, asi que todas las pruebas eran las mismas 8 partidas y el entrenamiento
                // repetia casi siempre las mismas (el cerebro se las aprendia de memoria y no generalizaba)
                int salt = explore ? trainingAttempts : 1_000_003 + testAttempts * 7;
                for (int e = 0; e < parallel; e++) envs[e] = new ArenaEnv(useCfg, unchecked(baseSeed * 131 + e * 977 + 7777 * (seedCounter + 1) + salt * 104729));
                envCfg = useCfg;
            }
            var cfg = useCfg;
            // se graba la partida visible y, en las pruebas, todas (para poder ver la repeticion de una prueba superada)
            if (!evaluating) for (int e = 0; e < parallel; e++) envs[e].record = recordShown && (e == 0 || !explore);
            int nA = cfg.kinds.Length;
            obs = new float[parallel][][]; lastActions = new int[parallel][][]; rivalState = new ScriptedRivals.State[parallel][];
            slots = new List<(int, int)>[brains.Length];
            for (int b = 0; b < brains.Length; b++) slots[b] = new List<(int, int)>();
            for (int e = 0; e < parallel; e++)
            {
                envs[e].Reset();
                obs[e] = new float[nA][]; lastActions[e] = new int[nA][]; rivalState[e] = new ScriptedRivals.State[nA];
                for (int a = 0; a < nA; a++)
                {
                    obs[e][a] = envs[e].Observe(a); lastActions[e][a] = new[] { 0, 0 }; rivalState[e][a] = new ScriptedRivals.State();
                    int br = BrainOf(cfg.controllers[a]);
                    if (br >= 0 && br < brains.Length) slots[br].Add((e, a));
                }
            }
            slotDone = new bool[brains.Length][];
            for (int b = 0; b < brains.Length; b++) { slotDone[b] = new bool[slots[b].Count]; brains[b].BeginAttempt(slots[b].Count, explore); results[b].Clear(); }
            slotIndex = null;
            currentIsTest = !explore; attemptRunning = true;
        }

        // (env, agente) -> (cerebro, ranura); se calcula una vez por intento
        Dictionary<(int, int), (int brain, int slot)> slotIndex;
        int[][][] stepActs; float[][][] nextObs;
        /// Simular las partidas de un intento en varios nucleos (cada partida es independiente).
        public static bool ParallelEnvs = true;

        public bool StepDecision()
        {
            if (!attemptRunning) return true;
            var cfg = envCfg ?? this.cfg;
            int nA = cfg.kinds.Length, nE = envs.Length;
            if (slotIndex == null)
            {
                slotIndex = new Dictionary<(int, int), (int brain, int slot)>();
                for (int b = 0; b < brains.Length; b++) for (int s = 0; s < slots[b].Count; s++) slotIndex[slots[b][s]] = (b, s);
            }
            if (stepActs == null || stepActs.Length != nE || (nE > 0 && stepActs[0].Length != nA))
            {
                stepActs = new int[nE][][]; nextObs = new float[nE][][];
                for (int e = 0; e < nE; e++) { stepActs[e] = new int[nA][]; nextObs[e] = new float[nA][]; }
            }
            bool any = false;
            // 1) decisiones (los cerebros usan su propio azar: en orden, para que sea reproducible)
            for (int e = 0; e < nE; e++)
            {
                var env = envs[e];
                if (env.done) continue;
                any = true;
                var acts = stepActs[e];
                for (int a = 0; a < nA; a++)
                {
                    if (!env.bodies[a].alive) { acts[a] = new[] { 0, 0 }; continue; }
                    if (slotIndex.TryGetValue((e, a), out var bs)) acts[a] = brains[bs.brain].Act(bs.slot, obs[e][a]);
                    else acts[a] = ScriptedRivals.Act(env.ControllerOf(a), env, a, rivalState[e][a]);
                    lastActions[e][a] = acts[a];
                }
            }
            if (!any) return true;
            // 2) fisica y observaciones de cada partida, en paralelo (solo se observa a los agentes con cerebro)
            void Sim(int e)
            {
                var env = envs[e];
                if (env.done) { nextObs[e][0] = null; return; }
                env.Step(stepActs[e]);
                for (int a = 0; a < nA; a++) nextObs[e][a] = slotIndex.ContainsKey((e, a)) ? env.Observe(a) : null;
            }
            var wasDone = new bool[nE];
            for (int e = 0; e < nE; e++) wasDone[e] = envs[e].done;
            if (ParallelEnvs && nE > 1) System.Threading.Tasks.Parallel.For(0, nE, Sim); else for (int e = 0; e < nE; e++) Sim(e);
            // 3) experiencia para los cerebros, en orden
            for (int e = 0; e < nE; e++)
            {
                if (wasDone[e]) continue;
                var env = envs[e];
                for (int a = 0; a < nA; a++)
                {
                    if (!slotIndex.TryGetValue((e, a), out var bs)) continue;
                    var next = nextObs[e][a];
                    if (!slotDone[bs.brain][bs.slot])
                    {
                        bool agentDone = env.done || !env.bodies[a].alive;
                        // El limite de tiempo es una regla de la partida (el tiempo restante se observa): el empate por
                        // tiempo es un final real, no un corte. Antes se trataba como corte y PPO estimaba un futuro inexistente.
                        bool truncated = LegacyTimeoutAsTruncation && env.done && env.winnerTeam == -1 && env.endReason.StartsWith("Empate: se acabo");
                        brains[bs.brain].Observe(bs.slot, obs[e][a], stepActs[e][a], env.rewards[a], next, agentDone, truncated);
                        if (agentDone)
                        {
                            slotDone[bs.brain][bs.slot] = true;
                            int myTeam = env.bodies[a].team;
                            results[bs.brain][bs.slot] = new AttemptResult
                            {
                                ret = env.returns[a], success = env.done && env.Success(a),
                                eliminated = !env.bodies[a].alive && env.bodies[a].outOfRing, timeout = env.winnerTeam == -1, steps = env.steps,
                            };
                        }
                    }
                    obs[e][a] = next;
                }
            }
            return false;
        }

        public MatchLog FinishAttempt()
        {
            attemptRunning = false;
            var cfg = envCfg ?? this.cfg;
            for (int b = 0; b < brains.Length; b++)
            {
                var arr = new AttemptResult[slots[b].Count];
                for (int s = 0; s < arr.Length; s++) arr[s] = results[b].TryGetValue(s, out var r) ? r : new AttemptResult { ret = 0 };
                brains[b].EndAttempt(arr);
            }
            var log = new MatchLog { test = currentIsTest, matches = envs.Length, rival = string.Join("+", cfg.kinds.Skip(1)) };
            int team1 = cfg.teams[Array.IndexOf(cfg.controllers, "cerebro")];
            int ic2 = Array.IndexOf(cfg.controllers, "cerebro2");
            int team2 = ic2 >= 0 ? cfg.teams[ic2] : -99;
            double ret1 = 0, ret2 = 0, dur = 0;
            int a1 = Array.IndexOf(cfg.controllers, "cerebro"), a2 = Array.IndexOf(cfg.controllers, "cerebro2");
            foreach (var env in envs)
            {
                // exito o fracaso segun el OBJETIVO del cerebro (agotar el tiempo es derrota salvo si el objetivo es sobrevivir)
                int oc = env.Outcome(a1);
                if (oc > 0) log.wins++; else if (oc == 0) log.draws++; else log.losses++;   // draws = derrotas medias (tiempo)
                if (a2 >= 0) { if (env.Success(a2)) log.wins2++; else log.losses2++; }
                for (int a = 0; a < env.bodies.Count; a++)
                {
                    if (cfg.controllers[a] == "cerebro") { ret1 += env.returns[a]; log.points1 += env.bodies[a].points; }
                    if (cfg.controllers[a] == "cerebro2") { ret2 += env.returns[a]; log.points2 += env.bodies[a].points; }
                }
                dur += env.time;
            }
            log.meanReturn = (float)(ret1 / envs.Length); log.meanReturn2 = (float)(ret2 / envs.Length); log.meanDuration = (float)(dur / envs.Length);
            if (currentIsTest)
            {
                testAttempts++; log.attempt = trainingAttempts;
                consecutiveTestSuccesses = log.wins >= Math.Ceiling(testPassFraction * log.matches) ? consecutiveTestSuccesses + 1 : 0;
                if (!goalReached && consecutiveTestSuccesses >= requiredTestSuccesses) { goalReached = true; goalReachedAtAttempt = trainingAttempts; }
            }
            else { trainingAttempts++; log.attempt = trainingAttempts; }
            history.Add(log);
            return log;
        }

        public MatchLog RunBlocking(int parallel, bool explore, int guard = 100000)
        {
            StartAttempt(parallel, explore);
            int k = 0; while (!StepDecision() && k++ < guard) { }
            return FinishAttempt();
        }

        /// Evaluacion CONGELADA: el cerebro actua sin exploracion y no aprende; semillas propias (seedBase+i)
        /// distintas de las de entrenamiento y pruebas. No cuenta para el objetivo ni entra en el historial.
        public MatchLog Evaluate(ArenaConfig c, int matches, int seedBase, bool recordAll, out ArenaEnv[] used)
        {
            if (attemptRunning) throw new InvalidOperationException("Hay un intento en curso");
            var keep = (cfg, testCfg, envCfg, envs, trainingAttempts, testAttempts, consecutiveTestSuccesses, goalReached, goalReachedAtAttempt);
            evaluating = true;
            try
            {
                cfg = c; testCfg = null;
                envs = new ArenaEnv[matches];
                for (int e = 0; e < matches; e++) envs[e] = new ArenaEnv(c, seedBase + e) { record = recordAll };
                envCfg = c;
                StartAttempt(matches, false);
                int k = 0; while (!StepDecision() && k++ < 100000) { }
                var log = FinishAttempt();
                history.RemoveAt(history.Count - 1);
                used = envs;
                return log;
            }
            finally
            {
                (cfg, testCfg, envCfg, envs, trainingAttempts, testAttempts, consecutiveTestSuccesses, goalReached, goalReachedAtAttempt) = keep;
                evaluating = false;
            }
        }

        /// Cada cuantos intentos se hace una prueba (ajustable).
        public int testEvery = 5;
        public bool ShouldTestAfter(MatchLog last) => !last.test && (last.wins > 0 || trainingAttempts % Math.Max(1, testEvery) == 0 || consecutiveTestSuccesses > 0);
    }
}
