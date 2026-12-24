// Cuentas de la red neuronal con punteros. El programa las sustituye por la version compilada con Burst (NucleoBurst);
// sin Unity se usan estas mismas funciones, asi que las comprobaciones miden el mismo calculo.
using System;

namespace LaboratorioIA.RL
{
    public static unsafe class Nucleo
    {
        public delegate void DAdelante(float* w, float* b, float* x, float* y, int nin, int nout, int lineal);
        public delegate void DAtras(float* w, float* gw, float* gb, float* d, float* x, float* dAnt, int nin, int nout);
        public delegate void DAdam(float* p, float* g, float* m, float* v, int n, float lr, float c1, float c2);
        public static DAdelante Adelante = CAdelante; public static DAtras Atras = CAtras; public static DAdam Adam = CAdam;

        /// Tanh aproximada (error < 0,0003).
        public static float TanhR(float x)
        {
            x = x > 4.6f ? 4.6f : x < -4.6f ? -4.6f : x; float q = x * x;
            return x * (135135f + q * (17325f + q * (378f + q))) / (135135f + q * (62370f + q * (3150f + q * 28f)));
        }

        public static void CAdelante(float* w, float* b, float* x, float* y, int nin, int nout, int lineal)
        {
            for (int o = 0; o < nout; o++)
            {
                float* r = w + o * nin; float s = 0; for (int i = 0; i < nin; i++) s += r[i] * x[i];
                y[o] = b[o] + s;
            }
            if (lineal == 0) for (int o = 0; o < nout; o++) y[o] = TanhR(y[o]);
        }

        /// Acumula el gradiente de una capa y, si dAnt no es nulo, el error de la capa anterior (tanh).
        public static void CAtras(float* w, float* gw, float* gb, float* d, float* x, float* dAnt, int nin, int nout)
        {
            if (dAnt != null) for (int i = 0; i < nin; i++) dAnt[i] = 0;
            for (int o = 0; o < nout; o++)
            {
                float e = d[o]; gb[o] += e; float* g = gw + o * nin; float* r = w + o * nin;
                for (int i = 0; i < nin; i++) g[i] += e * x[i];
                if (dAnt != null) for (int i = 0; i < nin; i++) dAnt[i] += e * r[i];
            }
            if (dAnt != null) for (int i = 0; i < nin; i++) dAnt[i] *= 1f - x[i] * x[i];
        }

        public static void CAdam(float* p, float* g, float* m, float* v, int n, float lr, float c1, float c2)
        {
            for (int i = 0; i < n; i++)
            {
                m[i] = 0.9f * m[i] + 0.1f * g[i]; v[i] = 0.999f * v[i] + 0.001f * g[i] * g[i];
                p[i] -= lr * (m[i] / c1) / ((float)Math.Sqrt(v[i] / c2) + 1e-8f);
            }
        }
    }
}
