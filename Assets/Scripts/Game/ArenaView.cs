// Vista 3D de la arena multiagente (sumo, futbol, pilla-pilla...). Las posiciones SIEMPRE vienen de la
// simulacion (en vivo o de una repeticion grabada); aqui solo se interpola y se anima.
using System;
using System.Collections.Generic;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    /// Lo necesario para dibujar una arena (sale de ArenaConfig o de ArenaReplay).
    public class ArenaLayout
    {
        public ArenaMode mode; public float ringRadius = 3, halfX = 6, halfY = 4, goalHalfWidth = 1.2f, raceLength = 18;
        public string[] kinds = new string[0]; public int[] teams = new int[0]; public string[] controllers = new string[0];
        public float[] boxes = new float[0]; public float exitX, exitY, exitR, prepTime = 3f;
        public static ArenaLayout From(ArenaConfig c) => new ArenaLayout { mode = c.mode, ringRadius = c.ringRadius, halfX = c.halfX, halfY = c.halfY, goalHalfWidth = c.goalHalfWidth, raceLength = c.raceLength, kinds = (string[])c.kinds.Clone(), teams = (int[])c.teams.Clone(), controllers = (string[])c.controllers.Clone(),
            boxes = c.boxes != null ? (float[])c.boxes.Clone() : new float[0], exitX = c.exitX, exitY = c.exitY, exitR = c.exitR, prepTime = c.prepTime };
        public static ArenaLayout From(ArenaReplay r) => new ArenaLayout { mode = r.arenaMode, ringRadius = r.ringRadius, halfX = r.halfX, halfY = r.halfY, goalHalfWidth = r.goalHalfWidth, kinds = (string[])r.kinds.Clone(), teams = (int[])r.teams.Clone(), controllers = (string[])r.controllers.Clone(),
            boxes = r.boxes ?? new float[0], exitX = r.exitX, exitY = r.exitY, exitR = r.exitR };
        public bool IsSumo => mode == ArenaMode.Sumo || mode == ArenaMode.SumoGrupal;
    }

    public class ArenaView : MonoBehaviour
    {
        public Func<string, GameObject> prefab;
        public Material tileMat, lineMat, shadowMat, startMat, finishMat;
        public Transform root;
        public ArenaLayout layout;
        public readonly List<ArenaActor> actors = new List<ArenaActor>();
        public Transform ball;
        readonly List<Transform> cheeseViews = new List<Transform>();
        public float surfaceY;          // altura de la superficie de juego (el ring esta elevado)
        public const float RingVisualRadius = 4.2f;   // borde fisico de la plataforma del ring (decorado)
        public string scenario = "laboratorio";
        public BrainLook look0;   // aspecto del cerebro guardado (participante 0)

        public void Build(ArenaLayout l, string scenarioId)
        {
            layout = l; scenario = scenarioId;
            Clear();
            root = new GameObject("Arena").transform; root.SetParent(transform, false);
            float ext = l.IsSumo ? RingVisualRadius * l.ringRadius / 3f + 0.6f : Mathf.Max(l.halfX, l.mode == ArenaMode.Carrera ? l.raceLength / 2 : l.halfY) + 0.6f;
            if (l.IsSumo)
            {
                surfaceY = 0.245f;
                Scenery.Build(scenarioId, root, ext, ext, prefab, tileMat, false, 0f, true);
                if (Scenery.Parse(scenarioId).floor != "auto") FloorQuad(ext, ext);
                var pf = prefab("RingSumo");
                if (pf != null)
                {
                    var ring = Instantiate(pf, root);
                    ring.transform.localPosition = new Vector3(0, 0.24f, 0);
                    ring.transform.localScale = Vector3.one * (l.ringRadius / 3f);
                }
            }
            else if (l.mode == ArenaMode.Boxeo)
            {
                // ring de boxeo elevado (la lona queda a 0,42 m)
                surfaceY = 0.42f;
                Scenery.Build(scenarioId, root, 3.6f, 3.6f, prefab, tileMat, false, 0f, true);
                if (Scenery.Parse(scenarioId).floor != "auto") FloorQuad(3.6f, 3.6f);
                var rp = prefab("RingBoxeo");
                if (rp != null) { var ring = Instantiate(rp, root); ring.transform.localPosition = new Vector3(0, surfaceY, 0); ring.transform.localScale = Vector3.one * (l.halfX / 2.6f); }
            }
            else
            {
                surfaceY = 0f;
                float hx = l.halfX, hy = l.mode == ArenaMode.Carrera ? l.raceLength / 2 + 1f : l.halfY;
                Scenery.Build(scenarioId, root, hx, hy, prefab, tileMat, false, 0f, true);
                FloorQuad(hx, hy);
                float o = 0.15f;
                // laterales con hueco: porterias (futbol) y puerta de salida (apocalipsis)
                float gapL = l.mode == ArenaMode.Futbol ? l.goalHalfWidth : 0f, gapR = gapL, gapRy = 0f;
                if (l.mode == ArenaMode.Apocalipsis) { gapR = 0.7f; gapRy = l.exitY; }
                Wall(-hx - o, -hy - o, hx + o, -hy - o); Wall(hx + o, hy + o, -hx - o, hy + o);
                SideWall(hx + o, -hy - o, hy + o, gapR, gapRy);
                SideWall(-hx - o, -hy - o, hy + o, gapL, 0f);
                if (l.mode == ArenaMode.Futbol)
                {
                    // porterias EN la linea de gol, dentro del hueco del lateral: postes, larguero y red detras
                    for (int s = -1; s <= 1; s += 2) Goal(s, hx, l.goalHalfWidth, s < 0 ? startMat : finishMat);
                    Stripe("Centro", new Vector3(0, 0.006f, 0), new Vector3(0.06f, 0.01f, 2 * hy), lineMat);
                    var bpf = prefab("Queso");
                    var bg = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(bg.GetComponent<Collider>()); bg.name = "Pelota"; bg.transform.SetParent(root, false);
                    bg.transform.localScale = Vector3.one * 0.36f;
                    var mr = bg.GetComponent<Renderer>(); var m = new Material(Shader.Find("Laboratorio/Toon") ?? Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", new Color(0.98f, 0.97f, 0.94f));
                    m.SetTexture("_BaseMap", BallTexture()); mr.sharedMaterial = m;
                    // lineas del campo: circulo central y areas
                    Ring("CirculoCentral", Vector3.zero, Mathf.Min(1.1f, hy * 0.35f), 0.05f);
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        float ax = sd * hx, depth = Mathf.Min(1.2f, hx * 0.18f), half = l.goalHalfWidth + 0.6f;
                        Stripe("AreaFrente", new Vector3(ax - sd * depth, 0.006f, 0), new Vector3(0.05f, 0.01f, 2 * half), lineMat);
                        Stripe("AreaLado1", new Vector3(ax - sd * depth / 2, 0.006f, half), new Vector3(depth, 0.01f, 0.05f), lineMat);
                        Stripe("AreaLado2", new Vector3(ax - sd * depth / 2, 0.006f, -half), new Vector3(depth, 0.01f, 0.05f), lineMat);
                    }
                    ball = bg.transform;
                }
                if (l.mode == ArenaMode.Carrera)
                {
                    Stripe("Salida", new Vector3(0, 0.008f, -l.raceLength / 2 + 0.6f), new Vector3(2 * hx, 0.01f, 0.18f), startMat);
                    Stripe("Meta", new Vector3(0, 0.008f, l.raceLength / 2), new Vector3(2 * hx, 0.01f, 0.35f), finishMat);
                    var arch = prefab("ArcoMeta");
                    if (arch) { var a = Instantiate(arch, root); a.transform.localPosition = new Vector3(0, 0, l.raceLength / 2); a.transform.localScale = new Vector3(hx * 2 / 4f, 1, 1); }
                }
            }
            BuildObstacles(l);
            var colors = new[] { new Color(0.94f, 0.48f, 0.13f), new Color(0.17f, 0.70f, 0.66f), new Color(0.55f, 0.4f, 0.85f), new Color(0.95f, 0.75f, 0.2f) };
            for (int i = 0; i < l.kinds.Length; i++)
            {
                var a = ArenaActor.Create(l.kinds[i], prefab, root, shadowMat, this, i == 0 ? look0 : null);
                a.teamColor = colors[l.teams[i] % colors.Length];
                actors.Add(a);
            }
        }

        public void Clear()
        {
            if (root) Destroy(root.gameObject);
            actors.Clear(); cheeseViews.Clear(); ball = null; bullets.Clear(); obstacleViews.Clear();
        }

        readonly List<Transform> bullets = new List<Transform>();
        public readonly List<Transform> obstacleViews = new List<Transform>();

        /// Recoloca la vista de un obstaculo (editor de escenario) sin reconstruir la arena.
        public void PlaceObstacle(int k, float x, float y, float hx, float hy)
        {
            if (k < 0 || k >= obstacleViews.Count || obstacleViews[k] == null) return;
            var g = obstacleViews[k];
            g.localPosition = new Vector3(x, 0, y);
            if (g.name.StartsWith("CocheViejo") && hx > hy) { g.localRotation = Quaternion.Euler(0, 90, 0); g.localScale = new Vector3(2 * hy, 1, 2 * hx); }
            else { g.localRotation = Quaternion.identity; g.localScale = new Vector3(2 * hx, 1, 2 * hy); }
        }

        /// Obstaculos (bloques de corcho, muebles, coches) y puerta de salida.
        void BuildObstacles(ArenaLayout l)
        {
            for (int k = 0; k + 3 < l.boxes.Length; k += 4)
            {
                float x = l.boxes[k], y = l.boxes[k + 1], hx = l.boxes[k + 2], hy = l.boxes[k + 3];
                bool longBox = Mathf.Max(hx, hy) / Mathf.Min(hx, hy) >= 1.6f;
                string pf = l.mode == ArenaMode.Escondite ? "Bloque_Mueble" : l.mode == ArenaMode.Apocalipsis && longBox ? "CocheViejo" : "Bloque_Corcho";
                var p = prefab(pf); if (p == null) { obstacleViews.Add(null); continue; }
                var g = Instantiate(p, root);
                obstacleViews.Add(g.transform);
                g.transform.localPosition = new Vector3(x, 0, y);
                if (pf == "CocheViejo" && hx > hy) { g.transform.localRotation = Quaternion.Euler(0, 90, 0); g.transform.localScale = new Vector3(2 * hy, 1, 2 * hx); }
                else g.transform.localScale = new Vector3(2 * hx, 1, 2 * hy);
            }
            if (l.mode == ArenaMode.Apocalipsis)
            {
                var d = prefab("PuertaSalida");
                if (d != null) { var g = Instantiate(d, root); g.transform.localPosition = new Vector3(l.halfX + 0.05f, 0, l.exitY); g.transform.localRotation = Quaternion.Euler(0, -90, 0); }
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(disc.GetComponent<Collider>()); disc.name = "Salida"; disc.transform.SetParent(root, false);
                disc.transform.localPosition = new Vector3(l.exitX, 0.006f, l.exitY); disc.transform.localScale = new Vector3(2 * l.exitR, 0.004f, 2 * l.exitR);
                disc.GetComponent<Renderer>().sharedMaterial = finishMat;
            }
        }

        Transform Bullet(int k)
        {
            while (bullets.Count <= k)
            {
                var p = prefab("Bala");
                var g = p != null ? Instantiate(p, root) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
                if (p == null) { Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false); g.transform.localScale = Vector3.one * 0.12f; }
                bullets.Add(g.transform);
            }
            return bullets[k];
        }

        /// Cambia el modelo de un participante (p. ej. el rival real en una partida con mezcla de rivales).
        public void SetKind(int i, string kind)
        {
            if (i >= actors.Count || actors[i].kindId == kind) return;
            var old = actors[i];
            var a = ArenaActor.Create(kind, prefab, root, shadowMat, this);
            a.teamColor = old.teamColor;
            actors[i] = a; Destroy(old.gameObject);
            layout.kinds[i] = kind;
        }

        void FloorQuad(float hx, float hy)
        {
            var go = new GameObject("Suelo"); go.transform.SetParent(root, false);
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            float ex = hx + 0.3f, ey = hy + 0.3f;
            var m = new Mesh { name = "suelo" };
            m.vertices = new[] { new Vector3(-ex, 0.003f, -ey), new Vector3(ex, 0.003f, -ey), new Vector3(ex, 0.003f, ey), new Vector3(-ex, 0.003f, ey) };
            m.uv = new[] { new Vector2(-ex, -ey), new Vector2(ex, -ey), new Vector2(ex, ey), new Vector2(-ex, ey) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals(); m.RecalculateBounds();
            mf.sharedMesh = m; mr.sharedMaterial = Scenery.FloorMat(scenario, tileMat);
        }

        static Texture2D ballTex;
        /// Textura de balon de futbol: parches negros (celdas de Voronoi) sobre blanco.
        public static Texture2D BallTexture()
        {
            if (ballTex) return ballTex;
            const int W = 256, Hh = 128; var px = new Color[W * Hh];
            var pts = new List<Vector3>();
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            foreach (var v in new[] { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) }) pts.Add(v.normalized);
            for (int y = 0; y < Hh; y++)
                for (int x = 0; x < W; x++)
                {
                    float lon = (x + 0.5f) / W * Mathf.PI * 2, lat = ((y + 0.5f) / Hh - 0.5f) * Mathf.PI;
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    float best = -2; foreach (var q in pts) best = Mathf.Max(best, Vector3.Dot(d, q));
                    px[y * W + x] = best > 0.93f ? new Color(0.12f, 0.12f, 0.14f) : best > 0.915f ? new Color(0.45f, 0.45f, 0.47f) : Color.white;
                }
            ballTex = new Texture2D(W, Hh, TextureFormat.RGBA32, true) { name = "balon", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            ballTex.SetPixels(px); ballTex.Apply(true);
            return ballTex;
        }

        /// Anillo plano pintado en el suelo.
        void Ring(string name, Vector3 c, float r, float w)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = c + Vector3.up * 0.006f;
            int n = 64; var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= n; i++) { float a = i / (float)n * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(d * (r - w / 2)); v.Add(d * (r + w / 2)); }
            for (int i = 0; i < n; i++) { int k = i * 2; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = lineMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Pared lateral (vertical en x) con un hueco de medio ancho 'gap' centrado en y = gapY.
        void SideWall(float x, float y0, float y1, float gap, float gapY)
        {
            if (gap <= 0f) { Wall(x, y0, x, y1); return; }
            float a = gapY - gap - 0.15f, b = gapY + gap + 0.15f;
            if (a - y0 > 0.2f) Wall(x, y0, x, a);
            if (y1 - b > 0.2f) Wall(x, b, x, y1);
        }

        /// Porteria de futbol: postes y larguero blancos sobre la linea de gol y red (caja translucida) detras.
        void Goal(int side, float hx, float gw, Material lineColor)
        {
            var white = new Material(Shader.Find("Laboratorio/Toon") ?? Shader.Find("Universal Render Pipeline/Lit")); white.SetColor("_BaseColor", new Color(0.97f, 0.97f, 0.95f));
            var net = new Material(Shader.Find("Sprites/Default")); net.color = new Color(1f, 1f, 1f, 0.28f);
            float x = side * hx, depth = 0.55f, h = 0.75f, r = 0.05f;
            GameObject Prim(PrimitiveType t, Vector3 pos, Vector3 scale, Material m)
            {
                var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false); g.transform.localPosition = pos; g.transform.localScale = scale;
                g.GetComponent<Renderer>().sharedMaterial = m; return g;
            }
            for (int k = -1; k <= 1; k += 2) Prim(PrimitiveType.Cylinder, new Vector3(x, h / 2, k * gw), new Vector3(2 * r, h / 2, 2 * r), white);
            Prim(PrimitiveType.Cube, new Vector3(x, h, 0), new Vector3(2 * r, 2 * r, 2 * gw + 2 * r), white);
            // red: techo, fondo y laterales, por detras de la linea
            float xb = x + side * depth / 2;
            Prim(PrimitiveType.Cube, new Vector3(xb, h, 0), new Vector3(depth, 0.01f, 2 * gw), net);
            Prim(PrimitiveType.Cube, new Vector3(x + side * depth, h / 2, 0), new Vector3(0.01f, h, 2 * gw), net);
            for (int k = -1; k <= 1; k += 2) Prim(PrimitiveType.Cube, new Vector3(xb, h / 2, k * gw), new Vector3(depth, h, 0.01f), net);
            Prim(PrimitiveType.Cube, new Vector3(xb, 0.006f, 0), new Vector3(depth, 0.01f, 2 * gw), lineColor);   // suelo de la porteria
            Stripe("LineaGol", new Vector3(x, 0.008f, 0), new Vector3(0.08f, 0.01f, 2 * gw), lineColor);
        }

        GameObject Stripe(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(root, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        void Wall(float x0, float y0, float x1, float y1)
        {
            float dx = x1 - x0, dy = y1 - y0, len = Mathf.Sqrt(dx * dx + dy * dy);
            float yaw = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
            var mid = new Vector3((x0 + x1) / 2, 0, (y0 + y1) / 2);
            Piece("Muro_Tramo", mid, yaw, new Vector3(1, 1, len));
            Piece("Muro_Tapa", new Vector3(x1, 0, y1), yaw, Vector3.one);
            Piece("Muro_Tapa", new Vector3(x0, 0, y0), yaw + 180, Vector3.one);
        }

        void Piece(string n, Vector3 pos, float yaw, Vector3 scale)
        {
            var pf = prefab(n); if (pf == null) return;
            var g = Instantiate(pf, root);
            g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0, yaw, 0); g.transform.localScale = scale;
        }

        /// Dibuja el estado entre dos fotogramas (k = 0..1). simDt = tiempo simulado transcurrido (para las animaciones).
        public void Show(ArenaFrame a, ArenaFrame b, float k, float dt, float simSpeed)
        {
            for (int i = 0; i < actors.Count && i < a.xs.Length; i++)
            {
                float x = Mathf.Lerp(a.xs[i], b.xs[i], k), y = Mathf.Lerp(a.ys[i], b.ys[i], k);
                float h = LerpAngleRad(a.hs[i], b.hs[i], k);
                float v = Mathf.Lerp(a.vs[i], b.vs[i], k);
                // velocidad (para seguir deslizando al salir del ring)
                float dtF = Mathf.Max(1e-3f, b.t - a.t);
                var vel = new Vector2((b.xs[i] - a.xs[i]) / dtF, (b.ys[i] - a.ys[i]) / dtF);
                actors[i].Drive(x, y, h, v, vel, b.outs[i], dt, simSpeed);
            }
            if (ball) ball.localPosition = new Vector3(Mathf.Lerp(a.bx, b.bx, k), 0.18f, Mathf.Lerp(a.by, b.by, k));
            // balas: se interpolan si el numero no cambia entre fotogramas
            int nb = b.px != null ? b.px.Length : 0;
            bool same = a.px != null && a.px.Length == nb;
            for (int q = 0; q < nb; q++)
            {
                var t = Bullet(q); t.gameObject.SetActive(true);
                float x = same ? Mathf.Lerp(a.px[q], b.px[q], k) : b.px[q], y = same ? Mathf.Lerp(a.py[q], b.py[q], k) : b.py[q];
                t.localPosition = new Vector3(x, surfaceY, y);
                if (same && (Mathf.Abs(b.px[q] - a.px[q]) + Mathf.Abs(b.py[q] - a.py[q])) > 1e-4f) t.localRotation = Quaternion.LookRotation(new Vector3(b.px[q] - a.px[q], 0, b.py[q] - a.py[q]));
            }
            for (int q = nb; q < bullets.Count; q++) bullets[q].gameObject.SetActive(false);
            // cercania entre personajes (para que las animaciones no se metan unos en otros), con la posicion dibujada
            for (int i = 0; i < actors.Count; i++)
            {
                var ai = actors[i]; ai.closeness = 0; ai.reach = 0.32f;
                if (ai.state != ArenaActor.State.Activo) continue;
                float ri = ArenaKind.All.TryGetValue(ai.kindId ?? "", out var ki) ? ki.radius : 0.35f;
                var pi = ai.transform.localPosition; var f3 = ai.transform.localRotation * Vector3.forward; var fwd = new Vector2(f3.x, f3.z).normalized;
                for (int j = 0; j < actors.Count; j++)
                {
                    var aj = actors[j];
                    if (j == i || aj.state == ArenaActor.State.Fuera) continue;
                    float rj = ArenaKind.All.TryGetValue(aj.kindId ?? "", out var kj) ? kj.radius : 0.35f;
                    var pj = aj.transform.localPosition; var d = new Vector2(pj.x - pi.x, pj.z - pi.z); float dist = d.magnitude;
                    float front = dist > 1e-4f ? Vector2.Dot(d / dist, fwd) : 1f;
                    if (front < -0.1f) continue;   // solo cuenta quien esta delante o al lado
                    // hueco entre la parte mas adelantada del modelo (hocico, brazos, canon) y el otro
                    float frontExt = ki != null ? ki.ofs + ki.hl : ri;
                    // si el otro tambien mira hacia aqui, cuenta lo que sobresale por delante (brazos de zombi, hocico)
                    var fj3 = aj.transform.localRotation * Vector3.forward; float frontJ = dist > 1e-4f ? Vector2.Dot(-d / dist, new Vector2(fj3.x, fj3.z).normalized) : 0f;
                    float rjEff = Mathf.Max(rj * 0.85f, kj != null ? (kj.ofs + kj.hl) * Mathf.Clamp01(frontJ) : 0f);
                    float gap = dist - Mathf.Max(ri, frontExt * Mathf.Clamp01(front)) - rjEff;
                    ai.closeness = Mathf.Max(ai.closeness, Mathf.Clamp01(1 - gap / 0.45f) * Mathf.Clamp01((front + 0.1f) / 0.4f));
                    ai.reach = Mathf.Min(ai.reach, Mathf.Max(0.04f, dist - rj - ri * 0.75f - 0.12f - (aj.HasGloves ? 0.36f : 0f)));
                }
            }
            for (int i = 0; i < actors.Count; i++)
            {
                if (b.hp != null && i < b.hp.Length) actors[i].SetHp(Mathf.Lerp(a.hp != null ? a.hp[i] : b.hp[i], b.hp[i], k) / 100f);
                if (b.fx != null && i < b.fx.Length) actors[i].ApplyFx(b.fx[i], b.t);
            }
        }

        public void Tick(float dt) { foreach (var a in actors) a.Tick(dt); }

        /// Resultado final: el ganador celebra; los demas reaccionan (empate: se miran; derrota ya animada al salir).
        public void SetOutcome(int winnerTeam)
        {
            for (int i = 0; i < actors.Count; i++)
            {
                var a = actors[i];
                if (a.state != ArenaActor.State.Activo) continue;
                if (winnerTeam == -1) a.SetState(ArenaActor.State.Empate);
                else if (layout.teams[i] == winnerTeam) a.SetState(ArenaActor.State.Gana);
                else a.SetState(ArenaActor.State.Pierde);
            }
        }

        public void ResetActors() { foreach (var a in actors) a.ResetState(); }

        /// Resalta un participante y atenua al resto (gris discreto) o los muestra a todos normales.
        public void Highlight(int index) { for (int i = 0; i < actors.Count; i++) actors[i].SetDim(index >= 0 && i != index); }

        static float LerpAngleRad(float a, float b, float k)
        {
            float d = Mathf.Repeat(b - a + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
            return a + d * k;
        }

        public Vector3 WorldPos(int i) => actors[i].transform.position;
    }

    /// Un participante de la arena con animacion caricaturesca segun su movimiento real.
    public class ArenaActor : MonoBehaviour
    {
        public enum State { Activo, Fuera, Gana, Pierde, Empate }
        public string kindId;
        public State state = State.Activo;
        public Transform model;
        public Color teamColor = Color.white;
        ArenaView view;
        float scale = 1f, headHeight = 0.8f, phase, squash, stateTime, blinkT = 2f;
        float speedNorm, turnNorm, prevHeading;
        Vector2 slideVel; Vector3 fallPos; float fallVy, fallSpin; bool fellOff;
        Transform body, tail, neck, wingL, wingR, eyeL, eyeR, pupilL, pupilR, happyEyes, xEyes, turret, zArmL, zArmR;
        Transform gloveL, gloveR, hpBg, hpFill, cone; float punchT = -1, recoilT = -1; bool punchLeft; byte lastFx; float lastFxT = -1;
        readonly List<Transform> legs = new List<Transform>();
        readonly Dictionary<Transform, (Vector3 p, Quaternion r, Vector3 s)> rest = new Dictionary<Transform, (Vector3, Quaternion, Vector3)>();
        Renderer[] renderers; MaterialPropertyBlock mpb;
        Transform shadow, starsRoot, bubble; float bubbleT, bubbleLife;
        ParticleSystem confetti, puff, dust;
        bool dim;

        public static ArenaActor Create(string kind, Func<string, GameObject> prefab, Transform parent, Material shadowMat, ArenaView view, BrainLook look = null)
        {
            var go = new GameObject("Participante_" + kind);
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<ArenaActor>();
            a.kindId = kind; a.view = view;
            string pfName = kind switch { "cubo" => "Cubo", "perro" => "Perro", "cerdo" => "Cerdo", "ganso" => "Ganso", "rata" => "Rata", "persona" => "Persona", "coche" => "Coche",
                "tanque_jimmy" => "Tanque_Jimmy", "tanque_marron" => "Tanque_Marron", "tanque_gris" => "Tanque_Gris", "tanque_verde" => "Tanque_Verde", "zombi" => "Zombi", "saco" => "Saco", _ => "Cubo" };
            var pf = prefab(pfName) ?? prefab("Cubo");
            a.model = Instantiate(pf, go.transform).transform;
            // Jimmy: cubo de ~0,65 m de lado (el modelo mide 0,56 m)
            a.scale = kind switch { "cubo" => 0.65f / 0.56f, "rata" => 1.3f, _ => 1f };
            a.model.localScale = Vector3.one * a.scale;
            Looks.Apply(a.model, look);
            a.headHeight = kind switch { "cubo" => 0.75f, "cerdo" => 0.85f, "ganso" => 0.95f, "persona" => 1.55f, "rata" => 0.62f, "zombi" => 1.4f, "saco" => 1.25f, _ => kind.StartsWith("tanque") ? 0.55f : 0.75f };
            if (view != null && view.layout != null && view.layout.mode == ArenaMode.Boxeo && kind != "saco") a.AddGloves(prefab);
            if (view != null && view.layout != null && view.layout.mode == ArenaMode.Boxeo) a.AddHpBar();
            if (view != null && view.layout != null && view.layout.mode == ArenaMode.Escondite && kind != "cubo") a.AddVisionCone();
            a.Bind();
            var sh = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(sh.GetComponent<Collider>());
            sh.transform.SetParent(go.transform, false);
            sh.transform.localPosition = new Vector3(0, 0.012f, 0); sh.transform.localRotation = Quaternion.Euler(90, 0, 0);
            float r = (ArenaKind.All.TryGetValue(kind, out var ak) ? ak.radius : 0.35f) * 2.7f;
            sh.transform.localScale = new Vector3(r, r * 1.15f, 1);
            sh.GetComponent<Renderer>().sharedMaterial = shadowMat;
            sh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            a.shadow = sh.transform;
            a.renderers = a.model.GetComponentsInChildren<Renderer>();
            a.mpb = new MaterialPropertyBlock();
            a.confetti = Fx.Confetti(go.transform); a.confetti.transform.localPosition = new Vector3(0, a.headHeight * 0.8f, 0);
            a.puff = Fx.Puff(go.transform); a.puff.transform.localPosition = new Vector3(0, 0.25f, 0);
            a.dust = Fx.Dust(go.transform); a.dust.transform.localPosition = new Vector3(0, 0.03f, -0.18f);
            return a;
        }

        Transform Find(string n) { foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        void Bind()
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("_Pata") || t.name.Contains("_Pierna")) legs.Add(t);
                if (t.name.EndsWith("_Cola")) tail = t;
                if (t.name.EndsWith("_Cuerpo") || t.name == "Coche_Carroceria") body = t;
            }
            neck = Find("Ganso_Cuello"); wingL = Find("Ganso_AlaI"); wingR = Find("Ganso_AlaD");
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("_Torreta")) turret = t;
            zArmL = Find("Zombi_BrazoI"); zArmR = Find("Zombi_BrazoD");
            eyeL = Find("Cubo_OjoI"); eyeR = Find("Cubo_OjoD"); pupilL = Find("Cubo_PupilaI"); pupilR = Find("Cubo_PupilaD");
            happyEyes = Find("Cubo_OjosFeliz"); xEyes = Find("Cubo_OjosX");
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) rest[t] = (t.localPosition, t.localRotation, t.localScale);
            Expression(0);
        }

        Vector3 P(Transform t) => rest.TryGetValue(t, out var v) ? v.p : Vector3.zero;
        Quaternion R(Transform t) => rest.TryGetValue(t, out var v) ? v.r : Quaternion.identity;
        Vector3 S(Transform t) => rest.TryGetValue(t, out var v) ? v.s : Vector3.one;

        void Expression(int e)
        {
            if (happyEyes) happyEyes.gameObject.SetActive(e == 1);
            if (xEyes) xEyes.gameObject.SetActive(e == 2);
            foreach (var t in new[] { eyeL, eyeR, pupilL, pupilR }) if (t) t.gameObject.SetActive(e == 0);
        }

        public void ResetState()
        {
            state = State.Activo; stateTime = 0; fellOff = false; squash = 0;
            Expression(0); Tint(Color.white, 0);
            if (starsRoot) starsRoot.gameObject.SetActive(false);
            if (bubble) bubble.gameObject.SetActive(false);
        }

        public void SetDim(bool on) { dim = on; Tint(Color.white, 0); }

        void Tint(Color c, float amount)
        {
            if (renderers == null) return;
            foreach (var r in renderers)
            {
                if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_BaseColor")) continue;
                r.GetPropertyBlock(mpb);
                var baseC = r.sharedMaterial.GetColor("_BaseColor");
                if (dim) { float g = baseC.grayscale * 0.35f + 0.55f; baseC = new Color(g, g, g * 1.02f); }
                if (amount <= 0 && !dim) mpb.Clear(); else mpb.SetColor("_BaseColor", Color.Lerp(baseC, c, amount));
                r.SetPropertyBlock(mpb);
            }
        }

        /// Estado desde la simulacion. out = ha salido del ring / ha perdido.
        public void Drive(float x, float y, float heading, float v, Vector2 vel, bool isOut, float dt, float simSpeed)
        {
            float sy = view ? view.surfaceY : 0;
            if (state == State.Activo && isOut) { BeginFall(vel); }
            if (state == State.Fuera) return;   // la caida la anima Tick con su propia fisica de caricatura
            var k = ArenaKind.All.TryGetValue(kindId, out var ak) ? ak : null;
            speedNorm = k != null ? v / k.maxSpeed : v / 2f;
            float dh = Mathf.DeltaAngle(prevHeading * Mathf.Rad2Deg, heading * Mathf.Rad2Deg);
            turnNorm = Mathf.Lerp(turnNorm, Mathf.Clamp(dh / Mathf.Max(1e-3f, dt * Mathf.Max(1, simSpeed)) / 200f, -1, 1), 0.3f);
            prevHeading = heading;
            transform.localPosition = new Vector3(x, sy, y);
            transform.localRotation = Quaternion.Euler(0, 90f - heading * Mathf.Rad2Deg, 0);
            slideVel = vel;
            phase += dt * simSpeed * (5f + 12f * Mathf.Abs(speedNorm));
        }

        enum FallStyle { Ring, Explosion, Ko, Found, Zombified }
        FallStyle fallStyle;

        void BeginFall(Vector2 vel)
        {
            var mode = view != null && view.layout != null ? view.layout.mode : ArenaMode.Sumo;
            fallStyle = mode == ArenaMode.Tanques ? FallStyle.Explosion : mode == ArenaMode.Boxeo ? FallStyle.Ko : mode == ArenaMode.Escondite ? FallStyle.Found : mode == ArenaMode.Apocalipsis ? FallStyle.Zombified : FallStyle.Ring;
            if (fallStyle != FallStyle.Ring)
            {
                state = State.Fuera; stateTime = 0; fallPos = transform.localPosition;
                Expression(2);
                if (cone) cone.gameObject.SetActive(false);
                if (fallStyle == FallStyle.Explosion) { puff.transform.localPosition = new Vector3(0, 0.3f, 0); puff.Emit(18); Tint(new Color(0.25f, 0.22f, 0.2f), 0.75f); }
                if (fallStyle == FallStyle.Ko) { ShowEmote("fx_alerta", 0.8f); puff.Emit(6); }
                if (fallStyle == FallStyle.Found) ShowEmote("fx_alerta", 1.4f);
                if (fallStyle == FallStyle.Zombified) { Tint(new Color(0.55f, 0.78f, 0.45f), 0.6f); ShowEmote("fx_duda", 1.4f); }
                return;
            }
            state = State.Fuera; stateTime = 0;
            slideVel = vel.sqrMagnitude < 0.25f ? new Vector2(transform.localPosition.x, transform.localPosition.z).normalized * 0.8f : vel;
            fallPos = transform.localPosition; fallVy = 1.6f; fallSpin = UnityEngine.Random.Range(-1f, 1f) > 0 ? 1 : -1; fellOff = false;
            Expression(2);
            puff.Emit(8);
            ShowEmote("fx_alerta", 0.9f);
        }

        public void SetState(State s)
        {
            if (state == State.Fuera) return;
            state = s; stateTime = 0;
            switch (s)
            {
                case State.Gana: Expression(1); confetti.Emit(60); ShowEmote("fx_feliz", 2f); break;
                case State.Pierde: Expression(2); ShowEmote("fx_duda", 1.6f); break;
                case State.Empate: ShowEmote("fx_duda", 1.8f); break;
            }
        }

        /// Cercania al personaje que tiene delante (0 lejos, 1 tocandose) y alcance libre del guante (m); los pone ArenaView.
        public float closeness, reach = 0.32f;
        public bool HasGloves => gloveL != null;
        /// Inclinacion hacia delante limitada si hay alguien pegado delante (asi el dibujo no se mete en el otro).
        float Lean(float deg) => deg > 0 ? deg * (1 - closeness) : deg;

        public void Tick(float dt)
        {
            TickInner(dt);
            KeepAboveGround();
        }

        /// Ninguna animacion (inclinarse, caer, aplastarse) puede meter el modelo bajo la superficie:
        /// se mide su punto mas bajo y se eleva lo necesario.
        void KeepAboveGround()
        {
            if (renderers == null || renderers.Length == 0) return;
            float minY = float.MaxValue;
            foreach (var r in renderers) if (r && r.enabled && r.gameObject.activeInHierarchy) minY = Mathf.Min(minY, r.bounds.min.y);
            if (minY == float.MaxValue) return;
            float baseY = view ? view.transform.position.y : 0f;
            float ground = baseY + (state == State.Fuera && fellOff ? 0f : (view ? view.surfaceY : 0f)) + 0.015f;   // margen anti-parpadeo
            if (minY < ground) model.position += Vector3.up * (ground - minY);
        }

        void TickInner(float dt)
        {
            stateTime += dt;
            squash = Mathf.Lerp(squash, 0, 1 - Mathf.Exp(-dt * 9f));
            model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity;
            model.localScale = new Vector3(1 + squash * 0.6f * (1 - closeness), 1 - squash, 1 + squash * 0.6f * (1 - closeness)) * scale;
            var em = dust.emission; em.rateOverTime = state == State.Activo && Mathf.Abs(speedNorm) > 0.6f ? 20f * Mathf.Abs(speedNorm) : 0f;
            UpdateBubble(dt); UpdateStars();
            switch (state)
            {
                case State.Fuera: AnimateFall(dt); return;
                case State.Gana:
                {
                    float k = stateTime * 6f;
                    float jump = Mathf.Abs(Mathf.Sin(k)) * 0.5f * Mathf.Exp(-stateTime * 0.6f);
                    model.localPosition = new Vector3(0, jump, 0);
                    model.localRotation = Quaternion.Euler(0, stateTime * 360f * Mathf.Exp(-stateTime * 0.7f), 0);
                    if (wingL) wingL.localRotation = R(wingL) * Quaternion.Euler(0, 0, 50f + 30f * Mathf.Sin(stateTime * 20f));
                    if (wingR) wingR.localRotation = R(wingR) * Quaternion.Euler(0, 0, -50f - 30f * Mathf.Sin(stateTime * 20f));
                    if (tail) tail.localRotation = R(tail) * Quaternion.Euler(0, Mathf.Sin(stateTime * 18f) * 35f, 0);
                    return;
                }
                case State.Pierde:
                    model.localRotation = Quaternion.Euler(-8f, 0, 0);
                    model.localScale = new Vector3(1.06f, 0.9f, 1.06f) * scale;
                    return;
                case State.Empate:
                    model.localRotation = Quaternion.Euler(0, Mathf.Sin(stateTime * 3f) * 20f, 0);
                    return;
            }
            AnimateLocomotion();
        }

        void AnimateLocomotion()
        {
            float sp = Mathf.Abs(speedNorm);
            switch (kindId)
            {
                case "cubo":
                {
                    float hop = sp > 0.05f ? Mathf.Abs(Mathf.Sin(phase * 0.6f)) * 0.1f * sp : 0;
                    model.localPosition += new Vector3(0, hop, 0);
                    model.localRotation = Quaternion.Euler(Lean(12f * speedNorm), 0, -14f * turnNorm * (1 - closeness));
                    if (body) body.localScale = new Vector3(1 + hop * 0.8f, 1 - hop * 1.4f, 1 + hop * 0.8f);
                    Blink();
                    if (pupilL) pupilL.localPosition = P(pupilL) + new Vector3(-0.025f * turnNorm, 0, 0);
                    if (pupilR) pupilR.localPosition = P(pupilR) + new Vector3(-0.025f * turnNorm, 0, 0);
                    break;
                }
                case "ganso":
                {
                    // anadeo: balanceo lateral, cuello adelantado al embestir, alas abiertas a toda velocidad
                    model.localRotation = Quaternion.Euler(Lean(6f * speedNorm), 0, Mathf.Sin(phase * 0.5f) * 9f * Mathf.Max(0.2f, sp) - 8f * turnNorm * (1 - closeness));
                    for (int i = 0; i < legs.Count; i++)
                        legs[i].localRotation = R(legs[i]) * Quaternion.Euler(Mathf.Sin(phase * 0.5f + i * Mathf.PI) * 35f * sp, 0, 0);
                    if (neck) neck.localRotation = R(neck) * Quaternion.Euler(28f * Mathf.Clamp01(sp * 1.3f) + Mathf.Sin(phase * 0.5f) * 6f, 0, 0);
                    float flap = sp > 0.7f ? 35f + 25f * Mathf.Sin(phase * 1.5f) : 4f * Mathf.Sin(phase * 0.3f);
                    if (wingL) wingL.localRotation = R(wingL) * Quaternion.Euler(0, 0, flap);
                    if (wingR) wingR.localRotation = R(wingR) * Quaternion.Euler(0, 0, -flap);
                    break;
                }
                case "perro":
                case "cerdo":
                case "rata":
                {
                    // trote en diagonal (DI con TD, DD con TI) y cola que se mueve
                    float amp = kindId == "cerdo" ? 26f : 34f;
                    for (int i = 0; i < legs.Count; i++)
                    {
                        string n = legs[i].name;
                        bool diagA = n.EndsWith("DI") || n.EndsWith("TD");
                        float ph = phase * 0.55f + (diagA ? 0 : Mathf.PI);
                        legs[i].localRotation = R(legs[i]) * Quaternion.Euler(Mathf.Sin(ph) * amp * Mathf.Clamp01(sp * 1.2f), 0, 0);
                    }
                    float bob = Mathf.Abs(Mathf.Sin(phase * 0.55f)) * (kindId == "cerdo" ? 0.025f : 0.035f) * sp;
                    if (body) body.localPosition = P(body) + new Vector3(0, bob, 0);
                    model.localRotation = Quaternion.Euler(Lean(kindId == "cerdo" ? 4f * speedNorm : 7f * speedNorm), 0, -9f * turnNorm * (1 - closeness));
                    if (tail) tail.localRotation = R(tail) * Quaternion.Euler(0, Mathf.Sin(Time.time * (kindId == "perro" ? 14f : 6f)) * (kindId == "perro" ? 30f : 15f), 0);
                    break;
                }
                case "zombi":
                {
                    // camina arrastrando los pies, con los brazos estirados que se balancean
                    float swing = Mathf.Sin(phase * 0.35f) * 28f * Mathf.Max(0.3f, sp);
                    foreach (var l in legs) l.localRotation = R(l) * Quaternion.Euler(l.name.EndsWith("I") ? swing : -swing, 0, 0);
                    if (zArmL) zArmL.localRotation = R(zArmL) * Quaternion.Euler(Mathf.Sin(phase * 0.35f + 1) * 8f * (1 - closeness) - 60f * closeness, 0, 0);
                    if (zArmR) zArmR.localRotation = R(zArmR) * Quaternion.Euler(-Mathf.Sin(phase * 0.35f + 1) * 8f * (1 - closeness) - 60f * closeness, 0, 0);
                    model.localRotation = Quaternion.Euler(Lean(8f), 0, Mathf.Sin(phase * 0.35f) * 7f);
                    break;
                }
                case "saco":
                    model.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 7f) * 10f * Mathf.Clamp01(hitWobble), 0, Mathf.Cos(Time.time * 6f) * 8f * Mathf.Clamp01(hitWobble));
                    hitWobble = Mathf.Max(0, hitWobble - Time.deltaTime * 1.2f);
                    break;
                case "persona":
                {
                    float swing = Mathf.Sin(phase * 0.5f) * 40f * sp;
                    foreach (var l in legs) l.localRotation = R(l) * Quaternion.Euler(l.name.EndsWith("I") ? swing : -swing, 0, 0);
                    model.localRotation = Quaternion.Euler(Lean(6f * speedNorm), 0, -6f * turnNorm * (1 - closeness));
                    break;
                }
                default:
                    if (kindId.StartsWith("tanque"))
                    {
                        model.localPosition += new Vector3(0, Mathf.Abs(Mathf.Sin(phase * 0.8f)) * 0.012f * sp, 0);
                        model.localRotation = Quaternion.Euler(-3f * speedNorm, 0, 0);
                    }
                    else model.localRotation = Quaternion.Euler(-4f * speedNorm, 0, 6f * turnNorm * sp);
                    break;
            }
            AnimateFx();
        }

        float hitWobble;

        // ------------------------------------------------------------------ guantes, vida, cono de vision y efectos
        public void AddGloves(Func<string, GameObject> prefab)
        {
            var p = prefab("Guante"); if (p == null) return;
            float r = ArenaKind.All.TryGetValue(kindId, out var k) ? k.radius : 0.35f;
            gloveL = Instantiate(p, model).transform; gloveR = Instantiate(p, model).transform;
            float h = kindId == "cubo" ? 0.3f / scale : headHeight * 0.55f;
            gloveL.localPosition = new Vector3(-r * 0.8f / scale, h, r * 0.75f / scale); gloveR.localPosition = new Vector3(r * 0.8f / scale, h, r * 0.75f / scale);
            gloveL.localScale = gloveR.localScale = Vector3.one * 1.1f / scale;
            gloveL.localPosition -= new Vector3(0, 0.36f, 0); gloveR.localPosition -= new Vector3(0, 0.36f, 0);
            rest[gloveL] = (gloveL.localPosition, gloveL.localRotation, gloveL.localScale); rest[gloveR] = (gloveR.localPosition, gloveR.localRotation, gloveR.localScale);
            renderers = model.GetComponentsInChildren<Renderer>();
        }

        public void AddHpBar()
        {
            Transform Quad(string n, Color c, float z)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = n; q.transform.SetParent(transform, false);
                var m = new Material(Shader.Find("Sprites/Default")); m.color = c;
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.sortingOrder = (int)z;
                return q.transform;
            }
            hpBg = Quad("VidaFondo", new Color(0.17f, 0.13f, 0.11f, 0.85f), 0);
            hpFill = Quad("Vida", new Color(0.35f, 0.8f, 0.4f, 1f), 1);
            SetHp(1);
        }

        public void SetHp(float f)
        {
            if (hpBg == null) return;
            f = Mathf.Clamp01(f);
            float w = 0.7f;
            hpBg.position = transform.position + Vector3.up * (headHeight + 0.38f);
            Fx.FaceCamera(hpBg); hpBg.localScale = new Vector3(w + 0.04f, 0.11f, 1);
            hpFill.rotation = hpBg.rotation;
            hpFill.localScale = new Vector3(w * Mathf.Max(0.001f, f), 0.075f, 1);
            hpFill.position = hpBg.position - hpBg.right * (w * (1 - f) / 2) - hpBg.forward * 0.005f;
            hpFill.GetComponent<Renderer>().sharedMaterial.color = Color.Lerp(new Color(0.9f, 0.25f, 0.2f), new Color(0.35f, 0.8f, 0.4f), f);
        }

        public void AddVisionCone()
        {
            var go = new GameObject("ConoVision"); go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 0.03f, 0);
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            int seg = 24; float rad = (float)ArenaEnv.SeeRange * 0.55f, half = (float)ArenaEnv.SeeHalfAngle;
            var verts = new List<Vector3> { Vector3.zero }; var cols = new List<Color> { new Color(1f, 0.85f, 0.3f, 0.45f) }; var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = -half + 2 * half * i / seg;
                verts.Add(new Vector3(Mathf.Sin(a) * rad, 0, Mathf.Cos(a) * rad)); cols.Add(new Color(1f, 0.85f, 0.3f, 0f));
                if (i > 0) tris.AddRange(new[] { 0, i, i + 1 });
            }
            var m = new Mesh(); m.SetVertices(verts); m.SetColors(cols); m.SetTriangles(tris, 0); m.RecalculateBounds();
            mf.sharedMesh = m; mr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cone = go.transform;
        }

        /// Efectos de un fotograma: 1 disparo/golpe, 2 impacto recibido, 4 visto (escondite).
        public void ApplyFx(byte fx, float t)
        {
            if (Mathf.Abs(t - lastFxT) < 1e-5f) return;
            bool rewind = t < lastFxT; lastFxT = t;
            byte rising = rewind ? (byte)0 : (byte)(fx & ~lastFx);
            lastFx = fx;
            if ((rising & 1) != 0)
            {
                if (kindId.StartsWith("tanque")) { recoilT = 0; puff.transform.localPosition = new Vector3(0, 0.36f, 0.55f); puff.Emit(4); }
                else if (gloveL != null) { punchT = 0; punchLeft = !punchLeft; }
            }
            if ((rising & 2) != 0) { hitWobble = 1f; squash = 0.25f; if (!kindId.StartsWith("tanque")) puff.Emit(3); }
            if ((rising & 4) != 0) ShowEmote("fx_alerta", 0.9f);
            if (cone != null && view != null && view.layout != null) cone.gameObject.SetActive(t >= view.layout.prepTime && state == State.Activo);
            if (view != null && view.layout != null && view.layout.mode == ArenaMode.Escondite && kindId != "cubo" && t < view.layout.prepTime && (bubble == null || !bubble.gameObject.activeSelf)) ShowEmote("fx_zzz", 0.9f);
        }

        void AnimateFx()
        {
            float dt = Time.deltaTime;
            // guantes en guardia: si el rival esta pegado se recogen y se abren (no se meten en los suyos)
            if (gloveL && punchT < 0) { gloveL.localPosition = P(gloveL) + new Vector3(-0.1f * closeness, 0.05f * closeness, -0.26f * closeness) / scale; gloveR.localPosition = P(gloveR) + new Vector3(0.1f * closeness, 0.05f * closeness, -0.26f * closeness) / scale; }
            if (punchT >= 0)
            {
                punchT += dt;
                float k = Mathf.Sin(Mathf.Clamp01(punchT / 0.18f) * Mathf.PI);
                var g = punchLeft ? gloveL : gloveR;
                if (g) g.localPosition = P(g) + new Vector3(0, 0.03f, (Mathf.Min(0.32f, reach) * k - 0.2f * closeness * (1 - k)) / scale);
                if (punchT > 0.18f) { punchT = -1; if (gloveL) gloveL.localPosition = P(gloveL); if (gloveR) gloveR.localPosition = P(gloveR); }
            }
            if (recoilT >= 0 && turret)
            {
                recoilT += dt;
                float k = Mathf.Exp(-recoilT * 12f);
                turret.localPosition = P(turret) + new Vector3(0, 0, -0.08f * k);
                if (recoilT > 0.5f) { recoilT = -1; turret.localPosition = P(turret); }
            }
            if (hpBg != null) SetHp(hpFill.localScale.x / 0.7f);
        }

        /// Derrota: resbala hacia fuera, se tambalea y, si pasa el borde de la plataforma, cae dando vueltas
        /// y rebota en el suelo; despues queda aplastado y mareado (estrellas), en gris.
        void AnimateFall(float dt)
        {
            if (fallStyle != FallStyle.Ring) { AnimateDefeat(); return; }
            float sy = view ? view.surfaceY : 0;
            float edge = view && view.layout != null && view.layout.IsSumo ? ArenaView.RingVisualRadius * view.layout.ringRadius / 3f : 1e9f;
            var p = fallPos;
            float r = new Vector2(p.x, p.z).magnitude;
            float decel = fellOff ? 2.5f : 1.6f;
            float sp = slideVel.magnitude;
            if (sp > 0) { float ns = Mathf.Max(0, sp - decel * dt); slideVel *= ns / sp; }
            p.x += slideVel.x * dt; p.z += slideVel.y * dt;
            float ground = sy;
            if (r > edge - 0.1f) { fellOff = true; ground = 0f; }
            if (fellOff || stateTime < 0.35f)
            {
                // salto de susto al principio; si ha salido de la plataforma, caida con gravedad
                fallVy -= 9.8f * dt;
                p.y += fallVy * dt;
                if (p.y < ground)
                {
                    p.y = ground;
                    if (Mathf.Abs(fallVy) > 1.2f) { squash = 0.35f; puff.Emit(6); fallVy = -fallVy * 0.35f; }
                    else fallVy = 0;
                }
            }
            else p.y = Mathf.MoveTowards(p.y, ground, dt);
            fallPos = p;
            transform.localPosition = p;
            float t = stateTime;
            float tumble = fellOff ? Mathf.Min(t * 540f, 450f) : Mathf.Min(t * 300f, 90f);
            model.localRotation = Quaternion.Euler(-tumble * 0.4f, 0, fallSpin * tumble);
            float settle = Mathf.Clamp01((t - 0.9f) * 2f);
            model.localScale = new Vector3(1 + 0.15f * settle + squash * 0.6f, 1 - 0.25f * settle - squash, 1 + 0.15f * settle + squash * 0.6f) * scale;
            if (t > 0.9f && (starsRoot == null || !starsRoot.gameObject.activeSelf)) { ShowStars(); Tint(new Color(0.62f, 0.62f, 0.66f), 0.5f); }
            foreach (var l in legs) l.localRotation = R(l) * Quaternion.Euler(Mathf.Sin(Time.time * 25f) * 40f * Mathf.Clamp01(1.2f - t), 0, 0);
            if (wingL) wingL.localRotation = R(wingL) * Quaternion.Euler(0, 0, 60f + 30f * Mathf.Sin(Time.time * 30f) * Mathf.Clamp01(1.5f - t));
            if (wingR) wingR.localRotation = R(wingR) * Quaternion.Euler(0, 0, -60f - 30f * Mathf.Sin(Time.time * 30f) * Mathf.Clamp01(1.5f - t));
            if (shadow) shadow.position = new Vector3(transform.position.x, (fellOff ? 0f : sy) + 0.012f + (view ? view.transform.position.y : 0), transform.position.z);
        }

        void AnimateDefeat()
        {
            float t = stateTime;
            transform.localPosition = fallPos;
            switch (fallStyle)
            {
                case FallStyle.Explosion:
                {
                    // salta por la explosion, gira y queda chamuscado echando humo
                    float k = Mathf.Clamp01(t / 0.6f);
                    model.localPosition = new Vector3(0, Mathf.Sin(k * Mathf.PI) * 0.6f, 0);
                    model.localRotation = Quaternion.Euler(Mathf.Min(t * 400f, 20f), t < 0.6f ? t * 600f : 360f, Mathf.Min(t * 60f, 12f));
                    if (Mathf.Repeat(t, 0.45f) < Time.deltaTime && t < 4f) { puff.transform.localPosition = new Vector3(0, 0.45f, 0); puff.Emit(1); }
                    break;
                }
                case FallStyle.Ko:
                {
                    // cae de espaldas, rebota y se queda con estrellas
                    float k = Mathf.Clamp01(t / 0.5f);
                    float bounce = t > 0.5f && t < 0.8f ? Mathf.Sin((t - 0.5f) / 0.3f * Mathf.PI) * 0.06f : 0;
                    model.localPosition = new Vector3(0, bounce, -0.15f * k);
                    model.localRotation = Quaternion.Euler(-85f * (1 - (1 - k) * (1 - k)), 0, 0);
                    if (t > 0.7f && (starsRoot == null || !starsRoot.gameObject.activeSelf)) { ShowStars(); Tint(new Color(0.62f, 0.62f, 0.66f), 0.4f); }
                    break;
                }
                case FallStyle.Found:
                {
                    // salto de sorpresa y se queda quieto, pillado
                    float k = Mathf.Clamp01(t / 0.45f);
                    model.localPosition = new Vector3(0, Mathf.Sin(k * Mathf.PI) * 0.4f, 0);
                    model.localScale = new Vector3(1 - 0.1f * Mathf.Sin(k * Mathf.PI), 1 + 0.2f * Mathf.Sin(k * Mathf.PI), 1 - 0.1f * Mathf.Sin(k * Mathf.PI)) * scale;
                    break;
                }
                case FallStyle.Zombified:
                {
                    // tiembla, se pone verde y camina como un zombi en el sitio
                    float sh = t < 0.6f ? Mathf.Sin(t * 60f) * 4f : 0;
                    model.localRotation = Quaternion.Euler(t > 0.6f ? 8f : 0, sh, t > 0.6f ? Mathf.Sin(t * 3f) * 6f : 0);
                    model.localPosition = new Vector3(0, t > 0.6f ? Mathf.Abs(Mathf.Sin(t * 3f)) * 0.03f : 0, 0);
                    if (t > 0.6f && (starsRoot == null || !starsRoot.gameObject.activeSelf)) ShowStars();
                    break;
                }
            }
        }

        void Blink()
        {
            blinkT -= Time.deltaTime;
            float s = blinkT < 0.12f ? 0.15f : 1f;
            if (blinkT < 0) blinkT = UnityEngine.Random.Range(1.5f, 4f);
            if (eyeL) eyeL.localScale = new Vector3(S(eyeL).x, S(eyeL).y * s, S(eyeL).z);
            if (eyeR) eyeR.localScale = new Vector3(S(eyeR).x, S(eyeR).y * s, S(eyeR).z);
        }

        public void ShowEmote(string mat, float life)
        {
            if (Fx.Mat(mat) == null) return;
            if (bubble == null) bubble = Fx.Quad(mat, transform, 0.55f);
            bubble.GetComponent<Renderer>().sharedMaterial = Fx.Mat(mat);
            bubble.gameObject.SetActive(true); bubbleT = 0; bubbleLife = life;
        }

        void UpdateBubble(float dt)
        {
            if (bubble == null || !bubble.gameObject.activeSelf) return;
            bubbleT += dt;
            float s = 0.55f * EaseOutBack(Mathf.Clamp01(bubbleT * 5f)) * Mathf.Clamp01((bubbleLife - bubbleT) * 5f);
            bubble.localScale = Vector3.one * Mathf.Max(0.001f, s);
            bubble.position = transform.position + Vector3.up * (headHeight + 0.4f + 0.05f * Mathf.Sin(bubbleT * 6f));
            Fx.FaceCamera(bubble);
            if (bubbleT >= bubbleLife) bubble.gameObject.SetActive(false);
        }

        void ShowStars()
        {
            if (starsRoot == null)
            {
                starsRoot = new GameObject("Estrellas").transform; starsRoot.SetParent(transform, false);
                for (int i = 0; i < 3; i++) Fx.Quad("fx_estrella", starsRoot, 0.16f);
            }
            starsRoot.gameObject.SetActive(true);
        }

        void UpdateStars()
        {
            if (!starsRoot || !starsRoot.gameObject.activeSelf) return;
            starsRoot.localPosition = new Vector3(0, headHeight * 0.45f, 0);
            for (int i = 0; i < starsRoot.childCount; i++)
            {
                float a = Time.time * 4f + i * 2.094f;
                var st = starsRoot.GetChild(i);
                st.localPosition = new Vector3(Mathf.Cos(a) * 0.3f, 0.08f * Mathf.Sin(a * 2), Mathf.Sin(a) * 0.3f);
                Fx.FaceCamera(st);
            }
        }

        static float EaseOutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2); }
    }
}
