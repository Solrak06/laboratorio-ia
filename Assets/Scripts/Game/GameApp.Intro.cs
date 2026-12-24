// Escena de presentacion: uno o varios cerebros guardados caen del cielo, aterrizan de golpe, se recuperan y se
// presentan ("¡Hola, yo soy Jimmy!") con un bocadillo y voz de pitidos. Es una animacion para abrir los videos: no hay
// aprendizaje. Cada presentado sale con su nombre, su aspecto y la forma que se elija (su personaje, tanque o
// jugador de futbol) y, si se quiere, en un equipo (dos tanques contrarios, dos jugadores de equipos distintos...).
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
        /// Un presentado: un cerebro guardado (o un personaje de prueba en las capturas automaticas).
        class IntroActor
        {
            public string brainId, name, phrase, form = "propio";
            public CharacterKind kind;
            public BrainLook look;
            public int team = -1;          // -1 sin equipo; 0..3 colores de equipo de la arena
            // en ejecucion
            public Transform actor, model, shadow, ball;
            public readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
            public Transform happy, xEyes, eyeL, eyeR, pupL, pupR, armL, armR;
            public float head, scale, x, yaw, delay, talkAt = -1, blinkT = 2f;
            public bool whistled, landed, popped, celebrated;
            public int shown;
            public ParticleSystem puff, puff2, confetti;
            public VisualElement bubble; public Label bubbleText;
            public IntroActor CloneCfg() => new IntroActor { brainId = brainId, name = name, phrase = phrase, form = form, kind = kind, look = look, team = team };
        }

        static readonly (string id, string name)[] IntroForms = { ("propio", "Su personaje"), ("tanque", "Tanque"), ("futbol", "Jugador de fútbol") };
        static readonly (string name, Color color, string hex)[] IntroTeams =
        {
            ("Equipo naranja", new Color(0.94f, 0.48f, 0.13f), "#F07A21"), ("Equipo turquesa", new Color(0.17f, 0.70f, 0.66f), "#2FB3A6"),
            ("Equipo morado", new Color(0.55f, 0.4f, 0.85f), "#7A5BD6"), ("Equipo amarillo", new Color(0.95f, 0.75f, 0.2f), "#F2C230"),
        };
        static readonly (string id, string name)[] IntroCams = { ("frontal", "Frontal"), ("cercana", "Cercana"), ("contrapicado", "Contrapicado"), ("lateral", "3/4"), ("general", "General"), ("libre", "Libre") };
        const int IntroMax = 4;

        readonly List<IntroActor> introCast = new List<IntroActor>();
        string introCam = "frontal";
        Transform introRoot;
        float introT, introShake;
        bool introClean;
        VisualElement introUi, introCleanExit;
        Label introCastLabel;
        Dictionary<string, Button> introCamBtns;

        // tiempos (s): empieza a caer, aterriza, empieza a hablar (desde el aterrizaje)
        const float IntroFall = 0.7f, IntroLand = 1.45f, IntroTalk = 1.75f, IntroDrop = 7.5f, IntroCps = 20f, IntroStagger = 0.45f;

        static string IntroDefaultText(string name) => $"¡Hola, yo soy {name}!";

        static IntroActor IntroFromBrain(BrainRecord b) => new IntroActor { brainId = b.id, name = b.name, kind = b.kind, look = b.look, phrase = IntroDefaultText(b.name) };

        /// Prefab, escala y altura de la cabeza segun la forma.
        static (string prefab, float scale, float head) IntroShape(IntroActor a)
        {
            if (a.form == "tanque") return ("Tanque_Jimmy", 1f, 0.55f);
            return a.kind switch
            {
                CharacterKind.Rata => ("Rata", 1.3f, 0.62f), CharacterKind.Persona => ("Persona", 1f, 1.55f), CharacterKind.Coche => ("Coche", 1f, 0.8f),
                _ => ("Cubo", 0.65f / 0.56f, 0.75f),
            };
        }

        void StartIntro(List<IntroActor> cast)
        {
            if (session != null && save != null) Store.SaveSession(save, session);
            run.Stop(); run.ClearAgents(); editor.active = false;
            foreach (var a in menuAgents) if (a) { Destroy(a.trail.gameObject); Destroy(a.gameObject); }
            menuAgents.Clear();
            if (view.root) view.root.gameObject.SetActive(false);
            if (cast != null) { introCast.Clear(); introCast.AddRange(cast.Take(IntroMax).Select(c => c.CloneCfg())); }
            screen = Screen.Presentacion;
            rig.enabled = false; cam.lensShift = Vector2.zero; cam.rect = new Rect(0, 0, 1, 1);
            ClearScreen();
            BuildIntroWorld();
            BuildIntroUi();
            SetIntroCam(introCam);
            RestartIntro();
        }

        void LeaveIntro()
        {
            if (introRoot) Destroy(introRoot.gameObject);
            introRoot = null;
            if (view.root) view.root.gameObject.SetActive(true);
            rig.minDist = 1f; rig.maxDist = 90f; rig.minPitch = -80f; rig.maxPitch = 89f;
            rig.enabled = true; introClean = false;
        }

        void BuildIntroWorld()
        {
            if (introRoot) Destroy(introRoot.gameObject);
            introRoot = new GameObject("Presentacion").transform;
            Func<string, GameObject> pf = n => prefabMap.TryGetValue(n, out var g) ? g : null;
            int n = Mathf.Max(1, introCast.Count);
            // reparto: los del mismo equipo juntos (izquierda / derecha), separados lo justo para que no se tapen
            var order = introCast.OrderBy(a => a.team < 0 ? 99 : a.team).ToList();
            float spacing = order.Count == 0 ? 0 : Mathf.Max(1.35f, order.Max(a => a.form == "tanque" || a.kind == CharacterKind.Coche ? 1.6f : a.kind == CharacterKind.Persona ? 1.2f : 1.3f));
            float half = (n - 1) * spacing / 2f;
            float stage = 2.6f + half;
            Scenery.Build(arenaScenario, introRoot, stage, 2.6f, pf, tileMat, false, 0f, true);
            var sb = Scenery.BgOf(arenaScenario);
            if (sb == "laboratorio" || sb == "plano") Scenery.FloorQuad(introRoot, stage, 2.6f, Scenery.FloorMat(arenaScenario, tileMat));
            else Scenery.FloorDisc(introRoot, 2.4f + half, Scenery.FloorMat(arenaScenario, tileMat));
            cam.backgroundColor = Scenery.Background(arenaScenario, false);
            bool versus = order.Select(a => a.team).Where(t => t >= 0).Distinct().Count() > 1 || order.Count(a => a.form == "tanque") > 1;
            for (int i = 0; i < order.Count; i++)
            {
                var a = order[i];
                var (pfName, scale, head) = IntroShape(a);
                a.scale = scale; a.head = head;
                a.x = order.Count == 1 ? 0 : -half + i * spacing;
                // contrarios: se miran un poco entre si; si no, todos a camara
                a.yaw = versus && order.Count > 1 ? 180f + Mathf.Sign(a.x) * 22f : 180f;
                a.delay = i * IntroStagger;
                a.whistled = a.landed = a.popped = a.celebrated = false; a.shown = 0; a.talkAt = -1;
                a.actor = new GameObject("Presentado_" + a.name).transform; a.actor.SetParent(introRoot, false);
                a.model = Instantiate(pf(pfName) ?? pf("Cubo"), a.actor).transform;
                a.model.localScale = Vector3.one * scale;
                var look = (a.look ?? new BrainLook()).Clone();
                if (a.team >= 0) look.color = IntroTeams[a.team].hex;    // camiseta / pintura del equipo
                Looks.Apply(a.model, look);
                a.rest.Clear();
                foreach (var t in a.model.GetComponentsInChildren<Transform>(true)) a.rest[t] = t.localRotation;
                Transform F(string nm) => a.model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nm);
                a.happy = F("Cubo_OjosFeliz"); a.xEyes = F("Cubo_OjosX"); a.eyeL = F("Cubo_OjoI"); a.eyeR = F("Cubo_OjoD"); a.pupL = F("Cubo_PupilaI"); a.pupR = F("Cubo_PupilaD");
                a.armL = F("Persona_BrazoI"); a.armR = F("Persona_BrazoD");
                // sombra de contacto (crece mientras cae) y, con equipo, un aro de su color
                var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(sh.GetComponent<Collider>());
                sh.transform.SetParent(introRoot, false);
                sh.transform.localPosition = new Vector3(a.x, 0.012f, 0); sh.transform.localRotation = Quaternion.Euler(90, 0, 0);
                sh.GetComponent<Renderer>().sharedMaterial = shadowMat;
                sh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a.shadow = sh.transform;
                if (a.team >= 0)
                {
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(ring.GetComponent<Collider>());
                    ring.transform.SetParent(introRoot, false);
                    ring.transform.localPosition = new Vector3(a.x, 0.008f, 0); ring.transform.localScale = new Vector3(1.05f, 0.004f, 1.05f);
                    var m = new Material(Shader.Find("Laboratorio/Toon") ?? Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", IntroTeams[a.team].color);
                    ring.GetComponent<Renderer>().sharedMaterial = m;
                }
                a.ball = null;
                if (a.form == "futbol")
                {
                    var bl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(bl.GetComponent<Collider>()); bl.name = "Pelota";
                    bl.transform.SetParent(introRoot, false); bl.transform.localScale = Vector3.one * 0.3f;
                    var m = new Material(Shader.Find("Laboratorio/Toon") ?? Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", new Color(0.98f, 0.97f, 0.94f)); m.SetTexture("_BaseMap", ArenaView.BallTexture());
                    bl.GetComponent<Renderer>().sharedMaterial = m;
                    a.ball = bl.transform;
                }
                a.puff = Fx.Puff(introRoot); a.puff.transform.localPosition = new Vector3(a.x, 0.1f, 0);
                a.puff2 = Fx.Puff(introRoot); a.puff2.transform.localPosition = new Vector3(a.x, 0.05f, 0);
                var m2 = a.puff2.main; m2.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.4f); m2.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); m2.maxParticles = 30;
                var sh2 = a.puff2.shape; sh2.shapeType = ParticleSystemShapeType.Circle; sh2.radius = 0.35f; a.puff2.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                a.confetti = Fx.Confetti(introRoot); a.confetti.transform.localPosition = new Vector3(a.x, a.head * a.scale / (a.kind == CharacterKind.Cubo && a.form != "tanque" ? 1.16f : 1f) + 0.25f, 0);
            }
        }

        void RestartIntro()
        {
            introT = 0; introShake = 0;
            foreach (var a in introCast)
            {
                a.whistled = a.landed = a.popped = a.celebrated = false; a.shown = 0; a.talkAt = -1;
                a.puff?.Clear(); a.puff2?.Clear(); a.confetti?.Clear();
                if (a.bubble != null) { a.bubble.style.display = DisplayStyle.None; a.bubbleText.text = ""; }
            }
            UpdateIntro();
        }

        // ----------------------------------------------------------------- interfaz
        void BuildIntroUi()
        {
            // bocadillos (fuera de la interfaz: siguen visibles en modo limpio)
            foreach (var a in introCast)
            {
                a.bubble = Ui.El("bubble", screenLayer); a.bubble.pickingMode = PickingMode.Ignore;
                a.bubbleText = Ui.Text("", "bubble-text", a.bubble);
                Ui.El("bubble-tail", a.bubble).pickingMode = PickingMode.Ignore;
                a.bubble.style.display = DisplayStyle.None;
            }

            introUi = Ui.El("screen col", screenLayer); introUi.pickingMode = PickingMode.Ignore;
            var top = Ui.El("topbar", introUi);
            Ui.Btn("", () => { sfx.Click(); ShowMenu(); }, "icon-btn", "icono_anterior", top).style.marginLeft = 0;
            var logo = Ui.El("row", top); logo.style.marginLeft = 12;
            Ui.Text("Presentación", "logo", logo).style.fontSize = 22;
            Ui.Text("Animación para abrir los vídeos (sin aprendizaje)", "t-small", top).style.marginLeft = 14;
            Ui.El("fill", top).pickingMode = PickingMode.Ignore;
            Ui.Btn("Escenas", () => { sfx.Click(); ShowScenes("presentaciones"); }, "btn", "icono_matraz", top).style.marginRight = 8;
            var clean = Ui.Btn("Modo limpio", () => SetIntroClean(true), "btn", "icono_ojo", top); clean.style.marginRight = 8;
            Ui.Hint(clean, hintLayer, "Oculta la interfaz para grabar la pantalla. La animación vuelve a empezar; Esc para salir.");
            Ui.Btn("Repetir", () => { sfx.Click(); RestartIntro(); }, "btn btn-primary btn-big", "icono_play", top);

            Ui.El("fill", introUi).pickingMode = PickingMode.Ignore;
            if (introCast.Count == 0)
            {
                var warn = Ui.Panel(introUi, "glass"); warn.style.alignSelf = Align.Center; warn.style.marginBottom = 20;
                Ui.Text("No hay nadie a quien presentar: elige uno o varios cerebros guardados.", "t-body", warn);
            }
            var wrap = Ui.El("", introUi); wrap.style.marginLeft = 14; wrap.style.marginRight = 14; wrap.style.marginBottom = 12;
            var bp = Ui.Panel(wrap, "panel-tight glass");
            var strip = Ui.El("strip bar-groups", bp);
            VisualElement Group(string title)
            {
                var g = Ui.El("bar-group", strip);
                Ui.Text(title, "bar-group-title", g);
                return Ui.El("row", g);
            }
            var gCast = Group(introCast.Count > 1 ? "PRESENTADOS" : "PRESENTADO");
            introCastLabel = Ui.Text(introCast.Count == 0 ? "nadie" : string.Join(", ", introCast.Select(a => a.name)), "t-small", gCast);
            introCastLabel.style.maxWidth = 260; introCastLabel.style.marginRight = 8; introCastLabel.style.alignSelf = Align.Center;
            Ui.Btn("Elegir cerebros", () => { sfx.Click(); ShowIntroCastModal(); }, "btn chip-btn", "icono_cerebro", gCast);
            var gCam = Group("CÁMARA");
            introCamBtns = new Dictionary<string, Button>();
            foreach (var (id, name) in IntroCams)
            {
                var cid = id;
                introCamBtns[id] = Ui.Btn(name, () => { sfx.Click(); SetIntroCam(cid); if (cid != "libre") RestartIntro(); }, "btn chip-btn seg" + (id == introCam ? " btn-on" : ""), null, gCam);
            }
            Ui.Hint(introCamBtns["libre"], hintLayer, "Cámara libre: botón derecho gira, rueda acerca y aleja, botón central desplaza.");
            var gScen = Group("ESCENARIO");
            ScenarioPicker(gScen, arenaScenario, id => { arenaScenario = id; BuildIntroWorld(); RestartIntro(); }, compact: true);

            introCleanExit = Ui.Btn("", () => SetIntroClean(false), "icon-btn clean-exit", "icono_ojo", screenLayer);
            introCleanExit.style.position = Position.Absolute; introCleanExit.style.right = 10; introCleanExit.style.top = 10; introCleanExit.style.opacity = 0.35f;
            introCleanExit.style.display = DisplayStyle.None;
        }

        void ShowIntroCastModal()
        {
            var m = Modal("¿A quien presentamos?", wide: true);
            var work = introCast.Select(a => a.CloneCfg()).ToList();
            IntroCastEditor(m, work);
            var row = Ui.El("row", m); row.style.justifyContent = Justify.FlexEnd; row.style.marginTop = 12;
            Ui.Btn("Cancelar", CloseModal, "btn", null, row).style.marginRight = 8;
            Ui.Btn("Aplicar", () => { sfx.Click(); CloseModal(); StartIntro(work); }, "btn btn-primary btn-big", "icono_play", row);
        }

        /// Lista editable de presentados (1 a 4): cerebro, forma, equipo y frase de cada uno.
        void IntroCastEditor(VisualElement parent, List<IntroActor> cast)
        {
            var brains = BrainStore.List();
            var box = Ui.El("col", parent);
            if (brains.Count == 0)
            {
                Ui.Text("Aún no hay cerebros guardados. La presentación presenta cerebros: crea uno (por ejemplo «Jimmy») y vuelve.", "t-body", box);
                Ui.Btn("Ir a Cerebros", () => { sfx.Click(); ShowBrains(); }, "btn btn-primary", "icono_cerebro", box).style.alignSelf = Align.FlexStart;
                cast.Clear();
                return;
            }
            // quita los que apuntan a cerebros borrados
            cast.RemoveAll(a => a.brainId != null && !brains.Any(b => b.id == a.brainId));
            if (cast.Count == 0) cast.Add(IntroFromBrain(brains[0]));
            void Render()
            {
                box.Clear();
                Ui.Text("Cada presentado cae del cielo, aterriza y dice su frase, uno detrás de otro. Sale con el nombre y el aspecto de su cerebro. Con equipos distintos (o dos tanques) se colocan como rivales.", "t-small", box);
                var names = brains.Select(b => $"{b.name} · {CharacterSpec.Get(b.kind).displayName}").ToList();
                for (int i = 0; i < cast.Count; i++)
                {
                    var a = cast[i]; int idx = i;
                    var r = Ui.El("list-row", box); r.style.flexWrap = Wrap.Wrap; r.style.alignItems = Align.Center;
                    var por = Ui.El("", r); por.style.width = 40; por.style.height = 40; por.style.marginRight = 8;
                    por.style.backgroundImage = new StyleBackground(Tex("retrato_" + a.kind.ToString().ToLower()));
                    var bdd = new DropdownField(names, Math.Max(0, brains.FindIndex(b => b.id == a.brainId))); bdd.style.width = 210; r.Add(bdd);
                    bdd.tooltip = "Cerebro";
                    var fdd = new DropdownField(IntroForms.Select(f => f.name).ToList(), Math.Max(0, Array.FindIndex(IntroForms, f => f.id == a.form))); fdd.style.width = 150; r.Add(fdd);
                    fdd.tooltip = "Cómo aparece";
                    var tdd = new DropdownField(new[] { "Sin equipo" }.Concat(IntroTeams.Select(t => t.name)).ToList(), a.team + 1); tdd.style.width = 150; r.Add(tdd);
                    tdd.tooltip = "Equipo (le pinta con su color)";
                    var tf = new TextField { value = a.phrase }; tf.style.width = 230; r.Add(tf); tf.tooltip = "Frase";
                    bdd.RegisterValueChangedCallback(_ =>
                    {
                        var b = brains[bdd.index];
                        if (a.phrase == IntroDefaultText(a.name) || string.IsNullOrWhiteSpace(a.phrase)) a.phrase = IntroDefaultText(b.name);
                        a.brainId = b.id; a.name = b.name; a.kind = b.kind; a.look = b.look; sfx.Click(); Render();
                    });
                    fdd.RegisterValueChangedCallback(_ => { a.form = IntroForms[fdd.index].id; sfx.Click(); });
                    tdd.RegisterValueChangedCallback(_ => { a.team = tdd.index - 1; sfx.Click(); });
                    tf.RegisterValueChangedCallback(e => a.phrase = e.newValue);
                    if (cast.Count > 1) Ui.Btn("Quitar", () => { sfx.Click(); cast.RemoveAt(idx); Render(); }, "btn chip-btn", null, r).style.marginLeft = 6;
                }
                var add = Ui.El("row", box); add.style.marginTop = 6; add.style.flexWrap = Wrap.Wrap;
                if (cast.Count < IntroMax)
                {
                    Ui.Btn("+ Añadir otro", () =>
                    {
                        sfx.Click();
                        var next = brains.FirstOrDefault(b => !cast.Any(c => c.brainId == b.id)) ?? brains[0];
                        var na = IntroFromBrain(next);
                        // mismo formato que el anterior, en el equipo contrario si lo tenia
                        var last = cast.Last(); na.form = last.form; if (last.team >= 0) na.team = (last.team + 1) % 2;
                        cast.Add(na); Render();
                    }, "btn chip-btn", "icono_cerebro", add).style.marginRight = 6;
                    Ui.Btn("Dos rivales (equipos)", () =>
                    {
                        sfx.Click();
                        if (cast.Count == 1) { var other = brains.FirstOrDefault(b => b.id != cast[0].brainId) ?? brains[0]; cast.Add(IntroFromBrain(other)); cast[1].form = cast[0].form; }
                        for (int i = 0; i < cast.Count; i++) cast[i].team = i % 2;
                        Render();
                    }, "btn chip-btn", null, add);
                }
                Ui.Text("Ejemplos: dos ratas (dos cerebros de rata); dos tanques contrarios (forma «Tanque», equipos distintos); dos jugadores de fútbol de equipos distintos (forma «Jugador de fútbol»). Se puede repetir el mismo cerebro.", "t-tiny", box).style.marginTop = 4;
            }
            Render();
        }

        void SetIntroClean(bool on)
        {
            introClean = on;
            introUi.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            introCleanExit.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) RestartIntro();
        }

        /// Camaras animadas (encuadre automatico) o libre (boton derecho y rueda), que empieza desde donde estaba la camara.
        void SetIntroCam(string id)
        {
            introCam = id;
            if (introCamBtns != null) foreach (var kv in introCamBtns) kv.Value.EnableInClassList("btn-on", kv.Key == id);
            if (id == "libre")
            {
                var (H, half) = IntroExtent();
                var tgt = new Vector3(0, 0.45f * H + 0.1f, 0);
                var d = cam.transform.position - tgt;
                if (d.sqrMagnitude < 0.01f) d = new Vector3(0, 1, -5);
                float dist = d.magnitude;
                float pitch = Mathf.Asin(Mathf.Clamp(-d.normalized.y, -1, 1)) * Mathf.Rad2Deg * -1f;
                float yaw = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
                rig.minDist = 0.6f; rig.maxDist = 60f; rig.minPitch = -80f; rig.maxPitch = 89f;
                rig.viewportHint = new Rect(0, 0, 1, 1); rig.ambient = false; rig.userControl = true;
                rig.enabled = true;
                cam.fieldOfView = 34f;
                rig.SetView(tgt, yaw, pitch, dist);
            }
            else rig.enabled = false;
        }

        (float H, float half) IntroExtent()
        {
            float H = introCast.Count == 0 ? 0.75f : introCast.Max(a => a.head * a.scale / (a.kind == CharacterKind.Cubo && a.form != "tanque" ? 1.16f : 1f));
            float half = introCast.Count <= 1 ? 0 : (introCast.Max(a => a.x) - introCast.Min(a => a.x)) / 2f;
            return (H, half);
        }

        // ----------------------------------------------------------------- animacion
        static float EaseOutElastic(float x) => x <= 0 ? 0 : x >= 1 ? 1 : Mathf.Pow(2, -10 * x) * Mathf.Sin((x * 10 - 0.75f) * (2 * Mathf.PI / 3)) + 1;

        void UpdateIntro()
        {
            if (introRoot == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            introT += dt;
            // turnos de palabra: cada uno habla cuando ha aterrizado y el anterior ha terminado su frase
            var order = introCast.OrderBy(a => a.delay).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                var a = order[i];
                if (a.talkAt >= 0) continue;
                float ready = a.delay + IntroLand + IntroTalk;
                if (i > 0)
                {
                    var p = order[i - 1];
                    if (p.talkAt < 0) break;
                    ready = Mathf.Max(ready, p.talkAt + (p.phrase ?? "").Length / IntroCps + 0.6f);
                }
                if (introT >= ready) a.talkAt = introT;
                break;
            }
            foreach (var a in introCast) UpdateIntroActor(a, dt);
            // solo se ve el bocadillo del que habla (o del ultimo que hablo)
            var speaker = order.LastOrDefault(a => a.talkAt >= 0);
            foreach (var a in introCast) if (a.bubble != null && a != speaker && a.popped) a.bubble.style.display = DisplayStyle.None;
            if (introCam != "libre") UpdateIntroCamera(dt);
        }

        void UpdateIntroActor(IntroActor a, float dt)
        {
            if (a.actor == null) return;
            float t = introT - a.delay, l = t - IntroLand;
            Vector3 pos = new Vector3(a.x, 0, 0), scl = Vector3.one;
            float yaw = a.yaw, roll = 0f, tilt = 0f, shadowK = 1f;
            int eyes = 0;   // 0 normal, 1 feliz, 2 mareado
            bool talking = a.talkAt >= 0;
            float w = talking ? introT - a.talkAt : -1;

            if (t < IntroFall) { pos.y = 60f; shadowK = 0f; }
            else if (t < IntroLand)
            {
                if (!a.whistled) { a.whistled = true; sfx.Whistle(); }
                float x = (t - IntroFall) / (IntroLand - IntroFall);
                pos.y = IntroDrop * (1 - x * x);
                scl = new Vector3(0.86f, 1.22f, 0.86f);
                yaw = a.yaw + (1 - x) * 540f;          // gira mientras cae y llega mirando a la camara
                tilt = Mathf.Sin(x * Mathf.PI * 3) * 8f;
                shadowK = Mathf.Lerp(0.25f, 1f, x);
            }
            else
            {
                if (!a.landed)
                {
                    a.landed = true; introShake = Mathf.Max(introShake, 0.14f);
                    sfx.Thud(); a.puff.Play(); a.puff2.Play();
                }
                // aplastado al tocar el suelo y recuperacion elastica
                if (l < 0.75f) { float s = Mathf.LerpUnclamped(0.5f, 1f, EaseOutElastic(l / 0.75f)); scl = new Vector3(1f / Mathf.Sqrt(s), s, 1f / Mathf.Sqrt(s)); }
                if (l < 0.85f) eyes = 2;
                // sacude la cabeza (mareo) y da un saltito
                if (l > 0.55f && l < 1.0f) roll = Mathf.Sin((l - 0.55f) * 28f) * 9f * (1 - (l - 0.55f) / 0.45f);
                if (l > 1.0f && l < 1.42f) { float h = (l - 1.0f) / 0.42f; pos.y = 0.32f * Mathf.Sin(h * Mathf.PI); scl = new Vector3(0.95f, 1.08f, 0.95f); }
                if (l >= 1.42f && l < 1.6f) { float s = 1f - 0.12f * Mathf.Sin((l - 1.42f) / 0.18f * Mathf.PI); scl = new Vector3(1f / Mathf.Sqrt(s), s, 1f / Mathf.Sqrt(s)); }
                // saludo (cuando le toca hablar)
                if (talking)
                {
                    eyes = 1;
                    float fade = Mathf.Clamp01(1.5f - w * 0.45f);
                    roll = Mathf.Sin(w * 7f) * 7f * fade;
                    pos.y = Mathf.Abs(Mathf.Sin(w * 7f)) * 0.05f * fade;
                    if (!a.celebrated) { a.celebrated = true; a.confetti.Play(); }
                    if (!a.popped) { a.popped = true; sfx.Pop(); if (a.bubble != null) a.bubble.style.display = DisplayStyle.Flex; }
                    // texto letra a letra con voz de pitidos
                    string text = a.phrase ?? "";
                    int n = Mathf.Min(text.Length, Mathf.FloorToInt(w * IntroCps));
                    while (a.shown < n)
                    {
                        char ch = text[a.shown++];
                        if (char.IsLetterOrDigit(ch) && a.shown % 2 == 1)
                            sfx.Blip((ch * 7) % 8, a.form == "tanque" ? 260f : a.kind == CharacterKind.Persona ? 330f : a.kind == CharacterKind.Rata ? 900f : a.kind == CharacterKind.Coche ? 300f : 520f);
                    }
                    if (a.bubbleText != null) a.bubbleText.text = text.Substring(0, a.shown) + (a.shown < text.Length ? "<alpha=#00>" + text.Substring(a.shown) : "");
                    if (a.bubble != null) { float pop = Mathf.Clamp01(w / 0.22f); a.bubble.style.scale = new Scale(Vector3.one * Mathf.LerpUnclamped(0.3f, 1f, EaseOutElastic(pop))); }
                }
                else eyes = l < 0.85f ? 2 : 0;
                // respiracion en reposo
                if (l > 1.6f) scl.y *= 1f + 0.015f * Mathf.Sin(introT * 3.2f + a.x);
            }

            a.actor.localPosition = pos;
            a.model.localRotation = Quaternion.Euler(tilt, yaw, roll);
            a.model.localScale = Vector3.Scale(Vector3.one * a.scale, scl);
            float sr = (a.form == "tanque" || a.kind == CharacterKind.Coche ? 1.1f : a.kind == CharacterKind.Persona ? 0.75f : 0.9f) * shadowK * Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(pos.y / IntroDrop));
            a.shadow.localScale = new Vector3(sr, sr, 1);
            if (a.ball)
            {
                // el balon cae con el y luego descansa delante de sus pies
                var fwd = Quaternion.Euler(0, a.yaw, 0) * Vector3.forward;
                var rest = new Vector3(a.x, 0.15f, 0) + fwd * 0.55f;
                a.ball.localPosition = a.landed ? rest : rest + Vector3.up * pos.y;
                a.ball.localRotation = Quaternion.Euler(introT * 40f, 0, 0);
            }

            // ojos (cubo): mareado al aterrizar, feliz al saludar, parpadeo el resto del tiempo
            if (a.happy) a.happy.gameObject.SetActive(eyes == 1);
            if (a.xEyes) a.xEyes.gameObject.SetActive(eyes == 2);
            foreach (var e in new[] { a.eyeL, a.eyeR, a.pupL, a.pupR }) if (e) e.gameObject.SetActive(eyes == 0);
            a.blinkT -= dt; if (a.blinkT < 0) a.blinkT = UnityEngine.Random.Range(1.6f, 3.5f);
            foreach (var e in new[] { a.eyeL, a.eyeR }) if (e) { var s = e.localScale; s.y = a.blinkT < 0.12f ? 0.15f : 1f; e.localScale = s; }
            // brazos (persona): saludo
            float wv = talking ? Mathf.Sin(w * 9f) : 0f;
            if (a.armR && a.rest.TryGetValue(a.armR, out var rr)) a.armR.localRotation = talking ? rr * Quaternion.Euler(0, 0, 130f + wv * 25f) : !a.landed ? rr * Quaternion.Euler(0, 0, 150f) : rr;
            if (a.armL && a.rest.TryGetValue(a.armL, out var rl)) a.armL.localRotation = !a.landed ? rl * Quaternion.Euler(0, 0, -150f) : rl;

            // bocadillo sobre la cabeza (punto mas alto real del modelo)
            if (a.bubble != null && a.bubble.style.display == DisplayStyle.Flex && a.bubble.panel != null)
            {
                float topY = a.actor.position.y;
                foreach (var r in a.model.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)) topY = Mathf.Max(topY, r.bounds.max.y);
                var head = new Vector3(a.actor.position.x, topY + 0.12f, a.actor.position.z);
                var p = RuntimePanelUtils.CameraTransformWorldToPanel(a.bubble.panel, head, cam);
                a.bubble.style.left = p.x; a.bubble.style.top = p.y;
            }
        }

        void UpdateIntroCamera(float dt)
        {
            var (H, half) = IntroExtent();
            // con varios, se aleja lo necesario para que quepan todos
            float wide = half * 1.25f;
            float l = introT - IntroLand;
            float dolly = 1f - 0.12f * Mathf.SmoothStep(0, 1, Mathf.Clamp01((l - 0.6f) / 3.5f));   // se acerca despacio tras el aterrizaje
            Vector3 eye, look;
            switch (introCam)
            {
                case "cercana": eye = new Vector3(0, 0.6f * H + 0.55f, -(2.6f + 1.8f * H + wide * 1.6f)); look = new Vector3(0, 0.45f * H + 0.1f, 0); break;
                case "contrapicado": eye = new Vector3(0.3f, 0.3f, -(3.4f + 1.6f * H + wide * 1.7f)); look = new Vector3(0, 0.75f * H + 0.15f, 0); break;
                case "lateral": eye = new Vector3(2.4f + H + wide * 0.6f, 0.6f * H + 0.8f, -(2.6f + 1.4f * H + wide * 1.5f)); look = new Vector3(0, 0.5f * H + 0.2f, 0); break;
                case "general": eye = new Vector3(2.2f, 3.0f + H, -(6.2f + 1.5f * H + wide * 1.4f)); look = new Vector3(0, 0.5f * H + 0.3f, 0); break;
                default: eye = new Vector3(0, 0.6f * H + 0.95f, -(4.6f + 2.4f * H + wide * 1.7f)); look = new Vector3(0, 0.3f * H + 0.05f, 0); break;
            }
            eye = look + (eye - look) * dolly;
            introShake = Mathf.Max(0, introShake - dt * 0.35f);
            var jitter = introShake > 0 ? new Vector3(Mathf.PerlinNoise(introT * 30f, 0) - 0.5f, Mathf.PerlinNoise(0, introT * 30f) - 0.5f, 0) * introShake * 2f : Vector3.zero;
            cam.transform.position = eye + jitter;
            cam.transform.rotation = Quaternion.LookRotation(look - eye);
            cam.lensShift = Vector2.zero; cam.fieldOfView = 34f;
        }

        // ----------------------------------------------------------------- selector de escenario (fondo + suelo)
        /// Dos desplegables (fondo y suelo) y un boton "Sorpresa". onChange recibe el id compuesto ("fondo" o "fondo+suelo").
        VisualElement ScenarioPicker(VisualElement parent, string current, Action<string> onChange, bool compact = false)
        {
            var (bg, fl) = Scenery.Parse(current);
            var box = Ui.El(compact ? "row" : "col", parent);
            var bgDd = new DropdownField(compact ? null : "Fondo", Scenery.All.Select(s => s.name).ToList(), Math.Max(0, Array.FindIndex(Scenery.All, s => s.id == bg)));
            var flDd = new DropdownField(compact ? null : "Suelo", Scenery.Floors.Select(s => s.name).ToList(), Math.Max(0, Array.FindIndex(Scenery.Floors, s => s.id == fl)));
            box.Add(bgDd); box.Add(flDd);
            if (compact) { bgDd.style.width = 150; flDd.style.width = 170; bgDd.tooltip = "Fondo"; flDd.tooltip = "Suelo"; }
            else foreach (var dd in new[] { bgDd, flDd }) { dd.labelElement.style.minWidth = 90; dd.labelElement.style.width = 90; }
            var row = compact ? box : Ui.El("row", box);
            Label desc = null;
            if (!compact) { desc = Ui.Text(Scenery.All[bgDd.index].desc, "t-tiny", box); desc.style.whiteSpace = WhiteSpace.Normal; }
            void Fire()
            {
                if (desc != null) desc.text = Scenery.All[bgDd.index].desc + (flDd.index == 0 ? $" Suelo: {Scenery.Floors[Array.FindIndex(Scenery.Floors, f => f.id == Scenery.DefaultFloor(Scenery.All[bgDd.index].id))].name.ToLowerInvariant()}." : "");
                onChange(Scenery.Compose(Scenery.All[bgDd.index].id, Scenery.Floors[flDd.index].id));
            }
            bgDd.RegisterValueChangedCallback(_ => { sfx.Click(); Fire(); });
            flDd.RegisterValueChangedCallback(_ => { sfx.Click(); Fire(); });
            var rnd = Ui.Btn("Sorpresa", () =>
            {
                var r = new System.Random(Environment.TickCount);
                bgDd.SetValueWithoutNotify(Scenery.All[r.Next(Scenery.All.Length)].name);
                flDd.SetValueWithoutNotify(Scenery.Floors[r.Next(2) == 0 ? 0 : r.Next(1, Scenery.Floors.Length)].name);
                sfx.Click(); Fire();
            }, "btn chip-btn", null, row);
            rnd.style.marginLeft = 6;
            Ui.Hint(rnd, hintLayer, "Fondo y suelo al azar.");
            if (desc != null) desc.text = Scenery.All[bgDd.index].desc + (flDd.index == 0 ? $" Suelo: {Scenery.Floors[Array.FindIndex(Scenery.Floors, f => f.id == Scenery.DefaultFloor(Scenery.All[bgDd.index].id))].name.ToLowerInvariant()}." : "");
            return box;
        }
    }
}
