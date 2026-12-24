// Guardado de los escenarios del Taller: un JSON legible por escenario y, al lado, la historia de su cerebro.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static class TallerStore
    {
        static string Dir { get { var d = Path.Combine(Store.Root, "taller"); Directory.CreateDirectory(d); return d; } }
        static string Json(string id) => Path.Combine(Dir, id + ".json");
        static string Cerebro(string id) => Path.Combine(Dir, id + ".cerebro");

        static void Escribe(string ruta, Action<string> como)
        {   // primero en un temporal: si se corta a medias, el fichero bueno sigue intacto
            var tmp = ruta + ".tmp"; como(tmp); if (File.Exists(ruta)) File.Replace(tmp, ruta, null); else File.Move(tmp, ruta);
        }

        public static string NuevoId() => "esc-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + UnityEngine.Random.Range(100, 999);

        /// ent nulo = se guarda solo el dibujo y se borra la historia si ya no corresponde.
        public static void Guardar(Mapa m, Entrenador ent, bool conservarHistoria)
        {
            m.guardado = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"); Escribe(Json(m.id), t => File.WriteAllText(t, JsonUtility.ToJson(m, true)));
            if (ent != null && ent.Practicas > 0) Escribe(Cerebro(m.id), t => { using var b = new BinaryWriter(File.Create(t)); ent.Escribir(b); });
            else if (!conservarHistoria && File.Exists(Cerebro(m.id))) File.Delete(Cerebro(m.id));
        }

        public static List<Mapa> Listar()
        {
            var l = new List<Mapa>();
            foreach (var f in Directory.GetFiles(Dir, "esc-*.json"))
                try { var m = JsonUtility.FromJson<Mapa>(File.ReadAllText(f)); if (m != null && m.Sanear()) { m.id = Path.GetFileNameWithoutExtension(f); l.Add(m); } } catch (Exception e) { Debug.LogWarning($"No se puede leer {f}: {e.Message}"); }
            return l.OrderByDescending(m => m.guardado, StringComparer.Ordinal).ToList();
        }
        public static void Borrar(string id) { foreach (var f in new[] { Json(id), Cerebro(id) }) if (File.Exists(f)) File.Delete(f); }

        public static (List<Foto> fotos, int dominadoEn, int[] visitas)? Historia(string id, MapaListo m)
        {
            if (!File.Exists(Cerebro(id))) return null;
            try { using var b = new BinaryReader(File.OpenRead(Cerebro(id))); var h = Entrenador.Leer(b, m); return h.fotos.Count > 1 ? h : ((List<Foto>, int, int[])?)null; }
            catch (Exception e) { Debug.LogWarning("Historia ilegible: " + e.Message); return null; }
        }

        // ---- retos superados
        [Serializable] class Marca { public string id; public int practicas; }
        [Serializable] class Marcas { public List<Marca> lista = new List<Marca>(); }
        static Marcas marcas; static string marcasDe;
        static Marcas Leidas()
        {
            var f = Path.Combine(Dir, "retos.json"); if (marcas != null && marcasDe == f) return marcas; marcasDe = f;
            try { marcas = File.Exists(f) ? JsonUtility.FromJson<Marcas>(File.ReadAllText(f)) : null; } catch { } return marcas ??= new Marcas();
        }
        public static int MarcaDe(string reto) => Leidas().lista.FirstOrDefault(m => m.id == reto)?.practicas ?? -1;
        public static bool Terminada(string reto) => MarcaDe("fin:" + reto) > 0;
        public static void Terminar(string reto) => PonerMarca("fin:" + reto, 1);
        /// Devuelve true si es la primera vez o mejora la marca.
        public static bool PonerMarca(string reto, int practicas)
        {
            var l = Leidas().lista; var m = l.FirstOrDefault(x => x.id == reto); if (m != null && m.practicas <= practicas) return false;
            if (m == null) l.Add(m = new Marca { id = reto }); m.practicas = practicas; Escribe(Path.Combine(Dir, "retos.json"), t => File.WriteAllText(t, JsonUtility.ToJson(marcas))); return true;
        }
    }
}
