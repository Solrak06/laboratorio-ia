// Guardado del estudio: programa de Jimmy (cerebro + puntos de control), tomas (repeticiones originales) y videos.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static class StudioStore
    {
        public static string Dir => Path.Combine(Store.Root, "estudio");
        public static string TakesDir => Path.Combine(Dir, "tomas");
        public static string VideosDir => Path.Combine(Dir, "videos");
        public static string FileOf(EpisodeDef def) => Path.Combine(Dir, def.file);

        static void Atomic(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }

        // ------------------------------------------------------------- Jimmy
        public static void SaveJimmy(JimmyProgram p)
        {
            string JimmyFile = FileOf(p.def);
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms)) p.Write(bw);
            Atomic(JimmyFile, ms.ToArray());
            // resumen legible de puntos de control y evaluaciones
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Jimmy · Episodio {p.def.number} ({p.def.title}) · semilla {p.seed} · intentos {p.session.trainingAttempts} · etapa {p.RivalName}{(p.consolidating ? " (repaso)" : "")} · ayuda declarada: {(p.shaping ? "SI" : "no")} · mezcla de rivales: {(p.mixPrevious ? "si" : "no")}");
            sb.AppendLine($"Objetivos por etapa (intento): {string.Join(", ", p.Stages.Select((x, i) => $"{p.def.StageName(x)} {p.stageGoalAt[i]}"))}; final {p.finishedAt}");
            foreach (var c in p.checkpoints)
            {
                sb.AppendLine($"Punto {c.id}: {c.label} · {c.attempts} intentos · {c.createdAt}");
                foreach (var e in c.evals) sb.AppendLine($"   evaluación congelada, {p.def.StageName(e.rival)}: V/E/D {e.Summary} de {e.matches} · duración media {e.meanDuration:F1} s · semillas {e.seedBase}..{e.seedBase + e.matches - 1}");
            }
            foreach (var n in p.notes) sb.AppendLine("Nota: " + n);
            File.WriteAllText(Path.ChangeExtension(JimmyFile, null) + "-resumen.txt", sb.ToString());
        }

        public static JimmyProgram LoadJimmy(EpisodeDef def, out string error)
        {
            error = null;
            string JimmyFile = FileOf(def);
            try
            {
                if (!File.Exists(JimmyFile)) return null;
                using var br = new BinaryReader(File.OpenRead(JimmyFile));
                return JimmyProgram.Read(br);
            }
            catch (Exception e) { error = e.Message; return null; }
        }



        // ------------------------------------------------------------- tomas
        public static string SaveTake(ArenaReplay r)
        {
            Directory.CreateDirectory(TakesDir);
            var path = Path.Combine(TakesDir, r.id + ".rep");
            if (File.Exists(path)) return r.id;   // las originales no se sobrescriben nunca
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms)) r.Write(bw);
            Atomic(path, ms.ToArray());
            File.WriteAllText(Path.Combine(TakesDir, r.id + ".json"), r.MetaJson());
            return r.id;
        }

        public static ArenaReplay LoadTake(string id)
        {
            try
            {
                var path = Path.Combine(TakesDir, id + ".rep");
                if (!File.Exists(path)) return null;
                using var br = new BinaryReader(File.OpenRead(path));
                return ArenaReplay.Read(br);
            }
            catch { return null; }
        }

        /// Tomas guardadas (solo cabeceras, mas recientes primero).
        public static List<ArenaReplay> ListTakes(int max = 200)
        {
            var r = new List<ArenaReplay>();
            if (!Directory.Exists(TakesDir)) return r;
            foreach (var f in Directory.GetFiles(TakesDir, "*.rep").OrderByDescending(File.GetLastWriteTime).Take(max))
            {
                var t = LoadTake(Path.GetFileNameWithoutExtension(f));
                if (t != null) r.Add(t);
            }
            return r;
        }

        public static void SaveProject(VideoProject p)
        {
            Directory.CreateDirectory(VideosDir);
            File.WriteAllText(Path.Combine(VideosDir, p.id + ".montaje.json"), JsonUtility.ToJson(p, true));
        }

        /// Grabaciones y montajes guardados (los mas recientes primero).
        public static List<VideoProject> ListProjects()
        {
            var list = new List<VideoProject>();
            if (!Directory.Exists(VideosDir)) return list;
            foreach (var f in Directory.GetFiles(VideosDir, "*.montaje.json").OrderByDescending(File.GetLastWriteTime))
            {
                try { var p = JsonUtility.FromJson<VideoProject>(File.ReadAllText(f)); if (p != null) list.Add(p); } catch { }
            }
            return list;
        }

        /// Carga las tomas originales de un montaje (las que falten se quitan).
        public static void LoadClips(VideoProject p)
        {
            foreach (var c in p.clips) if (c.rep == null && !string.IsNullOrEmpty(c.takeId)) c.rep = LoadTake(c.takeId);
            p.clips.RemoveAll(c => c.rep == null);
        }

        public static void DeleteProject(VideoProject p)
        {
            try { File.Delete(Path.Combine(VideosDir, p.id + ".montaje.json")); } catch { }
        }
    }
}
