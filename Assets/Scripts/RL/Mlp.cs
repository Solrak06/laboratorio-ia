// Red neuronal densa (tanh en capas ocultas) con retropropagacion manual y Adam. Sin dependencias.
using System;
using System.IO;

namespace LaboratorioIA.RL
{
    public class Mlp
    {
        public readonly int[] sizes;
        public readonly float[][] W, B;   // W[l][o * in + i]

        public Mlp(int[] sizes, Random rng, float outScale = 0.01f)
        {
            this.sizes = sizes;
            int L = sizes.Length - 1;
            W = new float[L][]; B = new float[L][];
            for (int l = 0; l < L; l++)
            {
                int nin = sizes[l], nout = sizes[l + 1];
                W[l] = new float[nin * nout]; B[l] = new float[nout];
                // inicializacion ortogonal aproximada -> gaussiana escalada (Xavier); ultima capa pequena
                double std = (l == L - 1 ? outScale : 1.0) * Math.Sqrt(2.0 / (nin + nout)) * (l == L - 1 ? 1 : 1.4);
                for (int k = 0; k < W[l].Length; k++) W[l][k] = (float)(Gauss(rng) * std);
            }
        }

        public static double Gauss(Random r)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }

        public int ParamCount { get { int n = 0; for (int l = 0; l < W.Length; l++) n += W[l].Length + B[l].Length; return n; } }

        /// Activaciones guardadas para la retropropagacion.
        public class Cache { public float[][] a; }

        public float[] Forward(float[] x, Cache c = null)
        {
            int L = W.Length;
            if (c != null) { c.a = new float[L + 1][]; c.a[0] = x; }
            float[] h = x;
            for (int l = 0; l < L; l++)
            {
                int nin = sizes[l], nout = sizes[l + 1];
                var y = new float[nout];
                var wl = W[l]; var bl = B[l];
                for (int o = 0; o < nout; o++)
                {
                    double s = bl[o]; int row = o * nin;
                    for (int i = 0; i < nin; i++) s += wl[row + i] * h[i];
                    y[o] = l < L - 1 ? (float)Math.Tanh(s) : (float)s;
                }
                h = y;
                if (c != null) c.a[l + 1] = y;
            }
            return h;
        }

        /// Acumula en g los gradientes de la perdida respecto a los parametros, dado dL/dSalida.
        public void Backward(Cache c, float[] dOut, Grads g)
        {
            int L = W.Length;
            float[] d = dOut;
            for (int l = L - 1; l >= 0; l--)
            {
                int nin = sizes[l], nout = sizes[l + 1];
                var aIn = c.a[l];
                var gw = g.W[l]; var gb = g.B[l]; var wl = W[l];
                float[] dIn = l > 0 ? new float[nin] : null;
                for (int o = 0; o < nout; o++)
                {
                    float dv = d[o];
                    if (dv == 0) continue;
                    gb[o] += dv; int row = o * nin;
                    for (int i = 0; i < nin; i++)
                    {
                        gw[row + i] += dv * aIn[i];
                        if (dIn != null) dIn[i] += dv * wl[row + i];
                    }
                }
                if (dIn != null)
                {
                    for (int i = 0; i < nin; i++) { float a = aIn[i]; dIn[i] *= (1 - a * a); } // derivada de tanh
                    d = dIn;
                }
            }
        }

        // ------------------------------------------------------------- version sin reservas de memoria (rapida)
        /// Buffers de activaciones para ForwardInto/BackwardInto (uno por hilo).
        public float[][] NewActs()
        {
            int L = W.Length; var a = new float[L + 1][];
            for (int l = 0; l < L; l++) a[l + 1] = new float[sizes[l + 1]];
            return a;
        }
        /// Buffers de gradiente respecto a las entradas de cada capa (uno por hilo).
        public float[][] NewDeltas()
        {
            int L = W.Length; var d = new float[L][];
            for (int l = 1; l < L; l++) d[l] = new float[sizes[l]];
            return d;
        }

        /// Calculo rapido (Nucleo: Burst dentro del programa) con tanh aproximada: lo usa el Taller. Apagado, el calculo es el
        /// de siempre (los cerebros antiguos y los videos se reproducen igual).
        public bool rapida;

        public float[] ForwardInto(float[] x, float[][] a)
        {
            int L = W.Length; a[0] = x; float[] h = x;
            if (rapida)
            {
                for (int l = 0; l < L; l++)
                {
                    unsafe { fixed (float* pw = W[l], pb = B[l], px = h, py = a[l + 1]) Nucleo.Adelante(pw, pb, px, py, sizes[l], sizes[l + 1], l == L - 1 ? 1 : 0); }
                    h = a[l + 1];
                }
                return h;
            }
            for (int l = 0; l < L; l++)
            {
                int nin = sizes[l], nout = sizes[l + 1];
                var y = a[l + 1]; var wl = W[l]; var bl = B[l]; bool last = l == L - 1;
                for (int o = 0; o < nout; o++)
                {
                    float s = bl[o]; int row = o * nin;
                    for (int i = 0; i < nin; i++) s += wl[row + i] * h[i];
                    y[o] = last ? s : (float)Math.Tanh(s);
                }
                h = y;
            }
            return h;
        }

