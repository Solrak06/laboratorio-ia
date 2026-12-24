// Construye el mundo 3D de un nivel a partir de LevelDef con los modelos de Blender.
using System;
using System.Collections.Generic;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public class LevelView : MonoBehaviour
    {
        public Func<string, GameObject> prefab;   // nombre -> prefab (lo da GameApp)
        public Material tileMat, lineMat, shadowMat, startMat, finishMat, goalGlowMat, editorGhostMat, lavaMat;
        public Transform root, decor;
        public LevelDef level;
        public Color background;
        public event Action<Color> BackgroundChanged;
        Transform doll, dollHead, lightRed, lightGreen, goal, goalFlag, goalGlow;
        float dollAngle, dollTarget;
        Material lavaInst; float lavaShown;   // lava: material propio y tiempo que se esta mostrando
        public readonly List<(Transform t, object def)> pickables = new List<(Transform, object)>();

        public static Vector3 W(double x, double y, float h = 0) => new Vector3((float)x, h, (float)y);

        public void Build(LevelDef l, bool editorMarkers)
        {
            level = l;
            if (root) Destroy(root.gameObject);
            root = new GameObject("Nivel").transform;
            root.SetParent(transform, false);
            pickables.Clear();
            float hx = l.halfX, hy = l.halfY;

            // escenario elegido (laboratorio con plataforma, plano infinito, estudio, cesped): solo decorado
            background = Scenery.Build(string.IsNullOrEmpty(l.scenario) ? "laboratorio" : l.scenario, root, hx, hy, prefab, tileMat, false, 0f, true);
            Floor(hx, hy);

            // muros perimetrales (eje del muro a 0,15 m por fuera del limite fisico)
            float o = 0.15f;
            WallSegment(-hx - o, -hy - o, hx + o, -hy - o, false);
            WallSegment(hx + o, -hy - o, hx + o, hy + o, false);
            WallSegment(hx + o, hy + o, -hx - o, hy + o, false);
            WallSegment(-hx - o, hy + o, -hx - o, -hy - o, false);

            foreach (var wd in l.walls) pickables.Add((wd.style == "roca" ? Scenery.BigRock(root, W(wd.x, wd.y), -wd.angle * Mathf.Rad2Deg, 1f) : WallBox(wd), wd));

            // inicio
            var start = Disc("Inicio", W(l.startX, l.startY, 0.0045f), 0.45f, startMat);
            pickables.Add((start, "inicio"));
            StartPad(start);

            if (l.mode == GameMode.Lava)
            {
                goal = Scenery.ExitPortal(root, W(l.goalX, l.goalY), l.goalR);
                pickables.Add((goal, "meta"));
                Scenery.LavaVent(root, W(l.lavaX, l.lavaY));
                if (lavaMat != null)
                {
                    var lg = new GameObject("Lava"); lg.transform.SetParent(root, false);
                    lg.AddComponent<MeshFilter>().sharedMesh = Scenery.LavaMesh(LavaGrid.For(l), 0.014f);
                    var mr = lg.AddComponent<MeshRenderer>(); lavaInst = new Material(lavaMat); mr.sharedMaterial = lavaInst;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lavaInst.SetFloat("_Front", 0); lavaShown = 0;
                }
                foreach (Transform t in root) if (t.name.StartsWith("Muro")) Scenery.Basalt(t);   // laberinto y borde de basalto
                Scenery.Rubble(root, l);
            }
            else if (l.mode == GameMode.Meta)
            {
                goal = Spawn("Meta", W(l.goalX, l.goalY), 0, Vector3.one * (l.goalR / 0.5f), root).transform;
                goalFlag = FindDeep(goal, "Meta_Bandera");
                goalGlow = FindDeep(goal, "Meta_Brillo");
                pickables.Add((goal, "meta"));
            }
            else
            {
                Stripe("LineaSalida", l.startY + 0.9f, hx, startMat, 0.18f);
                Stripe("LineaMeta", l.finishY, hx, finishMat, 0.35f);
                var arch = Spawn("ArcoMeta", W(0, l.finishY), 0, new Vector3(hx * 2 / 4f, 1, 1), root);
                pickables.Add((arch.transform, "lineameta"));
            }

            foreach (var p in l.props) pickables.Add((Prop(p), p));
            if (Scenery.BgOf(l.scenario) == "laboratorio") BuildDecor(hx, hy);
            BackgroundChanged?.Invoke(background);
        }

        // --------------------------------------------------------------- piezas
        GameObject Spawn(string name, Vector3 pos, float yawDeg, Vector3 scale, Transform parent)
        {
            var pf = prefab(name);
            if (pf == null) { Debug.LogWarning("Falta prefab " + name); return new GameObject(name); }
            var g = Instantiate(pf, parent);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0, yawDeg, 0);
            g.transform.localScale = scale;
            return g;
        }

        static void HideChild(GameObject g, string n) { var t = FindDeep(g.transform, n); if (t) t.gameObject.SetActive(false); }

        public static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r) return r; }
            return null;
        }

        void Floor(float hx, float hy)
        {
            var go = new GameObject("Suelo");
            go.transform.SetParent(root, false);
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            float ex = hx + 0.3f, ey = hy + 0.3f;
            var m = new Mesh { name = "suelo" };
            m.vertices = new[] { new Vector3(-ex, 0.003f, -ey), new Vector3(ex, 0.003f, -ey), new Vector3(ex, 0.003f, ey), new Vector3(-ex, 0.003f, ey) };
            m.uv = new[] { new Vector2(-ex, -ey), new Vector2(ex, -ey), new Vector2(ex, ey), new Vector2(-ex, ey) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals(); m.RecalculateBounds();
            mf.sharedMesh = m; mr.sharedMaterial = Scenery.FloorMat(level.scenario, tileMat);
        }

        Transform Disc(string name, Vector3 pos, float r, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(root, false);
            g.transform.localPosition = pos; g.transform.localScale = new Vector3(2 * r, 0.004f, 2 * r);
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g.transform;
        }

        /// Plataforma de salida (v2): base metalica oscura algo elevada, aro claro y centro turquesa apagado con un leve
        /// brillo (antes era un disco turquesa plano y saturado que competia con el personaje).
        void StartPad(Transform disc)
        {
            Material Tint(Color c, float emit)
            {
                var m = new Material(startMat); m.SetColor("_BaseColor", c);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * emit);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.6f);
                return m;
            }
            disc.GetComponent<Renderer>().sharedMaterial = Tint(new Color(0.20f, 0.22f, 0.26f), 0f);
            disc.localScale = new Vector3(disc.localScale.x, 0.02f, disc.localScale.z);
            void Layer(string n, float r, float y, Color c, float emit)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(g.GetComponent<Collider>());
                g.name = n; g.transform.SetParent(root, false);
                g.transform.position = disc.position + Vector3.up * y; g.transform.localScale = new Vector3(2 * r, 0.004f, 2 * r);
                g.GetComponent<Renderer>().sharedMaterial = Tint(c, emit);
            }
            Layer("Inicio_Aro", 0.4f, 0.024f, new Color(0.92f, 0.94f, 0.96f), 0.05f);
            Layer("Inicio_Centro", 0.355f, 0.027f, new Color(0.22f, 0.62f, 0.62f), 0.35f);
        }

        void Stripe(string name, float y, float hx, Material mat, float width)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(root, false);
            g.transform.localPosition = new Vector3(0, 0.008f, y); g.transform.localScale = new Vector3(2 * hx, 0.01f, width);
            g.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// Muro del borde con tapas redondeadas (piezas de Blender).
        void WallSegment(float x0, float y0, float x1, float y1, bool strip)
        {
            float dx = x1 - x0, dy = y1 - y0, len = Mathf.Sqrt(dx * dx + dy * dy);
            float yaw = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;   // el tramo se extruye en +Z local
            var mid = W((x0 + x1) / 2, (y0 + y1) / 2);
            Spawn("Muro_Tramo", mid, yaw, new Vector3(1, 1, len), root);
            if (strip) Spawn("Muro_Franja", mid, yaw, new Vector3(1, 1, len), root);
            Spawn("Muro_Tapa", W(x1, y1), yaw, Vector3.one, root);
            Spawn("Muro_Tapa", W(x0, y0), yaw + 180, Vector3.one, root);
        }

        /// Muro u obstaculo del nivel: caja (hx a lo largo del eje girado 'angle'), igual que en la simulacion.
        public Transform WallBox(WallDef wd)
        {
            var holder = new GameObject("Muro").transform;
            holder.SetParent(root, false);
            holder.localPosition = W(wd.x, wd.y);
            // en la simulacion la caja mide 2hx en su eje local X (girado 'angle' antihorario en x-y)
            holder.localRotation = Quaternion.Euler(0, -wd.angle * Mathf.Rad2Deg, 0);
            bool longX = wd.hx >= wd.hy;
            float len = 2 * Mathf.Max(wd.hx, wd.hy), thick = 2 * Mathf.Min(wd.hx, wd.hy);
            float yawLocal = longX ? 90 : 0;
            var inner = new GameObject("piezas").transform; inner.SetParent(holder, false);
            inner.localRotation = Quaternion.Euler(0, yawLocal, 0);
            float sx = thick / 0.30f;
            float core = Mathf.Max(0.01f, len - thick);
            AddPiece("Muro_Tramo", inner, Vector3.zero, 0, new Vector3(sx, 1, core));
            AddPiece("Muro_Franja", inner, Vector3.zero, 0, new Vector3(sx, 1, core));
            AddPiece("Muro_Tapa", inner, new Vector3(0, 0, core / 2), 0, new Vector3(sx, 1, sx));
            AddPiece("Muro_Tapa", inner, new Vector3(0, 0, -core / 2), 180, new Vector3(sx, 1, sx));
            return holder;
        }

        void AddPiece(string name, Transform parent, Vector3 pos, float yaw, Vector3 scale) => Spawn(name, pos, yaw, scale, parent);

        public Transform Prop(PropDef p)
        {
            string pf = p.kind switch
            {
                "muneca" => "Muneca", "semaforo" => "Semaforo", "planta" => "Planta_A", "planta2" => "Planta_B",
                "arco" => "Arco", "barra" => "BarraGiratoria", "rampa" => "Rampa", "queso" => "Queso", "jardinera" => "Jardinera",
                _ => null
            };
            if (p.kind == "roca") return Scenery.BigRock(root, W(p.x, p.y), AgentView.Yaw(p.angle), p.scale);
            if (pf == null) return new GameObject(p.kind).transform;
            var g = Spawn(pf, W(p.x, p.y), AgentView.Yaw(p.angle), Vector3.one * p.scale, root);
            if (p.kind == "muneca")
            {
                doll = g.transform; dollHead = FindDeep(doll, "Muneca_Cabeza");
                // semaforo junto a la muneca
                var light = Spawn("Semaforo", W(p.x + 2.2f, p.y), AgentView.Yaw(p.angle), Vector3.one, root);
                lightRed = FindDeep(light.transform, "Semaforo_Roja"); lightGreen = FindDeep(light.transform, "Semaforo_Verde");
            }
            return g.transform;
        }

        void BuildDecor(float hx, float hy)
        {
            // decoracion discreta fuera de la zona de juego (no interviene en la simulacion)
            decor = new GameObject("Decoracion").transform; decor.SetParent(root, false);
            Spawn("Jardinera", W(-hx - 2.6f, 0), 90, Vector3.one, decor).transform.localPosition += Vector3.down * 1.25f;
            Spawn("Jardinera", W(0, hy + 2.6f), 0, Vector3.one, decor).transform.localPosition += Vector3.down * 1.25f;
            Spawn("Planta_B", W(hx + 2.4f, hy + 2.2f), 0, Vector3.one, decor).transform.localPosition += Vector3.down * 1.25f;
            Spawn("Planta_A", W(-hx - 2.3f, hy + 2.3f), 0, Vector3.one, decor).transform.localPosition += Vector3.down * 1.25f;
            Spawn("Planta_A", W(hx + 2.4f, -hy - 2.0f), 0, Vector3.one, decor).transform.localPosition += Vector3.down * 1.25f;
            Spawn("Arco", W(-hx - 1.9f, -hy + 1.5f), 0, Vector3.one, decor).transform.localPosition += Vector3.down * 1.25f;
        }

        // --------------------------------------------------------------- animaciones del escenario
        public void Tick(float dt, WorldEnv referenceEnv)
        {
            if (goalFlag) goalFlag.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 3f) * 12f, 0);
            if (goalGlow) goalGlow.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.time * 4f));
            if (lavaInst != null && referenceEnv != null && level.mode == GameMode.Lava)
            {
                // avanza suave entre decisiones (0,1 s) y vuelve a cero al empezar otro intento
                float target = (float)referenceEnv.simTime;
                if (target < lavaShown - 0.3f) lavaShown = target;
                else lavaShown = Mathf.Min(lavaShown + dt, target + 0.1f);
                lavaShown = Mathf.Max(lavaShown, target);
                lavaInst.SetFloat("_Front", (float)referenceEnv.LavaFront(lavaShown));
            }
            if (doll && referenceEnv != null && level.mode == GameMode.LuzRojaVerde)
            {
                bool red = referenceEnv.lightRed;
                dollTarget = red ? 0f : 180f;   // en verde mira a la pared; en roja se gira hacia los jugadores
                dollAngle = Mathf.MoveTowardsAngle(dollAngle, dollTarget, dt * 600f);
                if (dollHead) dollHead.localRotation = Quaternion.Euler(0, dollAngle, 0);
                if (lightRed) lightRed.localScale = Vector3.one * (red ? 1.15f : 0.8f);
                if (lightGreen) lightGreen.localScale = Vector3.one * (red ? 0.8f : 1.15f);
                SetEmission(lightRed, red); SetEmission(lightGreen, !red);
            }
        }

        static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        static void SetEmission(Transform t, bool on)
        {
            if (!t) return;
            var r = t.GetComponent<Renderer>(); if (!r) return;
            r.GetPropertyBlock(mpb);
            var c = r.sharedMaterial.GetColor("_BaseColor");
            mpb.SetColor("_BaseColor", on ? c : c * 0.35f);
            mpb.SetColor("_EmissionColor", on ? c * 2.2f : Color.black);
            r.SetPropertyBlock(mpb);
        }
    }
}
