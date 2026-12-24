// Comprobacion del Taller fuera de Unity: cada reto con cada personaje, desde cero y con limite de tiempo.
// Uso: work/tallercheck.sh retos <segundos> [reto|*] [personaje|*] [semillas]  |  geometria  |  velocidad
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using LaboratorioIA.RL;

static class Program
{
    static int Main(string[] a)
    {
        string E(string n) => Environment.GetEnvironmentVariable(n); var ci = System.Globalization.CultureInfo.InvariantCulture;
        if (E("PEP") != null) Entrenador.PEpocas = int.Parse(E("PEP")); if (E("PLO") != null) Entrenador.PLote = int.Parse(E("PLO")); if (E("PMX") != null) Entrenador.PMax = int.Parse(E("PMX")); if (E("PLR") != null) Entrenador.PLr = float.Parse(E("PLR"), ci); if (E("PEN") != null) Entrenador.PEnt = float.Parse(E("PEN"), ci);
        string modo = a.Length > 0 ? a[0] : "geometria";
        if (modo == "geometria") return Geometria();
        if (modo == "velocidad") return Velocidad();
        if (modo == "perfil") return Perfil();
        if (modo == "propuestas") return Propuestas(a);
        return RetosTodos(a);
    }

    static string E0(string n) => Environment.GetEnvironmentVariable(n);
    static int Geometria()
    {
        int mal = 0; void Ok(bool c, string q) { if (!c) { mal++; Console.WriteLine("FALLO: " + q); } }
        foreach (var r in Retos.Todos) { var m = new MapaListo(r.mapa); Ok(m.HayCamino, r.id + " no tiene camino"); Ok(r.mapa.Copia().Sanear(), r.id + " no pasa Sanear"); Console.WriteLine($"{r.id,-16} camino {m.d0:F1} m, limite {m.pasosMax / 10} s"); }
        // nadie atraviesa paredes ni sale del tablero, con ningun personaje, moviendose al azar
        var rng = new Random(3); var o = new float[Mundo.Obs];
        for (int k = 0; k < 60; k++)
        {
            var mp = Mapa.Laberinto(9 + rng.Next(8), 7 + rng.Next(5), k); mp.quien = (CharacterKind)(k % 4); mp.mapa = k % 2 == 0;
            var ml = new MapaListo(mp); Ok(ml.HayCamino, "laberinto " + k + " sin camino"); var w = new Mundo(ml, k); w.Reiniciar(o, true);
            for (int s = 0; s < 3000; s++)
            {
                if (w.fin) w.Reiniciar(o, true); w.Paso(rng.Next(3), rng.Next(3), o);
                bool dentro = Math.Abs(w.x) <= ml.hw && Math.Abs(w.y) <= ml.hh && !ml.solido[ml.IY(w.y) * ml.w + ml.IX(w.x)];
                if (!dentro) { Ok(false, $"atraviesa una pared en el laberinto {k}"); break; }
                if (o.Any(v => float.IsNaN(v) || Math.Abs(v) > 1.6f)) { Ok(false, "observacion fuera de rango: " + string.Join(" ", o)); break; }
                int st = Mundo.Situacion(o, ml); if (st < 0 || st >= Mundo.Situaciones(ml)) { Ok(false, "situacion fuera de la tabla"); break; }
            }
        }
        var t = Mapa.Vacio(); Ok(t.Poner(3, 3, '#') && t.Celda(3, 3) == '#', "poner pared"); Ok(!t.Poner(t.metaX, t.metaY, '#'), "no se tapa la meta");
        for (int y = 0; y < t.alto; y++) t.Poner(6, y, '#'); Ok(!new MapaListo(t).HayCamino, "detecta que no hay camino");
        t.Redimensionar(6, 5); Ok(t.Sanear() && t.celdas.Length == 30, "redimensionar");
        // codigos para compartir: ida y vuelta exacta, y ningun texto roto o malintencionado da un mapa invalido
        for (int k = 0; k < 400; k++)
        {
            var mp = k < Retos.Todos.Count ? Retos.Todos[k].mapa.Copia() : Mapa.Laberinto(7 + rng.Next(12), 5 + rng.Next(8), k); if (k >= Retos.Todos.Count) { mp.quien = (CharacterKind)(k % 4); mp.mapa = k % 3 == 0; mp.olfato = k % 5 != 0; mp.acercarse = k % 21 / 20f; mp.nombre = "Señal nº " + k; for (int i = 0; i < 9; i++) mp.Poner(rng.Next(mp.ancho), rng.Next(mp.alto), ".~ozZS"[rng.Next(6)]); }
            string cod = Codigo.De(mp); var v = Codigo.Leer("mira: " + cod + " ¿llegas?"); Ok(v != null && v.celdas == mp.celdas && v.ancho == mp.ancho && v.alto == mp.alto && v.inicioX == mp.inicioX && v.inicioY == mp.inicioY && v.metaX == mp.metaX && v.metaY == mp.metaY && v.quien == mp.quien && v.olfato == mp.olfato && v.mapa == mp.mapa && Math.Abs(v.acercarse - mp.acercarse) < .006f && v.nombre == mp.nombre, "codigo de " + mp.nombre);
            for (int j = 0; j < 50; j++) { var ch = cod.ToCharArray(); for (int z = 0; z <= rng.Next(3); z++) ch[5 + rng.Next(ch.Length - 5)] = "ABCxyz019-_ <"[rng.Next(13)]; var r = Codigo.Leer(new string(ch, 0, rng.Next(4) == 0 ? rng.Next(ch.Length) : ch.Length)); if (r != null) { Ok(r.Sanear() && r.celdas.Length == r.ancho * r.alto && r.id == "" && r.celdas.All(c => ".#~ozZS".IndexOf(c) >= 0) && r.nombre.Length <= 40, "codigo roto aceptado mal"); new MapaListo(r); } }
        }
        { var ma = Mapa.Vacio(); ma.nombre = "<size=900>../../x</size>\n" + new string('ñ', 90); var v = Codigo.Leer(Codigo.De(ma)); Ok(v != null && !v.nombre.Contains("<") && v.nombre.Length <= 40, "nombre malintencionado"); Ok(Codigo.Leer(null) == null && Codigo.Leer("hola LAB1-") == null, "texto sin codigo"); Console.WriteLine("codigo de ejemplo: " + Codigo.De(Retos.Todos[1].mapa)); }
        // apagar una neurona es lo mismo que calcular la red con esa neurona a cero; arrancar una pagina solo borra esa pagina
        foreach (var k in new[] { CharacterKind.Cubo, CharacterKind.Persona, CharacterKind.Coche })
        {
            var mp = Mapa.Vacio(); mp.quien = k; var e = new Entrenador(mp, 5); var p = Politica.De(e.cerebro); Ok(p.Sin(new int[0]) == p, "sin quitar nada es el mismo cerebro"); var red = new Mlp(p.capas, new Random(0)); red.Load(p.pesos);
            for (int n = 0; n < p.Piezas; n++)
            {
                var rota = new Mlp(p.capas, new Random(0)); rota.Load(p.Sin(new[] { n }).pesos); var x = Enumerable.Range(0, Mundo.Obs).Select(_ => (float)rng.NextDouble() * 2 - 1).ToArray(); var h = x; int q = n;
                for (int l = 0; l < p.capas.Length - 1; l++)
                {
                    var y = new float[p.capas[l + 1]]; for (int s2 = 0; s2 < y.Length; s2++) { double t2 = red.B[l][s2]; for (int i = 0; i < h.Length; i++) t2 += red.W[l][s2 * h.Length + i] * h[i]; y[s2] = l == p.capas.Length - 2 ? (float)t2 : (float)Math.Tanh(t2); }
                    if (l < p.capas.Length - 2) { if (q >= 0 && q < y.Length) y[q] = 0; q -= y.Length; } h = y;
                }
                var z = rota.ForwardInto(x, rota.NewActs()); Ok(z.Zip(h, (u, v) => Math.Abs(u - v)).Max() < 1e-4f, $"apagar la neurona {n} de {k}");
            }
        }
        { var mp = Mapa.Vacio(); mp.quien = CharacterKind.Rata; var e = new Entrenador(mp, 5); e.MarcarActivo(); for (int i = 0; i < 6; i++) e.Avanzar(); var p = Politica.De(e.cerebro); int u = Array.FindIndex(p.tabla, v => v != 255); var r = p.Sin(new[] { u }); Ok(u >= 0 && r.tabla[u] == 255 && p.tabla[u] != 255 && r.tabla.Where((v, i) => i != u).SequenceEqual(p.tabla.Where((v, i) => i != u)), "arrancar un apunte"); }
        Console.WriteLine(mal == 0 ? "GEOMETRIA: OK" : $"GEOMETRIA: {mal} fallos"); return mal;
    }

