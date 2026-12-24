// Obstaculos editados con el editor de escenario, guardados por escena (episodio) en <datos>/escenarios.json.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static class MapEdits
    {
        [Serializable] class Entry { public string id; public float[] boxes; }
        [Serializable] class Data { public List<Entry> items = new List<Entry>(); }

        static string FilePath => Path.Combine(Store.Root, "escenarios.json");

        static Data Load()
        {
            try { if (File.Exists(FilePath)) return JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)) ?? new Data(); }
            catch (Exception e) { Debug.LogWarning("No se pudo leer escenarios.json: " + e.Message); }
            return new Data();
        }

        /// Obstaculos editados de una escena, o null si usa el mapa original.
        public static float[] Get(string id)
        {
            foreach (var e in Load().items) if (e.id == id && e.boxes != null) return (float[])e.boxes.Clone();
            return null;
        }

        /// boxes = null vuelve al mapa original.
        public static void Set(string id, float[] boxes)
        {
            var d = Load();
            d.items.RemoveAll(e => e.id == id);
            if (boxes != null) d.items.Add(new Entry { id = id, boxes = (float[])boxes.Clone() });
            Directory.CreateDirectory(Store.Root);
            File.WriteAllText(FilePath, JsonUtility.ToJson(d, true));
        }

        public static bool Same(float[] a, float[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-4f) return false;
            return true;
        }
    }
}
