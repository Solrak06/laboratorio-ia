// Pantalla de la arena: plantillas multiagente (sumo, futbol, pilla-pilla...) y el episodio 01 de Jimmy.
using System;
using System.Collections.Generic;
using System.Linq;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        public ArenaView arenaView;
        public ArenaController arena;
        JimmyProgram jimmy;
        ArenaTemplate arenaTemplate;
        string arenaScenario = "laboratorio";
        string arenaCam = "general";
        bool cleanMode, arenaDrawerOpen;
        VisualElement arenaHud, arenaStats, arenaDrawer, arenaUiRoot, cleanExit, overlayRival, overlayStage;
        Label aHudAttempt, aHudSub, aHudTime, aHudScore, aStatus, aStatAttempts, aStatWins, aStatGoal, aStageLabel, recLabel, overlayRivalName, overlayRivalDesc, overlayStageText;
        Button aRunBtn, aAutoBtn, aEvalBtn, aResetBtn, recBtn, onlyTestsBtn;
        LineChart aChart;
        VisualElement aEvalBox, aCkBox, aStageBox, aNotesBox;
        readonly Dictionary<string, Button> aSpeedBtns = new Dictionary<string, Button>(), aCamBtns = new Dictionary<string, Button>();
        readonly List<ArenaReplay> recordedClips = new List<ArenaReplay>();
        Vector3 camPosS; Quaternion camRotS; bool camInit;

        void EnsureArena()
        {
            if (arenaView != null) return;
            arenaView = new GameObject("ArenaVista").AddComponent<ArenaView>();
            arenaView.prefab = n => prefabMap.TryGetValue(n, out var g) ? g : null;
            arenaView.tileMat = tileMat; arenaView.lineMat = lineMat; arenaView.shadowMat = shadowMat; arenaView.startMat = startMat; arenaView.finishMat = finishMat;
            arena = gameObject.AddComponent<ArenaController>();
            arena.view = arenaView; arena.sfx = sfx;
            arena.Banner += ShowArenaBanner;
            HookMusicArena();
            arena.AttemptFinished += _ => { if (screen == Screen.Arena) RefreshArenaStats(); };
            arena.FirstTestPassed += ShowFirstPassArena;
            arena.GoalReached += () => { RefreshArenaStats(); SaveArena(); ShowArenaBanner(jimmy != null ? "¡EPISODIO COMPLETADO!" : "¡OBJETIVO CONSEGUIDO!", new Color(0.24f, 0.6f, 0.34f)); };
            arena.StageChanged += msg => { Toast(msg); RefreshArenaStats(); SaveArena(); };
            arena.MatchShown += rep => { if (arena.recording) { rep.template = arena.templateId; StudioStore.SaveTake(rep); recordedClips.Add(rep); } };
        }

        // ----------------------------------------------------------------- selector de plantillas
        public void ShowArenaTemplates()
        {
            var m = Modal("Plantillas de arena", wide: true);
            Ui.Text("Partidas con varios participantes. Los que dicen «aprende» usan aprendizaje por refuerzo real dentro del juego; los «programados» siguen reglas fijas y se declaran como tales.", "t-small", m);
            var scroll = new ScrollView(); scroll.style.maxHeight = 470; m.Add(scroll);
            var grid = Ui.El("row", scroll.contentContainer); grid.style.flexWrap = Wrap.Wrap; grid.style.alignItems = Align.FlexStart;
            string pick = "ep:jimmy-sumo";
            var cards = new Dictionary<string, VisualElement>();
            void Card(string id, string title, string desc, string who, bool experimental)
            {
                var c = Ui.El("exp-card", grid); c.style.width = 250; c.style.marginRight = 10; c.style.marginBottom = 10;
                var body = Ui.El("exp-body", c);
                Ui.Text(title, "exp-title", body).style.fontSize = 16;
                Ui.Text(desc, "exp-desc", body);
                Ui.Text(who, "t-tiny t-orange", body).style.marginTop = 4;
                if (experimental) Ui.Text("experimental: aprendizaje sin verificar del todo", "pill", body).style.marginTop = 4;
                c.RegisterCallback<ClickEvent>(e => { pick = id; sfx.Click(); foreach (var kv in cards) kv.Value.EnableInClassList("exp-card-on", kv.Key == id); });
                cards[id] = c;
                if (id == pick) c.AddToClassList("exp-card-on");
            }
            string pick0 = pick;
            foreach (var e in Episodes.All)
                Card("ep:" + e.id, $"JIMMY · Episodio {e.number} — {e.title}", $"{e.subtitle}. Etapas: {string.Join(" → ", e.stages.Select(x => x.name))}. Puntos de control, evaluacion congelada y tomas para el video.", "Jimmy aprende (PPO) · rivales programados", false);
            foreach (var t in ArenaTemplates.All)
            {
                string who = $"{BrainInfo.For(t.brain1).title.Split(' ')[0]} aprende" + (t.brain2.HasValue ? $" · {BrainInfo.For(t.brain2.Value).title.Split(' ')[0]} aprende" : " · rivales programados");
                Card(t.id, t.title, t.description, who, t.experimental);
            }
            var row = Ui.El("row", m); row.style.marginTop = 12;
            string pickScen = arenaScenario;
            ScenarioPicker(row, pickScen, id => pickScen = id, compact: true);
            Ui.El("fill", row);
            Ui.Btn("Abrir", () =>
            {
                sfx.Click(); arenaScenario = pickScen; CloseModal();
                if (pick.StartsWith("ep:")) OpenJimmy(Episodes.Get(pick.Substring(3))); else EnterArena(ArenaTemplates.All.First(t => t.id == pick));
            }, "btn btn-primary btn-big", "icono_play", row);
        }

        void OpenJimmy(EpisodeDef def = null)
        {
            def ??= Episodes.Sumo;
            var saved = StudioStore.LoadJimmy(def, out var err);
            if (err != null) Toast("No se pudo cargar el Jimmy guardado: " + err);
            if (saved != null)
            {
                var m = Modal($"Jimmy · Episodio {def.number}");
                Ui.Text($"Hay un Jimmy guardado: {saved.session.trainingAttempts} intentos, etapa: {saved.RivalName}{(saved.Finished ? " (episodio completado)" : "")}, {saved.checkpoints.Count} puntos de control.", "t-body", m);
                var row = Ui.El("row", m); row.style.marginTop = 14; row.style.justifyContent = Justify.FlexEnd;
                Ui.Btn("Empezar de cero", () => Confirm("¿Empezar un Jimmy nuevo?", "Se sustituye el guardado (las tomas ya grabadas se conservan).", () => { jimmy = new JimmyProgram(def, Environment.TickCount & 0xFFFF); EnterArena(null); }), "btn", null, row).style.marginRight = 8;
                Ui.Btn("Continuar", () => { CloseModal(); jimmy = saved; EnterArena(null); }, "btn btn-primary", "icono_play", row);
                return;
            }
            jimmy = new JimmyProgram(def, Environment.TickCount & 0xFFFF);
            EnterArena(null);
        }

        /// t = null -> episodio de Jimmy.
        void EnterArena(ArenaTemplate t)
        {
            EnsureArena();
            if (session != null && save != null) Store.SaveSession(save, session);
            run.Stop(); run.ClearAgents(); editor.active = false;
            foreach (var a in menuAgents) if (a) { Destroy(a.trail.gameObject); Destroy(a.gameObject); }
            menuAgents.Clear();
            if (view.root) view.root.gameObject.SetActive(false);
            arenaTemplate = t;
            if (t != null) jimmy = null;
            MatchSession s = jimmy != null ? jimmy.session : new MatchSession(t.make(), t.brain1, t.brain2, Environment.TickCount & 0xFFFF);
            s.SetCopies(Settings.Copies);
            var cfg = s.cfg;
            arenaView.gameObject.SetActive(true);
            arenaView.look0 = activeBrain != null && activeBrain.family == "arena" ? activeBrain.look : null;
            arenaView.Build(ArenaLayout.From(cfg), arenaScenario);
            cam.backgroundColor = Scenery.Background(arenaScenario, false);
            if (jimmy != null)
            {
                // obstaculos editados con el editor de escenario (se guardan por episodio)
                var ov = MapEdits.Get(jimmy.def.id);
                if (!MapEdits.Same(ov, jimmy.boxOverride)) { jimmy.boxOverride = ov; jimmy.ApplyStage(); arenaView.Build(ArenaLayout.From(s.cfg), arenaScenario); }
                cfg = s.cfg;
            }
            arena.Bind(s, jimmy, t, jimmy != null ? jimmy.def.id : t.id);
            screen = Screen.Arena;
            rig.ambient = false; rig.userControl = true;
            ClearScreen();
            BuildArenaUi();
            SetArenaCam(cfg.mode == ArenaMode.Sumo || cfg.mode == ArenaMode.SumoGrupal ? "general" : "libre");
            float ext = cfg.mode == ArenaMode.Sumo || cfg.mode == ArenaMode.SumoGrupal ? ArenaView.RingVisualRadius * cfg.ringRadius / 3f : Mathf.Max(cfg.halfX, cfg.mode == ArenaMode.Carrera ? cfg.raceLength / 2 : cfg.halfY);
            rig.viewportHint = new Rect(0.01f, 0.11f, 0.98f, 0.81f);
            rig.Frame(ext, ext, true);
            // muestra la posicion inicial
            var preview = new ArenaEnv(cfg, 1); preview.Reset(); var f = preview.Capture();
            arenaView.Show(f, f, 1, 0, 1);
            RefreshArenaStats();
        }

        void LeaveArena()
        {
            if (sceneEditing) LeaveSceneEdit(false);
            arena?.Stop(); arena?.StopReplay();
            SaveArena();
            if (arenaView) { arenaView.Clear(); arenaView.gameObject.SetActive(false); }
            if (view.root) view.root.gameObject.SetActive(true);
            cleanMode = false; rig.enabled = true;
        }

        void SaveArena()
        {
            SaveActiveBrain();
            if (jimmy == null) return;
            try { StudioStore.SaveJimmy(jimmy); } catch (Exception e) { Toast("No se pudo guardar: " + e.Message); }
        }

        // ----------------------------------------------------------------- interfaz
        void BuildArenaUi()
        {
            var s = arena.session;
            arenaUiRoot = Ui.El("screen col", screenLayer); arenaUiRoot.pickingMode = PickingMode.Ignore;
            var top = Ui.El("topbar", arenaUiRoot);
            Ui.Btn("", () => { sfx.Click(); ShowArenaPause(); }, "icon-btn", "icono_anterior", top).style.marginLeft = 0;
            var logo = Ui.El("row", top); logo.style.marginLeft = 12;
            Ui.Text(jimmy != null ? "JIMMY" : "Arena", "logo", logo).style.fontSize = 22;
            Ui.Text(jimmy != null ? $" · Episodio {jimmy.def.number}" : "", "logo logo-ia", logo).style.fontSize = 22;
            var title = Ui.Text(jimmy != null ? jimmy.def.title : s.cfg.title, "t-small", top); title.style.marginLeft = 14; title.style.maxWidth = 240;
            top.RegisterCallback<GeometryChangedEvent>(e => { var v = e.newRect.width < 1500 ? DisplayStyle.None : DisplayStyle.Flex; if (title.style.display != v) title.style.display = v; });   // en ventanas estrechas no cabe
            Ui.El("fill", top).pickingMode = PickingMode.Ignore;
            // quien aprende y quien esta programado (declarado)
            var who = Ui.El("row", top);
            for (int i = 0; i < s.cfg.kinds.Length; i++)
            {
                string ctrl = s.cfg.controllers[i];
                if (i > 0 && s.cfg.kinds.Take(i).Contains(s.cfg.kinds[i]) && s.cfg.controllers.Take(i).Contains(ctrl)) continue;
                if (jimmy != null && i > 1) continue;   // episodios: el cerebro y la etapa actual (sin llenar la barra)
                bool learns = ctrl == "cerebro" || ctrl == "cerebro2";
                var kind = learns ? s.brainKinds[ctrl == "cerebro" ? 0 : 1] : CharacterKind.Cubo;
                string name = ArenaKind.All[s.cfg.kinds[i]].nombre;
                var chip = Ui.Text(learns ? $"{name} aprende" : $"{name} programado", learns ? "pill pill-orange" : "pill", who);
                if (!learns && ScriptedRivals.Description.TryGetValue(ctrl, out var d)) Ui.Hint(chip, hintLayer, d);
                else if (learns) Ui.Hint(chip, hintLayer, BrainInfo.For(kind).tagline);
                if (i == 1 && jimmy != null) { aStageLabel = chip; }
            }
            Ui.El("fill", top).pickingMode = PickingMode.Ignore;
            var editScene = Ui.Btn("Escenario", () => { sfx.Click(); EnterSceneEdit(); }, "btn", "icono_matraz", top); editScene.style.marginRight = 8;
            Ui.Hint(editScene, hintLayer, "Editar escenario: fondo, suelo y (en tanques, escondite y apocalipsis) los obstáculos.");
            recBtn = Ui.Btn("GRABAR", ToggleRecording, "btn rec-big", null, top); recBtn.style.marginRight = 10;
            Ui.El("rec-dot", recBtn).SendToBack();
            recLabel = recBtn.Q<Label>();
            Ui.Hint(recBtn, hintLayer, "Graba las partidas que se ven (repeticiones exactas de la simulación). Al detener se abre el editor de vídeo.");
            Ui.Btn("Estudio de vídeo", () => { sfx.Click(); OpenStudioPicker(); }, "btn btn-teal", "icono_pantalla", top).style.marginRight = 8;
            Ui.Btn("Guardar", () => { SaveArena(); sfx.Click(); Toast(jimmy != null ? "Jimmy guardado (cerebro, puntos de control e historial)" : "Las plantillas de arena no guardan el cerebro todavía"); }, "btn", "icono_guardar", top);
            var themeBtn = Ui.Btn("", () => { Settings.DarkMode = !Settings.DarkMode; ApplyTheme(); cam.backgroundColor = Scenery.Background(arenaScenario, false); }, "icon-btn", "icono_luna", top);
            Ui.Hint(themeBtn, hintLayer, "Modo claro / oscuro");
            Ui.Btn("", ToggleFullscreen, "icon-btn", "icono_pantalla", top);
            Ui.El("fill", arenaUiRoot).pickingMode = PickingMode.Ignore;

            // barra inferior: grupos con titulo (entrenamiento, velocidad, camara) y el estado en su propia linea
            var bottomWrap = Ui.El("", arenaUiRoot); bottomWrap.style.marginLeft = 14; bottomWrap.style.marginRight = 14; bottomWrap.style.marginBottom = 12;
            var bp = Ui.Panel(bottomWrap, "panel-tight glass");
            var strip = Ui.El("strip bar-groups", bp);
            VisualElement Group(string title, VisualElement parent)
            {
                var g = Ui.El("bar-group", parent);
                Ui.Text(title, "bar-group-title", g);
                return Ui.El("row", g);
            }
            var gTrain = Group("Entrenamiento", strip);
            aAutoBtn = Ui.Btn("Entrenar", () => { sfx.Click(); if (arena.Busy) arena.Stop(); else arena.RunAuto(); }, "btn btn-primary btn-big", "icono_play", gTrain); aAutoBtn.style.marginRight = 8;
            Ui.Hint(aAutoBtn, hintLayer, jimmy != null ? "Un intento tras otro. Cada etapa acaba cuando aprueba 3 exámenes seguidos; luego pasa a la siguiente." : "Un intento tras otro hasta que apruebe 3 exámenes seguidos.");
            aRunBtn = Ui.Btn("Un intento", () => { sfx.Click(); arena.RunOnce(); }, "btn", null, gTrain); aRunBtn.style.marginRight = 6;
            Ui.Hint(aRunBtn, hintLayer, "Juega una vez y aprende de lo que ha pasado, gane o pierda.");
            if (jimmy != null)
            {
                aEvalBtn = Ui.Btn("Examen", () => { sfx.Click(); ShowEvaluation(); }, "btn", null, gTrain); aEvalBtn.style.marginRight = 6;
                Ui.Hint(aEvalBtn, hintLayer, "Sin azar y sin aprender, en todas las etapas: lo que sabe de verdad.");
            }
            var askBrain = Ui.Btn(s.brains.Length > 1 ? $"Cerebros ({s.brains.Length})" : "Cerebro", () => { sfx.Click(); ShowSceneBrains(); }, "btn", "icono_ayuda", gTrain);
            askBrain.style.marginRight = 6;
            Ui.Hint(askBrain, hintLayer, s.brains.Length > 1 ? "Consultar los cerebros de esta escena: qué han aprendido, sus resultados y cómo aprenden." : "Consultar el cerebro de esta escena: qué ha aprendido, sus resultados y cómo aprende.");
            aResetBtn = Ui.Btn("Cerebro nuevo", () => Confirm("¿Empezar con un cerebro nuevo?", "El cerebro vuelve a empezar al azar." + (jimmy != null ? " Jimmy vuelve a la primera etapa (las tomas grabadas se conservan)." : "") + (activeBrain != null ? $" El cerebro guardado «{activeBrain.name}» no se toca: el nuevo sera de un solo uso." : ""), () =>
            {
                arena.Stop();
                activeBrain = null;   // un cerebro nuevo no sobrescribe el guardado: pasa a ser de un solo uso
                if (jimmy != null) { jimmy = new JimmyProgram(jimmy.def, Environment.TickCount & 0xFFFF); EnterArena(null); }
                else EnterArena(arenaTemplate);
            }), "btn", "icono_cerebro", gTrain);
            var speeds = Group("Velocidad", strip);
            foreach (var (lbl, val) in new[] { ("x1", 1f), ("x4", 4f), ("x16", 16f), ("Turbo", -1f) })
            {
                var v = val;
                aSpeedBtns[lbl] = Ui.Btn(lbl, () => { arena.turbo = v < 0; if (v > 0) arena.speed = v; RefreshArenaSpeed(); }, "btn chip-btn seg", null, speeds);
            }
            var cams = Group("Cámara", strip);
            foreach (var (id, lbl) in new[] { ("general", "General"), ("tres-cuartos", "3/4"), ("jimmy", jimmy != null ? "Jimmy" : "Agente"), ("rival", "Rival"), ("libre", "Libre") })
            {
                var cid = id;
                aCamBtns[id] = Ui.Btn(lbl, () => SetArenaCam(cid), "btn chip-btn seg", null, cams);
            }
            Ui.Hint(aCamBtns["libre"], hintLayer, "Cámara libre: botón derecho gira, central desplaza, rueda acerca.");
            var clean = Ui.Btn("Modo limpio", () => SetCleanMode(true), "btn chip-btn", "icono_ojo", cams);
            clean.style.marginLeft = 10;
            Ui.Hint(clean, hintLayer, "Oculta la interfaz para grabar la pantalla (Esc o el botón de la esquina para volver).");
            aStatus = Ui.Text("", "t-small bar-status", bp);

            // tarjetas
            arenaHud = Ui.El("hud-card", screenLayer); arenaHud.style.position = Position.Absolute; arenaHud.style.left = 14; arenaHud.style.top = 72; arenaHud.pickingMode = PickingMode.Ignore;
            aHudAttempt = Ui.Text("INTENTO 0", "hud-attempt", arenaHud);
            aHudSub = Ui.Text("", "hud-sub", arenaHud);
            aHudTime = Ui.Text("", "t-small", arenaHud);
            aHudScore = Ui.Text("", "t-h2", arenaHud);
            Ui.Text(BrainLabel(), "t-tiny", arenaHud).style.marginTop = 4;
            arenaStats = Ui.El("hud-card", screenLayer); arenaStats.style.position = Position.Absolute; arenaStats.style.right = 14; arenaStats.style.top = 72;
            var sc = Ui.El("stat-chip", arenaStats);
            var s1 = Ui.El("col", sc); Ui.Text("Intentos", "stat-k", s1); aStatAttempts = Ui.Text("0", "stat-v", s1);
            var s2 = Ui.El("col", sc); Ui.Text("Victorias (ult. 5)", "stat-k", s2); aStatWins = Ui.Text("—", "stat-v stat-v-teal", s2);
            var s3 = Ui.El("col", sc); Ui.Text(jimmy != null ? "Etapa" : "Objetivo", "stat-k", s3); aStatGoal = Ui.Text("pendiente", "t-h3", s3);
            var det = Ui.Btn("Detalles", ToggleArenaDrawer, "btn", "icono_cerebro", sc);
            Ui.Hint(det, hintLayer, "Gráfica, etapas, evaluaciones, puntos de control y ajustes del entrenamiento.");
            BuildArenaDrawer();
            banner = Ui.Text("", "banner", screenLayer); banner.style.position = Position.Absolute; banner.style.alignSelf = Align.Center;
            banner.style.top = new Length(30, LengthUnit.Percent); banner.style.opacity = 0; banner.pickingMode = PickingMode.Ignore;
            // salida del modo limpio
            cleanExit = Ui.Btn("", () => SetCleanMode(false), "icon-btn", "icono_ojo", screenLayer);
            cleanExit.style.position = Position.Absolute; cleanExit.style.right = 10; cleanExit.style.top = 10; cleanExit.style.opacity = 0.35f;
            cleanExit.style.display = DisplayStyle.None;
            RefreshArenaSpeed();
        }

        void BuildArenaDrawer()
        {
            arenaDrawer = Ui.El("drawer", screenLayer); arenaDrawer.style.bottom = 158;
            var dp = Ui.Panel(arenaDrawer, "glass"); dp.parent.style.flexGrow = 1; dp.style.flexGrow = 1;
            var head = Ui.El("drawer-head", dp);
            Ui.Text("Detalles", "t-h2", head);
            Ui.Btn("", ToggleArenaDrawer, "icon-btn", "icono_siguiente", head);
            var scroll = new ScrollView(ScrollViewMode.Vertical); scroll.style.flexGrow = 1; dp.Add(scroll); scroll.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible; scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var c = scroll.contentContainer;
            var s = arena.session;
            Ui.Text("Progreso", "section-title", c);
            aChart = new LineChart { emptyText = "Aún sin intentos. Pulsa Entrenar." };
            aChart.style.width = new Length(100, LengthUnit.Percent); c.Add(aChart);
            Ui.Text("Naranja: fracción de partidas ganadas en cada intento de entrenamiento. Turquesa: última prueba sin exploración. Puntos: pruebas superadas.", "t-tiny", c);
            if (jimmy != null)
            {
                Ui.Text("Etapas", "section-title", c).style.marginTop = 10;
                aStageBox = Ui.El("col", c);
                Ui.Text("Evaluación congelada", "section-title", c).style.marginTop = 10;
                aEvalBox = Ui.El("col", c);
                Ui.Btn("Evaluar ahora (20 partidas por rival)", () => ShowEvaluation(), "btn btn-teal", "icono_estrella", c).style.marginTop = 4;
                Ui.Text("Puntos de control", "section-title", c).style.marginTop = 10;
                aCkBox = Ui.El("col", c);
                Ui.Btn("Guardar punto de control", () => { jimmy.SaveCheckpoint("manual"); SaveArena(); RefreshArenaStats(); Toast("Punto de control guardado"); }, "btn", "icono_guardar", c).style.marginTop = 4;
                aNotesBox = Ui.El("col", c);
            }
            Ui.Text("Ajustes del entrenamiento", "section-title", c).style.marginTop = 12;
            var te = new SliderInt("Prueba cada (intentos)", 1, 40) { value = s.testEvery, showInputField = true };
            te.RegisterValueChangedCallback(e => s.testEvery = e.newValue); c.Add(te);
            Ui.Text("Menos pruebas = mas intentos por minuto; mas pruebas = se detecta antes cuando ya lo ha conseguido.", "t-tiny", c);
            var stopAt = new SliderInt("Parar el automático en la prueba nº", 0, 200) { value = Settings.StopAtTest, showInputField = true };
            stopAt.RegisterValueChangedCallback(e => Settings.StopAtTest = e.newValue); c.Add(stopAt);
            Ui.Text($"0 = no se detiene. Pruebas hechas en esta escena: {s.testAttempts}.", "t-tiny", c);
            // objetivo del mapa (fijo en cada escena) y cuanto vale cada final
            var ocfg = s.testCfg ?? s.cfg;
            var obox = Ui.El("warn", c);
            Ui.Text("Objetivo: " + ocfg.objectiveText, "t-h3", obox);
            Ui.Text(ocfg.timeoutIsSuccess ? $"Éxito: aguantar hasta el final ({ocfg.rewardWin:+0.#}) · fracaso: que te pillen ({ocfg.rewardLoss:0.#})"
                                          : $"Victoria {ocfg.rewardWin:+0.#} · derrota grande {ocfg.rewardLoss:0.#} · derrota media, se acaba el tiempo ({ocfg.rewardTimeout:0.#})", "t-tiny", obox);
            Ui.Text("Al terminar cada intento el cerebro aprende tanto de los exitos como de las derrotas.", "t-tiny", c);
            var spd = new Slider("Importancia de ganar rápido", 0, 1) { value = s.cfg.speedImportance, showInputField = true };
            spd.RegisterValueChangedCallback(e => { s.cfg.speedImportance = e.newValue; if (s.testCfg != null) s.testCfg.speedImportance = e.newValue; });
            c.Add(spd);
            Ui.Text("Recompensa extra por ganar antes: 1 + importancia x (1 - tiempo/limite). 0 = da igual cuanto tarde.", "t-tiny", c);
            var pause = new Toggle("Parar y avisar la primera vez que supera una prueba") { value = arena.pauseOnFirstPass };
            pause.RegisterValueChangedCallback(e => arena.pauseOnFirstPass = e.newValue); c.Add(pause);
            if (jimmy != null)
            {
                var mix = new Toggle("Mezclar rivales ya superados (contra el olvido)") { value = jimmy.mixPrevious };
                mix.style.display = jimmy.def.mixable ? DisplayStyle.Flex : DisplayStyle.None;
                mix.RegisterValueChangedCallback(e => { jimmy.mixPrevious = e.newValue; jimmy.notes.Add($"Intento {s.trainingAttempts}: mezcla de rivales {(e.newValue ? "activada" : "desactivada")}."); if (!arena.Busy) jimmy.ApplyStage(); });
                c.Add(mix);
                var help = new Toggle("Ayuda declarada (ver explicación debajo)") { value = jimmy.shaping };
                help.RegisterValueChangedCallback(e => { jimmy.shaping = e.newValue; jimmy.notes.Add($"Intento {s.trainingAttempts}: ayuda declarada {(e.newValue ? "ACTIVADA" : "desactivada")}."); if (!arena.Busy) jimmy.ApplyStage(); });
                c.Add(help);
                Ui.Text("La ayuda es recompensa basada en potencial (no cambia que estrategia es la mejor). " + jimmy.def.helpText + " Las pruebas y evaluaciones miden solo victorias, empates y derrotas.", "t-tiny", c);
                var stageDd = new DropdownField("Etapa actual", jimmy.Stages.Select(r => jimmy.def.StageName(r)).ToList(), jimmy.stage);
                stageDd.RegisterValueChangedCallback(e => { if (arena.Busy) { Toast("Deten el entrenamiento para cambiar de etapa"); return; } jimmy.SetStage(stageDd.index); jimmy.notes.Add($"Intento {s.trainingAttempts}: etapa cambiada a mano a {jimmy.Rival}."); RefreshArenaStats(); });
                c.Add(stageDd);
            }
            Ui.Text("Escenario", "section-title", c).style.marginTop = 12;
            ScenarioPicker(c, arenaScenario, id => { arenaScenario = id; var lay = arenaView.layout; arenaView.Build(lay, arenaScenario); cam.backgroundColor = Scenery.Background(arenaScenario, false); });
            Ui.Text("Tomas", "section-title", c).style.marginTop = 12;
            Ui.Btn("Guardar la última partida vista como toma", () =>
            {
                var last = arena.recentShown.LastOrDefault();
                if (last == null) { Toast("Aún no se ha visto ninguna partida"); return; }
                StudioStore.SaveTake(last); Toast($"Toma guardada: {last.rival} · {last.result} · {last.duration:F1} s");
            }, "btn", "icono_guardar", c);
            arenaDrawer.style.display = DisplayStyle.None;
        }

        void ToggleArenaDrawer()
        {
            arenaDrawerOpen = !arenaDrawerOpen;
            arenaDrawer.style.display = arenaDrawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
            arenaStats.style.right = arenaDrawerOpen ? 368 : 14;
            rig.viewportHint = new Rect(0.01f, 0.11f, arenaDrawerOpen ? 0.75f : 0.98f, 0.81f);
            if (arenaDrawerOpen) RefreshArenaStats();
        }

        void SetArenaCam(string id)
        {
            arenaCam = id; camInit = false;
            rig.enabled = id == "libre";
            if (id == "libre") { cam.fieldOfView = 34; rig.userControl = true; }
            else cam.lensShift = Vector2.zero;
            foreach (var kv in aCamBtns) kv.Value.EnableInClassList("btn-on", kv.Key == id);
        }

        void SetCleanMode(bool on)
        {
            cleanMode = on;
            var d = on ? DisplayStyle.None : DisplayStyle.Flex;
            arenaUiRoot.style.display = d; arenaHud.style.display = d; arenaStats.style.display = d;
            arenaDrawer.style.display = !on && arenaDrawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
            cleanExit.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void ToggleRecording()
        {
            sfx.Click();
            if (!arena.recording)
            {
                recordedClips.Clear(); arena.recording = true;
                recLabel.text = "DETENER (0)"; recBtn.AddToClassList("rec-on");
                if (!arena.Busy) arena.RunAuto();   // grabar = grabar la escena seguida: empieza a correr si estaba parada
                Toast("Grabando la escena completa (sin interfaz). Pulsa DETENER para editarla: cámaras, angulos y filtro.");
            }
            else
            {
                arena.recording = false; recBtn.RemoveFromClassList("rec-on"); recLabel.text = "GRABAR";
                if (recordedClips.Count == 0) { Toast("No se grabó ninguna partida. Pulsa Entrenar mientras grabas."); return; }
                arena.Stop();
                OpenStudio(recordedClips.ToList(), null, continuous: true);
            }
        }

        void RefreshArenaSpeed()
        {
            foreach (var kv in aSpeedBtns) kv.Value.EnableInClassList("btn-on", kv.Key == "Turbo" ? arena.turbo : !arena.turbo && Mathf.Approximately(arena.speed, float.Parse(kv.Key.Substring(1))));
        }

        void ShowArenaBanner(string text, Color c)
        {
            if (banner == null || cleanMode || (arena.turbo && arena.mode == ArenaRunMode.Automatico)) return;
            banner.text = text; banner.style.color = c; banner.style.opacity = 1.3f;
            banner.style.scale = new Scale(new Vector3(1.25f, 1.25f, 1));
            banner.schedule.Execute(() => banner.style.scale = new Scale(Vector3.one)).StartingIn(90);
        }

        void UpdateArena()
        {
            if (arena == null || arena.session == null || aHudAttempt == null) return;
            if (firstPassReplayLog != null && arena.mode != ArenaRunMode.Repeticion) { var fl = firstPassReplayLog; firstPassReplayLog = null; ShowFirstPassArena(fl); }
            var s = arena.session;
            bool test = s.attemptRunning && s.currentIsTest;
            int n = Math.Max(arena.shownAttempt, s.trainingAttempts);
            aHudAttempt.text = arena.mode == ArenaRunMode.Repeticion ? "REPETICIÓN" : test ? "PRUEBA" : $"INTENTO {n}";
            int nCop = s.envs.Length;
            aHudSub.text = arena.mode == ArenaRunMode.Repeticion ? arena.replay?.mode : s.attemptRunning ? (test ? (nCop > 1 ? $"prueba · {nCop} partidas sin exploración" : "prueba · sin exploración · no aprende") : (nCop > 1 ? $"{nCop} copias a la vez · aprende al terminar" : "una partida · aprende al terminar")) : (arena.mode == ArenaRunMode.Parado ? "pulsa Entrenar" : "");
            var e = arena.Shown;
            if (e != null && s.attemptRunning && arena.mode != ArenaRunMode.Repeticion)
            {
                aHudTime.text = $"tiempo {e.time:F1} / {e.cfg.timeLimit:F0} s" + (e.rivalNow != null ? $" · rival: {ArenaKind.All[e.rivalNow].nombre.ToLower()}" : "");
                bool points = e.cfg.mode == ArenaMode.Futbol || e.cfg.mode == ArenaMode.Pilla || e.cfg.mode == ArenaMode.Quesos;
                if (points)
                {
                    int p1 = 0, p2 = 0;
                    foreach (var b in e.bodies) { if (b.team == 0) p1 += b.points; else p2 += b.points; }
                    aHudScore.text = $"{p1} - {p2}";
                }
                else if (e.cfg.mode == ArenaMode.Boxeo && e.bodies.Count > 1) aHudScore.text = $"Vida {e.bodies[0].hp:F0} - {e.bodies[1].hp:F0}";
                else if (e.cfg.mode == ArenaMode.Escondite) aHudScore.text = e.time < e.cfg.prepTime ? $"El buscador cuenta: {e.cfg.prepTime - e.time:F0}..." : e.bodies[0].seen ? "¡TE VE!" : "escondido";
                else if (e.cfg.mode == ArenaMode.Apocalipsis) aHudScore.text = $"Salida a {e.GeoDistance(e.bodies[0].x, e.bodies[0].y):F1} m";
                else aHudScore.text = "";
            }
            else if (arena.mode == ArenaRunMode.Repeticion && arena.replay != null) { aHudTime.text = $"{arena.replay.rival} · {arena.replay.result}"; aHudScore.text = ""; }
            else { aHudTime.text = ""; aHudScore.text = ""; }
            aStatus.text = arena.status + (arena.turbo && arena.mode == ArenaRunMode.Automatico ? $"  ·  Turbo: {arena.decisionsTotal:N0} decisiones" : "");
            aAutoBtn.Q<VisualElement>(className: "icon").style.backgroundImage = new StyleBackground(Tex(arena.Busy ? "icono_pausa" : "icono_play")); aRunBtn.SetEnabled(!arena.Busy);
            aAutoBtn.Q<Label>().text = arena.Busy ? "Parar" : "Entrenar";
            aResetBtn.SetEnabled(!arena.Busy);
            aEvalBtn?.SetEnabled(!arena.Busy);
            if (arena.recording) { recLabel.text = $"DETENER ({recordedClips.Count})"; recBtn.style.opacity = 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)); } else recBtn.style.opacity = 1f;
            if (banner != null && banner.resolvedStyle.opacity > 0) banner.style.opacity = Mathf.Max(0, banner.resolvedStyle.opacity - Time.unscaledDeltaTime * 0.8f);
        }

        void LateUpdateArenaCamera()
        {
            if (screen != Screen.Arena || arenaCam == "libre" || arenaView == null || arenaView.actors.Count == 0) return;
            var (pos, rot, fov) = StudioCam.Pose(arenaCam, arenaView, cam.aspect, 1f, 0);
            if (!camInit) { camPosS = pos; camRotS = rot; camInit = true; }
            float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 4f);
            camPosS = Vector3.Lerp(camPosS, pos, k); camRotS = Quaternion.Slerp(camRotS, rot, k);
            cam.transform.SetPositionAndRotation(camPosS, camRotS); cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, k);
        }

        void LateUpdate() { if (!studioExporting && screen != Screen.Estudio) LateUpdateArenaCamera(); }

        void RefreshArenaStats()
        {
            if (aStatAttempts == null || arena?.session == null) return;
            var s = arena.session;
            aChart.values.Clear(); aChart.values2.Clear(); aChart.markers.Clear();
            float lastTest = 0;
            foreach (var h in s.history)
            {
                if (h.test) { lastTest = h.wins / (float)Math.Max(1, h.matches); if (aChart.values.Count > 0 && h.wins >= Math.Ceiling(s.testPassFraction * h.matches)) aChart.markers.Add(aChart.values.Count - 1); continue; }
                aChart.values.Add(h.wins / (float)Math.Max(1, h.matches)); aChart.values2.Add(lastTest);
            }
            if (aChart.values.Count > 300)
            {
                int k = (int)Math.Ceiling(aChart.values.Count / 300.0);
                var v1 = aChart.values.Select((v, i) => (v, i)).GroupBy(t => t.i / k).Select(g => g.Average(t => t.v)).ToList();
                var v2 = aChart.values2.Select((v, i) => (v, i)).GroupBy(t => t.i / k).Select(g => g.Average(t => t.v)).ToList();
                var mk = aChart.markers.Select(m => m / k).Distinct().ToList();
                aChart.values.Clear(); aChart.values.AddRange(v1); aChart.values2.Clear(); aChart.values2.AddRange(v2); aChart.markers.Clear(); aChart.markers.AddRange(mk);
            }
            aChart.grid = Settings.DarkMode ? new Color(0.3f, 0.26f, 0.23f) : new Color(0.92f, 0.88f, 0.82f);
            aChart.Refresh();
            aStatAttempts.text = s.trainingAttempts.ToString();
            var train = s.history.Where(h => !h.test).ToList();
            var last5 = train.Skip(Math.Max(0, train.Count - 5)).ToList();
            aStatWins.text = last5.Count == 0 ? "—" : $"{100.0 * last5.Sum(h => h.wins) / Math.Max(1, last5.Sum(h => h.matches)):F0} %";
            if (jimmy != null)
            {
                aStatGoal.text = jimmy.Finished ? "¡completado!" : jimmy.consolidating ? $"repaso: {jimmy.RivalName}" : $"{jimmy.stage + 1}/{jimmy.Stages.Length} · {jimmy.RivalName}";
                aStatGoal.EnableInClassList("t-good", jimmy.Finished);
                if (aStageLabel != null) { var rk = jimmy.def.Stage(jimmy.Rival).rivalKind; aStageLabel.text = rk != null ? $"{ArenaKind.All[rk].nombre} programado" : $"{jimmy.RivalName} · programados"; }
                if (aStageBox != null)
                {
                    aStageBox.Clear();
                    for (int i = 0; i < jimmy.Stages.Length; i++)
                    {
                        var r = jimmy.Stages[i];
                        string st = jimmy.stageGoalAt[i] >= 0 ? $"superado en el intento {jimmy.stageGoalAt[i]}" : i == jimmy.stage && !jimmy.consolidating ? "entrenando ahora" : "pendiente";
                        Ui.Kv(aStageBox, $"{i + 1}. {jimmy.def.StageName(r)}", out var v); v.text = st;
                    }
                    Ui.Kv(aStageBox, "Repaso final", out var vr); vr.text = jimmy.Finished ? $"superado en el intento {jimmy.finishedAt}" : jimmy.consolidating ? $"centrado en {jimmy.RivalName}" : "pendiente";
                }
                if (aEvalBox != null)
                {
                    aEvalBox.Clear();
                    var lastEval = jimmy.checkpoints.SelectMany(c => c.evals).GroupBy(e => e.rival).Select(g => g.Last()).ToList();
                    if (lastEval.Count == 0) Ui.Text("Aún sin evaluar.", "t-tiny", aEvalBox);
                    foreach (var ev in lastEval) { Ui.Kv(aEvalBox, $"{jimmy.def.StageName(ev.rival)} (punto {ev.checkpoint})", out var v); v.text = $"V/E/D {ev.Summary} · {ev.meanDuration:F1} s"; }
                }
                if (aCkBox != null)
                {
                    aCkBox.Clear();
                    foreach (var ck in jimmy.checkpoints.AsEnumerable().Reverse().Take(12))
                    {
                        var row = Ui.El("list-row", aCkBox); row.style.paddingTop = 4; row.style.paddingBottom = 4;
                        var col = Ui.El("col fill", row);
                        Ui.Text($"{ck.id}. {ck.label}", "t-small", col);
                        Ui.Text($"{ck.attempts} intentos · {ck.createdAt}", "t-tiny", col);
                        int id = ck.id;
                        Ui.Btn("Evaluar", () => { if (arena.Busy) { Toast("Deten el entrenamiento"); return; } ShowEvaluation(id); }, "btn chip-btn", null, row);
                    }
                }
                if (aNotesBox != null)
                {
                    aNotesBox.Clear();
                    foreach (var nn in jimmy.notes.AsEnumerable().Reverse().Take(6)) Ui.Text("• " + nn, "t-tiny", aNotesBox);
                }
            }
            else
            {
                aStatGoal.text = s.goalReached ? $"¡conseguido! ({s.goalReachedAtAttempt})" : "pendiente";
                aStatGoal.EnableInClassList("t-good", s.goalReached);
            }
        }

        // ----------------------------------------------------------------- evaluacion congelada
        void ShowEvaluation(int checkpoint = -1)
        {
            if (jimmy == null || arena.Busy || arena.Working) return;
            arena.StopReplay();
            if (checkpoint < 0) { var ck = jimmy.SaveCheckpoint("evaluacion"); checkpoint = ck.id; }
            const int n = 20;
            // se calcula en segundo plano: la pantalla no se congela
            var wait = Modal("Evaluando...");
            Ui.Text($"{n} partidas por etapa sin exploración ni aprendizaje (punto de control {checkpoint}).", "t-body", wait);
            int ckId = checkpoint; var jp = jimmy;
            var task = System.Threading.Tasks.Task.Run(() => jp.EvaluateAll(n, ckId));
            root.schedule.Execute(() =>
            {
                if (!task.IsCompleted || jimmy != jp) return;
                if (task.IsFaulted) { ShowError("No se pudo evaluar", task.Exception?.GetBaseException().Message); return; }
                ShowEvaluationResults(task.Result, ckId);
            }).Every(100).Until(() => task.IsCompleted);
        }

        void ShowEvaluationResults(List<EvalResult> res, int checkpoint)
        {
            const int n = 20;
            var ckInfo = jimmy.checkpoints[checkpoint];
            ckInfo.evals.AddRange(res);
            SaveArena();
            RefreshArenaStats();
            var m = Modal($"Evaluación congelada · punto {checkpoint}", wide: true);
            Ui.Text($"Punto de control {checkpoint} «{ckInfo.label}» ({ckInfo.attempts} intentos). Sin exploración y sin aprendizaje, {n} partidas por rival con semillas de evaluación (distintas de las de entrenamiento y pruebas).", "t-small", m);
            var tbl = Ui.El("col", m); tbl.style.marginTop = 8;
            foreach (var r in res)
            {
                var row = Ui.El("list-row", tbl);
                var col = Ui.El("col fill", row);
                Ui.Text($"{jimmy.def.StageName(r.rival)}: {r.wins} victorias, {r.draws} empates, {r.losses} derrotas", "t-h3", col);
                Ui.Text($"Duración media {r.meanDuration:F1} s · semillas {r.seedBase}..{r.seedBase + n - 1} · rival programado", "t-tiny", col);
                var rv = r.rival; int ck2 = checkpoint;
                Ui.Btn("Ver una partida", () =>
                {
                    CloseModal();
                    // primera partida de evaluacion que represente el resultado mas frecuente (no se elige solo la mejor)
                    var rep = jimmy.RecordEvaluation(rv, r.seedBase, ck2);
                    StudioStore.SaveTake(rep);
                    arena.PlayReplay(rep);
                    Toast($"Toma de evaluación guardada: semilla {rep.seed} · {rep.result}");
                }, "btn btn-teal", "icono_play", row);
            }
            Ui.Text("«Ver una partida» reproduce la PRIMERA semilla de la evaluación (no la mejor) y la guarda como toma con su punto de control.", "t-tiny", m).style.marginTop = 8;
        }

        // ----------------------------------------------------------------- primera prueba superada
        MatchLog firstPassReplayLog;   // al terminar la repeticion de la prueba superada se vuelve al aviso

        void ShowFirstPassArena(MatchLog log)
        {
            var s = arena.session;
            var m = Modal("¡Primera prueba superada!", wide: true);
            Ui.Text(jimmy != null ? $"Jimmy ha superado una prueba («{jimmy.RivalName}») sin exploración (sin azar) y sin aprender durante la prueba." : "El cerebro ha superado una prueba sin exploración.", "t-body", m);
            var chips = Ui.El("row", m); chips.style.marginTop = 10; chips.style.flexWrap = Wrap.Wrap;
            Ui.Text($"{s.trainingAttempts} intentos de entrenamiento", "pill pill-orange", chips);
            Ui.Text($"{s.trainingAttempts} partidas de entrenamiento", "pill", chips);
            Ui.Text($"Prueba: V/E/D {log.wins}/{log.draws}/{log.losses}", "pill", chips);
            Ui.Text($"Duración media {log.meanDuration:F1} s", "pill", chips);
            Ui.Text($"{s.testAttempts} pruebas hechas", "pill", chips);
            var ch = new LineChart(); ch.style.height = 170; ch.style.marginTop = 10;
            float lt = 0;
            foreach (var h in s.history) { if (h.test) { lt = h.wins / (float)Math.Max(1, h.matches); continue; } ch.values.Add(h.wins / (float)Math.Max(1, h.matches)); ch.values2.Add(lt); }
            ch.Refresh(); m.Add(ch);
            Ui.Text("Curva de aprendizaje: naranja = victorias en entrenamiento (con exploración); turquesa = última prueba sin exploración.", "t-tiny", m);
            Ui.Text($"Cerebro: {s.brains[0].AlgorithmName}. {s.brains[0].LastUpdateInfo}", "t-small", m).style.marginTop = 6;
            Ui.Text($"La etapa se da por conseguida tras {s.requiredTestSuccesses} pruebas seguidas superadas (cada prueba: {s.testMatches} partidas sin exploración; hay que ganar al menos el {s.testPassFraction * 100:F0} %).", "t-tiny", m);
            var row = Ui.El("row", m); row.style.marginTop = 12; row.style.justifyContent = Justify.FlexEnd;
            if (arena.passReplay != null)
            {
                var rep = arena.passReplay;
                Ui.Btn("Ver la repetición", () => { CloseModal(); firstPassReplayLog = log; arena.PlayReplay(rep, loop: false); }, "btn btn-teal", "icono_play", row).style.marginRight = 8;
                Ui.Btn("Guardar la repetición como toma", () => { StudioStore.SaveTake(rep); Toast("Toma guardada: la prueba superada"); }, "btn", "icono_guardar", row).style.marginRight = 8;
            }
            else Ui.Btn("Guardar la partida vista como toma", () => { var last = arena.recentShown.LastOrDefault(); if (last != null) { StudioStore.SaveTake(last); Toast("Toma guardada"); } }, "btn", "icono_guardar", row).style.marginRight = 8;
            Ui.Btn("Continuar", () => { CloseModal(); arena.Resume(); }, "btn btn-primary btn-big", "icono_play", row);
            m.parent.parent.RegisterCallback<DetachFromPanelEvent>(e => { });
        }

        /// Navegacion automatica para capturas: jimmy:<modo>[:escenario[:camara]] o arena:<plantilla>:<modo>[:escenario].
        public bool autoQuitAfterExport;
        void AutoArena(string s)
        {
            skipTutorial = true;
            var p = s.Split(':');
            // ep:<episodio>:<modo>[:escenario[:camara]] es como jimmy:<modo>... pero con otro episodio
            var epi = p[0] == "ep" && p.Length > 1 ? Episodes.Get(p[1]) : Episodes.Sumo;
            if (p[0] == "ep") p = new[] { "jimmy" }.Concat(p.Skip(2)).ToArray();
            string mode = p.Length > 1 ? p[1] : "ver";
            if (p[0] == "jimmy")
            {
                arenaScenario = p.Length > 2 ? p[2] : "laboratorio";
                jimmy = new JimmyProgram(epi, 1234);
                if (p.Length > 4 && int.TryParse(p[4], out var stg)) jimmy.SetStage(stg);
                EnterArena(null);
                if (p.Length > 3) SetArenaCam(p[3]);
            }
            else
            {
                var t = ArenaTemplates.All.FirstOrDefault(x => x.id == (p.Length > 1 ? p[1] : "")) ?? ArenaTemplates.All[0];
                mode = p.Length > 2 ? p[2] : "ver";
                arenaScenario = p.Length > 3 ? p[3] : "laboratorio";
                EnterArena(t);
            }
            switch (mode)
            {
                case "run": arena.speed = 1; arena.RunOnce(); break;
                case "auto": arena.speed = 4; arena.RunAuto(); break;
                case "turbo": arena.turbo = true; arena.RunAuto(); break;
                case "limpio": arena.speed = 1; arena.RunOnce(); SetCleanMode(true); break;
                case "detalles": arena.speed = 4; arena.RunAuto(); ToggleArenaDrawer(); break;
                case "eval": ShowEvaluation(); break;
                case "grabacion":
                {
                    var clips = new List<ArenaReplay>();
                    foreach (var r in jimmy.Stages) clips.Add(jimmy.RecordEvaluation(r, JimmyProgram.EvalSeedBase + 99, 0));
                    OpenStudio(clips, null, continuous: true);
                    project.camKeys.Add(new CamKey { t = 3f, mode = "lateral", yaw = 20, pitch = 10 });
                    Rebuild();
                    break;
                }
                case "estudio":
                case "exportar":
                {
                    // tomas reales de evaluacion con la politica inicial (punto 0): no se inventa ningun resultado
                    var clips = new List<ArenaReplay>();
                    foreach (var r in jimmy.Stages) clips.Add(jimmy.RecordEvaluation(r, JimmyProgram.EvalSeedBase + 99, 0));
                    OpenStudio(clips);
                    if (mode == "exportar")
                    {
                        project.clean = false; project.ovMeta = true; project.filter = p.Length > 3 ? p[3] : "ninguno";
                        foreach (var c in project.clips) { c.cam = "tres-cuartos"; }
                        project.clips[0].cam = "jimmy";
                        Rebuild();
                        autoQuitAfterExport = true;
                        StartCoroutine(Export());
                    }
                    break;
                }
            }
        }

        /// Episodio completo de Jimmy dentro del ejecutable (sin ventana): mismo codigo que el boton Run automatico.
        void JimmySelfTest(string outPath, int seed, string episode = null)
        {
            var def = Episodes.Get(episode ?? "jimmy-sumo");
            var sb = new System.Text.StringBuilder($"Jimmy · Episodio {def.number} ({def.title}) · semilla {seed}" + System.Environment.NewLine);
            var jp = new JimmyProgram(def, seed);
            jp.session.SetCopies(Settings.Copies);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!jp.Finished && jp.session.trainingAttempts < 3000 && sw.Elapsed.TotalMinutes < 40)
            {
                jp.BeforeTrainingAttempt();
                var log = jp.session.RunBlocking(jp.session.ParallelFor(true), true);
                if (jp.session.ShouldTestAfter(log)) { jp.session.RunBlocking(jp.session.testMatches, false); jp.TryAdvance(); }
            }
            sb.AppendLine($"objetivos por etapa (intento): {string.Join(", ", jp.Stages.Select((x, i) => $"{def.StageName(x)} {jp.stageGoalAt[i]}"))}; final {jp.finishedAt} · {sw.Elapsed.TotalSeconds:F0} s");
            foreach (var n in jp.notes) sb.AppendLine("nota: " + n);
            foreach (var ck in new[] { jp.checkpoints[0], jp.checkpoints[jp.checkpoints.Count - 1] })
                sb.AppendLine($"punto {ck.id} '{ck.label}': " + string.Join(" | ", jp.EvaluateAll(40, ck.id).Select(e => $"{def.StageName(e.rival)} V/E/D {e.Summary} ({e.meanDuration:F1} s)")));
            sb.AppendLine(jp.Finished ? "RESULTADO: OK (supera todas las etapas)" : "RESULTADO: NO COMPLETADO");
            System.IO.File.WriteAllText(outPath, sb.ToString());
            Application.Quit(jp.Finished ? 0 : 1);
        }

        void ShowArenaPause()
        {
            var m = Modal("Pausa");
            void Item(string t, string icon, Action a, bool primary = false) => MenuButton(m, t, icon, a, primary);
            Item("Continuar", "icono_play", CloseModal, true);
            if (jimmy != null) Item("Guardar Jimmy", "icono_guardar", () => { SaveArena(); Toast("Guardado"); CloseModal(); });
            Item("Ajustes", "icono_ajustes", ShowSettings);
            Item("Volver al menu principal", "icono_anterior", () => { CloseModal(); LeaveArena(); ShowMenu(); });
            Item("Salir del juego", "icono_siguiente", () => { SaveArena(); Application.Quit(); });
        }
    }
}