    /// Cada reto propone un cambio: se comparan las practicas con y sin el (cubo, dos semillas) y lo que hace al final.
    static int Propuestas(string[] a)
    {
        double lim = a.Length > 1 ? double.Parse(a[1]) : 12; Entrenador.Hilos = 1; var lista = a.Length > 2 ? Retos.Todos.Where(x => a[2].Split(',').Contains(x.id)).ToList() : Retos.Todos; var sal = new string[lista.Count * 4];
        Parallel.For(0, sal.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
        {
            var r = lista[i / 4]; bool cambio = i % 4 >= 2; var mp = r.mapa.Copia(); if (cambio) r.cambio(mp); var e = new Entrenador(mp, 11 + i % 2 * 100); e.MarcarActivo(); var sw = Stopwatch.StartNew(); while (!e.Dominado && sw.Elapsed.TotalSeconds < lim) e.Avanzar();
            var mn = new Mente(e.m, 1); mn.Usar(e.Ultima.pol); int ok = 0, mal = 0, q = 0; double t = 0; var o = new float[Mundo.Obs]; for (int j = 0; j < 40; j++) { var w = new Mundo(e.m, 5000 + j); w.Reiniciar(o); while (!w.fin) { int c = mn.Decidir(o, 0); w.Paso(c / 3, c % 3, o); } if (w.exito) ok++; if (w.eliminado) mal++; q += w.quesos; t += w.t; }
            sal[i] = $"{r.id,-15} {(cambio ? r.prueba : "de serie"),-40} {(e.Dominado ? "domina" : "NO    ")} {e.Practicas,5} practicas  llega {ok}/40  pierde {mal}/40  quesos {q / 40f:F1}  {t / 40:F0} s";
        });
        foreach (var l in sal) Console.WriteLine(l); return 0;
    }

