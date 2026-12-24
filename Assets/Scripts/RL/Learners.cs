// Algoritmos de aprendizaje reales, uno por personaje. Todos empiezan al azar.
//  Cubo    -> PPO (actor-critico, gradiente de politica recortado)
//  Rata    -> Q-learning tabular sobre sensores discretizados
//  Persona -> Metodo de entropia cruzada (poblacion; distribucion gaussiana de pesos)
//  Coche   -> Algoritmo genetico (poblacion; seleccion, cruce y mutacion)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LaboratorioIA.RL
{
    public struct AttemptResult { public double ret; public bool success, eliminated, timeout; public int steps; }

    public interface ILearner
    {
        string AlgorithmName { get; }
        /// Cuantos agentes actuan a la vez en un intento (1 = individual; >1 = poblacion).
        int PreferredPopulation { get; }
        bool IsPopulationBased { get; }
        int UpdatesDone { get; }
        string LastUpdateInfo { get; }
        void BeginAttempt(int slots, bool explore);
        int[] Act(int slot, float[] obs);
        void Observe(int slot, float[] obs, int[] act, float reward, float[] next, bool done, bool truncated);
        /// Igual que Act/Observe, pero con la accion en un numero (avance*3+giro) y sin reservar memoria en cada paso.
        int ActCode(int slot, float[] obs);
        void ObserveCode(int slot, float[] obs, int code, float reward, float[] next, bool done, bool truncated);
        /// Reserva lo necesario para usar ActCode con n copias (en varios hilos si no es la rata).
        void PrepararCopias(int n);
        /// Fin del intento: aqui se actualiza el cerebro con la experiencia del intento.
        void EndAttempt(AttemptResult[] results);
        float[] LastActionProbs { get; }   // para el panel "Decide" (9 combinaciones o 6 logits)
        void Write(BinaryWriter bw);
        void Read(BinaryReader br);
    }

    public static class Learners
    {
        public static ILearner For(CharacterKind k, int seed) => For(k, seed, WorldEnv.ObsSize, null, 0);

        /// Cerebro para entornos con otro tamano de observacion (arena multiagente).
        public static ILearner For(CharacterKind k, int seed, int obsSize, Func<float[], int> stateFn, int states)
        {
            switch (k)
            {
                case CharacterKind.Cubo: return new PpoLearner(seed, obsSize);
                case CharacterKind.Rata: return stateFn == null ? new QLearner(seed) : new QLearner(seed, stateFn, states);
                case CharacterKind.Persona: return new CemLearner(seed, obsSize);
                default: return new GeneticLearner(seed, obsSize);
            }
        }

        public static int[] ArgmaxHeads(float[] logits) => new[] { ArgMax(logits, 0), ArgMax(logits, 3) };
        public static int ArgMax(float[] v, int start, int n = 3)
        {
            int b = 0; for (int i = 1; i < n; i++) if (v[start + i] > v[start + b]) b = i; return b;
        }
        public static float[] Softmax3(float[] z, int start)
        {
            float m = Math.Max(z[start], Math.Max(z[start + 1], z[start + 2]));
            float e0 = (float)Math.Exp(z[start] - m), e1 = (float)Math.Exp(z[start + 1] - m), e2 = (float)Math.Exp(z[start + 2] - m);
            float s = e0 + e1 + e2; return new[] { e0 / s, e1 / s, e2 / s };
        }
        public static int Sample(float[] p, Random r)
        {
            double u = r.NextDouble(), c = 0;
            for (int i = 0; i < p.Length; i++) { c += p[i]; if (u < c) return i; }
            return p.Length - 1;
        }
    }

    // ===================================================================== PPO
    public class PpoLearner : ILearner
    {
        public string AlgorithmName => "PPO";
        public int PreferredPopulation => 16;     // copias paralelas en Run automatico
        public bool IsPopulationBased => false;
        public int UpdatesDone { get; private set; }
        public string LastUpdateInfo { get; private set; } = "sin actualizar";
        public float[] LastActionProbs { get; private set; } = new float[6];

        public Mlp actor, critic;
        Adam aOpt, cOpt;
        readonly Random rng;
        bool explore;
        public float gamma = 0.99f, lambda = 0.95f, clip = 0.2f, entCoef = 0.02f, lr = 3e-4f;
        public int epochs = 4, minibatch = 256, batchTarget = 4096;

        struct Tr { public float[] o; public int a0, a1; public float logp, v, r; public bool done, trunc; public float[] next; }
        List<Tr>[] slotBuf;
        readonly List<List<Tr>> finished = new List<List<Tr>>();
        int bufferedSteps;

        /// Nucleos que puede usar cada actualizacion (0 = todos). El resultado es el mismo con cualquier valor.
        public int hilos = 0;
        /// Azar propio de cada copia: permite simularlas en paralelo con el mismo resultado (Taller).
        Random[] azar; float[][][] sA, sC; bool[] acabada;

        public PpoLearner(int seed, int obsSize = WorldEnv.ObsSize, int hidden = 64)
        {
            rng = new Random(seed);
            actor = new Mlp(new[] { obsSize, hidden, hidden, 6 }, rng, 0.01f);
            critic = new Mlp(new[] { obsSize, hidden, hidden, 1 }, rng, 1.0f);
            aOpt = new Adam(actor, lr); cOpt = new Adam(critic, lr);
        }
        /// Calculo aproximado y rapido (solo el Taller).
        public PpoLearner Rapido() { actor.rapida = critic.rapida = true; return this; }
        /// Decisiones que se repasan como mucho en cada epoca (0 = todas); se eligen al azar.
        public int maxPorEpoca = 0;

        float entNow = 0.02f;
        public void SetLr(float v) { lr = v; aOpt.lr = v; cOpt.lr = v; }

        /// Reaviva la exploracion durante las proximas 'updates' actualizaciones (entropia extra que se va apagando).
        /// Se usa al pasar de etapa: el cerebro llega muy seguro de lo que le funcionaba con el rival anterior y, si
        /// no explora, se queda en una salida comoda (en el sumo contra el cerdo: plantarse y empatar).
        public void BoostExploration(int updates, float extraEnt) { boostLeft = boostTotal = Math.Max(1, updates); boostEnt = extraEnt; }
        int boostLeft, boostTotal; float boostEnt;
        float EntNow => entCoef + (boostLeft > 0 ? boostEnt * boostLeft / (float)boostTotal : 0f);

        /// Temperatura al jugar las pruebas: 0 = siempre la accion mas probable; 1 = como al entrenar.
        public static float TestTemperature = 0f;
        readonly Random testRng = new Random(12345);

        public void BeginAttempt(int slots, bool explore)
        {
            this.explore = explore;
            slotBuf = new List<Tr>[slots];
            for (int i = 0; i < slots; i++) slotBuf[i] = new List<Tr>();
            pendLogp = new float[slots]; pendV = new float[slots]; acabada = new bool[slots];
        }

        float[][] actScratch, criticScratch;
        public int[] Act(int slot, float[] obs)
        {
            actScratch ??= actor.NewActs(); criticScratch ??= critic.NewActs();
            var z = actor.ForwardInto(obs, actScratch);
            var p0 = Learners.Softmax3(z, 0); var p1 = Learners.Softmax3(z, 3);
            LastActionProbs = new[] { p0[0], p0[1], p0[2], p1[0], p1[1], p1[2] };
            if (!explore)
            {
                if (TestTemperature <= 0) return Learners.ArgmaxHeads(z);
                // en las pruebas: elige con sus probabilidades algo afiladas (la accion mas probable siempre se
                // queda atascada en bucles contra rivales que se mueven; la politica que aprende es la aleatoria)
                var zt = new float[6]; for (int k = 0; k < 6; k++) zt[k] = z[k] / TestTemperature;
                return new[] { Learners.Sample(Learners.Softmax3(zt, 0), testRng), Learners.Sample(Learners.Softmax3(zt, 3), testRng) };
            }
            int a0 = Learners.Sample(p0, rng), a1 = Learners.Sample(p1, rng);
            // se guarda aqui para no recalcular la red en Observe
            pendLogp[slot] = (float)(Math.Log(p0[a0] + 1e-8) + Math.Log(p1[a1] + 1e-8));
            pendV[slot] = critic.ForwardInto(obs, criticScratch)[0];
            return new[] { a0, a1 };
        }
        float[] pendLogp = new float[1], pendV = new float[1];

        /// Prepara lo que necesita cada copia para simularse en su propio hilo.
        public void PrepararCopias(int n)
        {
            if (azar != null && azar.Length == n) return;
            azar = new Random[n]; sA = new float[n][][]; sC = new float[n][][];
            for (int i = 0; i < n; i++) { azar[i] = new Random(rng.Next()); sA[i] = actor.NewActs(); sC[i] = critic.NewActs(); }
        }
        public int ActCode(int slot, float[] obs)
        {
            var z = actor.ForwardInto(obs, sA[slot]);
            if (!explore) return Learners.ArgMax(z, 0) * 3 + Learners.ArgMax(z, 3);
            int a0 = Sortea(z, 0, azar[slot], out float l0), a1 = Sortea(z, 3, azar[slot], out float l1);
            pendLogp[slot] = l0 + l1; pendV[slot] = critic.ForwardInto(obs, sC[slot])[0];
            return a0 * 3 + a1;
        }
        static int Sortea(float[] z, int k, Random r, out float logp)
        {
            float m = Math.Max(z[k], Math.Max(z[k + 1], z[k + 2]));
            double a = Math.Exp(z[k] - m), b = Math.Exp(z[k + 1] - m), c = Math.Exp(z[k + 2] - m), s = a + b + c, u = r.NextDouble() * s;
            int i = u < a ? 0 : u < a + b ? 1 : 2; logp = (float)Math.Log((i == 0 ? a : i == 1 ? b : c) / s + 1e-8); return i;
        }
        public void ObserveCode(int slot, float[] obs, int code, float reward, float[] next, bool done, bool truncated)
        {
            if (!explore) return;
            slotBuf[slot].Add(new Tr { o = obs, a0 = code / 3, a1 = code % 3, logp = pendLogp[slot], v = pendV[slot], r = reward,
                                       done = done && !truncated, trunc = truncated, next = next });
            if (done) acabada[slot] = true;   // se recogen en orden en EndAttempt: asi da igual que hilo acabe antes
        }

        public void Observe(int slot, float[] obs, int[] act, float reward, float[] next, bool done, bool truncated)
        {
            if (!explore) return;
            slotBuf[slot].Add(new Tr { o = obs, a0 = act[0], a1 = act[1], logp = pendLogp[slot], v = pendV[slot], r = reward,
                                       done = done && !truncated, trunc = truncated, next = next });
            if (done) { finished.Add(slotBuf[slot]); bufferedSteps += slotBuf[slot].Count; slotBuf[slot] = new List<Tr>(); }
        }

        /// En "Run" individual se actualiza tras cada intento; en automatico se espera a reunir ~batchTarget pasos.
        public bool UpdateEveryAttempt = true;

        public void EndAttempt(AttemptResult[] results)
        {
            if (!explore) return;
            for (int i = 0; i < acabada.Length; i++) if (acabada[i]) { finished.Add(slotBuf[i]); bufferedSteps += slotBuf[i].Count; slotBuf[i] = new List<Tr>(); acabada[i] = false; }
            if (!UpdateEveryAttempt && bufferedSteps < batchTarget) return;
            if (bufferedSteps == 0) return;
            Update();
        }

        public double LastUpdateMs;
        void Update()
        {
            var swU = System.Diagnostics.Stopwatch.StartNew();
            entNow = EntNow; if (boostLeft > 0) boostLeft--;
            var all = new List<Tr>(); var adv = new List<float>(); var ret = new List<float>();
            foreach (var ep in finished)
            {
                int n = ep.Count; var A = new float[n]; float gae = 0;
                for (int t = n - 1; t >= 0; t--)
                {
                    var tr = ep[t];
                    float nextV = tr.done ? 0f : (t == n - 1 ? critic.Forward(tr.next)[0] : ep[t + 1].v);
                    float delta = tr.r + gamma * nextV - tr.v;
                    float carry = (t == n - 1) ? 0f : gae;
                    gae = delta + gamma * lambda * carry;
                    A[t] = gae;
                }
                for (int t = 0; t < n; t++) { all.Add(ep[t]); adv.Add(A[t]); ret.Add(A[t] + ep[t].v); }
            }
            finished.Clear(); bufferedSteps = 0;
            int N = all.Count;
            float mean = adv.Average(), std = (float)Math.Sqrt(adv.Select(a => (a - mean) * (a - mean)).Average()) + 1e-8f;
            var advN = adv.Select(a => (a - mean) / std).ToArray();
            var retA = ret.ToArray();
            var idx = Enumerable.Range(0, N).ToArray();
            var ga = actor.NewGrads(); var gc = critic.NewGrads();
            // trabajo repartido en T trozos fijos (resultado identico en cualquier equipo); cada trozo con sus buffers
            const int T = 8;
            var tga = new Grads[T]; var tgc = new Grads[T]; var aA = new float[T][][]; var aC = new float[T][][]; var dA = new float[T][][]; var dC = new float[T][][];
            var tz = new float[T][]; var tv = new float[T][]; var tLoss = new double[T]; var tClip = new int[T]; var tCnt = new int[T];
            for (int t = 0; t < T; t++) { tga[t] = actor.NewGrads(); tgc[t] = critic.NewGrads(); aA[t] = actor.NewActs(); aC[t] = critic.NewActs(); dA[t] = actor.NewDeltas(); dC[t] = critic.NewDeltas(); tz[t] = new float[6]; tv[t] = new float[1]; }
            int uso = maxPorEpoca > 0 ? Math.Min(N, maxPorEpoca) : N;
            int mb = Math.Min(minibatch, uso);
            var par = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = hilos > 0 ? hilos : -1 };
            for (int e = 0; e < epochs; e++)
            {
                Shuffle(idx);
                for (int s = 0; s < uso; s += mb)
                {
                    int end = Math.Min(uso, s + mb), cnt = end - s;
                    System.Threading.Tasks.Parallel.For(0, T, par, t =>
                    {
                        var g1 = tga[t]; var g2 = tgc[t]; g1.Clear(); g2.Clear();
                        int k0 = s + cnt * t / T, k1 = s + cnt * (t + 1) / T;
                        var p0 = new float[3]; var p1 = new float[3]; var dz = tz[t]; var dv = tv[t];
                        for (int k = k0; k < k1; k++)
                        {
                            var tr = all[idx[k]]; float A = advN[idx[k]];
                            var z = actor.ForwardInto(tr.o, aA[t]);
                            Softmax3Into(z, 0, p0); Softmax3Into(z, 3, p1);
                            float logp = (float)(Math.Log(p0[tr.a0] + 1e-8) + Math.Log(p1[tr.a1] + 1e-8));
                            float ratio = (float)Math.Exp(logp - tr.logp);
                            bool active = A >= 0 ? ratio < 1 + clip : ratio > 1 - clip;
                            if (!active) tClip[t]++;
                            tCnt[t]++;
                            float dLdLogp = active ? -A * ratio : 0f;
                            tLoss[t] += -Math.Min(ratio * A, Math.Max(1 - clip, Math.Min(1 + clip, ratio)) * A);
                            Array.Clear(dz, 0, 6);
                            HeadGrad(dz, 0, p0, tr.a0, dLdLogp);
                            HeadGrad(dz, 3, p1, tr.a1, dLdLogp);
                            for (int q = 0; q < 6; q++) dz[q] /= cnt;
                            actor.BackwardInto(aA[t], dz, g1, dA[t]);
                            float v = critic.ForwardInto(tr.o, aC[t])[0];
                            dv[0] = (v - retA[idx[k]]) / cnt;
                            critic.BackwardInto(aC[t], dv, g2, dC[t]);
                        }
                    });
                    ga.Clear(); gc.Clear();
                    for (int t = 0; t < T; t++) { ga.Add(tga[t]); gc.Add(tgc[t]); }
                    ClipNorm(ga, 0.5f); ClipNorm(gc, 0.5f);
                    aOpt.Step(ga); cOpt.Step(gc);
                }
            }
            double lossSum = tLoss.Sum(); int clipped = tClip.Sum(), counted = tCnt.Sum();
            UpdatesDone++;
            LastUpdateMs = swU.Elapsed.TotalMilliseconds;
            LastUpdateInfo = $"PPO: {N} pasos, {epochs} epocas, recortes {100.0 * clipped / Math.Max(1, counted):F0} % ({LastUpdateMs:F0} ms)";
        }

        static void Softmax3Into(float[] z, int off, float[] p)
        {
            float m = Math.Max(z[off], Math.Max(z[off + 1], z[off + 2]));
            double e0 = Math.Exp(z[off] - m), e1 = Math.Exp(z[off + 1] - m), e2 = Math.Exp(z[off + 2] - m), sum = e0 + e1 + e2;
            p[0] = (float)(e0 / sum); p[1] = (float)(e1 / sum); p[2] = (float)(e2 / sum);
        }

        void HeadGrad(float[] dz, int off, float[] p, int a, float dLdLogp)
        {
            // logp: d/dz_j = 1[j=a] - p_j ;  entropia H: dH/dz_j = -p_j (log p_j + H)
            double H = 0; for (int j = 0; j < 3; j++) H -= p[j] * Math.Log(p[j] + 1e-8);
            for (int j = 0; j < 3; j++)
            {
                float dlogp = (j == a ? 1f : 0f) - p[j];
                float dH = (float)(-p[j] * (Math.Log(p[j] + 1e-8) + H));
                dz[off + j] += dLdLogp * dlogp - entNow * dH;
            }
        }

        static void ClipNorm(Grads g, float max) { double n = g.Norm(); if (n > max) g.Scale((float)(max / n)); }
        void Shuffle(int[] a) { for (int i = a.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); } }

        public void Write(BinaryWriter bw) { bw.Write("PPO"); bw.Write(UpdatesDone); actor.Write(bw); critic.Write(bw); }
        public void Read(BinaryReader br)
        {
            if (br.ReadString() != "PPO") throw new InvalidDataException("No es un cerebro PPO");
            UpdatesDone = br.ReadInt32(); actor = Mlp.Read(br); critic = Mlp.Read(br);
            aOpt = new Adam(actor, lr); cOpt = new Adam(critic, lr);
        }
    }

    // ===================================================================== Q-learning
    public class QLearner : ILearner
    {
        public string AlgorithmName => "Q-learning";
        public int PreferredPopulation => 8;
        public bool IsPopulationBased => false;
        public int UpdatesDone { get; private set; }
        public string LastUpdateInfo { get; private set; } = "tabla vacia";
        public float[] LastActionProbs { get; private set; } = new float[9];
        public float alpha = 0.2f, gamma = 0.97f, epsilon = 1.0f, epsMin = 0.03f, epsDecay = 0.97f;
        public const int AngleBins = 8, DistBins = 3, RayCombos = 8, SpeedBins = 2, LightBins = 2;
        public const int States = AngleBins * DistBins * RayCombos * SpeedBins * LightBins;
        public float[] Q;
        readonly Random rng;
        bool explore;
        public int visitedStates;
        readonly Func<float[], int> stateFn;
        public readonly int stateCount;

        public QLearner(int seed) { rng = new Random(seed); stateFn = State; stateCount = States; Q = new float[States * 9]; }

        /// Tabla aparte para el modo lava (zona del mapa + salida + pared delante): asi un mismo cerebro de rata
        /// conserva lo aprendido en los demas niveles. La activa la sesion segun el nivel.
        public float[] QLava;
        bool lava;
        public void UseLava(bool on) { lava = on && stateFn == (Func<float[], int>)State; if (lava && QLava == null) QLava = new float[LavaStates.Count * 9]; }
        float[] T => lava ? QLava : Q;
        int S(float[] o) => lava ? LavaStates.Of(o) : stateFn(o);
        int StatesNow => lava ? LavaStates.Count : stateCount;
        public QLearner(int seed, Func<float[], int> fn, int states) { rng = new Random(seed); stateFn = fn; stateCount = states; Q = new float[states * 9]; }

        public static int State(float[] o)
        {
            double ang = Math.Atan2(o[1], o[0]);
            int a = (int)Math.Floor((ang + Math.PI + Math.PI / AngleBins) / (2 * Math.PI) * AngleBins) % AngleBins;
            int d = o[2] < 0.08f ? 0 : o[2] < 0.3f ? 1 : 2;
            float left = Math.Min(o[7], o[8]), center = Math.Min(o[9], Math.Min(o[10], o[11])), right = Math.Min(o[12], o[13]);
            int rays = (left < 0.14f ? 1 : 0) | (center < 0.14f ? 2 : 0) | (right < 0.14f ? 4 : 0);
            int sp = Math.Abs(o[3]) > 0.05f ? 1 : 0;
            int li = o[14] > 0.5f ? 1 : 0;
            return ((((a * DistBins + d) * RayCombos + rays) * SpeedBins + sp) * LightBins) + li;
        }

        public void BeginAttempt(int slots, bool explore) { this.explore = explore; }

        public int[] Act(int slot, float[] obs)
        {
            int s = S(obs); var Q = T;
            int best = 0; for (int k = 1; k < 9; k++) if (Q[s * 9 + k] > Q[s * 9 + best]) best = k;
            var probs = new float[9];
            float eps = explore ? epsilon : 0f;
            for (int k = 0; k < 9; k++) probs[k] = eps / 9f + (k == best ? 1 - eps : 0);
            LastActionProbs = probs;
            int act = explore && rng.NextDouble() < epsilon ? rng.Next(9) : best;
            return new[] { act / 3, act % 3 };
        }

        public void Observe(int slot, float[] obs, int[] act, float reward, float[] next, bool done, bool truncated)
        {
            if (!explore) return;
            int s = S(obs), a = act[0] * 3 + act[1], s2 = S(next); var Q = T;
            float target = reward;
            if (!(done && !truncated))
            {
                float m = Q[s2 * 9]; for (int k = 1; k < 9; k++) m = Math.Max(m, Q[s2 * 9 + k]);
                target += gamma * m;
            }
            if (Q[s * 9 + a] == 0 && target != 0) visitedStates++;
            Q[s * 9 + a] += alpha * (target - Q[s * 9 + a]);
        }

        public void PrepararCopias(int n) { }
        public int ActCode(int slot, float[] obs)
        {
            if (explore && rng.NextDouble() < epsilon) return rng.Next(9);
            int s = S(obs) * 9, best = 0; var q = T;
            for (int k = 1; k < 9; k++) if (q[s + k] > q[s + best]) best = k;
            return best;
        }
        public void ObserveCode(int slot, float[] obs, int code, float reward, float[] next, bool done, bool truncated)
        {
            if (!explore) return;
            int i = S(obs) * 9 + code; var q = T; float target = reward;
            if (!done || truncated) { int s2 = S(next) * 9; float m = q[s2]; for (int k = 1; k < 9; k++) if (q[s2 + k] > m) m = q[s2 + k]; target += gamma * m; }
            if (q[i] == 0 && target != 0) visitedStates++;
            q[i] += alpha * (target - q[i]);
        }

        public void EndAttempt(AttemptResult[] results)
        {
            if (!explore) return;
            epsilon = Math.Max(epsMin, epsilon * epsDecay);
            UpdatesDone++;
            LastUpdateInfo = $"Q-learning: exploracion {epsilon * 100:F0} %, celdas aprendidas {visitedStates}/{StatesNow * 9}";
        }

        public void Write(BinaryWriter bw)
        {
            bw.Write(QLava != null ? "QL2" : "QL"); bw.Write(UpdatesDone); bw.Write(epsilon); bw.Write(visitedStates); bw.Write(Q.Length); foreach (var q in Q) bw.Write(q);
            if (QLava != null) { bw.Write(QLava.Length); foreach (var q in QLava) bw.Write(q); }
        }
        public void Read(BinaryReader br)
        {
            string tag = br.ReadString();
            if (tag != "QL" && tag != "QL2") throw new InvalidDataException("No es una tabla Q");
            UpdatesDone = br.ReadInt32(); epsilon = br.ReadSingle(); visitedStates = br.ReadInt32();
            int n = br.ReadInt32(); Q = new float[n]; for (int i = 0; i < n; i++) Q[i] = br.ReadSingle();
            if (tag == "QL2") { int m = br.ReadInt32(); QLava = new float[m]; for (int i = 0; i < m; i++) QLava[i] = br.ReadSingle(); }
        }
    }

    // ===================================================================== base de poblacion
    public abstract class PopulationLearner : ILearner
    {
        public abstract string AlgorithmName { get; }
        public abstract int PreferredPopulation { get; }
        public bool IsPopulationBased => true;
        public int UpdatesDone { get; protected set; }
        public string LastUpdateInfo { get; protected set; } = "generacion 0";
        public float[] LastActionProbs { get; protected set; } = new float[6];
        protected readonly Random rng;
        protected readonly Mlp shape;
        protected float[][] current;   // parametros que usa cada agente en este intento
        protected bool explore;
        public double bestFitnessEver = double.NegativeInfinity;

        protected PopulationLearner(int seed, int[] sizes) { rng = new Random(seed); shape = new Mlp(sizes, rng, 1f); }

        protected abstract float[] Champion();
        protected abstract float[] SampleCandidate(int i);
        protected abstract void Learn(AttemptResult[] results);

        // Modo secuencial: si el intento tiene menos agentes que la poblacion, se prueba una variante por intento
        // y se aprende al haberlas probado todas (una generacion = PreferredPopulation intentos).
        float[][] seqCands; AttemptResult[] seqRes; int seqIdx; bool sequential;
        public int VariantIndex => seqIdx;

        public void BeginAttempt(int slots, bool explore)
        {
            this.explore = explore;
            sequential = explore && slots < PreferredPopulation;
            current = new float[slots][];
            if (sequential)
            {
                if (seqCands == null || seqCands.Length != PreferredPopulation) { seqCands = new float[PreferredPopulation][]; seqRes = new AttemptResult[PreferredPopulation]; seqIdx = 0; }
                for (int i = 0; i < slots; i++) { current[i] = SampleCandidate(seqIdx + i); seqCands[Math.Min(PreferredPopulation - 1, seqIdx + i)] = current[i]; }
                return;
            }
            for (int i = 0; i < slots; i++) current[i] = explore ? SampleCandidate(i) : Champion();
        }

        public int[] Act(int slot, float[] obs)
        {
            shape.Load(current[slot]);
            var z = shape.Forward(obs);
            if (slot == 0) { var p0 = Learners.Softmax3(z, 0); var p1 = Learners.Softmax3(z, 3); LastActionProbs = new[] { p0[0], p0[1], p0[2], p1[0], p1[1], p1[2] }; }
            return Learners.ArgmaxHeads(z);
        }

        public void Observe(int slot, float[] obs, int[] act, float reward, float[] next, bool done, bool truncated) { }

        Mlp[] nets = new Mlp[0]; float[][] netOf = new float[0][]; float[][][] scratch = new float[0][][];
        public void PrepararCopias(int n)
        {
            if (nets.Length >= n) return;
            Array.Resize(ref nets, n); Array.Resize(ref netOf, n); Array.Resize(ref scratch, n);
            for (int i = 0; i < n; i++) if (nets[i] == null) { nets[i] = new Mlp(shape.sizes, new Random(0)) { rapida = true }; scratch[i] = shape.NewActs(); }
        }
        public int ActCode(int slot, float[] obs)
        {
            if (netOf[slot] != current[slot]) { nets[slot].Load(current[slot]); netOf[slot] = current[slot]; }   // los pesos se copian una vez por intento
            var z = nets[slot].ForwardInto(obs, scratch[slot]);
            return Learners.ArgMax(z, 0) * 3 + Learners.ArgMax(z, 3);
        }
        public void ObserveCode(int slot, float[] obs, int code, float reward, float[] next, bool done, bool truncated) { }
        public float[] ChampionParams() => (float[])Champion().Clone();
        public int[] Sizes => shape.sizes;

        public void EndAttempt(AttemptResult[] results)
        {
            if (!explore) return;
            foreach (var r in results) bestFitnessEver = Math.Max(bestFitnessEver, r.ret);
            if (sequential)
            {
                for (int i = 0; i < results.Length && seqIdx < PreferredPopulation; i++) seqRes[seqIdx++] = results[i];
                if (seqIdx < PreferredPopulation) { LastUpdateInfo = $"{AlgorithmName}: variante {seqIdx}/{PreferredPopulation} probada (aprende al completar la generacion)"; return; }
                current = seqCands; Learn(seqRes); UpdatesDone++; seqIdx = 0; seqCands = null;
                return;
            }
            Learn(results);
            UpdatesDone++;
        }

        public abstract void Write(BinaryWriter bw);
        public abstract void Read(BinaryReader br);
        protected static void WriteVec(BinaryWriter bw, float[] v) { bw.Write(v.Length); foreach (var x in v) bw.Write(x); }
        protected static float[] ReadVec(BinaryReader br) { int n = br.ReadInt32(); var v = new float[n]; for (int i = 0; i < n; i++) v[i] = br.ReadSingle(); return v; }
    }

    // ===================================================================== entropia cruzada
    public class CemLearner : PopulationLearner
    {
        public override string AlgorithmName => "Entropia cruzada";
        public override int PreferredPopulation => 32;     // 16 variantes x 2 intentos cada una
        public const int EpisodesPerCandidate = 2;
        float[] mean, std;
        float[][] batch;
        public float eliteFrac = 0.25f, extraNoise = 0.2f;
        double bestRecent = double.NegativeInfinity; int stagnant, roundsWithoutSuccess, restarts;

        public CemLearner(int seed, int obsSize = WorldEnv.ObsSize) : base(seed, new[] { obsSize, 12, 6 })
        {
            int n = shape.ParamCount; mean = new float[n]; std = new float[n];
            for (int i = 0; i < n; i++) std[i] = 0.8f;
        }

        protected override float[] Champion() => (float[])mean.Clone();
        protected override float[] SampleCandidate(int i)
        {
            int k = PreferredPopulation / EpisodesPerCandidate;
            if (i == 0 || batch == null)
            {
                batch = new float[k][];
                for (int c = 0; c < k; c++)
                {
                    if (c == 0 && UpdatesDone > 0) { batch[c] = (float[])mean.Clone(); continue; }  // la media actual tambien compite
                    var v = new float[mean.Length];
                    for (int j = 0; j < v.Length; j++) v[j] = mean[j] + std[j] * (float)Mlp.Gauss(rng);
                    batch[c] = v;
                }
            }
            return batch[i % k];
        }

        protected override void Learn(AttemptResult[] results)
        {
            int k = PreferredPopulation / EpisodesPerCandidate;
            int n = Math.Min(k, results.Length);
            // aptitud = media de sus intentos (distintos inicios): evita premiar la suerte
            var fit = new double[n];
            for (int i = 0; i < results.Length; i++) fit[i % k] += results[i].ret / EpisodesPerCandidate;
            int ne = Math.Max(2, (int)Math.Round(n * eliteFrac));
            var order = Enumerable.Range(0, n).OrderByDescending(i => fit[i]).Take(ne).ToArray();
            for (int j = 0; j < mean.Length; j++)
            {
                double m = 0; foreach (var i in order) m += batch[i][j]; m /= ne;
                double sd = 0; foreach (var i in order) sd += (batch[i][j] - m) * (batch[i][j] - m); sd = Math.Sqrt(sd / ne);
                mean[j] = (float)m; std[j] = (float)Math.Max(0.12, sd + extraNoise);
            }
            extraNoise = Math.Max(0.02f, extraNoise * 0.98f);
            // estancamiento: si no mejora en 60 rondas, se vuelve a explorar con mas amplitud
            double best = fit[order[0]];
            if (best > bestRecent + 0.05) { bestRecent = best; stagnant = 0; }
            else if (++stagnant >= 60) { for (int j = 0; j < std.Length; j++) std[j] = Math.Max(std[j], 0.6f); extraNoise = 0.2f; stagnant = 0; bestRecent = double.NegativeInfinity; }
            // reinicio completo de la busqueda si en 150 rondas nadie ha llegado (atrapada en un optimo local)
            if (results.Any(r => r.success)) roundsWithoutSuccess = 0;
            else if (++roundsWithoutSuccess >= 150)
            {
                for (int j = 0; j < mean.Length; j++) { mean[j] = 0.3f * (float)Mlp.Gauss(rng); std[j] = 0.8f; }
                extraNoise = 0.2f; roundsWithoutSuccess = 0; restarts++;
            }
            LastUpdateInfo = $"Entropia cruzada: ronda {UpdatesDone + 1}, elite {ne}/{n} variantes (2 intentos cada una), mejor {best:F2}" + (restarts > 0 ? $", busqueda reiniciada {restarts} veces" : "");
        }

        public override void Write(BinaryWriter bw) { bw.Write("CEM"); bw.Write(UpdatesDone); bw.Write(extraNoise); WriteVec(bw, mean); WriteVec(bw, std); }
        public override void Read(BinaryReader br)
        {
            if (br.ReadString() != "CEM") throw new InvalidDataException("No es un cerebro CEM");
            UpdatesDone = br.ReadInt32(); extraNoise = br.ReadSingle(); mean = ReadVec(br); std = ReadVec(br);
        }
    }

    // ===================================================================== genetico
    public class GeneticLearner : PopulationLearner
    {
        public override string AlgorithmName => "Algoritmo genetico";
        public override int PreferredPopulation => 30;
        float[][] population;
        float[] champion;
        public int elite = 4; public float mutationRate = 0.12f, mutationStd = 0.25f;

        public GeneticLearner(int seed, int obsSize = WorldEnv.ObsSize) : base(seed, new[] { obsSize, 16, 6 })
        {
            population = new float[PreferredPopulation][];
            for (int i = 0; i < population.Length; i++)
            {
                var m = new Mlp(shape.sizes, rng, 1f);
                population[i] = m.Flatten();
            }
            champion = population[0];
        }

        protected override float[] Champion() => champion;
        protected override float[] SampleCandidate(int i) => population[i % population.Length];

        protected override void Learn(AttemptResult[] results)
        {
            int n = Math.Min(results.Length, population.Length);
            // con varias pasadas por conductor (Taller) cuenta la media: asi no gana el que tuvo suerte una vez
            int pasadas = Math.Max(1, results.Length / population.Length);
            var fit = new double[n]; for (int i = 0; i < n; i++) { for (int q = 0; q < pasadas; q++) fit[i] += results[i + q * population.Length].ret; fit[i] /= pasadas; }
            var order = Enumerable.Range(0, n).OrderByDescending(i => fit[i]).ToArray();
            champion = (float[])current[order[0]].Clone();
            var next = new float[population.Length][];
            for (int e = 0; e < elite && e < n; e++) next[e] = (float[])current[order[e]].Clone();
            int top = Math.Max(2, n * 3 / 10);
            for (int i = elite; i < next.Length; i++)
            {
                var a = current[order[rng.Next(top)]]; var b = current[order[rng.Next(top)]];
                var child = new float[a.Length];
                for (int k = 0; k < a.Length; k++)
                {
                    child[k] = rng.NextDouble() < 0.5 ? a[k] : b[k];
                    if (rng.NextDouble() < mutationRate) child[k] += mutationStd * (float)Mlp.Gauss(rng);
                }
                next[i] = child;
            }
            population = next;
            LastUpdateInfo = $"Genetico: generacion {UpdatesDone + 1}, mejor {fit[order[0]]:F2}, elite {elite}";
        }

        public override void Write(BinaryWriter bw)
        {
            bw.Write("GA"); bw.Write(UpdatesDone); WriteVec(bw, champion); bw.Write(population.Length);
            foreach (var p in population) WriteVec(bw, p);
        }
        public override void Read(BinaryReader br)
        {
            if (br.ReadString() != "GA") throw new InvalidDataException("No es un cerebro genetico");
            UpdatesDone = br.ReadInt32(); champion = ReadVec(br); int n = br.ReadInt32();
            population = new float[n][]; for (int i = 0; i < n; i++) population[i] = ReadVec(br);
        }
    }
}
