// Entrena en un hilo aparte, tan rapido como pueda el equipo, sin esperar a lo que se dibuja.
// Cada poco hace un examen sin azar y guarda una foto del cerebro: con ellas se puede volver a cualquier momento.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace LaboratorioIA.RL
{
    public class Foto { public int ronda, practicas; public float aciertos, caidas, segundos; public Politica pol; }

    /// Como le fue a cada uno en la ultima ronda de practica y a quienes se queda el algoritmo. Solo para ensenarlo: no cambia nada.
    public class Ronda { public int n; public float[] nota; public bool[] llega, elegida; public float media; }

    public class Entrenador : IDisposable
    {
        public const int Examinados = 10, ExamenesSeguidos = 3; public const float Aprobado = 0.9f;
        const int MaxFotos = 160;
        public readonly MapaListo m; public ILearner cerebro;
        readonly List<Foto> fotos = new List<Foto>(); readonly object candado = new object();
        volatile bool parar; readonly ManualResetEventSlim marcha = new ManualResetEventSlim(false); Thread hilo;
        volatile int nRonda, nPracticas, version; volatile bool dominado; volatile Exception fallo;
        int seguidos, proximoExamen, nExamen; readonly float[] ultimos = new float[ExamenesSeguidos]; readonly System.Diagnostics.Stopwatch reloj = new System.Diagnostics.Stopwatch();
        readonly Mundo[] copias; readonly float[][][] obs; readonly int[] paso; readonly bool[] viva; readonly AttemptResult[] res;
        readonly System.Threading.Tasks.ParallelOptions reparto;
        readonly Mundo[] examen; readonly float[][] obsEx = new float[Examinados][]; readonly Mente[] mentes = new Mente[Examinados]; public static int HilosExamen; static System.Threading.Tasks.ParallelOptions repartoEx => new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = HilosExamen > 0 ? HilosExamen : Hilos };
        public readonly int[] visitas;                       // pasos por casilla al practicar

        volatile Ronda ultimaRonda; long notaMs = -1000; public Ronda UltimaRonda => ultimaRonda;
        public int NRonda => nRonda; public int Practicas => nPracticas; public int Version => version;
        volatile int nDecisiones; public int Decisiones => nDecisiones;
        public bool Dominado => dominado; public bool Activo => marcha.IsSet; public Exception Fallo => fallo;
        public double Segundos => reloj.Elapsed.TotalSeconds;
        public int DominadoEn { get; private set; } = -1;

        // ajustes del cubo (elegidos con TallerCheck)
        public static int PEpocas = 5, PLote = 128, PMax = 896; public static float PLr = 2.2e-3f, PEnt = 0.012f;

        /// Hilos para simular copias: un tercio del procesador, entre 1 y 4.
        public static int Hilos = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 3));

        public static ILearner Nuevo(MapaListo m, int semilla)
        {
            switch (m.def.quien)
            {
                case CharacterKind.Cubo:
                    var p = new PpoLearner(semilla, Mundo.Obs, 32) { epochs = PEpocas, minibatch = PLote, entCoef = PEnt, maxPorEpoca = PMax }.Rapido(); p.hilos = 1; p.SetLr(PLr); return p;
                case CharacterKind.Rata: return new QLearner(semilla, o => Mundo.Situacion(o, m), Mundo.Situaciones(m)) { epsDecay = 0.96f, epsMin = 0.04f, gamma = 0.98f };
                case CharacterKind.Persona: return new CemLearner(semilla, Mundo.Obs);
                default: return new GeneticLearner(semilla, Mundo.Obs);
            }
        }

        public Entrenador(Mapa mapa, int semilla) : this(new MapaListo(mapa), semilla) { }
        public Entrenador(MapaListo m, int semilla)
        {
            this.m = m; cerebro = Nuevo(m, semilla); bool suerte = m.zombis.Length > 0 || m.semaforo;   // si el escenario cambia de un intento a otro, cada candidato prueba mas veces
            int n = cerebro.PreferredPopulation * (cerebro is GeneticLearner ? (suerte ? 3 : 2) : cerebro is CemLearner && suerte ? 2 : 1); bool memoria = cerebro is PpoLearner;
            copias = new Mundo[n]; obs = new float[n][][]; paso = new int[n]; viva = new bool[n]; res = new AttemptResult[n];
            for (int i = 0; i < n; i++)
            {
                copias[i] = new Mundo(m, semilla * 31 + i);
                obs[i] = new float[memoria ? m.pasosMax + 2 : 2][]; for (int k = 0; k < obs[i].Length; k++) obs[i][k] = new float[Mundo.Obs];
            }
            examen = new Mundo[Examinados]; for (int i = 0; i < Examinados; i++) { examen[i] = new Mundo(m, 777 + i); obsEx[i] = new float[Mundo.Obs]; mentes[i] = new Mente(m, 5); }
            cerebro.PrepararCopias(n);
            // la rata comparte una sola tabla entre todas las copias: va en un hilo. Los demas, en unos pocos, para no acaparar el equipo
            reparto = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = cerebro is QLearner ? 1 : Hilos };
            visitas = new int[m.w * m.h];
        }

        // ------------------------------------------------------------------ ordenes (hilo de la pantalla)
        public void Arrancar()
        {
            if (dominado) { dominado = false; seguidos = 0; }
            marcha.Set();
            if (hilo != null) return;
            hilo = new Thread(Bucle) { IsBackground = true, Name = "Entrenador", Priority = ThreadPriority.Normal }; hilo.Start();
        }
        public void Pausar() => marcha.Reset();
        /// Para usar Avanzar() a mano, sin hilo (comprobaciones).
        public void MarcarActivo() => marcha.Set();
        public void Dispose() { parar = true; marcha.Set(); hilo?.Join(1500); }

        public Foto Ultima { get { lock (candado) return fotos.Count > 0 ? fotos[fotos.Count - 1] : null; } }
        public void CopiarFotos(List<Foto> destino) { lock (candado) { destino.Clear(); destino.AddRange(fotos); } }

        // ------------------------------------------------------------------ hilo de entrenamiento
        /// Hilos de entrenamiento vivos en este momento (comprobaciones).
        public static int Vivos;
        void Bucle()
        {
            Interlocked.Increment(ref Vivos);
            try
            {
                while (!parar)
                {
                    if (!marcha.IsSet) { reloj.Stop(); marcha.Wait(); continue; }
                    reloj.Start(); Avanzar();
                }
            }
            catch (Exception e) { fallo = e; marcha.Reset(); }
            finally { Interlocked.Decrement(ref Vivos); }
        }

        /// Una ronda de practica y, si toca, un examen. Publico para las comprobaciones sin hilos.
        public void Avanzar()
        {
            if (nRonda == 0 && Ultima == null) Examinar();   // la primera foto es el cerebro vacio
            Practicar();
            if (nRonda >= proximoExamen) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); Examinar(); Tiempos[2] += System.Diagnostics.Stopwatch.GetTimestamp() - t; proximoExamen = nRonda + Math.Max(1, Math.Min(10, nRonda / 10)); }
        }

        /// En que se va el tiempo (comprobaciones): simular, ajustar el cerebro y examinar.
        public readonly long[] Tiempos = new long[3];
        void Practicar()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), t1; int n = copias.Length; bool grupo = cerebro.IsPopulationBased;
            cerebro.BeginAttempt(n, true);
            // parte de las copias empieza en otro punto del camino: asi practica tambien el final sin tener que llegar antes
            for (int i = 0; i < n; i++) { paso[i] = 0; viva[i] = true; copias[i].Reiniciar(obs[i][0], !grupo && i >= n / 2); }
            if (reparto.MaxDegreeOfParallelism > 1) System.Threading.Tasks.Parallel.For(0, n, reparto, i => { while (viva[i] && !parar) Mover(i); });
            else for (int vivas = n; vivas > 0 && !parar;) { vivas = 0; for (int i = 0; i < n; i++) if (viva[i]) { Mover(i); vivas++; } }
            if (parar) return;
            t1 = System.Diagnostics.Stopwatch.GetTimestamp(); Tiempos[0] += t1 - t0; AnotarRonda(n); cerebro.EndAttempt(res); Tiempos[1] += System.Diagnostics.Stopwatch.GetTimestamp() - t1; nRonda++; nPracticas += n; foreach (var r in res) nDecisiones += r.steps;
        }

        /// Mismo reparto que usan los algoritmos: 4 de 16 en el grupo, 9 de 30 en la familia, y por encima de la media en el cubo.
        void AnotarRonda(int n)
        {
            long ms = reloj.ElapsedMilliseconds; if (nRonda > 2 && ms - notaMs < 150) return; notaMs = ms;
            int k = cerebro is GeneticLearner ? 30 : cerebro is CemLearner ? 16 : n, mejores = cerebro is GeneticLearner ? 9 : cerebro is CemLearner ? 4 : 0; var r = new Ronda { n = nRonda + 1, nota = new float[k], llega = new bool[k], elegida = new bool[k] };
            for (int i = 0; i < n; i++) { r.nota[i % k] += (float)(res[i].ret * k / n); r.llega[i % k] |= res[i].success; } foreach (var v in r.nota) r.media += v / k;
            if (mejores > 0) { var o = new int[k]; for (int i = 0; i < k; i++) o[i] = i; Array.Sort(o, (a, b) => r.nota[b].CompareTo(r.nota[a])); for (int i = 0; i < mejores; i++) r.elegida[o[i]] = true; }
            else for (int i = 0; i < k; i++) r.elegida[i] = cerebro is QLearner ? r.llega[i] : r.nota[i] > r.media;
            ultimaRonda = r;
        }

        void Mover(int i)
        {
            bool memoria = obs[i].Length > 2; var c = copias[i];
            int k = paso[i], k2 = memoria ? k + 1 : 1 - k; var a = obs[i][k]; var b = obs[i][k2];
            int cod = cerebro.ActCode(i, a); float r = c.Paso(cod / 3, cod % 3, b);
            cerebro.ObserveCode(i, a, cod, r, b, c.fin, c.agotado); paso[i] = k2;
            visitas[m.IY(c.y) * m.w + m.IX(c.x)]++;
            if (c.fin) { viva[i] = false; res[i] = new AttemptResult { ret = c.retorno, success = c.exito, eliminated = c.eliminado, timeout = c.agotado, steps = c.pasos }; }
        }

        void Examinar()
        {
            // los diez a la vez: cada uno tiene su mundo y su copia del cerebro, asi que da lo mismo que hacerlos en fila (era un tercio del tiempo de entrenar)
            var pol = Politica.De(cerebro); int ok = 0, mal = 0, pasos = 0;
            System.Threading.Tasks.Parallel.For(0, Examinados, repartoEx, i => { var e = examen[i]; var o = obsEx[i]; var me = mentes[i]; me.Usar(pol); e.Reiniciar(o); while (!e.fin && !parar) { int c = me.Decidir(o, 0); e.Paso(c / 3, c % 3, o); } });
            if (parar) return; foreach (var e in examen) { if (e.exito) { ok++; pasos += e.pasos; } if (e.eliminado) mal++; }
            var f = new Foto { ronda = nRonda, practicas = nPracticas, aciertos = ok / (float)Examinados, caidas = mal / (float)Examinados, segundos = ok > 0 ? pasos * Mundo.Decision / ok : 0, pol = pol };
            lock (candado)
            {
                fotos.Add(f);
                if (fotos.Count > MaxFotos) for (int i = fotos.Count / 2; i >= 1; i -= 2) fotos.RemoveAt(i);   // se aclara la primera mitad
            }
            version++; seguidos = f.aciertos >= Aprobado ? seguidos + 1 : 0; ultimos[nExamen++ % ExamenesSeguidos] = f.aciertos;
            // dominado = tres examenes seguidos aprobados y, entre los tres, un fallo como mucho
            if (!dominado && seguidos >= ExamenesSeguidos && ultimos[0] + ultimos[1] + ultimos[2] >= 2.89f) { dominado = true; if (DominadoEn < 0) DominadoEn = nPracticas; marcha.Reset(); }
        }

        /// Examen suelto de cualquier cerebro (por ejemplo, con neuronas apagadas): cuantas veces llega de 10.
        public static int Llega(MapaListo m, Politica p)
        {
            int ok = 0; System.Threading.Tasks.Parallel.For(0, Examinados, repartoEx, i => { var me = new Mente(m, 5); me.Usar(p); var o = new float[Mundo.Obs]; var w = new Mundo(m, 777 + i); w.Reiniciar(o); while (!w.fin) { int c = me.Decidir(o, 0); w.Paso(c / 3, c % 3, o); } if (w.exito) Interlocked.Increment(ref ok); });
            return ok;
        }

        // ------------------------------------------------------------------ guardar y recuperar (con el entrenador en pausa)
        public void Escribir(BinaryWriter b)
        {
            b.Write("TALLER1"); b.Write(nRonda); b.Write(nPracticas); b.Write(DominadoEn); b.Write(dominado); b.Write(reloj.Elapsed.TotalSeconds);
            lock (candado)
            {
                b.Write(fotos.Count);
                foreach (var f in fotos) { b.Write(f.ronda); b.Write(f.practicas); b.Write(f.aciertos); b.Write(f.caidas); b.Write(f.segundos); f.pol.Escribir(b); }
            }
            foreach (var v in visitas) b.Write(v);
        }

        /// Recupera la historia (fotos). El aprendizaje no continua desde ahi: «Entrenar» empieza un cerebro nuevo.
        public static (List<Foto> fotos, int dominadoEn, int[] visitas) Leer(BinaryReader b, MapaListo m)
        {
            if (b.ReadString() != "TALLER1") throw new InvalidDataException("No es un cerebro del Taller");
            b.ReadInt32(); b.ReadInt32(); int d = b.ReadInt32(); b.ReadBoolean(); b.ReadDouble();
            var l = new List<Foto>(); int n = b.ReadInt32();
            for (int i = 0; i < n; i++) l.Add(new Foto { ronda = b.ReadInt32(), practicas = b.ReadInt32(), aciertos = b.ReadSingle(), caidas = b.ReadSingle(), segundos = b.ReadSingle(), pol = Politica.Leer(b) });
            var v = new int[m.w * m.h]; for (int i = 0; i < v.Length; i++) v[i] = b.ReadInt32();
            return (l, d, v);
        }
    }
}
