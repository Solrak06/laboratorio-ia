// Escenarios (solo decorado: no cambian la simulacion). Se usan en el laboratorio, la arena, el estudio y las presentaciones.
// Un escenario es un FONDO (cielo, terreno y decorado lejano) mas un SUELO (la zona de juego). Se guarda como
// "fondo" o "fondo+suelo" (asi los guardados antiguos, que solo tenian "fondo", siguen valiendo).
// Todo se genera por codigo: cielos con degradado, texturas de suelo procedurales y decorado con primitivas.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static partial class Scenery
    {
        /// Fondos.
        public static readonly (string id, string name, string desc)[] All =
        {
            ("laboratorio", "Laboratorio", "La sala del laboratorio con la plataforma elevada."),
            ("estudio", "Estudio (ciclorama)", "Fondo curvo liso, sin distracciones: ideal para grabar vídeos."),
            ("plano", "Plano infinito", "El suelo elegido llega hasta el horizonte, sin paredes."),
            ("cesped", "Prado", "Un prado verde con colinas y nubes."),
            ("bosque", "Bosque", "Claro en medio de un bosque de pinos y árboles."),
            ("playa", "Playa", "Arena, palmeras, sombrillas y el mar al fondo."),
            ("desierto", "Desierto", "Dunas, cactus y rocas rojizas."),
            ("nieve", "Montaña nevada", "Pinos nevados, montones de nieve y munecos de nieve."),
            ("ciudad", "Ciudad", "Una plaza rodeada de edificios."),
            ("atardecer", "Atardecer", "Campo dorado con el sol poniendose detrás de las colinas."),
            ("noche", "Noche estrellada", "Cielo con estrellas, luna y farolas."),
            ("espacio", "Luna (espacio)", "Superficie lunar con crateres, planetas y estrellas."),
            ("volcan", "Volcan", "Roca oscura, charcos de lava y volcanes humeantes."),
            ("nubes", "Isla en las nubes", "Una isla flotando sobre un mar de nubes."),
            ("neon", "Neón retro", "Rejilla luminosa y sol de rayas, estilo anos 80."),
            ("submarino", "Fondo del mar", "Arena, algas, corales y burbujas."),
            ("estadio", "Estadio", "Gradas llenas de publico y torres de focos."),
            ("granja", "Granja", "Granero rojo, vallas, balas de paja y un molino."),
            ("castillo", "Castillo", "Patio de armas rodeado de murallas y torres con banderas."),
            ("cerezos", "Jardin de cerezos", "Jardin japonés con cerezos en flor, faroles y una pagoda."),
            ("cueva", "Cueva de cristales", "Una caverna oscura con cristales que brillan."),
            ("selva", "Selva", "Vegetación densa, helechos gigantes y una cascada."),
        };

        /// Suelos de la zona de juego. "auto" = el que mejor pega con el fondo.
        public static readonly (string id, string name)[] Floors =
        {
            ("auto", "Según el fondo"),
            ("laboratorio", "Baldosas del laboratorio"),
            ("blancas", "Baldosas blancas"),
            ("madera", "Tarima de madera"),
            ("ajedrez", "Ajedrez"),
            ("cesped", "Cesped"),
            ("arena", "Arena"),
            ("nieve", "Nieve"),
            ("hielo", "Hielo"),
            ("metal", "Chapa metálica"),
            ("hormigon", "Hormigon"),
            ("piedra", "Adoquines"),
            ("moqueta", "Moqueta roja"),
            ("lava", "Roca volcánica"),
            ("basalto", "Basalto"),
            ("neon", "Rejilla neón"),
            ("piscina", "Gresite de piscina"),
            ("tatami", "Tatami"),
            ("mantel", "Mantel de picnic"),
            ("panel", "Panel futurista"),
            ("hidraulica", "Baldosa hidráulica"),
        };

        /// Escenario visible ahora (para el color de fondo al cambiar de tema).
        public static string Current = "laboratorio";

        public static (string bg, string floor) Parse(string id)
        {
            if (string.IsNullOrEmpty(id)) return ("laboratorio", "auto");
            int k = id.IndexOf('+');
            string bg = k < 0 ? id : id.Substring(0, k), fl = k < 0 ? "auto" : id.Substring(k + 1);
            if (Array.FindIndex(All, s => s.id == bg) < 0) bg = "laboratorio";
            if (Array.FindIndex(Floors, s => s.id == fl) < 0) fl = "auto";
            return (bg, fl);
        }
        public static string Compose(string bg, string floor) => string.IsNullOrEmpty(floor) || floor == "auto" ? bg : bg + "+" + floor;
        public static string BgOf(string id) => Parse(id).bg;

        public static string Name(string id)
        {
            var (b, f) = Parse(id);
            string n = All[Math.Max(0, Array.FindIndex(All, s => s.id == b))].name;
            return f == "auto" ? n : n + " · " + Floors[Array.FindIndex(Floors, s => s.id == f)].name.ToLowerInvariant();
        }

        /// Suelo que se usa con "Segun el fondo".
        public static string DefaultFloor(string bg) => bg switch
        {
            "cesped" => "cesped", "bosque" => "cesped", "nubes" => "cesped", "playa" => "arena", "desierto" => "arena", "submarino" => "arena",
            "nieve" => "nieve", "ciudad" => "hormigon", "atardecer" => "madera", "espacio" => "panel", "volcan" => "basalto", "neon" => "neon", "noche" => "piedra",
            "estadio" => "cesped", "granja" => "cesped", "castillo" => "piedra", "cerezos" => "tatami", "cueva" => "piedra", "selva" => "cesped",
            _ => "laboratorio",
        };

        // ------------------------------------------------------------------ cielos
        struct SkyDef { public Color top, horizon, bottom; public SkyDef(Color t, Color h, Color b) { top = t; horizon = h; bottom = b; } }
        static Color C(float r, float g, float b) => new Color(r, g, b);

        static SkyDef? SkyOf(string bg) => bg switch
        {
            "cesped" => new SkyDef(C(0.36f, 0.62f, 0.95f), C(0.80f, 0.90f, 0.98f), C(0.80f, 0.90f, 0.98f)),
            "bosque" => new SkyDef(C(0.40f, 0.64f, 0.90f), C(0.82f, 0.90f, 0.86f), C(0.82f, 0.90f, 0.86f)),
            "playa" => new SkyDef(C(0.22f, 0.56f, 0.95f), C(0.84f, 0.94f, 1.00f), C(0.84f, 0.94f, 1.00f)),
            "desierto" => new SkyDef(C(0.42f, 0.64f, 0.90f), C(0.98f, 0.88f, 0.72f), C(0.98f, 0.88f, 0.72f)),
            "nieve" => new SkyDef(C(0.56f, 0.70f, 0.88f), C(0.94f, 0.96f, 1.00f), C(0.94f, 0.96f, 1.00f)),
            "ciudad" => new SkyDef(C(0.48f, 0.66f, 0.90f), C(0.96f, 0.88f, 0.82f), C(0.96f, 0.88f, 0.82f)),
            "atardecer" => new SkyDef(C(0.30f, 0.24f, 0.55f), C(1.00f, 0.62f, 0.40f), C(1.00f, 0.62f, 0.40f)),
            "noche" => new SkyDef(C(0.02f, 0.03f, 0.10f), C(0.13f, 0.17f, 0.34f), C(0.13f, 0.17f, 0.34f)),
            "espacio" => new SkyDef(C(0.01f, 0.01f, 0.03f), C(0.07f, 0.05f, 0.16f), C(0.07f, 0.05f, 0.16f)),
            "volcan" => new SkyDef(C(0.10f, 0.05f, 0.06f), C(0.78f, 0.28f, 0.10f), C(0.78f, 0.28f, 0.10f)),
            "nubes" => new SkyDef(C(0.38f, 0.60f, 0.95f), C(0.94f, 0.97f, 1.00f), C(0.70f, 0.82f, 0.98f)),
            "neon" => new SkyDef(C(0.05f, 0.02f, 0.14f), C(0.88f, 0.26f, 0.62f), C(0.88f, 0.26f, 0.62f)),
            "submarino" => new SkyDef(C(0.36f, 0.78f, 0.86f), C(0.20f, 0.52f, 0.58f), C(0.16f, 0.44f, 0.50f)),
            "estadio" => new SkyDef(C(0.12f, 0.16f, 0.36f), C(0.42f, 0.48f, 0.66f), C(0.42f, 0.48f, 0.66f)),
            "granja" => new SkyDef(C(0.40f, 0.66f, 0.96f), C(0.88f, 0.94f, 0.98f), C(0.88f, 0.94f, 0.98f)),
            "castillo" => new SkyDef(C(0.44f, 0.60f, 0.86f), C(0.90f, 0.88f, 0.86f), C(0.90f, 0.88f, 0.86f)),
            "cerezos" => new SkyDef(C(0.58f, 0.70f, 0.92f), C(0.99f, 0.90f, 0.92f), C(0.99f, 0.90f, 0.92f)),
            "cueva" => new SkyDef(C(0.03f, 0.03f, 0.06f), C(0.10f, 0.08f, 0.16f), C(0.05f, 0.04f, 0.08f)),
            "selva" => new SkyDef(C(0.36f, 0.62f, 0.80f), C(0.78f, 0.90f, 0.80f), C(0.78f, 0.90f, 0.80f)),
            _ => null,
        };

        public static Color Background(string id, bool dark)
        {
            string bg = BgOf(id);
            var sky = SkyOf(bg);
            if (sky.HasValue) return sky.Value.horizon;
            return bg switch
            {
                "plano" => dark ? new Color(0.13f, 0.12f, 0.12f) : new Color(0.93f, 0.91f, 0.88f),
                "estudio" => dark ? new Color(0.22f, 0.2f, 0.22f) : new Color(0.96f, 0.93f, 0.88f),
                _ => dark ? new Color32(0x1E, 0x1A, 0x17, 0xFF) : new Color32(0xF3, 0xEC, 0xE1, 0xFF),
            };
        }

        // ------------------------------------------------------------------ materiales y piezas
        static Material Flat(Color c, float smooth = 0.15f)
        {
            var sh = Shader.Find("Laboratorio/Toon") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh);
            m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// Material de la lava animada (Laboratorio/Lava); lo asigna GameApp. Se usa para el lago del volcan.
        public static Material LavaSource;

        static readonly Dictionary<string, Material> colMats = new Dictionary<string, Material>();
        static Material Col(Color c, float glow = 0f)
        {
            string key = ColorUtility.ToHtmlStringRGB(c) + glow.ToString("0.00");
            if (colMats.TryGetValue(key, out var m) && m) return m;
            m = Flat(c, 0.1f);
            if (glow > 0 && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * glow);
            return colMats[key] = m;
        }

        static readonly Dictionary<int, Material> unlitMats = new Dictionary<int, Material>();
        static Material Unlit(int queue)
        {
            if (unlitMats.TryGetValue(queue, out var m) && m) return m;
            return unlitMats[queue] = new Material(Shader.Find("Sprites/Default")) { renderQueue = queue };
        }

        static Transform P(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, float yaw = 0f, float glow = 0f)
        {
            var g = GameObject.CreatePrimitive(t);
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = Col(c, glow);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        static readonly Dictionary<int, Mesh> coneMeshes = new Dictionary<int, Mesh>();
        /// Cono de radio 'r' y altura 'h' con la base en 'pos' (sides = 4: piramide).
        static Transform Cone(Transform parent, Vector3 pos, float r, float h, Color c, float glow = 0f, int sides = 10)
        {
            coneMeshes.TryGetValue(sides, out var mesh);
            if (mesh == null && sides < 16)
            {
                // montanas y picos (pocas caras): facetado, como roca
                var v = new List<Vector3>(); var t = new List<int>();
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i / (float)sides * Mathf.PI * 2, a1 = (i + 1) / (float)sides * Mathf.PI * 2;
                    var p0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var p1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    int b = v.Count; v.Add(p0); v.Add(Vector3.up); v.Add(p1); t.AddRange(new[] { b, b + 1, b + 2 });
                    b = v.Count; v.Add(p0); v.Add(p1); v.Add(Vector3.zero); t.AddRange(new[] { b, b + 1, b + 2 });
                }
                mesh = new Mesh { name = "cono" + sides }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                coneMeshes[sides] = mesh;
            }
            if (mesh == null)
            {
                // cono blando (v2): lateral con normales suaves y borde ondulado (mechones), base cerrada
                var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
                int rim = sides * 2;
                v.Add(Vector3.up); n.Add(Vector3.up);   // vertice 0: punta
                for (int i = 0; i <= rim; i++)
                {
                    float a = i / (float)rim * Mathf.PI * 2, rr = i % 2 == 0 ? 1f : 0.86f;
                    v.Add(new Vector3(Mathf.Cos(a) * rr, i % 2 == 0 ? 0f : 0.05f, Mathf.Sin(a) * rr));
                    n.Add(new Vector3(Mathf.Cos(a), 0.55f, Mathf.Sin(a)).normalized);
                }
                for (int i = 1; i <= rim; i++) t.AddRange(new[] { i, 0, i + 1 });
                int c0 = v.Count; v.Add(new Vector3(0, 0.02f, 0)); n.Add(Vector3.down);
                for (int i = 0; i <= rim; i++) { v.Add(v[1 + i]); n.Add(Vector3.down); }
                for (int i = 0; i < rim; i++) t.AddRange(new[] { c0, c0 + 1 + i, c0 + 2 + i });
                mesh = new Mesh { name = "cono" + sides }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
                coneMeshes[sides] = mesh;
            }
            var g = new GameObject("Cono"); g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = new Vector3(r, h, r);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = Col(c, glow);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return g.transform;
        }

        static void Quad(Transform parent, string name, Vector3 pos, Vector3 euler, Vector2 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.Euler(euler);
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            float ex = size.x / 2, ey = size.y / 2;
            var m = new Mesh { name = name };
            m.vertices = new[] { new Vector3(-ex, 0, -ey), new Vector3(ex, 0, -ey), new Vector3(ex, 0, ey), new Vector3(-ex, 0, ey) };
            // UV en metros del mundo (las texturas de suelo encajan con las de la zona de juego)
            m.uv = new[] { new Vector2(pos.x - ex, pos.z - ey), new Vector2(pos.x + ex, pos.z - ey), new Vector2(pos.x + ex, pos.z + ey), new Vector2(pos.x - ex, pos.z + ey) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals(); m.RecalculateBounds();
            mf.sharedMesh = m; mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Suelo de la zona de juego (algo mas grande que los limites, bajo los muros).
        public static void FloorQuad(Transform parent, float hx, float hy, Material mat)
        {
            var go = new GameObject("Suelo"); go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            float ex = hx + 0.3f, ey = hy + 0.3f;
            var m = new Mesh { name = "suelo" };
            m.vertices = new[] { new Vector3(-ex, 0.003f, -ey), new Vector3(ex, 0.003f, -ey), new Vector3(ex, 0.003f, ey), new Vector3(-ex, 0.003f, ey) };
            m.uv = new[] { new Vector2(-ex, -ey), new Vector2(ex, -ey), new Vector2(ex, ey), new Vector2(-ex, ey) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals(); m.RecalculateBounds();
            mf.sharedMesh = m; mr.sharedMaterial = mat;
        }

        /// Tarima redonda (presentaciones): disco con el suelo elegido y un borde.
        public static void FloorDisc(Transform parent, float r, Material mat)
        {
            var go = new GameObject("Tarima"); go.transform.SetParent(parent, false);
            int n = 64; var v = new List<Vector3> { new Vector3(0, 0.003f, 0) }; var uv = new List<Vector2> { Vector2.zero }; var t = new List<int>();
            for (int i = 0; i <= n; i++) { float a = i / (float)n * Mathf.PI * 2; var p = new Vector3(Mathf.Cos(a) * r, 0.003f, Mathf.Sin(a) * r); v.Add(p); uv.Add(new Vector2(p.x, p.z)); }
            for (int i = 1; i <= n; i++) t.AddRange(new[] { 0, i + 1, i });
            var m = new Mesh { name = "tarima" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(rim.GetComponent<Collider>());
            rim.transform.SetParent(parent, false); rim.transform.localPosition = new Vector3(0, -0.02f, 0); rim.transform.localScale = new Vector3(2 * r + 0.2f, 0.022f, 2 * r + 0.2f);
            rim.GetComponent<Renderer>().sharedMaterial = Col(C(0.95f, 0.93f, 0.88f));
        }

        /// Boveda de cielo con degradado (se dibuja antes que todo lo opaco, como un skybox).
        static void Sky(Transform parent, SkyDef s, float radius = 150f, Vector3? sunDir = null, Color? sunCol = null)
        {
            var go = new GameObject("Cielo"); go.transform.SetParent(parent, false);
            int lat = 64, lon = 128;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i <= lat; i++)
            {
                float e = Mathf.Lerp(-90f, 90f, i / (float)lat) * Mathf.Deg2Rad;
                Color col = e >= 0 ? Color.Lerp(s.horizon, s.top, Mathf.Pow(e / (Mathf.PI / 2), 0.38f)) : Color.Lerp(s.horizon, s.bottom, Mathf.Pow(-e / (Mathf.PI / 2), 0.5f));
                for (int j = 0; j <= lon; j++)
                {
                    float a = j / (float)lon * Mathf.PI * 2;
                    var dir = new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a));
                    var cc = col;
                    // banda de bruma clara junto al horizonte y halo alrededor del sol
                    cc = Color.Lerp(cc, Color.Lerp(s.horizon, Color.white, 0.35f), 0.35f * Mathf.Exp(-Mathf.Abs(e) * 9f));
                    if (sunDir.HasValue && e > -0.1f)
                    {
                        float d = Mathf.Max(0, Vector3.Dot(dir, sunDir.Value.normalized));
                        var sc = Color.Lerp(sunCol ?? Color.white, Color.white, 0.5f);
                        cc += sc * (0.22f * Mathf.Pow(d, 6f) + 0.35f * Mathf.Pow(d, 48f));
                    }
                    v.Add(dir * radius); c.Add(cc);
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = i * (lon + 1) + j, b = a + lon + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh { name = "cielo" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Unlit(1000);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        /// Estrellas: cuadraditos sobre la boveda.
        static void Stars(Transform parent, int count, float minElev, System.Random rnd, float radius = 140f)
        {
            var go = new GameObject("Estrellas"); go.transform.SetParent(parent, false);
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < count; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, e = Mathf.Asin(Mathf.Lerp(Mathf.Sin(minElev * Mathf.Deg2Rad), 1f, (float)rnd.NextDouble()));
                var dir = new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a));
                var center = dir * radius;
                var right = Vector3.Cross(dir, Vector3.up); right = right.sqrMagnitude < 0.0001f ? Vector3.right : right.normalized;
                var up = Vector3.Cross(right, dir);
                float sz = Mathf.Lerp(0.12f, 0.45f, Mathf.Pow((float)rnd.NextDouble(), 3f));
                float b = Mathf.Lerp(0.55f, 1f, (float)rnd.NextDouble());
                var col = new Color(b, b, Mathf.Min(1f, b * 1.08f));
                int k = v.Count;
                v.Add(center + (-right - up) * sz); v.Add(center + (right - up) * sz); v.Add(center + (right + up) * sz); v.Add(center + (-right + up) * sz);
                c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var m = new Mesh { name = "estrellas" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Unlit(1001);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Disco en el cielo (sol, luna) hecho de franjas horizontales; 'stripes' deja huecos en la mitad baja (sol retro).
        static void SkyDisc(Transform parent, float azimuthDeg, float elevDeg, float r, Color top, Color bottom, bool stripes = false, float dist = 135f)
        {
            var go = new GameObject("Astro"); go.transform.SetParent(parent, false);
            float a = azimuthDeg * Mathf.Deg2Rad, e = elevDeg * Mathf.Deg2Rad;
            go.transform.localPosition = new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a)) * dist;
            go.transform.localRotation = Quaternion.LookRotation(go.transform.localPosition.normalized);
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            int n = 56;
            for (int i = 0; i < n; i++)
            {
                float y0 = -r + 2 * r * i / n, y1 = -r + 2 * r * (i + 1) / n;
                if (stripes && y1 < 0.1f * r && (i % 6) >= 6 - Mathf.CeilToInt(Mathf.Lerp(1f, 4f, -y1 / r))) continue;
                float w0 = Mathf.Sqrt(Mathf.Max(0, r * r - y0 * y0)), w1 = Mathf.Sqrt(Mathf.Max(0, r * r - y1 * y1));
                Color c0 = Color.Lerp(bottom, top, (y0 + r) / (2 * r)), c1 = Color.Lerp(bottom, top, (y1 + r) / (2 * r));
                int k = v.Count;
                v.Add(new Vector3(-w0, y0, 0)); v.Add(new Vector3(w0, y0, 0)); v.Add(new Vector3(w1, y1, 0)); v.Add(new Vector3(-w1, y1, 0));
                c.Add(c0); c.Add(c0); c.Add(c1); c.Add(c1);
                t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var m = new Mesh { name = "astro" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Unlit(1002);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Fondo curvo (ciclorama): suelo que sube en curva hasta una pared, sin esquinas visibles.
        static void Cyclorama(Transform parent, Material mat, float y0, float radius)
        {
            var go = new GameObject("Ciclorama");
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>();
            int segA = 64, segP = 24; float bend = 6f, wallH = 30f;
            var verts = new List<Vector3>(); var tris = new List<int>();
            var prof = new List<Vector2> { new Vector2(0, 0), new Vector2(radius, 0) };
            for (int k = 1; k <= segP; k++) { float a = k / (float)segP * Mathf.PI / 2; prof.Add(new Vector2(radius + Mathf.Sin(a) * bend, (1 - Mathf.Cos(a)) * bend)); }
            prof.Add(new Vector2(radius + bend, wallH));
            for (int i = 0; i <= segA; i++)
            {
                float ang = i / (float)segA * Mathf.PI * 2;
                foreach (var p in prof) verts.Add(new Vector3(Mathf.Cos(ang) * p.x, y0 + p.y, Mathf.Sin(ang) * p.x));
            }
            int n = prof.Count;
            for (int i = 0; i < segA; i++)
                for (int k = 0; k < n - 1; k++)
                {
                    int a = i * n + k, b = (i + 1) * n + k;
                    tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            var m = new Mesh { name = "ciclorama", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            mf.sharedMesh = m; mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ decorado
        static float Rf(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        static Vector3 Ring(System.Random r, float rMin, float rMax, float y = 0f)
        {
            float a = Rf(r, 0, Mathf.PI * 2), d = Mathf.Sqrt(Mathf.Lerp(rMin * rMin, rMax * rMax, (float)r.NextDouble()));
            return new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d);
        }
        static Color Vary(Color c, System.Random r, float amt) { float k = 1 + Rf(r, -amt, amt); return new Color(c.r * k, c.g * k, c.b * k); }

        /// Pino (v2): tronco con raices, cinco pisos de copa algo desalineados y una ligera inclinacion; los pisos de abajo
        /// son mas oscuros (sombra del propio arbol) y los de arriba mas claros.
        static void Pine(Transform p, Vector3 pos, float h, System.Random r, bool snow = false, Color? leaf = null)
        {
            var g = Vary(leaf ?? C(0.20f, 0.45f, 0.28f), r, 0.12f);
            var trunk = C(0.42f, 0.28f, 0.19f);
            P(PrimitiveType.Cylinder, p, pos + Vector3.up * h * 0.1f, new Vector3(h * 0.075f, h * 0.1f, h * 0.075f), trunk);
            for (int k = 0; k < 3; k++)   // raices
            {
                float a = k * 120 + Rf(r, 0, 60);
                var rt = P(PrimitiveType.Sphere, p, pos + Quaternion.Euler(0, a, 0) * new Vector3(h * 0.05f, h * 0.008f, 0), new Vector3(h * 0.07f, h * 0.035f, h * 0.035f), trunk * 0.92f);
                rt.localRotation = Quaternion.Euler(0, a, 0);
            }
            float lean = Rf(r, -0.03f, 0.03f), leanZ = Rf(r, -0.03f, 0.03f);
            int tiers = 5;
            for (int t = 0; t < tiers; t++)
            {
                float k = t / (float)(tiers - 1);
                var c0 = pos + new Vector3(lean * h * k, h * (0.13f + 0.15f * t), leanZ * h * k) + new Vector3(Rf(r, -0.02f, 0.02f), 0, Rf(r, -0.02f, 0.02f)) * h;
                Cone(p, c0, h * (0.30f - 0.05f * t), h * (0.36f - 0.02f * t), g * (0.86f + 0.07f * t), 0, 20);
            }
            if (snow) { Cone(p, pos + new Vector3(lean * h, h * 0.8f, leanZ * h), h * 0.09f, h * 0.2f, C(0.96f, 0.97f, 1f)); Cone(p, pos + Vector3.up * h * 0.43f, h * 0.2f, h * 0.06f, C(0.96f, 0.97f, 1f)); }
        }

        /// Arbol de copa redonda (v2): tronco con dos ramas y una copa hecha de 7-9 bultos (mas oscuros abajo).
        static void RoundTree(Transform p, Vector3 pos, float h, System.Random r, Color? leaf = null)
        {
            var g = Vary(leaf ?? C(0.38f, 0.65f, 0.30f), r, 0.12f);
            var trunk = C(0.48f, 0.33f, 0.22f);
            P(PrimitiveType.Cylinder, p, pos + Vector3.up * h * 0.25f, new Vector3(h * 0.085f, h * 0.25f, h * 0.085f), trunk);
            for (int k = 0; k < 2; k++)
            {
                var br = P(PrimitiveType.Cylinder, p, pos + new Vector3((k == 0 ? 1 : -1) * h * 0.08f, h * 0.45f, 0), new Vector3(h * 0.04f, h * 0.12f, h * 0.04f), trunk);
                br.localRotation = Quaternion.Euler(0, Rf(r, 0, 360), (k == 0 ? -1 : 1) * 35);
            }
            Blob(p, pos + Vector3.up * h * 0.7f, Vector3.one * h * 0.6f, g, "copa", r);
            int n = r.Next(7, 10);
            for (int k = 0; k < n; k++)
            {
                float a = k / (float)n * Mathf.PI * 2 + Rf(r, -0.3f, 0.3f), up = Rf(r, -0.12f, 0.2f);
                var off = new Vector3(Mathf.Cos(a) * h * 0.26f, h * (0.62f + up), Mathf.Sin(a) * h * 0.26f);
                float s = h * Rf(r, 0.3f, 0.42f);
                Blob(p, pos + off, Vector3.one * s, g * (0.88f + 0.5f * (up + 0.12f)), "copa", r);
            }
        }

        static void Palm(Transform p, Vector3 pos, float h, System.Random r)
        {
            float yaw = Rf(r, 0, 360), lean = Rf(r, 4, 14);
            var holder = new GameObject("Palmera").transform; holder.SetParent(p, false); holder.localPosition = pos; holder.localRotation = Quaternion.Euler(0, yaw, 0);
            Vector3 cur = Vector3.zero; int seg = 6;
            for (int i = 0; i < seg; i++)
            {
                var dir = Quaternion.Euler(lean * (i + 1) / seg * 1.6f, 0, 0) * Vector3.up;
                var t = P(PrimitiveType.Cylinder, holder, cur + dir * h / seg / 2, new Vector3(0.28f - i * 0.02f, h / seg / 2, 0.28f - i * 0.02f), i % 2 == 0 ? C(0.62f, 0.48f, 0.32f) : C(0.55f, 0.42f, 0.28f));
                t.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                cur += dir * h / seg;
            }
            for (int k = 0; k < 7; k++)
            {
                var leaf = P(PrimitiveType.Sphere, holder, cur, new Vector3(0.45f, 0.08f, 2.2f), Vary(C(0.30f, 0.62f, 0.30f), r, 0.1f));
                leaf.localRotation = Quaternion.Euler(0, k * 360f / 7, 0) * Quaternion.Euler(25, 0, 0);
                leaf.localPosition = cur + leaf.localRotation * new Vector3(0, 0, 1.0f);
            }
            P(PrimitiveType.Sphere, holder, cur + Vector3.down * 0.15f, Vector3.one * 0.35f, C(0.45f, 0.32f, 0.2f));
        }

        /// Saguaro (v2): tronco con costillas, brazos con codo que suben en vertical y, a veces, una flor arriba.
        static void Saguaro(Transform p, Vector3 pos, float h, System.Random r)
        {
            var g = Vary(C(0.34f, 0.60f, 0.36f), r, 0.1f); var dark = g * 0.8f;
            P(PrimitiveType.Capsule, p, pos + Vector3.up * h / 2, new Vector3(0.48f, h / 2, 0.48f), g);
            for (int k = 0; k < 6; k++)   // costillas
            {
                float a = k * Mathf.PI / 3; var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.2f;
                P(PrimitiveType.Capsule, p, pos + o + Vector3.up * h / 2, new Vector3(0.12f, h / 2 * 0.96f, 0.12f), dark);
            }
            int arms = h > 2.6f ? 2 : h > 2f ? 1 : 0; float yaw0 = Rf(r, 0, 360);
            for (int k = 0; k < arms; k++)
            {
                var side = Quaternion.Euler(0, yaw0 + k * 180 + Rf(r, -20, 20), 0) * Vector3.right;
                float y0 = h * Rf(r, 0.35f, 0.55f), up = h * Rf(r, 0.22f, 0.35f);
                var elbow = P(PrimitiveType.Capsule, p, pos + side * 0.38f + Vector3.up * y0, new Vector3(0.28f, 0.28f, 0.28f), g);
                elbow.localRotation = Quaternion.FromToRotation(Vector3.up, side);
                P(PrimitiveType.Capsule, p, pos + side * 0.62f + Vector3.up * (y0 + up / 2), new Vector3(0.3f, up / 2 + 0.1f, 0.3f), g);
            }
            if (r.NextDouble() < 0.35) P(PrimitiveType.Sphere, p, pos + Vector3.up * (h + 0.05f), new Vector3(0.22f, 0.12f, 0.22f), C(0.98f, 0.45f, 0.6f));
        }

        /// Alga (kelp): cadena de hojas aplanadas, cada una hija de la anterior, que se mece con la corriente.
        static void Kelp(Transform p, Vector3 pos, float h, Color c, System.Random r, SceneryAnim sa)
        {
            int segs = Mathf.Clamp((int)(h / 0.55f), 3, 10); float sl = h / segs;
            Transform parent = p; var at = pos; float ph = Rf(r, 0, 6.28f), yaw = Rf(r, 0, 360);
            for (int k = 0; k < segs; k++)
            {
                var j = new GameObject("Alga").transform; j.SetParent(parent, false); j.localPosition = at;
                j.localRotation = k == 0 ? Quaternion.Euler(0, yaw, 0) : Quaternion.identity;
                float w = Mathf.Lerp(0.55f, 0.28f, k / (float)segs);
                P(PrimitiveType.Sphere, j, new Vector3(0, sl * 0.5f, 0), new Vector3(w, sl * 1.2f, 0.07f), Vary(Color.Lerp(c, c * 1.35f, k / (float)segs), r, 0.05f));
                sa.wave.Add((j, j.localRotation, Vector3.forward, Rf(r, 5f, 8f), Rf(r, 0.7f, 1.0f), ph + k * 0.55f));
                parent = j; at = new Vector3(0, sl, 0);
            }
        }

        /// Estrella de mar: cinco brazos aplanados alrededor de un disco.
        static void Starfish(Transform p, Vector3 pos, float s, Color c, System.Random r)
        {
            var g = new GameObject("Estrella").transform; g.SetParent(p, false); g.localPosition = pos; g.localRotation = Quaternion.Euler(0, Rf(r, 0, 360), 0);
            P(PrimitiveType.Sphere, g, new Vector3(0, s * 0.06f, 0), new Vector3(s * 0.4f, s * 0.14f, s * 0.4f), c);
            for (int k = 0; k < 5; k++)
            {
                var arm = P(PrimitiveType.Sphere, g, Quaternion.Euler(0, k * 72, 0) * new Vector3(0, s * 0.05f, s * 0.36f), new Vector3(s * 0.2f, s * 0.1f, s * 0.62f), c);
                arm.localRotation = Quaternion.Euler(0, k * 72, 0);
            }
        }

        /// Concha: abanico de costillas (gajos aplanados) sobre la arena.
        static void Shell(Transform p, Vector3 pos, float s, Color c, System.Random r)
        {
            var g = new GameObject("Concha").transform; g.SetParent(p, false); g.localPosition = pos; g.localRotation = Quaternion.Euler(0, Rf(r, 0, 360), 0);
            for (int k = -2; k <= 2; k++)
            {
                var rib = P(PrimitiveType.Sphere, g, Quaternion.Euler(0, k * 22, 0) * new Vector3(0, s * 0.08f, s * 0.3f), new Vector3(s * 0.22f, s * 0.18f, s * 0.62f), Vary(c, r, 0.06f));
                rib.localRotation = Quaternion.Euler(-8, k * 22, 0);
            }
        }

        /// Haces de luz (rayos de sol bajo el agua o entre arboles): planos alargados semitransparentes.
        static void LightShafts(Transform p, int n, float rMin, float rMax, float top, Color c, System.Random r)
        {
            var mat = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3100 };
            var tex = new Texture2D(16, 64) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 16; x++)
            {
                float u = Mathf.Abs(x / 15f - 0.5f) * 2f, v = y / 63f;
                tex.SetPixel(x, y, new Color(1, 1, 1, (1 - u * u) * Mathf.SmoothStep(0, 1, v) * (0.6f + 0.4f * v)));
            }
            tex.Apply(); mat.mainTexture = tex; mat.color = c;
            for (int i = 0; i < n; i++)
            {
                var q = Ring(r, rMin, rMax); float w = Rf(r, 1.5f, 4f);
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(go.GetComponent<Collider>());
                go.name = "Rayo"; go.transform.SetParent(p, false);
                go.transform.localPosition = q + Vector3.up * top * 0.5f; go.transform.localScale = new Vector3(w, top, 1);
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(q.x, 0, q.z).normalized) * Quaternion.Euler(0, 0, Rf(r, -14, -6));
                var mr = go.GetComponent<Renderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
        }

        /// Roca (v2): un bloque principal y 1-3 piedras pegadas, algo hundidas en el suelo, con tonos algo distintos.
        static void Rock(Transform p, Vector3 pos, float s, System.Random r, Color c)
        {
            var t = Blob(p, pos + Vector3.up * s * 0.12f, new Vector3(s * Rf(r, 0.8f, 1.3f), s * Rf(r, 0.45f, 0.8f), s * Rf(r, 0.8f, 1.3f)), Vary(c, r, 0.1f), "roca", r);
            t.localRotation = Quaternion.Euler(Rf(r, -12, 12), Rf(r, 0, 360), Rf(r, -12, 12));
            int extra = r.Next(1, 4);
            for (int k = 0; k < extra; k++)
            {
                float a = Rf(r, 0, Mathf.PI * 2), d = s * Rf(r, 0.5f, 0.8f), ss = s * Rf(r, 0.25f, 0.45f);
                var q = Blob(p, pos + new Vector3(Mathf.Cos(a) * d, ss * 0.1f, Mathf.Sin(a) * d), new Vector3(ss * Rf(r, 0.9f, 1.3f), ss * Rf(r, 0.5f, 0.8f), ss), Vary(c * 0.93f, r, 0.12f), "roca", r);
                q.localRotation = Quaternion.Euler(Rf(r, -20, 20), Rf(r, 0, 360), Rf(r, -20, 20));
            }
        }

        /// Arbusto (v2): 3-5 bultos de hoja apinados, mas oscuros abajo, y a veces flores o bayas encima.
        internal static void Bush(Transform p, Vector3 pos, float s, Color g, System.Random r)
        {
            int n = r.Next(3, 6);
            for (int k = 0; k < n; k++)
            {
                float a = Rf(r, 0, Mathf.PI * 2), d = s * Rf(r, 0.1f, 0.45f), up = Rf(r, 0, 0.25f);
                Blob(p, pos + new Vector3(Mathf.Cos(a) * d, s * (0.3f + up), Mathf.Sin(a) * d), new Vector3(1, 0.8f, 1) * s * Rf(r, 0.55f, 0.85f), Vary(g * (0.85f + up), r, 0.08f), "arbusto", r);
            }
            if (r.NextDouble() < 0.45)
            {
                var fc = r.NextDouble() < 0.5 ? C(0.95f, 0.35f, 0.4f) : C(1f, 0.95f, 0.85f);
                for (int k = 0; k < 6; k++)
                {
                    float a = Rf(r, 0, Mathf.PI * 2), d = s * Rf(r, 0.2f, 0.5f);
                    P(PrimitiveType.Sphere, p, pos + new Vector3(Mathf.Cos(a) * d, s * Rf(r, 0.55f, 0.85f), Mathf.Sin(a) * d), Vector3.one * s * 0.09f, fc);
                }
            }
        }

        static readonly Dictionary<string, Material> cloudMats = new Dictionary<string, Material>();
        /// Nubes: casi sin sombra tintada y algo de luz propia (blancas y esponjosas, no grises).
        static Material CloudMat(Color c)
        {
            string k = ColorUtility.ToHtmlStringRGB(c);
            if (cloudMats.TryGetValue(k, out var m) && m) return m;
            m = Flat(c, 0.05f);
            if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", new Color(0.86f, 0.89f, 0.97f));
            if (m.HasProperty("_RimStrength")) m.SetFloat("_RimStrength", 0.35f);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 0.42f);
            return cloudMats[k] = m;
        }
        static Transform curClouds;   // las nubes se mueven despacio alrededor del escenario
        static void Cloud(Transform p, Vector3 pos, float s, System.Random r, Color? c = null)
        {
            var col = c ?? C(1f, 1f, 1f);
            var parent = curClouds != null && pos.y > 2f ? curClouds : p;
            int n = r.Next(5, 8);
            for (int i = 0; i < n; i++)
            {
                float k = Rf(r, 1.0f, 1.7f);
                var b = Blob(parent, pos + new Vector3(Rf(r, -1.5f, 1.5f) * s, Rf(r, -0.15f, 0.35f) * s, Rf(r, -0.6f, 0.6f) * s), new Vector3(k, k * 0.72f, k) * s, col, "nube", r);
                b.GetComponent<Renderer>().sharedMaterial = CloudMat(col);
            }
        }

        /// Da la vuelta a las caras de una primitiva (para verla desde dentro, como la boveda de la cueva).
        static void InvertNormals(Transform t)
        {
            var mf = t.GetComponent<MeshFilter>(); var m = UnityEngine.Object.Instantiate(mf.sharedMesh);
            var tris = m.triangles; for (int i = 0; i < tris.Length; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
            m.triangles = tris; var n = m.normals; for (int i = 0; i < n.Length; i++) n[i] = -n[i]; m.normals = n;
            mf.sharedMesh = m;
        }

        static readonly Dictionary<string, Material> groundMats = new Dictionary<string, Material>();
        /// Terreno con la textura de un suelo, teñida al color medio deseado y a otra escala (se ve organico, no plano).
        static Material GroundMat(string floor, Color target, float meters)
        {
            string key = floor + ColorUtility.ToHtmlStringRGB(target) + meters;
            if (groundMats.TryGetValue(key, out var m) && m) return m;
            var src = FloorMat("plano+" + floor, null);
            m = new Material(src);
            var tex = src.GetTexture("_BaseMap") as Texture2D;
            Color avg = new Color(0.6f, 0.6f, 0.6f);
            if (tex != null && tex.isReadable) { var px = tex.GetPixels(0, 0, 32, 32, 3 < tex.mipmapCount ? 3 : 0); float r = 0, g = 0, b = 0; foreach (var c in px) { r += c.r; g += c.g; b += c.b; } avg = new Color(r / px.Length, g / px.Length, b / px.Length); }
            m.SetColor("_BaseColor", new Color(Mathf.Clamp(target.r / Mathf.Max(0.05f, avg.r), 0, 2.5f), Mathf.Clamp(target.g / Mathf.Max(0.05f, avg.g), 0, 2.5f), Mathf.Clamp(target.b / Mathf.Max(0.05f, avg.b), 0, 2.5f)));
            m.SetTextureScale("_BaseMap", new Vector2(1f / meters, 1f / meters));
            Mottle(m, 0.04f, 1f);   // el terreno exterior: manchas mas grandes
            return groundMats[key] = m;
        }

        /// Anillo plano (lago o foso) entre los radios rIn y rOut.
        static void Annulus(Transform root, float y, float rIn, float rOut, Material m, int seg = 72)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2, c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * rIn, y, s * rIn)); v.Add(new Vector3(c * rOut, y, s * rOut));
                uv.Add(new Vector2(c * rIn, s * rIn)); uv.Add(new Vector2(c * rOut, s * rOut));
                if (i < seg) { int b = i * 2; t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
            }
            var mesh = new Mesh { name = "anillo" }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject("Anillo"); g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Ground(Transform root, float y, Material m, float size = 300f) => Quad(root, "Terreno", new Vector3(0, y, 0), Vector3.zero, new Vector2(size, size), m);

        /// Construye el decorado bajo 'parent'. groundY = altura del suelo de alrededor (bajo la plataforma o el ring).
        /// Devuelve el color de fondo recomendado para la camara.
        public static Color Build(string id, Transform parent, float hx, float hy, Func<string, GameObject> prefab, Material tileMat, bool dark, float groundY, bool withPlatform)
        {
            Current = id;
            var (bg, _) = Parse(id);
            var root = new GameObject("Escenario_" + bg).transform;
            root.SetParent(parent, false);
            var rnd = new System.Random(bg.Length * 7919 + bg[0] * 31);
            float R0 = Mathf.Max(hx, hy) + 5f, gy = groundY - 0.002f;
            var anim = new GameObject("Animado").transform; anim.SetParent(root, false);
            var sa = root.gameObject.AddComponent<SceneryAnim>();
            curClouds = new GameObject("Nubes").transform; curClouds.SetParent(anim, false);
            sa.orbit.Add((curClouds, 0.5f));
            var sky = SkyOf(bg);
            if (sky.HasValue)
            {
                // halo del sol en la boveda, en la direccion de la luz del escenario (de noche, un halo frio de luna)
                var md = MoodOf(bg); Vector3? sunDir = md != null ? -(md.SunRotation * Vector3.forward) : (Vector3?)null;
                Sky(root, sky.Value, 150f, sunDir, md != null ? md.sun : Color.white);
            }
            switch (bg)
            {
                case "plano":
                    Ground(root, gy, FloorMat(id, tileMat), 600);
                    break;
                case "estudio":
                    Cyclorama(root, Flat(Background(id, dark), 0.05f), gy, Mathf.Max(hx, hy) + 9f);
                    break;
                case "cesped":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.50f, 0.74f, 0.40f), 5f));
                    for (int i = 0; i < 14; i++) { var q = Ring(rnd, 75, 125, -8f); Blob(root, q, new Vector3(Rf(rnd, 40, 70), Rf(rnd, 18, 30), Rf(rnd, 40, 70)), Vary(C(0.45f, 0.70f, 0.38f), rnd, 0.1f), "colina", rnd); }
                    for (int i = 0; i < 22; i++) RoundTree(root, Ring(rnd, R0 + 6, 55), Rf(rnd, 3, 6), rnd);
                    for (int i = 0; i < 10; i++) Cloud(root, Ring(rnd, 60, 110, Rf(rnd, 25, 45)), Rf(rnd, 3, 6), rnd);
                    break;
                }
                case "bosque":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.36f, 0.58f, 0.30f), 5f));
                    for (int i = 0; i < 150; i++)
                    {
                        var q = Ring(rnd, R0 + 2, 70);
                        if (rnd.NextDouble() < 0.6) Pine(root, q, Rf(rnd, 4, 9), rnd); else RoundTree(root, q, Rf(rnd, 3.5f, 6.5f), rnd);
                    }
                    for (int i = 0; i < 25; i++) Rock(root, Ring(rnd, R0 + 1, 40), Rf(rnd, 0.5f, 1.6f), rnd, C(0.55f, 0.55f, 0.52f));
                    for (int i = 0; i < 6; i++) Cloud(root, Ring(rnd, 60, 110, Rf(rnd, 28, 45)), Rf(rnd, 3, 6), rnd);
                    break;
                }
                case "playa":
                {
                    float shore = R0 + 12f;
                    Quad(root, "Arena", new Vector3(0, gy, (-150 + shore) / 2), Vector3.zero, new Vector2(300, 150 + shore), GroundMat("arena", C(0.95f, 0.87f, 0.68f), 6f));
                    Quad(root, "Espuma", new Vector3(0, gy, shore + 0.75f), Vector3.zero, new Vector2(300, 1.5f), Col(C(0.96f, 0.98f, 1f), 0.2f));
                    var sea = WaterMat(C(0.20f, 0.56f, 0.82f)); sa.scroll.Add((sea, new Vector2(0.012f, 0.02f)));
                    Quad(root, "Mar", new Vector3(0, gy - 0.05f, (shore + 1.5f + 150) / 2), Vector3.zero, new Vector2(300, 150 - shore - 1.5f), sea);
                    for (int i = 0; i < 28; i++) { var q = Ring(rnd, R0 + 2, 50); if (q.z > shore - 3) q.z = -Mathf.Abs(q.z) - 2; Palm(root, q, Rf(rnd, 4, 7), rnd); }
                    Color[] umb = { C(0.92f, 0.32f, 0.30f), C(0.98f, 0.78f, 0.25f), C(0.25f, 0.62f, 0.85f), C(0.35f, 0.75f, 0.55f) };
                    for (int i = 0; i < 9; i++)
                    {
                        var q = Ring(rnd, R0 + 1, 22); if (q.z > shore - 4) q.z = shore - 4 - Rf(rnd, 0, 4);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 1.1f, new Vector3(0.06f, 1.1f, 0.06f), C(0.9f, 0.9f, 0.88f));
                        Cone(root, q + Vector3.up * 1.8f, 1.3f, 0.55f, umb[i % umb.Length]);
                        P(PrimitiveType.Cube, root, q + new Vector3(0.9f, 0.04f, 0.2f), new Vector3(0.8f, 0.04f, 1.7f), umb[(i + 1) % umb.Length], Rf(rnd, 0, 360));
                    }
                    for (int i = 0; i < 8; i++) Cloud(root, Ring(rnd, 60, 110, Rf(rnd, 25, 45)), Rf(rnd, 3, 6), rnd);
                    // orilla mojada (mas oscura), conchas, estrellas de mar, un castillo de arena y una pelota
                    Quad(root, "ArenaMojada", new Vector3(0, gy + 0.005f, shore - 1.2f), Vector3.zero, new Vector2(300, 2.4f), Col(C(0.80f, 0.70f, 0.52f)));
                    Color[] shellC = { C(0.98f, 0.90f, 0.84f), C(0.96f, 0.78f, 0.70f), C(0.92f, 0.86f, 0.72f) };
                    for (int i = 0; i < 40; i++) { var q = Ring(rnd, R0 + 0.8f, R0 + 14, gy); if (q.z > shore - 0.5f) q.z = shore - Rf(rnd, 0.5f, 3f); Shell(root, q, Rf(rnd, 0.18f, 0.32f), shellC[i % 3], rnd); }
                    Color[] starC = { C(0.96f, 0.48f, 0.32f), C(0.98f, 0.68f, 0.30f), C(0.86f, 0.40f, 0.52f) };
                    for (int i = 0; i < 12; i++) { var q = Ring(rnd, R0 + 1, R0 + 12, gy); if (q.z > shore - 0.5f) q.z = shore - Rf(rnd, 0.5f, 2f); Starfish(root, q, Rf(rnd, 0.3f, 0.5f), starC[i % 3], rnd); }
                    {
                        var q = Ring(rnd, R0 + 2.5f, R0 + 5, gy); if (q.z > shore - 3) q.z = -Mathf.Abs(q.z);
                        var sand = C(0.90f, 0.78f, 0.56f);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 0.25f, new Vector3(1.6f, 0.25f, 1.6f), sand);
                        for (int k = 0; k < 4; k++)
                        {
                            var tq = q + Quaternion.Euler(0, k * 90 + 45, 0) * new Vector3(0.62f, 0, 0);
                            P(PrimitiveType.Cylinder, root, tq + Vector3.up * 0.75f, new Vector3(0.38f, 0.25f, 0.38f), sand * 0.97f);
                            Cone(root, tq + Vector3.up * 1f, 0.22f, 0.32f, sand * 0.95f, 0, 8);
                        }
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 0.85f, new Vector3(0.6f, 0.35f, 0.6f), sand);
                        Cone(root, q + Vector3.up * 1.2f, 0.34f, 0.5f, sand * 0.95f, 0, 8);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 1.95f, new Vector3(0.02f, 0.25f, 0.02f), C(0.9f, 0.9f, 0.9f));
                        P(PrimitiveType.Cube, root, q + new Vector3(0.12f, 2.1f, 0), new Vector3(0.22f, 0.13f, 0.01f), C(0.92f, 0.30f, 0.28f));
                        var b = Ring(rnd, R0 + 1.5f, R0 + 4, gy + 0.3f); if (b.z > shore - 2) b.z = -Mathf.Abs(b.z);
                        var ball = P(PrimitiveType.Sphere, root, b, Vector3.one * 0.6f, C(0.98f, 0.98f, 0.96f)); ball.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        foreach (var (col, ang) in new[] { (C(0.92f, 0.30f, 0.28f), 0f), (C(0.25f, 0.55f, 0.90f), 60f), (C(0.98f, 0.80f, 0.25f), 120f) })
                            P(PrimitiveType.Sphere, ball, Vector3.zero, new Vector3(1.01f, 1.01f, 0.36f), col, ang);
                    }
                    break;
                }
                case "desierto":
                {
                    Ground(root, gy, GroundMat("arena", C(0.93f, 0.80f, 0.58f), 7f));
                    for (int i = 0; i < 24; i++) { var q = Ring(rnd, R0 + 18, 120, -Rf(rnd, 4, 10)); Blob(root, q, new Vector3(Rf(rnd, 20, 50), Rf(rnd, 12, 26), Rf(rnd, 14, 30)), Vary(C(0.92f, 0.76f, 0.52f), rnd, 0.06f), "colina", rnd); }
                    for (int i = 0; i < 26; i++) Saguaro(root, Ring(rnd, R0 + 2, 45), Rf(rnd, 1.6f, 3.6f), rnd);
                    // mesetas de roca roja en el horizonte (tres o cuatro capas)
                    for (int i = 0; i < 7; i++)
                    {
                        var q = Ring(rnd, 70, 115, gy); float w = Rf(rnd, 10, 22), hh = Rf(rnd, 6, 14);
                        for (int k = 0; k < 3; k++)
                            P(PrimitiveType.Cylinder, root, q + Vector3.up * (hh * (k + 0.5f) / 3), new Vector3(w * (1 - 0.12f * k), hh / 6, w * 0.8f * (1 - 0.12f * k)), Vary(k % 2 == 0 ? C(0.78f, 0.44f, 0.30f) : C(0.70f, 0.38f, 0.26f), rnd, 0.05f));
                    }
                    for (int i = 0; i < 18; i++) Rock(root, Ring(rnd, R0 + 2, 60), Rf(rnd, 0.8f, 3f), rnd, C(0.72f, 0.42f, 0.30f));
                    break;
                }
                case "nieve":
                {
                    Ground(root, gy, GroundMat("nieve", C(0.93f, 0.95f, 1f), 6f));
                    for (int i = 0; i < 10; i++)
                    {
                        var q = Ring(rnd, 85, 125, -2f); float r = Rf(rnd, 25, 40), h = Rf(rnd, 30, 55);
                        Cone(root, q, r, h, C(0.62f, 0.66f, 0.76f));
                        Cone(root, q + Vector3.up * h * 0.62f, r * 0.385f, h * 0.385f, C(0.97f, 0.98f, 1f));
                    }
                    for (int i = 0; i < 90; i++) Pine(root, Ring(rnd, R0 + 2, 60), Rf(rnd, 4, 8), rnd, true, C(0.20f, 0.40f, 0.32f));
                    for (int i = 0; i < 20; i++) { var q = Ring(rnd, R0 + 1, 40, -0.4f); Blob(root, q, new Vector3(Rf(rnd, 2, 4), Rf(rnd, 1, 1.8f), Rf(rnd, 2, 4)), C(0.97f, 0.98f, 1f), "colina", rnd); }
                    for (int i = 0; i < 3; i++)
                    {
                        var q = Ring(rnd, R0 + 1.5f, R0 + 6);
                        P(PrimitiveType.Sphere, root, q + Vector3.up * 0.45f, Vector3.one * 0.9f, C(0.98f, 0.98f, 1f));
                        P(PrimitiveType.Sphere, root, q + Vector3.up * 1.15f, Vector3.one * 0.65f, C(0.98f, 0.98f, 1f));
                        P(PrimitiveType.Sphere, root, q + Vector3.up * 1.65f, Vector3.one * 0.45f, C(0.98f, 0.98f, 1f));
                        var dir = (-q).normalized;
                        Cone(root, q + Vector3.up * 1.67f + dir * 0.2f, 0.05f, 0.25f, C(0.95f, 0.5f, 0.15f)).localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                    }
                    break;
                }
                case "ciudad":
                {
                    Ground(root, gy, GroundMat("hormigon", C(0.40f, 0.41f, 0.44f), 4f));
                    Color[] fac = { C(0.92f, 0.80f, 0.66f), C(0.80f, 0.62f, 0.55f), C(0.70f, 0.78f, 0.86f), C(0.95f, 0.90f, 0.80f), C(0.66f, 0.72f, 0.66f), C(0.86f, 0.70f, 0.50f) };
                    float inner = R0 + 7f;
                    for (int gx = -8; gx <= 8; gx++)
                        for (int gz = -8; gz <= 8; gz++)
                        {
                            float x = gx * 11f, z = gz * 11f;
                            if (Mathf.Abs(x) < inner && Mathf.Abs(z) < inner) continue;
                            if (x * x + z * z > 95f * 95f) continue;
                            float w = Rf(rnd, 6, 9), d = Rf(rnd, 6, 9), h = Rf(rnd, 7, 34) * (Mathf.Abs(x) + Mathf.Abs(z) > 50 ? 1.3f : 1f);
                            var col = Vary(fac[rnd.Next(fac.Length)], rnd, 0.06f);
                            P(PrimitiveType.Cube, root, new Vector3(x, h / 2, z), new Vector3(w, h, d), col);
                            for (float yy = 3f; yy < h - 1.5f && yy < 22f; yy += 3.2f)
                                P(PrimitiveType.Cube, root, new Vector3(x, yy, z), new Vector3(w + 0.06f, 1.1f, d + 0.06f), C(0.36f, 0.48f, 0.62f));
                            if (rnd.NextDouble() < 0.4) P(PrimitiveType.Cube, root, new Vector3(x + Rf(rnd, -1, 1), h + 0.6f, z), new Vector3(2, 1.2f, 2), col * 0.85f);
                            // (v2) pilastras en las esquinas, pretil en la azotea, planta baja con escaparate y toldo, y deposito
                            foreach (var (cx, cz) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
                                P(PrimitiveType.Cube, root, new Vector3(x + cx * w / 2, h / 2, z + cz * d / 2), new Vector3(0.5f, h, 0.5f), col * 0.88f);
                            P(PrimitiveType.Cube, root, new Vector3(x, h + 0.2f, z), new Vector3(w + 0.3f, 0.4f, d + 0.3f), col * 0.8f);
                            P(PrimitiveType.Cube, root, new Vector3(x, 1.2f, z), new Vector3(w + 0.08f, 2.4f, d + 0.08f), C(0.22f, 0.24f, 0.28f));
                            var toward = new Vector3(-x, 0, -z).normalized; bool alongX = Mathf.Abs(toward.x) > Mathf.Abs(toward.z);
                            var face = new Vector3(x, 0, z) + (alongX ? new Vector3(Mathf.Sign(toward.x) * (w / 2 + 0.5f), 2.6f, 0) : new Vector3(0, 2.6f, Mathf.Sign(toward.z) * (d / 2 + 0.5f)));
                            var awn = P(PrimitiveType.Cube, root, face, alongX ? new Vector3(1.1f, 0.12f, w * 0.8f) : new Vector3(w * 0.8f, 0.12f, 1.1f), fac[((gx * 7 + gz * 3) % fac.Length + fac.Length) % fac.Length] * 0.75f + C(0.2f, 0.05f, 0.05f));
                            awn.localRotation = Quaternion.Euler(alongX ? 0 : Mathf.Sign(toward.z) * 18f, 0, alongX ? -Mathf.Sign(toward.x) * 18f : 0);
                            if (rnd.NextDouble() < 0.25) { P(PrimitiveType.Cylinder, root, new Vector3(x - w * 0.25f, h + 1.8f, z + d * 0.2f), new Vector3(1.4f, 0.9f, 1.4f), C(0.55f, 0.42f, 0.32f)); P(PrimitiveType.Cylinder, root, new Vector3(x - w * 0.25f, h + 0.7f, z + d * 0.2f), new Vector3(0.12f, 0.6f, 0.12f), C(0.3f, 0.3f, 0.32f)); }
                        }
                    // acera de la plaza y farolas
                    Quad(root, "Acera", new Vector3(0, gy + 0.001f, 0), Vector3.zero, new Vector2(2 * inner - 4, 2 * inner - 4), Col(C(0.70f, 0.69f, 0.66f)));
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i / 8f * Mathf.PI * 2; var q = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (R0 + 1.5f);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 1.6f, new Vector3(0.1f, 1.6f, 0.1f), C(0.25f, 0.27f, 0.3f));
                        P(PrimitiveType.Sphere, root, q + Vector3.up * 3.3f, Vector3.one * 0.35f, C(1f, 0.92f, 0.7f), 0, 0.8f);
                    }
                    break;
                }
                case "atardecer":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.78f, 0.66f, 0.38f), 5f));
                    SkyDisc(root, 15, 4, 11, C(1f, 0.92f, 0.55f), C(1f, 0.62f, 0.35f));
                    for (int i = 0; i < 16; i++) { var q = Ring(rnd, 70, 120, -10f); Blob(root, q, new Vector3(Rf(rnd, 40, 70), Rf(rnd, 22, 34), Rf(rnd, 40, 70)), Vary(C(0.52f, 0.36f, 0.48f), rnd, 0.08f), "colina", rnd); }
                    for (int i = 0; i < 26; i++) RoundTree(root, Ring(rnd, R0 + 4, 55), Rf(rnd, 3, 6), rnd, C(0.62f, 0.52f, 0.25f));
                    for (int i = 0; i < 8; i++) Cloud(root, Ring(rnd, 60, 110, Rf(rnd, 18, 35)), Rf(rnd, 3, 6), rnd, C(1f, 0.78f, 0.68f));
                    break;
                }
                case "noche":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.16f, 0.24f, 0.22f), 5f));
                    Stars(root, 900, 6, rnd);
                    SkyDisc(root, 20, 38, 6, C(1f, 0.98f, 0.88f), C(0.95f, 0.92f, 0.82f));
                    for (int i = 0; i < 60; i++) Pine(root, Ring(rnd, R0 + 6, 60), Rf(rnd, 4, 8), rnd, false, C(0.10f, 0.20f, 0.20f));
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i / 8f * Mathf.PI * 2; var q = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (R0 + 1.5f);
                        // farola (v2): base, poste, brazo, pantalla y bombilla, con una luz calida de verdad (charco de luz)
                        var inw = -q.normalized;
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 0.12f, new Vector3(0.24f, 0.12f, 0.24f), C(0.16f, 0.16f, 0.19f));
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 1.5f, new Vector3(0.08f, 1.5f, 0.08f), C(0.2f, 0.2f, 0.24f));
                        var arm = P(PrimitiveType.Cylinder, root, q + Vector3.up * 2.95f + inw * 0.25f, new Vector3(0.05f, 0.27f, 0.05f), C(0.2f, 0.2f, 0.24f)); arm.localRotation = Quaternion.FromToRotation(Vector3.up, inw);
                        var headP = q + Vector3.up * 2.9f + inw * 0.5f;
                        Cone(root, headP + Vector3.up * 0.02f, 0.28f, 0.22f, C(0.18f, 0.2f, 0.24f));
                        P(PrimitiveType.Sphere, root, headP - Vector3.up * 0.04f, Vector3.one * 0.22f, C(1f, 0.86f, 0.55f), 0, 2.2f);
                        var lg = new GameObject("Farola_Luz").AddComponent<Light>(); lg.transform.SetParent(root, false); lg.transform.localPosition = headP - Vector3.up * 0.2f;
                        lg.type = LightType.Point; lg.color = new Color(1f, 0.78f, 0.45f); lg.range = 10f; lg.intensity = 7f; lg.shadows = LightShadows.None;
                    }
                    // cuatro farolas en las esquinas de la zona de juego: la iluminan (antes quedaba a oscuras)
                    for (int k = 0; k < 4; k++)
                    {
                        var q = new Vector3((k % 2 == 0 ? 1 : -1) * (hx + 1.3f), 0, (k < 2 ? 1 : -1) * (hy + 1.3f));
                        var inw = -q.normalized;
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 0.12f, new Vector3(0.24f, 0.12f, 0.24f), C(0.16f, 0.16f, 0.19f));
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 1.7f, new Vector3(0.08f, 1.7f, 0.08f), C(0.2f, 0.2f, 0.24f));
                        var arm = P(PrimitiveType.Cylinder, root, q + Vector3.up * 3.35f + inw * 0.25f, new Vector3(0.05f, 0.27f, 0.05f), C(0.2f, 0.2f, 0.24f)); arm.localRotation = Quaternion.FromToRotation(Vector3.up, inw);
                        var headP = q + Vector3.up * 3.3f + inw * 0.5f;
                        Cone(root, headP + Vector3.up * 0.02f, 0.28f, 0.22f, C(0.18f, 0.2f, 0.24f));
                        P(PrimitiveType.Sphere, root, headP - Vector3.up * 0.04f, Vector3.one * 0.22f, C(1f, 0.86f, 0.55f), 0, 2.2f);
                        var lg = new GameObject("Farola_Luz").AddComponent<Light>(); lg.transform.SetParent(root, false); lg.transform.localPosition = headP - Vector3.up * 0.2f;
                        lg.type = LightType.Point; lg.color = new Color(1f, 0.8f, 0.5f); lg.range = Mathf.Max(hx, hy) * 1.4f + 3f; lg.intensity = 9f; lg.shadows = LightShadows.None;
                    }
                    break;
                }
                case "espacio":
                {
                    // regolito gris con crateres de borde levantado, la Tierra en el horizonte, un modulo de alunizaje y una bandera
                    Ground(root, gy, GroundMat("arena", C(0.56f, 0.56f, 0.58f), 9f));
                    Stars(root, 1600, -10, rnd);
                    for (int i = 0; i < 70; i++)
                    {
                        var q = Ring(rnd, R0 + 1.5f, 85, gy); float s = Rf(rnd, 1.2f, 7f) * (i < 12 ? 1.6f : 1f);
                        var rim = P(PrimitiveType.Sphere, root, q, new Vector3(s * 2.25f, s * 0.22f, s * 2.25f), Vary(C(0.66f, 0.66f, 0.69f), rnd, 0.05f));
                        rim.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * s * 0.105f, new Vector3(s * 1.8f, 0.01f, s * 1.8f), C(0.40f, 0.40f, 0.44f));
                    }
                    for (int i = 0; i < 26; i++) Rock(root, Ring(rnd, R0 + 1, 55), Rf(rnd, 0.4f, 1.8f), rnd, C(0.52f, 0.52f, 0.56f));
                    // lomas lejanas
                    for (int i = 0; i < 18; i++) { var q = Ring(rnd, 75, 125, -Rf(rnd, 3, 7)); Blob(root, q, new Vector3(Rf(rnd, 25, 50), Rf(rnd, 8, 18), Rf(rnd, 15, 30)), Vary(C(0.50f, 0.50f, 0.54f), rnd, 0.06f), "colina", rnd); }
                    // la Tierra (oceano, continentes y nubes) y un planeta con anillo, bajos en el cielo para que salgan en plano
                    foreach (var (pos, sz) in new[] { (new Vector3(30, 22, 125), 26f), (new Vector3(-125, 18, -30), 20f) })
                    {
                        P(PrimitiveType.Sphere, root, pos, Vector3.one * sz, C(0.22f, 0.48f, 0.92f), 0, 0.7f);
                        for (int k = 0; k < 7; k++)
                        {
                            var d = (-pos.normalized + new Vector3(Rf(rnd, -0.7f, 0.7f), Rf(rnd, -0.6f, 0.6f), Rf(rnd, -0.7f, 0.7f))).normalized;   // en la cara que mira al centro
                            P(PrimitiveType.Sphere, root, pos + d * sz * 0.36f, new Vector3(sz * Rf(rnd, 0.25f, 0.45f), sz * Rf(rnd, 0.2f, 0.35f), sz * Rf(rnd, 0.25f, 0.45f)), k < 4 ? C(0.36f, 0.66f, 0.38f) : C(0.98f, 0.98f, 1f), 0, 0.6f);
                        }
                    }
                    var planet = P(PrimitiveType.Sphere, root, new Vector3(110, 30, -60), Vector3.one * 22, C(0.88f, 0.60f, 0.40f), 0, 0.55f);
                    var ring = P(PrimitiveType.Cylinder, root, planet.localPosition, new Vector3(40, 0.15f, 40), C(0.90f, 0.80f, 0.62f), 0, 0.6f); ring.localRotation = Quaternion.Euler(18, 0, 12);
                    // modulo de alunizaje: base dorada, cuatro patas, cabina blanca y antena; al lado, una bandera
                    {
                        var q = Ring(rnd, R0 + 4, R0 + 7, gy); var lm = new GameObject("Modulo").transform; lm.SetParent(root, false); lm.localPosition = q; lm.localRotation = Quaternion.Euler(0, Rf(rnd, 0, 360), 0);
                        P(PrimitiveType.Cube, lm, new Vector3(0, 1.1f, 0), new Vector3(1.6f, 0.8f, 1.6f), C(0.92f, 0.72f, 0.28f), 45).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        P(PrimitiveType.Cylinder, lm, new Vector3(0, 1.9f, 0), new Vector3(1.3f, 0.45f, 1.3f), C(0.88f, 0.88f, 0.90f)).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        P(PrimitiveType.Sphere, lm, new Vector3(0.35f, 2.05f, 0.55f), new Vector3(0.35f, 0.3f, 0.1f), C(0.15f, 0.20f, 0.30f));
                        P(PrimitiveType.Cylinder, lm, new Vector3(0, 2.7f, 0), new Vector3(0.03f, 0.4f, 0.03f), C(0.8f, 0.8f, 0.8f));
                        P(PrimitiveType.Sphere, lm, new Vector3(0, 3.1f, 0), new Vector3(0.4f, 0.12f, 0.4f), C(0.92f, 0.92f, 0.92f));
                        for (int k = 0; k < 4; k++)
                        {
                            var d = Quaternion.Euler(0, k * 90, 0) * Vector3.forward;
                            var leg = P(PrimitiveType.Cylinder, lm, d * 1.05f + Vector3.up * 0.55f, new Vector3(0.07f, 0.65f, 0.07f), C(0.75f, 0.75f, 0.78f));
                            leg.localRotation = Quaternion.FromToRotation(Vector3.up, (Vector3.up * 1.1f - d * 0.6f).normalized);
                            P(PrimitiveType.Cylinder, lm, d * 1.35f + Vector3.up * 0.03f, new Vector3(0.36f, 0.03f, 0.36f), C(0.75f, 0.75f, 0.78f));
                        }
                        var f = q + new Vector3(2.6f, 0, 0.8f);
                        P(PrimitiveType.Cylinder, root, f + Vector3.up * 0.9f, new Vector3(0.03f, 0.9f, 0.03f), C(0.85f, 0.85f, 0.85f));
                        P(PrimitiveType.Cube, root, f + new Vector3(0.36f, 1.55f, 0), new Vector3(0.7f, 0.42f, 0.01f), C(0.95f, 0.55f, 0.20f));
                        P(PrimitiveType.Cube, root, f + new Vector3(0.36f, 1.55f, -0.006f), new Vector3(0.22f, 0.22f, 0.01f), C(0.98f, 0.98f, 0.98f));
                    }
                    break;
                }
                case "volcan":
                {
                    // dentro de un crater: suelo de roca, lago de lava alrededor de la zona de juego, paredes del crater
                    // con coladas encendidas y, al fondo, el cono principal echando humo
                    Ground(root, gy, GroundMat("lava", C(0.22f, 0.17f, 0.16f), 4f));
                    float lagoIn = R0 - 1.5f, lagoOut = R0 + 4.5f;
                    if (LavaSource != null)
                    {
                        // la misma lava animada que avanza por el laberinto, aqui siempre llena
                        var lm = new Material(LavaSource); lm.SetFloat("_Front", 1e7f); lm.SetFloat("_Glow", 0.85f);
                        Annulus(root, gy + 0.01f, lagoIn, lagoOut, lm);
                    }
                    else Annulus(root, gy + 0.01f, lagoIn, lagoOut, Col(C(0.85f, 0.28f, 0.05f), 0.8f));
                    var crust = C(0.14f, 0.10f, 0.10f);
                    for (int i = 0; i < 26; i++) { var q = Ring(rnd, lagoIn + 0.5f, lagoOut - 0.5f); Rock(root, q, Rf(rnd, 0.5f, 1.4f), rnd, crust); }
                    // pared del crater: dos anillos de conos facetados, el de detras mas alto
                    var pared = C(0.24f, 0.17f, 0.15f);
                    for (int i = 0; i < 30; i++)
                    {
                        float a = i / 30f * Mathf.PI * 2 + Rf(rnd, -0.06f, 0.06f), rr = lagoOut + Rf(rnd, 3f, 6f);
                        var q = new Vector3(Mathf.Cos(a) * rr, gy - 0.5f, Mathf.Sin(a) * rr);
                        Cone(root, q, Rf(rnd, 5f, 8f), Rf(rnd, 5f, 9f), Vary(pared, rnd, 0.12f), 0, 7).localRotation = Quaternion.Euler(0, Rf(rnd, 0, 360), 0);
                        if (i % 3 == 0) Cone(root, q - new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.2f, 0.5f, Rf(rnd, 3.5f, 6f), C(1f, 0.45f, 0.08f), 1.6f, 5);   // colada encendida
                    }
                    for (int i = 0; i < 24; i++)
                    {
                        float a = i / 24f * Mathf.PI * 2 + Rf(rnd, -0.08f, 0.08f), rr = lagoOut + Rf(rnd, 11f, 16f);
                        Cone(root, new Vector3(Mathf.Cos(a) * rr, gy - 0.5f, Mathf.Sin(a) * rr), Rf(rnd, 8f, 12f), Rf(rnd, 10f, 16f), Vary(C(0.20f, 0.14f, 0.13f), rnd, 0.1f), 0, 8);
                    }
                    // cono principal, al fondo (detras de la salida), con el crater encendido y una columna de humo
                    var vp = new Vector3(6, gy - 1, 78);
                    Cone(root, vp, 44, 40, C(0.22f, 0.14f, 0.13f), 0, 12);
                    P(PrimitiveType.Sphere, root, vp + Vector3.up * 36.5f, new Vector3(13, 3, 13), C(1f, 0.42f, 0.08f), 0, 2.2f);
                    for (int k = 0; k < 6; k++) Blob(root, vp + Vector3.up * (42 + k * 6) + new Vector3(Rf(rnd, -4, 4) + k * 2.5f, 0, Rf(rnd, -3, 3)), Vector3.one * (8 + k * 3.5f), C(0.30f, 0.26f, 0.26f), "nube", rnd);
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Ring(rnd, 75, 115, -1f); float r = Rf(rnd, 18, 30), h = Rf(rnd, 22, 36);
                        Cone(root, q, r, h, C(0.24f, 0.16f, 0.15f));
                    }
                    break;
                }
                case "nubes":
                {
                    // la zona de juego es una isla flotante: bloque de cesped con la base de roca hacia abajo
                    float ix = hx + 0.9f, iz = hy + 0.9f;
                    P(PrimitiveType.Cube, root, new Vector3(0, gy - 0.5f, 0), new Vector3(2 * ix, 1f, 2 * iz), C(0.50f, 0.74f, 0.40f));
                    P(PrimitiveType.Cube, root, new Vector3(0, gy - 1.3f, 0), new Vector3(2 * ix - 0.3f, 0.7f, 2 * iz - 0.3f), C(0.55f, 0.40f, 0.28f));
                    var under = Cone(root, new Vector3(0, gy - 1.6f, 0), Mathf.Max(ix, iz) * 1.1f, Mathf.Max(ix, iz) * 1.4f, C(0.50f, 0.36f, 0.26f)); under.localRotation = Quaternion.Euler(180, 0, 0);
                    for (int i = 0; i < 40; i++) Cloud(root, Ring(rnd, R0 - 2, 90, Rf(rnd, -14, -4)), Rf(rnd, 2.5f, 6f), rnd);
                    for (int i = 0; i < 14; i++) Cloud(root, Ring(rnd, 40, 110, Rf(rnd, 10, 40)), Rf(rnd, 3, 6), rnd);
                    for (int i = 0; i < 5; i++)
                    {
                        var q = Ring(rnd, 30, 70, Rf(rnd, -3, 8)); float s = Rf(rnd, 2, 5);
                        P(PrimitiveType.Cylinder, root, q, new Vector3(2 * s, 0.4f, 2 * s), C(0.50f, 0.74f, 0.40f));
                        Cone(root, q - Vector3.up * 0.4f, s, s * 1.8f, C(0.50f, 0.36f, 0.26f)).localRotation = Quaternion.Euler(180, 0, 0);
                        RoundTree(root, q + Vector3.up * 0.4f, s * 0.9f, rnd);
                    }
                    break;
                }
                case "neon":
                {
                    Ground(root, gy, FloorMat("neon+neon", tileMat));
                    SkyDisc(root, 10, 3, 20, C(1f, 0.88f, 0.30f), C(1f, 0.25f, 0.55f), stripes: true);
                    Stars(root, 300, 15, rnd);
                    for (int i = 0; i < 10; i++)
                    {
                        var q = Ring(rnd, 85, 120, -0.5f); float r = Rf(rnd, 14, 26);
                        Cone(root, q, r, r * Rf(rnd, 0.8f, 1.3f), C(0.20f, 0.06f, 0.30f), 0, 4);
                    }
                    break;
                }
                case "submarino":
                {
                    // fondo de arena con ondulaciones, bosque de algas que se mecen, corales, conchas, estrellas,
                    // un cofre medio enterrado y haces de luz que bajan desde la superficie
                    Ground(root, gy, GroundMat("arena", C(0.74f, 0.72f, 0.58f), 6f));
                    for (int i = 0; i < 90; i++) { var q = Ring(rnd, R0 + 1, 70, gy); P(PrimitiveType.Sphere, root, q, new Vector3(Rf(rnd, 3, 7), 0.12f, 0.35f), C(0.80f, 0.78f, 0.64f), Rf(rnd, -20, 20)); }
                    Color[] kelpC = { C(0.20f, 0.48f, 0.26f), C(0.34f, 0.52f, 0.20f), C(0.16f, 0.42f, 0.34f) };
                    for (int i = 0; i < 70; i++) Kelp(root, Ring(rnd, R0 + 1.5f, 45, gy), Rf(rnd, 2f, 6.5f), kelpC[i % 3], rnd, sa);
                    Color[] coral = { C(0.98f, 0.50f, 0.45f), C(0.98f, 0.70f, 0.30f), C(0.85f, 0.45f, 0.75f), C(0.98f, 0.85f, 0.45f) };
                    for (int i = 0; i < 40; i++)
                    {
                        var q = Ring(rnd, R0 + 1, 35, gy); var cc = coral[i % coral.Length];
                        if (i % 2 == 0) for (int k = 0; k < 3; k++) Blob(root, q + new Vector3(Rf(rnd, -0.5f, 0.5f), Rf(rnd, 0.2f, 0.7f), Rf(rnd, -0.5f, 0.5f)), Vector3.one * Rf(rnd, 0.4f, 0.9f), cc, "arbusto", rnd);
                        else
                        {
                            // coral de ramas: tubos que se abren hacia arriba con la punta clara
                            for (int k = 0; k < 6; k++)
                            {
                                float h = Rf(rnd, 0.5f, 1.3f); var tilt = Quaternion.Euler(Rf(rnd, -35, 35), 0, Rf(rnd, -35, 35));
                                var br = P(PrimitiveType.Capsule, root, q + tilt * Vector3.up * h * 0.5f, new Vector3(0.12f, h * 0.5f, 0.12f), cc); br.localRotation = tilt;
                                P(PrimitiveType.Sphere, root, q + tilt * Vector3.up * h, Vector3.one * 0.15f, Color.Lerp(cc, Color.white, 0.4f));
                            }
                        }
                    }
                    for (int i = 0; i < 25; i++) Rock(root, Ring(rnd, R0 + 1, 60), Rf(rnd, 0.8f, 3f), rnd, C(0.45f, 0.50f, 0.52f));
                    Color[] starC = { C(0.96f, 0.45f, 0.32f), C(0.98f, 0.70f, 0.30f), C(0.80f, 0.36f, 0.62f) };
                    for (int i = 0; i < 16; i++) Starfish(root, Ring(rnd, R0 + 0.8f, R0 + 14, gy), Rf(rnd, 0.3f, 0.55f), starC[i % 3], rnd);
                    for (int i = 0; i < 26; i++) Shell(root, Ring(rnd, R0 + 0.8f, R0 + 12, gy), Rf(rnd, 0.16f, 0.3f), C(0.95f, 0.86f, 0.80f), rnd);
                    {
                        var q = Ring(rnd, R0 + 3, R0 + 5, gy); var ch = new GameObject("Cofre").transform; ch.SetParent(root, false); ch.localPosition = q; ch.localRotation = Quaternion.Euler(-8, Rf(rnd, 0, 360), 6);
                        P(PrimitiveType.Cube, ch, new Vector3(0, 0.25f, 0), new Vector3(1.1f, 0.6f, 0.7f), C(0.52f, 0.32f, 0.18f)).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        var lid = P(PrimitiveType.Cylinder, ch, new Vector3(0, 0.55f, -0.05f), new Vector3(0.7f, 0.55f, 0.7f), C(0.56f, 0.35f, 0.20f)); lid.localRotation = Quaternion.Euler(-25, 0, 90);
                        foreach (float x in new[] { -0.4f, 0.4f }) P(PrimitiveType.Cube, ch, new Vector3(x, 0.4f, 0), new Vector3(0.08f, 0.85f, 0.74f), C(0.80f, 0.66f, 0.30f));
                        for (int k = 0; k < 7; k++) P(PrimitiveType.Cylinder, ch, new Vector3(Rf(rnd, -0.3f, 0.3f), 0.58f + k * 0.01f, Rf(rnd, -0.15f, 0.25f)), new Vector3(0.14f, 0.015f, 0.14f), C(1f, 0.82f, 0.30f), 0, 0.6f);
                    }
                    LightShafts(root, 16, R0 + 1, 22, 20, new Color(0.85f, 1f, 1f, 0.32f), rnd);
                    for (int i = 0; i < 70; i++) P(PrimitiveType.Sphere, root, Ring(rnd, R0, 40, Rf(rnd, 1, 14)), Vector3.one * Rf(rnd, 0.1f, 0.3f), C(0.85f, 0.95f, 1f), 0, 0.6f);
                    break;
                }
                case "estadio":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.34f, 0.60f, 0.30f), 4f));
                    Color[] crowd = { C(0.92f, 0.35f, 0.30f), C(0.98f, 0.82f, 0.30f), C(0.30f, 0.55f, 0.90f), C(0.95f, 0.95f, 0.95f), C(0.35f, 0.75f, 0.50f), C(0.85f, 0.50f, 0.80f) };
                    float sx = Mathf.Max(hx, 6f) + 7f, sz = Mathf.Max(hy, 4f) + 7f;
                    for (int side = 0; side < 4; side++)
                    {
                        bool alongX = side < 2; float sgn = side % 2 == 0 ? 1 : -1;
                        float len = alongX ? 2 * sx + 8 : 2 * sz + 8;
                        var stand = new GameObject("Grada").transform; stand.SetParent(root, false);
                        stand.localPosition = alongX ? new Vector3(0, 0, sgn * sz) : new Vector3(sgn * sx, 0, 0);
                        stand.localRotation = Quaternion.Euler(0, alongX ? (sgn > 0 ? 0 : 180) : (sgn > 0 ? 90 : -90), 0);
                        for (int row = 0; row < 6; row++)
                        {
                            P(PrimitiveType.Cube, stand, new Vector3(0, 0.45f + row * 0.9f, 0.5f + row * 1.1f), new Vector3(len, 0.9f + row * 1.8f, 1.1f), C(0.62f, 0.64f, 0.68f)).localPosition = new Vector3(0, (0.9f + row * 1.8f) / 2f, 0.5f + row * 1.1f);
                            // fila de asientos de color (una franja por fila) y aficionados de dibujo: cuerpo, cabeza y,
                            // algunos, brazos en alto o bufanda; se mueven a su ritmo (animacion de la grada)
                            float top = 0.9f + row * 1.8f, zr = 0.5f + row * 1.1f;
                            P(PrimitiveType.Cube, stand, new Vector3(0, top + 0.06f, zr - 0.25f), new Vector3(len, 0.12f, 0.45f), row % 2 == 0 ? C(0.20f, 0.36f, 0.66f) : C(0.80f, 0.24f, 0.24f));
                            Color[] skin = { C(0.98f, 0.80f, 0.66f), C(0.86f, 0.64f, 0.48f), C(0.62f, 0.42f, 0.30f), C(0.42f, 0.28f, 0.20f) };
                            for (float x = -len / 2 + 0.6f; x < len / 2 - 0.4f; x += Rf(rnd, 0.75f, 1.3f))
                            {
                                var fan = new GameObject("Aficionado").transform; fan.SetParent(stand, false);
                                fan.localPosition = new Vector3(x, top, zr); fan.SetParent(anim, true);
                                var shirt = crowd[rnd.Next(crowd.Length)];
                                var body = P(PrimitiveType.Capsule, fan, new Vector3(0, 0.38f, 0), new Vector3(0.42f, 0.3f, 0.34f), shirt); body.SetParent(fan, false);
                                body.localPosition = new Vector3(0, 0.38f, 0);
                                var head = P(PrimitiveType.Sphere, fan, Vector3.zero, Vector3.one * 0.3f, skin[rnd.Next(skin.Length)]); head.localPosition = new Vector3(0, 0.82f, 0);
                                if (rnd.NextDouble() < 0.5) { var hair = P(PrimitiveType.Sphere, fan, Vector3.zero, new Vector3(0.31f, 0.16f, 0.31f), Vary(C(0.25f, 0.18f, 0.12f), rnd, 0.4f)); hair.localPosition = new Vector3(0, 0.92f, 0.02f); }
                                if (rnd.NextDouble() < 0.3)
                                    for (int sd = -1; sd <= 1; sd += 2) { var arm = P(PrimitiveType.Capsule, fan, Vector3.zero, new Vector3(0.1f, 0.22f, 0.1f), shirt); arm.localPosition = new Vector3(sd * 0.22f, 0.95f, 0); arm.localRotation = Quaternion.Euler(0, 0, -sd * 20); }
                                else if (rnd.NextDouble() < 0.25) { var sc = P(PrimitiveType.Cube, fan, Vector3.zero, new Vector3(0.36f, 0.08f, 0.32f), crowd[rnd.Next(crowd.Length)]); sc.localPosition = new Vector3(0, 0.66f, 0); }
                                foreach (var rr in fan.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                                if (rnd.NextDouble() < 0.6) sa.bob.Add((fan, fan.localPosition, Rf(rnd, 0.12f, 0.3f), Rf(rnd, 4f, 7f), Rf(rnd, 0, 6.28f)));
                            }
                        }
                    }
                    // vallas publicitarias delante de las gradas, muro y techo detras (v2)
                    Color[] ads = { C(0.92f, 0.30f, 0.26f), C(0.20f, 0.45f, 0.85f), C(0.98f, 0.80f, 0.20f), C(0.25f, 0.70f, 0.45f) };
                    for (int side = 0; side < 4; side++)
                    {
                        bool alongX = side < 2; float sgn = side % 2 == 0 ? 1 : -1;
                        float len = alongX ? 2 * sx + 8 : 2 * sz + 8;
                        var tr = new GameObject("Grada_Extra").transform; tr.SetParent(root, false);
                        tr.localPosition = alongX ? new Vector3(0, 0, sgn * sz) : new Vector3(sgn * sx, 0, 0);
                        tr.localRotation = Quaternion.Euler(0, alongX ? (sgn > 0 ? 0 : 180) : (sgn > 0 ? 90 : -90), 0);
                        int nAds = Mathf.Max(2, Mathf.RoundToInt(len / 3.2f));
                        for (int k = 0; k < nAds; k++)
                        {
                            float x = -len / 2 + (k + 0.5f) * len / nAds;
                            var ad = P(PrimitiveType.Cube, tr, new Vector3(x, 0.45f, -0.35f), new Vector3(len / nAds - 0.12f, 0.8f, 0.12f), ads[(k + side) % ads.Length], 0, 0.25f);
                            P(PrimitiveType.Cube, tr, new Vector3(x, 0.45f, -0.42f), new Vector3(len / nAds * 0.55f, 0.16f, 0.02f), C(0.98f, 0.98f, 0.96f), 0, 0.2f);
                        }
                        float back = 0.5f + 6 * 1.1f, topY = 0.9f + 5 * 1.8f;
                        P(PrimitiveType.Cube, tr, new Vector3(0, topY / 2 + 1.2f, back + 0.4f), new Vector3(len, topY + 2.4f, 0.4f), C(0.52f, 0.54f, 0.58f));
                        var roof = P(PrimitiveType.Cube, tr, new Vector3(0, topY + 2.6f, back - 2.2f), new Vector3(len + 0.4f, 0.25f, 5.6f), C(0.86f, 0.87f, 0.9f));
                        roof.localRotation = Quaternion.Euler(-6, 0, 0);
                        for (float x = -len / 2 + 2; x < len / 2 - 1; x += 6f) P(PrimitiveType.Cylinder, tr, new Vector3(x, (topY + 2.6f) / 2, back + 0.1f), new Vector3(0.18f, (topY + 2.6f) / 2, 0.18f), C(0.7f, 0.72f, 0.76f));
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        var q = new Vector3((k % 2 == 0 ? 1 : -1) * (sx + 12), 0, (k < 2 ? 1 : -1) * (sz + 12));
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 11, new Vector3(0.6f, 11, 0.6f), C(0.5f, 0.52f, 0.56f));
                        var panel = P(PrimitiveType.Cube, root, q + Vector3.up * 22.5f, new Vector3(5, 3, 0.6f), C(1f, 0.98f, 0.85f), 0, 1.4f);
                        panel.localRotation = Quaternion.LookRotation(-q.normalized) * Quaternion.Euler(-25, 0, 0);
                    }
                    Stars(root, 250, 25, rnd);
                    break;
                }
                case "granja":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.50f, 0.74f, 0.38f), 5f));
                    // granero (v2): cuerpo rojo con esquinas blancas, tejado a dos aguas con cumbrera, hastiales rojos,
                    // portalon con cruces en X, ventana del pajar; silo con bandas, cupula y escalera
                    var barn = new Vector3(-(R0 + 9), 0, R0 + 6);
                    var red = C(0.78f, 0.22f, 0.18f); var white = C(0.96f, 0.94f, 0.9f); var roofC = C(0.34f, 0.30f, 0.30f);
                    P(PrimitiveType.Cube, root, barn + Vector3.up * 3, new Vector3(9, 6, 7), red);
                    var gable = P(PrimitiveType.Cube, root, barn + Vector3.up * 6, new Vector3(9, 3.5f, 3.5f), red); gable.localRotation = Quaternion.Euler(45, 0, 0);
                    foreach (var sz in new[] { -1f, 1f })
                    {
                        var slab = P(PrimitiveType.Cube, root, barn + new Vector3(0, 6 + 1.3f, sz * 1.3f), new Vector3(9.6f, 0.25f, 4.6f), roofC); slab.localRotation = Quaternion.Euler(sz * 45, 0, 0);
                        foreach (var sx2 in new[] { -1f, 1f }) P(PrimitiveType.Cube, root, barn + new Vector3(sx2 * 4.45f, 3, sz * 3.45f), new Vector3(0.3f, 6.1f, 0.3f), white);
                        P(PrimitiveType.Cube, root, barn + new Vector3(0, 6.05f, sz * 3.5f), new Vector3(9.2f, 0.25f, 0.2f), white);
                    }
                    P(PrimitiveType.Cylinder, root, barn + new Vector3(0, 8.48f, 0), new Vector3(0.3f, 4.85f, 0.3f), roofC).localRotation = Quaternion.Euler(0, 0, 90);
                    // portalon con marco y cruces, y ventana del pajar (en la cara que mira al centro)
                    var door = barn + new Vector3(0, 2, -3.53f);
                    P(PrimitiveType.Cube, root, door, new Vector3(3.4f, 4, 0.08f), C(0.62f, 0.16f, 0.14f));
                    foreach (var (dx, dy, sx3, sy3) in new[] { (0f, 2f, 3.6f, 0.22f), (0f, -2f, 3.6f, 0.22f), (-1.7f, 0f, 0.22f, 4.2f), (1.7f, 0f, 0.22f, 4.2f), (0f, 0f, 0.18f, 4f) })
                        P(PrimitiveType.Cube, root, door + new Vector3(dx, dy, -0.05f), new Vector3(sx3, sy3, 0.06f), white);
                    foreach (var sgnX in new[] { -1f, 1f })
                        foreach (var ang in new[] { 40f, -40f })
                        { var br = P(PrimitiveType.Cube, root, door + new Vector3(sgnX * 0.85f, 0, -0.07f), new Vector3(0.16f, 4.4f, 0.05f), white); br.localRotation = Quaternion.Euler(0, 0, ang); }
                    P(PrimitiveType.Cube, root, barn + new Vector3(0, 6.6f, -3.6f), new Vector3(1.4f, 1.2f, 0.06f), C(0.12f, 0.1f, 0.1f));
                    P(PrimitiveType.Cube, root, barn + new Vector3(0, 6.6f, -3.62f), new Vector3(1.6f, 1.4f, 0.04f), white).localScale = new Vector3(1.6f, 1.4f, 0.02f);
                    // silo
                    var silo = barn + new Vector3(7, 0, 0);
                    P(PrimitiveType.Cylinder, root, silo + Vector3.up * 4.5f, new Vector3(3.2f, 4.5f, 3.2f), C(0.80f, 0.82f, 0.84f));
                    for (int k = 0; k < 4; k++) P(PrimitiveType.Cylinder, root, silo + Vector3.up * (1.5f + k * 2.2f), new Vector3(3.3f, 0.08f, 3.3f), C(0.6f, 0.62f, 0.66f));
                    P(PrimitiveType.Sphere, root, silo + Vector3.up * 9, new Vector3(3.2f, 2.2f, 3.2f), C(0.55f, 0.58f, 0.62f));
                    P(PrimitiveType.Cylinder, root, silo + new Vector3(0, 10.1f, 0), new Vector3(0.5f, 0.2f, 0.5f), C(0.5f, 0.52f, 0.56f));
                    for (int k = 0; k < 2; k++) P(PrimitiveType.Cube, root, silo + new Vector3(-0.35f + k * 0.7f, 4.5f, -1.68f), new Vector3(0.06f, 9f, 0.06f), C(0.35f, 0.36f, 0.4f));
                    for (float y = 0.5f; y < 9f; y += 0.45f) P(PrimitiveType.Cube, root, silo + new Vector3(0, y, -1.68f), new Vector3(0.7f, 0.05f, 0.05f), C(0.35f, 0.36f, 0.4f));
                    var mill = new Vector3(R0 + 14, 0, R0 + 10);
                    P(PrimitiveType.Cylinder, root, mill + Vector3.up * 5, new Vector3(0.5f, 5, 0.5f), C(0.55f, 0.55f, 0.58f));
                    var hub = new GameObject("Molino").transform; hub.SetParent(anim, false); hub.localPosition = mill + new Vector3(0, 10, -0.5f);
                    for (int k = 0; k < 4; k++) { var b = P(PrimitiveType.Cube, hub, Vector3.zero, new Vector3(0.5f, 6f, 0.08f), C(0.95f, 0.95f, 0.95f)); b.localRotation = Quaternion.Euler(0, 0, k * 90 + 20); b.localPosition = b.localRotation * new Vector3(0, 3f, 0); }
                    P(PrimitiveType.Sphere, hub, Vector3.zero, Vector3.one * 0.7f, C(0.4f, 0.4f, 0.42f));
                    sa.spin.Add((hub, Vector3.forward, 40f));
                    // vallas alrededor
                    float f = R0 + 2.5f;
                    for (float x = -f; x <= f + 0.01f; x += 2f)
                        foreach (var q in new[] { new Vector3(x, 0, f), new Vector3(x, 0, -f), new Vector3(f, 0, x), new Vector3(-f, 0, x) })
                            P(PrimitiveType.Cube, root, q + Vector3.up * 0.55f, new Vector3(0.15f, 1.1f, 0.15f), C(0.92f, 0.90f, 0.84f));
                    foreach (var (a, b, horiz) in new[] { (f, 0f, true), (-f, 0f, true), (f, 0f, false), (-f, 0f, false) })
                        for (int k = 0; k < 2; k++)
                            P(PrimitiveType.Cube, root, horiz ? new Vector3(0, 0.45f + k * 0.4f, a) : new Vector3(a, 0.45f + k * 0.4f, 0), horiz ? new Vector3(2 * f, 0.12f, 0.06f) : new Vector3(0.06f, 0.12f, 2 * f), C(0.92f, 0.90f, 0.84f));
                    for (int i = 0; i < 14; i++)
                    {
                        // bala de paja (v2): cilindro tumbado con las caras algo mas oscuras y una espiral
                        var q = Ring(rnd, R0 + 4, 30); float yaw = Rf(rnd, 0, 360);
                        var hold = new GameObject("BalaPaja").transform; hold.SetParent(root, false); hold.localPosition = q + Vector3.up * 0.6f; hold.localRotation = Quaternion.Euler(0, yaw, 0);
                        var t = P(PrimitiveType.Cylinder, hold, Vector3.zero, new Vector3(1.2f, 0.6f, 1.2f), C(0.92f, 0.80f, 0.45f)); t.localRotation = Quaternion.Euler(90, 0, 0);
                        foreach (var sz in new[] { -1f, 1f })
                            for (int k = 0; k < 3; k++)
                            {
                                var ring = P(PrimitiveType.Cylinder, hold, new Vector3(0, 0, sz * (0.601f + k * 0.001f)), new Vector3(1.0f - k * 0.3f, 0.002f, 1.0f - k * 0.3f), k % 2 == 0 ? C(0.80f, 0.66f, 0.34f) : C(0.88f, 0.76f, 0.42f));
                                ring.localRotation = Quaternion.Euler(90, 0, 0);
                            }
                    }
                    for (int i = 0; i < 20; i++) RoundTree(root, Ring(rnd, 30, 60), Rf(rnd, 3, 6), rnd);
                    for (int i = 0; i < 8; i++) Cloud(root, Ring(rnd, 60, 110, Rf(rnd, 25, 45)), Rf(rnd, 3, 6), rnd);
                    break;
                }
                case "castillo":
                {
                    Ground(root, gy, GroundMat("piedra", C(0.62f, 0.58f, 0.50f), 3f));
                    float w = R0 + 6f; var stone = C(0.66f, 0.64f, 0.60f);
                    Color[] banner = { C(0.72f, 0.16f, 0.18f), C(0.18f, 0.32f, 0.66f) };
                    int wi = 0;
                    foreach (var (pos, horiz) in new[] { (new Vector3(0, 0, w), true), (new Vector3(0, 0, -w), true), (new Vector3(w, 0, 0), false), (new Vector3(-w, 0, 0), false) })
                    {
                        // muralla (v2): zocalo mas oscuro, sillares sueltos en relieve, cornisa, almenas, saeteras,
                        // estandartes colgados, antorchas y, en una de las cuatro, la puerta con rastrillo
                        var wall = new GameObject("Muralla").transform; wall.SetParent(root, false); wall.localPosition = pos;
                        wall.localRotation = Quaternion.LookRotation(-pos.normalized);   // +z mira hacia dentro
                        P(PrimitiveType.Cube, wall, new Vector3(0, 3, 0), new Vector3(2 * w, 6, 1.6f), stone).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        P(PrimitiveType.Cube, wall, new Vector3(0, 0.5f, 0.12f), new Vector3(2 * w, 1f, 1.6f), stone * 0.82f);
                        P(PrimitiveType.Cube, wall, new Vector3(0, 5.9f, 0.1f), new Vector3(2 * w, 0.25f, 1.85f), stone * 1.06f);
                        for (int k = 0; k < 46; k++)
                        {
                            int row = rnd.Next(2, 11); float bx = Rf(rnd, -w + 0.6f, w - 0.6f);
                            P(PrimitiveType.Cube, wall, new Vector3(bx, row * 0.5f + 0.25f, 0.81f), new Vector3(Rf(rnd, 0.7f, 1.2f), 0.46f, 0.06f), Vary(stone, rnd, 0.1f));
                        }
                        for (float x = -w + 0.6f; x < w; x += 1.6f)
                            P(PrimitiveType.Cube, wall, new Vector3(x, 6.45f, 0), new Vector3(0.8f, 0.9f, 0.8f), stone);
                        for (float x = -w + 2.5f; x < w - 2; x += 5f)
                            P(PrimitiveType.Cube, wall, new Vector3(x, 4.3f, 0.79f), new Vector3(0.16f, 0.9f, 0.05f), C(0.16f, 0.14f, 0.13f));
                        if (wi == 0)
                        {
                            P(PrimitiveType.Cube, wall, new Vector3(0, 1.7f, 0.79f), new Vector3(2.6f, 3.4f, 0.06f), C(0.12f, 0.10f, 0.09f));
                            P(PrimitiveType.Cylinder, wall, new Vector3(0, 3.4f, 0.79f), new Vector3(2.6f, 0.03f, 2.6f), C(0.12f, 0.10f, 0.09f)).localRotation = Quaternion.Euler(90, 0, 0);
                            for (float x = -1.1f; x <= 1.11f; x += 0.37f) P(PrimitiveType.Cube, wall, new Vector3(x, 2.1f, 0.84f), new Vector3(0.07f, 3.4f, 0.07f), C(0.30f, 0.30f, 0.32f));
                            for (float y = 0.6f; y < 4f; y += 0.6f) P(PrimitiveType.Cube, wall, new Vector3(0, y, 0.85f), new Vector3(2.6f, 0.06f, 0.06f), C(0.30f, 0.30f, 0.32f));
                            foreach (float x in new[] { -1.55f, 1.55f }) P(PrimitiveType.Cube, wall, new Vector3(x, 1.9f, 0.86f), new Vector3(0.45f, 3.8f, 0.14f), stone * 1.08f);
                        }
                        foreach (float x in new[] { -w * 0.45f, w * 0.45f })
                        {
                            var bc = banner[(wi + (x > 0 ? 1 : 0)) % 2];
                            P(PrimitiveType.Cube, wall, new Vector3(x, 4.1f, 0.84f), new Vector3(1.1f, 2.6f, 0.03f), bc);
                            P(PrimitiveType.Cube, wall, new Vector3(x, 4.1f, 0.86f), new Vector3(0.35f, 0.35f, 0.02f), C(0.96f, 0.80f, 0.30f)).localRotation = Quaternion.Euler(0, 0, 45);
                            P(PrimitiveType.Cylinder, wall, new Vector3(x, 5.45f, 0.86f), new Vector3(0.05f, 0.7f, 0.05f), C(0.40f, 0.28f, 0.18f)).localRotation = Quaternion.Euler(0, 0, 90);
                            foreach (float sx in new[] { -0.75f, 0.75f })
                            {
                                P(PrimitiveType.Cylinder, wall, new Vector3(x + sx * 1.6f, 2.6f, 0.95f), new Vector3(0.09f, 0.3f, 0.09f), C(0.36f, 0.24f, 0.16f));
                                P(PrimitiveType.Sphere, wall, new Vector3(x + sx * 1.6f, 3.0f, 0.95f), new Vector3(0.2f, 0.32f, 0.2f), C(1f, 0.62f, 0.18f), 0, 2.2f);
                            }
                        }
                        wi++;
                    }
                    Color[] flags = { C(0.85f, 0.22f, 0.22f), C(0.22f, 0.42f, 0.85f), C(0.95f, 0.78f, 0.2f), C(0.25f, 0.65f, 0.35f) };
                    for (int k = 0; k < 4; k++)
                    {
                        var q = new Vector3((k % 2 == 0 ? 1 : -1) * w, 0, (k < 2 ? 1 : -1) * w);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 5, new Vector3(3.4f, 5, 3.4f), stone * 0.95f);
                        Cone(root, q + Vector3.up * 10, 2.2f, 3.4f, C(0.40f, 0.30f, 0.55f));
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 14.2f, new Vector3(0.08f, 1, 0.08f), C(0.3f, 0.3f, 0.3f));
                        var fp = new GameObject("Bandera").transform; fp.SetParent(anim, false); fp.localPosition = q + new Vector3(0, 14.8f, 0);
                        P(PrimitiveType.Cube, fp, new Vector3(0.45f, 0, 0), new Vector3(0.9f, 0.55f, 0.04f), flags[k]);
                        sa.wave.Add((fp, fp.localRotation, Vector3.up, 18f, 2.2f, k * 1.3f));
                    }
                    // patio: barriles con aros, balas de paja y un pozo
                    for (int i = 0; i < 8; i++)
                    {
                        var q = Ring(rnd, R0 + 1, w - 2);
                        if (i % 2 == 0)
                        {
                            var b = P(PrimitiveType.Cylinder, root, q + Vector3.up * 0.45f, new Vector3(0.7f, 0.45f, 0.7f), C(0.55f, 0.36f, 0.22f));
                            b.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                            foreach (float y in new[] { 0.18f, 0.72f }) P(PrimitiveType.Cylinder, root, q + Vector3.up * y, new Vector3(0.73f, 0.03f, 0.73f), C(0.32f, 0.32f, 0.34f));
                        }
                        else P(PrimitiveType.Cube, root, q + Vector3.up * 0.35f, new Vector3(1.1f, 0.7f, 0.7f), C(0.88f, 0.74f, 0.40f), Rf(rnd, 0, 360));
                    }
                    {
                        var q = Ring(rnd, R0 + 2.5f, w - 3);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 0.45f, new Vector3(1.6f, 0.45f, 1.6f), stone * 0.9f);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * 0.91f, new Vector3(1.25f, 0.02f, 1.25f), C(0.14f, 0.24f, 0.30f));
                        foreach (float x in new[] { -0.7f, 0.7f }) P(PrimitiveType.Cube, root, q + new Vector3(x, 1.5f, 0), new Vector3(0.1f, 1.3f, 0.1f), C(0.42f, 0.30f, 0.20f));
                        var roof = P(PrimitiveType.Cube, root, q + new Vector3(0, 2.25f, 0), new Vector3(1.8f, 0.08f, 1.3f), C(0.62f, 0.28f, 0.22f)); roof.localRotation = Quaternion.Euler(0, 0, 0);
                        Cone(root, q + Vector3.up * 2.2f, 1.1f, 0.6f, C(0.62f, 0.28f, 0.22f), 0, 4);
                    }
                    for (int i = 0; i < 30; i++) Pine(root, Ring(rnd, w + 6, 60), Rf(rnd, 5, 9), rnd);
                    for (int i = 0; i < 8; i++) Cloud(root, Ring(rnd, 60, 110, Rf(rnd, 25, 45)), Rf(rnd, 3, 6), rnd);
                    break;
                }
                case "cerezos":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.56f, 0.70f, 0.44f), 5f));
                    for (int i = 0; i < 40; i++)
                    {
                        var q = Ring(rnd, R0 + 2, 40); float h = Rf(rnd, 3, 5);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * h * 0.3f, new Vector3(h * 0.07f, h * 0.3f, h * 0.07f), C(0.36f, 0.24f, 0.22f));
                        for (int k = 0; k < 5; k++) Blob(root, q + new Vector3(Rf(rnd, -0.6f, 0.6f) * h * 0.4f, h * Rf(rnd, 0.62f, 0.88f), Rf(rnd, -0.6f, 0.6f) * h * 0.4f), Vector3.one * h * Rf(rnd, 0.38f, 0.52f), Vary(C(0.98f, 0.74f, 0.82f), rnd, 0.06f), "copa", rnd, 0.12f);
                    }
                    for (int i = 0; i < 120; i++) P(PrimitiveType.Cube, root, Ring(rnd, R0 - 1, 25, 0.01f), new Vector3(0.12f, 0.01f, 0.12f), C(0.98f, 0.78f, 0.86f), Rf(rnd, 0, 360));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2 + 0.3f; var q = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (R0 + 1.2f);
                        P(PrimitiveType.Cube, root, q + Vector3.up * 0.5f, new Vector3(0.35f, 1, 0.35f), C(0.70f, 0.68f, 0.64f));
                        P(PrimitiveType.Cube, root, q + Vector3.up * 1.15f, new Vector3(0.5f, 0.35f, 0.5f), C(1f, 0.92f, 0.7f), 0, 0.9f);
                        Cone(root, q + Vector3.up * 1.32f, 0.45f, 0.3f, C(0.40f, 0.38f, 0.36f), 0, 4);
                    }
                    var pg = new Vector3(R0 + 10, 0, R0 + 18);
                    for (int k = 0; k < 4; k++)
                    {
                        float s = 7 - k * 1.4f;
                        P(PrimitiveType.Cube, root, pg + Vector3.up * (k * 3.2f + 1.3f), new Vector3(s * 0.7f, 2.6f, s * 0.7f), C(0.80f, 0.25f, 0.20f));
                        Cone(root, pg + Vector3.up * (k * 3.2f + 2.6f), s * 0.78f, 1.0f, C(0.25f, 0.22f, 0.24f), 0, 4).localRotation = Quaternion.Euler(0, 45, 0);
                    }
                    for (int i = 0; i < 6; i++) Cloud(root, Ring(rnd, 60, 110, Rf(rnd, 25, 45)), Rf(rnd, 3, 6), rnd);
                    break;
                }
                case "cueva":
                {
                    Ground(root, gy, GroundMat("piedra", C(0.20f, 0.18f, 0.22f), 4f));
                    for (int i = 0; i < 70; i++) Rock(root, Ring(rnd, R0 + 2, 45), Rf(rnd, 2f, 7f), rnd, C(0.26f, 0.24f, 0.30f));
                    for (int i = 0; i < 40; i++) { var q = Ring(rnd, R0 + 4, 40, Rf(rnd, 10, 18)); var st = Cone(root, q, Rf(rnd, 0.6f, 1.6f), Rf(rnd, 3, 8), C(0.30f, 0.28f, 0.34f)); st.localRotation = Quaternion.Euler(180, 0, 0); }
                    Color[] cry = { C(0.45f, 0.85f, 1f), C(0.85f, 0.45f, 1f), C(0.4f, 1f, 0.7f) };
                    for (int i = 0; i < 45; i++)
                    {
                        var q = Ring(rnd, R0 + 1, 30); var col = cry[rnd.Next(cry.Length)];
                        for (int k = 0; k < 3; k++) { var c = Cone(root, q + new Vector3(Rf(rnd, -0.4f, 0.4f), 0, Rf(rnd, -0.4f, 0.4f)), Rf(rnd, 0.15f, 0.35f), Rf(rnd, 0.8f, 2.2f), col, 0.9f, 6); c.localRotation = Quaternion.Euler(Rf(rnd, -25, 25), Rf(rnd, 0, 360), Rf(rnd, -25, 25)); }
                    }
                    var dome = P(PrimitiveType.Sphere, root, new Vector3(0, -6, 0), new Vector3(110, 50, 110), C(0.14f, 0.12f, 0.17f)); dome.GetComponent<Renderer>().sharedMaterial = Col(C(0.14f, 0.12f, 0.17f));
                    InvertNormals(dome);
                    break;
                }
                case "selva":
                {
                    Ground(root, gy, GroundMat("cesped", C(0.30f, 0.52f, 0.26f), 5f));
                    for (int i = 0; i < 110; i++)
                    {
                        var q = Ring(rnd, R0 + 2, 55); float h = Rf(rnd, 6, 14);
                        P(PrimitiveType.Cylinder, root, q + Vector3.up * h / 2, new Vector3(h * 0.05f, h / 2, h * 0.05f), C(0.42f, 0.32f, 0.22f));
                        for (int k = 0; k < 3; k++) Blob(root, q + new Vector3(Rf(rnd, -1, 1), h + Rf(rnd, -1, 0.5f), Rf(rnd, -1, 1)), new Vector3(h * 0.48f, h * 0.24f, h * 0.48f), Vary(C(0.20f, 0.50f, 0.25f), rnd, 0.15f), "copa", rnd);
                    }
                    for (int i = 0; i < 60; i++)
                    {
                        var q = Ring(rnd, R0 + 1, 25);
                        for (int k = 0; k < 5; k++) { var l = P(PrimitiveType.Sphere, root, q, new Vector3(0.35f, 0.06f, 1.5f), Vary(C(0.28f, 0.62f, 0.30f), rnd, 0.12f)); l.localRotation = Quaternion.Euler(-30, k * 72 + Rf(rnd, 0, 30), 0); l.localPosition = q + l.localRotation * new Vector3(0, 0, 0.7f) + Vector3.up * 0.4f; }
                    }
                    var fall = new Vector3(-12, 0, R0 + 20);
                    Rock(root, fall, 16, rnd, C(0.40f, 0.42f, 0.40f));
                    var wf = P(PrimitiveType.Cube, anim, fall + new Vector3(0, 6, -5.5f), new Vector3(3.5f, 12, 0.3f), C(0.70f, 0.88f, 1f));
                    var wm = WaterMat(C(0.75f, 0.92f, 1f)); wm.SetColor("_EmissionColor", C(0.15f, 0.2f, 0.25f)); wm.SetTextureScale("_BaseMap", new Vector2(0.6f, 0.6f));
                    wf.GetComponent<Renderer>().sharedMaterial = wm; sa.scroll.Add((wm, new Vector2(0f, 0.6f)));
                    P(PrimitiveType.Cylinder, root, fall + new Vector3(0, 0.02f, -9), new Vector3(10, 0.02f, 6), C(0.30f, 0.62f, 0.80f));
                    break;
                }
                default:
                {
                    Spawn(prefab, "Sala", root, Vector3.zero, Vector3.one);
                    if (withPlatform)
                    {
                        var plat = Spawn(prefab, "Plataforma", root, Vector3.zero, new Vector3((2 * hx + 2.4f) / 12.4f, 1, (2 * hy + 2.4f) / 12.4f));
                        if (plat)
                            foreach (var n in new[] { "Plataforma_Suelo", "Plataforma_Escalera", "Plataforma_Baranda" })
                            { var t = LevelView.FindDeep(plat.transform, n); if (t) t.gameObject.SetActive(false); }
                    }
                    break;
                }
            }
            if (bg != "laboratorio")
            {
                AddLife(bg, root, anim, hx, hy, R0, rnd);
                if (bg != "estudio" && bg != "plano") CombineStatic(root, anim);
            }
            curClouds = null;
            Built?.Invoke();
            return Background(id, dark);
        }

        static GameObject Spawn(Func<string, GameObject> prefab, string name, Transform parent, Vector3 pos, Vector3 scale)
        {
            var pf = prefab?.Invoke(name);
            if (pf == null) return null;
            var g = UnityEngine.Object.Instantiate(pf, parent);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            return g;
        }

        // ------------------------------------------------------------------ suelos (texturas procedurales)
        static readonly Dictionary<string, Material> floorMats = new Dictionary<string, Material>();

        /// Material del suelo de la zona de juego para un escenario ("fondo" o "fondo+suelo").
        public static Material FloorMat(string scenario, Material tileMat)
        {
            var (bg, fl) = Parse(scenario);
            if (fl == "auto") fl = DefaultFloor(bg);
            if (fl == "laboratorio") return tileMat;
            if (floorMats.TryGetValue(fl, out var m) && m) return m;
            var (tex, meters, spec) = MakeFloor(fl);
            m = Flat(Color.white, 0.1f);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", new Vector2(1f / meters, 1f / meters));
            if (spec > 0 && m.HasProperty("_SpecStrength")) m.SetFloat("_SpecStrength", spec);
            Mottle(m, 0.12f, 0.9f);
            return floorMats[fl] = m;
        }

        /// Manchas suaves de tono (de 1-2 m) para que los suelos grandes no parezcan una lamina plana (Toon.shader, detalle 1).
        static void Mottle(Material m, float scale, float strength)
        {
            if (!m.HasProperty("_DetailKind")) return;
            m.SetFloat("_DetailKind", 1); m.SetFloat("_DetailScale", scale); m.SetFloat("_DetailStrength", strength);
        }

        static float Frac(float x) => x - Mathf.Floor(x);
        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + s * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }
        /// Ruido de valor periodico (la textura se repite sin costuras).
        static float VNoise(float u, float v, int p, int s)
        {
            float x = Frac(u) * p, y = Frac(v) * p;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x1 = (x0 + 1) % p, y1 = (y0 + 1) % p; x0 %= p; y0 %= p;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, s), Hash(x1, y0, s), fx), Mathf.Lerp(Hash(x0, y1, s), Hash(x1, y1, s), fx), fy);
        }
        static float Fbm(float u, float v, int s, int p0 = 4, int oct = 4)
        {
            float sum = 0, amp = 0.5f, tot = 0; int p = p0;
            for (int o = 0; o < oct; o++) { sum += VNoise(u, v, p, s + o * 17) * amp; tot += amp; amp *= 0.5f; p *= 2; }
            return sum / tot;
        }
        static Vector2[] VorPoints(int n, int s) { var r = new System.Random(s); var pts = new Vector2[n]; for (int i = 0; i < n; i++) pts[i] = new Vector2((float)r.NextDouble(), (float)r.NextDouble()); return pts; }
        static (float f1, float f2, int id) Voronoi(float u, float v, Vector2[] pts)
        {
            float f1 = 9, f2 = 9; int id = 0;
            for (int i = 0; i < pts.Length; i++)
            {
                float dx = Mathf.Abs(u - pts[i].x), dy = Mathf.Abs(v - pts[i].y);
                dx = Mathf.Min(dx, 1 - dx); dy = Mathf.Min(dy, 1 - dy);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < f1) { f2 = f1; f1 = d; id = i; } else if (d < f2) f2 = d;
            }
            return (f1, f2, id);
        }
        static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1);

        /// Textura de 256 px que se repite cada 'meters' metros.
        static (Texture2D tex, float meters, float spec) MakeFloor(string id)
        {
            const int N = 256;
            var px = new Color[N * N];
            float spec = 0f;
            float meters = id switch { "blancas" => 1f, "ajedrez" => 1f, "moqueta" => 1f, "neon" => 1f, "mantel" => 1f, "metal" => 0.5f, "piscina" => 0.5f, "hidraulica" => 0.8f, "hielo" => 3f, "piedra" => 1.6f, "lava" => 2.5f, "basalto" => 2.4f, _ => 2f };
            Vector2[] vor = id == "hielo" ? VorPoints(12, 5) : id == "piedra" ? VorPoints(22, 9) : id == "lava" ? VorPoints(16, 13) : id == "basalto" ? VorPoints(14, 21) : null;
            if (id == "hielo") spec = 0.35f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    Color c;
                    switch (id)
                    {
                        case "blancas":
                        {
                            float fu = Frac(u * 2), fv = Frac(v * 2);
                            bool grout = fu < 0.025f || fu > 0.975f || fv < 0.025f || fv > 0.975f;
                            float s = 0.94f + (Hash((int)(u * 2), (int)(v * 2), 1) - 0.5f) * 0.04f + (Fbm(u, v, 3) - 0.5f) * 0.04f;
                            c = grout ? C(0.72f, 0.71f, 0.69f) : C(s, s, s * 0.985f);
                            break;
                        }
                        case "madera":
                        {
                            int rows = 8; int r = (int)(v * rows); float fv = Frac(v * rows);
                            float cu = u * 2 + Hash(r, 0, 2); int pi = Mathf.FloorToInt(cu); float fu = Frac(cu);
                            var b = Mul(C(0.74f, 0.52f, 0.32f), 0.86f + 0.26f * Hash(pi & 1, r, 3));
                            float grain = 0.92f + 0.08f * Mathf.Sin((fv * 5f + Fbm(u, v, 4, 8, 3) * 3f) * Mathf.PI * 2);
                            c = Mul(b, grain);
                            if (fv < 0.05f || fu < 0.012f || fu > 0.988f) c = Mul(b, 0.55f);
                            break;
                        }
                        case "ajedrez":
                        {
                            bool w = ((int)(u * 2) + (int)(v * 2)) % 2 == 0;
                            c = Mul(w ? C(0.93f, 0.92f, 0.88f) : C(0.22f, 0.22f, 0.26f), 0.96f + 0.06f * Fbm(u, v, 4));
                            break;
                        }
                        case "cesped":
                        {
                            var b = (int)(u * 2) % 2 == 0 ? C(0.47f, 0.73f, 0.36f) : C(0.54f, 0.79f, 0.42f);
                            c = Mul(b, 0.88f + 0.2f * Fbm(u, v, 5, 16, 3) + (Hash(x, y, 6) - 0.5f) * 0.08f);
                            break;
                        }
                        case "arena":
                        {
                            float n = Fbm(u, v, 7, 4, 5);
                            float rip = Mathf.Sin((u * 6 + n * 1.5f) * Mathf.PI * 2);
                            c = Mul(C(0.93f, 0.84f, 0.64f), 0.92f + 0.1f * n + 0.025f * rip + (Hash(x, y, 8) - 0.5f) * 0.05f);
                            break;
                        }
                        case "nieve":
                        {
                            c = Mul(C(0.93f, 0.95f, 1f), 0.94f + 0.07f * Fbm(u, v, 9, 4, 5));
                            if (Hash(x, y, 10) > 0.996f) c = Color.white;
                            break;
                        }
                        case "hielo":
                        {
                            var (f1, f2, _) = Voronoi(u, v, vor);
                            c = Mul(C(0.72f, 0.88f, 0.96f), 0.9f + 0.15f * Fbm(u, v, 11, 4, 4));
                            if (f2 - f1 < 0.008f) c = C(0.95f, 0.98f, 1f);
                            break;
                        }
                        case "metal":
                        {
                            float cu = u * 4, cv = v * 4; int ix = (int)cu, iy = (int)cv;
                            float lx = Frac(cu) - 0.5f, ly = Frac(cv) - 0.5f;
                            float k = (ix + iy) % 2 == 0 ? 1 : -1;
                            float a = (lx + k * ly) * 0.707f, bb = (lx - k * ly) * 0.707f;
                            float e = (a / 0.36f) * (a / 0.36f) + (bb / 0.09f) * (bb / 0.09f);
                            var b = Mul(C(0.60f, 0.62f, 0.66f), 0.92f + 0.1f * Fbm(u, v, 12, 4, 3));
                            c = e < 1f ? Mul(b, bb > 0 ? 1.2f : 1.08f) : e < 1.4f ? Mul(b, 0.85f) : b;
                            break;
                        }
                        case "hormigon":
                        {
                            c = Mul(C(0.68f, 0.67f, 0.64f), 0.88f + 0.2f * Fbm(u, v, 13, 8, 5));
                            if (Hash(x, y, 14) > 0.985f) c = Mul(c, 0.8f);
                            if (u < 0.006f || v < 0.006f) c = Mul(c, 0.7f);
                            break;
                        }
                        case "piedra":
                        {
                            var (f1, f2, cid) = Voronoi(u, v, vor);
                            var st = Color.Lerp(C(0.62f, 0.60f, 0.56f), C(0.76f, 0.70f, 0.62f), Hash(cid, 0, 15));
                            c = f2 - f1 < 0.022f ? C(0.42f, 0.40f, 0.37f) : Mul(st, (1.06f - f1 * 1.3f) * (0.9f + 0.15f * Fbm(u, v, 16, 8, 3)));
                            break;
                        }
                        case "moqueta":
                        {
                            c = Mul(C(0.68f, 0.13f, 0.16f), 0.9f + 0.15f * Fbm(u, v, 17, 32, 2));
                            if (Mathf.Abs(Frac((u + v) * 2) - 0.5f) < 0.02f || Mathf.Abs(Frac((u - v) * 2) - 0.5f) < 0.02f) c = C(0.80f, 0.58f, 0.26f);
                            break;
                        }
                        case "lava":
                        {
                            var (f1, f2, _) = Voronoi(u, v, vor);
                            float e = f2 - f1, glow = Mathf.Clamp01(1 - e / 0.07f);
                            var rock = Mul(C(0.20f, 0.16f, 0.15f), 0.8f + 0.4f * Fbm(u, v, 18, 8, 4));
                            c = Color.Lerp(rock, C(1f, 0.45f, 0.08f), glow * glow);
                            if (e < 0.012f) c = C(1f, 0.85f, 0.35f);
                            break;
                        }
                        case "basalto":
                        {
                            // losas de basalto oscuro y gastado: juntas negras, alguna grieta con brasas apagadas
                            var (f1, f2, cid) = Voronoi(u, v, vor);
                            float e = f2 - f1, h = Hash(cid, 0, 22);
                            var st = Color.Lerp(C(0.30f, 0.26f, 0.25f), C(0.40f, 0.35f, 0.32f), h);
                            c = Mul(st, (0.86f + 0.26f * Fbm(u, v, 23, 16, 4)) * (1.04f - f1 * 0.5f));
                            if (e < 0.028f) c = Color.Lerp(C(0.10f, 0.08f, 0.08f), c, e / 0.028f);
                            if (e < 0.010f && Hash(cid, 1, 24) < 0.10f) c = C(0.46f, 0.16f, 0.07f);
                            break;
                        }
                        case "neon":
                        {
                            float d = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                            float h = Mathf.Min(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f));
                            c = C(0.05f, 0.03f, 0.11f) + C(0.10f, 0.85f, 1f) * Mathf.Exp(-d * 90f) + C(0.90f, 0.20f, 0.80f) * (Mathf.Exp(-h * 160f) * 0.45f);
                            break;
                        }
                        case "piscina":
                        {
                            float cu = u * 5, cv = v * 5; float fu = Frac(cu), fv = Frac(cv);
                            c = fu < 0.06f || fv < 0.06f ? C(0.92f, 0.95f, 0.97f) : Color.Lerp(C(0.18f, 0.52f, 0.80f), C(0.36f, 0.72f, 0.90f), Hash((int)cu, (int)cv, 19));
                            break;
                        }
                        case "tatami":
                        {
                            float fu = Frac(u * 2);
                            bool border = fu < 0.045f || fu > 0.955f || v < 0.022f || v > 0.978f;
                            c = border ? C(0.16f, 0.22f, 0.17f) : Mul(C(0.80f, 0.78f, 0.52f), 0.93f + 0.07f * Mathf.Sin(y * Mathf.PI * 0.5f) + (Hash(x, y, 20) - 0.5f) * 0.04f);
                            break;
                        }
                        case "mantel":
                        {
                            bool sx = Frac(u * 4) < 0.5f, sy = Frac(v * 4) < 0.5f;
                            c = sx && sy ? C(0.80f, 0.20f, 0.24f) : sx || sy ? C(0.93f, 0.56f, 0.56f) : C(0.98f, 0.96f, 0.93f);
                            c = Mul(c, 0.97f + 0.05f * Hash(x / 2, y / 2, 21));
                            break;
                        }
                        case "panel":
                        {
                            float fu = Frac(u * 2), fv = Frac(v * 2);
                            float d = Mathf.Min(Mathf.Min(fu, 1 - fu), Mathf.Min(fv, 1 - fv));
                            c = Mul(C(0.88f, 0.90f, 0.93f), 0.97f + 0.04f * Fbm(u, v, 22, 4, 3));
                            if (d < 0.012f) c = C(0.45f, 0.48f, 0.55f);
                            else if (d > 0.08f && d < 0.095f) c = C(0.30f, 0.75f, 0.95f);
                            float bx = Mathf.Min(fu, 1 - fu) - 0.04f, by = Mathf.Min(fv, 1 - fv) - 0.04f;
                            if (bx * bx + by * by < 0.012f * 0.012f) c = C(0.55f, 0.58f, 0.64f);
                            break;
                        }
                        case "hidraulica":
                        {
                            float lx = Frac(u * 2) * 2 - 1, ly = Frac(v * 2) * 2 - 1, ax = Mathf.Abs(lx), ay = Mathf.Abs(ly);
                            float ad = ax + ay, dc = Mathf.Sqrt((1 - ax) * (1 - ax) + (1 - ay) * (1 - ay));
                            c = C(0.93f, 0.88f, 0.78f);
                            if (ad < 0.5f && ad > 0.22f) c = C(0.18f, 0.48f, 0.52f);
                            if (dc > 0.36f && dc < 0.5f) c = C(0.74f, 0.34f, 0.24f);
                            float pd = Mathf.Min((ax - 0.72f) * (ax - 0.72f) + ay * ay, ax * ax + (ay - 0.72f) * (ay - 0.72f));
                            if (pd < 0.012f) c = C(0.18f, 0.48f, 0.52f);
                            if (ax > 0.975f || ay > 0.975f) c = C(0.70f, 0.66f, 0.60f);
                            c = Mul(c, 0.97f + 0.05f * Fbm(u, v, 23, 4, 3));
                            break;
                        }
                        default: c = Color.gray; break;
                    }
                    c.a = 1;
                    px[y * N + x] = c;
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "suelo_" + id, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            tex.SetPixels(px); tex.Apply(true, false);
            return (tex, meters, spec);
        }
    }
}
