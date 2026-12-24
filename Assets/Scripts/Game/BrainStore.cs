// Cerebros guardados: se crean una vez (por ejemplo "Jimmy"), se entrenan en cualquier escena compatible y lo
// aprendido se guarda en ellos. Los cerebros de un solo uso no pasan por aqui.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    [Serializable]
    public class BrainRecord
    {
        public string id, name, family = "arena";   // "arena" (escenas versus y desafios) o "laboratorio" (pruebas de laberinto)
        public CharacterKind kind = CharacterKind.Cubo;
        public int attempts;
        public List<string> maps = new List<string>();
        public string created, updated;
        public BrainLook look = new BrainLook();   // aspecto (color y cara): solo dibujo
        public string Algorithm => CharacterSpec.Get(kind).algorithmName;
        public int ObsSize => family == "arena" ? ArenaEnv.ObsNew : WorldEnv.ObsSize;
    }

    public static class BrainStore
    {
        public static string Dir => Path.Combine(Store.Root, "cerebros");

        public static List<BrainRecord> List(string family = null)
        {
            var r = new List<BrainRecord>();
            if (!Directory.Exists(Dir)) return r;
            foreach (var f in Directory.GetFiles(Dir, "*.json"))
            {
                try { var b = JsonUtility.FromJson<BrainRecord>(File.ReadAllText(f)); if (b != null && (family == null || b.family == family)) r.Add(b); } catch { }
            }
            return r.OrderByDescending(b => b.updated).ToList();
        }

        /// Cerebros que puede usar una escena: misma familia; en la arena los episodios usan cerebros de red (PPO del cubo).
        public static List<BrainRecord> Compatible(string family, CharacterKind? kind = null) =>
            List(family).Where(b => kind == null || b.kind == kind).ToList();

        static ILearner NewLearner(BrainRecord b, ArenaMode mode = ArenaMode.Sumo) =>
            b.family == "arena" ? Learners.For(b.kind, Environment.TickCount & 0xFFFF, ArenaEnv.ObsNew, ArenaStates.For(mode), ArenaStates.Count(mode))
                                : Learners.For(b.kind, Environment.TickCount & 0xFFFF);

        /// Crea un cerebro nuevo (al azar) y lo guarda.
        public static BrainRecord Create(string name, CharacterKind kind, string family, BrainLook look = null)
        {
            var b = new BrainRecord { id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), name = string.IsNullOrWhiteSpace(name) ? "Cerebro" : name.Trim(), kind = kind, family = family, created = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), look = look?.Clone() ?? new BrainLook() };
            Save(b, NewLearner(b));
            return b;
        }

        public static void Save(BrainRecord b, ILearner learner, int addAttempts = 0, string map = null)
        {
            Directory.CreateDirectory(Dir);
            b.attempts += Math.Max(0, addAttempts);
            if (!string.IsNullOrEmpty(map) && !b.maps.Contains(map)) b.maps.Add(map);
            b.updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms)) learner.Write(bw);
            File.WriteAllBytes(Path.Combine(Dir, b.id + ".bin"), ms.ToArray());
            File.WriteAllText(Path.Combine(Dir, b.id + ".json"), JsonUtility.ToJson(b, true));
        }

        /// Carga los pesos del cerebro guardado en un cerebro ya creado (mismo tipo).
        public static bool LoadInto(BrainRecord b, ILearner learner)
        {
            try
            {
                var path = Path.Combine(Dir, b.id + ".bin");
                if (!File.Exists(path)) return false;
                using var br = new BinaryReader(File.OpenRead(path));
                learner.Read(br);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("No se pudo cargar el cerebro " + b.name + ": " + e.Message); return false; }
        }

        /// Olvida todo lo aprendido: pesos nuevos al azar, 0 intentos y sin mapas. Conserva el nombre y el aspecto.
        public static void Reset(BrainRecord b)
        {
            b.attempts = 0; b.maps.Clear();
            Save(b, NewLearner(b));
        }

        public static void Delete(BrainRecord b)
        {
            foreach (var ext in new[] { ".bin", ".json" }) { var p = Path.Combine(Dir, b.id + ext); if (File.Exists(p)) File.Delete(p); }
        }

        /// Guarda solo los datos (nombre, aspecto), sin tocar los pesos.
        public static void SaveMeta(BrainRecord b)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, b.id + ".json"), JsonUtility.ToJson(b, true));
        }

        public static void Rename(BrainRecord b, string name)
        {
            b.name = name; Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, b.id + ".json"), JsonUtility.ToJson(b, true));
        }
    }
}
