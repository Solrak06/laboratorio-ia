// Version nativa (Burst) de las cuentas de la red: el mismo codigo de Nucleo, compilado para el procesador.
using LaboratorioIA.RL;
using Unity.Burst;
using UnityEngine;

namespace LaboratorioIA.Game
{
    [BurstCompile(FloatMode = FloatMode.Fast, FloatPrecision = FloatPrecision.Medium)]
    public static unsafe class NucleoBurst
    {
        [BurstCompile(FloatMode = FloatMode.Fast), AOT.MonoPInvokeCallback(typeof(Nucleo.DAdelante))]
        static void Adelante([NoAlias] float* w, [NoAlias] float* b, [NoAlias] float* x, [NoAlias] float* y, int nin, int nout, int lineal) => Nucleo.CAdelante(w, b, x, y, nin, nout, lineal);
        [BurstCompile(FloatMode = FloatMode.Fast), AOT.MonoPInvokeCallback(typeof(Nucleo.DAtras))]
        static void Atras([NoAlias] float* w, [NoAlias] float* gw, [NoAlias] float* gb, [NoAlias] float* d, [NoAlias] float* x, [NoAlias] float* dAnt, int nin, int nout) => Nucleo.CAtras(w, gw, gb, d, x, dAnt, nin, nout);
        [BurstCompile(FloatMode = FloatMode.Fast), AOT.MonoPInvokeCallback(typeof(Nucleo.DAdam))]
        static void Adam([NoAlias] float* p, [NoAlias] float* g, [NoAlias] float* m, [NoAlias] float* v, int n, float lr, float c1, float c2) => Nucleo.CAdam(p, g, m, v, n, lr, c1, c2);

        static double Medir(Nucleo.DAdelante ida, Nucleo.DAtras vuelta)
        {
            const int A = 33, B = 32, N = 4000; float* w = stackalloc float[A * B], g = stackalloc float[A * B], b = stackalloc float[B], gb = stackalloc float[B], x = stackalloc float[A], y = stackalloc float[B], d = stackalloc float[B], q = stackalloc float[A];
            for (int i = 0; i < A * B; i++) { w[i] = (i % 7 - 3) * .05f; g[i] = 0; } for (int i = 0; i < B; i++) { b[i] = 0; gb[i] = 0; d[i] = .01f * i; } for (int i = 0; i < A; i++) x[i] = (i % 5 - 2) * .3f;
            double mejor = 1e9; for (int k = 0; k < 6; k++) { var c = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < N; i++) { ida(w, b, x, y, A, B, 0); vuelta(w, g, gb, d, x, q, A, B); } mejor = System.Math.Min(mejor, c.Elapsed.TotalMilliseconds * 1000 / N); } return mejor;
        }

        /// Se llama una vez al abrir. Si Burst no esta disponible, se queda la version normal.
        public static void Activar()
        {
            try
            {
                Nucleo.Adelante = BurstCompiler.CompileFunctionPointer<Nucleo.DAdelante>(Adelante).Invoke;
                Nucleo.Atras = BurstCompiler.CompileFunctionPointer<Nucleo.DAtras>(Atras).Invoke;
                Nucleo.Adam = BurstCompiler.CompileFunctionPointer<Nucleo.DAdam>(Adam).Invoke;
            }
            catch (System.Exception e) { Debug.LogWarning("Burst no disponible, se usa el calculo normal: " + e.Message); }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-diag") >= 0) Debug.Log($"NUCLEO normal={Medir(Nucleo.CAdelante, Nucleo.CAtras):0.00} us, activo={Medir(Nucleo.Adelante, Nucleo.Atras):0.00} us por ida y vuelta de una capa 33x32");
        }
    }
}
