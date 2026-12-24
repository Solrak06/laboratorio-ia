// Mejoras visuales de los escenarios: ambientacion (sol, luz ambiente, niebla y posproceso por fondo),
// decorado low-poly facetado, hierba y flores, particulas ambientales, animaciones y union de mallas estaticas.
// Todo es decorado: no cambia la simulacion.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LaboratorioIA.Game
{
    /// Ambientacion de un fondo.
    public class MoodDef
    {
        public float az = 148, el = 52;                 // posicion del sol (grados; az 180 = detras de la camara)
        public Color sun = new Color(1f, 0.95f, 0.88f); public float sunI = 1.15f, shadow = 0.75f;
        public Color ambSky = new Color(0.66f, 0.66f, 0.68f), ambEq = new Color(0.58f, 0.55f, 0.51f), ambGround = new Color(0.40f, 0.36f, 0.32f);
        public bool fog; public float fogStart = 40, fogEnd = 140;
        public float exposure, saturation, contrast, bloom = 0.25f, bloomThreshold = 1.05f;
        public Quaternion SunRotation
        {
            get
            {
                float a = az * Mathf.Deg2Rad, e = el * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a));
                return Quaternion.LookRotation(-dir);
            }
        }
    }

    /// Animaciones sencillas del decorado (nubes, molinos, banderas, publico, agua...).
    public class SceneryAnim : MonoBehaviour
    {
        public readonly List<(Transform t, float speed)> orbit = new List<(Transform, float)>();
        public readonly List<(Transform t, Vector3 axis, float speed)> spin = new List<(Transform, Vector3, float)>();
        public readonly List<(Transform t, Quaternion rest, Vector3 axis, float amp, float freq, float phase)> wave = new List<(Transform, Quaternion, Vector3, float, float, float)>();
        public readonly List<(Transform t, Vector3 rest, float amp, float freq, float phase)> bob = new List<(Transform, Vector3, float, float, float)>();
        public readonly List<(Material m, Vector2 speed)> scroll = new List<(Material, Vector2)>();
        public readonly List<(Material m, Color baseEm, float amp, float freq)> pulse = new List<(Material, Color, float, float)>();

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            foreach (var (tr, s) in orbit) if (tr) tr.Rotate(0, s * dt, 0, Space.World);
            foreach (var (tr, ax, s) in spin) if (tr) tr.Rotate(ax, s * dt, Space.Self);
            foreach (var (tr, rest, ax, amp, f, ph) in wave) if (tr) tr.localRotation = rest * Quaternion.AngleAxis(Mathf.Sin(t * f + ph) * amp, ax);
            foreach (var (tr, rest, amp, f, ph) in bob) if (tr) tr.localPosition = rest + Vector3.up * Mathf.Max(0, Mathf.Sin(t * f + ph)) * amp;
            foreach (var (m, sp) in scroll) if (m) m.SetTextureOffset("_BaseMap", sp * t);
            foreach (var (m, em, amp, f) in pulse) if (m) m.SetColor("_EmissionColor", em * (1f + amp * Mathf.Sin(t * f)));
        }
    }

    public static partial class Scenery
    {
        /// Se llama al terminar de construir un escenario (GameApp aplica la ambientacion).
        public static event Action Built;

        // ------------------------------------------------------------------ ambientacion
        static Color H(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;

        /// Ambientacion del fondo; null = interior (laboratorio y estudio usan la luz de siempre).
        public static MoodDef MoodOf(string id)
        {
            string bg = BgOf(id);
            var sky = SkyOf(bg);
            Color hor = sky.HasValue ? sky.Value.horizon : Background(id, false);
            switch (bg)
            {
                case "laboratorio": case "estudio": return null;
                case "plano": return new MoodDef { fog = true, fogStart = 30, fogEnd = 150 };
                case "cesped": return new MoodDef { az = 150, el = 50, sun = C(1f, 0.96f, 0.88f), sunI = 1.25f, ambSky = C(0.62f, 0.72f, 0.88f), ambEq = C(0.62f, 0.66f, 0.60f), ambGround = C(0.36f, 0.44f, 0.30f), fog = true, fogStart = 45, fogEnd = 145, saturation = 6 };
                case "bosque": return new MoodDef { az = 140, el = 46, sun = C(1f, 0.94f, 0.80f), sunI = 1.15f, ambSky = C(0.56f, 0.70f, 0.74f), ambEq = C(0.52f, 0.62f, 0.50f), ambGround = C(0.28f, 0.36f, 0.24f), fog = true, fogStart = 22, fogEnd = 105, saturation = 8 };
                case "playa": return new MoodDef { az = 160, el = 58, sun = C(1f, 0.98f, 0.92f), sunI = 1.35f, ambSky = C(0.66f, 0.80f, 0.96f), ambEq = C(0.80f, 0.78f, 0.70f), ambGround = C(0.62f, 0.56f, 0.44f), fog = true, fogStart = 55, fogEnd = 160, saturation = 10, exposure = 0.05f };
                case "desierto": return new MoodDef { az = 165, el = 62, sun = C(1f, 0.92f, 0.78f), sunI = 1.4f, shadow = 0.85f, ambSky = C(0.70f, 0.74f, 0.86f), ambEq = C(0.86f, 0.74f, 0.58f), ambGround = C(0.62f, 0.48f, 0.32f), fog = true, fogStart = 35, fogEnd = 140, saturation = 6, contrast = 6 };
                case "nieve": return new MoodDef { az = 145, el = 36, sun = C(0.96f, 0.97f, 1f), sunI = 1.15f, ambSky = C(0.72f, 0.80f, 0.94f), ambEq = C(0.80f, 0.84f, 0.92f), ambGround = C(0.80f, 0.84f, 0.92f), fog = true, fogStart = 25, fogEnd = 115, exposure = 0.05f };
                case "ciudad": return new MoodDef { az = 130, el = 48, sun = C(1f, 0.95f, 0.86f), sunI = 1.2f, ambSky = C(0.62f, 0.70f, 0.86f), ambEq = C(0.70f, 0.64f, 0.60f), ambGround = C(0.38f, 0.36f, 0.36f), fog = true, fogStart = 40, fogEnd = 160 };
                case "atardecer": return new MoodDef { az = 165, el = 16, sun = C(1f, 0.64f, 0.40f), sunI = 1.25f, shadow = 0.7f, ambSky = C(0.52f, 0.44f, 0.66f), ambEq = C(0.86f, 0.56f, 0.46f), ambGround = C(0.34f, 0.24f, 0.26f), fog = true, fogStart = 30, fogEnd = 130, saturation = 12, bloom = 0.5f, bloomThreshold = 0.95f };
                case "noche": return new MoodDef { az = 150, el = 40, sun = C(0.66f, 0.76f, 1f), sunI = 0.8f, shadow = 0.7f, ambSky = C(0.26f, 0.30f, 0.50f), ambEq = C(0.20f, 0.22f, 0.36f), ambGround = C(0.07f, 0.08f, 0.12f), fog = true, fogStart = 22, fogEnd = 105, exposure = 0.25f, bloom = 0.9f, bloomThreshold = 0.8f };
                case "espacio": return new MoodDef { az = 120, el = 32, sun = C(1f, 1f, 1f), sunI = 1.3f, shadow = 0.95f, ambSky = C(0.22f, 0.22f, 0.30f), ambEq = C(0.20f, 0.20f, 0.26f), ambGround = C(0.14f, 0.14f, 0.18f), fog = false, contrast = 10, bloom = 0.5f, bloomThreshold = 0.9f };
                case "volcan": return new MoodDef { az = 150, el = 34, sun = C(1f, 0.60f, 0.40f), sunI = 1.0f, shadow = 0.7f, ambSky = C(0.50f, 0.26f, 0.22f), ambEq = C(0.52f, 0.26f, 0.18f), ambGround = C(0.40f, 0.14f, 0.06f), fog = true, fogStart = 22, fogEnd = 95, contrast = 10, saturation = 6, bloom = 1.1f, bloomThreshold = 0.85f };
                case "nubes": return new MoodDef { az = 150, el = 52, sun = C(1f, 0.97f, 0.92f), sunI = 1.3f, ambSky = C(0.70f, 0.80f, 0.98f), ambEq = C(0.80f, 0.84f, 0.92f), ambGround = C(0.70f, 0.76f, 0.88f), fog = true, fogStart = 35, fogEnd = 140, exposure = 0.05f };
                case "neon": return new MoodDef { az = 165, el = 18, sun = C(1f, 0.42f, 0.78f), sunI = 0.75f, ambSky = C(0.36f, 0.22f, 0.56f), ambEq = C(0.44f, 0.16f, 0.44f), ambGround = C(0.10f, 0.05f, 0.16f), fog = true, fogStart = 25, fogEnd = 125, saturation = 15, bloom = 1.4f, bloomThreshold = 0.75f };
                case "submarino": return new MoodDef { az = 175, el = 76, sun = C(0.58f, 0.88f, 0.96f), sunI = 0.95f, shadow = 0.55f, ambSky = C(0.30f, 0.62f, 0.70f), ambEq = C(0.16f, 0.42f, 0.52f), ambGround = C(0.10f, 0.26f, 0.32f), fog = true, fogStart = 6, fogEnd = 50, saturation = -4, bloom = 0.45f };
                case "estadio": return new MoodDef { az = 140, el = 56, sun = C(0.95f, 0.97f, 1f), sunI = 1.2f, ambSky = C(0.36f, 0.40f, 0.54f), ambEq = C(0.40f, 0.42f, 0.50f), ambGround = C(0.20f, 0.26f, 0.20f), fog = true, fogStart = 45, fogEnd = 150, bloom = 0.7f, bloomThreshold = 0.9f };
                case "granja": return new MoodDef { az = 150, el = 46, sun = C(1f, 0.95f, 0.84f), sunI = 1.25f, ambSky = C(0.62f, 0.72f, 0.90f), ambEq = C(0.66f, 0.66f, 0.56f), ambGround = C(0.38f, 0.42f, 0.28f), fog = true, fogStart = 45, fogEnd = 150, saturation = 8 };
                case "castillo": return new MoodDef { az = 135, el = 42, sun = C(1f, 0.94f, 0.84f), sunI = 1.2f, ambSky = C(0.60f, 0.66f, 0.82f), ambEq = C(0.64f, 0.60f, 0.56f), ambGround = C(0.36f, 0.34f, 0.30f), fog = true, fogStart = 40, fogEnd = 150 };
                case "cerezos": return new MoodDef { az = 150, el = 44, sun = C(1f, 0.94f, 0.94f), sunI = 1.2f, ambSky = C(0.80f, 0.72f, 0.86f), ambEq = C(0.80f, 0.66f, 0.70f), ambGround = C(0.42f, 0.44f, 0.32f), fog = true, fogStart = 30, fogEnd = 125, saturation = 6 };
                case "cueva": return new MoodDef { az = 175, el = 70, sun = C(0.62f, 0.62f, 0.95f), sunI = 0.6f, shadow = 0.6f, ambSky = C(0.30f, 0.24f, 0.46f), ambEq = C(0.22f, 0.20f, 0.34f), ambGround = C(0.10f, 0.08f, 0.14f), fog = true, fogStart = 12, fogEnd = 62, exposure = 0.2f, bloom = 1.1f, bloomThreshold = 0.8f };
                case "selva": return new MoodDef { az = 150, el = 56, sun = C(1f, 0.96f, 0.82f), sunI = 1.15f, ambSky = C(0.52f, 0.70f, 0.62f), ambEq = C(0.44f, 0.60f, 0.42f), ambGround = C(0.22f, 0.32f, 0.18f), fog = true, fogStart = 14, fogEnd = 85, saturation = 10 };
            }
            return null;
        }

        // ------------------------------------------------------------------ mallas low-poly facetadas
        static readonly Dictionary<string, Mesh[]> blobMeshes = new Dictionary<string, Mesh[]>();

        static Mesh MakeBlob(int subdiv, float jitter, int seed, bool smooth = false)
        {
            // icosaedro subdividido, con ruido radial y caras planas (aspecto low-poly)
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3> { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            var faces = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int s = 0; s < subdiv; s++)
            {
                var mid = new Dictionary<long, int>(); var nf = new List<int>();
                int Mid(int a, int b) { long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (mid.TryGetValue(k, out var m)) return m; verts.Add(((verts[a] + verts[b]) * 0.5f).normalized); return mid[k] = verts.Count - 1; }
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = nf;
            }
            var r = new System.Random(seed);
            for (int i = 0; i < verts.Count; i++) verts[i] *= 1f + ((float)r.NextDouble() * 2f - 1f) * jitter;
            if (smooth)
            {
                // forma blanda (copas, arbustos, nubes): vertices compartidos y normales suaves; el ruido se suaviza
                // promediando con los vecinos para que salgan lobulos, no pinchos
                var acc = new Vector3[verts.Count]; var cnt = new int[verts.Count];
                for (int i = 0; i < faces.Count; i += 3) for (int q = 0; q < 3; q++) { int a = faces[i + q]; for (int w = 0; w < 3; w++) { acc[a] += verts[faces[i + w]]; cnt[a]++; } }
                var sm = new List<Vector3>(); for (int i = 0; i < verts.Count; i++) sm.Add((acc[i] / Mathf.Max(1, cnt[i])).normalized * verts[i].magnitude * 0.5f);
                var mesh = new Mesh { name = "blob_suave" }; mesh.SetVertices(sm); var tt = new List<int>();
                for (int i = 0; i < faces.Count; i += 3) tt.AddRange(new[] { faces[i], faces[i + 2], faces[i + 1] });
                mesh.SetTriangles(tt, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                return mesh;
            }
            var v = new List<Vector3>(); var tris = new List<int>();
            for (int i = 0; i < faces.Count; i += 3) { int k = v.Count; v.Add(verts[faces[i]] * 0.5f); v.Add(verts[faces[i + 1]] * 0.5f); v.Add(verts[faces[i + 2]] * 0.5f); tris.AddRange(new[] { k, k + 2, k + 1 }); }
            var m = new Mesh { name = "blob" }; m.SetVertices(v); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// Forma organica facetada de diametro 1 escalada a 'size'. kind: copa | roca | nube | colina | arbusto.
        static Transform Blob(Transform parent, Vector3 pos, Vector3 size, Color c, string kind, System.Random rnd, float glow = 0f)
        {
            if (!blobMeshes.TryGetValue(kind, out var variants))
            {
                (int sub, float jit) = kind switch { "roca" => (1, 0.22f), "nube" => (3, 0.1f), "colina" => (2, 0.07f), "arbusto" => (3, 0.22f), _ => (3, 0.2f) };
                bool soft = kind != "roca";
                variants = new Mesh[4];
                for (int i = 0; i < 4; i++) variants[i] = MakeBlob(sub, jit, kind.GetHashCode() * 31 + i, soft);
                blobMeshes[kind] = variants;
            }
            var g = new GameObject("Blob_" + kind); g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(0, Rf(rnd, 0, 360), 0);
            g.AddComponent<MeshFilter>().sharedMesh = variants[rnd.Next(variants.Length)];
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = Col(c, glow);
            // copas, arbustos y rocas proyectan sombra (nubes y colinas lejanas no)
            mr.shadowCastingMode = kind == "nube" || kind == "colina" ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            return g.transform;
        }

        // ------------------------------------------------------------------ hierba y flores (una malla por color)
        /// Hierba (v2): matas de 4-7 hojas curvadas (dos tramos), oscuras en la raiz y claras en la punta, con un tono
        /// distinto en cada mata (color de vertice). Una sola malla por escenario.
        static void Tufts(Transform parent, Color c, int count, float rMin, float rMax, float height, System.Random rnd, bool dry = false)
        {
            count = count * 9 / 5;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); var col = new List<Color>();
            for (int i = 0; i < count; i++)
            {
                var p = Ring(rnd, rMin, rMax);
                int blades = rnd.Next(4, 8); float h0 = height * Rf(rnd, 0.6f, 1.3f);
                float tone = Rf(rnd, 0.82f, 1.12f);
                var tipC = new Color(Mathf.Min(1.4f, 1.18f * tone), Mathf.Min(1.4f, 1.16f * tone), Mathf.Min(1.4f, 0.98f * tone));
                var midC = new Color(0.95f * tone, 0.97f * tone, 0.9f * tone);
                var rootC = new Color(0.52f, 0.6f, 0.5f);
                for (int b = 0; b < blades; b++)
                {
                    float a = Rf(rnd, 0, Mathf.PI * 2), lean = Rf(rnd, 0.15f, dry ? 0.7f : 0.45f), w = height * 0.08f, h = h0 * Rf(rnd, 0.7f, 1.1f);
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = new Vector3(-dir.z, 0, dir.x);
                    var root = p + dir * Rf(rnd, 0, height * 0.25f);
                    var mid = root + Vector3.up * h * 0.55f + dir * h * lean * 0.3f;   // hoja curvada: se inclina mas arriba
                    var tip = root + Vector3.up * h + dir * h * lean;
                    int k = v.Count;
                    v.Add(root - side * w); v.Add(root + side * w); v.Add(mid - side * w * 0.6f); v.Add(mid + side * w * 0.6f); v.Add(tip);
                    var nn = Vector3.Normalize(Vector3.up + dir * 0.3f);
                    for (int q = 0; q < 5; q++) n.Add(nn);
                    col.Add(rootC); col.Add(rootC); col.Add(midC); col.Add(midC); col.Add(tipC);
                    t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3, k + 2, k + 4, k + 3,     // cara de delante
                                       k, k + 1, k + 2, k + 1, k + 3, k + 2, k + 2, k + 3, k + 4 });  // y de detras
                }
            }
            var m = new Mesh { name = "hierba", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetColors(col); m.SetTriangles(t, 0); m.RecalculateBounds();
            var go = new GameObject("Hierba"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(Col(c)); if (mat.HasProperty("_UseVertexColor")) mat.SetFloat("_UseVertexColor", 1); if (mat.HasProperty("_Wrap")) mat.SetFloat("_Wrap", 0.8f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Flowers(Transform parent, Color petal, int count, float rMin, float rMax, System.Random rnd)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            var vc = new List<Vector3>(); var nc = new List<Vector3>(); var tc = new List<int>();
            for (int i = 0; i < count; i++)
            {
                var p = Ring(rnd, rMin, rMax) + Vector3.up * Rf(rnd, 0.06f, 0.16f);
                float r = Rf(rnd, 0.05f, 0.09f), rot = Rf(rnd, 0, 6.28f);
                for (int k = 0; k < 5; k++)
                {
                    float a0 = rot + k * Mathf.PI * 2 / 5, a1 = a0 + 0.55f, a2 = a0 - 0.55f;
                    int b = v.Count;
                    v.Add(p); v.Add(p + new Vector3(Mathf.Cos(a1), 0.15f, Mathf.Sin(a1)) * r); v.Add(p + new Vector3(Mathf.Cos(a0), 0.25f, Mathf.Sin(a0)) * r * 1.5f); v.Add(p + new Vector3(Mathf.Cos(a2), 0.15f, Mathf.Sin(a2)) * r);
                    for (int q = 0; q < 4; q++) n.Add(Vector3.up);
                    t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2, b, b + 1, b + 2, b, b + 2, b + 3 });
                }
                int cb = vc.Count; float cr = r * 0.4f;
                vc.Add(p + Vector3.up * 0.012f + Vector3.right * cr); vc.Add(p + Vector3.up * 0.012f + Vector3.forward * cr); vc.Add(p + Vector3.up * 0.012f - Vector3.right * cr); vc.Add(p + Vector3.up * 0.012f - Vector3.forward * cr);
                for (int q = 0; q < 4; q++) nc.Add(Vector3.up);
                tc.AddRange(new[] { cb, cb + 1, cb + 2, cb, cb + 2, cb + 3 });
            }
            void Emit(string name, List<Vector3> vv, List<Vector3> nn, List<int> tt, Color c)
            {
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(vv); m.SetNormals(nn); m.SetTriangles(tt, 0); m.RecalculateBounds();
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Col(c, 0.1f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Emit("Flores", v, n, t, petal); Emit("FloresCentro", vc, nc, tc, C(1f, 0.85f, 0.25f));
        }

        // ------------------------------------------------------------------ particulas ambientales
        static Material dotMat;
        static Material DotMat()
        {
            if (dotMat) return dotMat;
            const int N = 64; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "punto_suave" };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                    px[y * N + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px); tex.Apply();
            dotMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, name = "particula_ambiente", renderQueue = 3000 };
            return dotMat;
        }

        static ParticleSystem Ambient(Transform parent, Color c, float rate, Vector3 center, Vector3 box, float sizeMin, float sizeMax, float life, Vector3 vel, float noise, bool spin = false)
        {
            var go = new GameObject("Particulas"); go.transform.SetParent(parent, false); go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true; main.maxParticles = Mathf.CeilToInt(rate * life * 1.3f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = c;
            if (spin) main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vo = ps.velocityOverLifetime; vo.enabled = true; vo.space = ParticleSystemSimulationSpace.World;
            vo.x = new ParticleSystem.MinMaxCurve(vel.x * 0.7f, vel.x * 1.3f); vo.y = new ParticleSystem.MinMaxCurve(vel.y * 0.7f, vel.y * 1.3f); vo.z = new ParticleSystem.MinMaxCurve(vel.z * 0.7f, vel.z * 1.3f);
            if (noise > 0) { var nz = ps.noise; nz.enabled = true; nz.strength = noise; nz.frequency = 0.35f; nz.scrollSpeed = 0.2f; }
            if (spin) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f); }
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = DotMat(); r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        /// Vida del fondo: hierba, flores y particulas.
        static void AddLife(string bg, Transform root, Transform anim, float hx, float hy, float R0, System.Random rnd)
        {
            float rIn = Mathf.Max(hx, hy) + 1.1f, area = Mathf.Max(hx, hy) * 2 + 14;
            switch (bg)
            {
                case "cesped": Tufts(root, C(0.42f, 0.68f, 0.32f), 1260, rIn, R0 + 22, 0.28f, rnd); Flowers(root, C(1f, 1f, 1f), 160, rIn, R0 + 22, rnd); Flowers(root, C(0.95f, 0.45f, 0.6f), 90, rIn, R0 + 22, rnd); Ambient(anim, new Color(1f, 1f, 0.85f, 0.5f), 12, new Vector3(0, 1.5f, 0), new Vector3(area, 2.5f, area), 0.03f, 0.06f, 8, new Vector3(0.15f, 0.05f, 0.1f), 0.3f); break;
                case "granja": Tufts(root, C(0.46f, 0.70f, 0.34f), 1170, rIn, R0 + 22, 0.3f, rnd); Flowers(root, C(1f, 0.92f, 0.3f), 140, rIn, R0 + 22, rnd); Flowers(root, C(1f, 1f, 1f), 100, rIn, R0 + 22, rnd); break;
                case "bosque": Tufts(root, C(0.32f, 0.54f, 0.26f), 1440, rIn, R0 + 17, 0.34f, rnd); Flowers(root, C(0.75f, 0.55f, 0.95f), 90, rIn, R0 + 18, rnd); for (int i = 0; i < 40; i++) Bush(root, Ring(rnd, rIn + 1, R0 + 20, 0f), Rf(rnd, 0.7f, 1.4f), Vary(C(0.26f, 0.50f, 0.24f), rnd, 0.12f), rnd); Ambient(anim, new Color(1f, 1f, 0.8f, 0.45f), 10, new Vector3(0, 2, 0), new Vector3(area, 3, area), 0.03f, 0.06f, 8, new Vector3(0.05f, -0.05f, 0.05f), 0.4f); break;
                case "cerezos": Tufts(root, C(0.48f, 0.64f, 0.38f), 900, rIn, R0 + 14, 0.24f, rnd); Ambient(anim, new Color(1f, 0.78f, 0.86f, 0.95f), 45, new Vector3(0, 6, 0), new Vector3(area, 4, area), 0.07f, 0.13f, 12, new Vector3(0.35f, -0.55f, 0.15f), 0.6f, true); break;
                case "selva": Tufts(root, C(0.26f, 0.52f, 0.22f), 1800, rIn, R0 + 17, 0.45f, rnd); Flowers(root, C(1f, 0.4f, 0.3f), 80, rIn, R0 + 18, rnd); for (int i = 0; i < 60; i++) Bush(root, Ring(rnd, rIn + 1, R0 + 22, 0f), Rf(rnd, 0.8f, 1.6f), Vary(C(0.22f, 0.48f, 0.22f), rnd, 0.15f), rnd); Ambient(anim, new Color(0.85f, 1f, 0.5f, 0.9f), 14, new Vector3(0, 1.6f, 0), new Vector3(area, 2.5f, area), 0.04f, 0.07f, 6, Vector3.zero, 0.5f); break;
                case "atardecer": Tufts(root, C(0.76f, 0.62f, 0.32f), 1260, rIn, R0 + 22, 0.34f, rnd, true); Ambient(anim, new Color(1f, 0.85f, 0.6f, 0.5f), 12, new Vector3(0, 1.5f, 0), new Vector3(area, 2.5f, area), 0.03f, 0.06f, 8, new Vector3(0.1f, 0.03f, 0f), 0.3f); break;
                case "nubes": Tufts(root, C(0.44f, 0.70f, 0.36f), 120, Mathf.Max(hx, hy) + 0.4f, Mathf.Max(hx, hy) + 1.1f, 0.22f, rnd); Flowers(root, C(1f, 1f, 1f), 40, Mathf.Max(hx, hy) + 0.4f, Mathf.Max(hx, hy) + 1.1f, rnd); break;
                case "castillo": Tufts(root, C(0.46f, 0.58f, 0.32f), 468, rIn, R0 + 8, 0.22f, rnd); break;
                case "desierto": Tufts(root, C(0.70f, 0.58f, 0.34f), 252, rIn, R0 + 27, 0.3f, rnd, true); Ambient(anim, new Color(0.96f, 0.86f, 0.66f, 0.35f), 25, new Vector3(0, 0.6f, 0), new Vector3(area, 1.2f, area), 0.12f, 0.3f, 6, new Vector3(1.2f, 0.05f, 0.3f), 0.4f); break;
                case "playa": Tufts(root, C(0.70f, 0.70f, 0.42f), 110, rIn, R0 + 8, 0.4f, rnd, true); break;
                case "nieve": Ambient(anim, new Color(1f, 1f, 1f, 0.95f), 120, new Vector3(0, 7, 0), new Vector3(area + 10, 6, area + 10), 0.05f, 0.12f, 9, new Vector3(0.15f, -0.85f, 0.05f), 0.35f); break;
                case "volcan":
                    Ambient(anim, new Color(1f, 0.55f, 0.15f, 1f), 90, new Vector3(0, 0.4f, 0), new Vector3(area, 0.6f, area), 0.03f, 0.08f, 6, new Vector3(0.05f, 0.8f, 0.05f), 0.6f);   // brasas
                    Ambient(anim, new Color(0.30f, 0.26f, 0.26f, 0.30f), 14, new Vector3(0, 7, 0), new Vector3(area + 10, 5, area + 10), 0.9f, 2.0f, 12, new Vector3(0.25f, 0.2f, 0f), 0.3f);   // humo alto
                    for (int i = 0; i < 6; i++)   // fumarolas en la pared del crater
                    {
                        float a = (i / 6f + 0.08f) * Mathf.PI * 2, rr = R0 + 9f;
                        Ambient(anim, new Color(0.42f, 0.38f, 0.37f, 0.40f), 6, new Vector3(Mathf.Cos(a) * rr, 3f, Mathf.Sin(a) * rr), new Vector3(2, 1, 2), 1.2f, 2.6f, 9, new Vector3(0.2f, 1.1f, 0.1f), 0.5f);
                    }
                    Ambient(anim, new Color(0.34f, 0.30f, 0.30f, 0.55f), 10, new Vector3(6, 42, 78), new Vector3(10, 2, 10), 5f, 10f, 14, new Vector3(0.6f, 2.4f, 0f), 1.0f);   // columna del cono principal
                    break;
                case "submarino": Ambient(anim, new Color(0.85f, 0.97f, 1f, 0.7f), 35, new Vector3(0, 0.3f, 0), new Vector3(area, 0.5f, area), 0.04f, 0.14f, 9, new Vector3(0f, 0.75f, 0f), 0.35f); Ambient(anim, new Color(0.8f, 0.95f, 1f, 0.25f), 20, new Vector3(0, 4, 0), new Vector3(area, 6, area), 0.02f, 0.05f, 10, new Vector3(0.05f, -0.03f, 0.02f), 0.2f); break;
                case "noche": Tufts(root, C(0.14f, 0.24f, 0.20f), 900, rIn, R0 + 17, 0.3f, rnd); Ambient(anim, new Color(0.9f, 1f, 0.5f, 1f), 16, new Vector3(0, 1.4f, 0), new Vector3(area, 2.2f, area), 0.04f, 0.08f, 6, Vector3.zero, 0.5f); break;
                case "cueva": Ambient(anim, new Color(0.6f, 0.85f, 1f, 0.9f), 18, new Vector3(0, 2, 0), new Vector3(area, 3.5f, area), 0.03f, 0.07f, 7, new Vector3(0f, 0.04f, 0f), 0.3f); break;
                case "neon": Ambient(anim, new Color(0.4f, 1f, 1f, 0.9f), 14, new Vector3(0, 1.5f, 0), new Vector3(area, 3, area), 0.03f, 0.06f, 8, new Vector3(0f, 0.15f, 0f), 0.2f); Ambient(anim, new Color(1f, 0.4f, 0.85f, 0.9f), 10, new Vector3(0, 1.5f, 0), new Vector3(area, 3, area), 0.03f, 0.06f, 8, new Vector3(0f, 0.15f, 0f), 0.2f); break;
                case "espacio": Ambient(anim, new Color(0.8f, 0.85f, 1f, 0.35f), 6, new Vector3(0, 2, 0), new Vector3(area, 3, area), 0.02f, 0.04f, 10, new Vector3(0f, 0.02f, 0f), 0.05f); break;
            }
        }

        // ------------------------------------------------------------------ union de mallas estaticas
        /// Une todo el decorado estatico por material (miles de piezas -> pocas mallas) y activa sus sombras.
        static void CombineStatic(Transform root, Transform skip)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var used = new List<GameObject>();
            var w2l = root.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (skip != null && mf.transform.IsChildOf(skip)) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null || mr.sharedMaterial == null || mr.sharedMaterials.Length != 1) continue;
                if (mr.sharedMaterial.shader.name == "Sprites/Default") continue;   // cielo, estrellas, astros
                if (!groups.TryGetValue(mr.sharedMaterial, out var list)) groups[mr.sharedMaterial] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = w2l * mf.transform.localToWorldMatrix });
                used.Add(mf.gameObject);
            }
            foreach (var kv in groups)
            {
                var m = new Mesh { name = "decorado", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                var go = new GameObject("Decorado_" + kv.Key.name); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = kv.Key;
                // sombras proyectadas por el decorado (no las del suelo y el terreno, que son planos)
                bool flat = m.bounds.size.y < 0.08f;
                mr.shadowCastingMode = flat ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            foreach (var g in used) { g.SetActive(false); UnityEngine.Object.Destroy(g); }
        }

        // ------------------------------------------------------------------ agua
        static Material waterMat;
        static Material WaterMat(Color baseC)
        {
            const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, name = "agua" };
            var pts = VorPoints(10, 77); var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    var (f1, f2, _) = Voronoi((x + 0.5f) / N, (y + 0.5f) / N, pts);
                    float e = Mathf.Clamp01(1 - (f2 - f1) / 0.05f);
                    px[y * N + x] = Color.Lerp(Color.white * 0.92f, Color.white * 1.0f, 0) * (0.9f + 0.1f * e) + new Color(0.25f, 0.25f, 0.25f) * e * e;
                }
            tex.SetPixels(px); tex.Apply(true);
            var m = Flat(baseC, 0.2f); m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", new Vector2(0.18f, 0.18f));
            if (m.HasProperty("_SpecStrength")) m.SetFloat("_SpecStrength", 0.35f);
            return m;
        }
    }
}
