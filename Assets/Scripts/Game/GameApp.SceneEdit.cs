// Editor de escenario de la arena: fondo y suelo (todas las escenas) y obstaculos (tanques, escondite y apocalipsis).
// Los obstaculos son reales: cambian la partida para el cerebro y los rivales. Al cambiarlos, las pruebas seguidas
// empiezan de cero (el objetivo se vuelve a comprobar en el mapa nuevo).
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
        bool sceneEditing;
        VisualElement sceneEditUi;
        List<Vector4> editBoxes;           // x, y, medio ancho, medio largo
        float[] editOriginal;
        int editSel = -1; bool editDragging; Vector2 editGrab;
        Transform editMarker;
        string editScenarioBefore;
        Label editInfo;
        VisualElement editSelBox;

        bool SceneHasObstacles => jimmy != null && arena.session != null && (arena.session.cfg.mode == ArenaMode.Tanques || arena.session.cfg.mode == ArenaMode.Escondite || arena.session.cfg.mode == ArenaMode.Apocalipsis);

        void EnterSceneEdit()
        {
            if (screen != Screen.Arena || arena.session == null) return;
            arena.Stop();
            sceneEditing = true; editSel = -1; editDragging = false;
            editScenarioBefore = arenaScenario;
            var cfg = arena.session.cfg;
            editBoxes = new List<Vector4>();
            if (cfg.boxes != null) for (int k = 0; k + 3 < cfg.boxes.Length; k += 4) editBoxes.Add(new Vector4(cfg.boxes[k], cfg.boxes[k + 1], cfg.boxes[k + 2], cfg.boxes[k + 3]));
            editOriginal = jimmy != null ? jimmy.def.Stage(jimmy.Rival).make().boxes : null;
            arenaUiRoot.style.display = DisplayStyle.None; arenaHud.style.display = DisplayStyle.None; arenaStats.style.display = DisplayStyle.None; arenaDrawer.style.display = DisplayStyle.None;
            rig.enabled = false;
            RebuildEditView();
            BuildSceneEditUi();
        }

        void LeaveSceneEdit(bool apply)
        {
            if (!sceneEditing) return;
            sceneEditing = false;
            if (editMarker) Destroy(editMarker.gameObject);
            sceneEditUi?.RemoveFromHierarchy();
            if (!apply) arenaScenario = editScenarioBefore;
            else if (SceneHasObstacles)
            {
                var nb = editBoxes.SelectMany(b => new[] { b.x, b.y, b.z, b.w }).ToArray();
                bool changed = !MapEdits.Same(nb, arena.session.cfg.boxes);
                bool original = editOriginal != null && MapEdits.Same(nb, editOriginal);
                MapEdits.Set(jimmy.def.id, original ? null : nb);
                if (changed)
                {
                    jimmy.boxOverride = original ? null : nb;
                    jimmy.ApplyStage();
                    jimmy.notes.Add($"Intento {arena.session.trainingAttempts}: escenario editado ({editBoxes.Count} obstáculos{(original ? ", el mapa original" : "")}). Las pruebas seguidas empiezan de cero.");
                    SaveArena();
                    Toast("Escenario cambiado: los obstáculos son reales, así que las pruebas seguidas empiezan de cero");
                }
            }
            arenaView.Build(ArenaLayout.From(arena.session.cfg), arenaScenario);
            cam.backgroundColor = Scenery.Background(arenaScenario, false);
            var preview = new ArenaEnv(arena.session.cfg, 1); preview.Reset(); var f = preview.Capture();
            arenaView.Show(f, f, 1, 0, 1);
            rig.enabled = true;
            arenaUiRoot.style.display = DisplayStyle.Flex; arenaHud.style.display = DisplayStyle.Flex; arenaStats.style.display = DisplayStyle.Flex;
            RefreshArenaStats();
        }

        void RebuildEditView()
        {
            var lay = ArenaLayout.From(arena.session.cfg);
            lay.boxes = editBoxes.SelectMany(b => new[] { b.x, b.y, b.z, b.w }).ToArray();
            arenaView.Build(lay, arenaScenario);
            cam.backgroundColor = Scenery.Background(arenaScenario, false);
            var preview = new ArenaEnv(arena.session.cfg, 1); preview.Reset(); var f = preview.Capture();
            arenaView.Show(f, f, 1, 0, 1);
            if (editMarker) Destroy(editMarker.gameObject);
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
            var m = new Material(Shader.Find("Sprites/Default")); m.color = new Color(1f, 0.55f, 0.15f, 0.55f);
            g.GetComponent<Renderer>().sharedMaterial = m;
            editMarker = g.transform; editMarker.SetParent(arenaView.root, false);
            UpdateEditMarker();
        }

        void UpdateEditMarker()
        {
            if (!editMarker) return;
            bool on = editSel >= 0 && editSel < editBoxes.Count;
            editMarker.gameObject.SetActive(on);
            if (!on) return;
            var b = editBoxes[editSel];
            editMarker.localPosition = new Vector3(b.x, 0.012f, b.y);
            editMarker.localScale = new Vector3(2 * b.z + 0.16f, 0.01f, 2 * b.w + 0.16f);
            if (editInfo != null) editInfo.text = $"Obstáculo {editSel + 1} de {editBoxes.Count} · {2 * b.z:0.0#} x {2 * b.w:0.0#} m en ({b.x:0.##}, {b.y:0.##})";
        }

        void BuildSceneEditUi()
        {
            sceneEditUi = Ui.El("", screenLayer);
            sceneEditUi.style.position = Position.Absolute; sceneEditUi.style.right = 12; sceneEditUi.style.top = 12; sceneEditUi.style.bottom = 12; sceneEditUi.style.width = 380;
            var p = Ui.Panel(sceneEditUi, "glass"); p.parent.style.flexGrow = 1; p.style.flexGrow = 1;
            var sv = new ScrollView(); sv.style.flexGrow = 1; p.Add(sv); var c = sv.contentContainer; sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            Ui.Text("Editar escenario", "t-h1", c);
            Ui.Text(jimmy != null ? jimmy.def.title : arena.session.cfg.title, "t-small", c);
            Ui.Text("Fondo y suelo", "section-title", c).style.marginTop = 10;
            ScenarioPicker(c, arenaScenario, id => { arenaScenario = id; RebuildEditView(); });
            Ui.Text("Solo decorado: no cambia la partida.", "t-tiny", c);
            Ui.Text("Obstáculos", "section-title", c).style.marginTop = 12;
            if (!SceneHasObstacles)
            {
                Ui.Text("Este mapa no tiene obstáculos que se puedan editar: en esta escena los participantes no los perciben (sus sensores no ven obstáculos), así que ponerlos seria injusto para el cerebro.", "t-tiny", c);
            }
            else
            {
                Ui.Text("Arrastra un obstáculo para moverlo. Supr o «Quitar» lo borra. Son obstáculos reales: cambian la partida para el cerebro y para los rivales.", "t-tiny", c);
                editInfo = Ui.Text("Haz clic en un obstáculo para elegirlo.", "t-small", c); editInfo.style.marginTop = 6;
                var row = Ui.El("row", c); row.style.flexWrap = Wrap.Wrap; row.style.marginTop = 6;
                Ui.Btn("Añadir bloque", () => { sfx.Click(); AddEditBox(); }, "btn btn-teal", "icono_matraz", row);
                Ui.Btn("Girar", () => { if (editSel < 0) return; var b = editBoxes[editSel]; var nb = new Vector4(b.x, b.y, b.w, b.z); if (EditBoxOk(nb, editSel)) { editBoxes[editSel] = nb; RebuildEditView(); } else Toast("No cabe girado ahi"); }, "btn chip-btn", null, row).style.marginLeft = 6;
                Ui.Btn("Quitar", RemoveEditBox, "btn chip-btn", null, row).style.marginLeft = 6;
                editSelBox = Ui.El("col", c); editSelBox.style.marginTop = 6;
                RenderEditSel();
                Ui.Btn("Volver al mapa original", () => Confirm("¿Volver al mapa original?", "Se recuperan los obstáculos de fábrica de esta escena.", () =>
                {
                    editBoxes.Clear();
                    if (editOriginal != null) for (int k = 0; k + 3 < editOriginal.Length; k += 4) editBoxes.Add(new Vector4(editOriginal[k], editOriginal[k + 1], editOriginal[k + 2], editOriginal[k + 3]));
                    editSel = -1; RebuildEditView(); RenderEditSel();
                }), "btn", null, c).style.marginTop = 10;
                Ui.Text("Al aceptar un mapa distinto, las 3 pruebas seguidas del objetivo empiezan de cero y queda anotado en las notas del episodio.", "t-tiny", c).style.marginTop = 6;
            }
            Ui.El("fill", c);
            var bottom = Ui.El("row", p); bottom.style.justifyContent = Justify.FlexEnd; bottom.style.marginTop = 8;
            Ui.Btn("Cancelar", () => { sfx.Click(); LeaveSceneEdit(false); }, "btn", null, bottom).style.marginRight = 8;
            Ui.Btn("Listo", () => { sfx.Click(); LeaveSceneEdit(true); }, "btn btn-primary btn-big", "icono_play", bottom);
        }

        void RenderEditSel()
        {
            if (editSelBox == null) return;
            editSelBox.Clear();
            if (editSel < 0 || editSel >= editBoxes.Count) return;
            var b = editBoxes[editSel];
            var w = new Slider("Ancho (m)", 0.4f, 4f) { value = 2 * b.z, showInputField = true };
            var l = new Slider("Largo (m)", 0.4f, 4f) { value = 2 * b.w, showInputField = true };
            void Resize()
            {
                var nb = new Vector4(b.x, b.y, Mathf.Round(w.value * 10) / 20f, Mathf.Round(l.value * 10) / 20f);
                if (EditBoxOk(nb, editSel)) { editBoxes[editSel] = b = nb; arenaView.PlaceObstacle(editSel, nb.x, nb.y, nb.z, nb.w); UpdateEditMarker(); }
            }
            w.RegisterValueChangedCallback(_ => Resize()); l.RegisterValueChangedCallback(_ => Resize());
            editSelBox.Add(w); editSelBox.Add(l);
        }

        /// Dentro de la arena, sin tapar zonas necesarias (esquinas de salida del buscador, puerta de salida).
        bool EditBoxOk(Vector4 b, int self)
        {
            var cfg = arena.session.cfg;
            if (Mathf.Abs(b.x) + b.z > cfg.halfX - 0.05f || Mathf.Abs(b.y) + b.w > cfg.halfY - 0.05f) return false;
            bool Hits(float px, float py, float r) => Mathf.Abs(px - b.x) < b.z + r && Mathf.Abs(py - b.y) < b.w + r;
            if (cfg.mode == ArenaMode.Escondite)
                for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) if (Hits(sx * (cfg.halfX - 0.8f), sy * (cfg.halfY - 0.8f), 0.6f)) return false;
            if (cfg.mode == ArenaMode.Apocalipsis)
            {
                if (Hits(cfg.exitX, cfg.exitY, cfg.exitR + 0.5f)) return false;
                if (b.x - b.z < -cfg.halfX + 1.7f && b.w > cfg.halfY * 0.6f) return false;   // no tapar la zona de salida de Jimmy
            }
            for (int k = 0; k < editBoxes.Count; k++)
            {
                if (k == self) continue;
                var o = editBoxes[k];
                if (Mathf.Abs(o.x - b.x) < o.z + b.z + 0.05f && Mathf.Abs(o.y - b.y) < o.w + b.w + 0.05f) return false;
            }
            return true;
        }

        void AddEditBox()
        {
            if (editBoxes.Count >= 16) { Toast("Como mucho 16 obstáculos"); return; }
            var cfg = arena.session.cfg;
            for (float r = 0; r < 8; r += 0.5f)
                for (int a = 0; a < 16; a++)
                {
                    var nb = new Vector4(Mathf.Round(Mathf.Cos(a * Mathf.PI / 8) * r * 4) / 4f, Mathf.Round(Mathf.Sin(a * Mathf.PI / 8) * r * 4) / 4f, 0.4f, 0.4f);
                    if (!EditBoxOk(nb, -1)) continue;
                    editBoxes.Add(nb); editSel = editBoxes.Count - 1; RebuildEditView(); RenderEditSel(); return;
                }
            Toast("No queda sitio libre para otro bloque");
        }

        void RemoveEditBox()
        {
            if (editSel < 0 || editSel >= editBoxes.Count) return;
            editBoxes.RemoveAt(editSel); editSel = -1; RebuildEditView(); RenderEditSel();
        }

        void UpdateSceneEdit()
        {
            // camara cenital (la zona libre queda a la izquierda del panel)
            var cfg = arena.session.cfg;
            float fov = 34f; cam.fieldOfView = fov;
            float tanV = Mathf.Tan(fov * Mathf.Deg2Rad / 2), tanH = tanV * cam.aspect * 0.72f;
            float d = Mathf.Max((cfg.halfY + 1.6f) / tanV, (cfg.halfX + 1.6f) / tanH);
            cam.transform.SetPositionAndRotation(new Vector3(0, d, 0), Quaternion.Euler(90, 0, 0));
            cam.lensShift = new Vector2(0.13f, 0);
            if (!SceneHasObstacles || PointerOverUi() && !editDragging) return;
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return;
            float t = -ray.origin.y / ray.direction.y; var hp = ray.origin + ray.direction * t;
            var pt = new Vector2(hp.x, hp.z);
            if (Input.GetMouseButtonDown(0))
            {
                editSel = -1;
                for (int k = editBoxes.Count - 1; k >= 0; k--)
                {
                    var b = editBoxes[k];
                    if (Mathf.Abs(pt.x - b.x) <= b.z + 0.05f && Mathf.Abs(pt.y - b.y) <= b.w + 0.05f) { editSel = k; editGrab = new Vector2(b.x, b.y) - pt; editDragging = true; break; }
                }
                UpdateEditMarker(); RenderEditSel();
            }
            if (editDragging && Input.GetMouseButton(0) && editSel >= 0)
            {
                var b = editBoxes[editSel];
                var np = pt + editGrab;
                var nb = new Vector4(Mathf.Round(np.x * 4) / 4f, Mathf.Round(np.y * 4) / 4f, b.z, b.w);
                if ((nb.x != b.x || nb.y != b.y) && EditBoxOk(nb, editSel)) { editBoxes[editSel] = nb; arenaView.PlaceObstacle(editSel, nb.x, nb.y, nb.z, nb.w); UpdateEditMarker(); }
            }
            if (Input.GetMouseButtonUp(0)) editDragging = false;
            if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) RemoveEditBox();
        }
    }
}
