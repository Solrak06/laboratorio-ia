// Menu principal, nuevo experimento, mis experimentos, ajustes, tutorial y pausa.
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
        readonly List<AgentView> menuAgents = new List<AgentView>();

        static readonly (CharacterKind kind, string portrait)[] Characters =
        {
            (CharacterKind.Cubo, "retrato_cubo"), (CharacterKind.Rata, "retrato_rata"),
            (CharacterKind.Persona, "retrato_persona"), (CharacterKind.Coche, "retrato_coche"),
        };

        // ----------------------------------------------------------------- menu principal
        public void ShowMenu()
        {
            if (screen == Screen.Laboratorio) SaveActiveBrain();
            if (screen == Screen.Arena || screen == Screen.Estudio) LeaveArena();
            if (screen == Screen.Presentacion) LeaveIntro();
            cam.rect = new Rect(0, 0, 1, 1); rig.enabled = true;
            activeBrain = null; run.look = null; if (arenaView) arenaView.look0 = null;
            if (session != null && save != null) Store.SaveSession(save, session);
            run.Stop(); run.ClearAgents();
            editor.active = false;
            CerrarTaller();
            // el Inicio no tiene escena 3D: se suelta lo que hubiera cargado la pantalla anterior
            if (view.root) Destroy(view.root.gameObject);
            menuAgents.Clear(); rig.ambient = false; rig.userControl = false;
            cam.enabled = false;   // ya: una sola imagen con los efectos de la arena reserva 200 MB de texturas que no se sueltan
            Inicio(); Resources.UnloadUnusedAssets();
        }

        Button MenuButton(VisualElement parent, string text, string icon, Action a, bool primary = false)
        {
            var b = Ui.Btn(text, () => { sfx.Click(); a(); }, "menu-btn" + (primary ? " menu-btn-primary" : ""), icon, parent);
            return b;
        }

        void LoadSessionById(string id)
        {
            var (s, live, err) = Store.LoadSession(id);
            if (err != null) { ShowError("No se pudo cargar el experimento", err); return; }
            save = s; session = live;
            EnterLab(false);
        }

        public void ShowError(string title, string detail)
        {
            var m = Modal(title);
            var e = Ui.El("empty", m);
            Ui.IconEl("icono_ayuda", "empty-icon", e);
            Ui.Text(detail, "t-body", e);
            Ui.Text("Puedes volver al menu o crear un experimento nuevo. Los demás guardados no se han tocado.", "t-small", e);
        }

        // ----------------------------------------------------------------- nuevo experimento
        int pickLevel = 0; CharacterKind pickChar = CharacterKind.Cubo;
        public void ShowNewExperiment()
        {
            var m = Modal("Nuevo experimento", wide: true);
            Ui.Text("1. Elige el minijuego", "section-title", m);
            var levelRow = Ui.El("row", m);
            var levels = Levels.All().ToList();
            var cards = new List<VisualElement>();
            string[] thumbs = { "meta_visible", "desvio", "luz_roja", "escena_volcan" };
            string[] descs = { "Llegar a la bandera en una sala abierta.", "Un muro corta el camino: hay que rodearlo.", "Moverse en rojo elimina. Cruza la línea con limite de tiempo.", "Escapa del volcán: la lava avanza por el laberinto." };
            for (int i = 0; i < levels.Count + 1; i++)
            {
                int idx = i;
                bool blank = i == levels.Count;
                var card = Ui.El("exp-card", levelRow);
                card.style.width = 190; card.style.marginRight = 12;
                var th = Ui.El("exp-thumb", card);
                var tex = blank ? null : Tex(thumbs[i]);
                if (tex) th.style.backgroundImage = new StyleBackground(tex);
                else Ui.IconEl("icono_matraz", "empty-icon", th).style.alignSelf = Align.Center;
                var body = Ui.El("exp-body", card);
                Ui.Text(blank ? "Nivel en blanco" : levels[i].name, "exp-title", body).style.fontSize = 16;
                Ui.Text(blank ? "Crea tu propio nivel con el editor." : descs[i], "exp-desc", body);
                card.RegisterCallback<ClickEvent>(e => { pickLevel = idx; sfx.Click(); foreach (var c in cards) c.RemoveFromClassList("exp-card-on"); card.AddToClassList("exp-card-on"); });
                cards.Add(card);
                if (i == pickLevel) card.AddToClassList("exp-card-on");
            }
            Ui.Text("2. Elige el cerebro / personaje (cada uno aprende con un algoritmo distinto)", "section-title", m).style.marginTop = 14;
            var brow = Ui.El("row", m); brow.style.alignItems = Align.FlexStart;
            var blist = Ui.El("col", brow); blist.style.width = 270;
            var detail = new ScrollView(); detail.style.flexGrow = 1; detail.style.height = 300; brow.Add(detail);
            var ccards = new List<VisualElement>();
            void RenderBrain()
            {
                for (int i = 0; i < ccards.Count; i++) ccards[i].EnableInClassList("brain-card-on", (CharacterKind)i == pickChar);
                detail.Clear(); BrainDetail(detail.contentContainer, pickChar);
            }
            foreach (var (kind, portrait) in Characters)
            {
                var bi = BrainInfo.For(kind);
                var card = Ui.El("brain-card", blist); card.style.paddingTop = 6; card.style.paddingBottom = 6; card.style.marginBottom = 6;
                var por = Ui.El("brain-portrait", card); por.style.width = 44; por.style.height = 44; por.style.backgroundImage = new StyleBackground(Tex(portrait));
                var col = Ui.El("col fill", card);
                Ui.Text(bi.title, "t-h3", col); Ui.Text(bi.family, "t-tiny t-orange", col);
                var k = kind;
                card.RegisterCallback<ClickEvent>(e => { pickChar = k; sfx.Click(); RenderBrain(); });
                ccards.Add(card);
            }
            RenderBrain();
            var bottom = Ui.El("row", m); bottom.style.marginTop = 16; bottom.style.justifyContent = Justify.FlexEnd;
            Ui.Btn("Crear y abrir el laboratorio", () =>
            {
                sfx.Click();
                var lvl = pickLevel < levels.Count ? levels[pickLevel] : BlankLevel();
                StartExperiment(lvl, pickChar, $"{lvl.name} · {CharacterSpec.Get(pickChar).displayName}", openEditor: pickLevel >= levels.Count);
            }, "btn btn-primary btn-big", "icono_play", bottom);
        }

        static LevelDef BlankLevel() => new LevelDef { name = "Mi nivel", mode = GameMode.Meta, halfX = 6, halfY = 6, startX = -4, startY = -4, startHeading = 0.785f, goalX = 4, goalY = 4 };

        public void StartExperiment(LevelDef lvl, CharacterKind kind, string title, bool openEditor = false)
        {
            session = new Session(kind, lvl.Clone(), Environment.TickCount & 0xFFFF);
            save = new SessionSave { id = DateTime.Now.ToString("yyyyMMdd-HHmmss"), title = title, character = kind };
            EnterLab(openEditor);
        }

        // ----------------------------------------------------------------- mis experimentos
        public void ShowMyExperiments()
        {
            var m = Modal("Mis experimentos", wide: true);
            var tabs = Ui.El("row", m); tabs.style.marginBottom = 10;
            var list = new ScrollView(); list.AddToClassList("scroll"); list.style.maxHeight = 520; m.Add(list);
            void Sessions()
            {
                list.Clear();
                var all = Store.ListSessions();
                if (all.Count == 0) { EmptyState(list, "Aún no has guardado experimentos", "Crea uno con «Nuevo experimento»; se guarda al salir al menu o con Guardar."); return; }
                foreach (var s in all)
                {
                    var row = Ui.El("list-row", list);
                    var por = Ui.El("", row); por.style.width = 54; por.style.height = 54; por.style.marginRight = 12;
                    por.style.backgroundImage = new StyleBackground(Tex("retrato_" + s.character.ToString().ToLower()));
                    var col = Ui.El("col fill", row);
                    Ui.Text(s.title, "t-h3", col);
                    Ui.Text($"{CharacterSpec.Get(s.character).algorithmName} · {s.trainingAttempts} intentos · " +
                            (s.goalReached ? $"objetivo conseguido en el intento {s.goalReachedAtAttempt}" : "objetivo aún no conseguido") + $" · {s.savedAt}", "t-small", col);
                    var id = s.id;
                    Ui.Btn("Abrir", () => { CloseModal(); LoadSessionById(id); }, "btn btn-primary", null, row).style.marginRight = 8;
                    Ui.Btn("Borrar", () => Confirm("¿Borrar este experimento?", "Se elimina su cerebro y su historial. No se puede deshacer.", () => { Store.DeleteSession(id); ShowMyExperiments(); }), "btn", null, row);
                }
            }
            void LevelsTab()
            {
                list.Clear();
                var all = Store.ListLevels().Where(x => !x.file.StartsWith("exp-")).ToList();
                if (all.Count == 0) { EmptyState(list, "No hay niveles guardados", "En el editor pulsa «Guardar nivel» para reutilizarlo con otros personajes."); return; }
                foreach (var (file, lvl, mod) in all)
                {
                    var row = Ui.El("list-row", list);
                    var col = Ui.El("col fill", row);
                    Ui.Text(lvl.name, "t-h3", col);
                    Ui.Text($"{(lvl.mode == GameMode.Meta ? "Llegar a la meta" : "Luz roja, luz verde")} · {lvl.walls.Count} muros · {mod:yyyy-MM-dd HH:mm}", "t-small", col);
                    var l = lvl; var f = file;
                    foreach (var (kind, _) in Characters)
                    {
                        var k = kind;
                        Ui.Btn(CharacterSpec.Get(kind).displayName, () => { CloseModal(); StartExperiment(l, k, $"{l.name} · {CharacterSpec.Get(k).displayName}"); }, "btn", null, row).style.marginRight = 6;
                    }
                    Ui.Btn("Borrar", () => Confirm("¿Borrar este nivel?", "Los experimentos que ya lo usan conservan su copia.", () => { Store.DeleteLevel(f); ShowMyExperiments(); }), "btn", null, row);
                }
            }
            Button b1 = null, b2 = null;
            b1 = Ui.Btn("Experimentos", () => { b1.AddToClassList("btn-on"); b2.RemoveFromClassList("btn-on"); Sessions(); }, "btn btn-on", "icono_cerebro", tabs);
            b2 = Ui.Btn("Niveles", () => { b2.AddToClassList("btn-on"); b1.RemoveFromClassList("btn-on"); LevelsTab(); }, "btn", "icono_carpeta", tabs);
            b2.style.marginLeft = 8;
            Sessions();
        }

        void EmptyState(VisualElement parent, string title, string text)
        {
            var e = Ui.El("empty", parent);
            Ui.IconEl("icono_carpeta", "empty-icon", e);
            Ui.Text(title, "t-h3", e);
            Ui.Text(text, "t-small", e).style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        public void Confirm(string title, string text, Action yes)
        {
            var m = Modal(title);
            Ui.Text(text, "t-body", m);
            var row = Ui.El("row", m); row.style.justifyContent = Justify.FlexEnd; row.style.marginTop = 16;
            Ui.Btn("Cancelar", CloseModal, "btn", null, row).style.marginRight = 8;
            Ui.Btn("Confirmar", () => { CloseModal(); yes(); }, "btn btn-primary", null, row);
        }

        // ----------------------------------------------------------------- ajustes
        public void ShowSettings()
        {
            var m = Modal("Ajustes");
            var sv = new ScrollView(); sv.style.maxHeight = 600; m.Add(sv); m = sv.contentContainer;
            Ui.Text("Sonido", "section-title", m);
            var vol = new Slider("Volumen general", 0, 1) { value = Settings.MasterVolume };
            vol.RegisterValueChangedCallback(e => Settings.MasterVolume = e.newValue);
            m.Add(vol);
            var sfxT = new Toggle("Efectos de sonido") { value = Settings.Sfx };
            sfxT.RegisterValueChangedCallback(e => { Settings.Sfx = e.newValue; sfx.Click(); });
            m.Add(sfxT);
            var mus = new Toggle("Música de fondo") { value = Settings.Music };
            mus.RegisterValueChangedCallback(e => Settings.Music = e.newValue);
            m.Add(mus);
            var musV = new Slider("Volumen de la música", 0, 1) { value = Settings.MusicVolume };
            musV.RegisterValueChangedCallback(e => Settings.MusicVolume = e.newValue);
            m.Add(musV);
            Ui.Text("Pantalla", "section-title", m).style.marginTop = 12;
            var dark = new Toggle("Modo oscuro") { value = Settings.DarkMode };
            dark.RegisterValueChangedCallback(e => { Settings.DarkMode = e.newValue; ApplyTheme(); });
            m.Add(dark);
            var sh = new DropdownField("Sombras", new List<string> { "Sin sombras", "Simples", "Suaves" }, Settings.Shadows);
            sh.RegisterValueChangedCallback(e => { Settings.Shadows = sh.index; ApplyShadows(); });
            m.Add(sh);
            var resNames = Settings.Resolutions.Select(r => $"{r.x} x {r.y}").Prepend("Automatica").ToList();
            var res = new DropdownField("Resolución", resNames, Settings.ResolutionIndex + 1);
            res.RegisterValueChangedCallback(e => { Settings.ResolutionIndex = res.index - 1; Settings.ApplyDisplay(); });
            m.Add(res);
            var fs = new Toggle("Pantalla completa (F11)") { value = Settings.Fullscreen };
            fs.RegisterValueChangedCallback(e => { Settings.Fullscreen = e.newValue; Settings.ApplyDisplay(); });
            m.Add(fs);
            Ui.Text("Aprendizaje", "section-title", m).style.marginTop = 12;
            var copies = new SliderInt("Copias que entrenan a la vez", 1, 32) { value = Settings.Copies, showInputField = true };
            copies.RegisterValueChangedCallback(e => { Settings.Copies = e.newValue; if (arena?.session != null && !arena.Busy) arena.session.SetCopies(e.newValue); });
            m.Add(copies);
            Ui.Text("Como las salas en paralelo de AI Warehouse: en cada intento juegan varias copias a la vez, se ve la primera y el cerebro aprende de todas. Mas copias = aprende en muchos menos intentos. Las pruebas también juegan ese número de partidas, así que un objetivo no se da por conseguido por suerte. 1 = una sola partida por intento (mucho mas lento).", "t-tiny", m);
            var stopAt = new SliderInt("Dejar de entrenar en el examen nº", 0, 200) { value = Settings.StopAtTest, showInputField = true };
            stopAt.RegisterValueChangedCallback(e => Settings.StopAtTest = e.newValue);
            m.Add(stopAt);
            Ui.Text("El entrenamiento automático se detiene al llegar a esa prueba (para grabarla o revisarla). 0 = no se detiene hasta conseguir el objetivo.", "t-tiny", m);
            Ui.Text("Laboratorio", "section-title", m).style.marginTop = 12;
            var rays = new Toggle("Mostrar estelas del recorrido") { value = Settings.ShowTrails };
            rays.RegisterValueChangedCallback(e => Settings.ShowTrails = e.newValue);
            m.Add(rays);
            var te = new SliderInt("Prueba sin azar cada (intentos)", 1, 40) { value = Settings.TestEvery, showInputField = true };
            te.RegisterValueChangedCallback(e => { Settings.TestEvery = e.newValue; if (session != null) session.testEvery = e.newValue; });
            m.Add(te);
            Ui.Text("Menos pruebas = mas intentos por minuto; mas pruebas = se ve antes cuando ya lo ha conseguido.", "t-tiny", m);
            var disp = new DropdownField("Copias en pantalla", new List<string> { "Todas igual", "Una resaltada y el resto transparentes", "Solo una" }, Settings.TestDisplay);
            disp.RegisterValueChangedCallback(e => Settings.TestDisplay = disp.index);
            m.Add(disp);
            var stop = new Toggle("Parar y avisar la primera vez que se supera una prueba") { value = Settings.PauseOnFirstPass };
            stop.RegisterValueChangedCallback(e => Settings.PauseOnFirstPass = e.newValue);
            m.Add(stop);
            Ui.Text($"Los datos se guardan en: {Store.Root}", "t-tiny", m).style.marginTop = 14;
        }

        // ----------------------------------------------------------------- tutorial
        int tutPage;
        static readonly (string icon, string title, string text)[] Tutorial =
        {
            ("icono_matraz", "1. Construye la prueba", "En el editor eliges piezas en la barra de arriba y las colocas con un clic: muros, meta, inicio o la muñeca de «Luz roja, luz verde». Q/E giran, Supr borra, Ctrl+Z deshace."),
            ("icono_ojo", "2. El agente observa", "Cada décima de segundo recibe 16 numeros: hacia donde queda el objetivo, su velocidad, 7 rayos que miden la distancia a los muros y el estado de la luz. No ve la pantalla."),
            ("icono_cerebro", "3. Decide... al principio al azar", "El cerebro empieza vacío: sus primeras acciones son casi al azar. «Un intento» juega una vez; al terminar, el cerebro se ajusta con lo que pasó."),
            ("icono_estrella", "4. Recompensa y castigo", "Avanzar hacia el objetivo suma, llegar suma mucho, perder el tiempo resta y moverse en rojo resta (y elimina). Así descubre por si mismo que conviene pararse cuando la muñeca mira."),
            ("icono_play", "5. Entrenar", "Repite intentos sin parar y, cada pocos, hace un examen sin azar. Se detiene solo cuando aprueba 3 seguidos: entonces lo sabe de verdad."),
            ("icono_grafico", "6. Cuatro formas de aprender", "Cubo: PPO (red neuronal). Rata: Q-learning (tabla). Persona: entropía cruzada (una multitud que se refina). Coche: algoritmo genético (los mejores conductores tienen descendencia)."),
        };
        public void ShowTutorial()
        {
            var m = Modal("Cómo funciona", wide: true);
            var page = Ui.El("tut-page", m);
            var dots = Ui.El("row", m); dots.style.justifyContent = Justify.Center; dots.style.marginTop = 16;
            var nav = Ui.El("row", m); nav.style.justifyContent = Justify.SpaceBetween; nav.style.marginTop = 12;
            void Render()
            {
                page.Clear(); dots.Clear();
                var (icon, title, text) = Tutorial[tutPage];
                var art = Ui.El("tut-art", page); Ui.IconEl(icon, "icon", art);
                var col = Ui.El("col fill", page);
                Ui.Text(title, "t-h1", col);
                Ui.Text(text, "t-body", col).style.fontSize = 16;
                for (int i = 0; i < Tutorial.Length; i++) Ui.El("dot" + (i == tutPage ? " dot-on" : ""), dots);
            }
            Ui.Btn("Anterior", () => { tutPage = Mathf.Max(0, tutPage - 1); Render(); }, "btn", "icono_anterior", nav);
            Ui.Btn("Siguiente", () => { if (tutPage == Tutorial.Length - 1) { Settings.TutorialSeen = true; CloseModal(); } else { tutPage++; Render(); } }, "btn btn-primary", "icono_siguiente", nav);
            tutPage = 0; Render();
        }

        // ----------------------------------------------------------------- pausa
        public void ShowPause()
        {
            bool wasAuto = run.mode == RunMode.Automatico;
            float prevSpeed = run.speed;
            bool paused = run.Busy;
            if (paused) Time.timeScale = 0;
            var m = Modal("Pausa");
            m.parent.parent.RegisterCallback<DetachFromPanelEvent>(e => Time.timeScale = 1);
            Ui.Text(run.Busy ? "La simulación está en pausa. El intento en curso continuará al volver." : "No hay ningún intento en marcha.", "t-small", m);
            void Item(string t, string icon, Action a, bool primary = false)
            {
                var b = MenuButton(m, t, icon, () => { Time.timeScale = 1; a(); }, primary);
            }
            Item("Continuar", "icono_play", CloseModal, true);
            Item("Guardar experimento", "icono_guardar", () => { Store.SaveSession(save, session); SaveActiveBrain(); Toast("Experimento guardado"); CloseModal(); });
            Item("Ajustes", "icono_ajustes", ShowSettings);
            Item("Cómo funciona", "icono_ayuda", ShowTutorial);
            Item("Volver al menu principal (se guarda)", "icono_anterior", () => { CloseModal(); ShowMenu(); });
            Item("Salir del juego (se guarda)", "icono_siguiente", () => { Store.SaveSession(save, session); Application.Quit(); });
        }
    }
}
