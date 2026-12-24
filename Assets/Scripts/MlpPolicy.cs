// Cerebro entrenado exportado por `labcore export-unity` (red 14 -> 64 -> 64 -> 6, tanh).
// Solo inferencia: aqui no se aprende nada.
using System;
using System.IO;
using UnityEngine;

namespace LaboratorioIA
{
    [Serializable] public class BrainLayer { public int @in; public int @out; public float[] w; public float[] b; }
    [Serializable] public class BrainTest { public float[] obs; public int[] action; }
    [Serializable] public class BrainSource { public string run_id; public int timesteps; public string sha256; public string task_revision; }
    [Serializable] public class ValidationPoint { public int timesteps; public int episodes; public float success_rate; public int successes; public int n; public float steps_median; }
    [Serializable] public class TestResult { public int successes; public int episodes; public float steps_median; public float wilson_low; }
    [Serializable]
    public class TrainingRecord
    {
        public string experiment, run_id, checkpoint;
        public int train_episodes_total;
        public ValidationPoint[] validation_history;
        public float random_validation_mean = -1, initial_validation_mean = -1;
        public TestResult test;
    }

    [Serializable]
    public class BrainFile
    {
        public string format;
        public string contract_fingerprint;
        public BrainSource source_checkpoint;
        public BrainLayer[] layers;
        public BrainTest[] tests;
        public AgentProfile profile;
        public TaskDef task;
        public TrainingRecord record;
    }

    public class MlpPolicy
    {
        public readonly BrainFile brain;
        public float[] lastLogits = new float[6];

        public MlpPolicy(BrainFile b) { brain = b; }

        public static MlpPolicy Load(string fileName)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "brains", fileName);
            var b = JsonUtility.FromJson<BrainFile>(File.ReadAllText(path));
            if (b.format != "labcore-policy-json-v1") throw new Exception("Formato de cerebro desconocido: " + b.format);
            return new MlpPolicy(b);
        }

        public int[] Act(float[] obs)
        {
            float[] x = obs;
            for (int li = 0; li < brain.layers.Length; li++)
            {
                var L = brain.layers[li];
                var y = new float[L.@out];
                for (int o = 0; o < L.@out; o++)
                {
                    double s = L.b[o];
                    int row = o * L.@in;
                    for (int i = 0; i < L.@in; i++) s += L.w[row + i] * x[i];
                    y[o] = li < brain.layers.Length - 1 ? (float)Math.Tanh(s) : (float)s;
                }
                x = y;
            }
            lastLogits = x;
            return new[] { ArgMax(x, 0, 3), ArgMax(x, 3, 3) };
        }

        static int ArgMax(float[] v, int start, int n)
        {
            int best = 0;
            for (int i = 1; i < n; i++) if (v[start + i] > v[start + best]) best = i;
            return best;
        }

        /// Comprueba que esta implementacion elige las mismas acciones que PyTorch.
        public int SelfCheck()
        {
            int ok = 0;
            foreach (var t in brain.tests)
            {
                var a = Act(t.obs);
                if (a[0] == t.action[0] && a[1] == t.action[1]) ok++;
            }
            return ok;
        }
    }
}