    /// Coste de cada paso en tiempo de procesador (no depende de lo ocupado que este el equipo).
    static int Perfil()
    {
        void Medir(string n, Action<Mapa> f, int N = 60000)
        {
            var mp = Retos.Por("pasillos").mapa.Copia(); f(mp); var ml = new MapaListo(mp); var w = new Mundo(ml, 1); var o = new float[Mundo.Obs]; w.Reiniciar(o); var r = new Random(1);
            for (int i = 0; i < 3000; i++) { if (w.fin) w.Reiniciar(o); w.Paso(r.Next(3), r.Next(3), o); }
            var p = Process.GetCurrentProcess(); var t0 = p.TotalProcessorTime; for (int i = 0; i < N; i++) { if (w.fin) w.Reiniciar(o); w.Paso(r.Next(3), r.Next(3), o); if (mp.quien == CharacterKind.Rata) Mundo.Situacion(o, ml); }
            p.Refresh(); Console.WriteLine($"{n,-22} {(p.TotalProcessorTime - t0).TotalMilliseconds * 1000 / N,6:F2} us/paso");
        }
        Medir("todo", m => { }); Medir("sin ojos", m => m.ojos = false); Medir("sin nada", m => { m.ojos = m.olfato = m.brujula = false; }); Medir("rata", m => m.quien = CharacterKind.Rata);
        foreach (var k in new[] { CharacterKind.Cubo, CharacterKind.Persona })
        {
            var mp = Retos.Por("pasillos").mapa.Copia(); mp.quien = k; Entrenador.Hilos = 1; var e = new Entrenador(mp, 1); e.MarcarActivo(); e.Avanzar(); var p = Process.GetCurrentProcess(); var t0 = p.TotalProcessorTime; int d0 = e.Decisiones; for (int i = 0; i < 4; i++) e.Avanzar();
            p.Refresh(); double ms = (p.TotalProcessorTime - t0).TotalMilliseconds; Console.WriteLine($"{k,-10} {ms / 4,7:F0} ms/ronda  {(e.Decisiones - d0) / 4,6} decisiones/ronda  {ms * 1000 / (e.Decisiones - d0),6:F1} us/decision" + (e.cerebro is PpoLearner q ? $"  aprender {q.LastUpdateMs:F0} ms" : ""));
        }
        return 0;
    }

