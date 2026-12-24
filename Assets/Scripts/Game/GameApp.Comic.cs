// El tebeo: paginas de comic a pantalla completa que explican una leccion, un personaje o como funciona todo.
using System;
using System.Collections.Generic;
using System.Linq;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        /// Muchas capturas en una sola ejecucion: -screen fotos -lista "menu;vinetas:como@2" -fotos carpeta (ver work/fotos.ps1).
        System.Collections.IEnumerator Fotos()
        {
            var ar = Environment.GetCommandLineArgs(); string Arg(string n) { int i = Array.IndexOf(ar, n); return i >= 0 && i + 1 < ar.Length ? ar[i + 1] : ""; } string dir = Arg("-fotos"); int k = 0; yield return new WaitForSeconds(.6f);
            foreach (var x in Arg("-lista").Split(';'))
            {
                var q = x.Split('@'); float s = q.Length > 1 ? float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture) : 1.2f; ShowMenu(); if (q[0] != "menu") AutoNavigate(q[0]); float t = 0; while (t < s) { t += Time.unscaledDeltaTime; quieto = 0; yield return null; }
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"{++k:00}-{q[0].Replace(':', '_')}.png")); yield return null; yield return null; yield return null;
            }
            yield return new WaitForSeconds(.4f); Application.Quit();
        }

        /// Mide a los personajes en los retos de verdad, con el mismo entrenador que la pantalla (-screen medir:quien | medir:cambios, con -datadir).
        /// Escribe MEDIDA reto|quien|variante|semilla|domina|practicas|segundos|ultimo examen. Corre dos a la vez y corta cada una por practicas, no por prisa del equipo.
        System.Collections.IEnumerator Medir(string que)
        {
            var l = new List<(Reto r, CharacterKind k, bool cambio, int s)>(); var ks = new[] { CharacterKind.Cubo, CharacterKind.Rata, CharacterKind.Persona, CharacterKind.Coche };
            if (que == "primera") { Primera(); yield break; } if (que == "sentidos") { VariarSentidos(); yield break; } if (que == "partes") { Partes(); yield break; } foreach (var r in Retos.Todos) if (que.StartsWith("cambios")) for (int s = que == "cambios2" ? 3 : que == "cambios3" ? 6 : 0, f = s + 3; s < f; s++) { l.Add((r, r.mapa.quien, false, 11 + s * 97)); l.Add((r, r.mapa.quien, true, 11 + s * 97)); } else for (int s = 0; s < 4; s++) foreach (var k in ks) l.Add((r, k, false, 23 + s * 71));
            int i = -1; var tareas = Enumerable.Range(0, 2).Select(_ => System.Threading.Tasks.Task.Run(() =>
            {
                for (int j; (j = System.Threading.Interlocked.Increment(ref i)) < l.Count;)
                {
                    var (r, k, c, s) = l[j]; var m = r.mapa.Copia(); m.quien = k; if (c) r.cambio(m); using var e = new Entrenador(m, s); e.MarcarActivo(); var w = System.Diagnostics.Stopwatch.StartNew(); while (!e.Dominado && e.Practicas < 12000 && w.Elapsed.TotalSeconds < 14) e.Avanzar();
                    Debug.Log($"MEDIDA {r.id}|{m.quien}|{(c ? r.prueba : "de serie")}|{s}|{(e.Dominado ? "si" : "no")}|{e.Practicas}|{w.Elapsed.TotalSeconds:0.0}|{e.Ultima.aciertos * 10:0}");
                }
            })).ToArray();
            while (!tareas.All(t => t.IsCompleted)) yield return null; Debug.Log("MEDIDA FIN " + string.Join(" ", tareas.Where(t => t.Exception != null).Select(t => t.Exception.InnerException.ToString()))); Application.Quit();
        }

        /// La primera leccion en tapetes de varios tamaños (-screen medir:primera): el experimento tiene que ensenar lo mismo casi siempre.
        void Primera()
        {
            var l = new List<(string n, int w, int h, int ax, int ay, int bx, int by, bool ojos)>(); foreach (var o in new[] { true, false }) { l.Add(("actual", 10, 8, 1, 6, 8, 1, o)); l.Add(("12x8", 12, 8, 1, 6, 10, 1, o)); l.Add(("14x9", 14, 9, 1, 7, 12, 1, o)); l.Add(("16x10", 16, 10, 1, 8, 14, 1, o)); }
            int i = -1; for (int hilo = 0; hilo < 2; hilo++) System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    for (int j; (j = System.Threading.Interlocked.Increment(ref i)) < l.Count;)
                    {
                        var v = l[j]; var a = new List<int>(); var b = new List<int>(); double seg = 0;
                        for (int s = 0; s < 16; s++) foreach (bool c in new[] { false, true })
                        {
                            var g = Enumerable.Range(0, v.h).Select(y => new string(Enumerable.Range(0, v.w).Select(x => x == v.ax && y == v.ay ? 'A' : x == v.bx && y == v.by ? 'B' : '.').ToArray())).ToArray(); var m = Mapa.DeTexto("x", g); var o = Retos.Todos[0].mapa; m.brujula = o.brujula; m.ojos = v.ojos && o.ojos; m.olfato = o.olfato; m.quien = o.quien; if (c) m.acercarse = 0;
                            using var e = new Entrenador(m, 7 + s * 53); e.MarcarActivo(); var w = System.Diagnostics.Stopwatch.StartNew(); while (!e.Dominado && e.Practicas < 6000 && w.Elapsed.TotalSeconds < 5) e.Avanzar(); (c ? b : a).Add(e.Dominado ? e.Practicas : 99999); if (c) seg = Math.Max(seg, w.Elapsed.TotalSeconds);
                        }
                        var q = a.Zip(b, (x, y) => y / (float)x).ToList(); Debug.Log($"PRIMERA {v.n} {(v.ojos ? "con ojos" : "solo brujula")}: antes {a.OrderBy(x => x).ElementAt(8)}, despues {b.OrderBy(x => x).ElementAt(8)}; tarda mas (>1,6) en {q.Count(x => x > 1.6f)} de 16; veces {string.Join(" ", q.OrderBy(x => x).Select(x => x > 90 ? "NO" : x.ToString("0.0")))}; lo mas lento {seg:0.0} s");
                    }
                }
                catch (Exception e) { Debug.Log("PRIMERA " + e); }
            });
        }

        /// En que se va el tiempo de cada forma de aprender (-screen medir:partes).
        void Partes()
        {
            // el entrenamiento es determinista: el mismo trabajo, con el examen en fila y repartido, alternando para que la carga del equipo afecte igual a los dos
            foreach (var r in new[] { Retos.Todos[2], Retos.Todos[5], Retos.Todos[7] }) foreach (var (k, total) in new[] { (CharacterKind.Cubo, 320), (CharacterKind.Rata, 240), (CharacterKind.Persona, 480), (CharacterKind.Coche, 900) })
            {
                var ms = new[] { new List<double>(), new List<double>() }; var ex = new double[2];
                for (int v = 0; v < 12; v++)
                {
                    Entrenador.HilosExamen = v % 2 == 0 ? 1 : 0; var m = r.mapa.Copia(); m.quien = k; using var e = new Entrenador(m, 9); e.MarcarActivo(); var w = System.Diagnostics.Stopwatch.StartNew(); while (e.Practicas < total) e.Avanzar();
                    if (v > 1) { ms[v % 2].Add(w.Elapsed.TotalMilliseconds); ex[v % 2] += e.Tiempos[2] * 200.0 / System.Diagnostics.Stopwatch.Frequency; }
                }
                Entrenador.HilosExamen = 0; double M(List<double> l) => l.OrderBy(x => x).ElementAt(l.Count / 2); Debug.Log($"PARTES {r.id} {k} {total} practicas: en fila {M(ms[0]):0} ms (examen {ex[0]:0}), repartido {M(ms[1]):0} ms (examen {ex[1]:0}), x{M(ms[0]) / M(ms[1]):0.00}");
            }
            Application.Quit();
        }

        /// El muro con cada combinacion de sentidos (-screen medir:sentidos): para elegir un experimento que de verdad ensene algo.
        void VariarSentidos()
        {
            var r = Retos.Todos[1]; var l = new List<(string n, Action<Mapa> f)> { ("todo", m => { }), ("solo brujula", m => m.ojos = m.olfato = false), ("solo ojos", m => m.brujula = m.olfato = false), ("solo olfato", m => m.brujula = m.ojos = false), ("sin brujula", m => m.brujula = false), ("nada", m => m.brujula = m.ojos = m.olfato = false), ("sin acercarse", m => m.acercarse = 0) };
            System.Threading.Tasks.Task.Run(() => { try { foreach (var (n, f) in l) for (int s = 0; s < 4; s++) { var m = r.mapa.Copia(); f(m); using var e = new Entrenador(m, 5 + s * 31); e.MarcarActivo(); var w = System.Diagnostics.Stopwatch.StartNew(); while (!e.Dominado && e.Practicas < 8000 && w.Elapsed.TotalSeconds < 6) e.Avanzar(); Debug.Log($"MEDIDA {r.id}|{m.quien}|{n}|{s}|{(e.Dominado ? "si" : "no")}|{e.Practicas}|{w.Elapsed.TotalSeconds:0.0}|{e.Ultima.aciertos * 10:0}"); } } catch (Exception x) { Debug.LogException(x); } System.Diagnostics.Process.GetCurrentProcess().Kill(); });
        }

        /// Practicas por segundo segun las imagenes por segundo que se dibujan (-screen medir:ritmo), alternando para que la carga del equipo afecte igual a todas.
        int fpsPrueba;
        System.Collections.IEnumerator MedirRitmo()
        {
            var suma = new Dictionary<int, (int n, float s, int im)>(); yield return new WaitForSeconds(1.5f);
            foreach (int fps in new[] { 60, 30, 20, 60, 30, 20, 60, 30, 20 })
            {
                fpsPrueba = fps; AbrirTaller(Retos.Todos[2].mapa.Copia(), Retos.Todos[2], true); AlternarEntreno(); yield return new WaitForSeconds(.4f); int a = tEnt.Decisiones, im = Time.frameCount; float t = Time.realtimeSinceStartup; yield return new WaitForSeconds(2.6f);
                float d = Time.realtimeSinceStartup - t; var x = suma.TryGetValue(fps, out var y) ? y : (0, 0f, 0); suma[fps] = (x.Item1 + tEnt.Decisiones - a, x.Item2 + d, x.Item3 + Time.frameCount - im);
            }
            foreach (var k in suma) Debug.Log($"RITMO pide {k.Key} fps: salen {k.Value.im / k.Value.s:0}, {k.Value.n / k.Value.s:0} decisiones por segundo"); Application.Quit();
        }

        /// Cerrar el programa despues de entrenar en el taller o en la arena (-screen medir:salida|medir:salida-arena): el proceso no puede quedarse vivo.
        System.Collections.IEnumerator MedirSalida(bool enArena)
        {
            var w = new WaitForSeconds(1.5f); yield return w; if (enArena) { ShowScenes("versus"); yield return w; GPulsa("Empezar"); yield return w; GPulsa("Entrenar"); yield return w; GPulsa("Parar"); GPulsa("Un intento"); yield return w; ShowMenu(); } else { AbrirTaller(Retos.Todos[7].mapa.Copia(), Retos.Todos[7], true); AlternarEntreno(); }
            yield return w; Debug.Log("SALIDA pedida"); Application.Quit();
        }

        /// Cuanta memoria ocupa cada parte del programa (-screen medir:memoria): escribe una linea por pantalla en Player.log.
        System.Collections.IEnumerator MedirMemoria()
        {
            var q = new[] { "System Used Memory", "Total Used Memory", "Total Reserved Memory", "GC Used Memory", "GC Reserved Memory", "Gfx Used Memory", "Gfx Reserved Memory", "Audio Used Memory", "Texture Memory", "Mesh Memory", "Render Textures Bytes", "Used Buffers Bytes" };
            var rec = q.Select(n => Unity.Profiling.ProfilerRecorder.StartNew(n.EndsWith("Bytes") ? Unity.Profiling.ProfilerCategory.Render : Unity.Profiling.ProfilerCategory.Memory, n)).ToArray();
            void Di(string donde) => Debug.Log($"MEMORIA {donde}: " + string.Join(", ", q.Select((n, i) => (n, i)).Where(x => rec[x.i].Valid && rec[x.i].LastValue > 0).Select(x => $"{x.n.Replace(" Memory", "").Replace(" Bytes", "")} {rec[x.i].LastValue / 1048576f:0}")) + $", texturas dibujo {Resources.FindObjectsOfTypeAll<RenderTexture>().Sum(t => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t)) / 1048576f:0} ({string.Join(" ", Resources.FindObjectsOfTypeAll<RenderTexture>().Where(t => t.width > 512).Select(t => $"{t.name}:{t.width}x{t.height}x{t.antiAliasing}"))}), texturas {Resources.FindObjectsOfTypeAll<Texture2D>().Length}, mallas {Resources.FindObjectsOfTypeAll<Mesh>().Length}");
            var w = new WaitForSeconds(2); yield return w; Di("inicio"); AbrirLeccion(Retos.Todos[1]); yield return w; Di("historieta"); CloseModal(); yield return w; Di("taller"); AlternarEntreno(); yield return new WaitForSeconds(6); Di("entrenando"); VerDentro(2); yield return w; Di("su cerebro"); ShowMenu(); yield return w; Di("inicio otra vez"); Application.Quit();
        }

        /// Laminas con todas las vinetas, para revisar el dibujo (-screen vinetas:como|quien|lecciones|lecciones2|piezas).
        void LaminaVinetas(string cual)
        {
            ClearScreen(); var r = Ui.El("tl", screenLayer); r.style.flexDirection = FlexDirection.Row; r.style.flexWrap = Wrap.Wrap; r.style.backgroundColor = Tinta.Papel; r.style.paddingLeft = r.style.paddingTop = 8;
            var ids = Retos.Todos.Select(x => x.id).ToList(); IEnumerable<Escena> l = cual == "como" ? Historietas.ComoFunciona : cual == "quien" ? new[] { CharacterKind.Cubo, CharacterKind.Rata, CharacterKind.Persona, CharacterKind.Coche }.SelectMany(k => Historietas.DeQuien(k))
                : cual == "lecciones" ? ids.Take(4).SelectMany(i => Historietas.Lecciones[i]) : cual == "lecciones2" ? ids.Skip(4).SelectMany(i => Historietas.Lecciones[i]) : new[] { '#', '~', 'o', 'S', 'z', 'A', 'B', 'x' }.Select(Historietas.Pieza);
            int n = l.Count(), col = n > 8 ? 4 : n > 4 ? 4 : 2, i = 0; float w = 1584f / col - 8, h = n > 8 ? 286 : n > 4 ? 290 : 430; foreach (var e in l) { var v = new Vineta(e, i++, false); v.style.width = w; v.style.height = h; v.style.marginRight = v.style.marginBottom = 8; r.Add(v); }
        }
    }
}
