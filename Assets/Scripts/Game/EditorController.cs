// Editor de niveles estilo "Mario Maker": paleta arriba, colocar con clic sobre una cuadricula,
// mover arrastrando, girar, borrar, deshacer/rehacer y validacion basica.
using System;
using System.Collections.Generic;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public class PaletteItem
    {
        public string id, label, icon, category, hint;
        public Action<LevelDef, float, float> place;  // coloca en (x, y) del nivel
    }

    public class EditorController : MonoBehaviour
    {
        public LevelView view;
        public Camera cam;
        public Func<bool> pointerOverUi;
        public PaletteItem selectedItem;     // herramienta "colocar"
        public string tool = "seleccionar";  // seleccionar | borrar
        public object selected;              // WallDef / PropDef / "inicio" / "meta" / "lineameta"
        public float grid = 0.5f;
        public bool active;
        public event Action Changed;
        public event Action<string> Message;
        readonly Stack<LevelDef> undo = new Stack<LevelDef>(), redo = new Stack<LevelDef>();
        bool dragging; Vector2 dragOffset;
        Transform ghost;
        public int revision;

        public LevelDef Level => view.level;

        public static readonly List<PaletteItem> Items = new List<PaletteItem>
        {
            new PaletteItem { id = "muro_corto", label = "Muro 1 m", icon = "pieza_muro_corto", category = "Estructura", hint = "Pared baja de 1 m", place = (l, x, y) => l.walls.Add(new WallDef { x = x, y = y, hx = 0.5f, hy = 0.15f }) },
            new PaletteItem { id = "muro", label = "Muro 2 m", icon = "pieza_muro", category = "Estructura", hint = "Pared baja de 2 m", place = (l, x, y) => l.walls.Add(new WallDef { x = x, y = y, hx = 1f, hy = 0.15f }) },
            new PaletteItem { id = "muro_largo", label = "Muro 4 m", icon = "pieza_muro_largo", category = "Estructura", hint = "Pared baja de 4 m", place = (l, x, y) => l.walls.Add(new WallDef { x = x, y = y, hx = 2f, hy = 0.15f }) },
            new PaletteItem { id = "bloque", label = "Bloque", icon = "pieza_bloque", category = "Estructura", hint = "Bloque de 1 x 1 m", place = (l, x, y) => l.walls.Add(new WallDef { x = x, y = y, hx = 0.5f, hy = 0.5f, style = "bloque" }) },
            new PaletteItem { id = "inicio", label = "Inicio", icon = "pieza_inicio", category = "Objetivos", hint = "Donde empieza cada intento", place = (l, x, y) => { l.startX = x; l.startY = y; } },
            new PaletteItem { id = "meta", label = "Meta", icon = "pieza_meta", category = "Objetivos", hint = "Llegar aquí = éxito (modo Meta)", place = (l, x, y) => { l.mode = GameMode.Meta; l.goalX = x; l.goalY = y; l.props.RemoveAll(p => p.kind == "muneca"); } },
            new PaletteItem { id = "lineameta", label = "Línea de meta", icon = "pieza_lineameta", category = "Minijuego", hint = "Cruzarla = éxito (Luz roja, luz verde)", place = (l, x, y) => { l.mode = GameMode.LuzRojaVerde; l.finishY = y; } },
            new PaletteItem { id = "muneca", label = "Muñeca + semáforo", icon = "pieza_muneca", category = "Minijuego", hint = "Activa Luz roja, luz verde: moverse en rojo elimina", place = (l, x, y) => { l.mode = GameMode.LuzRojaVerde; l.props.RemoveAll(p => p.kind == "muneca"); l.props.Add(new PropDef { kind = "muneca", x = x, y = y, angle = -Mathf.PI / 2 }); if (l.finishY <= l.startY + 2) l.finishY = Mathf.Min(l.halfY - 1.5f, y - 1.7f); } },
            new PaletteItem { id = "planta", label = "Planta", icon = "pieza_planta", category = "Decoracion", hint = "Decorativa (no colisiona)", place = (l, x, y) => l.props.Add(new PropDef { kind = "planta", x = x, y = y }) },
            new PaletteItem { id = "planta2", label = "Planta alta", icon = "pieza_planta2", category = "Decoracion", hint = "Decorativa (no colisiona)", place = (l, x, y) => l.props.Add(new PropDef { kind = "planta2", x = x, y = y }) },
            new PaletteItem { id = "arco", label = "Arco", icon = "pieza_arco", category = "Decoracion", hint = "Decorativo (no colisiona)", place = (l, x, y) => l.props.Add(new PropDef { kind = "arco", x = x, y = y }) },
            new PaletteItem { id = "queso", label = "Queso", icon = "pieza_queso", category = "Decoracion", hint = "Decorativo por ahora (recoger comida: pendiente)", place = (l, x, y) => l.props.Add(new PropDef { kind = "queso", x = x, y = y }) },
        };

        public void SelectItem(PaletteItem it) { selectedItem = it; tool = "colocar"; selected = null; UpdateGhost(); }
        public void SetTool(string t) { tool = t; selectedItem = null; UpdateGhost(); }

        void Snapshot() { undo.Push(Level.Clone()); redo.Clear(); if (undo.Count > 100) TrimUndo(); }
        void TrimUndo() { var arr = undo.ToArray(); undo.Clear(); for (int i = Math.Min(arr.Length, 80) - 1; i >= 0; i--) undo.Push(arr[i]); }

        public void Undo() { if (undo.Count == 0) return; redo.Push(Level.Clone()); Apply(undo.Pop()); }
        public void Redo() { if (redo.Count == 0) return; undo.Push(Level.Clone()); Apply(redo.Pop()); }
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public void ClearLevel()
        {
            Snapshot();
            var l = Level.Clone(); l.walls.Clear(); l.props.RemoveAll(p => p.kind != "muneca");
            Apply(l);
        }

        public void Apply(LevelDef l)
        {
            selected = null;
            l.halfX = Mathf.Clamp(l.halfX, 3, 12); l.halfY = Mathf.Clamp(l.halfY, 3, 14);
            view.Build(l, true);
            revision++;
            Changed?.Invoke();
        }

        public void RotateSelected(float deg)
        {
            if (selected is WallDef w) { Snapshot(); w.angle += deg * Mathf.Deg2Rad; Apply(Level); }
            else if (selected is PropDef p) { Snapshot(); p.angle += deg * Mathf.Deg2Rad; Apply(Level); }
            else if (selected as string == "inicio") { Snapshot(); Level.startHeading += deg * Mathf.Deg2Rad; Apply(Level); }
        }

        public void DeleteSelected()
        {
            if (selected is WallDef w) { Snapshot(); Level.walls.Remove(w); Apply(Level); }
            else if (selected is PropDef p) { Snapshot(); Level.props.Remove(p); if (p.kind == "muneca") Level.mode = GameMode.Meta; Apply(Level); }
            else if (selected != null) Message?.Invoke("El inicio y la meta no se borran: muevelos o coloca otros.");
        }

        public void Resize(float hx, float hy) { Snapshot(); Level.halfX = hx; Level.halfY = hy; ClampInside(Level); Apply(Level); }

        static void ClampInside(LevelDef l)
        {
            float m = 0.6f;
            l.startX = Mathf.Clamp(l.startX, -l.halfX + m, l.halfX - m); l.startY = Mathf.Clamp(l.startY, -l.halfY + m, l.halfY - m);
            l.goalX = Mathf.Clamp(l.goalX, -l.halfX + m, l.halfX - m); l.goalY = Mathf.Clamp(l.goalY, -l.halfY + m, l.halfY - m);
            l.finishY = Mathf.Clamp(l.finishY, -l.halfY + 1, l.halfY - 0.5f);
        }

        // --------------------------------------------------------------- raton
        bool GroundPoint(out Vector2 p)
        {
            p = default;
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0) return false;
            var hit = ray.origin + ray.direction * t;
            p = new Vector2(hit.x, hit.z);
            return true;
        }

        Vector2 Snap(Vector2 p) => new Vector2(Mathf.Round(p.x / grid) * grid, Mathf.Round(p.y / grid) * grid);

        bool Inside(Vector2 p) => Mathf.Abs(p.x) <= Level.halfX + 0.01f && Mathf.Abs(p.y) <= Level.halfY + 0.01f;

        object PickAt(Vector2 p)
        {
            var l = Level;
            if (Vector2.Distance(p, new Vector2(l.startX, l.startY)) < 0.5f) return "inicio";
            if (l.mode == GameMode.Meta && Vector2.Distance(p, new Vector2(l.goalX, l.goalY)) < l.goalR + 0.1f) return "meta";
            for (int i = l.props.Count - 1; i >= 0; i--) if (Vector2.Distance(p, new Vector2(l.props[i].x, l.props[i].y)) < 0.6f * l.props[i].scale) return l.props[i];
            for (int i = l.walls.Count - 1; i >= 0; i--)
            {
                var w = l.walls[i];
                float c = Mathf.Cos(w.angle), s = Mathf.Sin(w.angle), dx = p.x - w.x, dy = p.y - w.y;
                float lx = c * dx + s * dy, ly = -s * dx + c * dy;
                if (Mathf.Abs(lx) <= w.hx + 0.15f && Mathf.Abs(ly) <= w.hy + 0.15f) return w;
            }
            if (l.mode == GameMode.LuzRojaVerde && Mathf.Abs(p.y - l.finishY) < 0.4f) return "lineameta";
            return null;
        }

        Vector2 PosOf(object o)
        {
            var l = Level;
            switch (o)
            {
                case WallDef w: return new Vector2(w.x, w.y);
                case PropDef p: return new Vector2(p.x, p.y);
                case string s when s == "inicio": return new Vector2(l.startX, l.startY);
                case string s when s == "meta": return new Vector2(l.goalX, l.goalY);
                case string s when s == "lineameta": return new Vector2(0, l.finishY);
            }
            return Vector2.zero;
        }

        void MoveTo(object o, Vector2 p)
        {
            var l = Level;
            switch (o)
            {
                case WallDef w: w.x = p.x; w.y = p.y; break;
                case PropDef pr: pr.x = p.x; pr.y = p.y; break;
                case string s when s == "inicio": l.startX = p.x; l.startY = p.y; break;
                case string s when s == "meta": l.goalX = p.x; l.goalY = p.y; break;
                case string s when s == "lineameta": l.finishY = p.y; break;
            }
        }

        void Update()
        {
            if (!active || cam == null || view.level == null) { if (ghost) ghost.gameObject.SetActive(false); return; }
            bool overUi = pointerOverUi != null && pointerOverUi();
            bool hasPoint = GroundPoint(out var raw);
            var p = Snap(raw);
            if (ghost)
            {
                ghost.gameObject.SetActive(hasPoint && !overUi && tool == "colocar" && Inside(p));
                ghost.localPosition = new Vector3(p.x, 0.02f, p.y);
            }
            if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace)) DeleteSelected();
            if (Input.GetKeyDown(KeyCode.Q)) RotateSelected(45); if (Input.GetKeyDown(KeyCode.E)) RotateSelected(-45);
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && Input.GetKeyDown(KeyCode.Z)) Undo(); if (ctrl && Input.GetKeyDown(KeyCode.Y)) Redo();
            if (Input.GetMouseButtonDown(1)) { SetTool("seleccionar"); selected = null; Changed?.Invoke(); }
            if (overUi || !hasPoint) { if (Input.GetMouseButtonUp(0)) dragging = false; return; }

            if (Input.GetMouseButtonDown(0))
            {
                if (tool == "colocar" && selectedItem != null)
                {
                    if (!Inside(p)) { Message?.Invoke("Fuera del area del nivel"); return; }
                    Snapshot();
                    selectedItem.place(Level, p.x, p.y);
                    ClampInside(Level);
                    Apply(Level);
                    selected = PickAt(p);
                }
                else if (tool == "borrar")
                {
                    selected = PickAt(p); DeleteSelected();
                }
                else
                {
                    selected = PickAt(p);
                    if (selected != null) { Snapshot(); dragging = true; dragOffset = PosOf(selected) - p; }
                    Changed?.Invoke();
                }
            }
            if (dragging && Input.GetMouseButton(0) && selected != null)
            {
                var target = Snap(raw + dragOffset);
                if (Inside(target) && target != PosOf(selected)) { MoveTo(selected, target); ClampInside(Level); view.Build(Level, true); }
            }
            if (Input.GetMouseButtonUp(0) && dragging) { dragging = false; Apply(Level); }
        }

        void UpdateGhost()
        {
            if (ghost == null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(g.GetComponent<Collider>());
                g.name = "Cursor"; g.transform.SetParent(view.transform, false);
                g.transform.localScale = new Vector3(0.45f, 0.01f, 0.45f);
                g.GetComponent<Renderer>().sharedMaterial = view.editorGhostMat;
                ghost = g.transform;
            }
        }

        // --------------------------------------------------------------- validacion
        public List<string> Validate()
        {
            var msgs = new List<string>();
            var l = Level;
            var probe = new WorldEnv(CharacterSpec.Get(CharacterKind.Rata), l, 1);
            if (BlockedAt(l, l.startX, l.startY, 0.35f)) msgs.Add("El inicio está dentro o pegado a un muro.");
            if (l.mode == GameMode.Meta && BlockedAt(l, l.goalX, l.goalY, 0.2f)) msgs.Add("La meta está tapada por un muro.");
            if (l.mode == GameMode.LuzRojaVerde && l.finishY <= l.startY + 1f) msgs.Add("La línea de meta debe estar por delante del inicio.");
            if (l.mode == GameMode.LuzRojaVerde && !l.props.Exists(p => p.kind == "muneca")) msgs.Add("Falta la muñeca (sin ella no hay luz roja/verde).");
            if (!PathExists(l)) msgs.Add("No se encuentra un camino libre aproximado entre el inicio y el objetivo (comprobación en cuadrícula, no garantía).");
            return msgs;
        }

        static bool BlockedAt(LevelDef l, float x, float y, float margin)
        {
            foreach (var w in l.walls)
            {
                float c = Mathf.Cos(w.angle), s = Mathf.Sin(w.angle), dx = x - w.x, dy = y - w.y;
                float lx = c * dx + s * dy, ly = -s * dx + c * dy;
                if (Mathf.Abs(lx) <= w.hx + margin && Mathf.Abs(ly) <= w.hy + margin) return true;
            }
            return false;
        }

        static bool PathExists(LevelDef l)
        {
            float cell = 0.25f; int nx = Mathf.CeilToInt(2 * l.halfX / cell), ny = Mathf.CeilToInt(2 * l.halfY / cell);
            var free = new bool[nx, ny]; var seen = new bool[nx, ny];
            for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
            {
                float x = -l.halfX + (i + 0.5f) * cell, y = -l.halfY + (j + 0.5f) * cell;
                free[i, j] = Mathf.Abs(x) < l.halfX - 0.3f && Mathf.Abs(y) < l.halfY - 0.3f && !BlockedAt(l, x, y, 0.3f);
            }
            int si = Mathf.Clamp((int)((l.startX + l.halfX) / cell), 0, nx - 1), sj = Mathf.Clamp((int)((l.startY + l.halfY) / cell), 0, ny - 1);
            var q = new Queue<(int, int)>(); q.Enqueue((si, sj)); seen[si, sj] = true;
            while (q.Count > 0)
            {
                var (i, j) = q.Dequeue();
                float x = -l.halfX + (i + 0.5f) * cell, y = -l.halfY + (j + 0.5f) * cell;
                if (l.mode == GameMode.Meta ? Vector2.Distance(new Vector2(x, y), new Vector2(l.goalX, l.goalY)) < l.goalR : y >= l.finishY) return true;
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int a = i + di, b = j + dj;
                    if (a < 0 || b < 0 || a >= nx || b >= ny || seen[a, b] || !free[a, b]) continue;
                    seen[a, b] = true; q.Enqueue((a, b));
                }
            }
            return false;
        }
    }
}
