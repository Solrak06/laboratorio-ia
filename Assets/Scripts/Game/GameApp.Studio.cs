// Editor de video: revisa las partidas grabadas, recorta, elige camara/zoom/velocidad/filtro y exporta.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        VideoProject project;
        List<Segment> segments = new List<Segment>();
        int selClip;
        float playhead; bool playing;
        bool studioExporting;
        // vista previa: la camara dibuja en una textura que se muestra en el panel central
        // (dibujar la camara en un rectangulo parcial de la pantalla bloqueaba el render)
        RenderTexture previewRt; Camera studioBgCam; VisualElement previewImg;
        StudioFilters filters = new StudioFilters();
        VisualElement studioRoot, clipList, clipPanel, previewArea, previewOverlay;
        Slider scrub; Label timeLabel; Button playBtn;
        OverlayRefs previewOv;
        int lastSeg = -1, lastKey = -1, selKey;
        VisualElement camKeyBox;

        /// Corte de camara activo en el instante t (el ultimo que empieza antes o en t).
        int KeyAt(float t)
        {
            int best = -1;
            for (int i = 0; i < project.camKeys.Count; i++) if (project.camKeys[i].t <= t + 1e-3f && (best < 0 || project.camKeys[i].t >= project.camKeys[best].t)) best = i;
            if (best < 0 && project.camKeys.Count > 0) best = 0;
            return best;
        }

        void RenderCamKeys()
        {
            Ui.Text("Cámara · cortes en la línea de tiempo", "section-title", clipPanel);
            Ui.Text("Cada corte cambia la cámara desde su instante. Mueve la barra de tiempo y pulsa «Añadir corte aquí».", "t-tiny", clipPanel);
            var keys = project.camKeys.OrderBy(k => k.t).ToList();
            project.camKeys.Clear(); project.camKeys.AddRange(keys);
            selKey = Mathf.Clamp(selKey, 0, Math.Max(0, keys.Count - 1));
            var list = Ui.El("col", clipPanel);
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i]; int idx = i;
                var row = Ui.El("list-row" + (i == selKey ? " list-row-on" : ""), list); row.style.paddingTop = 4; row.style.paddingBottom = 4;
                var lbl = Ui.Text($"{k.t:F1} s · {StudioCam.Modes.FirstOrDefault(m => m.id == k.mode).name ?? k.mode}{(k.smooth ? " · suave" : "")}", "t-small", row); lbl.style.flexGrow = 1;
                row.RegisterCallback<ClickEvent>(_ => { selKey = idx; playhead = k.t; lastSeg = -1; RenderClipPanel(); });
            }
            var add = Ui.Btn($"Añadir corte aquí ({playhead:F1} s)", () =>
            {
                var cur = project.camKeys.Count > 0 ? project.camKeys[KeyAt(playhead)] : null;
                var nk = new CamKey { t = Mathf.Round(playhead * 10) / 10, mode = cur != null ? cur.mode : "general", zoom = cur?.zoom ?? 1, yaw = cur?.yaw ?? 0, pitch = cur?.pitch ?? 0 };
                project.camKeys.RemoveAll(x => Mathf.Abs(x.t - nk.t) < 0.05f);
                project.camKeys.Add(nk); project.camKeys.Sort((a, b) => a.t.CompareTo(b.t)); selKey = project.camKeys.IndexOf(nk); lastKey = -1;
                RenderClipPanel();
            }, "btn btn-teal", "icono_video", clipPanel);
            add.style.marginTop = 4;
            if (keys.Count == 0) return;
            var sk = keys[selKey];
            var box = Ui.El("warn", clipPanel); box.style.marginTop = 6;
            Ui.Text($"CORTE EN {sk.t:F1} s", "t-h3", box);
            var md = new DropdownField("Cámara", StudioCam.Modes.Select(x => x.name).ToList(), Math.Max(0, Array.FindIndex(StudioCam.Modes, x => x.id == sk.mode)));
            md.RegisterValueChangedCallback(_ => { sk.mode = StudioCam.Modes[md.index].id; sCamInit = false; lastKey = -1; }); box.Add(md);
            var z = new Slider("Zoom", 0.4f, 3f) { value = sk.zoom, showInputField = true }; z.RegisterValueChangedCallback(e => sk.zoom = e.newValue); box.Add(z);
            var yw = new Slider("Giro (grados)", -180f, 180f) { value = sk.yaw, showInputField = true }; yw.RegisterValueChangedCallback(e => sk.yaw = Mathf.Round(e.newValue)); box.Add(yw);
            var pt = new Slider("Altura (grados)", -60f, 60f) { value = sk.pitch, showInputField = true }; pt.RegisterValueChangedCallback(e => sk.pitch = Mathf.Round(e.newValue)); box.Add(pt);
            var tr = new DropdownField("Transicion", new List<string> { "Corte seco", "Suave" }, sk.smooth ? 1 : 0); tr.RegisterValueChangedCallback(_ => sk.smooth = tr.index == 1); box.Add(tr);
            foreach (var f in new VisualElement[] { md, z, yw, pt, tr }) { var lbl = f.Q<Label>(className: "unity-base-field__label"); if (lbl != null) { lbl.style.minWidth = 76; lbl.style.width = 76; } }
            var row2 = Ui.El("row", box); row2.style.marginTop = 4;
            Ui.Btn("Mover aquí", () => { sk.t = Mathf.Round(playhead * 10) / 10; lastKey = -1; RenderClipPanel(); }, "btn chip-btn", null, row2);
            Ui.Btn("Quitar corte", () => { project.camKeys.Remove(sk); selKey = Mathf.Max(0, selKey - 1); lastKey = -1; sCamInit = false; RenderClipPanel(); }, "btn chip-btn", null, row2).style.marginLeft = 6;
            Ui.El("", clipPanel).style.height = 10;
        }
        Vector3 sCamPos; Quaternion sCamRot; float sCamFov = 34; bool sCamInit;

        class OverlayRefs { public VisualElement root, rivalCard, intro, result; public Label rivalName, rivalDesc, stage, introName, introDesc, resultText, meta; }

        // ----------------------------------------------------------------- entrada
        void OpenStudioPicker()
        {
            var takes = StudioStore.ListTakes();
            var m = Modal("Estudio de vídeo", wide: true);
            var projs = StudioStore.ListProjects();
            if (projs.Count > 0)
            {
                Ui.Text("Mis grabaciones", "section-title", m);
                var ps = new ScrollView(); ps.style.maxHeight = 170; m.Add(ps);
                foreach (var pj in projs.Take(30))
                {
                    var pp = pj;
                    var row = Ui.El("list-row", ps.contentContainer);
                    var col = Ui.El("col fill", row);
                    Ui.Text(string.IsNullOrEmpty(pp.title) ? (pp.continuous ? "Grabacion " : "Montaje ") + pp.id : pp.title, "t-h3", col);
                    Ui.Text($"{(pp.continuous ? "grabacion continua" : "montaje")} · {pp.clips.Count} partidas · {pp.camKeys.Count} cortes de cámara · filtro {pp.filter}", "t-tiny", col);
                    Ui.Btn("Abrir", () => { StudioStore.LoadClips(pp); if (pp.clips.Count == 0) { Toast("Faltan las tomas originales de esta grabación"); return; } CloseModal(); OpenStudio(null, pp); }, "btn chip-btn", "icono_play", row);
                    Ui.Btn("Borrar", () => Confirm("¿Borrar esta grabación?", "Se borra el montaje (cámaras, recortes, filtro). Las tomas originales se conservan.", () => { StudioStore.DeleteProject(pp); OpenStudioPicker(); }), "btn chip-btn", null, row);
                }
                Ui.Text("Tomas sueltas", "section-title", m).style.marginTop = 10;
            }
            if (takes.Count == 0) { EmptyState(m, "Aún no hay tomas guardadas", "Pulsa «GRABAR» en la arena: se graba todo lo que se ve hasta que pulses «Detener»."); return; }
            Ui.Text("Tomas originales guardadas (nunca se modifican). Marca las que quieras montar, en el orden en que las marques.", "t-small", m);
            var scroll = new ScrollView(); scroll.style.maxHeight = 440; m.Add(scroll);
            var picked = new List<ArenaReplay>();
            foreach (var t in takes)
            {
                var row = Ui.El("list-row", scroll.contentContainer);
                var tg = new Toggle(); row.Add(tg);
                var col = Ui.El("col fill", row);
                Ui.Text($"{t.rival} · {t.result} · {t.duration:F1} s", "t-h3", col);
                Ui.Text($"{t.mode} · intento {t.attempt} · punto {(t.checkpoint >= 0 ? t.checkpoint.ToString() : "en vivo")} · semilla {t.seed} · {t.createdAt}", "t-tiny", col);
                var tt = t;
                tg.RegisterValueChangedCallback(e => { if (e.newValue) picked.Add(tt); else picked.Remove(tt); });
                Ui.Btn("Ver", () => { CloseModal(); arena.PlayReplay(tt); }, "btn chip-btn", "icono_play", row);
            }
            var row2 = Ui.El("row", m); row2.style.justifyContent = Justify.FlexEnd; row2.style.marginTop = 10;
            Ui.Btn("Montar vídeo", () => { if (picked.Count == 0) { Toast("Marca al menos una toma"); return; } CloseModal(); OpenStudio(picked.ToList()); }, "btn btn-primary btn-big", "icono_pantalla", row2);
        }

        /// clips = tomas nuevas (continuous: grabacion seguida, sin interfaz) o existing = grabacion guardada.
        void OpenStudio(List<ArenaReplay> clips, VideoProject existing = null, bool continuous = false)
        {
            EnsureArena();
            if (clips != null) foreach (var c in clips) StudioStore.SaveTake(c);   // las originales quedan guardadas ANTES de editar
            arena.Stop(); arena.StopReplay();
            if (existing != null) { project = existing; arenaScenario = project.scenario; }
            else
            {
                project = new VideoProject { scenario = arenaScenario, continuous = continuous, clean = true };
                foreach (var c in clips)
                    project.clips.Add(new VideoClip { rep = c, takeId = c.id, cam = "general", intro = false });
                if (continuous)
                {
                    project.title = $"Grabación · {(clips.Count > 0 ? clips[0].rival : "")} · {DateTime.Now:dd/MM HH:mm}";
                    project.camKeys.Add(new CamKey { t = 0, mode = "general" });
                    StudioStore.SaveProject(project);   // la grabacion queda guardada desde el primer momento
                }
                else if (project.clips.Count > 0) { project.clips[0].intro = true; project.clips[project.clips.Count - 1].slowmoEnd = true; }
            }
            selKey = 0;
            if (studioBgCam == null)
            {
                studioBgCam = new GameObject("CamaraFondoEstudio").AddComponent<Camera>();
                studioBgCam.clearFlags = CameraClearFlags.SolidColor; studioBgCam.cullingMask = 0; studioBgCam.depth = -10;
            }
            studioBgCam.backgroundColor = Settings.DarkMode ? new Color32(0x1E, 0x1A, 0x17, 0xFF) : new Color32(0xF3, 0xEC, 0xE1, 0xFF);
            selClip = 0; playhead = 0; playing = false; lastSeg = -1;
            screen = Screen.Estudio;
            rig.enabled = false; cam.lensShift = Vector2.zero;
            ClearScreen();
            BuildStudioUi();
            Rebuild();
        }

        void LeaveStudio()
        {
            playing = false; filters.Off();
            cam.targetTexture = null; cam.rect = new Rect(0, 0, 1, 1);
            if (previewRt != null) { previewRt.Release(); Destroy(previewRt); previewRt = null; }
            if (studioBgCam != null) { Destroy(studioBgCam.gameObject); studioBgCam = null; }
            previewImg = null;
            screen = Screen.Arena;
            ClearScreen();
            if (arena.session != null)
            {
                arenaView.Build(ArenaLayout.From(arena.session.cfg), arenaScenario);
                BuildArenaUi(); SetArenaCam("general"); RefreshArenaStats();
            }
            else ShowMenu();
        }

        void Rebuild()
        {
            segments = VideoTimeline.Build(project);
            float total = VideoTimeline.Total(segments);
            if (scrub != null) { scrub.highValue = Mathf.Max(0.1f, total); }
            playhead = Mathf.Clamp(playhead, 0, total);
            lastSeg = -1;
            RenderClipList(); RenderClipPanel();
            filters.Apply(project.filter);
        }

        // ----------------------------------------------------------------- interfaz
        void BuildStudioUi()
        {
            studioRoot = Ui.El("screen col", screenLayer); studioRoot.pickingMode = PickingMode.Ignore;
            var top = Ui.El("topbar", studioRoot);
            Ui.Btn("", () => { sfx.Click(); LeaveStudio(); }, "icon-btn", "icono_anterior", top).style.marginLeft = 0;
            Ui.Text(project.continuous ? "Editar grabación" : "Estudio de vídeo", "logo", top).style.marginLeft = 12;
            var sub = Ui.Text(project.continuous ? "Toda la escena grabada seguida y sin interfaz. Cambia cámaras, angulos y filtro; lo que paso no cambia." : "Montaje de tomas reales: la cámara, el ritmo y los rotulos cambian; lo que paso, no.", "t-small", top); sub.style.marginLeft = 14;
            Ui.El("fill", top).pickingMode = PickingMode.Ignore;
            Ui.Btn("Guardar", () => { StudioStore.SaveProject(project); sfx.Click(); Toast("Grabación guardada (Estudio de vídeo > Mis grabaciones)"); }, "btn", "icono_guardar", top).style.marginRight = 8;
            Ui.Btn("Exportar vídeo", () => StartCoroutine(Export()), "btn btn-primary btn-big", "icono_pantalla", top);

            var mid = Ui.El("row fill", studioRoot); mid.pickingMode = PickingMode.Ignore; mid.style.alignItems = Align.Stretch;
            // izquierda: tomas
            var leftW = Ui.El("", mid); leftW.style.width = 300; leftW.style.marginLeft = 12; leftW.style.marginTop = 8; leftW.style.marginBottom = 8;
            var lp = Ui.Panel(leftW, "glass"); lp.parent.style.flexGrow = 1; lp.style.flexGrow = 1;
            Ui.Text(project.continuous ? "PARTIDAS DE LA GRABACIÓN" : "TOMAS DEL MONTAJE", "section-title", lp);
            var ls = new ScrollView(); ls.style.flexGrow = 1; lp.Add(ls); clipList = ls.contentContainer;
            Ui.Btn("Añadir tomas guardadas", AddTakesToProject, "btn", "icono_carpeta", lp).style.marginTop = 6;
            // centro: vista previa
            previewArea = Ui.El("fill", mid); previewArea.pickingMode = PickingMode.Ignore;
            previewOverlay = Ui.El("", screenLayer); previewOverlay.style.position = Position.Absolute; previewOverlay.pickingMode = PickingMode.Ignore;
            previewOv = BuildOverlay(previewOverlay);
            // derecha: ajustes
            var rightW = Ui.El("", mid); rightW.style.width = 330; rightW.style.marginRight = 12; rightW.style.marginTop = 8; rightW.style.marginBottom = 8;
            var rp = Ui.Panel(rightW, "glass"); rp.parent.style.flexGrow = 1; rp.style.flexGrow = 1;
            var rs = new ScrollView(); rs.style.flexGrow = 1; rp.Add(rs); clipPanel = rs.contentContainer;
            rs.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible; rs.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            // abajo: transporte
            var bottomWrap = Ui.El("", studioRoot); bottomWrap.style.marginLeft = 14; bottomWrap.style.marginRight = 14; bottomWrap.style.marginBottom = 12;
            var bp = Ui.Panel(bottomWrap, "panel-tight glass");
            var strip = Ui.El("strip", bp);
            playBtn = new Button(() => { playing = !playing; if (playhead >= VideoTimeline.Total(segments) - 0.01f) playhead = 0; });
            playBtn.AddToClassList("play"); Ui.IconEl("icono_play", "icon", playBtn); strip.Add(playBtn);
            scrub = new Slider(0, 1) { value = 0 }; scrub.style.flexGrow = 1; scrub.style.marginLeft = 10; scrub.style.marginRight = 10;
            scrub.RegisterValueChangedCallback(e => { if (Mathf.Abs(e.newValue - playhead) > 0.02f) { playhead = e.newValue; lastSeg = -1; } });
            strip.Add(scrub);
            timeLabel = Ui.Text("0.0 / 0.0 s", "t-small", strip); timeLabel.style.width = 170;
        }

        void RenderClipList()
        {
            if (clipList == null) return;
            clipList.Clear();
            for (int i = 0; i < project.clips.Count; i++)
            {
                var c = project.clips[i]; int idx = i;
                var row = Ui.El("list-row" + (i == selClip ? " list-row-on" : ""), clipList); row.style.paddingTop = 6; row.style.paddingBottom = 6;
                var tg = new Toggle { value = c.include }; tg.RegisterValueChangedCallback(e => { c.include = e.newValue; Rebuild(); }); row.Add(tg);
                var col = Ui.El("col fill", row);
                Ui.Text($"{i + 1}. {c.rep.rival} · {c.rep.result}", "t-small", col);
                Ui.Text($"{c.rep.mode} · {c.rep.duration:F1} s · semilla {c.rep.seed}", "t-tiny", col);
                col.RegisterCallback<ClickEvent>(e => { selClip = idx; JumpToClip(idx); RenderClipList(); RenderClipPanel(); });
                var up = Ui.Btn("", () => { if (idx > 0) { (project.clips[idx - 1], project.clips[idx]) = (project.clips[idx], project.clips[idx - 1]); selClip = idx - 1; Rebuild(); } }, "icon-btn", "icono_anterior", row);
                up.style.rotate = new Rotate(90); up.style.width = 26; up.style.height = 26;
                var rm = Ui.Btn("", () => { project.clips.RemoveAt(idx); selClip = Mathf.Clamp(selClip, 0, project.clips.Count - 1); Rebuild(); }, "icon-btn", "icono_pausa", row);
                rm.style.width = 26; rm.style.height = 26;
                Ui.Hint(rm, hintLayer, "Quitar del montaje (la toma original sigue guardada)");
            }
        }

        void JumpToClip(int i)
        {
            var s = segments.FirstOrDefault(x => x.clip == i && x.kind == "partida");
            if (segments.Any(x => x.clip == i)) { playhead = segments.First(x => x.clip == i).start; lastSeg = -1; }
        }

        void RenderClipPanel()
        {
            if (clipPanel == null) return;
            clipPanel.Clear();
            RenderCamKeys();
            if (project.clips.Count > 0 && selClip < project.clips.Count)
            {
                var c = project.clips[selClip];
                float end = c.rep.frames.Count > 0 ? c.rep.frames[c.rep.frames.Count - 1].t : 0;
                Ui.Text($"TOMA {selClip + 1}", "section-title", clipPanel);
                Ui.Text($"{c.rep.rival} · {c.rep.result} · {c.rep.mode} · punto {(c.rep.checkpoint >= 0 ? c.rep.checkpoint.ToString() : "en vivo")} · intento {c.rep.attempt}", "t-tiny", clipPanel);
                if (project.camKeys.Count == 0)
                {
                    var camDd = new DropdownField("Cámara", StudioCam.Modes.Select(x => x.name).ToList(), Math.Max(0, Array.FindIndex(StudioCam.Modes, x => x.id == c.cam)));
                    camDd.RegisterValueChangedCallback(e => { c.cam = StudioCam.Modes[camDd.index].id; sCamInit = false; });
                    clipPanel.Add(camDd);
                    var zoom = new Slider("Zoom", 0.5f, 2.5f) { value = c.zoom, showInputField = true };
                    zoom.RegisterValueChangedCallback(e => c.zoom = e.newValue); clipPanel.Add(zoom);
                }
                var speeds = new List<string> { "0,25x (lenta)", "0,5x", "0,75x", "1x", "1,5x", "2x" }; float[] sv = { 0.25f, 0.5f, 0.75f, 1, 1.5f, 2 };
                var sp = new DropdownField("Velocidad", speeds, Math.Max(0, Array.IndexOf(sv, c.speed)));
                sp.RegisterValueChangedCallback(e => { c.speed = sv[sp.index]; Rebuild(); }); clipPanel.Add(sp);
                var trim = new MinMaxSlider("Recorte (s)", c.tIn, c.TOut, 0, end);
                var trimLbl = Ui.Text($"{c.tIn:F1} – {c.TOut:F1} s de {end:F1} s", "t-tiny", null);
                trim.RegisterValueChangedCallback(e => { c.tIn = Mathf.Round(e.newValue.x * 10) / 10; c.tOut = Mathf.Round(e.newValue.y * 10) / 10; trimLbl.text = $"{c.tIn:F1} – {c.TOut:F1} s de {end:F1} s"; });
                trim.RegisterCallback<PointerCaptureOutEvent>(e => Rebuild());
                clipPanel.Add(trim); clipPanel.Add(trimLbl);
                if (!project.continuous)
                {
                    var intro = new Toggle("Presentación del rival antes de la partida") { value = c.intro };
                    intro.RegisterValueChangedCallback(e => { c.intro = e.newValue; Rebuild(); }); clipPanel.Add(intro);
                    var slow = new Toggle("Repetir el final a cámara lenta") { value = c.slowmoEnd };
                    slow.RegisterValueChangedCallback(e => { c.slowmoEnd = e.newValue; Rebuild(); }); clipPanel.Add(slow);
                }
            }
            Ui.Text("Vídeo", "section-title", clipPanel).style.marginTop = 12;
            var asp = new DropdownField("Formato", new List<string> { "Vertical 9:16 (1080x1920)", "Horizontal 16:9 (1920x1080)", "Cuadrado 1:1 (1080x1080)" }, project.aspect == "16:9" ? 1 : project.aspect == "1:1" ? 2 : 0);
            asp.RegisterValueChangedCallback(e => { project.aspect = asp.index == 1 ? "16:9" : asp.index == 2 ? "1:1" : "9:16"; sCamInit = false; });
            clipPanel.Add(asp);
            var flt = new DropdownField("Filtro", StudioFilters.All.Select(x => x.name).ToList(), Math.Max(0, Array.FindIndex(StudioFilters.All, x => x.id == project.filter)));
            flt.RegisterValueChangedCallback(e => { project.filter = StudioFilters.All[flt.index].id; filters.Apply(project.filter); });
            clipPanel.Add(flt);
            var fps = new DropdownField("Fotogramas por segundo", new List<string> { "30", "60" }, project.fps == 60 ? 1 : 0);
            fps.RegisterValueChangedCallback(e => project.fps = fps.index == 1 ? 60 : 30); clipPanel.Add(fps);
            ScenarioPicker(clipPanel, project.scenario, id => { project.scenario = id; arenaScenario = id; arenaView.Build(arenaView.layout, id); cam.backgroundColor = Scenery.Background(id, false); lastSeg = -1; });
            Ui.Text("Rótulos", "section-title", clipPanel).style.marginTop = 12;
            var clean = new Toggle("Sin interfaz ni rotulos (solo la escena)") { value = project.clean };
            var ovBox = Ui.El("col", null);
            clean.RegisterValueChangedCallback(e => { project.clean = e.newValue; ovBox.SetEnabled(!e.newValue); });
            clipPanel.Add(clean); clipPanel.Add(ovBox); ovBox.SetEnabled(!project.clean);
            void Ov(string label, bool v, Action<bool> set) { var t = new Toggle(label) { value = v }; t.RegisterValueChangedCallback(e => set(e.newValue)); ovBox.Add(t); }
            Ov("Rival (nombre y «programado»)", project.ovRival, v => project.ovRival = v);
            Ov("Resultado al final", project.ovResult, v => project.ovResult = v);
            Ov("Etapa e intento", project.ovStage, v => project.ovStage = v);
            Ov("Datos de la toma (modo, semilla, punto)", project.ovMeta, v => project.ovMeta = v);
            Ui.Text("Sin narración ni música: el vídeo se exporta sin sonido.", "t-tiny", clipPanel).style.marginTop = 8;
        }

        void AddTakesToProject()
        {
            var takes = StudioStore.ListTakes();
            var m = Modal("Añadir tomas", wide: true);
            var scroll = new ScrollView(); scroll.style.maxHeight = 440; m.Add(scroll);
            foreach (var t in takes)
            {
                var row = Ui.El("list-row", scroll.contentContainer);
                var col = Ui.El("col fill", row);
                Ui.Text($"{t.rival} · {t.result} · {t.duration:F1} s", "t-h3", col);
                Ui.Text($"{t.mode} · intento {t.attempt} · semilla {t.seed} · {t.createdAt}", "t-tiny", col);
                var tt = t;
                Ui.Btn("Añadir", () => { project.clips.Add(new VideoClip { rep = tt, takeId = tt.id }); Rebuild(); Toast("Anadida"); }, "btn chip-btn", null, row);
            }
        }

        // ----------------------------------------------------------------- rotulos
        OverlayRefs BuildOverlay(VisualElement parent)
        {
            var o = new OverlayRefs { root = parent };
            parent.AddToClassList("ov-root");
            o.rivalCard = Ui.El("ov-card", parent); o.rivalCard.style.position = Position.Absolute; o.rivalCard.style.left = new Length(5, LengthUnit.Percent); o.rivalCard.style.top = new Length(4, LengthUnit.Percent);
            o.rivalName = Ui.Text("", "ov-title", o.rivalCard); o.rivalDesc = Ui.Text("", "ov-sub", o.rivalCard);
            o.stage = Ui.Text("", "ov-stage", parent); o.stage.style.position = Position.Absolute; o.stage.style.right = new Length(5, LengthUnit.Percent); o.stage.style.top = new Length(4.5f, LengthUnit.Percent);
            o.intro = Ui.El("ov-intro", parent); o.intro.style.position = Position.Absolute; o.intro.style.left = 0; o.intro.style.right = 0; o.intro.style.bottom = new Length(12, LengthUnit.Percent);
            o.introName = Ui.Text("", "ov-intro-name", o.intro); o.introDesc = Ui.Text("", "ov-intro-desc", o.intro);
            o.result = Ui.El("ov-result-wrap", parent); o.result.style.position = Position.Absolute; o.result.style.left = 0; o.result.style.right = 0; o.result.style.top = new Length(40, LengthUnit.Percent);
            o.resultText = Ui.Text("", "ov-result", o.result);
            o.meta = Ui.Text("", "ov-meta", parent); o.meta.style.position = Position.Absolute; o.meta.style.left = new Length(5, LengthUnit.Percent); o.meta.style.bottom = new Length(2.5f, LengthUnit.Percent);
            return o;
        }

        /// Etapa del episodio a la que pertenece una toma (por su etapa guardada o por el tipo de rival).
        static (EpisodeDef def, int index) StageOf(ArenaReplay r)
        {
            var def = Episodes.All.FirstOrDefault(e => e.id == r.template);
            if (def == null) return (null, -1);
            int i = Array.FindIndex(def.stages, s => s.id == r.stage);
            if (i < 0 && r.kinds.Length > 1) i = Array.FindIndex(def.stages, s => s.rivalKind == r.kinds[1]);
            return (def, i);
        }

        static string RivalTitle(ArenaReplay r)
        {
            var (def, i) = StageOf(r);
            string id = r.kinds.Length > 1 ? r.kinds[1] : "";
            if (def != null && i >= 0)
            {
                var st = def.stages[i];
                string word = def.mixable && st.rivalKind != null ? "RIVAL" : "ETAPA";
                return $"{word} {i + 1}: {st.name.ToUpper()}";
            }
            string art = id == "cerdo" || id == "perro" || id == "ganso" ? "EL " : "";
            return art + (ArenaKind.All.TryGetValue(id, out var k) ? k.nombre.ToUpper() : id.ToUpper());
        }

        void UpdateOverlay(OverlayRefs o, float scale, Segment seg, VideoClip c, float local)
        {
            bool any = !project.clean;
            string rival = c.rep.kinds.Length > 1 ? c.rep.kinds[1] : "";
            o.root.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            if (!any) return;
            ScaleFonts(o, scale);
            bool intro = seg.kind == "intro";
            o.rivalCard.style.display = project.ovRival && !intro ? DisplayStyle.Flex : DisplayStyle.None;
            o.rivalName.text = RivalTitle(c.rep);
            o.rivalDesc.text = "programado (no aprende)";
            o.intro.style.display = intro && project.ovRival ? DisplayStyle.Flex : DisplayStyle.None;
            o.introName.text = RivalTitle(c.rep);
            string ctrl1 = c.rep.controllers.Length > 1 ? c.rep.controllers[1] : rival;
            o.introDesc.text = ScriptedRivals.Description.TryGetValue(ctrl1, out var d) ? d : ScriptedRivals.Description.TryGetValue(rival, out d) ? d : "";
            o.intro.style.opacity = Mathf.Clamp01(local * 3f) * Mathf.Clamp01((seg.duration - local) * 3f);
            var (sdef, ri) = StageOf(c.rep);
            o.stage.style.display = project.ovStage ? DisplayStyle.Flex : DisplayStyle.None;
            o.stage.text = c.rep.mode == "evaluacion" ? $"EVALUACIÓN · punto {c.rep.checkpoint}" : (ri >= 0 ? $"ETAPA {ri + 1}/{sdef.stages.Length} · " : "") + $"INTENTO {c.rep.attempt}" + (c.rep.mode == "prueba" ? " · PRUEBA" : "");
            bool showRes = project.ovResult && (seg.kind == "final" || (seg.kind == "lento" && local > seg.duration - 0.9f));
            o.result.style.display = showRes ? DisplayStyle.Flex : DisplayStyle.None;
            o.resultText.text = c.rep.result.ToUpper();
            o.resultText.EnableInClassList("ov-win", c.rep.result.StartsWith("gana"));
            o.resultText.EnableInClassList("ov-lose", c.rep.result.StartsWith("pierde"));
            o.meta.style.display = project.ovMeta ? DisplayStyle.Flex : DisplayStyle.None;
            o.meta.text = $"toma de {c.rep.mode} · semilla {c.rep.seed} · punto {(c.rep.checkpoint >= 0 ? c.rep.checkpoint.ToString() : "en vivo")}" + (seg.kind == "lento" ? " · repetición a cámara lenta" : c.speed != 1 ? $" · velocidad {c.speed:0.##}x" : "");
        }

        static void ScaleFonts(OverlayRefs o, float s)
        {
            o.rivalName.style.fontSize = 46 * s; o.rivalDesc.style.fontSize = 26 * s; o.stage.style.fontSize = 28 * s;
            o.introName.style.fontSize = 84 * s; o.introDesc.style.fontSize = 30 * s; o.resultText.style.fontSize = 110 * s; o.meta.style.fontSize = 22 * s;
            foreach (var e in new[] { o.rivalCard })
            {
                e.style.paddingLeft = e.style.paddingRight = 22 * s; e.style.paddingTop = e.style.paddingBottom = 12 * s;
                e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = 18 * s;
            }
            o.introDesc.style.marginLeft = o.introDesc.style.marginRight = 60 * s;
        }

        // ----------------------------------------------------------------- reproduccion
        /// Coloca escena y camara en el instante t del montaje. dt = paso de animacion.
        void PoseAt(float t, float dt, float aspect, bool smooth)
        {
            if (segments.Count == 0) return;
            int si = VideoTimeline.Find(segments, t);
            var seg = segments[si]; var c = project.clips[seg.clip];
            float local = Mathf.Clamp(t - seg.start, 0, seg.duration);
            if (si != lastSeg)
            {
                // cambio de tramo: participantes de esta toma y estado inicial
                var lay = ArenaLayout.From(c.rep);
                if (arenaView.layout == null || arenaView.layout.mode != lay.mode || arenaView.layout.kinds.Length != lay.kinds.Length || Math.Abs(arenaView.layout.ringRadius - lay.ringRadius) > 0.01f)
                    arenaView.Build(lay, project.scenario);
                for (int i = 0; i < c.rep.kinds.Length; i++) arenaView.SetKind(i, c.rep.kinds[i]);
                arenaView.ResetActors();
                lastSeg = si; sCamInit = false;
                // si se entra a mitad de tramo, avanza la animacion hasta ahi
                float rt0 = seg.t0;
                ArenaController.ShowReplayAt(arenaView, c.rep, rt0, 0, 1);
            }
            float rt = seg.kind == "intro" ? seg.t0 : seg.kind == "final" ? seg.t0 + local : seg.t0 + local * seg.rate;
            float adt = seg.kind == "intro" ? dt : seg.kind == "final" ? dt : dt * seg.rate;
            ArenaController.ShowReplayAt(arenaView, c.rep, rt, adt, Mathf.Max(0.2f, seg.rate));
            arenaView.Tick(adt);
            string mode = seg.kind == "intro" ? "intro" : seg.kind == "lento" ? (c.cam == "general" ? "seguimiento" : c.cam) : c.cam;
            float zm = seg.kind == "lento" ? c.zoom * 1.25f : c.zoom, kyaw = 0, kpitch = 0;
            int ki = KeyAt(t);
            if (ki >= 0 && seg.kind != "intro")
            {
                var key = project.camKeys[ki];
                mode = key.mode; zm = key.zoom; kyaw = key.yaw; kpitch = key.pitch;
                if (ki != lastKey) { if (!key.smooth) sCamInit = false; lastKey = ki; }
            }
            var (pos, rot, fov) = StudioCam.Pose(mode, arenaView, aspect, zm, seg.duration > 0 ? local / seg.duration : 0);
            (pos, rot) = StudioCam.Orbit(pos, rot, kyaw, kpitch, arenaView.surfaceY);
            if (!sCamInit || !smooth) { sCamPos = pos; sCamRot = rot; sCamFov = fov; sCamInit = true; }
            float k = 1 - Mathf.Exp(-dt * (seg.kind == "intro" ? 3f : 5f));
            sCamPos = Vector3.Lerp(sCamPos, pos, k); sCamRot = Quaternion.Slerp(sCamRot, rot, k); sCamFov = Mathf.Lerp(sCamFov, fov, k);
            cam.transform.SetPositionAndRotation(sCamPos, sCamRot); cam.fieldOfView = sCamFov;
        }

        void UpdateStudio()
        {
            if (studioExporting || project == null || previewArea == null) return;
            float total = VideoTimeline.Total(segments);
            if (playing) { playhead += Time.deltaTime; if (playhead >= total) { playhead = total; playing = false; } }
            if (scrub != null && Mathf.Abs(scrub.value - playhead) > 0.01f) scrub.SetValueWithoutNotify(playhead);
            timeLabel.text = $"{playhead:F1} / {total:F1} s";
            if (playing && project.camKeys.Count > 0 && KeyAt(playhead) != selKey && Time.frameCount % 10 == 0) { selKey = KeyAt(playhead); RenderClipPanel(); }
            playBtn.Q<VisualElement>(className: "icon").style.backgroundImage = new StyleBackground(Tex(playing ? "icono_pausa" : "icono_play"));
            // rectangulo de vista previa con la proporcion del video, dentro de la zona central
            var wb = previewArea.worldBound; var rb = root.worldBound;
            if (wb.width < 10 || wb.height < 10 || rb.width < 10) return;
            float a = project.Aspect;
            float w = wb.width - 20, h = wb.height - 20;
            if (w / h > a) w = h * a; else h = w / a;
            float x = wb.x + (wb.width - w) / 2, y = wb.y + (wb.height - h) / 2;
            int pw = Mathf.Max(16, Mathf.RoundToInt(w * UnityEngine.Screen.width / rb.width)), ph = Mathf.Max(16, Mathf.RoundToInt(h * UnityEngine.Screen.height / rb.height));
            if (previewRt == null || Mathf.Abs(previewRt.width - pw) > 4 || Mathf.Abs(previewRt.height - ph) > 4)
            {
                if (previewRt != null) { cam.targetTexture = null; previewRt.Release(); Destroy(previewRt); }
                previewRt = new RenderTexture(pw, ph, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2, name = "VistaPreviaEstudio" };
            }
            cam.rect = new Rect(0, 0, 1, 1); cam.targetTexture = previewRt;
            if (previewImg == null || previewImg.panel == null)
            {
                previewImg = Ui.El("", screenLayer); previewImg.style.position = Position.Absolute; previewImg.pickingMode = PickingMode.Ignore;
                previewImg.SendToBack();
            }
            previewImg.style.left = x; previewImg.style.top = y; previewImg.style.width = w; previewImg.style.height = h;
            previewImg.style.backgroundImage = Background.FromRenderTexture(previewRt);
            previewOverlay.style.left = x; previewOverlay.style.top = y; previewOverlay.style.width = w; previewOverlay.style.height = h;
            if (segments.Count == 0) { previewOverlay.style.display = DisplayStyle.None; return; }
            previewOverlay.style.display = DisplayStyle.Flex;
            PoseAt(playhead, playing ? Time.deltaTime : 0f, a, playing);
            var seg = segments[VideoTimeline.Find(segments, playhead)];
            UpdateOverlay(previewOv, h / project.Resolution.y, seg, project.clips[seg.clip], playhead - seg.start);
        }

        // ----------------------------------------------------------------- exportacion
        IEnumerator Export()
        {
            if (studioExporting || segments.Count == 0) { if (segments.Count == 0) Toast("No hay tomas incluidas en el montaje"); yield break; }
            studioExporting = true; playing = false;
            var res = project.Resolution; int fps = project.fps;
            float total = VideoTimeline.Total(segments);
            int frames = Mathf.CeilToInt(total * fps);
            Directory.CreateDirectory(StudioStore.VideosDir);
            string baseName = $"{(project.continuous ? "grabacion" : "jimmy")}-{project.id}-{project.aspect.Replace(":", "x")}";
            StudioStore.SaveProject(project);
            string mp4 = Path.Combine(StudioStore.VideosDir, baseName + ".mp4");
            string ff = Ffmpeg.Find();
            string pngDir = ff == null ? Path.Combine(StudioStore.VideosDir, baseName + "-png") : null;
            if (pngDir != null) Directory.CreateDirectory(pngDir);

            // progreso
            var m = Modal("Exportando vídeo");
            var prog = Ui.Text("Preparando...", "t-body", m);
            var barBg = Ui.El("", m); barBg.style.height = 12; barBg.style.backgroundColor = new Color(0.9f, 0.86f, 0.8f); barBg.style.marginTop = 10;
            var bar = Ui.El("", barBg); bar.style.height = 12; bar.style.width = 0; bar.style.backgroundColor = new Color(0.85f, 0.47f, 0.25f);
            bool cancel = false;
            Ui.Btn("Cancelar", () => cancel = true, "btn", null, m).style.marginTop = 10;

            var rt = new RenderTexture(res.x, res.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var ovRt = new RenderTexture(res.x, res.y, 0, RenderTextureFormat.ARGB32);
            var read = new Texture2D(res.x, res.y, TextureFormat.RGB24, false);
            var readOv = new Texture2D(res.x, res.y, TextureFormat.RGBA32, false);
            // panel de rotulos que dibuja en su propia textura (misma maquetacion que la vista previa)
            var ovGo = new GameObject("RotulosExport");
            var ps = Instantiate(panelSettings);
            ps.targetTexture = ovRt; ps.clearColor = true; ps.colorClearValue = new Color(0, 0, 0, 0);
            ps.scaleMode = PanelScaleMode.ConstantPixelSize; ps.scale = 1f;
            var od = ovGo.AddComponent<UIDocument>(); od.panelSettings = ps;
            yield return null;
            var oroot = od.rootVisualElement; oroot.styleSheets.Add(styleSheet); oroot.AddToClassList(Settings.DarkMode ? "tema-oscuro" : "tema-claro");
            var ovBox = Ui.El("", oroot); ovBox.style.position = Position.Absolute; ovBox.style.left = 0; ovBox.style.top = 0; ovBox.style.width = res.x; ovBox.style.height = res.y;
            var ovRefs = BuildOverlay(ovBox);
            previewOverlay.style.display = DisplayStyle.None;

            System.Diagnostics.Process proc = null; Stream stdin = null;
            string err = null;
            if (ff != null)
            {
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo(ff, $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {res.x}x{res.y} -r {fps} -i - -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 17 -preset medium -movflags +faststart \"{mp4}\"")
                    { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true };
                    proc = System.Diagnostics.Process.Start(psi);
                    stdin = proc.StandardInput.BaseStream;
                }
                catch (Exception e) { err = "No se pudo iniciar ffmpeg: " + e.Message; }
            }
            var prevRect = cam.rect;
            cam.rect = new Rect(0, 0, 1, 1); cam.targetTexture = rt;
            float aspect = res.x / (float)res.y;
            lastSeg = -1; sCamInit = false;
            float dt = 1f / fps;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int f = 0; f < frames && err == null && !cancel; f++)
            {
                float t = f * dt;
                PoseAt(t, dt, aspect, true);
                var seg = segments[VideoTimeline.Find(segments, t)];
                UpdateOverlay(ovRefs, res.y / 1920f * (project.aspect == "16:9" ? 1.6f : project.aspect == "1:1" ? 1.25f : 1f), seg, project.clips[seg.clip], t - seg.start);
                yield return new WaitForEndOfFrame();
                RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0, false);
                var px = read.GetRawTextureData<byte>();
                if (!project.clean)
                {
                    RenderTexture.active = ovRt; readOv.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0, false);
                    var op = readOv.GetRawTextureData<byte>();
                    for (int i = 0, j = 0; i < px.Length; i += 3, j += 4)
                    {
                        int a = op[j + 3]; if (a == 0) continue;
                        int ia = 255 - a;
                        // la interfaz se dibuja con alfa premultiplicado
                        px[i] = (byte)Math.Min(255, op[j] + px[i] * ia / 255);
                        px[i + 1] = (byte)Math.Min(255, op[j + 1] + px[i + 1] * ia / 255);
                        px[i + 2] = (byte)Math.Min(255, op[j + 2] + px[i + 2] * ia / 255);
                    }
                }
                RenderTexture.active = null;
                try
                {
                    if (stdin != null) { var arr = px.ToArray(); stdin.Write(arr, 0, arr.Length); }
                    else if (pngDir != null) { read.Apply(false); File.WriteAllBytes(Path.Combine(pngDir, $"f{f:00000}.png"), read.EncodeToPNG()); }
                }
                catch (Exception e) { err = "Error al escribir el vídeo: " + e.Message; }
                if (f % 5 == 0)
                {
                    float frac = (f + 1) / (float)frames;
                    double eta = sw.Elapsed.TotalSeconds / Math.Max(1, f + 1) * (frames - f - 1);
                    prog.text = $"Fotograma {f + 1} de {frames} ({res.x}x{res.y}, {fps} fps) · quedan ~{eta:F0} s";
                    bar.style.width = new Length(frac * 100, LengthUnit.Percent);
                }
            }
            cam.targetTexture = null; cam.rect = prevRect;
            if (stdin != null) { try { stdin.Close(); } catch { } }
            if (proc != null)
            {
                string stderr = "";
                try { stderr = proc.StandardError.ReadToEnd(); proc.WaitForExit(60000); } catch { }
                if (proc.ExitCode != 0 && err == null && !cancel) err = "ffmpeg termino con error: " + stderr;
            }
            Destroy(ovGo); Destroy(ps); rt.Release(); ovRt.Release(); Destroy(read); Destroy(readOv);
            studioExporting = false; lastSeg = -1;
            CloseModal();
            if (cancel) { Toast("Exportación cancelada"); try { if (File.Exists(mp4)) File.Delete(mp4); } catch { } yield break; }
            if (err != null)
            {
                if (autoQuitAfterExport) { File.WriteAllText(Path.Combine(Store.Root, "exportado.txt"), "ERROR " + err); Application.Quit(1); }
                ShowError("No se pudo exportar", err); yield break;
            }
            string outPath = pngDir ?? mp4;
            if (autoQuitAfterExport)
            {
                File.WriteAllText(Path.Combine(Store.Root, "exportado.txt"), string.Join("\n", outPath, $"{frames} fotogramas", $"{res.x}x{res.y}", ff ?? "sin ffmpeg"));
                File.WriteAllText(Path.Combine(StudioStore.VideosDir, baseName + ".json"), ExportMeta(outPath, frames, fps, res));
                Application.Quit(0); yield break;
            }
            File.WriteAllText(Path.Combine(StudioStore.VideosDir, baseName + ".json"), ExportMeta(outPath, frames, fps, res));
            StudioStore.SaveProject(project);
            var done = Modal("Vídeo exportado");
            Ui.Text(pngDir != null ? $"No se encontró ffmpeg: se ha exportado una secuencia PNG en\n{pngDir}" : $"Guardado en:\n{mp4}", "t-body", done);
            Ui.Text($"{frames} fotogramas · {total:F1} s · {res.x}x{res.y} · sin sonido. Los metadatos de las tomas usadas estan en {baseName}.json.", "t-small", done);
            Ui.Btn("Abrir la carpeta", () => Application.OpenURL("file:///" + StudioStore.VideosDir.Replace("\\", "/")), "btn btn-teal", "icono_carpeta", done).style.marginTop = 10;
        }

        string ExportMeta(string file, int frames, int fps, Vector2Int res)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder("{\n");
            sb.Append($"  \"archivo\": \"{file.Replace("\\", "\\\\")}\",\n  \"modo\": \"dramatizacion (montaje de tomas reales; la camara, el ritmo y los rotulos son de edicion)\",\n");
            sb.Append($"  \"resolución\": \"{res.x}x{res.y}\",\n  \"fps\": {fps},\n  \"fotogramas\": {frames},\n  \"filtro\": \"{project.filter}\",\n  \"modo_limpio\": {(project.clean ? "true" : "false")},\n  \"sonido\": \"ninguno\",\n  \"tomas\": [\n");
            var used = project.clips.Where(c => c.include && c.rep != null).ToList();
            for (int i = 0; i < used.Count; i++)
            {
                var c = used[i]; var r = c.rep;
                sb.Append($"    {{\"toma\": \"{r.id}\", \"modo\": \"{r.mode}\", \"rival\": \"{r.rival}\", \"punto_de_control\": {r.checkpoint}, \"intento\": {r.attempt}, \"semilla_episodio\": {r.seed}, \"resultado\": \"{r.result}\", \"duracion_s\": {r.duration.ToString("0.00", ci)}, " +
                          $"\"recorte\": [{c.tIn.ToString("0.0", ci)}, {c.TOut.ToString("0.0", ci)}], \"velocidad\": {c.speed.ToString("0.##", ci)}, \"camara\": \"{c.cam}\", \"zoom\": {c.zoom.ToString("0.##", ci)}, \"presentacion\": {(c.intro ? "true" : "false")}, \"camara_lenta_final\": {(c.slowmoEnd ? "true" : "false")}}}{(i < used.Count - 1 ? "," : "")}\n");
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }
    }
}
