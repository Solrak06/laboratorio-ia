// Ejecucion visible de intentos: Run (uno), Run automatico (hasta conseguir el objetivo) y prueba del campeon.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public enum RunMode { Parado, Run, Automatico, Prueba, Repeticion }

    /// Repeticion de un intento del laboratorio: por decision, la luz y (x, y, rumbo, v, giro, estado) de cada copia.
    public class LabReplay
    {
        public int agents; public bool test; public int attempt;
        public readonly List<float[]> frames = new List<float[]>();
        public readonly List<float> times = new List<float>();   // segundos simulados de cada fotograma (la lava depende de ellos)
        public const int Stride = 6;
    }

    public class RunController : MonoBehaviour
    {
        public Session session;
        public LevelView view;
        public Func<CharacterKind, GameObject> agentPrefab;
        public BrainLook look;   // aspecto del cerebro guardado que se usa (null = original)
        public Material shadowMat, lineMat;
        public Sfx sfx;
        public RunMode mode = RunMode.Parado;
        public float speed = 1f;          // multiplicador de tiempo simulado
        public bool turbo;                // simula sin dibujar cada intento (time-lapse)
        public int maxVisibleAgents = 30;
        public readonly List<AgentView> agents = new List<AgentView>();
        public event Action<AttemptLog> AttemptFinished;
        public event Action GoalReached;
        public event Action<AttemptLog> FirstTestPassed;
        bool firstPassShown, resumeAuto;
        /// El intento actual no se dibuja (Turbo, o "solo pruebas" durante el entrenamiento automatico).
        public bool Hidden => mode == RunMode.Automatico && (turbo || (Settings.OnlyTests && !session.currentIsTest));
        public event Action<string, Color> Banner;
        public AttemptLog lastLog;
        public string status = "Pulsa Entrenar. Al principio se mueve al azar.";
        double accumulator;
        bool wasRed;
        readonly Stopwatch budget = new Stopwatch();
        public long decisionsTotal;
        public float simSecondsTotal;

        public bool Busy => mode != RunMode.Parado;
        public bool AttemptActive => session != null && session.attemptRunning;

        public void Bind(Session s)
        {
            Stop();
            session = s;
            ClearAgents();
            firstPassShown = s.history.Any(h => h.test && h.successes >= Math.Ceiling(s.testPassFraction * h.agents));
            status = s.trainingAttempts == 0 ? "Pulsa Entrenar. Al principio se mueve al azar."
                                             : $"Cerebro cargado: {s.trainingAttempts} intentos de entrenamiento.";
        }

        public void ClearAgents()
        {
            foreach (var a in agents) { if (a) { if (a.trail) Destroy(a.trail.gameObject); Destroy(a.gameObject); } }
            agents.Clear();
        }

        void EnsureAgents(int n)
        {
            int visible = Mathf.Min(n, maxVisibleAgents);
            if (agents.Count == visible && agents.Count > 0 && agents[0].kind == session.spec.kind) return;
            ClearAgents();
            var colors = new[] { new Color(0.94f, 0.48f, 0.13f), new Color(0.17f, 0.70f, 0.66f), new Color(0.55f, 0.4f, 0.85f), new Color(0.95f, 0.75f, 0.2f) };
            for (int i = 0; i < visible; i++)
                agents.Add(AgentView.Create(session.spec.kind, agentPrefab(session.spec.kind), view.root, shadowMat, lineMat, colors[i % colors.Length], look));
        }

        // ------------------------------------------------------------------ ordenes de los botones
        public void RunOnce()
        {
            if (session == null || Busy || finishing != null) return;
            if (session.learner is PpoLearner ppo) ppo.UpdateEveryAttempt = true;
            mode = RunMode.Run;
            BeginAttempt(true);
        }

        public void RunAuto()
        {
            if (session == null) return;
            if (mode == RunMode.Automatico) { Stop(); return; }
            if (finishing != null) return;
            if (session.learner is PpoLearner ppo) ppo.UpdateEveryAttempt = true;
            session.goalReached = false; session.consecutiveTestSuccesses = 0;
            mode = RunMode.Automatico;
            if (!session.attemptRunning) BeginAttempt(true);
        }

        public void RunChampion()
        {
            if (session == null || Busy || finishing != null) return;
            mode = RunMode.Prueba;
            BeginAttempt(false, single: true);
        }

        public void Stop()
        {
            if (session != null && session.attemptRunning)
            {
                // un intento a medias no se usa para aprender (no seria un intento completo)
                session.attemptRunning = false;
            }
            mode = RunMode.Parado;
            status = "Detenido.";
        }

        int SlotsFor(bool explore, bool single)
        {
            // varias copias a la vez (se ven todas, la primera resaltada); los cerebros de poblacion prueban una variante por copia
            session.testAgents = Settings.Copies;
            return Settings.Copies;
        }

        /// Numero del intento que se ve (al detener a medias se conserva; el siguiente Run repite ese numero).
        public int shownAttempt;

        void BeginAttempt(bool explore, bool single = false)
        {
            if (explore) shownAttempt = session.trainingAttempts + 1;
            int slots = SlotsFor(explore, single);
            session.StartAttempt(slots, explore);
            session.testEvery = Settings.TestEvery;
            EnsureAgents(slots);
            bool hidden = Hidden;
            int display = Settings.TestDisplay;
            for (int i = 0; i < agents.Count; i++)
            {
                agents[i].PushState(session.envs[i], true);
                // en las pruebas solo se ve al cerebro al mando (las demas partidas de la prueba se juegan sin dibujarse);
                // al entrenar, las copias se ven semitransparentes para distinguir al protagonista
                agents[i].gameObject.SetActive(!(hidden && Settings.OnlyTests && !turbo) && !(display == 2 && i > 0) && (explore || i == 0));
                agents[i].SetDim(display == 1 && i > 0);
                if (agents[i].trail) agents[i].trail.gameObject.SetActive(agents[i].gameObject.activeSelf);
            }
            // al principio el cerebro es casi aleatorio: el agente "duda"
            if (explore && session.trainingAttempts < 3 && agents.Count > 0) agents[0].ShowEmote("fx_duda", 1.6f);
            accumulator = 0; wasRed = false;
            rec = new LabReplay { agents = session.envs.Length, test = !explore, attempt = session.trainingAttempts + (explore ? 1 : 0) };
            RecordFrame();
            int n = session.trainingAttempts + (explore ? 1 : 0);
            status = explore ? (session.learner.IsPopulationBased ? $"Intento {n}: {slots} copias prueban variantes del cerebro"
                                                                   : slots > 1 ? $"Intento {n}: {slots} copias exploran a la vez (acciones con azar); el cerebro aprende de todas al terminar"
                                                                               : $"Intento {n}: el agente explora (acciones con azar) y aprende al terminar")
                             : slots > 1 ? $"Prueba sin exploración: se ve al cerebro al mando; la prueba son {slots} partidas con inicios distintos (las demás no se dibujan)"
                                         : "Prueba sin exploración: ¿lo ha conseguido de verdad?";
        }

        // ------------------------------------------------------------------ bucle
        void Update()
        {
            if (session == null) return;
            float dt = Time.deltaTime;
            if (mode == RunMode.Repeticion) { UpdateReplay(dt); return; }
            PollFinishing();
            if (session.attemptRunning && finishing == null)
            {
                double decisionDt = WorldEnv.Dt * WorldEnv.DecisionPeriod;
                if (Hidden)
                {
                    // time-lapse: tantos pasos como quepan en ~14 ms por fotograma
                    budget.Restart();
                    while (budget.ElapsedMilliseconds < 14 && session.attemptRunning)
                    {
                        if (StepOne(false)) { EndAttempt(); break; }
                    }
                    SyncViews(true);
                }
                else
                {
                    accumulator += dt * speed;
                    int guard = 0;
                    while (accumulator >= decisionDt && session.attemptRunning && guard++ < 400)
                    {
                        accumulator -= decisionDt;
                        if (StepOne(true)) { EndAttempt(); break; }
                    }
                }
            }
            float f = session.attemptRunning && !Hidden ? Mathf.Clamp01((float)(accumulator / (WorldEnv.Dt * WorldEnv.DecisionPeriod))) : 1f;
            foreach (var a in agents) if (a.gameObject.activeSelf) { a.Animate(f, dt, Mathf.Max(1, speed)); a.ShowTrail(Settings.ShowTrails); }
            view.Tick(dt * Mathf.Max(1f, speed), session.envs.Length > 0 ? session.envs[0] : null);
        }

        /// Una decision para todos. Devuelve true si el intento ha terminado.
        LabReplay rec;
        /// Repeticion de la primera prueba superada (se ofrece en el aviso).
        public LabReplay passReplay;

        void RecordFrame()
        {
            if (rec == null) return;
            var envs = session.envs;
            var f = new float[1 + envs.Length * LabReplay.Stride];
            f[0] = envs.Length > 0 && envs[0].lightRed ? 1 : 0;
            for (int i = 0; i < envs.Length; i++)
            {
                var e = envs[i]; int o = 1 + i * LabReplay.Stride;
                f[o] = (float)e.x; f[o + 1] = (float)e.y; f[o + 2] = (float)e.heading; f[o + 3] = (float)e.v; f[o + 4] = (float)e.w;
                f[o + 5] = !e.done ? 0 : e.success ? 1 : e.eliminated ? 2 : 3;
            }
            rec.frames.Add(f);
            rec.times.Add(envs.Length > 0 ? (float)envs[0].simTime : 0f);
        }

        bool StepOne(bool render)
        {
            bool finished = session.StepDecision();
            RecordFrame();
            decisionsTotal += session.envs.Length;
            simSecondsTotal += (float)(WorldEnv.Dt * WorldEnv.DecisionPeriod);
            if (render) SyncViews(false);
            var e0 = session.envs[0];
            if (e0.level.mode == GameMode.LuzRojaVerde && render)
            {
                if (e0.lightRed && !wasRed)
                {
                    sfx?.Red(); Banner?.Invoke("¡LUZ ROJA!", new Color(0.86f, 0.2f, 0.15f));
                    for (int i = 0; i < agents.Count && i < session.envs.Length; i++)
                        if (!session.envs[i].done && System.Math.Abs(session.envs[i].v) > 0.3) agents[i].ShowEmote("fx_alerta", 1.0f);
                }
                else if (!e0.lightRed && wasRed) sfx?.Green();
                wasRed = e0.lightRed;
            }
            return finished;
        }

        void SyncViews(bool snap)
        {
            for (int i = 0; i < agents.Count && i < session.envs.Length; i++)
            {
                var e = session.envs[i];
                agents[i].PushState(e, snap);
                if (e.done && agents[i].state == AgentView.State.Activo)
                    agents[i].SetOutcome(e.success ? AgentView.State.Meta : e.eliminated ? AgentView.State.Eliminado : AgentView.State.Tiempo);
            }
        }

        // Cerrar el intento (y aprender) en otro hilo para que la pantalla no se congele.
        System.Threading.Tasks.Task<AttemptLog> finishing; bool finishingHidden;
        public bool Working => finishing != null;

        void EndAttempt()
        {
            if (finishing != null) return;
            finishingHidden = Hidden;
            var s = session;
            finishing = System.Threading.Tasks.Task.Run(() => s.FinishAttempt());
        }

        void PollFinishing()
        {
            if (finishing == null || !finishing.IsCompleted) return;
            var t = finishing; finishing = null;
            if (t.IsFaulted) { UnityEngine.Debug.LogException(t.Exception); mode = RunMode.Parado; status = "Error: " + t.Exception?.GetBaseException().Message; return; }
            EndAttemptContinue(t.Result, finishingHidden);
        }

        void EndAttemptContinue(AttemptLog log, bool wasHidden)
        {
            lastLog = log;
            AttemptFinished?.Invoke(log);
            bool passed = log.test && log.successes >= Math.Ceiling(session.testPassFraction * log.agents);
            if (passed && !firstPassShown && Settings.PauseOnFirstPass && (mode == RunMode.Automatico || mode == RunMode.Prueba))
            {
                // la primera prueba superada se detiene y se avisa (aunque sea en automatico)
                firstPassShown = true;
                passReplay = rec;
                resumeAuto = mode == RunMode.Automatico;
                mode = RunMode.Parado;
                status = $"¡Primera prueba superada tras {session.trainingAttempts} intentos! ({log.successes}/{log.agents} llegaron)";
                sfx?.Success();
                FirstTestPassed?.Invoke(log);
                return;
            }
            if (!wasHidden)
            {
                if (log.test)
                {
                    // la prueba se supera con el porcentaje exigido de partidas, no con que llegue alguna
                    bool ok = log.successes >= Math.Ceiling(session.testPassFraction * log.agents);
                    if (ok) sfx?.Success(); else sfx?.Fail();
                    Banner?.Invoke(ok ? "¡PRUEBA SUPERADA!" : (log.agents > 1 ? $"PRUEBA NO SUPERADA ({log.successes}/{log.agents})" : "PRUEBA NO SUPERADA"), ok ? new Color(0.24f, 0.65f, 0.35f) : new Color(0.8f, 0.27f, 0.2f));
                }
                else if (log.successes > 0) { sfx?.Success(); Banner?.Invoke("¡META!", new Color(0.24f, 0.65f, 0.35f)); }
                else if (log.eliminated > 0) { sfx?.Fail(); Banner?.Invoke("ELIMINADO", new Color(0.8f, 0.27f, 0.2f)); }
                else { sfx?.Fail(); Banner?.Invoke("TIEMPO AGOTADO", new Color(0.55f, 0.5f, 0.45f)); }
            }
            if (session.goalReached && mode == RunMode.Automatico)
            {
                mode = RunMode.Parado;
                status = $"¡Objetivo conseguido en el intento {session.goalReachedAtAttempt}! (superó {session.requiredTestSuccesses} pruebas seguidas sin exploración)";
                sfx?.Success();
                GoalReached?.Invoke();
                return;
            }
            if (log.test && mode == RunMode.Automatico && Settings.StopAtTest > 0 && session.testAttempts == Settings.StopAtTest)
            {
                mode = RunMode.Parado;
                status = $"Parado en el examen {session.testAttempts}, como pediste en Ajustes. Pulsa Entrenar para seguir.";
                return;
            }
            switch (mode)
            {
                case RunMode.Run:
                case RunMode.Prueba:
                    mode = RunMode.Parado;
                    status = log.test
                        ? $"Prueba: {log.successes}/{log.agents} llegaron. {(log.successes == log.agents ? "El cerebro ya resuelve el nivel." : "Aún no es fiable.")}"
                        : $"Intento {log.attempt} terminado: {Outcome(log)}. {session.learner.LastUpdateInfo}";
                    if (!log.test) sfx?.Learn();
                    break;
                case RunMode.Automatico:
                    bool test = session.ShouldTestAfter(log);
                    BeginAttempt(!test);
                    break;
            }
        }

        // ------------------------------------------------------------------ repeticion
        LabReplay playing; int playFrame; double playAcc; float playHold; WorldEnv[] ghosts;
        /// Segundo simulado que se esta mostrando en la repeticion (con la fraccion entre decisiones).
        public float ReplayTime
        {
            get
            {
                if (playing == null || playing.times.Count == 0) return 0;
                float t0 = playing.times[Math.Min(playFrame, playing.times.Count - 1)];
                bool last = playFrame >= playing.frames.Count - 1;
                return last ? t0 : t0 + (float)(playAcc);
            }
        }

        public void PlayReplay(LabReplay r)
        {
            if (r == null || r.frames.Count == 0 || finishing != null) return;
            if (session.attemptRunning) session.attemptRunning = false;
            playing = r; playFrame = 0; playAcc = 0; playHold = 0;
            mode = RunMode.Repeticion;
            EnsureAgents(r.agents);
            ghosts = new WorldEnv[r.agents];
            for (int i = 0; i < ghosts.Length; i++) ghosts[i] = new WorldEnv(session.spec, session.level, 1);
            ApplyReplayFrame(0, true);
            status = $"Repetición: {(r.test ? "prueba sin exploracion" : "intento")} {r.attempt} ({r.agents} copias)";
        }

        void ApplyReplayFrame(int k, bool snap)
        {
            var f = playing.frames[k];
            for (int i = 0; i < ghosts.Length && i < agents.Count; i++)
            {
                var g = ghosts[i]; int o = 1 + i * LabReplay.Stride;
                g.x = f[o]; g.y = f[o + 1]; g.heading = f[o + 2]; g.v = f[o + 3]; g.w = f[o + 4]; g.lightRed = f[0] > 0.5f;
                g.simTime = k < playing.times.Count ? playing.times[k] : k * WorldEnv.Dt * WorldEnv.DecisionPeriod;
                agents[i].PushState(g, snap);
                int st = (int)f[o + 5];
                if (st != 0 && agents[i].state == AgentView.State.Activo)
                    agents[i].SetOutcome(st == 1 ? AgentView.State.Meta : st == 2 ? AgentView.State.Eliminado : AgentView.State.Tiempo);
            }
            if (snap) for (int i = 0; i < agents.Count; i++) { agents[i].gameObject.SetActive(!(Settings.TestDisplay == 2 && i > 0) && (!playing.test || i == 0)); agents[i].SetDim(Settings.TestDisplay == 1 && i > 0); }
        }

        void UpdateReplay(float dt)
        {
            double decisionDt = WorldEnv.Dt * WorldEnv.DecisionPeriod;
            if (playFrame < playing.frames.Count - 1)
            {
                bool redBefore = playing.frames[playFrame][0] > 0.5f;
                playAcc += dt * speed;
                while (playAcc >= decisionDt && playFrame < playing.frames.Count - 1) { playAcc -= decisionDt; ApplyReplayFrame(++playFrame, false); }
                bool redNow = playing.frames[playFrame][0] > 0.5f;
                if (session.level.mode == GameMode.LuzRojaVerde && redNow != redBefore)
                {
                    if (redNow) { sfx?.Red(); Banner?.Invoke("¡LUZ ROJA!", new Color(0.86f, 0.2f, 0.15f)); } else sfx?.Green();
                }
            }
            else if ((playHold += dt) > 2.2f) { mode = RunMode.Parado; playing = null; status = "Fin de la repetición."; return; }
            float f = playFrame < playing.frames.Count - 1 ? Mathf.Clamp01((float)(playAcc / decisionDt)) : 1f;
            foreach (var a in agents) if (a.gameObject.activeSelf) { a.Animate(f, dt, Mathf.Max(1, speed)); a.ShowTrail(Settings.ShowTrails); }
            view.Tick(dt * Mathf.Max(1f, speed), ghosts.Length > 0 ? ghosts[0] : null);
        }

        /// Tras el aviso de la primera prueba superada: sigue en automatico si lo estaba.
        public void Resume()
        {
            if (!resumeAuto || session == null) return;
            resumeAuto = false;
            if (session.goalReached) return;
            mode = RunMode.Automatico;
            BeginAttempt(true);
        }

        public static string Outcome(AttemptLog l)
        {
            if (l.agents == 1) return l.successes > 0 ? "llegó a la meta" : l.eliminated > 0 ? "eliminado" : "se acabó el tiempo";
            return $"{l.successes}/{l.agents} llegaron, {l.eliminated} eliminados, {l.timeouts} sin tiempo";
        }
    }
}
