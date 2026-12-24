// Ejecucion visible de la arena: Run (un intento), Run automatico (hasta el objetivo), evaluacion congelada
// y reproduccion de repeticiones. Se dibuja la partida 0 de cada intento; las demas se simulan a la vez.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public enum ArenaRunMode { Parado, Run, Automatico, Repeticion }

    public class ArenaController : MonoBehaviour
    {
        public ArenaView view;
        public Sfx sfx;
        public MatchSession session;
        public JimmyProgram jimmy;               // solo en el episodio de Jimmy
        public ArenaTemplate template;
        public string templateId = "";
        public ArenaRunMode mode = ArenaRunMode.Parado;
        public float speed = 1f;
        public bool turbo;                       // time-lapse: no dibuja cada intento
        public bool onlyTests;                   // automatico: los intentos de entrenamiento no se dibujan; las pruebas si
        public string status = "Pulsa Entrenar. Al principio se mueve al azar.";
        public event Action<MatchLog> AttemptFinished;
        public event Action<MatchLog> FirstTestPassed;
        public event Action GoalReached;
        public event Action<string> StageChanged;
        public event Action<ArenaReplay> MatchShown;
        public event Action<string, Color> Banner;
        public bool firstTestPassedShown;
        public readonly List<ArenaReplay> recentShown = new List<ArenaReplay>();   // ultimas partidas vistas (para guardar tomas)
        public bool recording;                   // el estudio de video esta grabando
        public bool pauseOnFirstPass = true;
        /// Repeticion de la primera prueba superada (se ofrece en el aviso).
        public ArenaReplay passReplay;

        // dibujo
        ArenaFrame prevF, curF; bool haveFrames; double acc;
        bool shownDone, attemptVisible; float outcomeHold;
        readonly Stopwatch budget = new Stopwatch();
        public long decisionsTotal;

        // repeticion
        public ArenaReplay replay; float replayT; public bool replayLoop = true;

        public bool Busy => mode != ArenaRunMode.Parado && mode != ArenaRunMode.Repeticion;
        public ArenaEnv Shown => session != null && session.envs.Length > 0 ? session.envs[0] : null;

        public void Bind(MatchSession s, JimmyProgram j, ArenaTemplate t, string id)
        {
            Stop();
            session = s; jimmy = j; template = t; templateId = id;
            firstTestPassedShown = s.history.Any(h => h.test && h.wins >= Math.Ceiling(s.testPassFraction * h.matches));
            status = s.trainingAttempts == 0 ? "Pulsa Entrenar. Al principio se mueve al azar." : $"Cerebro cargado: {s.trainingAttempts} intentos.";
        }

        public void RunOnce()
        {
            if (session == null || Busy || Working) return;
            StopReplay();
            foreach (var b in session.brains) if (b is PpoLearner p) p.UpdateEveryAttempt = true;
            mode = ArenaRunMode.Run;
            Begin(true);
        }

        public void RunAuto()
        {
            if (session == null) return;
            if (mode == ArenaRunMode.Automatico) { Stop(); return; }
            if (Working) return;
            StopReplay();
            if (jimmy != null && jimmy.Finished) { status = "Jimmy ya ha completado el episodio (vence a los tres). Puedes evaluar o grabar."; return; }
            mode = ArenaRunMode.Automatico;
            if (!session.attemptRunning) Begin(true);
        }

        public void Stop()
        {
            if (Working) { cancelWorker = true; try { worker.Wait(2000); } catch { } }
            worker = null;
            if (session != null && session.attemptRunning) session.attemptRunning = false;   // un intento a medias no se usa
            if (mode != ArenaRunMode.Repeticion) mode = ArenaRunMode.Parado;
            status = "Detenido.";
        }

        /// Numero del intento que se ve (al detener a medias se conserva; el siguiente Run repite ese numero).
        public int shownAttempt;

        void Begin(bool explore)
        {
            if (explore) shownAttempt = session.trainingAttempts + 1;
            session.recordShown = true;   // siempre se graba la partida visible (para tomas y repeticiones)
            if (explore && jimmy != null) jimmy.BeforeTrainingAttempt();
            if (session.trainingParallel != Settings.Copies) session.SetCopies(Settings.Copies);
            session.StartAttempt(session.ParallelFor(explore), explore);
            RebuildViewIfNeeded();
            attemptVisible = !(mode == ArenaRunMode.Automatico && (turbo || (onlyTests && explore)));
            haveFrames = false; shownDone = false; outcomeHold = 0; acc = 0;
            var e0 = session.envs[0];
            for (int i = 0; i < view.actors.Count && i < e0.bodies.Count; i++) view.SetKind(i, e0.bodies[i].kind.id);
            view.ResetActors();
            prevF = curF = e0.Capture(); haveFrames = true;
            int n = session.trainingAttempts + (explore ? 1 : 0);
            string rival = e0.rivalNow != null ? $" · rival: {ArenaKind.All[e0.rivalNow].nombre.ToLower()}" : "";
            int copies = session.envs.Length;
            status = explore ? (copies > 1 ? $"Intento {n}: {copies} copias juegan a la vez con exploración (se ve la primera); aprende de todas al terminar{rival}" : $"Intento {n}: una partida con exploración; aprende al terminar{rival}")
                             : (copies > 1 ? $"Prueba sin exploración: {copies} partidas (se ve la primera), no aprende{rival}" : $"Prueba sin exploración (una partida, no aprende){rival}");
        }

        /// Si el intento usa otra configuracion (repaso de una etapa con otros participantes), rehace la vista.
        void RebuildViewIfNeeded()
        {
            var c = session.envs.Length > 0 ? session.envs[0].cfg : session.cfg;
            if (view.layout == null || view.layout.kinds.Length != c.kinds.Length || view.layout.mode != c.mode) view.Build(ArenaLayout.From(c), view.scenario);
        }

        // ---------------------------------------------------------------- trabajo en segundo plano
        // El final de cada intento (terminar las demas partidas, aprender, repaso del episodio) se hace en otro hilo:
        // la pantalla sigue animando el desenlace y no hay parones.
        System.Threading.Tasks.Task<FinishResult> worker;
        volatile bool cancelWorker;
        class FinishResult { public MatchLog log; public string stageMsg; public bool canceled; }
        public bool Working => worker != null && !worker.IsCompleted;
        const float HoldSeconds = 0.9f;

        void StartWorker()
        {
            if (Working) return;
            cancelWorker = false;
            var s = session; var j = jimmy;
            worker = System.Threading.Tasks.Task.Run(() =>
            {
                var r = new FinishResult();
                while (!s.StepDecision()) { if (cancelWorker) { r.canceled = true; return r; } decisionsTotal += s.envs.Length; }
                if (cancelWorker || !s.attemptRunning) { r.canceled = true; return r; }
                r.log = s.FinishAttempt();
                if (j != null && r.log.test)
                {
                    string before = j.Rival; bool wasFinished = j.Finished;
                    if (j.TryAdvance())
                    {
                        if (j.Finished && !wasFinished) r.stageMsg = $"¡Episodio completado! Jimmy {j.def.goalWord} (repaso: {string.Join(", ", j.lastReview.Select(e => $"{j.def.StageName(e.rival)} {e.Summary}"))}).";
                        else if (j.consolidating) r.stageMsg = $"Repaso: olvido detectado en «{j.RivalName}». Se entrena centrado en esa etapa.";
                        else r.stageMsg = $"Etapa «{j.def.StageName(before)}» superada. Siguiente: {j.RivalName}.";
                    }
                }
                return r;
            });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (mode == ArenaRunMode.Repeticion && replay != null) { UpdateReplay(dt); view.Tick(dt); return; }
            if (session == null) return;
            if (worker != null)
            {
                // esperando al hilo de fondo: se sigue viendo el desenlace (o el time-lapse)
                outcomeHold += dt;
                if (!attemptVisible && session.envs.Length > 0) { try { prevF = curF; curF = session.envs[0].Capture(); } catch { } }
                if (worker.IsCompleted && (outcomeHold >= HoldSeconds / Mathf.Max(1f, speed * 0.5f) || !attemptVisible))
                {
                    var w = worker; worker = null;
                    if (w.IsFaulted) { UnityEngine.Debug.LogException(w.Exception); status = "Error en el entrenamiento: " + w.Exception?.GetBaseException().Message; mode = ArenaRunMode.Parado; }
                    else if (!w.Result.canceled) AfterFinish(w.Result);
                }
            }
            else if (session.attemptRunning)
            {
                if (!attemptVisible) { outcomeHold = 0; StartWorker(); }   // intento oculto: entero en segundo plano
                else if (!shownDone)
                {
                    double decisionDt = ArenaEnv.Dt * ArenaEnv.DecisionPeriod;
                    acc += dt * speed;
                    int guard = 0;
                    while (acc >= decisionDt && session.attemptRunning && !shownDone && guard++ < 200)
                    {
                        acc -= decisionDt;
                        prevF = curF;
                        bool fin = StepOne();
                        curF = session.envs[0].Capture();
                        if (session.envs[0].done || fin) { OnShownDone(); shownDone = true; }
                    }
                    if (shownDone) { outcomeHold = 0; StartWorker(); }
                }
            }
            float k = attemptVisible && !shownDone ? Mathf.Clamp01((float)(acc / (ArenaEnv.Dt * ArenaEnv.DecisionPeriod))) : 1f;
            if (haveFrames) view.Show(prevF, curF, k, dt, Mathf.Max(1, speed));
            view.Tick(dt);
        }

        bool StepOne()
        {
            if (!session.attemptRunning) return true;
            bool fin = session.StepDecision();
            decisionsTotal += session.envs.Length;
            return fin;
        }

        void OnShownDone()
        {
            if (shownDone) return;
            var e0 = session.envs[0];
            shownDone = true;
            view.SetOutcome(e0.winnerTeam);
            var rep = ArenaReplay.From(e0, session.currentIsTest ? "prueba" : "entrenamiento", templateId, -1, session.trainingAttempts + (session.currentIsTest ? 0 : 1));
            recentShown.Add(rep); if (recentShown.Count > 40) recentShown.RemoveAt(0);
            MatchShown?.Invoke(rep);
            int me = Math.Max(0, Array.IndexOf(e0.cfg.controllers, "cerebro"));
            if (attemptVisible)
            {
                // exito o fracaso segun el objetivo del cerebro (agotar el tiempo = derrota salvo si el objetivo es sobrevivir)
                bool ok = e0.Success(me);
                string obj = e0.ObjectiveOf(me);
                string okText = obj == "sobrevivir" ? "¡SOBREVIVE!" : obj == "no_perder" ? "¡NO PIERDE!" : "¡GANA!";
                string koText = e0.winnerTeam == -1 && e0.endReason.Contains("tiempo") ? "SE ACABÓ EL TIEMPO" : "PIERDE";
                if (ok) { sfx?.Success(); Banner?.Invoke(session.currentIsTest ? "PRUEBA: " + okText : okText, new Color(0.24f, 0.65f, 0.35f)); }
                else { sfx?.Fail(); Banner?.Invoke(koText, new Color(0.8f, 0.27f, 0.2f)); }
            }
        }

        /// Ya en el hilo principal: avisos, objetivo y siguiente intento.
        void AfterFinish(FinishResult r)
        {
            var log = r.log;
            AttemptFinished?.Invoke(log);
            if (r.stageMsg != null) StageChanged?.Invoke(r.stageMsg);
            bool passed = log.test && log.wins >= Math.Ceiling(session.testPassFraction * log.matches);
            if (passed && !firstTestPassedShown && pauseOnFirstPass)
            {
                firstTestPassedShown = true;
                // repeticion de la prueba superada: la partida visible si la gano; si no, la primera ganada de la prueba
                int me = Math.Max(0, Array.IndexOf(session.envs[0].cfg.controllers, "cerebro"));
                var won = session.envs.FirstOrDefault(e => e.record && e.Success(me)) ?? session.envs[0];
                passReplay = ArenaReplay.From(won, "prueba superada", templateId, -1, session.trainingAttempts);
                bool wasAuto = mode == ArenaRunMode.Automatico;
                mode = ArenaRunMode.Parado;
                resumeAuto = wasAuto;
                status = $"Primera prueba superada tras {session.trainingAttempts} intentos.";
                FirstTestPassed?.Invoke(log);
                return;
            }
            bool goal = jimmy != null ? jimmy.Finished : session.goalReached;
            if (goal && mode == ArenaRunMode.Automatico)
            {
                mode = ArenaRunMode.Parado;
                status = jimmy != null ? $"¡Episodio completado en {session.trainingAttempts} intentos!" : $"¡Objetivo conseguido en el intento {session.goalReachedAtAttempt}!";
                GoalReached?.Invoke();
                return;
            }
            if (log.test && log.matches > 1 && attemptVisible)
            {
                bool ok = log.wins >= Math.Ceiling(session.testPassFraction * log.matches);
                Banner?.Invoke(ok ? $"¡PRUEBA SUPERADA! ({log.wins}/{log.matches})" : $"PRUEBA NO SUPERADA ({log.wins}/{log.matches})", ok ? new Color(0.24f, 0.65f, 0.35f) : new Color(0.8f, 0.27f, 0.2f));
            }
            if (log.test && mode == ArenaRunMode.Automatico && Settings.StopAtTest > 0 && session.testAttempts == Settings.StopAtTest)
            {
                mode = ArenaRunMode.Parado;
                status = $"Parado en el examen {session.testAttempts}, como pediste en Ajustes. Pulsa Entrenar para seguir.";
                return;
            }
            switch (mode)
            {
                case ArenaRunMode.Run:
                    mode = ArenaRunMode.Parado;
                    status = log.test ? $"Prueba: V/E/D {log.wins}/{log.draws}/{log.losses}" : $"Intento {log.attempt}: V/E/D {log.wins}/{log.draws}/{log.losses} en {log.matches} partidas. {session.brains[0].LastUpdateInfo}";
                    break;
                case ArenaRunMode.Automatico:
                    Begin(!session.ShouldTestAfter(log));
                    break;
            }
        }

        bool resumeAuto;
        /// Tras el aviso de primera prueba superada: continua donde estaba (si era automatico, sigue).
        public void Resume()
        {
            if (resumeAuto && !Working) { resumeAuto = false; mode = ArenaRunMode.Automatico; Begin(true); }
        }

        // --------------------------------------------------------------- repeticiones
        public void PlayReplay(ArenaReplay r, bool loop = true)
        {
            Stop();
            replay = r; replayT = 0; replayLoop = loop;
            mode = ArenaRunMode.Repeticion;
            if (view.layout == null || view.layout.kinds.Length != r.kinds.Length || view.layout.mode != r.arenaMode) view.Build(ArenaLayout.From(r), view.scenario);
            for (int i = 0; i < r.kinds.Length; i++) view.SetKind(i, r.kinds[i]);
            view.ResetActors();
            status = $"Repetición: {r.mode} · {r.rival} · {r.result} ({r.duration:F1} s) · semilla {r.seed}";
        }

        public void StopReplay() { if (mode == ArenaRunMode.Repeticion) { mode = ArenaRunMode.Parado; replay = null; } }

        void UpdateReplay(float dt)
        {
            replayT += dt * speed;
            if (replay.frames.Count < 2) return;
            float end = replay.frames[replay.frames.Count - 1].t;
            if (replayT > end + 2.2f)
            {
                if (!replayLoop) { mode = ArenaRunMode.Parado; return; }
                replayT = 0; view.ResetActors();
            }
            ShowReplayAt(view, replay, replayT, dt, speed);
        }

        /// Dibuja una repeticion en el instante t (segundos de simulacion). Tambien lo usa el editor de video.
        public static void ShowReplayAt(ArenaView v, ArenaReplay r, float t, float dt, float simSpeed)
        {
            var fr = r.frames;
            int i = FrameIndex(r, t);
            var a = fr[i]; var b = fr[Mathf.Min(i + 1, fr.Count - 1)];
            float k = b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 1f;
            v.Show(a, b, k, dt, simSpeed);
            if (t >= fr[fr.Count - 1].t) v.SetOutcome(r.winnerTeam);
        }

        public static int FrameIndex(ArenaReplay r, float t)
        {
            var fr = r.frames;
            int lo = 0, hi = fr.Count - 1;
            if (t <= fr[0].t) return 0;
            if (t >= fr[hi].t) return hi;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (fr[m].t <= t) lo = m; else hi = m; }
            return lo;
        }
    }
}
