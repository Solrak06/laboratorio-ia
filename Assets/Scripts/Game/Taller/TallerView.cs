// El tapete en 3D: escenario por casillas, personaje y «lentes» para ver lo que piensa. Todo en pocas mallas para que pese poco.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaboratorioIA.Game
{
    public class TallerView : MonoBehaviour
    {
        public Func<string, GameObject> prefab; public Material baseMat, lineMat, shadowMat, lavaMat;
        public MapaListo ml; public bool verFlechas, verRayos, verRastro; public float velocidad = 1f;
        public Action<bool> AlTerminar;   // acaba un intento del protagonista (true = ha llegado)
        const float AltoPared = 0.32f; const int Fantasmas = 4;

        Material mTapete, mBorde, mPared, mLava, mMeta; Transform raiz, piezas, actores;
        MeshFilter fTapete, fBorde, fPared, fLava, fLineas, fMarco, fCursor, fFlechas, fRastro, fRayos, fCamino;
        readonly Dictionary<int, (char c, GameObject g)> puestas = new Dictionary<int, (char, GameObject)>();
        readonly List<(GameObject g, int k)> zombis = new List<(GameObject, int)>(); readonly List<GameObject> quesos = new List<GameObject>();
        GameObject meta, salida; Transform bandera, luzR, luzV; float fase; int marco;

        class Actor { public Mundo w; public Mente mente; public AgentView v; public float acum, pausa; public float[] o = new float[Mundo.Obs]; public float azar; public Politica pol; }
        readonly List<Actor> elenco = new List<Actor>(); CharacterKind? elencoDe; Politica politica; bool fantasmas; int intento;

        // ---------------------------------------------------------------- mallas
        class Malla
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Color> c = new List<Color>(); readonly List<int> t = new List<int>();
            public void Vaciar() { v.Clear(); n.Clear(); c.Clear(); t.Clear(); }
            public void Cara(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col)
            { int i = v.Count; var nn = Vector3.Cross(b - a, d - a).normalized; v.Add(a); v.Add(b); v.Add(d); v.Add(e); for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); } t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            public void Suelo(float x0, float z0, float x1, float z1, float y, Color col) => Cara(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), col);
            public void Cinta(Vector2 a, Vector2 b, float g, float y, Color col)
            {
                var d = b - a; if (d.sqrMagnitude < 1e-6f) return; d = d.normalized * g / 2; var p = new Vector2(-d.y, d.x);
                Cara(new Vector3(a.x + p.x, y, a.y + p.y), new Vector3(b.x + p.x, y, b.y + p.y), new Vector3(b.x - p.x, y, b.y - p.y), new Vector3(a.x - p.x, y, a.y - p.y), col);
            }
            public void Tri(Vector2 a, Vector2 b, Vector2 d, float y, Color col)
            { int i = v.Count; foreach (var q in new[] { a, b, d }) { v.Add(new Vector3(q.x, y, q.y)); n.Add(Vector3.up); c.Add(col); } t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            public void A(MeshFilter f)
            {
                var m = f.sharedMesh; if (m == null) { m = new Mesh { name = f.name }; m.indexFormat = IndexFormat.UInt32; m.MarkDynamic(); f.sharedMesh = m; }
                m.Clear(); m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            }
        }
        readonly Malla malla = new Malla();

        Material Color3D(Color c, float brillo = 0.1f)
        {
            var m = new Material(baseMat); m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", brillo); m.SetFloat("_SpecStrength", 0); m.SetFloat("_RimStrength", 0); m.SetFloat("_DetailKind", 0); return m;
        }
        MeshFilter Capa(string n, Material m, bool sombra = false)
        {
            var g = new GameObject(n); g.transform.SetParent(raiz, false); var f = g.AddComponent<MeshFilter>(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return f;
        }

        void Preparar()
        {
            if (raiz) return;
            raiz = new GameObject("Tapete").transform; piezas = new GameObject("Piezas").transform; piezas.SetParent(raiz, false); actores = new GameObject("Actores").transform; actores.SetParent(raiz, false);
            mTapete = Color3D(Tinta.Tapete); mBorde = Color3D(Tinta.C(0x174739)); mPared = Color3D(Tinta.C(0xD9D5CA)); mMeta = Color3D(Tinta.C(0xF2B824)); mLava = new Material(lavaMat); mLava.SetFloat("_Front", 1.6f); mLava.SetFloat("_Glow", 1.1f);
            fBorde = Capa("Canto", mBorde); fTapete = Capa("Tapete", mTapete); fLineas = Capa("Lineas", lineMat); fMarco = Capa("Marco", lineMat); fRastro = Capa("Rastro", lineMat); fLava = Capa("Lava", mLava); fPared = Capa("Paredes", mPared, true);
            fFlechas = Capa("Flechas", lineMat); fRayos = Capa("Rayos", lineMat); fCursor = Capa("Cursor", lineMat); fCamino = Capa("Camino", lineMat);
        }

        public void Quitar()
        {
            foreach (var a in elenco) Borra(a); elenco.Clear(); elencoDe = null; puestas.Clear(); zombis.Clear(); quesos.Clear(); meta = salida = null; politica = null; tarea = null;
            if (raiz) { foreach (var f in raiz.GetComponentsInChildren<MeshFilter>()) if (f.transform.parent == raiz && f.sharedMesh) Destroy(f.sharedMesh); Destroy(raiz.gameObject); }
            foreach (var m in new[] { mTapete, mBorde, mPared, mLava, mMeta }) if (m) Destroy(m); raiz = null; ml = null;
        }
        static void Borra(Actor a) { if (a.v) { if (a.v.trail) Destroy(a.v.trail.gameObject); Destroy(a.v.gameObject); } }

        // ---------------------------------------------------------------- escenario
        public void Construir(MapaListo n)
        {
            Preparar(); bool tam = ml == null || ml.w != n.w || ml.h != n.h; ml = n; float hw = n.hw, hh = n.hh; var L = Tinta.Linea;
            if (tam)
            {
                const float M = 0.7f; malla.Vaciar(); malla.Suelo(-hw - M, -hh - M, hw + M, hh + M, 0, Color.white); malla.A(fTapete);
                malla.Vaciar(); float x0 = -hw - M, x1 = hw + M, z0 = -hh - M, z1 = hh + M, b = -0.16f;
                malla.Cara(new Vector3(x0, b, z0), new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, b, z0), Color.white); malla.Cara(new Vector3(x1, b, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x1, b, z1), Color.white);
                malla.Cara(new Vector3(x0, b, z1), new Vector3(x0, 0, z1), new Vector3(x0, 0, z0), new Vector3(x0, b, z0), Color.white); malla.Cara(new Vector3(x1, b, z1), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1), new Vector3(x0, b, z1), Color.white); malla.A(fBorde);
                // cuadricula de tapete de corte: lineas finas por casilla, marco y marcas de regla en el borde
                malla.Vaciar(); var fina = Tinta.A(L, .42f); var fuerte = Tinta.A(Tinta.C(0x6FA895), .55f); const float Y = 0.006f;
                for (int x = 1; x < n.w; x++) malla.Cinta(new Vector2(x - hw, -hh), new Vector2(x - hw, hh), 0.022f, Y, fina);
                for (int y = 1; y < n.h; y++) malla.Cinta(new Vector2(-hw, y - hh), new Vector2(hw, y - hh), 0.022f, Y, fina);
                malla.Cinta(new Vector2(-hw, -hh), new Vector2(hw, -hh), .05f, Y, fuerte); malla.Cinta(new Vector2(-hw, hh), new Vector2(hw, hh), .05f, Y, fuerte); malla.Cinta(new Vector2(-hw, -hh), new Vector2(-hw, hh), .05f, Y, fuerte); malla.Cinta(new Vector2(hw, -hh), new Vector2(hw, hh), .05f, Y, fuerte);
                for (int i = 0; i <= n.w * 5; i++) { float x = i / 5f - hw, l = i % 5 == 0 ? .28f : .13f; malla.Cinta(new Vector2(x, -hh - .1f), new Vector2(x, -hh - .1f - l), .02f, Y, fuerte); malla.Cinta(new Vector2(x, hh + .1f), new Vector2(x, hh + .1f + l), .02f, Y, fuerte); }
                for (int i = 0; i <= n.h * 5; i++) { float y = i / 5f - hh, l = i % 5 == 0 ? .28f : .13f; malla.Cinta(new Vector2(-hw - .1f, y), new Vector2(-hw - .1f - l, y), .02f, Y, fuerte); malla.Cinta(new Vector2(hw + .1f, y), new Vector2(hw + .1f + l, y), .02f, Y, fuerte); }
                malla.A(fLineas);
            }
            // paredes: una sola malla, sin caras interiores
            malla.Vaciar(); bool Pa(int x, int y) => x >= 0 && y >= 0 && x < n.w && y < n.h && n.def.Celda(x, y) == Mapa.Pared; const float H = AltoPared;
            for (int y = 0; y < n.h; y++) for (int x = 0; x < n.w; x++)
            {
                if (!Pa(x, y)) continue; float a = x - hw, c = y - hh, a1 = a + 1, c1 = c + 1; malla.Suelo(a, c, a1, c1, H, Color.white);
                if (!Pa(x, y - 1)) malla.Cara(new Vector3(a, 0, c), new Vector3(a, H, c), new Vector3(a1, H, c), new Vector3(a1, 0, c), Color.white);
                if (!Pa(x, y + 1)) malla.Cara(new Vector3(a1, 0, c1), new Vector3(a1, H, c1), new Vector3(a, H, c1), new Vector3(a, 0, c1), Color.white);
                if (!Pa(x - 1, y)) malla.Cara(new Vector3(a, 0, c1), new Vector3(a, H, c1), new Vector3(a, H, c), new Vector3(a, 0, c), Color.white);
                if (!Pa(x + 1, y)) malla.Cara(new Vector3(a1, 0, c), new Vector3(a1, H, c), new Vector3(a1, H, c1), new Vector3(a1, 0, c1), Color.white);
            }
            malla.A(fPared);
            malla.Vaciar(); for (int y = 0; y < n.h; y++) for (int x = 0; x < n.w; x++) if (n.def.Celda(x, y) == Mapa.Lava) malla.Suelo(x - hw, y - hh, x + 1 - hw, y + 1 - hh, .012f, Color.white); malla.A(fLava);

            // piezas sueltas: solo se crean o se quitan las que cambian
            for (int i = 0; i < n.w * n.h; i++)
            {
                char c = n.def.celdas[i]; bool suelta = c == Mapa.Queso || c == Mapa.ZombiH || c == Mapa.ZombiV || c == Mapa.Semaforo; int id = (i / n.w) * 64 + i % n.w;
                if (puestas.TryGetValue(id, out var p)) { if (p.c == c) continue; Destroy(p.g); puestas.Remove(id); }
                if (suelta) puestas[id] = (c, Pieza(c == Mapa.Queso ? "Queso" : c == Mapa.Semaforo ? "Semaforo" : "Zombi", c == Mapa.Queso ? .8f : c == Mapa.Semaforo ? .85f : .72f));
            }
            var sobran = new List<int>(); foreach (var kv in puestas) if (kv.Key % 64 >= n.w || kv.Key / 64 >= n.h) sobran.Add(kv.Key); foreach (var s in sobran) { Destroy(puestas[s].g); puestas.Remove(s); }
            zombis.Clear(); quesos.Clear(); luzR = luzV = null; marco = -1; int zi = 0; GameObject En(int x, int y) => puestas[y * 64 + x].g;
            foreach (var q in n.quesos) { var g = En(q.x, q.y); g.transform.localPosition = new Vector3(n.CX(q.x), 0, n.CY(q.y)); quesos.Add(g); }
            for (int y = 0; y < n.h; y++) for (int x = 0; x < n.w; x++)
            {
                char c = n.def.Celda(x, y); if (c == Mapa.ZombiH || c == Mapa.ZombiV) { var g = En(x, y); g.transform.localPosition = new Vector3(n.CX(x), 0, n.CY(y)); zombis.Add((g, zi++)); }
                if (c == Mapa.Semaforo) { var g = En(x, y); g.transform.localPosition = new Vector3(n.CX(x), 0, n.CY(y)); g.transform.localRotation = Quaternion.Euler(0, 180, 0); luzR = LevelView.FindDeep(g.transform, "Semaforo_Roja"); luzV = LevelView.FindDeep(g.transform, "Semaforo_Verde"); }
            }
            if (!meta) CrearMeta();
            meta.transform.localPosition = new Vector3(n.metaX, 0, n.metaY);
            if (!salida) { salida = new GameObject("Salida"); salida.transform.SetParent(raiz, false); var f = salida.AddComponent<MeshFilter>(); salida.AddComponent<MeshRenderer>().sharedMaterial = lineMat; malla.Vaciar(); Aro(.36f, .44f, Tinta.Naranja); malla.A(f); }
            salida.transform.localPosition = new Vector3(n.inicioX, .014f, n.inicioY);
            Elenco(); Reempezar(); Vaciar(fFlechas); Vaciar(fRastro); Vaciar(fRayos); flechasDe = null;
        }
        /// Banderin amarillo, igual que el del dibujo. El aro del suelo es la zona real que cuenta como llegar.
        void CrearMeta()
        {
            meta = new GameObject("Meta"); meta.transform.SetParent(raiz, false); MeshFilter P(string n, Transform p, Material m, bool sombra) { var g = new GameObject(n); g.transform.SetParent(p, false); var f = g.AddComponent<MeshFilter>(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = sombra ? ShadowCastingMode.On : ShadowCastingMode.Off; return f; }
            malla.Vaciar(); Aro(MapaListo.RadioMeta - .09f, MapaListo.RadioMeta, Tinta.Amarillo); malla.A(P("Zona", meta.transform, lineMat, false)); meta.transform.GetChild(0).localPosition = Vector3.up * .014f;
            const float a = .035f, H = 1.35f; malla.Vaciar(); Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            malla.Cara(V(-a, 0, -a), V(-a, H, -a), V(a, H, -a), V(a, 0, -a), Color.white); malla.Cara(V(a, 0, -a), V(a, H, -a), V(a, H, a), V(a, 0, a), Color.white); malla.Cara(V(a, 0, a), V(a, H, a), V(-a, H, a), V(-a, 0, a), Color.white); malla.Cara(V(-a, 0, a), V(-a, H, a), V(-a, H, -a), V(-a, 0, -a), Color.white); malla.Suelo(-a, -a, a, a, H, Color.white);
            malla.A(P("Mastil", meta.transform, mPared, true)); malla.Vaciar(); var p0 = V(0, H - .03f, 0); var p1 = V(0, H - .58f, 0); var p2 = V(.74f, H - .3f, 0); malla.Cara(p0, p2, p1, p1, Color.white); malla.Cara(p1, p2, p0, p0, Color.white);
            var b = P("Banderin", meta.transform, mMeta, true); malla.A(b); bandera = b.transform;
        }
        void Aro(float r0, float r1, Color c)
        { for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20, b = (i + 1) * Mathf.PI / 20; Vector3 P(float r, float t) => new Vector3(Mathf.Cos(t) * r, 0, Mathf.Sin(t) * r); malla.Cara(P(r0, a), P(r0, b), P(r1, b), P(r1, a), c); } }
        void Vaciar(MeshFilter f) { if (f && f.sharedMesh) f.sharedMesh.Clear(); }

        /// El tapete entero avisa: el borde se pone rojo o verde a la vez que el semaforo. 0 = sin semaforo.
        void Marco(int luz)
        {
            if (luz == marco || ml == null) return; marco = luz; malla.Vaciar(); var c = luz == 1 ? Tinta.Rojo : Tinta.Zombi; float a = ml.hw, b = ml.hh, g = .16f;
            if (luz != 0) { malla.Suelo(-a - g, -b - g, a + g, -b, .016f, c); malla.Suelo(-a - g, b, a + g, b + g, .016f, c); malla.Suelo(-a - g, -b, -a, b, .016f, c); malla.Suelo(a, -b, a + g, b, .016f, c); }
            malla.A(fMarco);
        }
        GameObject Pieza(string n, float escala)
        {
            var g = Instantiate(prefab(n), piezas); g.transform.localScale = Vector3.one * escala;
            if (n == "Semaforo") { float alto = 0; foreach (var r in g.GetComponentsInChildren<Renderer>()) alto = Mathf.Max(alto, r.bounds.max.y - g.transform.position.y); if (alto > .1f) g.transform.localScale *= 1.55f / alto; } if (n == "Zombi") g.transform.localRotation = Quaternion.Euler(0, 180, 0); return g;
        }

        // ---------------------------------------------------------------- personajes
        void Elenco()
        {
            if (elencoDe != ml.def.quien)
            {
                foreach (var a in elenco) Borra(a); elenco.Clear(); elencoDe = ml.def.quien;
                for (int i = 0; i <= Fantasmas; i++)
                {
                    var a = new Actor { azar = i == 0 ? 0 : 1 }; a.v = AgentView.Create(ml.def.quien, prefab(ml.def.quien.ToString()), actores, shadowMat, lineMat, i == 0 ? Tinta.Amarillo : Color.white);
                    if (ml.def.quien == CharacterKind.Coche) a.v.model.localScale *= .74f; if (i > 0) a.v.SetDim(true); a.v.trail.enabled = i == 0; elenco.Add(a);
                }
            }
            for (int i = 0; i < elenco.Count; i++) { var a = elenco[i]; a.w = new Mundo(ml, 1000 + i * 17 + intento); a.mente = new Mente(ml, i); a.mente.Usar(politica); }
            MostrarFantasmas(fantasmas);
        }
        public void MostrarFantasmas(bool si)
        {
            fantasmas = si; for (int i = 1; i < elenco.Count; i++) { var a = elenco[i]; bool antes = a.v.gameObject.activeSelf; a.v.gameObject.SetActive(si); a.v.trail.enabled = false; if (si && !antes) Empieza(a, i * .35f); }
        }

        /// Cambia el cerebro que se ve. ya = empieza otro intento ahora mismo.
        public void Usar(Politica p, bool ya) { politica = p; if (ya || elenco.Count > 0 && elenco[0].pol == null) Reempezar(); }
        public void Reempezar() { for (int i = 0; i < elenco.Count; i++) Empieza(elenco[i], i * .35f); }
        void Empieza(Actor a, float espera) { a.pol = politica; a.mente.Usar(politica); a.w.Reiniciar(a.o); a.acum = -espera; a.pausa = 0; Pinta(a, true); if (a.v.gameObject.activeSelf) a.v.Animate(1, 0, 1); }
        void Pinta(Actor a, bool nuevo) => a.v.PushState(a.w.x, a.w.y, a.w.rumbo, a.w.v / ml.spec.maxSpeed, a.w.w / ml.spec.turnRate, nuevo);

        public bool Entrenando; public float LimiteEnVivo = 9f;   // mientras entrena no se espera a que acabe un intento perdido: se ensena el cerebro nuevo
        public float[] Sentidos => politica != null && elenco.Count > 0 ? elenco[0].o : null;
        public Vector3 PosProtagonista => elenco.Count > 0 ? elenco[0].v.transform.position : Vector3.zero;

        /// Nada que ensenar y nadie tocando: la maqueta se queda como una foto y no gasta.
        public bool Dormida;
        void Update()
        {
            if (ml == null || Dormida && politica == null) return; float dt = Mathf.Min(Time.deltaTime, .1f), ds = dt * velocidad; fase += dt;
            for (int i = 0; i < elenco.Count; i++)
            {
                var a = elenco[i]; if (!a.v.gameObject.activeSelf) continue;
                if (politica == null) { a.v.Animate(1, dt, 1); continue; }   // sin cerebro: espera quieto en la salida
                if (a.w.fin)
                {
                    a.pausa += dt; a.v.Animate(1, dt, 1); if (a.pausa > (i == 0 ? 1.1f : .5f)) { if (i == 0) { intento++; AlTerminar?.Invoke(a.w.exito); } if (a.w.fin) Empieza(a, 0); }
                    continue;
                }
                if (Entrenando && a.pol != politica && a.w.t > LimiteEnVivo * Mathf.Max(1, velocidad * .5f)) { Empieza(a, 0); continue; }
                a.acum += ds;
                while (a.acum >= Mundo.Decision && !a.w.fin)
                {
                    a.acum -= Mundo.Decision; int c = a.mente.Decidir(a.o, a.azar); a.w.Paso(c / 3, c % 3, a.o); Pinta(a, false);
                    if (a.w.fin) a.v.SetOutcome(a.w.exito ? AgentView.State.Meta : a.w.eliminado ? AgentView.State.Eliminado : AgentView.State.Tiempo);
                }
                a.v.Animate(Mathf.Clamp01(a.acum / Mundo.Decision), dt, velocidad); if (i == 0) a.v.ShowTrail(true);
            }
            var pr = elenco.Count > 0 ? elenco[0] : null; float t = pr != null ? pr.w.tz + (politica != null ? pr.w.t + Mathf.Max(0, pr.acum) : 0) : 0;
            foreach (var z in zombis)
            {
                if (z.k >= ml.zombis.Length || !z.g) continue; ml.PosZombi(z.k, t, out var x, out var y); var tr = z.g.transform; var d = new Vector3(x, 0, y) - tr.localPosition; d.y = 0;
                tr.localPosition = new Vector3(x, Mathf.Abs(Mathf.Sin(fase * 7 + z.k)) * .05f, y); if (d.sqrMagnitude > 1e-6f && d.sqrMagnitude < .25f) tr.localRotation = Quaternion.Slerp(tr.localRotation, Quaternion.LookRotation(d), dt * 12);
            }
            for (int q = 0; q < quesos.Count; q++) if (quesos[q]) { bool hay = pr == null || (pr.w.comidos >> q & 1) == 0; if (quesos[q].activeSelf != hay) quesos[q].SetActive(hay); }
            if (bandera) bandera.localRotation = Quaternion.Euler(0, Mathf.Sin(fase * 3) * 12, 0);
            if (luzR && pr != null) { Luz(luzR, pr.w.roja); Luz(luzV, !pr.w.roja); Marco(pr.w.roja ? 1 : 2); } else Marco(0);
            if (verRayos && pr != null && politica != null) Rayos(pr); else if (rayosPuestos) { Vaciar(fRayos); rayosPuestos = false; }
            ActualizaFlechas();
        }

        static MaterialPropertyBlock mpb;
        static void Luz(Transform t, bool on)
        {
            var r = t ? t.GetComponent<Renderer>() : null; if (!r) return; mpb ??= new MaterialPropertyBlock(); r.GetPropertyBlock(mpb); var c = r.sharedMaterial.GetColor("_BaseColor");
            mpb.SetColor("_BaseColor", on ? c : c * .3f); mpb.SetColor("_EmissionColor", on ? c * 2.2f : Color.black); r.SetPropertyBlock(mpb); t.localScale = Vector3.one * (on ? 1.2f : .8f);
        }

        // ---------------------------------------------------------------- lentes
        bool rayosPuestos;
        void Rayos(Actor a)
        {
            malla.Vaciar(); var o = new Vector2(a.v.transform.position.x, a.v.transform.position.z); float r = a.v.transform.eulerAngles.y;
            if (ml.def.ojos) for (int i = 0; i < Mundo.Rayos; i++)
            {
                float an = (90 - r) * Mathf.Deg2Rad + Mundo.AnguloRayo(i); var d = new Vector2(Mathf.Cos(an), Mathf.Sin(an)); float p = a.w.dPared[i], x = a.w.dPeligro[i]; bool mal = x < p; float l = Mathf.Min(p, x);
                var c = mal ? Tinta.C(0xFF7A66) : Tinta.Papel; malla.Cinta(o + d * .3f, o + d * l, .035f, .03f, Tinta.A(c, l < Mundo.LargoRayo ? .85f : .25f)); if (l < Mundo.LargoRayo) malla.Cinta(o + d * (l - .07f), o + d * (l + .07f), .14f, .031f, c);
            }
            if (ml.def.brujula) { var g = new Vector2(ml.metaX, ml.metaY) - o; if (g.magnitude > .8f) { g.Normalize(); Flecha(o + g * .5f, g, .55f, .09f, Tinta.Amarillo, .034f); } }
            if (ml.def.olfato) { int k = ml.IY(a.w.y) * ml.w + ml.IX(a.w.x); var g = new Vector2(ml.olX[k], ml.olY[k]) - o; if (g.magnitude > .4f) { g.Normalize(); Flecha(o + g * .5f, g, .55f, .09f, Tinta.Naranja, .036f); } }
            malla.A(fRayos); rayosPuestos = true;
        }
        void Flecha(Vector2 o, Vector2 d, float l, float g, Color c, float y)
        { var p = new Vector2(-d.y, d.x); float cab = g * 2.2f; malla.Cinta(o, o + d * Mathf.Max(0, l - cab), g, y, c); malla.Tri(o + d * (l - cab) + p * g * 1.5f, o + d * l, o + d * (l - cab) - p * g * 1.5f, y, c); }

        Task<Vector2[]> tarea; Politica flechasDe, enCurso;
        /// Hacia donde tira el personaje desde cada casilla: se simula un momento desde cada una mirando a los cuatro lados.
        void ActualizaFlechas()
        {
            if (!verFlechas || politica == null) { if (flechasDe != null) { Vaciar(fFlechas); flechasDe = null; } return; }
            if (tarea != null)
            {
                if (!tarea.IsCompleted) return; var r = tarea.Status == TaskStatus.RanToCompletion ? tarea.Result : null; tarea = null; if (r == null || r.Length != ml.w * ml.h) return;
                malla.Vaciar(); for (int i = 0; i < r.Length; i++) { float l = r[i].magnitude; if (l < .12f) continue; var d = r[i] / l; float f = Mathf.Clamp01(l / .9f); Flecha(new Vector2(ml.CX(i % ml.w), ml.CY(i / ml.w)) - d * (.16f + .18f * f), d, .32f + .36f * f, .075f, Tinta.A(Tinta.Amarillo, .3f + .6f * f), .02f); }
                malla.A(fFlechas); flechasDe = enCurso;
            }
            if (flechasDe == politica) return; enCurso = politica; var m = ml; var p = politica;
            tarea = Task.Run(() =>
            {
                var w = new Mundo(m, 9); var mn = new Mente(m, 9); mn.Usar(p); var o = new float[Mundo.Obs]; var res = new Vector2[m.w * m.h];
                for (int i = 0; i < res.Length; i++)
                {
                    if (m.solido[i] || m.lava[i] || float.IsInfinity(m.geo[i])) continue; float cx = m.CX(i % m.w), cy = m.CY(i / m.w); Vector2 s = Vector2.zero;
                    for (int k = 0; k < 4; k++) { w.Colocar(cx, cy, k * Math.PI / 2, o); for (int q = 0; q < 14 && !w.fin; q++) { int c = mn.Decidir(o, 0); w.Paso(c / 3, c % 3, o); } s += new Vector2(w.x - cx, w.y - cy); }
                    res[i] = s / 4;
                }
                return res;
            });
        }

        /// Por donde ha pasado mas veces mientras practicaba.
        /// El camino mas corto, punteado: ensena al construir si se puede llegar y por donde.
        public void Camino(bool si)
        {
            if (!raiz) return; malla.Vaciar();
            if (si && ml != null && ml.HayCamino)
            {
                var p = new Vector2(ml.inicioX, ml.inicioY); var fin = new Vector2(ml.metaX, ml.metaY); float resto = .55f; const float cada = .36f;
                for (int k = 0; k < 500 && (p - fin).sqrMagnitude > .3f; k++)
                {
                    int i = ml.IY(p.y) * ml.w + ml.IX(p.x); var q = new Vector2(ml.olX[i], ml.olY[i]); if ((q - fin).sqrMagnitude < .01f || (q - p).sqrMagnitude < 1e-4f) q = fin; float l = (q - p).magnitude; if (l < 1e-3f) break; var d = (q - p) / l;
                    for (; resto < l; resto += cada) { var c = p + d * resto; if ((c - fin).magnitude < .5f) break; const float r = .062f; malla.Suelo(c.x - r, c.y - r, c.x + r, c.y + r, .021f, Tinta.A(Tinta.Amarillo, .85f)); } resto -= l; p = q;
                }
            }
            malla.A(fCamino);
        }

        public void Rastro(int[] visitas)
        {
            if (!verRastro || visitas == null || ml == null || visitas.Length != ml.w * ml.h) { Vaciar(fRastro); return; }
            float mx = 1; foreach (var v in visitas) mx = Mathf.Max(mx, Mathf.Log(1 + v)); malla.Vaciar();
            for (int i = 0; i < visitas.Length; i++) { float a = Mathf.Log(1 + visitas[i]) / mx; if (a < .2f) continue; a = Mathf.InverseLerp(.2f, 1, a); float x = i % ml.w - ml.hw, y = i / ml.w - ml.hh; malla.Suelo(x + .04f, y + .04f, x + .96f, y + .96f, .009f, Tinta.A(Tinta.Naranja, .1f + .62f * a * a)); }
            malla.A(fRastro);
        }

        // ---------------------------------------------------------------- construir
        public void Cursor(int x, int y, char pieza, bool visible)
        {
            if (!fCursor) return; malla.Vaciar();
            if (visible && ml != null && ml.def.Dentro(x, y))
            {
                float a = x - ml.hw, b = y - ml.hh; const float g = .07f; float h = ml.def.Celda(x, y) == Mapa.Pared ? AltoPared + .01f : .025f; var c = pieza == 'x' ? Tinta.C(0xFF7A66) : Tinta.Amarillo;
                malla.Suelo(a, b, a + 1, b + 1, h, Tinta.A(c, .22f)); malla.Cinta(new Vector2(a, b), new Vector2(a + 1, b), g, h + .002f, c); malla.Cinta(new Vector2(a, b + 1), new Vector2(a + 1, b + 1), g, h + .002f, c); malla.Cinta(new Vector2(a, b), new Vector2(a, b + 1), g, h + .002f, c); malla.Cinta(new Vector2(a + 1, b), new Vector2(a + 1, b + 1), g, h + .002f, c);
            }
            malla.A(fCursor);
        }
        public bool Casilla(Ray r, out int x, out int y)
        {
            x = y = -1; if (ml == null || Mathf.Abs(r.direction.y) < 1e-4f) return false; float t = -r.origin.y / r.direction.y; if (t < 0) return false; var p = r.origin + r.direction * t;
            x = Mathf.FloorToInt(p.x + ml.hw); y = Mathf.FloorToInt(p.z + ml.hh); return ml.def.Dentro(x, y);
        }
    }
}
