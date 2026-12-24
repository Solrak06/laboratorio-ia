// Foto de lo que sabe un cerebro en un momento concreto. Es inmutable; cada consumidor usa su propia Mente.
using System;
using System.Collections.Generic;
using System.IO;

namespace LaboratorioIA.RL
{
    public class Politica
    {
        public readonly int[] capas; public readonly float[] pesos;   // red neuronal
        public readonly byte[] tabla;                                  // tabla de la rata: mejor accion por situacion (255 = no la conoce)
        public readonly float exploracion;                             // azar que usaba al practicar
        Politica(int[] c, float[] p, byte[] t, float e) { capas = c; pesos = p; tabla = t; exploracion = e; }

        public static Politica De(ILearner l)
        {
            switch (l)
            {
                case PpoLearner p: return new Politica(p.actor.sizes, p.actor.Flatten(), null, 1f);
                case QLearner q:
                    var t = new byte[q.stateCount];
                    for (int s = 0; s < t.Length; s++)
                    {
                        int b = 0; bool visto = q.Q[s * 9] != 0;
                        for (int k = 1; k < 9; k++) { if (q.Q[s * 9 + k] != 0) visto = true; if (q.Q[s * 9 + k] > q.Q[s * 9 + b]) b = k; }
                        t[s] = visto ? (byte)b : (byte)255;
                    }
                    return new Politica(null, null, t, q.epsilon);
                case PopulationLearner g: return new Politica(g.Sizes, g.ChampionParams(), null, 0.15f);
            }
            throw new ArgumentException("Cerebro desconocido");
        }

        /// Cuantas piezas tiene: neuronas (red) o situaciones (cuaderno de la rata).
        public int Piezas { get { if (tabla != null) return tabla.Length; int n = 0; for (int l = 1; l < capas.Length - 1; l++) n += capas[l]; return n; } }

        /// El mismo cerebro sin algunas piezas: neuronas apagadas (nada sale de ellas) o paginas arrancadas. Para ver que hacia cada parte.
        public Politica Sin(ICollection<int> quitadas)
        {
            if (quitadas == null || quitadas.Count == 0) return this;
            if (tabla != null) { var t = (byte[])tabla.Clone(); foreach (int i in quitadas) if (i >= 0 && i < t.Length) t[i] = 255; return new Politica(null, null, t, exploracion); }
            var p = (float[])pesos.Clone(); int primera = 0, k = 0;   // k: donde empiezan los pesos que salen de la capa l
            for (int l = 1; l < capas.Length - 1; l++)
            {
                k += capas[l - 1] * capas[l] + capas[l];
                foreach (int q in quitadas) { int i = q - primera; if (i >= 0 && i < capas[l]) for (int s = 0; s < capas[l + 1]; s++) p[k + s * capas[l] + i] = 0; }
                primera += capas[l];
            }
            return new Politica(capas, p, null, exploracion);
        }

        public void Escribir(BinaryWriter b)
        {
            b.Write(tabla != null); b.Write(exploracion);
            if (tabla != null) { b.Write(tabla.Length); b.Write(tabla); return; }
            b.Write(capas.Length); foreach (var c in capas) b.Write(c); b.Write(pesos.Length); foreach (var p in pesos) b.Write(p);
        }
        public static Politica Leer(BinaryReader b)
        {
            bool t = b.ReadBoolean(); float e = b.ReadSingle();
            if (t) return new Politica(null, null, b.ReadBytes(b.ReadInt32()), e);
            var c = new int[b.ReadInt32()]; for (int i = 0; i < c.Length; i++) c[i] = b.ReadInt32();
            var p = new float[b.ReadInt32()]; for (int i = 0; i < p.Length; i++) p[i] = b.ReadSingle();
            return new Politica(c, p, null, e);
        }
    }

    /// Usa una Politica para decidir. No se comparte entre hilos (tiene sus propios buffers).
    public class Mente
    {
        Politica pol; Mlp red; float[][] act; readonly MapaListo m; readonly Random rng;
        public readonly float[] prob = new float[6];   // quieto, adelante, atras, recto, izquierda, derecha
        public Mente(MapaListo m, int semilla) { this.m = m; rng = new Random(semilla); }
        public Politica Pol => pol; public Mlp Red => pol == null || pol.tabla != null ? null : red; public float[][] Activas => act;
        public void Usar(Politica p)
        {
            if (p == pol) return; pol = p; if (p == null || p.tabla != null) return;
            if (red == null || red.ParamCount != p.pesos.Length || red.sizes[1] != p.capas[1]) { red = new Mlp(p.capas, new Random(0)) { rapida = true }; act = red.NewActs(); }
            red.Load(p.pesos);
        }

        /// azar = 0: lo que haria de verdad; azar = 1: como cuando practica.
        public int Decidir(float[] o, float azar)
        {
            if (pol == null) return Repartir(rng.Next(9));
            if (pol.tabla != null)
            {
                int c = pol.tabla[Mundo.Situacion(o, m)];
                if (c == 255) c = azar > 0 ? rng.Next(9) : 0;
                if (azar > 0 && rng.NextDouble() < pol.exploracion * azar) c = rng.Next(9);
                return Repartir(c);
            }
            var z = red.ForwardInto(o, act); Suave(z, 0); Suave(z, 3);
            if (azar <= 0) return Learners.ArgMax(z, 0) * 3 + Learners.ArgMax(z, 3);
            if (pol.exploracion < 1f) return rng.NextDouble() < pol.exploracion * azar ? rng.Next(9) : Learners.ArgMax(z, 0) * 3 + Learners.ArgMax(z, 3);
            return Sortear(0) * 3 + Sortear(3);
        }
        int Repartir(int c) { Array.Clear(prob, 0, 6); prob[c / 3] = 1; prob[3 + c % 3] = 1; return c; }
        int Sortear(int k) { double u = rng.NextDouble(); return u < prob[k] ? 0 : u < prob[k] + prob[k + 1] ? 1 : 2; }
        void Suave(float[] z, int k)
        {
            float mx = Math.Max(z[k], Math.Max(z[k + 1], z[k + 2])), a = MathF.Exp(z[k] - mx), b = MathF.Exp(z[k + 1] - mx), c = MathF.Exp(z[k + 2] - mx), s = a + b + c;
            prob[k] = a / s; prob[k + 1] = b / s; prob[k + 2] = c / s;
        }
    }
}
