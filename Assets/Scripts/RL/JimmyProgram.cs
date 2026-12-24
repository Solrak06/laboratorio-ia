// Episodio 01 de Jimmy: un unico cerebro PPO aprende sumo contra perro -> cerdo -> ganso (rivales programados).
// Gestiona etapas, mezcla de rivales anteriores (contra el olvido), puntos de control, evaluacion congelada
// con semillas separadas y repeticiones grabadas. Nada aqui decide resultados: todos salen de la simulacion.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaboratorioIA.RL
{
    [Serializable]
    public class EvalResult
    {
        public string rival;
        public int matches, wins, draws, losses;
        public float meanDuration;     // segundos simulados
        public int seedBase;           // semillas seedBase .. seedBase+matches-1
        public int checkpoint;         // id del punto de control evaluado
        public string Summary => $"{wins}/{draws}/{losses}";
    }

    [Serializable]
    public class CheckpointInfo
    {
        public int id;
        public string label;           // "politica inicial", "objetivo perro", "manual"...
        public int attempts;           // intentos de entrenamiento acumulados
        public int stage;              // 0 perro, 1 cerdo, 2 ganso
        public string createdAt;
        public List<EvalResult> evals = new List<EvalResult>();
    }

    /// Repeticion de una partida: estado fotograma a fotograma + metadatos de la toma.
    public class ArenaReplay
    {
        public string id = "";
        public string mode = "entrenamiento";   // entrenamiento | evaluacion | prueba
        public string template = "";
        public string rival = "";
        public int checkpoint = -1;              // -1 = cerebro en vivo (sin punto de control)
        public int attempt;                      // intento de entrenamiento en el que se grabo
        public int seed;                         // semilla de la partida (identificador del episodio)
        public string result = "";               // "gana Jimmy", "empate", "pierde Jimmy", ...
        public string endReason = "";
        public int winnerTeam = -2;
        public float duration;
        public float ringRadius, halfX, halfY;
        public ArenaMode arenaMode;
        public string[] kinds = new string[0];
        public string[] controllers = new string[0];
        public int[] teams = new int[0];
        public List<ArenaFrame> frames = new List<ArenaFrame>();
        public List<string> events = new List<string>();
        public string createdAt = "";
        public string stage = "";                // etapa del episodio (si es una toma de evaluacion)
        public float[] boxes = new float[0];
        public float exitX, exitY, exitR, goalHalfWidth = 1.2f;

        public static ArenaReplay From(ArenaEnv env, string mode, string template, int checkpoint, int attempt)
        {
            var c = env.cfg;
            var kinds = c.kinds.ToArray();
            var ctrls = Enumerable.Range(0, c.kinds.Length).Select(env.ControllerOf).ToArray();
            for (int i = 0; i < kinds.Length; i++) kinds[i] = env.bodies[i].kind.id;   // el rival real si hubo mezcla
            var r = new ArenaReplay
            {
                id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), mode = mode, template = template,
                rival = string.Join("+", kinds.Skip(1)), checkpoint = checkpoint, attempt = attempt, seed = env.seed,
                winnerTeam = env.winnerTeam, endReason = env.endReason, duration = (float)env.time,
                ringRadius = c.ringRadius, halfX = c.halfX, halfY = c.halfY, arenaMode = c.mode,
                kinds = kinds, controllers = ctrls, teams = c.teams.ToArray(),
                frames = env.frames.ToList(), events = env.events.ToList(), createdAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                boxes = c.boxes != null ? (float[])c.boxes.Clone() : new float[0], exitX = c.exitX, exitY = c.exitY, exitR = c.exitR, goalHalfWidth = c.goalHalfWidth,
            };
            int me = Math.Max(0, Array.IndexOf(c.controllers, "cerebro"));
            string obj = env.ObjectiveOf(me) ?? "ganar", who = env.bodies[me].kind.nombre;
            r.result = !env.done ? "sin terminar" : env.Success(me) ? (obj == "sobrevivir" ? $"sobrevive {who}" : $"gana {who}")
                     : (env.winnerTeam == -1 && env.endReason.Contains("tiempo") ? $"pierde {who} (se acabo el tiempo)" : $"pierde {who}");
            return r;
        }

        const int Version = 2;
        public void Write(BinaryWriter w)
        {
            w.Write("REPLAY"); w.Write(Version);
            foreach (var s in new[] { id, mode, template, rival, result, endReason, createdAt }) w.Write(s ?? "");
            w.Write(checkpoint); w.Write(attempt); w.Write(seed); w.Write(winnerTeam); w.Write(duration);
            w.Write(ringRadius); w.Write(halfX); w.Write(halfY); w.Write((int)arenaMode);
            w.Write(kinds.Length);
            for (int i = 0; i < kinds.Length; i++) { w.Write(kinds[i]); w.Write(controllers[i]); w.Write(teams[i]); }
            w.Write(events.Count); foreach (var e in events) w.Write(e);
            w.Write(frames.Count);
            foreach (var f in frames)
            {
                w.Write(f.t); w.Write(f.bx); w.Write(f.by);
                for (int i = 0; i < kinds.Length; i++) { w.Write(f.xs[i]); w.Write(f.ys[i]); w.Write(f.hs[i]); w.Write(f.vs[i]); w.Write(f.outs[i]); w.Write(f.pts[i]); }
                // v2
                for (int i = 0; i < kinds.Length; i++) { w.Write(f.hp != null ? f.hp[i] : 100f); w.Write(f.fx != null ? f.fx[i] : (byte)0); }
                int ns = f.px != null ? f.px.Length : 0; w.Write(ns);
                for (int k = 0; k < ns; k++) { w.Write(f.px[k]); w.Write(f.py[k]); }
            }
            w.Write(stage ?? ""); w.Write(boxes.Length); foreach (var v in boxes) w.Write(v);
            w.Write(exitX); w.Write(exitY); w.Write(exitR); w.Write(goalHalfWidth);
        }

        public static ArenaReplay Read(BinaryReader r)
        {
            if (r.ReadString() != "REPLAY") throw new InvalidDataException("No es una repeticion");
            int ver = r.ReadInt32(); if (ver > Version) throw new InvalidDataException("Version de repeticion desconocida");
            var p = new ArenaReplay { id = r.ReadString(), mode = r.ReadString(), template = r.ReadString(), rival = r.ReadString(), result = r.ReadString(), endReason = r.ReadString(), createdAt = r.ReadString() };
            p.checkpoint = r.ReadInt32(); p.attempt = r.ReadInt32(); p.seed = r.ReadInt32(); p.winnerTeam = r.ReadInt32(); p.duration = r.ReadSingle();
            p.ringRadius = r.ReadSingle(); p.halfX = r.ReadSingle(); p.halfY = r.ReadSingle(); p.arenaMode = (ArenaMode)r.ReadInt32();
            int n = r.ReadInt32();
            p.kinds = new string[n]; p.controllers = new string[n]; p.teams = new int[n];
            for (int i = 0; i < n; i++) { p.kinds[i] = r.ReadString(); p.controllers[i] = r.ReadString(); p.teams[i] = r.ReadInt32(); }
            int ne = r.ReadInt32(); for (int i = 0; i < ne; i++) p.events.Add(r.ReadString());
            int nf = r.ReadInt32();
            for (int k = 0; k < nf; k++)
            {
                var f = new ArenaFrame { t = r.ReadSingle(), bx = r.ReadSingle(), by = r.ReadSingle(), xs = new float[n], ys = new float[n], hs = new float[n], vs = new float[n], outs = new bool[n], pts = new int[n] };
                for (int i = 0; i < n; i++) { f.xs[i] = r.ReadSingle(); f.ys[i] = r.ReadSingle(); f.hs[i] = r.ReadSingle(); f.vs[i] = r.ReadSingle(); f.outs[i] = r.ReadBoolean(); f.pts[i] = r.ReadInt32(); }
                if (ver >= 2)
                {
                    f.hp = new float[n]; f.fx = new byte[n];
                    for (int i = 0; i < n; i++) { f.hp[i] = r.ReadSingle(); f.fx[i] = r.ReadByte(); }
                    int ns = r.ReadInt32(); f.px = new float[ns]; f.py = new float[ns];
                    for (int q = 0; q < ns; q++) { f.px[q] = r.ReadSingle(); f.py[q] = r.ReadSingle(); }
                }
                p.frames.Add(f);
            }
            if (ver >= 2)
            {
                p.stage = r.ReadString(); int nb = r.ReadInt32(); p.boxes = new float[nb]; for (int q = 0; q < nb; q++) p.boxes[q] = r.ReadSingle();
                p.exitX = r.ReadSingle(); p.exitY = r.ReadSingle(); p.exitR = r.ReadSingle(); p.goalHalfWidth = r.ReadSingle();
            }
            return p;
        }

        /// Metadatos legibles de la toma (se guardan junto al binario).
        public string MetaJson() =>
            "{\n" +
            $"  \"id\": \"{id}\",\n  \"modo\": \"{mode}\",\n  \"plantilla\": \"{template}\",\n  \"rival\": \"{rival}\",\n" +
            $"  \"punto_de_control\": {checkpoint},\n  \"intento\": {attempt},\n  \"semilla_episodio\": {seed},\n" +
            $"  \"resultado\": \"{result}\",\n  \"motivo\": \"{Esc(endReason)}\",\n  \"duracion_s\": {duration.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)},\n" +
            $"  \"fotogramas\": {frames.Count},\n  \"creada\": \"{createdAt}\",\n" +
            $"  \"controladores\": [{string.Join(", ", controllers.Select((c, i) => $"\"{kinds[i]}: {c}\""))}]\n}}\n";

        static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    // (la clase JimmyProgram esta en EpisodeProgram.cs)
}
