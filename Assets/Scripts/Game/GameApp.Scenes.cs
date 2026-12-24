// Pantalla de escenas (pruebas de laberinto, versus y desafios) y biblioteca de cerebros.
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
        // ----------------------------------------------------------------- catalogo
        class SceneEntry
        {
            public string id, tab, title, desc, objective, stages, thumb, icon = "icono_matraz";
            public int levelIndex = -1;          // pruebas de laberinto (-2 = nivel en blanco)
            public EpisodeDef episode;           // episodio de Jimmy por etapas
            public ArenaTemplate template;       // plantilla de arena (dos cerebros, carrera...)
            public bool intro;                   // presentacion (animacion, sin cerebro)
            public string Family => levelIndex != -1 ? "laboratorio" : "arena";
        }

        static readonly (string id, string name, string desc)[] SceneTabs =
        {
            ("versus", "Combates", "Contra un rival, o dos cerebros que aprenden a la vez."),
            ("desafios", "Desafíos", "Esconderse, escapar de una horda..."),
            ("pruebas", "Laberintos", "El laboratorio antiguo, en 3D. Para dibujar los tuyos, usa «Crear un escenario» en el inicio."),
            ("presentaciones", "Presentaciones", "Un personaje llega y se presenta, para abrir un vídeo. Aquí nadie aprende."),
        };

        List<SceneEntry> SceneCatalog()
        {
            var list = new List<SceneEntry>();
            var levels = Levels.All().ToList();
            string[] thumbs = { "meta_visible", "desvio", "luz_roja", "escena_volcan" };
            string[] objs = { "Llega a la bandera lo antes posible", "Rodea el muro y llega a la bandera", "Cruza la meta sin moverte cuando la luz está en rojo", "Encuentra la salida antes de que la lava te alcance" };
            string[] descs = { "Una sala abierta con la meta a la vista.", "Un muro corta el camino: hay que dar la vuelta.", "La muñeca vigila: moverse en rojo elimina. Con limite de tiempo.", "Un laberinto dentro de un volcán. La lava nace detrás y avanza por los pasillos." };
            for (int i = 0; i < levels.Count; i++)
                list.Add(new SceneEntry { id = "lab" + i, tab = "pruebas", title = levels[i].name, desc = descs[Math.Min(i, descs.Length - 1)], objective = objs[Math.Min(i, objs.Length - 1)], thumb = thumbs[Math.Min(i, thumbs.Length - 1)], levelIndex = i, stages = "Un nivel. Se supera con 3 pruebas seguidas sin azar." });
            list.Add(new SceneEntry { id = "labblank", tab = "pruebas", title = "Nivel en blanco", desc = "Construye tu propio laberinto con el editor.", objective = "Llega a la meta (o lo que construyas)", levelIndex = -2, thumb = "escena_nivel_blanco", stages = "Editor de niveles estilo Mario Maker." });
            foreach (var e in Episodes.All)
            {
                bool challenge = e.id == "jimmy-escondite" || e.id == "jimmy-apocalipsis";
                var cfg = e.stages[0].make();
                list.Add(new SceneEntry { id = "ep:" + e.id, tab = challenge ? "desafios" : "versus", title = $"{e.title}", desc = e.subtitle + ".", objective = cfg.objectiveText,
                    stages = "Etapas: " + string.Join(" → ", e.stages.Select(s => s.name)) + ". Rivales programados (no aprenden).", episode = e, icon = "icono_estrella", thumb = "escena_" + e.id });
            }
            foreach (var t in ArenaTemplates.All.Where(t => !t.id.StartsWith("sumo-") || t.id == "sumo-grupal"))
            {
                var cfg = t.make();
                list.Add(new SceneEntry { id = "tpl:" + t.id, tab = "versus", title = t.title, desc = t.description, objective = cfg.objectiveText, template = t, icon = "icono_cerebro", thumb = "escena_" + t.id,
                    stages = (t.brain2.HasValue ? $"Dos cerebros a la vez: {BrainInfo.For(t.brain1).title.Split(' ')[0]} contra {BrainInfo.For(t.brain2.Value).title.Split(' ')[0]}." : "Una sola etapa.") + (t.experimental ? " Experimental: aprendizaje sin verificar del todo." : "") });
            }
            list.Add(new SceneEntry { id = "intro:cerebros", tab = "presentaciones", title = "Presentar cerebros", desc = "Uno o varios cerebros guardados caen del cielo, aterrizan de golpe, se sacuden el mareo y se presentan a la cámara con un bocadillo.", objective = "", intro = true, icon = "icono_estrella", thumb = "escena_presentacion",
                stages = "Animación de unos 6 segundos por presentado (hasta 4). Cada uno con su forma (su personaje, tanque o jugador de fútbol), su equipo y su frase. Cámaras animadas o libre (botón derecho y rueda); modo limpio para grabar." });
            return list;
        }

        // ----------------------------------------------------------------- escenas
        string scenesTab = "versus", scenesPick;
        public void ShowScenes(string tab = null)
        {
            if (tab != null) scenesTab = tab;
            var m = Modal("Arena y combates", wide: true);
            m.style.width = 1080;
            var catalog = SceneCatalog();
            // barra superior de pestanas
            var tabsRow = Ui.El("tabs", m); tabsRow.style.alignSelf = Align.FlexStart; tabsRow.style.marginBottom = 6;
            foreach (var (id, name, _) in SceneTabs)
            {
                var tid = id;
                var b = Ui.Btn(name, () => { sfx.Click(); scenesTab = tid; scenesPick = null; ShowScenes(); }, "tab" + (id == scenesTab ? " tab-on" : ""), null, tabsRow);
                b.style.minWidth = 140;
            }
            Ui.Text(SceneTabs.First(x => x.id == scenesTab).desc, "t-small", m);
            var row = Ui.El("row", m); row.style.alignItems = Align.FlexStart; row.style.marginTop = 8;
            var left = new ScrollView(); left.style.width = 600; left.style.height = 520; row.Add(left);
            var grid = Ui.El("row", left.contentContainer); grid.style.flexWrap = Wrap.Wrap; grid.style.alignItems = Align.FlexStart;
            // el detalle se desplaza: con el selector de escenario y el aspecto no cabia y los botones se salian del panel
            var detailScroll = new ScrollView(ScrollViewMode.Vertical); detailScroll.style.flexGrow = 1; detailScroll.style.flexShrink = 1; detailScroll.style.height = 520; detailScroll.style.marginLeft = 16;
            detailScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden; row.Add(detailScroll);
            var detail = detailScroll.contentContainer; detail.style.paddingRight = 10;
            var items = catalog.Where(x => x.tab == scenesTab).ToList();
            if (scenesPick == null || !items.Any(x => x.id == scenesPick)) scenesPick = items.FirstOrDefault()?.id;
            var cards = new Dictionary<string, VisualElement>();
            foreach (var it in items)
            {
                var e = it;
                var c = Ui.El("exp-card", grid); c.style.width = 186; c.style.marginRight = 10; c.style.marginBottom = 10;
                var th = Ui.El("exp-thumb", c); th.style.height = 80;
                var tex = e.thumb != null ? Tex(e.thumb) : null;
                if (tex) th.style.backgroundImage = new StyleBackground(tex); else Ui.IconEl(e.icon, "empty-icon", th).style.alignSelf = Align.Center;
                var body = Ui.El("exp-body", c);
                Ui.Text(e.title, "exp-title", body).style.fontSize = 14;
                if (e.episode != null) Ui.Text($"Episodio {e.episode.number} · {e.episode.stages.Length} etapas", "t-tiny t-orange", body);
                if (e.template != null && e.template.experimental) Ui.Text("experimental", "pill", body).style.marginTop = 2;
                c.RegisterCallback<ClickEvent>(_ => { sfx.Click(); scenesPick = e.id; foreach (var kv in cards) kv.Value.EnableInClassList("exp-card-on", kv.Key == e.id); RenderSceneDetail(detail, e); });
                cards[e.id] = c;
                if (e.id == scenesPick) c.AddToClassList("exp-card-on");
            }
            var sel = items.FirstOrDefault(x => x.id == scenesPick);
            if (sel != null) RenderSceneDetail(detail, sel);
        }

        void RenderSceneDetail(VisualElement d, SceneEntry e)
        {
            d.Clear();
            Ui.Text(e.title, "t-h1", d);
            Ui.Text(e.desc, "t-body", d).style.marginTop = 4;
            if (e.intro) { RenderIntroDetail(d, e); return; }
            var ob = Ui.El("warn", d); ob.style.marginTop = 8;
            Ui.Text("Objetivo: " + e.objective, "t-h3", ob);
            var cfg = e.episode != null ? e.episode.stages[0].make() : e.template?.make();
            if (cfg != null)
                Ui.Text(cfg.timeoutIsSuccess ? $"Premio por aguantar hasta el final: {cfg.rewardWin:0.#}. Si le pillan: {cfg.rewardLoss:0.#}."
                                             : $"Premio por ganar: {cfg.rewardWin:0.#}. Si pierde: {cfg.rewardLoss:0.#}. Si se acaba el tiempo: {cfg.rewardTimeout:0.#}.", "t-tiny", ob);
            Ui.Text(e.stages, "t-small", d).style.marginTop = 6;
            // lo principal, siempre a la vista; lo de abajo es para quien quiera cambiar algo
            var acciones = Ui.El("row", d); acciones.style.marginTop = 12; acciones.style.alignItems = Align.Center;

            // ---- cerebro
            Ui.Text("Quién juega", "section-title", d).style.marginTop = 18;
            var saved = e.Family == "laboratorio" ? BrainStore.List("laboratorio") : BrainStore.Compatible("arena", e.episode != null ? CharacterKind.Cubo : e.template?.brain1);
            var opts = new List<string>(); var keys = new List<string>();
            JimmyProgram progress = null;
            if (e.episode != null) { progress = StudioStore.LoadJimmy(e.episode, out _); if (progress != null) { opts.Add($"Seguir el progreso ({progress.session.trainingAttempts} int.)"); keys.Add("continuar"); } }
            opts.Add("Nuevo, sin guardar"); keys.Add("desechable");
            opts.Add("Nuevo y guardarlo"); keys.Add("nuevo");
            foreach (var b in saved) { opts.Add($"{b.name} ({b.attempts} int.)"); keys.Add("b:" + b.id); }
            var dd = new DropdownField("Cerebro", opts, 0); d.Add(dd); dd.labelElement.style.minWidth = 90; dd.labelElement.style.width = 90;
            var nameField = new TextField("Nombre del cerebro") { value = e.episode != null ? "Jimmy" : "Mi cerebro" }; d.Add(nameField);
            var newLook = new BrainLook();
            var lookBox = Ui.El("col", d);
            // personaje (solo pruebas de laberinto y cerebro nuevo): cada personaje aprende con un algoritmo distinto
            var charRow = Ui.El("row", d); charRow.style.marginTop = 4; charRow.style.flexWrap = Wrap.Wrap;
            CharacterKind pickKind = pickChar;
            var charBtns = new List<Button>();
            foreach (var (kind, portrait) in Characters)
            {
                var k = kind;
                var b = Ui.Btn($"{CharacterSpec.Get(k).displayName}", () => { pickKind = k; foreach (var x in charBtns) x.RemoveFromClassList("btn-on"); charBtns[(int)k].AddToClassList("btn-on"); }, "btn chip-btn" + (k == pickKind ? " btn-on" : ""), null, charRow);
                charBtns.Add(b);
            }
            Ui.Text("", "t-tiny", d);
            bool lookBuilt = false;
            void Refresh()
            {
                string key = keys[dd.index];
                nameField.style.display = key == "nuevo" ? DisplayStyle.Flex : DisplayStyle.None;
                lookBox.style.display = key == "nuevo" ? DisplayStyle.Flex : DisplayStyle.None;
                if (key == "nuevo" && !lookBuilt) { lookBuilt = true; Ui.Text("ASPECTO (personalidad)", "section-title", lookBox).style.marginTop = 6; LookEditor(lookBox, newLook, () => e.Family == "laboratorio" ? pickKind : (e.template?.brain1 ?? CharacterKind.Cubo)); }
                charRow.style.display = e.Family == "laboratorio" && (key == "nuevo" || key == "desechable") ? DisplayStyle.Flex : DisplayStyle.None;
            }
            dd.RegisterValueChangedCallback(_ => Refresh()); Refresh();

            // ---- escenario
            Ui.Text("Dónde", "section-title", d).style.marginTop = 10;
            string pickScen = arenaScenario;
            ScenarioPicker(d, pickScen, id => pickScen = id);
            var go = Ui.Btn("Empezar", () =>
            {
                sfx.Click();
                arenaScenario = pickScen;
                string key = keys[dd.index];
                BrainRecord rec = null;
                if (key.StartsWith("b:")) rec = saved.First(b => "b:" + b.id == key);
                else if (key == "nuevo")
                    rec = BrainStore.Create(nameField.value, e.Family == "laboratorio" ? pickKind : (e.template?.brain1 ?? CharacterKind.Cubo), e.Family, newLook);
                CloseModal();
                StartScene(e, key == "continuar" ? progress : null, rec, pickKind);
            }, "btn btn-primary btn-big", "icono_play", acciones);
            // editar el escenario: el nivel (laberintos) o el mapa de la arena
            var ed = Ui.Btn(e.Family == "laboratorio" ? "Editar el nivel" : "Editar escenario", () =>
            {
                sfx.Click(); arenaScenario = pickScen;
                string key = keys[dd.index];
                BrainRecord rec = key.StartsWith("b:") ? saved.First(b => "b:" + b.id == key) : key == "nuevo" ? BrainStore.Create(nameField.value, e.Family == "laboratorio" ? pickKind : (e.template?.brain1 ?? CharacterKind.Cubo), e.Family, newLook) : null;
                CloseModal();
                StartScene(e, key == "continuar" ? progress : null, rec, pickKind, edit: true);
            }, "btn", null, acciones);
            ed.style.marginLeft = 10;
        }

        // ----------------------------------------------------------------- arrancar una escena con su cerebro
        BrainRecord activeBrain; int activeBrainSavedAt;

        void StartScene(SceneEntry e, JimmyProgram progress, BrainRecord rec, CharacterKind kind, bool edit = false)
        {
            activeBrain = rec; activeBrainSavedAt = 0;
            run.look = rec != null && rec.family == "laboratorio" ? rec.look : null;
            if (e.levelIndex != -1)
            {
                var lvl = e.levelIndex >= 0 ? Levels.All()[e.levelIndex] : BlankLevel();
                lvl.scenario = arenaScenario;
                var k = rec != null ? rec.kind : kind;
                StartExperiment(lvl, k, $"{lvl.name} · {(rec != null ? rec.name : CharacterSpec.Get(k).displayName)}", openEditor: edit || e.levelIndex == -2);
                if (rec != null && BrainStore.LoadInto(rec, session.learner)) Toast($"Cerebro «{rec.name}» cargado ({rec.attempts} intentos de experiencia)");
                return;
            }
            if (e.episode != null)
            {
                jimmy = progress ?? new JimmyProgram(e.episode, Environment.TickCount & 0xFFFF);
                if (rec != null && progress == null && BrainStore.LoadInto(rec, jimmy.session.brains[0]))
                {
                    // el punto de control 0 pasa a ser el cerebro tal y como llega (no uno al azar)
                    var ms = new System.IO.MemoryStream(); using (var bw = new System.IO.BinaryWriter(ms)) jimmy.session.brains[0].Write(bw);
                    jimmy.checkpointData[0] = ms.ToArray(); jimmy.checkpoints[0].label = $"cerebro «{rec.name}» al empezar ({rec.attempts} intentos previos)";
                    Toast($"Cerebro «{rec.name}» cargado");
                }
                EnterArena(null);
                if (edit) EnterSceneEdit();
                return;
            }
            EnterArena(e.template);
            if (edit) EnterSceneEdit();
            if (rec != null && BrainStore.LoadInto(rec, arena.session.brains[0])) Toast($"Cerebro «{rec.name}» cargado");
        }

        void RenderIntroDetail(VisualElement d, SceneEntry e)
        {
            Ui.Text(e.stages, "t-small", d).style.marginTop = 6;
            Ui.Text("Presentados", "section-title", d).style.marginTop = 12;
            var work = introCast.Select(a => a.CloneCfg()).ToList();
            IntroCastEditor(d, work);
            Ui.Text("Dónde", "section-title", d).style.marginTop = 10;
            string pickScen = arenaScenario;
            ScenarioPicker(d, pickScen, id => pickScen = id);
            var go = Ui.Btn("Empezar", () =>
            {
                if (work.Count == 0) { Toast("Elige al menos un cerebro (créalo en Cerebros)"); return; }
                sfx.Click(); arenaScenario = pickScen; CloseModal(); StartIntro(work);
            }, "btn btn-primary btn-big", "icono_play", d);
            go.style.marginTop = 14; go.style.alignSelf = Align.FlexEnd;
        }

        /// Guarda lo aprendido en el cerebro de la biblioteca (si la escena usa uno).
        void SaveActiveBrain()
        {
            if (activeBrain == null) return;
            try
            {
                if (screen == Screen.Laboratorio && session != null)
                {
                    BrainStore.Save(activeBrain, session.learner, session.trainingAttempts - activeBrainSavedAt, session.level.name);
                    activeBrainSavedAt = session.trainingAttempts;
                }
                else if ((screen == Screen.Arena || screen == Screen.Estudio) && arena?.session != null && !arena.Working)
                {
                    var s = arena.session;
                    BrainStore.Save(activeBrain, s.brains[0], s.trainingAttempts - activeBrainSavedAt, jimmy != null ? jimmy.def.title : s.cfg.title);
                    activeBrainSavedAt = s.trainingAttempts;
                }
            }
            catch (Exception ex) { Debug.LogWarning("No se pudo guardar el cerebro: " + ex.Message); }
        }

        string BrainLabel() => activeBrain != null ? $"cerebro «{activeBrain.name}» (se guarda)" : "este cerebro no se guarda";

        // ----------------------------------------------------------------- biblioteca de cerebros
        public void ShowBrains()
        {
            var m = Modal("Cerebros", wide: true);
            Ui.Text("Cerebros guardados: se entrenan en cualquier escena compatible y lo que aprenden se queda en ellos. Los de un solo uso se crean al empezar una escena y no aparecen aquí.", "t-small", m);
            var row = Ui.El("row", m); row.style.alignItems = Align.FlexStart; row.style.marginTop = 8;
            var scroll = new ScrollView(); scroll.style.width = 560; scroll.style.height = 480; row.Add(scroll);
            var all = BrainStore.List();
            if (all.Count == 0) EmptyState(scroll.contentContainer, "Aún no hay cerebros guardados", "Crea uno aquí o elige «Nuevo cerebro y guardarlo» al empezar una escena.");
            foreach (var b in all)
            {
                var br = b;
                var r = Ui.El("list-row", scroll.contentContainer);
                var por = Ui.El("", r); por.style.width = 50; por.style.height = 50; por.style.marginRight = 10;
                por.style.backgroundImage = new StyleBackground(Tex("retrato_" + b.kind.ToString().ToLower()));
                var col = Ui.El("col fill", r);
                Ui.Text(b.name, "t-h3", col);
                Ui.Text($"{CharacterSpec.Get(b.kind).displayName} · {b.Algorithm} · {(b.family == "arena" ? "escenas versus y desafios" : "pruebas de laberinto")}", "t-tiny t-orange", col);
                Ui.Text($"{b.attempts} intentos · {(b.maps.Count == 0 ? "sin entrenar" : string.Join(", ", b.maps))} · {b.updated}", "t-tiny", col);
                Ui.Btn("Aspecto", () => { sfx.Click(); EditBrainLook(br); }, "btn chip-btn", null, r).style.marginRight = 6;
                var rs = Ui.Btn("Reiniciar", () => Confirm($"¿Reiniciar el cerebro «{br.name}»?", $"Olvida todo lo aprendido ({br.attempts} intentos) y vuelve a empezar al azar. Conserva el nombre y el aspecto. No se puede deshacer.", () =>
                {
                    if (activeBrain != null && activeBrain.id == br.id && (screen == Screen.Arena || screen == Screen.Laboratorio)) { Toast("Ese cerebro está en la escena abierta: sal de la escena para reiniciarlo"); ShowBrains(); return; }
                    BrainStore.Reset(br); Toast($"«{br.name}» ha olvidado todo lo aprendido"); ShowBrains();
                }), "btn chip-btn", null, r);
                rs.style.marginRight = 6; rs.SetEnabled(b.attempts > 0 || b.maps.Count > 0);
                Ui.Hint(rs, hintLayer, "Olvidar todo lo aprendido y volver a empezar al azar.");
                Ui.Btn("Borrar", () => Confirm($"¿Borrar el cerebro «{br.name}»?", "Se pierde todo lo que ha aprendido. No se puede deshacer.", () => { BrainStore.Delete(br); ShowBrains(); }), "btn chip-btn", null, r);
            }
            // crear
            var cp = Ui.El("col", row); cp.style.flexGrow = 1; cp.style.marginLeft = 16;
            Ui.Text("Crear un cerebro", "section-title", cp);
            var nf = new TextField("Nombre") { value = "Jimmy" }; cp.Add(nf);
            var fam = new DropdownField("Para", new List<string> { "Versus y desafíos", "Pruebas de laberinto" }, 0); cp.Add(fam); fam.labelElement.style.minWidth = 70; fam.labelElement.style.width = 70;
            CharacterKind k0 = CharacterKind.Cubo;
            var kinds = new DropdownField("Personaje / forma de aprender", Characters.Select(c => $"{CharacterSpec.Get(c.kind).displayName} · {CharacterSpec.Get(c.kind).algorithmName}").ToList(), 0); cp.Add(kinds);
            kinds.RegisterValueChangedCallback(_ => k0 = Characters[kinds.index].kind);
            Ui.Text("En las escenas de arena por etapas (episodios) el cerebro es el del cubo (PPO).", "t-tiny", cp);
            Ui.Text("ASPECTO (personalidad)", "section-title", cp).style.marginTop = 8;
            var look = new BrainLook();
            LookEditor(cp, look, () => k0);
            kinds.RegisterValueChangedCallback(_ => BuildLookPreview(k0, look));
            Ui.Btn("Crear cerebro", () =>
            {
                var b = BrainStore.Create(nf.value, k0, fam.index == 0 ? "arena" : "laboratorio", look);
                Toast($"Cerebro «{b.name}» creado"); ShowBrains();
            }, "btn btn-primary", "icono_cerebro", cp).style.marginTop = 10;
        }
    }
}
