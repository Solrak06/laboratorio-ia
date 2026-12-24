// Experimento de video de un episodio de Jimmy (arena), sin Unity y con el MISMO motor que el juego:
//   dotnet videolab.dll arena <episodio> <carpeta-salida> [maxIntentos] [semilla] [copias]
// Entrena exactamente como el juego (JimmyProgram: etapas, mezcla, repaso, puntos de control) y guarda:
//   tomas/*.rep        repeticiones reales (formato ArenaReplay del juego) + tomas/*.json con sus metadatos
//   curva.csv          cada intento y cada prueba (victorias / derrotas medias por tiempo / derrotas)
//   datos.json         resumen: etapas, objetivos, evaluacion congelada inicial y final (40 partidas por etapa)
//   jimmy.bin          el programa completo (cerebro, puntos de control, historial)
// La evaluacion usa las mismas semillas que JimmyProgram.Evaluate; las tomas de evaluacion SON esas partidas.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using LaboratorioIA.RL;

static class ArenaVideo
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static string F(double v, string f = "0.##") => v.ToString(f, Inv);
    static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

    class TakeInfo { public string id, tipo, etapa, rival, resultado, motivo; public int intento, punto = -1, semilla, disparos = -1, impactos = -1, disparosRival = -1; public bool prueba; public double duracion, distFinal = -1, cerca = -1; public string[] eventos; }

    public static int Run(string[] args)
    {
        string epId = args.Length > 1 ? args[1] : "jimmy-sumo";
        string outDir = args.Length > 2 ? args[2] : "arena-salida";
        int maxAttempts = args.Length > 3 ? int.Parse(args[3]) : 3000;
        int seed = args.Length > 4 ? int.Parse(args[4]) : 1;
        int copies = args.Length > 5 ? int.Parse(args[5]) : 8;
        const int EvalN = 40;
        var def = Episodes.Get(epId);
        var takesDir = Path.Combine(outDir, "tomas"); Directory.CreateDirectory(takesDir);
        var jp = new JimmyProgram(def, seed);
        jp.session.SetCopies(copies);
        jp.session.recordShown = true;
        var s = jp.session;
        var takes = new List<TakeInfo>();
        bool tanks = s.cfg.mode == ArenaMode.Tanques;

        void Save(ArenaEnv env, string id, string tipo, string etapa, int intento, bool prueba, int punto)
        {
            var rep = ArenaReplay.From(env, tipo, def.id, punto, intento); rep.stage = etapa; rep.id = id;
            using (var fs = File.Create(Path.Combine(takesDir, id + ".rep"))) using (var bw = new BinaryWriter(fs)) rep.Write(bw);
            var t = new TakeInfo
            {
                id = id, tipo = tipo, etapa = etapa, rival = rep.rival, resultado = rep.result, motivo = rep.endReason, intento = intento, punto = punto,
                semilla = env.seed, prueba = prueba, duracion = env.time, eventos = env.events.ToArray(),
            };
            if (env.frames.Count > 1 && env.bodies.Count > 1)
            {
                // distancia minima entre Jimmy y el rival en el ultimo segundo, y fraccion del tiempo que estan pegados (< 1 m)
                double tEnd = env.frames[env.frames.Count - 1].t, md = 99; int near = 0;
                foreach (var f in env.frames)
                {
                    double dx = f.xs[0] - f.xs[1], dy = f.ys[0] - f.ys[1], dd = Math.Sqrt(dx * dx + dy * dy);
                    if (dd < 1.0) near++;
                    if (f.t >= tEnd - 1.0) md = Math.Min(md, dd);
                }
                t.distFinal = md; t.cerca = near / (double)env.frames.Count;
            }
            if (tanks) { t.disparos = env.bodies[0].shotsFired; t.impactos = env.bodies[0].points; t.disparosRival = env.bodies.Skip(1).Sum(b => b.shotsFired); }
            takes.Add(t);
            File.WriteAllText(Path.Combine(takesDir, id + ".json"), TakeJson(t));
        }
        string Short(string r) => r.StartsWith("gana") ? "gana" : r.Contains("tiempo") ? "tiempo" : r.StartsWith("pierde") ? "pierde" : "otro";

        // ---------------------------------------------------------------- evaluacion congelada (con tomas)
        var evalOut = new StringBuilder();
        (int w, int d, int l, int shots, int hits, int self, double dur) EvalStage(string rival, int ck, string tag, int keep)
        {
            int si = Array.IndexOf(jp.Stages, rival);
            int sb = JimmyProgram.EvalSeedBase + 10_000 * Math.Max(0, si);
            return jp.WithCheckpoint(ck, () =>
            {
                var c = jp.Make(rival); c.shaping = false; c.objective = jp.objective;
                var log = s.Evaluate(c, EvalN, sb, true, out var envs);
                int shots = 0, hits = 0, self = 0;
                for (int e = 0; e < envs.Length; e++)
                {
                    var env = envs[e];
                    if (tanks) { shots += env.bodies[0].shotsFired; hits += env.bodies[0].points; self += env.events.Count(x => x.Contains("Jimmy se da con su propia bala")); }
                    if (e < keep)
                    {
                        var rep = ArenaReplay.From(env, "evaluacion", def.id, ck, jp.checkpoints[ck].attempts);
                        Save(env, $"{tag}_{rival}_{e + 1:D2}_{Short(rep.result)}", "evaluacion", rival, jp.checkpoints[ck].attempts, true, ck);
                    }
                }
                return (log.wins, log.draws, log.losses, shots, hits, self, (double)log.meanDuration);
            });
        }
        string EvalJson(string tag, int ck)
        {
            var parts = new List<string>();
            foreach (var r in jp.Stages)
            {
                var (w, d, l, shots, hits, self, dur) = EvalStage(r, ck, tag, tag == "final" ? EvalN : 6);
                Console.WriteLine($"  {tag} {r}: V/T/D {w}/{d}/{l}" + (tanks ? $" | disparos {shots}, impactos {hits}, propias {self}" : "") + $" | {dur:F1}s");
                parts.Add($"{{\"etapa\":\"{r}\",\"nombre\":\"{Esc(def.StageName(r))}\",\"partidas\":{EvalN},\"gana\":{w},\"tiempo\":{d},\"pierde\":{l},\"duracion_media\":{F(dur, "0.0")}" +
                          (tanks ? $",\"disparos\":{shots},\"impactos\":{hits},\"propias\":{self}" : "") + "}");
            }
            return "[" + string.Join(",", parts) + "]";
        }

        Console.WriteLine($"{def.title} · semilla {seed} · {copies} copias");
        string evalInicial = EvalJson("inicial", 0);

        // ---------------------------------------------------------------- entrenamiento (como el juego)
        var curve = new StringBuilder("intento,prueba,etapa,partidas,gana,tiempo,pierde,retorno_medio,duracion_media\n");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var stageStart = new Dictionary<string, int>(); var firstWin = new HashSet<string>();
        int lastHist = 0;
        while (!jp.Finished && s.trainingAttempts < maxAttempts)
        {
            string etapa = jp.Rival;
            if (!stageStart.ContainsKey(etapa)) stageStart[etapa] = s.trainingAttempts + 1;
            jp.BeforeTrainingAttempt();
            var log = s.RunBlocking(s.ParallelFor(true), true);
            var e0 = s.envs[0];
            int local = s.trainingAttempts - stageStart[etapa] + 1;
            string r0 = ArenaReplay.From(e0, "", "", -1, 0).result;
            string rivalNow = e0.rivalNow ?? etapa;
            bool won = r0.StartsWith("gana") && rivalNow == etapa;
            if (local <= 30 || s.trainingAttempts % 25 == 0 || (won && firstWin.Add(etapa)))
                Save(e0, $"entreno_{s.trainingAttempts:D4}_{rivalNow}_{Short(r0)}{(won && local > 30 && s.trainingAttempts % 25 != 0 ? "_primera" : "")}", "entrenamiento", etapa, s.trainingAttempts, false, -1);
            if (s.ShouldTestAfter(log))
            {
                var tl = s.RunBlocking(s.testMatches, false);
                bool passed = tl.wins >= Math.Ceiling(s.testPassFraction * tl.matches);
                if (passed || s.testAttempts % 15 == 0)
                    Save(s.envs[0], $"prueba_{s.testAttempts:D4}_tras_{s.trainingAttempts:D4}_{etapa}_{(passed ? "superada" : "no")}", "prueba", etapa, s.trainingAttempts, true, -1);
                if (jp.TryAdvance()) Console.WriteLine($"  intento {s.trainingAttempts}: {(jp.Finished ? "EPISODIO COMPLETADO" : jp.consolidating ? $"repaso, centrado en {jp.Rival}" : $"pasa a {jp.Rival}")} ({sw.Elapsed.TotalSeconds:F0}s)");
            }
            for (; lastHist < s.history.Count; lastHist++)
            {
                var h = s.history[lastHist];
                curve.AppendLine(string.Join(",", h.attempt, h.test ? 1 : 0, etapa, h.matches, h.wins, h.draws, h.losses, F(h.meanReturn, "0.###"), F(h.meanDuration, "0.0")));
            }
            if (s.trainingAttempts % 100 == 0) Console.WriteLine($"  intento {s.trainingAttempts} ({etapa}): {log.wins}/{log.draws}/{log.losses} · {sw.Elapsed.TotalSeconds:F0}s");
        }
        Console.WriteLine($"ENTRENAMIENTO: {(jp.Finished ? "completado" : "NO completado")} · objetivos por etapa {string.Join(", ", jp.stageGoalAt)} · final {jp.finishedAt} · {sw.Elapsed.TotalSeconds:F0}s");
        foreach (var n in jp.notes) Console.WriteLine("  nota: " + n);

        // si no se completa, la evaluacion final es la del cerebro tal como acaba (no la del ultimo objetivo)
        if (!jp.Finished) jp.SaveCheckpoint("final del entrenamiento (episodio sin completar)");
        int ckFinal = jp.checkpoints.Count - 1;
        string evalFinal = EvalJson("final", ckFinal);

        File.WriteAllText(Path.Combine(outDir, "curva.csv"), curve.ToString());
        using (var fs = File.Create(Path.Combine(outDir, "jimmy.bin"))) using (var bw = new BinaryWriter(fs)) jp.Write(bw);
        var c0 = def.stages[0].make();
        var sb2 = new StringBuilder("{\n");
        sb2.Append($"  \"episodio\": \"{def.id}\",\n  \"titulo\": \"{Esc(def.title)}\",\n  \"algoritmo\": \"PPO (red neuronal; un unico cerebro para todas las etapas)\",\n");
        sb2.Append($"  \"semilla\": {seed},\n  \"copias\": {copies},\n  \"completado\": {(jp.Finished ? "true" : "false")},\n  \"final_en_intento\": {jp.finishedAt},\n");
        sb2.Append($"  \"intentos_entrenamiento\": {s.trainingAttempts},\n  \"pruebas\": {s.testAttempts},\n  \"segundos\": {F(sw.Elapsed.TotalSeconds, "0")},\n");
        sb2.Append($"  \"etapas\": [{string.Join(",", def.stages.Select((st, i) => $"{{\"id\":\"{st.id}\",\"nombre\":\"{Esc(st.name)}\",\"ayuda\":{(st.help ? "true" : "false")},\"empieza_en\":{(stageStart.TryGetValue(st.id, out var a0) ? a0 : -1)},\"objetivo_en\":{jp.stageGoalAt[i]}}}"))}],\n");
        sb2.Append($"  \"prueba_superada_si\": \"al menos el {F(s.testPassFraction * 100, "0")} % de {s.testMatches} partidas sin exploracion, {s.requiredTestSuccesses} pruebas seguidas\",\n");
        sb2.Append($"  \"repaso_final\": \"al superar la ultima etapa se repasan todas; hace falta ganar el {F(def.reviewWinFraction * 100, "0")} % en cada una\",\n");
        sb2.Append($"  \"ayuda\": \"{Esc(def.helpText)}\",\n");
        sb2.Append($"  \"recompensas\": {{ \"gana\": {F(c0.rewardWin)}, \"pierde\": {F(c0.rewardLoss)}, \"se_acaba_el_tiempo\": {F(c0.rewardTimeout)}, \"peso_ayuda\": {F(c0.shapingWeight)}, \"premio_parcial_al_perder\": {F(ArenaEnv.PartialCredit)} }},\n");
        sb2.Append($"  \"limite_tiempo\": {F(c0.timeLimit)},\n  \"notas\": [{string.Join(",", jp.notes.Select(n => $"\"{Esc(n)}\""))}],\n");
        sb2.Append($"  \"evaluacion_inicial\": {{\"punto\": 0, \"etiqueta\": \"{Esc(jp.checkpoints[0].label)}\", \"etapas\": {evalInicial}}},\n");
        sb2.Append($"  \"evaluacion_final\": {{\"punto\": {ckFinal}, \"etiqueta\": \"{Esc(jp.checkpoints[ckFinal].label)}\", \"intentos\": {jp.checkpoints[ckFinal].attempts}, \"etapas\": {evalFinal}}},\n");
        sb2.Append("  \"nota_evaluacion\": \"cerebro congelado (sin exploracion, no aprende), semillas propias de evaluacion distintas de entrenamiento y pruebas; 40 partidas por etapa\",\n");
        sb2.Append("  \"tomas\": [\n" + string.Join(",\n", takes.Select(t => "    " + TakeJson(t))) + "\n  ]\n}\n");
        File.WriteAllText(Path.Combine(outDir, "datos.json"), sb2.ToString());
        Console.WriteLine($"guardado: {takes.Count} tomas, datos.json, curva.csv, jimmy.bin en {outDir}");
        return 0;
    }

    static string TakeJson(TakeInfo t) =>
        $"{{\"id\":\"{t.id}\",\"tipo\":\"{t.tipo}\",\"etapa\":\"{t.etapa}\",\"rival\":\"{Esc(t.rival)}\",\"intento\":{t.intento},\"punto\":{t.punto},\"prueba\":{(t.prueba ? "true" : "false")},\"semilla\":{t.semilla}," +
        $"\"resultado\":\"{Esc(t.resultado)}\",\"motivo\":\"{Esc(t.motivo)}\",\"duracion\":{F(t.duracion, "0.00")}" +
        (t.distFinal >= 0 ? $",\"dist_final\":{F(t.distFinal, "0.00")},\"pegados\":{F(t.cerca, "0.00")}" : "") +
        (t.disparos >= 0 ? $",\"disparos\":{t.disparos},\"impactos\":{t.impactos},\"disparos_rival\":{t.disparosRival}" : "") +
        $",\"eventos\":[{string.Join(",", t.eventos.Select(e => $"\"{Esc(e)}\""))}]}}";
}
