// Experimento de video sin Unity, con el MISMO motor que el juego (Assets/Scripts/RL):
//   control  -> prueba de control con un guia programado (comprueba que la ruta es viable a tiempo; no es Pascal)
//   entrenar -> entrena a la rata como en el juego (8 copias, pruebas sin exploracion) y guarda tomas reales,
//               la curva de aprendizaje, la evaluacion final con el cerebro congelado y el cerebro (.bin)
// Uso: dotnet videolab.dll control|entrenar <carpeta-salida> [maxIntentos] [semilla]
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using LaboratorioIA.RL;

static class Program
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static int Main(string[] args)
    {
        string cmd = args.Length > 0 ? args[0] : "control";
        if (cmd == "arena") return ArenaVideo.Run(args);
        string outDir = args.Length > 1 ? args[1] : "videolab-salida";
        int maxAttempts = args.Length > 2 ? int.Parse(args[2]) : 1500;
        int seed = args.Length > 3 ? int.Parse(args[3]) : 1;
        Directory.CreateDirectory(outDir);
        float Env(string n, float d) => float.TryParse(Environment.GetEnvironmentVariable(n), NumberStyles.Float, Inv, out var v) ? v : d;
        Levels.FVolcan.velocidad = Env("VOLCAN_VEL", Levels.FVolcan.velocidad); Levels.FVolcan.retraso = Env("VOLCAN_RET", Levels.FVolcan.retraso);
        var level = Levels.Volcan();
        return cmd == "control" ? Control(level, outDir) : Train(level, outDir, maxAttempts, seed);
    }

    // ------------------------------------------------------------------ prueba de control (guia programado)
    static int Control(LevelDef level, string outDir)
    {
        var spec = CharacterSpec.Get(CharacterKind.Rata);
        int ok = 0, n = 20; var times = new List<double>(); var margins = new List<double>();
        for (int k = 0; k < n; k++)
        {
            var env = new WorldEnv(spec, level, 1000 + k); var o = env.Reset();
            var grid = LavaGrid.For(level); double minGap = 99;
            while (!env.done)
            {
                var a = Guide(env, grid);
                var r = env.Step(a[0], a[1]);
                double gap = grid.fromLava[grid.CellOf(env.x, env.y)] - env.LavaFront(env.simTime);
                if (env.simTime > level.lavaDelay) minGap = Math.Min(minGap, gap);
                if (k == 2 && env.steps % 10 == 0) Console.WriteLine($"   t {env.simTime:F1} pos {env.x:F2},{env.y:F2} rumbo {env.heading:F2} salida a {env.ExitDistance(env.x, env.y):F2} lava {grid.fromLava[grid.CellOf(env.x, env.y)]:F2} frente {env.LavaFront(env.simTime):F2}");
            }
            if (env.success) { ok++; times.Add(env.simTime); margins.Add(minGap); }
            Console.WriteLine($"control {k,2}: {(env.success ? "SALE" : env.eliminated ? "LAVA" : "TIEMPO")} en {env.simTime:F1}s, menor ventaja sobre la lava {minGap:F2} m");
        }
        Console.WriteLine($"CONTROL: el guia programado sale {ok}/{n}; tiempo medio {(times.Count > 0 ? times.Average() : 0):F1}s; ventaja minima media {(margins.Count > 0 ? margins.Average() : 0):F2} m; limite {level.timeLimit}s");
        File.WriteAllText(Path.Combine(outDir, "control.txt"), $"guia programado (no es Pascal): sale {ok}/{n}, tiempo medio {(times.Count > 0 ? times.Average() : 0):F1}s\n");
        return ok == n ? 0 : 1;
    }

    /// Guia: mira hacia la celda vecina mas cercana a la salida (por los pasillos) y avanza.
    static int[] Guide(WorldEnv env, LavaGrid g)
    {
        double bestH = env.heading, bestD = double.MaxValue;
        for (int k = 0; k < 32; k++)
        {
            double h = k / 32.0 * 2 * Math.PI, px = env.x + Math.Cos(h) * 0.45, py = env.y + Math.Sin(h) * 0.45;
            int c = g.RawCell(px, py); if (!g.free[c]) continue;
            double d = g.fromExit[c];
            if (d < bestD) { bestD = d; bestH = h; }
        }
        double err = Math.Atan2(Math.Sin(bestH - env.heading), Math.Cos(bestH - env.heading));
        int turn = err > 0.12 ? 1 : err < -0.12 ? 2 : 0;
        int move = Math.Abs(err) < 0.9 ? 1 : 0;
        return new[] { move, turn };
    }

    // ------------------------------------------------------------------ entrenamiento con tomas
    class Take { public string id, kind; public int attempt, copies; public bool test; public string outcome; public double duration; public List<float[]> frames = new List<float[]>(); }

    static int Train(LevelDef level, string outDir, int maxAttempts, int seed)
    {
        const int copies = 8;
        var s = new Session(CharacterKind.Rata, level, seed) { testAgents = copies };
        s.testPassFraction = 0.9f;
        var takesDir = Path.Combine(outDir, "tomas"); Directory.CreateDirectory(takesDir);
        var takes = new List<Take>();
        var curve = new StringBuilder("intento,prueba,salen,lava,tiempo,retorno_medio,exploracion\n");
        bool firstPassSaved = false; int firstTrainSuccess = -1, firstTestPass = -1;

        bool Wanted(bool test, int attempt) =>
            !test && (attempt <= 12 || attempt % 20 == 0) || test;

        Take Run(bool explore, int slots, string kind)
        {
            int attempt = s.trainingAttempts + (explore ? 1 : 0);
            s.StartAttempt(slots, explore);
            var t = new Take { kind = kind, attempt = attempt, copies = slots, test = !explore };
            t.frames.Add(Frame(s));
            while (!s.StepDecision()) t.frames.Add(Frame(s));
            t.frames.Add(Frame(s));
            var log = s.FinishAttempt();
            var e0 = s.envs[0];
            t.outcome = e0.success ? "sale" : e0.eliminated ? "lava" : "tiempo";
            t.duration = e0.simTime;
            curve.AppendLine(string.Join(",", attempt, explore ? 0 : 1, log.successes, log.eliminated, log.timeouts, log.meanReturn.ToString("F3", Inv),
                s.learner is QLearner q ? q.epsilon.ToString("F3", Inv) : ""));
            lastLog = log;
            return t;
        }

        int saved = 0;
        void Save(Take t, string id)
        {
            t.id = id; takes.Add(t); saved++;
            File.WriteAllText(Path.Combine(takesDir, id + ".json"), TakeJson(t, level));
            t.frames = null;   // libera memoria
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!s.goalReached && s.trainingAttempts < maxAttempts)
        {
            var t = Run(true, copies, "entrenamiento");
            if (firstTrainSuccess < 0 && lastLog.successes > 0) { firstTrainSuccess = t.attempt; Save(t, $"entreno_{t.attempt:D4}_primer_exito"); }
            else if (Wanted(false, t.attempt)) Save(t, $"entreno_{t.attempt:D4}");
            if (s.ShouldTestAfter(lastLog))
            {
                var p = Run(false, copies, "prueba");
                bool passed = lastLog.successes >= Math.Ceiling(s.testPassFraction * lastLog.agents);
                if (passed && !firstPassSaved) { firstPassSaved = true; firstTestPass = p.attempt; }
                Save(p, $"prueba_{s.testAttempts:D4}_tras_{p.attempt:D4}_{(passed ? "superada" : "no")}");
            }
            if (s.trainingAttempts % 50 == 0) Console.WriteLine($"  intento {s.trainingAttempts}: {lastLog.successes}/{lastLog.agents} salen | {s.learner.LastUpdateInfo} | {sw.Elapsed.TotalSeconds:F0}s");
        }
        Console.WriteLine($"ENTRENAMIENTO: objetivo {(s.goalReached ? "SI" : "NO")} en el intento {s.goalReachedAtAttempt} (primer exito entrenando: {firstTrainSuccess}; primera prueba superada: {firstTestPass})");

        // evaluacion con el cerebro congelado: no aprende (explore=false), una partida por vez, inicios distintos
        int evalN = 50, evalOk = 0; var evalTimes = new List<double>(); var evalSeeds = new List<string>();
        var ev = new Session(CharacterKind.Rata, level, 777_000 + seed) { learner = s.learner };
        for (int i = 0; i < evalN; i++)
        {
            ev.StartAttempt(1, false);
            var t = new Take { kind = "evaluacion", attempt = s.trainingAttempts, copies = 1, test = true };
            t.frames.Add(Frame(ev));
            while (!ev.StepDecision()) t.frames.Add(Frame(ev));
            t.frames.Add(Frame(ev));
            var log = ev.FinishAttempt(); var e0 = ev.envs[0];
            t.outcome = e0.success ? "sale" : e0.eliminated ? "lava" : "tiempo"; t.duration = e0.simTime;
            if (e0.success) { evalOk++; evalTimes.Add(e0.simTime); }
            evalSeeds.Add(t.outcome);
            if (i < 12) Save(t, $"evaluacion_{i + 1:D2}_{t.outcome}");
        }
        Console.WriteLine($"EVALUACION (cerebro congelado): sale {evalOk}/{evalN}, tiempo medio {(evalTimes.Count > 0 ? evalTimes.Average() : 0):F1}s");

        File.WriteAllText(Path.Combine(outDir, "curva.csv"), curve.ToString());
        using (var fs = File.Create(Path.Combine(outDir, "pascal.bin"))) using (var bw = new BinaryWriter(fs)) s.learner.Write(bw);
        var q2 = s.learner as QLearner;
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append($"  \"nivel\": \"{level.name}\",\n  \"personaje\": \"Rata\",\n  \"algoritmo\": \"Q-learning (tabla)\",\n  \"semilla\": {seed},\n  \"copias\": {copies},\n");
        sb.Append($"  \"objetivo_conseguido\": {(s.goalReached ? "true" : "false")},\n  \"objetivo_en_intento\": {s.goalReachedAtAttempt},\n");
        sb.Append($"  \"intentos_entrenamiento\": {s.trainingAttempts},\n  \"pruebas\": {s.testAttempts},\n");
        sb.Append($"  \"primer_exito_entrenando\": {firstTrainSuccess},\n  \"primera_prueba_superada\": {firstTestPass},\n");
        sb.Append($"  \"prueba_superada_si\": \"al menos el {s.testPassFraction * 100:F0} % de {copies} partidas sin exploracion, {s.requiredTestSuccesses} pruebas seguidas\",\n");
        sb.Append($"  \"evaluacion\": {{ \"partidas\": {evalN}, \"sale\": {evalOk}, \"tiempo_medio\": {(evalTimes.Count > 0 ? evalTimes.Average() : 0).ToString("F1", Inv)}, \"resultados\": [{string.Join(",", evalSeeds.Select(x => $"\"{x}\""))}], \"nota\": \"mismo laberinto, inicio con variacion de hasta 0,25 m y orientacion de hasta 0,3 rad; el cerebro no aprende durante la evaluacion\" }},\n");
        sb.Append($"  \"observaciones\": [{string.Join(", ", WorldEnv.ObsNames.Select((x, i) => $"\"{(i == 14 ? "posicion x" : i == 15 ? "posicion y" : x)}\""))}],\n");
        sb.Append("  \"estado_tabla\": \"zona del mapa (10 x 16) + hacia donde queda la salida en linea recta respecto a donde mira (8 sectores) + pared justo delante (si/no)\",\n");
        sb.Append("  \"acciones\": { \"avance\": [\"quieto\", \"avanzar\", \"retroceder\"], \"giro\": [\"recto\", \"izquierda\", \"derecha\"] },\n");
        sb.Append($"  \"recompensas\": {{ \"salir\": {WorldEnv.GoalReward.ToString(Inv)}, \"lava\": {(-WorldEnv.EliminationPenalty).ToString(Inv)}, \"avance_por_los_pasillos\": \"{WorldEnv.ProgressWeight.ToString(Inv)} x fraccion del camino\", \"premio_parcial_al_fallar\": \"{WorldEnv.PartialCredit.ToString(Inv)} x lo mas cerca que llego\", \"coste_tiempo_total\": {(-WorldEnv.TimeCostTotal).ToString(Inv)} }},\n");
        sb.Append($"  \"aprende\": \"al terminar cada paso actualiza la tabla Q (alpha {q2?.alpha.ToString(Inv)}, gamma {q2?.gamma.ToString(Inv)}); la exploracion baja al terminar cada intento (x{q2?.epsDecay.ToString(Inv)}, minimo {q2?.epsMin.ToString(Inv)})\",\n");
        sb.Append($"  \"lava\": {{ \"velocidad\": {level.lavaSpeed.ToString(Inv)}, \"empieza\": {level.lavaDelay.ToString(Inv)}, \"limite_tiempo\": {level.timeLimit.ToString(Inv)} }},\n");
        sb.Append($"  \"nivel_def\": {{ \"halfX\": {level.halfX.ToString(Inv)}, \"halfY\": {level.halfY.ToString(Inv)}, \"inicio\": [{level.startX.ToString(Inv)}, {level.startY.ToString(Inv)}], \"salida\": [{level.goalX.ToString(Inv)}, {level.goalY.ToString(Inv)}, {level.goalR.ToString(Inv)}], \"lava\": [{level.lavaX.ToString(Inv)}, {level.lavaY.ToString(Inv)}], \"muros\": [{string.Join(", ", level.walls.Select(w => $"[{w.x.ToString(Inv)}, {w.y.ToString(Inv)}, {w.hx.ToString(Inv)}, {w.hy.ToString(Inv)}, {w.angle.ToString(Inv)}, \"{w.style}\"]"))}] }},\n");
        sb.Append("  \"tomas\": [\n");
        sb.Append(string.Join(",\n", takes.Select(t => $"    {{ \"id\": \"{t.id}\", \"tipo\": \"{t.kind}\", \"intento\": {t.attempt}, \"prueba\": {(t.test ? "true" : "false")}, \"copias\": {t.copies}, \"resultado\": \"{t.outcome}\", \"duracion\": {t.duration.ToString("F1", Inv)} }}")));
        sb.Append("\n  ]\n}\n");
        File.WriteAllText(Path.Combine(outDir, "datos.json"), sb.ToString());
        Console.WriteLine($"guardado: {saved} tomas, datos.json, curva.csv, pascal.bin en {outDir}");
        return 0;
    }

    static AttemptLog lastLog;

    static float[] Frame(Session s)
    {
        var envs = s.envs; var f = new float[2 + envs.Length * 6];
        f[0] = envs.Length > 0 ? (float)envs[0].simTime : 0; f[1] = 0;
        for (int i = 0; i < envs.Length; i++)
        {
            var e = envs[i]; int o = 2 + i * 6;
            f[o] = (float)e.x; f[o + 1] = (float)e.y; f[o + 2] = (float)e.heading; f[o + 3] = (float)e.v; f[o + 4] = (float)e.w;
            f[o + 5] = !e.done ? 0 : e.success ? 1 : e.eliminated ? 2 : 3;
        }
        return f;
    }

    static string TakeJson(Take t, LevelDef l)
    {
        var sb = new StringBuilder();
        sb.Append($"{{\"id\":\"{t.id}\",\"tipo\":\"{t.kind}\",\"intento\":{t.attempt},\"prueba\":{(t.test ? "true" : "false")},\"copias\":{t.copies},\"resultado\":\"{t.outcome}\",\"duracion\":{t.duration.ToString("F2", Inv)},");
        sb.Append("\"formato\":\"cada fotograma (0,1 s): t, reservado, y por copia x, y, rumbo, v, w, estado (0 en juego, 1 sale, 2 lava, 3 tiempo)\",\"fotogramas\":[");
        sb.Append(string.Join(",", t.frames.Select(f => "[" + string.Join(",", f.Select(v => v.ToString("0.###", Inv))) + "]")));
        sb.Append("]}");
        return sb.ToString();
    }
}
