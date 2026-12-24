// Pantalla del laboratorio: la accion ocupa la pantalla; los paneles se abren bajo demanda.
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
        bool editMode, paletteOpen = true, drawerOpen;
        VisualElement paletteWrap, paletteBody, toolsCol, hud, statsCard, drawer, levelPop;
        Label banner, hudAttempt, hudSub, hudTimer, hudStatus, lightLabel, statAttempts, statSuccess, statGoal, brainInfo, brainBtnLabel;
        VisualElement lightDot, brainBtnPortrait;
        Label obsDir, obsDist, obsSpeed, obsRays, obsLight, actMove, actTurn, rewStep, rewTotal;
        VisualElement[] probBars;
        LineChart chart;
        Button runBtn, autoBtn, champBtn, editBtn, trainBtn, resetBtn, infoBtn;
        readonly Dictionary<string, Button> toolBtns = new Dictionary<string, Button>();
        readonly Dictionary<string, Button> speedBtns = new Dictionary<string, Button>();
        string paletteCategory = "Estructura";

        void EnterLab(bool openEditor)
        {
            foreach (var a in menuAgents) if (a) { Destroy(a.trail.gameObject); Destroy(a.gameObject); }
            menuAgents.Clear();
            screen = Screen.Laboratorio;
            rig.ambient = false; rig.userControl = true;
            view.Build(session.level, true);
            run.Bind(session);
            ClearScreen();
            BuildLabUi();
            SetEditMode(openEditor);
            rig.Frame(session.level.halfX, session.level.halfY, true);
            Store.SaveSession(save, session);
            if (!Settings.TutorialSeen && !skipTutorial) ShowTutorial();
        }

        void SetEditMode(bool on)
        {
            if (on && run.Busy) { Toast("Deten el entrenamiento para editar el nivel"); return; }
            editMode = on;
            editor.active = on;
            if (!on) { editor.SetTool("seleccionar"); CloseLevelPop(); }
            paletteWrap.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            toolsCol.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            hud.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            statsCard.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            drawer.style.display = !on && drawerOpen ? DisplayStyle.Flex : DisplayStyle.None;
            editBtn.EnableInClassList("tab-on", on); trainBtn.EnableInClassList("tab-on", !on);
            UpdateViewport();
            if (!on) run.ClearAgents();
        }

        void UpdateViewport()
        {
            // zona libre real (los paneles se pliegan): la escena se encuadra en ella
            float top = 0.08f, bottom = 0.11f, left = 0.01f, right = 0.01f;
            if (editMode) { left = 0.05f; top = paletteOpen ? 0.2f : 0.12f; }
            else if (drawerOpen) right = 0.23f;
            rig.viewportHint = new Rect(left, bottom, 1 - left - right, 1 - top - bottom);
            rig.Frame(session.level.halfX, session.level.halfY, false);
        }

        // ----------------------------------------------------------------- construccion
        void BuildLabUi()
        {
            var lay = Ui.El("screen col", screenLayer); lay.pickingMode = PickingMode.Ignore;
            BuildTopBar(lay);

            // paleta compacta estilo Mario Maker (plegable)
            paletteWrap = Ui.El("", lay); paletteWrap.style.alignSelf = Align.Center; paletteWrap.style.marginTop = 8;
            var pp = Ui.Panel(paletteWrap, "panel-tight glass");
            var prow = Ui.El("row", pp);
            var cats = Ui.El("col", prow); cats.style.marginRight = 8;
            paletteBody = Ui.El("row", prow);
            var fold = Ui.Btn("", () => { paletteOpen = !paletteOpen; RenderPalette(cats); UpdateViewport(); }, "icon-btn", "icono_anterior", prow);
            fold.style.rotate = new Rotate(90); fold.style.marginLeft = 6;
            Ui.Hint(fold, hintLayer, "Plegar / desplegar la paleta de objetos");
            RenderPalette(cats);
            editor.Changed += () => { if (screen == Screen.Laboratorio && editMode) RenderPalette(cats); };

            var mid = Ui.El("row fill", lay); mid.pickingMode = PickingMode.Ignore; mid.style.alignItems = Align.FlexStart;
            toolsCol = Ui.El("col", mid); toolsCol.style.marginLeft = 12; toolsCol.style.marginTop = 10;
            var tp = Ui.Panel(toolsCol, "panel-tight glass");
            void Tool(string id, string label, string icon, Action a)
            {
                var b = Ui.Btn("", () => { sfx.Click(); a(); RefreshTools(); }, "icon-btn", icon, tp);
                b.style.marginLeft = 0; b.style.marginBottom = 6;
                Ui.Hint(b, hintLayer, label);
                toolBtns[id] = b;
            }
            Tool("seleccionar", "Seleccionar y mover (arrastrar)", "icono_ojo", () => editor.SetTool("seleccionar"));
            Tool("girar", "Girar la pieza seleccionada 45° (Q / E)", "icono_velocidad", () => editor.RotateSelected(45));
            Tool("borrar", "Borrar: clic sobre una pieza (o Supr)", "icono_pausa", () => editor.SetTool("borrar"));
            Tool("deshacer", "Deshacer (Ctrl+Z)", "icono_anterior", () => editor.Undo());
            Tool("rehacer", "Rehacer (Ctrl+Y)", "icono_siguiente", () => editor.Redo());
            Tool("limpiar", "Quitar todos los muros y la decoración", "icono_carpeta", () => Confirm("¿Vaciar el nivel?", "Se quitan muros y decoración; inicio y objetivo se mantienen. Se puede deshacer.", editor.ClearLevel));
            Tool("nivel", "Ajustes del nivel: tamaño, tiempo, margen de reacción...", "icono_ajustes", ToggleLevelPop);
            Ui.El("fill", mid).pickingMode = PickingMode.Ignore;

            BuildBottomBar(lay);
            BuildHud();
            BuildDrawer();
            banner = Ui.Text("", "banner", screenLayer); banner.style.position = Position.Absolute; banner.style.alignSelf = Align.Center;
            banner.style.top = new Length(32, LengthUnit.Percent); banner.style.opacity = 0; banner.pickingMode = PickingMode.Ignore;
            RefreshStats();
        }

        void BuildTopBar(VisualElement lay)
        {
            var top = Ui.El("topbar", lay);
            Ui.Btn("", () => { sfx.Click(); ShowPause(); }, "icon-btn", "icono_anterior", top).style.marginLeft = 0;
            var logo = Ui.El("row", top); logo.style.marginLeft = 12;
            Ui.Text("Laboratorio", "logo", logo).style.fontSize = 22; Ui.Text("IA", "logo logo-ia", logo).style.fontSize = 22;
            var title = Ui.Text(save.title, "t-small", top); title.style.marginLeft = 14; title.style.maxWidth = 220;
            Ui.El("fill", top).pickingMode = PickingMode.Ignore;
            var tabs = Ui.El("tabs", top);
            editBtn = Ui.Btn("Editar nivel", () => { sfx.Click(); SetEditMode(true); }, "tab", "icono_matraz", tabs);
            trainBtn = Ui.Btn("Entrenar", () => { sfx.Click(); SetEditMode(false); }, "tab", "icono_cerebro", tabs);
            Ui.El("fill", top).pickingMode = PickingMode.Ignore;
            var brainBtn = new Button(() => { sfx.Click(); ShowBrainChooser(false); });
            brainBtn.AddToClassList("btn"); brainBtn.style.marginRight = 8; brainBtn.style.paddingLeft = 6;
            brainBtnPortrait = Ui.El("", brainBtn); brainBtnPortrait.style.width = 30; brainBtnPortrait.style.height = 30; brainBtnPortrait.style.marginRight = 6;
            brainBtnPortrait.pickingMode = PickingMode.Ignore;
            brainBtnLabel = new Label(); brainBtnLabel.pickingMode = PickingMode.Ignore; brainBtn.Add(brainBtnLabel);
            top.Add(brainBtn);
            Ui.Hint(brainBtn, hintLayer, "Cerebro actual: pulsa para ver como aprende o cambiar de cerebro / personaje.");
            RefreshBrainButton();
            Ui.Btn("Guardar", () => { Store.SaveSession(save, session); SaveActiveBrain(); sfx.Click(); Toast(activeBrain != null ? $"Guardado (también el cerebro «{activeBrain.name}»)" : "Experimento guardado"); }, "btn", "icono_guardar", top);
            var themeBtn = Ui.Btn("", () => { Settings.DarkMode = !Settings.DarkMode; ApplyTheme(); }, "icon-btn", "icono_luna", top);
            Ui.Hint(themeBtn, hintLayer, "Modo claro / oscuro");
            var fsBtn = Ui.Btn("", ToggleFullscreen, "icon-btn", "icono_pantalla", top);
            Ui.Hint(fsBtn, hintLayer, "Pantalla completa (F11)");
            Ui.Btn("", () => { sfx.Click(); ShowTutorial(); }, "icon-btn", "icono_ayuda", top);
            Ui.Btn("", () => { sfx.Click(); ShowSettings(); }, "icon-btn", "icono_ajustes", top);
        }

        void RefreshBrainButton()
        {
            if (brainBtnLabel == null) return;
            brainBtnLabel.text = $"{session.spec.displayName} · {session.learner.AlgorithmName}";
            brainBtnPortrait.style.backgroundImage = new StyleBackground(Tex("retrato_" + session.spec.kind.ToString().ToLower()));
        }

        void RenderPalette(VisualElement cats)
        {
            cats.Clear(); paletteBody.Clear();
            if (!paletteOpen)
            {
                Ui.Text("Objetos", "t-h3", cats).style.marginTop = 10;
                paletteBody.style.display = DisplayStyle.None;
                return;
            }
            paletteBody.style.display = DisplayStyle.Flex;
            foreach (var cat in new[] { "Estructura", "Objetivos", "Minijuego", "Decoracion" })
            {
                var c = cat;
                var b = Ui.Btn(cat == "Decoracion" ? "Decoración" : cat, () => { paletteCategory = c; RenderPalette(cats); }, "btn chip-btn" + (cat == paletteCategory ? " btn-on" : ""), null, cats);
                b.style.marginBottom = 3; b.style.marginRight = 0;
            }
            foreach (var it in EditorController.Items.Where(i => i.category == paletteCategory))
            {
                var item = it;
                var cell = new Button(() => { sfx.Click(); editor.SelectItem(item); RenderPalette(cats); RefreshTools(); });
                cell.AddToClassList("thumb"); cell.AddToClassList("palette-cell");
                cell.style.backgroundImage = new StyleBackground(Tex(it.icon));
                Ui.Text(it.label, "palette-label", cell);
                if (editor.selectedItem == it) cell.AddToClassList("thumb-on");
                Ui.Hint(cell, hintLayer, it.hint);
                paletteBody.Add(cell);
            }
        }

        void BuildBottomBar(VisualElement lay)
        {
            var bottomWrap = Ui.El("", lay); bottomWrap.style.marginLeft = 14; bottomWrap.style.marginRight = 14; bottomWrap.style.marginBottom = 12;
            var bp = Ui.Panel(bottomWrap, "panel-tight glass");
            var strip = Ui.El("strip", bp);
            autoBtn = Ui.Btn("Entrenar", () => { sfx.Click(); if (editMode) SetEditMode(false); if (run.Busy) run.Stop(); else RunWithValidation(run.RunAuto); }, "btn btn-primary btn-big", "icono_play", strip); autoBtn.style.marginRight = 8;
            Ui.Hint(autoBtn, hintLayer, "Un intento tras otro hasta que apruebe 3 exámenes seguidos.");
            runBtn = Ui.Btn("Un intento", () => { sfx.Click(); if (editMode) SetEditMode(false); if (run.Busy) run.Stop(); else RunWithValidation(run.RunOnce); }, "btn", null, strip);
            Ui.Hint(runBtn, hintLayer, "Juega una vez y aprende de lo que ha pasado.");
            champBtn = Ui.Btn("Examen", () => { sfx.Click(); if (editMode) SetEditMode(false); run.RunChampion(); }, "btn", null, strip); champBtn.style.marginLeft = 6; champBtn.style.marginRight = 6;
            Ui.Hint(champBtn, hintLayer, "Sin azar y sin aprender: lo que sabe de verdad.");
            var askBrain = Ui.Btn("Cerebro", () => { sfx.Click(); ShowSceneBrains(); }, "btn", "icono_ayuda", strip);
            askBrain.style.marginRight = 6;
            Ui.Hint(askBrain, hintLayer, "Consultar el cerebro de esta escena: qué ha aprendido, sus resultados y cómo aprende.");
            resetBtn = Ui.Btn("Cerebro nuevo", () => { sfx.Click(); ShowBrainChooser(true); }, "btn", "icono_cerebro", strip);
            Ui.Hint(resetBtn, hintLayer, "Elige el tipo de cerebro (personaje) y empieza desde cero, al azar.");
            var speeds = Ui.El("row", strip); speeds.style.marginLeft = 14;
            foreach (var (lbl, val) in new[] { ("x1", 1f), ("x4", 4f), ("x16", 16f), ("Turbo", -1f) })
            {
                var v = val;
                var b = Ui.Btn(lbl, () => { run.turbo = v < 0; if (v > 0) run.speed = v; RefreshSpeed(); }, "btn chip-btn", null, speeds);
                speedBtns[lbl] = b;
                if (lbl == "Turbo") Ui.Hint(b, hintLayer, "Lo más rápido posible: solo dibuja de vez en cuando.");
            }
            hudStatus = Ui.Text(run.status, "t-small", strip); hudStatus.style.marginLeft = 12; hudStatus.style.flexShrink = 1; hudStatus.style.flexGrow = 1;
            RefreshSpeed();
        }

        void BuildHud()
        {
            hud = Ui.El("hud-card", screenLayer); hud.style.position = Position.Absolute; hud.style.left = 14; hud.style.top = 72; hud.pickingMode = PickingMode.Ignore;
            hudAttempt = Ui.Text("INTENTO 0", "hud-attempt", hud);
            hudSub = Ui.Text("", "hud-sub", hud);
            hudTimer = Ui.Text("", "t-small", hud);
            Ui.Text(BrainLabel(), "t-tiny", hud);
            var lightRow = Ui.El("row", hud); lightRow.style.marginTop = 6;
            lightDot = Ui.El("", lightRow); lightDot.style.width = 30; lightDot.style.height = 30;
            lightDot.style.borderTopLeftRadius = lightDot.style.borderTopRightRadius = lightDot.style.borderBottomLeftRadius = lightDot.style.borderBottomRightRadius = 15;
            lightDot.style.borderLeftWidth = lightDot.style.borderRightWidth = lightDot.style.borderTopWidth = lightDot.style.borderBottomWidth = 3;
            lightDot.style.borderLeftColor = lightDot.style.borderRightColor = lightDot.style.borderTopColor = lightDot.style.borderBottomColor = new Color(0.17f, 0.13f, 0.11f);
            lightLabel = Ui.Text("", "t-h2", lightRow); lightLabel.style.marginLeft = 10;

            statsCard = Ui.El("hud-card", screenLayer); statsCard.style.position = Position.Absolute; statsCard.style.right = 14; statsCard.style.top = 72;
            var sc = Ui.El("stat-chip", statsCard);
            var s1 = Ui.El("col", sc); Ui.Text("Intentos", "stat-k", s1); statAttempts = Ui.Text("0", "stat-v", s1);
            var s2 = Ui.El("col", sc); Ui.Text("Llegan (ult. 10)", "stat-k", s2); statSuccess = Ui.Text("—", "stat-v stat-v-teal", s2);
            var s3 = Ui.El("col", sc); Ui.Text("Objetivo", "stat-k", s3); statGoal = Ui.Text("pendiente", "t-h3", s3);
            infoBtn = Ui.Btn("Cómo aprende", ToggleDrawer, "btn", "icono_cerebro", sc);
            Ui.Hint(infoBtn, hintLayer, "Abre el panel con lo que observa, decide y cobra el agente, y la gráfica de progreso.");
        }

        void ToggleDrawer()
        {
            drawerOpen = !drawerOpen;
            drawer.style.display = drawerOpen && !editMode ? DisplayStyle.Flex : DisplayStyle.None;
            infoBtn.EnableInClassList("btn-on", drawerOpen);
            statsCard.style.right = drawerOpen ? 368 : 14;
            UpdateViewport();
        }

        void BuildDrawer()
        {
            drawer = Ui.El("drawer", screenLayer);
            var dp = Ui.Panel(drawer, "glass"); dp.parent.style.flexGrow = 1; dp.style.flexGrow = 1;
            var head = Ui.El("drawer-head", dp);
            Ui.Text("Cómo aprende", "t-h2", head);
            Ui.Btn("", ToggleDrawer, "icon-btn", "icono_siguiente", head);
            var scroll = new ScrollView(ScrollViewMode.Vertical); scroll.style.flexGrow = 1; dp.Add(scroll);
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var c = scroll.contentContainer;
            var bi = BrainInfo.For(session.spec.kind);
            Ui.Text(bi.title, "t-h3 t-orange", c);
            Ui.Text(bi.tagline, "t-small", c);
            Ui.Btn("Explicación completa del cerebro", () => ShowBrainChooser(false), "btn btn-teal", "icono_ayuda", c).style.marginTop = 6;
            Ui.Text("En este momento (agente 1)", "section-title", c).style.marginTop = 12;
            StepBlock(c, "1", "Observa", "icono_ojo", false, b =>
            {
                Ui.Kv(b, "dirección objetivo", out obsDir); Ui.Kv(b, "distancia", out obsDist);
                Ui.Kv(b, "velocidad", out obsSpeed); Ui.Kv(b, "rayos (m)", out obsRays); Ui.Kv(b, "luz", out obsLight);
            });
            StepBlock(c, "2", "Decide", "icono_cerebro", false, b =>
            {
                Ui.Kv(b, "avance", out actMove); Ui.Kv(b, "giro", out actTurn);
                var bars = Ui.El("row", b); bars.style.height = 26; bars.style.alignItems = Align.FlexEnd; bars.style.marginTop = 4;
                probBars = new VisualElement[9];
                for (int i = 0; i < 9; i++) { var bar = Ui.El("", bars); bar.style.width = 10; bar.style.marginRight = 3; bar.style.height = 2; probBars[i] = bar; }
            });
            StepBlock(c, "3", "Recibe recompensa", "icono_estrella", true, b => { Ui.Kv(b, "en este paso", out rewStep); Ui.Kv(b, "acumulada", out rewTotal); });
            Ui.Text("Progreso", "section-title", c).style.marginTop = 14;
            chart = new LineChart { emptyText = "Aún sin intentos. Pulsa Entrenar." };
            chart.style.width = new Length(100, LengthUnit.Percent);
            c.Add(chart);
            Ui.Text("Naranja: fracción que llega en cada intento de entrenamiento. Turquesa: pruebas sin azar.", "t-tiny", c);
            brainInfo = Ui.Text("", "t-tiny", c); brainInfo.style.marginTop = 6;
            drawer.style.display = DisplayStyle.None;
        }

        void StepBlock(VisualElement parent, string num, string title, string icon, bool star, Action<VisualElement> body)
        {
            var row = Ui.El("step", parent);
            Ui.Text(num, "step-num", row);
            var ic = Ui.El("step-icon" + (star ? " step-icon-star" : ""), row); Ui.IconEl(icon, "icon", ic);
            var col = Ui.El("col fill", row);
            Ui.Text(title, "t-h3", col);
            body(col);
        }

        // ----------------------------------------------------------------- ajustes del nivel (ventana flotante)
        void ToggleLevelPop() { if (levelPop != null) CloseLevelPop(); else OpenLevelPop(); }
        void CloseLevelPop() { levelPop?.RemoveFromHierarchy(); levelPop = null; if (toolBtns.TryGetValue("nivel", out var b)) b.RemoveFromClassList("btn-on"); }

        void OpenLevelPop()
        {
            levelPop = Ui.El("", screenLayer); levelPop.style.position = Position.Absolute; levelPop.style.left = 90; levelPop.style.top = 150; levelPop.style.width = 380;
            toolBtns["nivel"].AddToClassList("btn-on");
            var p = Ui.Panel(levelPop, "glass");
            var head = Ui.El("drawer-head", p); Ui.Text("Ajustes del nivel", "t-h2", head);
            Ui.Btn("", CloseLevelPop, "icon-btn", "icono_anterior", head);
            var l = session.level;
            var name = new TextField("Nombre") { value = l.name };
            name.RegisterValueChangedCallback(e => session.level.name = e.newValue);
            p.Add(name);
            var w = new Slider("Ancho (m)", 6, 24) { value = l.halfX * 2, showInputField = true };
            var h = new Slider("Largo (m)", 6, 28) { value = l.halfY * 2, showInputField = true };
            w.RegisterCallback<PointerCaptureOutEvent>(e => editor.Resize(Mathf.Round(w.value) / 2, session.level.halfY));
            h.RegisterCallback<PointerCaptureOutEvent>(e => editor.Resize(session.level.halfX, Mathf.Round(h.value) / 2));
            p.Add(w); p.Add(h);
            var t = new Slider("Tiempo limite (s)", 8, 90) { value = l.timeLimit, showInputField = true };
            t.RegisterValueChangedCallback(e => session.level.timeLimit = Mathf.Round(e.newValue));
            p.Add(t);
            var spd = new Slider("Importancia de llegar rápido", 0, 1) { value = l.speedImportance, showInputField = true };
            spd.RegisterValueChangedCallback(e => session.level.speedImportance = Mathf.Round(e.newValue * 20) / 20f);
            p.Add(spd);
            Ui.Text("Cuánto cuesta cada segundo que pasa: con más importancia el agente busca el camino más corto y rápido (0 = el tiempo no cuesta; 0,5 = valor original).", "t-tiny", p);
            ScenarioPicker(p, l.scenario, id => { session.level.scenario = id; view.Build(session.level, true); run.ClearAgents(); });
            Ui.Text("Solo cambia el decorado: la simulación y lo aprendido no se ven afectados.", "t-tiny", p);
            if (l.mode == GameMode.LuzRojaVerde)
            {
                Ui.Text("Luz roja, luz verde", "section-title", p).style.marginTop = 10;
                var warn = new Label(); warn.AddToClassList("warn");
                var grace = new Slider("Margen de reacción (s)", 0.1f, 1.2f) { value = l.grace, showInputField = true };
                grace.RegisterValueChangedCallback(e => { session.level.grace = Mathf.Round(e.newValue * 20) / 20f; UpdateGraceWarning(warn); });
                p.Add(grace);
                Ui.Text("Tiempo que se permite seguir moviendose tras ponerse en rojo antes de quedar eliminado.", "t-tiny", p);
                var green = new MinMaxSlider("Luz verde (s)", l.greenMin, l.greenMax, 1f, 8f);
                green.RegisterValueChangedCallback(e => { session.level.greenMin = Mathf.Round(e.newValue.x * 10) / 10; session.level.greenMax = Mathf.Round(e.newValue.y * 10) / 10; });
                var red = new MinMaxSlider("Luz roja (s)", l.redMin, l.redMax, 1f, 8f);
                red.RegisterValueChangedCallback(e => { session.level.redMin = Mathf.Round(e.newValue.x * 10) / 10; session.level.redMax = Mathf.Round(e.newValue.y * 10) / 10; });
                p.Add(green); p.Add(red);
                var durs = Ui.Text("", "t-tiny", p);
                p.schedule.Execute(() => durs.text = $"Verde {session.level.greenMin:0.0}–{session.level.greenMax:0.0} s · Rojo {session.level.redMin:0.0}–{session.level.redMax:0.0} s · margen {session.level.grace:0.00} s").Every(200);
                p.Add(warn);
                UpdateGraceWarning(warn);
            }
            var row = Ui.El("row", p); row.style.marginTop = 10;
            Ui.Btn("Comprobar nivel", () => { var msgs = editor.Validate(); Toast(msgs.Count == 0 ? "Nivel correcto: hay un camino aproximado y las piezas encajan" : msgs[0]); }, "btn btn-teal", "icono_estrella", row).style.marginRight = 8;
            Ui.Btn("Guardar nivel", () => { Store.SaveLevel(session.level); Toast("Nivel guardado en Mis experimentos > Niveles"); }, "btn", "icono_guardar", row);
            Ui.Text("Cambiar el nivel no borra el cerebro: el agente sigue aprendiendo en la nueva versión.", "t-tiny", p).style.marginTop = 8;
        }

        void UpdateGraceWarning(Label warn)
        {
            var lines = new List<string>();
            foreach (CharacterKind k in Enum.GetValues(typeof(CharacterKind)))
            {
                var s = CharacterSpec.Get(k);
                float stop = s.maxSpeed / s.brake + 0.1f;   // frenada desde velocidad maxima + espera a la siguiente decision
                if (stop > session.level.grace) lines.Add($"{s.displayName}: necesita {stop:0.00} s para frenar a tope; tendra que ir mas despacio.");
            }
            warn.text = lines.Count == 0 ? "Con este margen todos los personajes pueden frenar a tiempo." : string.Join("\n", lines);
        }

        void RunWithValidation(Action go)
        {
            var msgs = editor.Validate();
            if (msgs.Count > 0 && msgs.Any(m => !m.StartsWith("No se encuentra"))) { ShowError("El nivel no se puede ejecutar todavía", string.Join("\n", msgs)); return; }
            if (msgs.Count > 0) Toast(msgs[0]);
            go();
        }

        void RefreshTools() { foreach (var kv in toolBtns) if (kv.Key != "nivel") kv.Value.EnableInClassList("btn-on", kv.Key == editor.tool); }

        void RefreshSpeed()
        {
            foreach (var kv in speedBtns)
                kv.Value.EnableInClassList("btn-on", kv.Key == "Turbo" ? run.turbo : !run.turbo && Mathf.Approximately(run.speed, float.Parse(kv.Key.Substring(1))));
        }

        // ----------------------------------------------------------------- selector de cerebro
        public void ShowBrainChooser(bool startNew)
        {
            var m = Modal(startNew ? "Cerebro nuevo: elige como aprenderá" : "Cerebros: como aprende cada uno", wide: true);
            var row = Ui.El("row", m); row.style.alignItems = Align.FlexStart;
            var list = Ui.El("col", row); list.style.width = 290;
            var detailScroll = new ScrollView(); detailScroll.style.flexGrow = 1; detailScroll.style.maxHeight = 560; row.Add(detailScroll);
            var cards = new List<VisualElement>();
            CharacterKind sel = session.spec.kind;
            void Render()
            {
                foreach (var c in cards) c.RemoveFromClassList("brain-card-on");
                cards[(int)sel].AddToClassList("brain-card-on");
                detailScroll.Clear();
                BrainDetail(detailScroll.contentContainer, sel);
                var bottom = Ui.El("row", detailScroll.contentContainer); bottom.style.marginTop = 14; bottom.style.justifyContent = Justify.FlexEnd;
                bool same = sel == session.spec.kind;
                Ui.Btn(same ? "Empezar de cero con este cerebro" : $"Cambiar a {CharacterSpec.Get(sel).displayName} (cerebro nuevo)", () =>
                {
                    var k = sel;
                    Confirm("¿Empezar con un cerebro nuevo?", "Se pierde lo aprendido por el cerebro actual (puedes guardar antes). El nivel se mantiene y el agente vuelve a empezar al azar.", () =>
                    {
                        run.Stop();
                        var lvl = session.level;
                        session = new Session(k, lvl, Environment.TickCount & 0xFFFF);
                        save.character = k; save.title = $"{lvl.name} · {CharacterSpec.Get(k).displayName}";
                        EnterLab(false);
                        Toast($"Cerebro nuevo: {BrainInfo.For(k).title}. Empieza al azar.");
                    });
                }, "btn btn-primary btn-big", "icono_cerebro", bottom);
            }
            foreach (var (kind, portrait) in Characters)
            {
                var k = kind; var bi = BrainInfo.For(kind);
                var card = Ui.El("brain-card", list);
                var por = Ui.El("brain-portrait", card); por.style.backgroundImage = new StyleBackground(Tex(portrait));
                var col = Ui.El("col fill", card);
                Ui.Text(bi.title, "t-h3", col);
                Ui.Text(bi.family, "t-tiny t-orange", col);
                Ui.Text(CharacterSpec.Get(kind).description.Split('.')[0] + ".", "t-tiny", col);
                card.RegisterCallback<ClickEvent>(e => { sel = k; sfx.Click(); Render(); });
                cards.Add(card);
            }
            Render();
        }

        /// Ficha completa de un cerebro (tambien se usa en «Nuevo experimento»).
        public void BrainDetail(VisualElement c, CharacterKind kind)
        {
            var bi = BrainInfo.For(kind); var spec = CharacterSpec.Get(kind);
            var d = Ui.El("brain-detail", c);
            var head = Ui.El("row", d);
            var por = Ui.El("brain-portrait", head); por.style.width = 84; por.style.height = 84; por.style.backgroundImage = new StyleBackground(Tex("retrato_" + kind.ToString().ToLower()));
            var hc = Ui.El("col fill", head);
            Ui.Text(bi.title, "t-h1", hc);
            var pills = Ui.El("row", hc); pills.style.flexWrap = Wrap.Wrap; pills.style.marginTop = 4;
            Ui.Text(bi.family, "pill pill-orange", pills); Ui.Text(spec.algorithmName, "pill", pills);
            Ui.Text(bi.tagline, "t-body", d).style.marginTop = 8;
            Ui.Text(bi.idea, "t-small", d).style.marginTop = 4;
            Ui.Text("Cómo aprende, paso a paso", "section-title", d).style.marginTop = 12;
            for (int i = 0; i < bi.steps.Length; i++)
            {
                var r = Ui.El("step", d); r.style.marginTop = 6;
                Ui.Text((i + 1).ToString(), "step-num", r);
                Ui.Text(bi.steps[i], "t-body", r).style.flexShrink = 1;
            }
            Ui.Text("Qué ve y qué puede hacer", "section-title", d).style.marginTop = 12;
            Ui.Text("Ve 16 numeros cada 0,1 s: dirección y distancia al objetivo, su velocidad y giro, si toca una pared, el tiempo restante, 7 rayos que miden la distancia a los muros y el estado de la luz. Decide entre quieto/avanzar/retroceder y recto/izquierda/derecha.", "t-small", d);
            Ui.Text($"Física: velocidad máxima {spec.maxSpeed:0.0} m/s, aceleración {spec.accel:0} m/s², frenada {spec.brake:0} m/s², giro {spec.turnRate:0.0} rad/s{(spec.needsSpeedToTurn ? ", necesita velocidad para girar" : "")}.", "t-small", d).style.marginTop = 4;
            var cols = Ui.El("row", d); cols.style.alignItems = Align.FlexStart; cols.style.marginTop = 10;
            var good = Ui.El("col", cols); good.style.width = new Length(50, LengthUnit.Percent);
            Ui.Text("Puntos fuertes", "section-title", good);
            foreach (var s in bi.strengths) { var b = Ui.El("bullet", good); Ui.El("bullet-dot", b); Ui.Text(s, "t-small", b).style.flexShrink = 1; }
            var bad = Ui.El("col", cols); bad.style.width = new Length(50, LengthUnit.Percent);
            Ui.Text("Limitaciones", "section-title", bad);
            foreach (var s in bi.weaknesses) { var b = Ui.El("bullet", bad); Ui.El("bullet-dot", b); Ui.Text(s, "t-small", b).style.flexShrink = 1; }
            Ui.Text("Parámetros reales", "section-title", d).style.marginTop = 10;
            var prm = Ui.El("row", d); prm.style.flexWrap = Wrap.Wrap;
            foreach (var p in bi.parameters) Ui.Text(p, "pill", prm);
            Ui.Text("Consejos", "section-title", d).style.marginTop = 10;
            foreach (var s in bi.tips) { var b = Ui.El("bullet", d); Ui.El("bullet-dot", b); Ui.Text(s, "t-small", b).style.flexShrink = 1; }
            Ui.Text(bi.measured, "t-tiny", d).style.marginTop = 8;
        }

        // ----------------------------------------------------------------- actualizacion continua
        static readonly string[] MoveNames = { "quieto", "avanzar", "retroceder" }, TurnNames = { "recto", "izquierda", "derecha" };
        void UpdateLabHud()
        {
            if (hudAttempt == null || session == null) return;
            bool test = session.attemptRunning && session.currentIsTest;
            int n = Math.Max(run.shownAttempt, session.trainingAttempts);
            if (labPassReplayLog != null && run.mode != RunMode.Repeticion) { var fl = labPassReplayLog; labPassReplayLog = null; ShowFirstPassLab(fl); }
            hudAttempt.text = run.mode == RunMode.Repeticion ? "REPETICIÓN" : test ? "PRUEBA" : $"INTENTO {n}";
            hudSub.text = session.attemptRunning
                ? (test ? (session.envs.Length > 1 ? $"prueba · {session.envs.Length} partidas sin exploración (se ve una)" : "prueba · sin exploración · no aprende") : (session.learner is PopulationLearner ? $"{session.envs.Length} copias prueban variantes · aprende al completar la generación de {session.learner.PreferredPopulation}" : $"{session.envs.Length} copias explorando · aprende al terminar"))
                : (run.mode == RunMode.Parado ? "pulsa Entrenar" : "");
            hudStatus.text = run.status + (run.turbo && run.mode == RunMode.Automatico ? $"  ·  Turbo: {run.decisionsTotal:N0} decisiones" : "");
            autoBtn.Q<VisualElement>(className: "icon").style.backgroundImage = new StyleBackground(Tex(run.Busy ? "icono_pausa" : "icono_play")); runBtn.SetEnabled(!run.Busy);
            autoBtn.Q<Label>().text = run.Busy ? "Parar" : "Entrenar";
            champBtn.SetEnabled(!run.Busy && session.trainingAttempts > 0);
            resetBtn.SetEnabled(!run.Busy);
            var e = session.envs.Length > 0 ? session.envs[0] : null;
            bool rlgl = session.level.mode == GameMode.LuzRojaVerde;
            lightDot.parent.style.display = rlgl ? DisplayStyle.Flex : DisplayStyle.None;
            if (e != null && session.attemptRunning)
            {
                hudTimer.text = $"tiempo {e.steps * WorldEnv.Dt * WorldEnv.DecisionPeriod:F1} / {e.level.timeLimit:F0} s";
                lightLabel.text = e.lightRed ? "LUZ ROJA" : "LUZ VERDE";
                var lc = e.lightRed ? new Color(0.88f, 0.25f, 0.18f) : new Color(0.25f, 0.68f, 0.38f);
                lightDot.style.backgroundColor = lc; lightLabel.style.color = lc;
                if (drawerOpen)
                {
                    var o = e.Observe();
                    obsDir.text = $"{Math.Atan2(o[1], o[0]) * Mathf.Rad2Deg:F0}°"; obsDist.text = $"{e.TargetDistance():F1} m";
                    obsSpeed.text = $"{e.v:F2} m/s"; obsRays.text = string.Join(" ", e.Rays().Select(r => r.ToString("0.0")));
                    obsLight.text = rlgl ? (e.lightRed ? "roja" : "verde") : "—";
                    var a = session.lastActions[0];
                    actMove.text = MoveNames[a[0]]; actTurn.text = TurnNames[a[1]];
                    var probs = session.learner.LastActionProbs;
                    var acc = new Color(0.85f, 0.47f, 0.25f); var tl = new Color(0.16f, 0.62f, 0.56f);
                    for (int i = 0; i < 9; i++)
                    {
                        float pv = probs.Length == 9 ? probs[i] : (i < 6 ? probs[i] : 0);
                        probBars[i].style.height = 2 + 22 * Mathf.Clamp01(pv);
                        probBars[i].style.backgroundColor = probs.Length == 9 ? tl : (i < 3 ? acc : tl);
                        probBars[i].style.display = probs.Length == 6 && i >= 6 ? DisplayStyle.None : DisplayStyle.Flex;
                    }
                    var st = session.lastSteps[0];
                    rewStep.text = $"{st.reward:+0.000;-0.000;0}" + (st.redPenalty < 0 ? " (moverse en rojo)" : st.terminal > 0 ? " (¡meta!)" : st.terminal < 0 ? " (eliminado)" : "");
                    rewTotal.text = $"{e.episodeReturn:0.00}";
                }
            }
            else if (!session.attemptRunning) { hudTimer.text = ""; lightLabel.text = rlgl ? "semáforo listo" : ""; lightLabel.style.color = new Color(0.55f, 0.5f, 0.45f); lightDot.style.backgroundColor = new Color(0.6f, 0.58f, 0.55f); }
            if (banner != null && banner.resolvedStyle.opacity > 0) banner.style.opacity = Mathf.Max(0, banner.resolvedStyle.opacity - Time.unscaledDeltaTime * 0.8f);
        }

        void ShowBanner(string text, Color c)
        {
            if (banner == null || (run.turbo && run.mode == RunMode.Automatico)) return;
            banner.text = text; banner.style.color = c; banner.style.opacity = 1.3f;
            banner.style.scale = new Scale(new Vector3(1.25f, 1.25f, 1));
            banner.schedule.Execute(() => banner.style.scale = new Scale(Vector3.one)).StartingIn(90);
        }

        void OnAttemptFinished(AttemptLog log)
        {
            if (screen != Screen.Laboratorio) return;
            RefreshStats();
        }

        void RefreshStats()
        {
            if (statAttempts == null) return;
            chart.values.Clear(); chart.values2.Clear(); chart.markers.Clear();
            var train = session.history.Where(h => !h.test).ToList();
            float lastTest = 0;
            foreach (var h in session.history)
            {
                if (h.test) { lastTest = h.successes / (float)h.agents; if (chart.values.Count > 0 && h.successes >= Math.Ceiling(0.9 * h.agents)) chart.markers.Add(chart.values.Count - 1); continue; }
                chart.values.Add(h.successes / (float)h.agents);
                chart.values2.Add(lastTest);
            }
            if (chart.values.Count > 300)
            {
                int k = (int)Math.Ceiling(chart.values.Count / 300.0);
                var v1 = chart.values.Select((v, i) => (v, i)).GroupBy(t => t.i / k).Select(g => g.Average(t => t.v)).ToList();
                var v2 = chart.values2.Select((v, i) => (v, i)).GroupBy(t => t.i / k).Select(g => g.Average(t => t.v)).ToList();
                var mk = chart.markers.Select(m => m / k).Distinct().ToList();
                chart.values.Clear(); chart.values.AddRange(v1); chart.values2.Clear(); chart.values2.AddRange(v2); chart.markers.Clear(); chart.markers.AddRange(mk);
            }
            chart.grid = Settings.DarkMode ? new Color(0.3f, 0.26f, 0.23f) : new Color(0.92f, 0.88f, 0.82f);
            chart.Refresh();
            statAttempts.text = session.trainingAttempts.ToString();
            var last10 = train.Skip(Math.Max(0, train.Count - 10)).ToList();
            statSuccess.text = last10.Count == 0 ? "—" : $"{100.0 * last10.Sum(h => h.successes) / last10.Sum(h => h.agents):F0} %";
            statGoal.text = session.goalReached ? $"¡conseguido! (intento {session.goalReachedAtAttempt})" : "pendiente";
            statGoal.EnableInClassList("t-good", session.goalReached);
            brainInfo.text = session.learner.LastUpdateInfo;
        }

        void OnGoalReached()
        {
            RefreshStats();
            Store.SaveSession(save, session);
            ShowBanner("¡OBJETIVO CONSEGUIDO!", new Color(0.24f, 0.6f, 0.34f));
            Toast($"Objetivo conseguido en el intento {session.goalReachedAtAttempt}. Experimento guardado.");
        }

        void ShowFirstPassLab(AttemptLog log)
        {
            RefreshStats();
            Store.SaveSession(save, session);
            var m = Modal("¡Primera prueba superada!", wide: true);
            Ui.Text($"{log.successes} de {log.agents} copias han llegado sin exploración (sin azar) y sin aprender durante la prueba.", "t-body", m);
            var chips = Ui.El("row", m); chips.style.marginTop = 10; chips.style.flexWrap = Wrap.Wrap;
            var train = session.history.Where(h => !h.test).ToList();
            Ui.Text($"{session.trainingAttempts} intentos de entrenamiento", "pill pill-orange", chips);
            Ui.Text($"{train.Sum(h => h.agents)} recorridos de entrenamiento", "pill", chips);
            Ui.Text($"{session.testAttempts} pruebas hechas", "pill", chips);
            if (log.bestSteps > 0) Ui.Text($"Mejor tiempo en la prueba: {log.bestSteps * WorldEnv.Dt * WorldEnv.DecisionPeriod:F1} s", "pill", chips);
            Ui.Text($"Eliminados: {log.eliminated} · sin tiempo: {log.timeouts}", "pill", chips);
            var ch = new LineChart(); ch.style.height = 170; ch.style.marginTop = 10;
            float lt = 0;
            foreach (var h in session.history) { if (h.test) { lt = h.successes / (float)h.agents; continue; } ch.values.Add(h.successes / (float)h.agents); ch.values2.Add(lt); }
            ch.Refresh(); m.Add(ch);
            Ui.Text("Curva de aprendizaje: naranja = fracción que llega en cada intento (con exploración); turquesa = última prueba sin exploración.", "t-tiny", m);
            Ui.Text($"{BrainInfo.For(session.spec.kind).title}: {session.learner.LastUpdateInfo}", "t-small", m).style.marginTop = 6;
            Ui.Text($"El objetivo completo se consigue con {session.requiredTestSuccesses} pruebas seguidas como esta.", "t-tiny", m);
            var row = Ui.El("row", m); row.style.marginTop = 12; row.style.justifyContent = Justify.FlexEnd;
            if (run.passReplay != null)
                Ui.Btn("Ver la repetición", () => { CloseModal(); labPassReplayLog = log; run.PlayReplay(run.passReplay); }, "btn btn-teal", "icono_play", row).style.marginRight = 8;
            Ui.Btn("Continuar", () => { CloseModal(); run.Resume(); }, "btn btn-primary btn-big", "icono_play", row);
        }

        AttemptLog labPassReplayLog;   // al terminar la repeticion de la prueba superada se vuelve al aviso

        void OnLevelEdited()
        {
            if (screen != Screen.Laboratorio || session == null) return;
            session.level = view.level;
            run.ClearAgents();
        }
    }
}
