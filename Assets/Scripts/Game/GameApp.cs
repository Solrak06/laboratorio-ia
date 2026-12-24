// Punto de entrada del juego: mundo 3D, interfaz (UI Toolkit) y navegacion entre pantallas.
using System;
using System.Collections.Generic;
using System.Linq;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace LaboratorioIA.Game
{
    public partial class GameApp : MonoBehaviour
    {
        // asignados por BuildScript
        public GameObject[] prefabs;
        public Texture2D[] icons;
        public StyleSheet styleSheet, tallerSheet;
        public PanelSettings panelSettings;
        public Material tileMat, lineMat, shadowMat, startMat, finishMat, ghostMat, goalGlowMat;
        public Material copyGhostMat;   // copias de entrenamiento semitransparentes
        public Material lavaMat;        // lava del modo «Escapa del volcan»
        public Material[] fxMats;

        Dictionary<string, GameObject> prefabMap;
        Dictionary<string, Texture2D> iconMap;
        public Camera cam;
        public LevelView view;
        public RunController run;
        public EditorController editor;
        public CameraRig rig;
        public Sfx sfx;
        Light sun;
        UIDocument doc;
        VisualElement root, screenLayer, modalLayer, hintLayer;

        public enum Screen { Menu, Laboratorio, Arena, Estudio, Presentacion, Video, Taller }
        public Screen screen;
        public Session session;
        public SessionSave save;
        string screenshotPath, autoScreen; float shotTimer, shotDelay = -1;
        bool skipTutorial;

        partial void EstiloDePruebas();   // solo existe en la copia de pruebas (work/dev/EstiloVivo.cs)

        // ----------------------------------------------------------------- arranque
        void Awake()
        {
            var a0 = Environment.GetCommandLineArgs();
            for (int i = 0; i < a0.Length - 1; i++) if (a0[i] == "-datadir") Store.RootOverride = a0[i + 1];
            prefabMap = prefabs.Where(p => p).ToDictionary(p => p.name, p => p);
            iconMap = icons.Where(t => t).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            Ui.Icon = n => n != null && iconMap.TryGetValue(n, out var t) ? t : null;
            Fx.Mats.Clear();
            foreach (var m in fxMats ?? new Material[0]) if (m) Fx.Mats[m.name] = m;
            Application.targetFrameRate = 60; NucleoBurst.Activar();
            AgentView.GhostTemplate = copyGhostMat;

            cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0xF3, 0xEC, 0xE1, 0xFF);
            cam.fieldOfView = 34; cam.nearClipPlane = 0.1f; cam.farClipPlane = 200;
            cam.usePhysicalProperties = true;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.66f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.55f, 0.51f);
            RenderSettings.ambientGroundColor = new Color(0.40f, 0.36f, 0.32f);
            sun = new GameObject("Sol").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.15f; sun.color = new Color(1f, 0.95f, 0.88f);
            sun.shadowStrength = 0.75f; sun.transform.rotation = Quaternion.Euler(52, -32, 0);
            ApplyShadows();

            sfx = gameObject.AddComponent<Sfx>();
            gameObject.AddComponent<Music>();
            view = new GameObject("Mundo").AddComponent<LevelView>();
            view.prefab = n => prefabMap.TryGetValue(n, out var g) ? g : null;
            view.tileMat = tileMat; view.lineMat = lineMat; view.shadowMat = shadowMat; view.startMat = startMat;
            view.finishMat = finishMat; view.editorGhostMat = ghostMat; view.goalGlowMat = goalGlowMat; view.lavaMat = lavaMat; Scenery.LavaSource = lavaMat;
            view.BackgroundChanged += c => cam.backgroundColor = Scenery.Background(Scenery.Current, false);
            run = gameObject.AddComponent<RunController>();
            run.view = view; run.shadowMat = shadowMat; run.lineMat = lineMat; run.sfx = sfx;
            run.agentPrefab = k => prefabMap.TryGetValue(k.ToString(), out var g) ? g : prefabMap["Cubo"];
            editor = gameObject.AddComponent<EditorController>();
            editor.view = view; editor.cam = cam; editor.pointerOverUi = PointerOverUi;
            rig = cam.gameObject.AddComponent<CameraRig>();
            rig.cam = cam; rig.pointerOverUi = PointerOverUi;

            doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            root = doc.rootVisualElement;
            root.styleSheets.Add(styleSheet); if (tallerSheet) root.styleSheets.Add(tallerSheet); EstiloDePruebas();
            root.pickingMode = PickingMode.Ignore;
            // el recuadro de foco solo sale cuando se navega con el teclado
            root.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Tab) root.AddToClassList("teclado"); }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(e => root.RemoveFromClassList("teclado"), TrickleDown.TrickleDown);
            screenLayer = Ui.El("screen", root); screenLayer.pickingMode = PickingMode.Ignore;
            modalLayer = Ui.El("screen", root); modalLayer.pickingMode = PickingMode.Ignore;
            hintLayer = Ui.El("screen", root); hintLayer.pickingMode = PickingMode.Ignore;

            run.AttemptFinished += OnAttemptFinished;
            run.GoalReached += OnGoalReached;
            run.FirstTestPassed += ShowFirstPassLab;
            HookMusicRun();
            run.Banner += ShowBanner;
            editor.Changed += OnLevelEdited;
            editor.Message += Toast;
            Settings.ApplyDisplay();
            Scenery.Built += ApplyMood;
            ApplyTheme();
        }

        /// Modo claro / oscuro: interfaz (variables USS) y escena (luz y fondo).
        public void ApplyTheme()
        {
            Vineta.Quietas = !Settings.Animaciones; bool dark = Settings.DarkMode;
            root.EnableInClassList("tema-oscuro", dark);
            root.EnableInClassList("tema-claro", !dark);
            cam.backgroundColor = Scenery.Background(Scenery.Current, false);   // el modo oscuro solo cambia la interfaz
            ApplyMood();
            if (screen == Screen.Laboratorio && statAttempts != null) RefreshStats();
        }

        Volume mainVolume;

        /// Luz, niebla y posproceso del escenario visible: interiores con la luz de siempre (clara u oscura segun
        /// el tema); exteriores con la ambientacion de su fondo (sol, cielo, niebla del color del horizonte).
        void ApplyMood()
        {
            const bool dark = false;   // el modo oscuro es solo de la interfaz: el escenario se ve igual
            var m = Scenery.MoodOf(Scenery.Current);
            if (mainVolume == null) mainVolume = FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault(v => v.gameObject.name != "FiltrosEstudio");
            ColorAdjustments ca = null; Bloom bl = null;
            if (mainVolume != null && mainVolume.sharedProfile != null) { mainVolume.sharedProfile.TryGet(out ca); mainVolume.sharedProfile.TryGet(out bl); }
            if (m == null)
            {
                sun.transform.rotation = Quaternion.Euler(52, -32, 0); sun.shadowStrength = 0.75f;
                RenderSettings.ambientSkyColor = dark ? new Color(0.36f, 0.38f, 0.48f) : new Color(0.66f, 0.66f, 0.68f);
                RenderSettings.ambientEquatorColor = dark ? new Color(0.30f, 0.28f, 0.32f) : new Color(0.58f, 0.55f, 0.51f);
                RenderSettings.ambientGroundColor = dark ? new Color(0.16f, 0.14f, 0.14f) : new Color(0.40f, 0.36f, 0.32f);
                sun.intensity = dark ? 0.85f : 1.15f;
                sun.color = dark ? new Color(1f, 0.86f, 0.72f) : new Color(1f, 0.95f, 0.88f);
                RenderSettings.fog = false;
                if (ca != null) { ca.postExposure.Override(dark ? -1.0f : -0.15f); ca.saturation.Override(dark ? -4f : 14f); ca.contrast.Override(0f); ca.colorFilter.Override(dark ? new Color(0.86f, 0.9f, 1.05f) : Color.white); }
                if (bl != null) { bl.intensity.Override(0.25f); bl.threshold.Override(1.05f); }
                Etalonaje(mainVolume);
                return;
            }
            sun.transform.rotation = m.SunRotation; sun.color = m.sun; sun.intensity = m.sunI; sun.shadowStrength = m.shadow;
            RenderSettings.ambientSkyColor = m.ambSky; RenderSettings.ambientEquatorColor = m.ambEq; RenderSettings.ambientGroundColor = m.ambGround;
            RenderSettings.fog = m.fog; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Scenery.Background(Scenery.Current, false);
            // la camara de la arena esta a ~20-30 m: la niebla empieza mas alla, para velar solo el horizonte
            RenderSettings.fogStartDistance = m.fogStart + 28f; RenderSettings.fogEndDistance = m.fogEnd + 40f;
            if (ca != null) { ca.postExposure.Override(-0.12f + m.exposure); ca.saturation.Override(18f + m.saturation); ca.contrast.Override(m.contrast + 10f); ca.colorFilter.Override(Color.white); }
            Etalonaje(mainVolume);
            if (bl != null) { bl.intensity.Override(m.bloom); bl.threshold.Override(m.bloomThreshold); }
        }

        /// Etalonaje comun (estilo pelicula de animacion): sombras algo frias, luces algo calidas.
        static void Etalonaje(Volume v)
        {
            if (v == null || v.sharedProfile == null) return;
            if (!v.sharedProfile.TryGet(out ShadowsMidtonesHighlights smh)) smh = v.sharedProfile.Add<ShadowsMidtonesHighlights>(true);
            smh.active = true;
            smh.shadows.Override(new Vector4(0.96f, 0.98f, 1.06f, -0.02f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.96f, 0.02f));
        }

        public void ToggleFullscreen()
        {
            Settings.Fullscreen = !Settings.Fullscreen;
            Settings.ApplyDisplay();
            Toast(Settings.Fullscreen ? "Pantalla completa (F11 para salir)" : "Modo ventana");
        }

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-selftest") { SelfTest.Run(args[i + 1]); return; }
                if (args[i] == "-jimmytest") { JimmySelfTest(args[i + 1], args.Length > i + 2 && int.TryParse(args[i + 2], out var js) ? js : 1, args.Length > i + 3 ? args[i + 3] : null); return; }
                if (args[i] == "-checksuelo") { StartCoroutine(CheckGround(args[i + 1])); return; }
                if (args[i] == "-videotomas") { StartCoroutine(RecordVideoTakes(args[i + 1])); return; }
                if (args[i] == "-videotomasarena") { StartCoroutine(RecordArenaTakes(args[i + 1])); return; }
                if (args[i] == "-checkarena") { StartCoroutine(CheckArena(args[i + 1], args[i + 2])); return; }
                if (args[i] == "-screenshot") { screenshotPath = args[i + 1]; UnityEngine.Screen.SetResolution(1600, 900, FullScreenMode.Windowed); }
                if (args[i] == "-tam") { var tm = args[i + 1].Split('x'); UnityEngine.Screen.SetResolution(int.Parse(tm[0]), int.Parse(tm[1]), FullScreenMode.Windowed); }   // despues de -screenshot: prueba otras formas de ventana
                if (args[i] == "-oscuro") { Settings.DarkOverride = args[i + 1] == "1"; ApplyTheme(); }
                if (args[i] == "-screen") autoScreen = args[i + 1];
                if (args[i] == "-shotdelay") shotDelay = float.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (args[i] == "-datadir") Store.RootOverride = args[i + 1];
            }
            ShowMenu();
            if (autoScreen != null) AutoNavigate(autoScreen);
        }

        /// Navegacion automatica para capturas de verificacion (-screen lab-editar|lab-run|menu|nuevo|ajustes|...).
        void AutoNavigate(string s)
        {
            if (s == "menu") return;
            if (s.StartsWith("vinetas:")) { LaminaVinetas(s.Substring(8)); return; }
            if (s == "fotos") { StartCoroutine(Fotos()); return; } if (s.StartsWith("medir:")) { StartCoroutine(s == "medir:memoria" ? MedirMemoria() : s == "medir:ritmo" ? MedirRitmo() : s.StartsWith("medir:salida") ? MedirSalida(s.EndsWith("arena")) : Medir(s.Substring(6))); return; }
            if (s == "como") { TebeoComo(); return; } if (s == "comparar") { TebeoComparar(); return; } if (s == "plantilla") { ElegirPlantilla(); return; } if (s.StartsWith("quien:")) { TebeoPersonaje((CharacterKind)Enum.Parse(typeof(CharacterKind), s.Substring(6), true)); return; }
            if (s.StartsWith("taller") || s == "ajustes-nuevos") { AutoTaller(s); return; }
            if (s == "nuevo") { ShowNewExperiment(); return; }
            if (s == "ajustes") { ShowSettings(); return; }
            if (s == "tutorial") { ShowTutorial(); return; }
            if (s == "experimentos") { ShowMyExperiments(); return; }
            if (s == "plantillas" || s == "escenas") { ShowScenes(); return; }
            if (s.StartsWith("escenas:")) { ShowScenes(s.Substring(8)); return; }
            if (s == "cerebros") { ShowBrains(); return; }
            if (s == "videos") { ShowVideos(); return; }
            if (s.StartsWith("video:")) { var vr = VideosRoot(); var vid = s.Substring(6); if (vr != null) PlayVideo(System.IO.Path.Combine(vr, vid, "salida", vid + ".mp4"), vid); return; }
            if (s == "labblank") { skipTutorial = true; StartExperiment(BlankLevel(), CharacterKind.Cubo, "Nivel en blanco", openEditor: true); return; }
            // presentacion[:k1,k2..[:escenario[:camara[:limpio[:aspecto[:equipos]]]]]] con k = cubo|rata|persona|coche|tanque|futbol
            // (personajes de prueba sin cerebro, para las capturas automaticas)
            if (s == "presentacion" || s.StartsWith("presentacion:"))
            {
                var q = s.Split(':');
                if (q.Length > 2) arenaScenario = q[2];
                if (q.Length > 3) introCam = q[3];
                BrainLook look = null;
                if (q.Length > 5 && q[5] != "-") { var a = q[5].Split(','); look = new BrainLook { color = a.Length > 0 ? a[0] : "", eyes = a.Length > 1 ? a[1] : "normal", brows = a.Length > 2 ? a[2] : "normal", mouth = a.Length > 3 ? a[3] : "normal", extra = a.Length > 4 ? a[4] : "ninguno" }; }
                var ks = (q.Length > 1 ? q[1] : "cubo").Split(',');
                var teams = q.Length > 6 ? q[6].Split(',') : new string[0];
                var cast = new List<IntroActor>();
                string[] names = { "Jimmy", "Rita", "Max", "Luna" };
                for (int i = 0; i < ks.Length; i++)
                {
                    var k = ks[i];
                    var ck = k == "rata" ? CharacterKind.Rata : k == "persona" ? CharacterKind.Persona : k == "coche" ? CharacterKind.Coche : CharacterKind.Cubo;
                    var name = names[i % names.Length];
                    cast.Add(new IntroActor { name = name, kind = ck, look = look, form = k == "tanque" ? "tanque" : k == "futbol" ? "futbol" : "propio", phrase = $"¡Hola, yo soy {name}!", team = i < teams.Length && int.TryParse(teams[i], out var tm) ? tm : -1 });
                }
                StartIntro(cast);
                if (q.Length > 4 && q[4] == "limpio") SetIntroClean(true);
                return;
            }
            // editar:<episodio>[:escenario] abre el editor de escenario de un episodio
            if (s.StartsWith("editar:"))
            {
                var q = s.Split(':');
                if (q.Length > 2) arenaScenario = q[2];
                jimmy = new JimmyProgram(Episodes.Get(q[1]), 1234); skipTutorial = true;
                EnterArena(null); EnterSceneEdit(); return;
            }
            if (s.StartsWith("arena:") || s.StartsWith("jimmy") || s.StartsWith("ep:")) { AutoArena(s); return; }
            var parts = s.Split('-');   // lab-<modo>-<personaje>-<nivel>
            var kind = parts.Length > 2 ? (CharacterKind)Enum.Parse(typeof(CharacterKind), parts[2], true) : CharacterKind.Cubo;
            int li = parts.Length > 3 ? int.Parse(parts[3]) : 0;
            skipTutorial = true;   // las capturas automaticas no muestran el tutorial (sin guardar nada)
            StartExperiment(Levels.All()[li], kind, "Experimento de prueba", openEditor: parts[1] == "editar" || parts[1] == "nivel");
            if (parts[1] == "run") { run.speed = 1; run.RunOnce(); }
            if (parts[1] == "auto") { run.speed = 4; run.RunAuto(); }
            if (parts[1] == "turbo") { run.turbo = true; run.RunAuto(); }
            if (parts[1] == "pausa") ShowPause();
            if (parts[1] == "info") { run.speed = 4; run.RunAuto(); ToggleDrawer(); }
            if (parts[1] == "cerebro") ShowBrainChooser(true);
            if (parts[1] == "nivel") OpenLevelPop();
            if (parts[1] == "hint")
            {
                // muestra dos descripciones (barra inferior y superior) para comprobar su colocacion
                root.schedule.Execute(() => { Ui.ShowHint(autoBtn, hintLayer); Ui.ShowHint(infoBtn, hintLayer); }).StartingIn(1500);
                run.speed = 1; run.RunAuto();
            }
        }

        /// Comprueba que ninguna animacion mete a los personajes bajo el suelo (punto mas bajo del modelo).
        System.Collections.IEnumerator CheckGround(string outPath)
        {
            view.Build(Levels.MetaAbierta(), false);
            var sb = new System.Text.StringBuilder("Punto mas bajo de cada modelo respecto al suelo (m); negativo = hundido");
            int bad = 0;
            foreach (CharacterKind k in Enum.GetValues(typeof(CharacterKind)))
            {
                var env = new WorldEnv(CharacterSpec.Get(k), Levels.MetaAbierta(), 1);
                env.Reset();
                var a = AgentView.Create(k, prefabMap[k.ToString()], view.root, shadowMat, lineMat, Color.white);
                a.PushState(env, true);
                foreach (var phase in new[] { "reposo", "acelerando", "girando", "eliminado", "meta", "tiempo" })
                {
                    if (phase == "reposo") a.PushState(env, true);
                    if (phase == "acelerando") { env.Step(1, 0); env.Step(1, 0); a.PushState(env); }
                    if (phase == "girando") { env.Step(1, 1); a.PushState(env); }
                    if (phase == "eliminado") { a.PushState(env, true); a.SetOutcome(AgentView.State.Eliminado); }
                    if (phase == "meta") { a.PushState(env, true); a.SetOutcome(AgentView.State.Meta); }
                    if (phase == "tiempo") { a.PushState(env, true); a.SetOutcome(AgentView.State.Tiempo); }
                    float minRel = float.MaxValue;
                    for (int f = 0; f < 90; f++)
                    {
                        a.Animate(Mathf.Clamp01(f / 10f), 1f / 60f, 1f);
                        yield return null;
                        foreach (var r in a.model.GetComponentsInChildren<Renderer>())
                            if (r.enabled && r.gameObject.activeInHierarchy && !r.name.StartsWith("fx_")) minRel = Mathf.Min(minRel, r.bounds.min.y - a.transform.position.y);
                    }
                    sb.AppendLine($"{k,-8} {phase,-11} {minRel:+0.000;-0.000}");
                    if (minRel < -0.01f) bad++;
                }
                Destroy(a.trail.gameObject); Destroy(a.gameObject);
            }
            sb.AppendLine(bad == 0 ? "RESULTADO: OK (ninguno se hunde mas de 1 cm)" : $"RESULTADO: {bad} casos hundidos");
            System.IO.File.WriteAllText(outPath, sb.ToString());
            Application.Quit(bad == 0 ? 0 : 1);
        }

        bool PointerOverUi()
        {
            if (doc == null || doc.rootVisualElement?.panel == null) return false;
            var mp = Input.mousePosition;
            var pos = RuntimePanelUtils.ScreenToPanel(doc.rootVisualElement.panel, new Vector2(mp.x, UnityEngine.Screen.height - mp.y));
            var picked = doc.rootVisualElement.panel.Pick(pos);
            return picked != null;
        }

        public void ApplyShadows()
        {
            int s = Settings.Shadows;
            sun.shadows = s == 0 ? LightShadows.None : s == 1 ? LightShadows.Hard : LightShadows.Soft;
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F11)) ToggleFullscreen();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (modalLayer.childCount > 0) { if (!studioExporting) CloseModal(); }
                else if (screen == Screen.Taller) ShowMenu();
                else if (screen == Screen.Laboratorio) ShowPause();
                else if (screen == Screen.Arena && sceneEditing) LeaveSceneEdit(false);
                else if (screen == Screen.Arena) { if (cleanMode) SetCleanMode(false); else ShowArenaPause(); }
                else if (screen == Screen.Estudio) LeaveStudio();
                else if (screen == Screen.Presentacion) { if (introClean) SetIntroClean(false); else ShowMenu(); }
            }
            if (screen == Screen.Presentacion) UpdateIntro();
            UpdateLookPreview();
            if (screen == Screen.Laboratorio) UpdateLabHud();
            if (screen == Screen.Arena && sceneEditing) UpdateSceneEdit();
            else if (screen == Screen.Arena) UpdateArena();
            if (screen == Screen.Estudio) UpdateStudio();
            if (screen == Screen.Arena && cleanMode && Input.GetKeyDown(KeyCode.H)) SetCleanMode(false);
            if (screen == Screen.Taller) UpdateTaller();
            Ahorro();
            if (screenshotPath != null)
            {
                shotTimer += Time.unscaledDeltaTime;
                if (shotDelay > 0 ? shotTimer > shotDelay : shotTimer > (autoScreen != null && autoScreen.StartsWith("lab-auto") ? 9f : autoScreen != null && autoScreen.StartsWith("lab-turbo") ? 14f : 4.5f))
                {
                    ScreenCapture.CaptureScreenshot(screenshotPath);
                    screenshotPath = null;
                    Invoke(nameof(QuitApp), 1.2f);
                }
            }
        }

        void QuitApp() => Application.Quit(0);
        void OnApplicationQuit() { if (screen == Screen.Taller) CerrarTaller(); PlayerPrefs.Save(); if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cierrelento") < 0) Ritmo.Cerrar(); }

        // ----------------------------------------------------------------- rendimiento
        UniversalAdditionalCameraData camDatos; Vector3 ultimoRaton; float quieto; int ultimasVentanas;
        /// El Inicio no dibuja nada en 3D (camara apagada) y, sin el foco, se dibuja menos veces. El resto de pantallas, como siempre.
        // con -diag escribe cada 3 s cuantas imagenes dibuja y cuanta CPU gasta
        int dCuadros = -1; float dT; double dCpu;
        void Diagnostico()
        {
            if (dCuadros == -1) dCuadros = Array.IndexOf(Environment.GetCommandLineArgs(), "-diag") >= 0 ? 0 : -2; if (dCuadros < 0) return; dCuadros++; dT += Time.unscaledDeltaTime; if (dT < 3) return;
            double c = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds; Debug.Log($"DIAG {screen} {(tConstruir ? "construir" : "entrenar")} foco={Application.isFocused} quieto={quieto:0.0} pide={Application.targetFrameRate} vsync={QualitySettings.vSyncCount} imagenes/s={dCuadros / dT:0} CPU={(c - dCpu) / dT * 100:0}% de un nucleo"); dCpu = c; dT = 0; dCuadros = 0;
        }

        void Ahorro()
        { Diagnostico();
            bool tebeo = Vineta.Tapadas = HayTebeo, sin3d = screen == Screen.Menu || tebeo && screen == Screen.Taller;   // un tebeo tapa toda la pantalla: detras no se dibuja nada
             if (cam.enabled == sin3d) { cam.enabled = !sin3d; }
            bool propia = screen == Screen.Menu || screen == Screen.Taller; var mp = Input.mousePosition; if (mp != ultimoRaton || Input.anyKey || Input.mouseScrollDelta.y != 0 || modalLayer.childCount != ultimasVentanas) quieto = 0; else quieto += Time.unscaledDeltaTime; ultimoRaton = mp; ultimasVentanas = modalLayer.childCount;
            // Dibujar es lo caro (15-20 ms de CPU por imagen en un portatil). Con todo quieto se sigue atento al raton 30 veces por segundo,
            // pero solo se redibuja dos veces por segundo. Si el personaje se esta moviendo, a 60 (a 30 con graficos ligeros o si nadie toca nada en 6 s).
            bool vivo = Vineta.Vivas > 0 || !tebeo && screen == Screen.Taller && !tConstruir && (tFotos.Count > 0 || tFiesta > 0), dormido = propia && !vivo && quieto > .7f; if (tv) tv.Dormida = dormido || tebeo;
            Ritmo.Rapido = !propia || tEnt != null && tEnt.Activo || Time.realtimeSinceStartup < 8;
            int cada = dormido ? 15 : 1; if (OnDemandRendering.renderFrameInterval != cada) OnDemandRendering.renderFrameInterval = cada;
            int f = !propia ? 60 : !Application.isFocused ? 15 : dormido || vivo && (quieto > (tebeo || screen == Screen.Menu || tConstruir ? 1 : 6) && tFiesta <= 0 || Settings.Calidad == 0) ? 30 : 60;
            if (fpsPrueba > 0) { f = fpsPrueba; cada = 1; OnDemandRendering.renderFrameInterval = 1; } int vs = propia ? 0 : 1; if (Application.targetFrameRate != f) Application.targetFrameRate = f; if (QualitySettings.vSyncCount != vs) QualitySettings.vSyncCount = vs;
        }

        /// Calidad del Taller: sin posproceso y con antialias barato. Al salir se restaura lo que usan la arena y los videos.
        void AplicarCalidad()
        {
            camDatos ??= cam.GetComponent<UniversalAdditionalCameraData>(); var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; int q = Settings.Calidad; if (screen != Screen.Taller) return;
            camDatos.renderPostProcessing = false; camDatos.antialiasing = AntialiasingMode.None; camDatos.requiresDepthOption = CameraOverrideOption.Off; camDatos.requiresColorOption = CameraOverrideOption.Off; cam.allowHDR = false; cam.allowMSAA = q > 0;
            sun.shadows = q == 0 ? LightShadows.None : q == 1 ? LightShadows.Hard : LightShadows.Soft; Ssao(false);
            if (rp) { rp.msaaSampleCount = q == 0 ? 1 : q == 1 ? 2 : 4; rp.renderScale = q == 0 ? .85f : 1f; rp.shadowCascadeCount = 1; }
            cam.gateFit = Camera.GateFitMode.Vertical;   // el angulo es siempre el vertical, sea como sea la ventana (si no, el encuadre solo sale bien en 16:9)
            cam.fieldOfView = 17; rig.maxDist = 140;   // teleobjetivo: el tapete se ve casi sin deformar, como una maqueta fotografiada
        }
        void CamaraNormal()
        {
            if (!camDatos) return; camDatos.renderPostProcessing = true; camDatos.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; camDatos.requiresDepthOption = CameraOverrideOption.UsePipelineSettings; camDatos.requiresColorOption = CameraOverrideOption.UsePipelineSettings;
            cam.gateFit = Camera.GateFitMode.Horizontal; cam.fieldOfView = 34; rig.maxDist = 90; cam.allowHDR = true; cam.allowMSAA = true; ApplyShadows(); Ssao(true); var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (rp) { rp.msaaSampleCount = 4; rp.renderScale = 1; rp.shadowDistance = 50; rp.shadowCascadeCount = 4; }
        }
        static void Ssao(bool si)
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!rp) return;
            foreach (var d in rp.rendererDataList) if (d) foreach (var f in d.rendererFeatures) if (f && f.name.Contains("AmbientOcclusion") && f.isActive != si) f.SetActive(si);
        }

        // capturas: taller[:reto|nuevo|laberinto|mio][:construir|entrenar|entrenado|lentes|comparar|historia|ayuda][:personaje]
        void AutoTaller(string s)
        {
            if (s == "ajustes-nuevos") { AjustesSencillos(); return; } if (s == "taller:guion") { StartCoroutine(Guion()); return; }
            var q = s.Split(':'); string que = q.Length > 1 ? q[1] : "nuevo", como = q.Length > 2 ? q[2] : "construir"; var reto = Retos.Por(que); Mapa m;
            if (reto != null) m = reto.mapa.Copia(); else if (que == "mio" && TallerStore.Listar().Count > 0) m = TallerStore.Listar()[0]; else if (que == "laberinto") { m = Mapa.Laberinto(15, 11, 7); m.id = TallerStore.NuevoId(); } else m = NuevoMapa();
            if (q.Length > 3) m.quien = (CharacterKind)Enum.Parse(typeof(CharacterKind), q[3], true);
            AbrirTaller(m, reto, como != "construir"); if (como == "construir" || como == "ver") return; if (como == "tebeo") { TebeoLeccion(reto); return; } if (como == "final") { tBase = 240; tAhora = 1210; tRes = tVoto = 3; tAntesMapa = tMapa.Copia(); reto.cambio(tMapa); TebeoFinal(reto); return; }
            if (como == "lentes") { tv.verFlechas = tv.verRayos = tv.verRastro = true; Lentes(); } AlternarEntreno(); if (como == "pensando") { VerDentro(2); Lentes(); } if (como == "comparar" || como == "votar" || como == "historia" || como == "cerebro" || como == "roto") StartCoroutine(AutoDespues(como, reto));
        }
        System.Collections.IEnumerator AutoDespues(string como, Reto r)
        {
            while (tEnt != null && !tEnt.Dominado) yield return null; yield return new WaitForSeconds(.5f); if (como == "cerebro" || como == "roto") { VerDentro(2); Lentes(); if (como == "roto") QuitarAlAzar(); } else if (como == "votar") ProbarPropuesta(); else if (como == "historia") VerHistoria(); else if (r != null) Experimento(r.cambio);
        }

        // ----------------------------------------------------------------- utilidades de interfaz
        void ClearScreen() { screenLayer.Clear(); modalLayer.Clear(); }

        public void Toast(string msg)
        {
            var t = Ui.Text(msg, "toast", hintLayer);
            t.schedule.Execute(() => t.RemoveFromHierarchy()).StartingIn(2600);
        }

        public VisualElement Modal(string title, bool wide = false)
        {
            modalLayer.Clear();
            var scrim = Ui.El("modal-scrim", modalLayer);
            scrim.pickingMode = PickingMode.Position;
            var p = Ui.Panel(scrim, "modal" + (wide ? " modal-wide" : ""));
            p.parent.style.maxHeight = new Length(88, LengthUnit.Percent);
            var head = Ui.El("modal-head", p);
            Ui.Text(title, "t-h1", head);
            Ui.Btn("Cerrar", CloseModal, "btn", null, head);
            return p;
        }

        public void CloseModal() { modalLayer.Clear(); }

        Texture2D Tex(string n) => Ui.Icon(n);
    }
}