        public void BackwardInto(float[][] a, float[] dOut, Grads g, float[][] dbuf)
        {
            int L = W.Length; float[] d = dOut;
            if (rapida)
            {
                for (int l = L - 1; l >= 0; l--)
                {
                    float[] ant = l > 0 ? dbuf[l] : null;   // fixed sobre null da un puntero nulo
                    unsafe { fixed (float* pw = W[l], pg = g.W[l], pb = g.B[l], pd = d, px = a[l], pa = ant) Nucleo.Atras(pw, pg, pb, pd, px, pa, sizes[l], sizes[l + 1]); }
                    d = ant;
                }
                return;
            }
            for (int l = L - 1; l >= 0; l--)
            {
                int nin = sizes[l], nout = sizes[l + 1];
                var aIn = a[l]; var gw = g.W[l]; var gb = g.B[l]; var wl = W[l];
                float[] dIn = l > 0 ? dbuf[l] : null;
                if (dIn != null) Array.Clear(dIn, 0, nin);
                for (int o = 0; o < nout; o++)
                {
                    float dv = d[o];
                    if (dv == 0) continue;
                    gb[o] += dv; int row = o * nin;
                    if (dIn != null) for (int i = 0; i < nin; i++) { gw[row + i] += dv * aIn[i]; dIn[i] += dv * wl[row + i]; }
                    else for (int i = 0; i < nin; i++) gw[row + i] += dv * aIn[i];
                }
                if (dIn != null) { for (int i = 0; i < nin; i++) { float av = aIn[i]; dIn[i] *= (1 - av * av); } d = dIn; }
            }
        }

        public Grads NewGrads() => new Grads(this);

        public float[] Flatten()
        {
            var f = new float[ParamCount]; int k = 0;
            for (int l = 0; l < W.Length; l++) { Array.Copy(W[l], 0, f, k, W[l].Length); k += W[l].Length; Array.Copy(B[l], 0, f, k, B[l].Length); k += B[l].Length; }
            return f;
        }

        public void Load(float[] f)
        {
            int k = 0;
            for (int l = 0; l < W.Length; l++) { Array.Copy(f, k, W[l], 0, W[l].Length); k += W[l].Length; Array.Copy(f, k, B[l], 0, B[l].Length); k += B[l].Length; }
        }

        public void Write(BinaryWriter bw)
        {
            bw.Write(sizes.Length); foreach (var s in sizes) bw.Write(s);
            foreach (var v in Flatten()) bw.Write(v);
        }

        public static Mlp Read(BinaryReader br)
        {
            int n = br.ReadInt32(); var s = new int[n]; for (int i = 0; i < n; i++) s[i] = br.ReadInt32();
            var m = new Mlp(s, new Random(0));
            var f = new float[m.ParamCount]; for (int i = 0; i < f.Length; i++) f[i] = br.ReadSingle();
            m.Load(f); return m;
        }
    }

    public class Grads
    {
        public readonly float[][] W, B;
        public Grads(Mlp m)
        {
            W = new float[m.W.Length][]; B = new float[m.B.Length][];
            for (int l = 0; l < W.Length; l++) { W[l] = new float[m.W[l].Length]; B[l] = new float[m.B[l].Length]; }
        }
        public void Clear() { foreach (var a in W) Array.Clear(a, 0, a.Length); foreach (var a in B) Array.Clear(a, 0, a.Length); }
        public void Add(Grads o2) { for (int l = 0; l < W.Length; l++) { var a = W[l]; var b = o2.W[l]; for (int i = 0; i < a.Length; i++) a[i] += b[i]; a = B[l]; b = o2.B[l]; for (int i = 0; i < a.Length; i++) a[i] += b[i]; } }
        public double Norm()
        {
            double s = 0;
            foreach (var a in W) foreach (var v in a) s += v * v;
            foreach (var a in B) foreach (var v in a) s += v * v;
            return Math.Sqrt(s);
        }
        public void Scale(float k) { foreach (var a in W) for (int i = 0; i < a.Length; i++) a[i] *= k; foreach (var a in B) for (int i = 0; i < a.Length; i++) a[i] *= k; }
    }

    public class Adam
    {
        readonly Mlp m; readonly float[][] mw, vw, mb, vb;
        public float lr; int t;
        const float B1 = 0.9f, B2 = 0.999f, Eps = 1e-8f;
        public Adam(Mlp m, float lr)
        {
            this.m = m; this.lr = lr;
            mw = Alloc(m.W); vw = Alloc(m.W); mb = Alloc(m.B); vb = Alloc(m.B);
        }
        static float[][] Alloc(float[][] src) { var r = new float[src.Length][]; for (int i = 0; i < src.Length; i++) r[i] = new float[src[i].Length]; return r; }

        /// Paso de descenso (minimiza): p -= lr * mhat / (sqrt(vhat) + eps)
        public void Step(Grads g)
        {
            t++;
            float c1 = 1 - (float)Math.Pow(B1, t), c2 = 1 - (float)Math.Pow(B2, t);
            for (int l = 0; l < m.W.Length; l++) { Upd(m.W[l], g.W[l], mw[l], vw[l], c1, c2); Upd(m.B[l], g.B[l], mb[l], vb[l], c1, c2); }
        }
        void Upd(float[] p, float[] g, float[] mm, float[] vv, float c1, float c2)
        {
            if (m.rapida) { unsafe { fixed (float* pp = p, pg = g, pm = mm, pv = vv) Nucleo.Adam(pp, pg, pm, pv, p.Length, lr, c1, c2); } return; }
            for (int i = 0; i < p.Length; i++)
            {
                mm[i] = B1 * mm[i] + (1 - B1) * g[i];
                vv[i] = B2 * vv[i] + (1 - B2) * g[i] * g[i];
                p[i] -= lr * (mm[i] / c1) / ((float)Math.Sqrt(vv[i] / c2) + Eps);
            }
        }
    }
}
