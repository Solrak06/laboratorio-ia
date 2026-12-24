// Sesion de entrenamiento: ejecuta intentos (Run) y el modo automatico hasta conseguir el objetivo.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LaboratorioIA.RL
{
    [Serializable]
    public class AttemptLog
    {
        public int attempt;          // numero de intento de entrenamiento (o prueba)
        public bool test;            // true = prueba sin exploracion (no aprende)
        public int agents, successes, eliminated, timeouts;
        public float bestReturn, meanReturn, bestSteps;
    }

    public class Session
    {
        public readonly CharacterSpec spec;
        public LevelDef level;
        public ILearner learner;
        public WorldEnv[] envs = new WorldEnv[0];
        public float[][] obs;
        public bool[] active;
        public AttemptResult[] results;
        public int[][] lastActions;
        public StepResult[] lastSteps;
        public bool attemptRunning, currentIsTest;
        public int trainingAttempts, testAttempts, consecutiveTestSuccesses;
        public int requiredTestSuccesses = 3;   // pruebas seguidas superadas (cada prueba: un agente sin exploracion)
        public int testAgents = 1;              // un agente por prueba (se ve en pantalla)
        public float testPassFraction = 0.9f;   // fraccion que debe llegar
        public bool goalReached;
        public int goalReachedAtAttempt = -1;
        public readonly List<AttemptLog> history = new List<AttemptLog>();
        int seedCounter;
        readonly int baseSeed;

        public Session(CharacterKind kind, LevelDef level, int seed)
        {
            spec = CharacterSpec.Get(kind);
            this.level = level;
            baseSeed = seed;
            learner = Learners.For(kind, seed);
        }

        public void ResetBrain()
        {
            learner = Learners.For(spec.kind, baseSeed + 7919 * (++seedCounter));
            trainingAttempts = testAttempts = consecutiveTestSuccesses = 0;
            goalReached = false; goalReachedAtAttempt = -1;
            history.Clear();
            attemptRunning = false;
        }

        /// Prepara un intento. slots = agentes simultaneos. explore=false -> prueba sin aprendizaje.
        public void StartAttempt(int slots, bool explore)
        {
            if (envs.Length != slots || envs[0].level != level)
            {
                envs = new WorldEnv[slots];
                for (int i = 0; i < slots; i++) envs[i] = new WorldEnv(spec, level, baseSeed * 31 + i + 1000 * seedCounter);
            }
            foreach (var e in envs) e.SetLevel(level);   // aplica cambios del editor (tiempo limite, margen...)
            obs = new float[slots][]; active = new bool[slots]; results = new AttemptResult[slots];
            lastActions = new int[slots][]; lastSteps = new StepResult[slots];
            for (int i = 0; i < slots; i++) { obs[i] = envs[i].Reset(); active[i] = true; lastActions[i] = new[] { 0, 0 }; }
            if (learner is QLearner q) q.UseLava(level.mode == GameMode.Lava);
            learner.BeginAttempt(slots, explore);
            currentIsTest = !explore;
            attemptRunning = true;
        }

        /// Una decision (0,1 s simulados) para todos los agentes activos. Devuelve true si el intento termino.
        public bool StepDecision()
        {
            if (!attemptRunning) return true;
            bool any = false;
            for (int i = 0; i < envs.Length; i++)
            {
                if (!active[i]) continue;
                var a = learner.Act(i, obs[i]);
                var r = envs[i].Step(a[0], a[1]);
                var next = envs[i].Observe();
                learner.Observe(i, obs[i], a, r.reward, next, r.done, r.timeout);
                obs[i] = next; lastActions[i] = a; lastSteps[i] = r;
                if (r.done)
                {
                    active[i] = false;
                    results[i] = new AttemptResult { ret = envs[i].episodeReturn, success = r.success, eliminated = r.eliminated, timeout = r.timeout, steps = envs[i].steps };
                }
                else any = true;
            }
            return !any;
        }

        /// Cierra el intento: el cerebro aprende (si no es prueba) y se registra el resultado.
        public AttemptLog FinishAttempt()
        {
            attemptRunning = false;
            learner.EndAttempt(results);
            var log = new AttemptLog
            {
                test = currentIsTest, agents = results.Length,
                successes = results.Count(r => r.success), eliminated = results.Count(r => r.eliminated),
                timeouts = results.Count(r => r.timeout),
                bestReturn = (float)results.Max(r => r.ret), meanReturn = (float)results.Average(r => r.ret),
                bestSteps = results.Where(r => r.success).Select(r => (float)r.steps).DefaultIfEmpty(0).Min(),
            };
            if (currentIsTest)
            {
                testAttempts++; log.attempt = trainingAttempts;
                consecutiveTestSuccesses = log.successes >= Math.Ceiling(testPassFraction * log.agents) ? consecutiveTestSuccesses + 1 : 0;
                if (!goalReached && consecutiveTestSuccesses >= requiredTestSuccesses)
                { goalReached = true; goalReachedAtAttempt = trainingAttempts; }
            }
            else { trainingAttempts++; log.attempt = trainingAttempts; }
            history.Add(log);
            return log;
        }

        public AttemptLog RunAttemptBlocking(int slots, bool explore, int maxDecisions = 100000)
        {
            StartAttempt(slots, explore);
            int k = 0;
            while (!StepDecision() && k++ < maxDecisions) { }
            return FinishAttempt();
        }

        public int TrainingSlots => learner.IsPopulationBased ? learner.PreferredPopulation : 1;

        /// Politica del modo automatico: tras cada intento de entrenamiento con exito (o cada 5), prueba sin exploracion.
        public bool ShouldTestAfter(AttemptLog last) =>
            !last.test && (last.successes > 0 || trainingAttempts % Math.Max(1, testEvery) == 0 || consecutiveTestSuccesses > 0);
        /// Cada cuantos intentos se prueba aunque no haya exitos (ajustable).
        public int testEvery = 5;
    }
}
