// Piezas del modo «Escapa del volcan» (solo decorado: la simulacion esta en RL/Lava.cs).
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static partial class Scenery
    {
        public static readonly Color LavaCyan = new Color(0.25f, 0.95f, 1f);

        /// Salida: plataforma con aro cian, haz de luz y luz real (se ve desde cualquier camara).
        public static Transform ExitPortal(Transform root, Vector3 pos, float r)
        {
            var g = new GameObject("Salida").transform; g.SetParent(root, false); g.localPosition = pos;
            P(PrimitiveType.Cylinder, g, new Vector3(0, 0.01f, 0), new Vector3(2 * r + 0.2f, 0.02f, 2 * r + 0.2f), new Color(0.12f, 0.16f, 0.2f));
            P(PrimitiveType.Cylinder, g, new Vector3(0, 0.03f, 0), new Vector3(2 * r, 0.02f, 2 * r), LavaCyan, 0, 1.6f);
            P(PrimitiveType.Cylinder, g, new Vector3(0, 0.045f, 0), new Vector3(2 * r * 0.7f, 0.02f, 2 * r * 0.7f), new Color(0.85f, 1f, 1f), 0, 1.2f);
            // haz vertical semitransparente
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(beam.GetComponent<Collider>());
            beam.name = "Salida_Haz"; beam.transform.SetParent(g, false);
            beam.transform.localPosition = new Vector3(0, 1.4f, 0); beam.transform.localScale = new Vector3(2 * r * 0.8f, 1.4f, 2 * r * 0.8f);
            var bm = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3100, color = new Color(LavaCyan.r, LavaCyan.g, LavaCyan.b, 0.16f) };
            var br = beam.GetComponent<Renderer>(); br.sharedMaterial = bm; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var l = new GameObject("Salida_Luz").AddComponent<Light>(); l.transform.SetParent(g, false); l.transform.localPosition = new Vector3(0, 1.2f, 0);
            l.type = LightType.Point; l.color = LavaCyan; l.range = 4.5f; l.intensity = 2.2f; l.shadows = LightShadows.None;
            return g;
        }

        /// Origen de la lava: crater oscuro con el fondo encendido.
        public static Transform LavaVent(Transform root, Vector3 pos)
        {
            var g = new GameObject("CraterLava").transform; g.SetParent(root, false); g.localPosition = pos;
            var rnd = new System.Random(7);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2;
                Rock(g, new Vector3(Mathf.Cos(a) * 0.55f, 0, Mathf.Sin(a) * 0.55f), Rf(rnd, 0.3f, 0.45f), rnd, new Color(0.18f, 0.12f, 0.11f));
            }
            P(PrimitiveType.Cylinder, g, new Vector3(0, 0.02f, 0), new Vector3(0.9f, 0.03f, 0.9f), new Color(1f, 0.45f, 0.08f), 0, 2.2f);
            var l = new GameObject("CraterLuz").AddComponent<Light>(); l.transform.SetParent(g, false); l.transform.localPosition = new Vector3(0, 0.8f, 0);
            l.type = LightType.Point; l.color = new Color(1f, 0.5f, 0.15f); l.range = 4f; l.intensity = 2f; l.shadows = LightShadows.None;
            return g;
        }

        /// La roca del gag: un pedrusco grande y redondeado con una veta clara, facil de reconocer.
        public static Transform BigRock(Transform root, Vector3 pos, float yawDeg, float scale)
        {
            var g = new GameObject("Roca").transform; g.SetParent(root, false); g.localPosition = pos; g.localRotation = Quaternion.Euler(0, yawDeg, 0); g.localScale = Vector3.one * scale;
            var rnd = new System.Random(42);
            Blob(g, new Vector3(0, 0.32f, 0), new Vector3(0.75f, 0.62f, 0.6f), new Color(0.36f, 0.30f, 0.28f), "roca", rnd);
            Blob(g, new Vector3(0.05f, 0.62f, 0.02f), new Vector3(0.42f, 0.3f, 0.36f), new Color(0.55f, 0.48f, 0.42f), "roca", rnd);
            Blob(g, new Vector3(-0.38f, 0.1f, 0.2f), new Vector3(0.28f, 0.2f, 0.24f), new Color(0.3f, 0.25f, 0.23f), "roca", rnd);
            return g;
        }

        /// Escombros de basalto al pie de los muros (solo decorado: pequenos, sin colision, no tapan el camino).
        public static void Rubble(Transform root, LevelDef l)
        {
            var g = new GameObject("Escombros").transform; g.SetParent(root, false);
            var rnd = new System.Random(11);
            void Along(float x0, float y0, float x1, float y1)
            {
                float dx = x1 - x0, dy = y1 - y0, len = Mathf.Sqrt(dx * dx + dy * dy); if (len < 0.1f) return;
                float nx = -dy / len, ny = dx / len;
                for (float d = 0.2f; d < len - 0.2f; d += Rf(rnd, 0.35f, 0.8f))
                {
                    float side = rnd.Next(2) == 0 ? -1 : 1, off = 0.17f + Rf(rnd, 0f, 0.06f);
                    float x = x0 + dx * d / len + nx * off * side, y = y0 + dy * d / len + ny * off * side;
                    if (Mathf.Abs(x) > l.halfX - 0.05f || Mathf.Abs(y) > l.halfY - 0.05f) continue;
                    Rock(g, LevelView.W(x, y), Rf(rnd, 0.07f, 0.15f), rnd, Vary(new Color(0.20f, 0.16f, 0.15f), rnd, 0.15f));
                }
            }
            float hx = l.halfX, hy = l.halfY;
            Along(-hx, -hy, hx, -hy); Along(hx, -hy, hx, hy); Along(hx, hy, -hx, hy); Along(-hx, hy, -hx, -hy);
            foreach (var w in l.walls)
            {
                if (w.style == "roca") continue;
                float c = Mathf.Cos(w.angle), sn = Mathf.Sin(w.angle);
                if (w.hx >= w.hy) Along(w.x - c * w.hx, w.y - sn * w.hx, w.x + c * w.hx, w.y + sn * w.hx);
                else Along(w.x + sn * w.hy, w.y - c * w.hy, w.x - sn * w.hy, w.y + c * w.hy);
            }
        }

        static readonly MaterialPropertyBlock basaltMpb = new MaterialPropertyBlock();
        /// Muros de basalto: tramo oscuro y la franja como veta encendida.
        public static void Basalt(Transform wall)
        {
            foreach (var r in wall.GetComponentsInChildren<Renderer>())
            {
                if (r.name == "contorno") continue;
                bool stripe = r.name.Contains("Franja");
                r.GetPropertyBlock(basaltMpb);
                basaltMpb.SetColor("_BaseColor", stripe ? new Color(1f, 0.42f, 0.1f) : new Color(0.24f, 0.2f, 0.19f));
                if (stripe) basaltMpb.SetColor("_EmissionColor", new Color(1f, 0.42f, 0.1f) * 1.3f);
                r.SetPropertyBlock(basaltMpb);
            }
        }

        /// Malla de la lava: una celda por casilla libre; cada vertice guarda (uv2.x) su distancia por los pasillos
        /// desde el origen, promediada con las celdas vecinas para que el frente avance suave.
        public static Mesh LavaMesh(LavaGrid g, float y)
        {
            int vx = g.nx + 1, vy = g.ny + 1;
            var verts = new Vector3[vx * vy]; var uv2 = new Vector2[vx * vy];
            for (int j = 0; j < vy; j++)
                for (int i = 0; i < vx; i++)
                {
                    double sum = 0; int n = 0;
                    for (int dj = -1; dj <= 0; dj++)
                        for (int di = -1; di <= 0; di++)
                        {
                            int a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= g.nx || b >= g.ny) continue;
                            int c = b * g.nx + a; if (!g.free[c] || g.fromLava[c] > 1e8) continue;
                            sum += g.fromLava[c]; n++;
                        }
                    int k = j * vx + i;
                    verts[k] = new Vector3((float)(g.x0 + i * LavaGrid.Cell), y, (float)(g.y0 + j * LavaGrid.Cell));
                    uv2[k] = new Vector2(n > 0 ? (float)(sum / n) : 1e6f, 0);
                }
            var tris = new System.Collections.Generic.List<int>();
            for (int j = 0; j < g.ny; j++)
                for (int i = 0; i < g.nx; i++)
                {
                    int c = j * g.nx + i; if (!g.free[c] || g.fromLava[c] > 1e8) continue;
                    int v0 = j * vx + i, v1 = v0 + 1, v2 = v0 + vx, v3 = v2 + 1;
                    tris.AddRange(new[] { v0, v2, v1, v1, v2, v3 });
                }
            var m = new Mesh { name = "lava", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = verts; m.uv2 = uv2; m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
