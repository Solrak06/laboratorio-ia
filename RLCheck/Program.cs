// Comprobacion sin Unity: cada personaje aprende desde cero cada minijuego con "Run automatico".
// Uso: dotnet rlcheck.dll [maxIntentos] [segundosMax] [personaje] [nivel]
using System;
using System.Diagnostics;
using System.Linq;
using LaboratorioIA.RL;

static class Program
{
    static int Main(string[] args)
    {
        int maxAttempts = args.Length > 0 ? int.Parse(args[0]) : 600;
        double maxSec = args.Length > 1 ? double.Parse(args[1]) : 240;
        string onlyChar = args.Length > 2 && args[2] != "*" ? args[2] : null;
        string onlyLevel = args.Length > 3 && args[3] != "*" ? args[3] : null;
        int failures = 0;
        float F(string n, float d) => float.TryParse(Environment.GetEnvironmentVariable(n), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : d;
        WorldEnv.RedMovePenalty = F("RL_RED", WorldEnv.RedMovePenalty); WorldEnv.EliminationPenalty = F("RL_ELIM", WorldEnv.EliminationPenalty);
        WorldEnv.PartialCredit = F("RL_PARCIAL", WorldEnv.PartialCredit);
        WorldEnv.ProgressWeight = F("RL_PROG", WorldEnv.ProgressWeight);
        foreach (CharacterKind k in Enum.GetValues(typeof(CharacterKind)))
        {
            if (onlyChar != null && !k.ToString().Equals(onlyChar, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var lvl in Levels.All())
            {
                if (onlyLevel != null && !lvl.name.StartsWith(onlyLevel, StringComparison.OrdinalIgnoreCase)) continue;
                int seed = int.TryParse(Environment.GetEnvironmentVariable("RLSEED"), out var sd) ? sd : 12345;
                var s = new Session(k, lvl, seed);
                // linea base: politica inicial al azar (sin aprender) en 20 intentos de prueba
                int baseSucc = 0;
                for (int i = 0; i < 20; i++) baseSucc += s.RunAttemptBlocking(1, false).successes;
                s.ResetBrain();
                var sw = Stopwatch.StartNew();
                // RLJUEGO=1: como en el juego (una partida visible por intento, aprende al terminar cada intento)
                bool juego = Environment.GetEnvironmentVariable("RLJUEGO") == "1";
                int slots = juego ? (int)F("RL_COPIAS", 1) : s.learner.PreferredPopulation;
                if (juego) s.testAgents = (int)F("RL_COPIAS", 1);
                if (s.learner is PpoLearner ppo)
                {
                    ppo.UpdateEveryAttempt = juego; ppo.SetLr(F("RL_LR", ppo.lr)); ppo.entCoef = F("RL_ENT", ppo.entCoef);
                    ppo.epochs = (int)F("RL_EP", ppo.epochs);
                }
                long decisions = 0;
                while (!s.goalReached && s.trainingAttempts < maxAttempts && sw.Elapsed.TotalSeconds < maxSec)
                {
                    var log = s.RunAttemptBlocking(slots, true);
                    if (Environment.GetEnvironmentVariable("RLDIAG") == "1" && s.trainingAttempts % 25 == 0)
                    {
                        var ys = s.envs.Select(e => e.y).ToArray();
                        Console.WriteLine($"   diag intento {s.trainingAttempts}: exitos {log.successes}/{log.agents} eliminados {log.eliminated} tiempo {log.timeouts} " +
                                          $"retorno medio {log.meanReturn:F2} y-medio {ys.Average():F1} pasos-medios {s.envs.Average(e => e.steps):F0} probs {string.Join(",", s.learner.LastActionProbs.Select(p => p.ToString("F2")))}");
                    }
                    decisions += s.envs.Sum(e => e.steps);
                    if (s.ShouldTestAfter(log)) s.RunAttemptBlocking(s.testAgents, false);
                }
                // evaluacion final independiente: 20 intentos sin exploracion con inicios variados
                int finalSucc = 0;
                for (int i = 0; i < 20; i++) finalSucc += s.RunAttemptBlocking(1, false).successes;
                var train = s.history.Where(h => !h.test).ToList();
                Console.WriteLine($"{k,-8} | {lvl.name,-20} | azar {baseSucc,2}/20 | objetivo {(s.goalReached ? "SI" : "NO")} " +
                                  $"en intento {s.goalReachedAtAttempt,4} | entrenados {s.trainingAttempts,4} x{slots} agentes | " +
                                  $"final {finalSucc,2}/20 | {sw.Elapsed.TotalSeconds,5:F0} s | {decisions / Math.Max(1, sw.Elapsed.TotalSeconds),7:F0} dec/s | {s.learner.LastUpdateInfo}");
                if (!s.goalReached) failures++;
            }
        }
        return failures;
    }
}