    static int Velocidad()
    {
        foreach (CharacterKind k in Enum.GetValues(typeof(CharacterKind)))
        {
            var mp = Retos.Por("pasillos").mapa.Copia(); mp.quien = k; var e = new Entrenador(mp, 1); for (int i = 0; i < 3; i++) e.Avanzar();
            long g0 = GC.GetTotalAllocatedBytes(); int p0 = e.Practicas, r0 = e.NRonda; var sw = Stopwatch.StartNew(); while (sw.Elapsed.TotalSeconds < 3) e.Avanzar();
            double s = sw.Elapsed.TotalSeconds; Console.WriteLine($"{k,-8} {(e.Practicas - p0) / s,8:F0} practicas/s  {(e.NRonda - r0) / s,7:F1} rondas/s  {(GC.GetTotalAllocatedBytes() - g0) / s / 1e6,7:F1} MB/s de basura");
        }
        return 0;
    }

    static int RetosTodos(string[] a)
    {
        double lim = a.Length > 1 ? double.Parse(a[1]) : 20; string qr = a.Length > 2 ? a[2] : "*", qk = a.Length > 3 ? a[3] : "*"; int sem = a.Length > 4 ? int.Parse(a[4]) : 1;
        Entrenador.Hilos = 1; var tareas = new List<(Reto r, CharacterKind k, int s)>();
        foreach (var r in Retos.Todos) if (qr == "*" || qr.Split(',').Contains(r.id)) foreach (CharacterKind k in Enum.GetValues(typeof(CharacterKind))) if (qk == "*" || qk.Split(',').Contains(k.ToString())) for (int s = 1; s <= sem; s++) tareas.Add((r, k, s));
        var sal = new string[tareas.Count]; int bien = 0;
        Parallel.For(0, tareas.Count, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(E0("HILOS") ?? "5") }, i =>
        {
            var (r, k, s) = tareas[i]; var mp = r.mapa.Copia(); mp.quien = k; var e = new Entrenador(mp, s * 101); e.MarcarActivo();
            var sw = Stopwatch.StartNew(); while (!e.Dominado && sw.Elapsed.TotalSeconds < lim) e.Avanzar();
            double seg = sw.Elapsed.TotalSeconds; if (e.Dominado) System.Threading.Interlocked.Increment(ref bien);
            // examen final con 60 inicios que nunca ha visto
            var mn = new Mente(e.m, 1); mn.Usar(e.Ultima.pol); int ok = 0, q = 0; var o = new float[Mundo.Obs];
            for (int j = 0; j < 60; j++) { var w = new Mundo(e.m, 90000 + j); w.Reiniciar(o); while (!w.fin) { int c = mn.Decidir(o, 0); w.Paso(c / 3, c % 3, o); } if (w.exito) ok++; q += w.quesos; }
            sal[i] = $"{(e.Dominado ? "  ok " : "  NO ")} {r.id,-15} {k,-8} s{s} {seg,5:F1} s  ronda {e.NRonda,5}  practicas {e.Practicas,7}  examen nuevo {ok}/60" + (e.m.quesos.Count > 0 ? $"  quesos {q / 60f:F1}" : "");
        });
        foreach (var l in sal) Console.WriteLine(l); Console.WriteLine($"DOMINADOS {bien}/{tareas.Count}"); return tareas.Count - bien;
    }
}
