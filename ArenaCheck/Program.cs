// Comprobacion sin Unity de las plantillas de arena. Uso: dotnet arenacheck.dll <plantilla|*> [maxIntentos] [segundos]
using System;
using System.Diagnostics;
using System.Linq;
using LaboratorioIA.RL;

static class Program
{
    static int Main(string[] args)
    {
        string only = args.Length > 0 ? args[0] : "*";
        int maxAttempts = args.Length > 1 ? int.Parse(args[1]) : 400;
        double maxSec = args.Length > 2 ? double.Parse(args[2]) : 300;
        MatchSession.LegacyTimeoutAsTruncation = Environment.GetEnvironmentVariable("TRUNC") == "1";
        ScriptedRivals.LegacyFixedNoise = Environment.GetEnvironmentVariable("FIXNOISE") == "1";
        int seed = int.TryParse(Environment.GetEnvironmentVariable("RLSEED"), out var sd) ? sd : 12345;
        if (only == "colision")
        {
            // solapes entre huellas tras cada paso, con acciones al azar, en todos los episodios
            var rnd = new Random(1);
            foreach (var def in Episodes.All)
                foreach (var st in def.stages)
                {
                    var cfg = st.make(); double worst = 0, worstBox = 0; int steps = 0;
                    for (int m = 0; m < 20; m++)
                    {
                        var env = new ArenaEnv(cfg, 100 + m); env.Reset();
                        while (!env.done && steps < 100000)
                        {
                            var acts = new int[env.bodies.Count][];
                            for (int a = 0; a < acts.Length; a++) acts[a] = new[] { rnd.Next(3), rnd.Next(3) };
                            env.Step(acts); steps++;
                            for (int a = 0; a < env.bodies.Count; a++)
                                for (int b = a + 1; b < env.bodies.Count; b++)
                                    if (env.bodies[a].alive && env.bodies[b].alive) worst = Math.Max(worst, -env.Gap(env.bodies[a], env.bodies[b]));
                        }
                    }
                    Console.WriteLine($"{def.id,-18} {st.id,-16} solape maximo entre cuerpos {worst * 100:F1} cm ({steps} pasos)");
                }
            return 0;
        }
        if (only.StartsWith("bench:"))
        {
            MatchSession.ParallelEnvs = Environment.GetEnvironmentVariable("PARENV") != "0";
            // mide cuanto tarda: intentos por segundo y duracion de cada actualizacion PPO
            var jpb = new JimmyProgram(Episodes.Get(only.Substring(6)), seed);
            var swb = Stopwatch.StartNew(); double upd = 0, finish = 0; int nupd = 0;
            for (int k = 0; k < maxAttempts; k++)
            {
                var ppo = (PpoLearner)jpb.session.brains[0]; int before = ppo.UpdatesDone;
                jpb.session.StartAttempt(jpb.session.ParallelFor(true), true);
                while (!jpb.session.StepDecision()) { }
                var swf = Stopwatch.StartNew(); jpb.session.FinishAttempt(); finish = Math.Max(finish, swf.Elapsed.TotalMilliseconds);
                if (ppo.UpdatesDone > before) { upd += ppo.LastUpdateMs; nupd++; }
            }
            Console.WriteLine($"bench {only.Substring(6)}: {maxAttempts} intentos en {swb.Elapsed.TotalSeconds:F1} s ({maxAttempts / swb.Elapsed.TotalSeconds:F1}/s) | {nupd} actualizaciones PPO, media {upd / Math.Max(1, nupd):F0} ms | parada maxima al cerrar un intento {finish:F0} ms");
            return 0;
        }
        if (only == "jimmy" || only.StartsWith("ep:"))
        {
            // programa completo del episodio 01 (lo mismo que hace el juego): etapas, repaso, evaluacion congelada, tomas
            var def = only == "jimmy" ? Episodes.Sumo : Episodes.Get(only.Substring(3));
            var jp = new JimmyProgram(def, seed, Environment.GetEnvironmentVariable("SHAPING") == null ? (bool?)null : Environment.GetEnvironmentVariable("SHAPING") != "0");
            if (int.TryParse(Environment.GetEnvironmentVariable("COPIAS"), out var copias)) jp.session.SetCopies(copias);
            JimmyProgram.BoostOnStage = Environment.GetEnvironmentVariable("SINBOOST") != "1";
            { var pc = Environment.GetEnvironmentVariable("PARCIAL"); if (pc != null) ArenaEnv.PartialCredit = float.Parse(pc, System.Globalization.CultureInfo.InvariantCulture); }
            { var tt = Environment.GetEnvironmentVariable("TESTTEMP"); if (tt != null) PpoLearner.TestTemperature = float.Parse(tt, System.Globalization.CultureInfo.InvariantCulture); }
            if (float.TryParse(Environment.GetEnvironmentVariable("MIXCUR"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mc)) { JimmyProgram.MixCurrent = mc; jp.ApplyStage(); }
            if (Environment.GetEnvironmentVariable("NOMIX") == "1") { jp.mixPrevious = false; jp.ApplyStage(); }
            if (Environment.GetEnvironmentVariable("LOTE") == "1" && jp.session.brains[0] is PpoLearner pl) pl.UpdateEveryAttempt = false;
            var sw0 = Stopwatch.StartNew();
            var ev0 = jp.EvaluateAll(20, 0);
            Console.WriteLine($"politica inicial (punto 0): {string.Join(" | ", ev0.Select(e => $"{e.rival} V/E/D {e.Summary}"))}");
            int lastStage = -1; bool lastCons = false;
            while (!jp.Finished && jp.session.trainingAttempts < maxAttempts && sw0.Elapsed.TotalSeconds < maxSec)
            {
                if (jp.stage != lastStage || jp.consolidating != lastCons) { Console.WriteLine($"  -> entrenando contra {jp.Rival}{(jp.consolidating ? " (repaso)" : "")} desde el intento {jp.session.trainingAttempts}"); lastStage = jp.stage; lastCons = jp.consolidating; }
                jp.BeforeTrainingAttempt();
                var log = jp.session.RunBlocking(jp.session.ParallelFor(true), true);
                if (jp.session.ShouldTestAfter(log)) { jp.session.RunBlocking(jp.session.testMatches, false); jp.TryAdvance(); }
                if (Environment.GetEnvironmentVariable("PROGRESO") == "1" && jp.session.trainingAttempts % 100 == 0)
                {
                    var lt = jp.session.history.LastOrDefault(h => h.test);
                    Console.WriteLine($"     intento {jp.session.trainingAttempts}: entrenamiento V/E/D {log.wins}/{log.draws}/{log.losses} | ultima prueba {(lt == null ? "-" : $"{lt.wins}/{lt.draws}/{lt.losses}")} | {sw0.Elapsed.TotalSeconds:F0}s");
                }
            }
            foreach (var n in jp.notes) Console.WriteLine("  nota: " + n);
            Console.WriteLine($"terminado: {(jp.Finished ? "SI" : "NO")} | objetivos por etapa en intentos {string.Join(", ", jp.stageGoalAt)} | final {jp.finishedAt} | {sw0.Elapsed.TotalSeconds:F0}s");
            if (jp.lastReview.Count > 0) Console.WriteLine($"ultimo repaso: {string.Join(" | ", jp.lastReview.Select(e => $"{e.rival} {e.Summary}"))}");
            foreach (var ck in jp.checkpoints)
            {
                var ev = jp.EvaluateAll(40, ck.id);
                Console.WriteLine($"punto {ck.id} '{ck.label}' ({ck.attempts} intentos): " + string.Join(" | ", ev.Select(e => $"{e.rival} V/E/D {e.Summary} dur {e.meanDuration:F1}s")));
            }
            var rep = jp.RecordEvaluation(jp.Stages[jp.Stages.Length - 1], JimmyProgram.EvalSeedBase + 20_003, jp.checkpoints.Count - 1);
            var ms = new System.IO.MemoryStream(); rep.Write(new System.IO.BinaryWriter(ms));
            var back = ArenaReplay.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(ms.ToArray())));
            Console.WriteLine($"toma: {back.result} en {back.duration:F2}s, {back.frames.Count} fotogramas, {ms.Length / 1024} KB, semilla {back.seed}, eventos: {string.Join(" / ", back.events)}");
            var ms2 = new System.IO.MemoryStream(); jp.Write(new System.IO.BinaryWriter(ms2));
            var jp2 = JimmyProgram.Read(new System.IO.BinaryReader(new System.IO.MemoryStream(ms2.ToArray())));
            var a = jp.Evaluate(jp.Stages[0], 20); var b = jp2.Evaluate(jp.Stages[0], 20);
            Console.WriteLine($"guardar/cargar: {ms2.Length / 1024} KB, {jp2.checkpoints.Count} puntos, evaluacion perro antes {a.Summary} despues {b.Summary} ({(a.Summary == b.Summary ? "identica" : "DISTINTA")})");
            return 0;
        }
        if (only == "curriculo")
        {
            // el mismo cerebro de Jimmy entrena contra perro -> cerdo -> ganso; luego se evalua contra los tres
            bool shaping = Environment.GetEnvironmentVariable("SHAPING") == "1";
            var s = new MatchSession(ArenaTemplates.Sumo("perro"), CharacterKind.Cubo, null, seed);
            var met = new System.Collections.Generic.List<string>();
            foreach (var b in s.brains) if (b is PpoLearner p) p.UpdateEveryAttempt = false;
            var sw = Stopwatch.StartNew();
            foreach (var rival in new[] { "perro", "cerdo", "ganso" })
            {
                s.SetConfig(ArenaTemplates.Sumo(rival));
                var before = s.RunBlocking(20, false);
                s.SetConfig(ArenaTemplates.SumoCurriculo(rival, met.ToArray(), shaping), ArenaTemplates.Sumo(rival));
                int start = s.trainingAttempts;
                while (!s.goalReached && s.trainingAttempts - start < maxAttempts && sw.Elapsed.TotalSeconds < maxSec)
                {
                    var log = s.RunBlocking(s.ParallelFor(true), true);
                    if (s.ShouldTestAfter(log)) s.RunBlocking(s.testMatches, false);   // prueba: solo rival actual, sin ayuda
                }
                met.Add(rival);
                Console.WriteLine($"curriculo {rival,-6} | al llegar V/E/D {before.wins}/{before.draws}/{before.losses} | objetivo {(s.goalReached ? "SI" : "NO")} tras {s.trainingAttempts - start} intentos (acumulados {s.trainingAttempts}) | {sw.Elapsed.TotalSeconds:F0}s");
            }
            foreach (var rival in new[] { "perro", "cerdo", "ganso" })
            {
                s.SetConfig(ArenaTemplates.Sumo(rival));
                var ev = s.RunBlocking(40, false);
                Console.WriteLine($"evaluacion final contra {rival,-6}: V/E/D {ev.wins}/{ev.draws}/{ev.losses} de 40");
            }
            return 0;
        }
        foreach (var t in ArenaTemplates.All)
        {
            if (only != "*" && !t.id.StartsWith(only)) continue;
            var cfg0 = t.make();
            if (float.TryParse(Environment.GetEnvironmentVariable("DRAW"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dr)) cfg0.drawReward = dr;
            if (Environment.GetEnvironmentVariable("SHAPING") == "1") cfg0.shaping = true;
            if (float.TryParse(Environment.GetEnvironmentVariable("SHAPEW"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sw0)) cfg0.shapingWeight = sw0;
            if (Environment.GetEnvironmentVariable("SHAPING") == "0") cfg0.shaping = false;
            if (float.TryParse(Environment.GetEnvironmentVariable("EMPATE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var emp)) cfg0.rewardTimeout = emp;
            var s = new MatchSession(cfg0, t.brain1, t.brain2, seed);
            if (int.TryParse(Environment.GetEnvironmentVariable("COPIAS"), out var cop)) s.SetCopies(cop);
            var base0 = s.RunBlocking(20, false);
            s.ResetBrains();
            foreach (var b in s.brains) if (b is PpoLearner p) { p.UpdateEveryAttempt = false; if (float.TryParse(Environment.GetEnvironmentVariable("ENT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var en)) p.entCoef = en; }
            var sw = Stopwatch.StartNew();
            int lastPrint = 0;
            while (!s.goalReached && s.trainingAttempts < maxAttempts && sw.Elapsed.TotalSeconds < maxSec)
            {
                var log = s.RunBlocking(s.ParallelFor(true), true);
                if (s.ShouldTestAfter(log)) s.RunBlocking(s.testMatches, false);
                if (s.trainingAttempts - lastPrint >= 25)
                {
                    lastPrint = s.trainingAttempts;
                    var lastTest = s.history.LastOrDefault(h => h.test);
                    Console.WriteLine($"   {t.id} intento {s.trainingAttempts}: entrenamiento V/E/D {log.wins}/{log.draws}/{log.losses} puntos {log.points1}-{log.points2} | ultima prueba {(lastTest == null ? "-" : $"{lastTest.wins}/{lastTest.draws}/{lastTest.losses}")} | {sw.Elapsed.TotalSeconds:F0}s");
                }
            }
            var fin = s.RunBlocking(40, false);
            Console.WriteLine($"{t.id,-12} | antes de aprender V/E/D {base0.wins}/{base0.draws}/{base0.losses} (pts {base0.points1}-{base0.points2}) | objetivo {(s.goalReached ? "SI" : "NO")} en intento {s.goalReachedAtAttempt} " +
                              $"| final (40) V/E/D {fin.wins}/{fin.draws}/{fin.losses} pts {fin.points1}-{fin.points2} dur {fin.meanDuration:F1}s | {sw.Elapsed.TotalSeconds:F0}s | {string.Join(" / ", s.brains.Select(b => b.LastUpdateInfo))}");
        }
        return 0;
    }
}
