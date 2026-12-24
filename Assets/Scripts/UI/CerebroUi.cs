// «Su cerebro»: lo que siente (izquierda), sus neuronas (centro) y lo que decide (derecha), calculado con el cerebro de verdad.
// La rata no tiene neuronas: se ve su cuaderno, un cuadro por situacion. Tocar una pieza la apaga.
using System;
using System.Collections.Generic;
using LaboratorioIA.RL;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.UI
{
    public class VistaCerebro : VisualElement
    {
        class Sentido { public string n, frase; public int i, c; public Label l; public float influye; public bool cuerpo; }
        readonly List<Sentido> sentidos = new List<Sentido>(); readonly Label[] salidas = new Label[6];
        static readonly string[] NomSalidas = { "Quieto", "Adelante", "Atrás", "Recto", "Izquierda", "Derecha" }; static readonly int[] Fila = { 1, 0, 2, 4, 3, 5 };
        MapaListo m; Politica pol; ICollection<int> fuera; Mente mente, otra; readonly float[] o = new float[Mundo.Obs], sin = new float[Mundo.Obs]; int hecho, encima = -1, situacion = -1, antesFuera; float juntos; int[] capas; Vector2[][] sitio;
        readonly VisualElement hojas, marca; const float IzqW = 112, DerW = 92, R = 7f;
        public event Action<int> Tocar; public bool SePuedeTocar;

        public VistaCerebro()
        {
            AddToClassList("tl-vista"); generateVisualContent += Dibuja;
            hojas = Ui.El("tl-vista-hojas", this); hojas.pickingMode = PickingMode.Ignore; hojas.generateVisualContent += DibujaHojas; marca = Ui.El("tl-vista-marca", this); marca.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < 6; i++) { salidas[i] = Ui.Text(NomSalidas[i], "tl-vista-t", this); salidas[i].pickingMode = PickingMode.Ignore; salidas[i].style.position = Position.Absolute; }
            RegisterCallback<GeometryChangedEvent>(e => Colocar());
            RegisterCallback<PointerMoveEvent>(e => { int q = SePuedeTocar ? Pieza(e.localPosition) : -1; if (q != encima) { encima = q; MarkDirtyRepaint(); } });
            RegisterCallback<PointerLeaveEvent>(e => { if (encima >= 0) { encima = -1; MarkDirtyRepaint(); } });
            RegisterCallback<PointerDownEvent>(e => { if (e.button != 0 || !SePuedeTocar) return; int q = Pieza(e.localPosition); if (q >= 0) Tocar?.Invoke(q); });
        }
        bool Cuaderno => pol != null && pol.tabla != null;

        /// Cambia el cerebro que se mira. quitadas = piezas apagadas (ya aplicadas en p).
        public void Poner(MapaListo mapa, Politica p, ICollection<int> quitadas)
        {
            fuera = quitadas; if (p == pol && mapa == m) { hojas.MarkDirtyRepaint(); MarkDirtyRepaint(); return; }
            if (mapa != m) { m = mapa; mente = new Mente(m, 1); otra = new Mente(m, 1); Sentidos(); Array.Clear(o, 0, o.Length); situacion = -1; }
            pol = p; mente.Usar(p); otra.Usar(p); if (p == null) Resalta(); if (quitadas != null && quitadas.Count != antesFuera) { antesFuera = quitadas.Count; juntos = 0; foreach (var s in sentidos) s.influye = 0; } capas = p != null && p.tabla == null ? p.capas : null; Colocar(); hojas.MarkDirtyRepaint(); MarkDirtyRepaint();
        }
        void Sentidos()
        {
            foreach (var s in sentidos) s.l.RemoveFromHierarchy(); sentidos.Clear(); var d = m.def;
            void S(string n, string frase, int i, int c, bool cuerpo = false) { var l = Ui.Text(n, "tl-vista-t", this); l.pickingMode = PickingMode.Ignore; l.style.position = Position.Absolute; sentidos.Add(new Sentido { n = n, frase = frase, i = i, c = c, l = l, cuerpo = cuerpo }); }
            if (d.brujula) S("Brújula", "la brújula", Mundo.OBrujula, 3); if (d.olfato) S("Olfato", "el olfato", Mundo.OOlfato, 3);
            if (d.ojos) { S("Ve paredes", "las paredes que ve", Mundo.OPared, Mundo.Rayos); if (d.Tiene(Mapa.Lava) || m.zombis.Length > 0) S("Ve peligros", "el peligro que ve", Mundo.OPeligro, Mundo.Rayos); if (m.semaforo) S("Ve el semáforo", "el semáforo", Mundo.OLuz, 2); if (m.quesos.Count > 0) S("Ve queso", "el queso que ve", Mundo.OQueso, 3); }
            if (d.mapa) S("Mapa", "el mapa", Mundo.OMapa, 4); S("Su cuerpo", "", Mundo.OVel, 4, true);
        }

        /// Lo que siente ahora mismo: el cerebro lo piensa aqui otra vez para poder ensenar cada neurona.
        public void Sentir(float[] obs)
        {
            if (m == null || pol == null) return; Array.Copy(obs, o, o.Length); hecho = mente.Decidir(o, 0); if (Cuaderno) { situacion = Mundo.Situacion(o, m); Marcar(); return; } Resalta();
            // cuanto cambia la decision si le falta cada sentido: asi se sabe por cual se guia
            float p0 = mente.prob[hecho / 3] * mente.prob[3 + hecho % 3];
            foreach (var s in sentidos) { if (s.cuerpo) continue; Array.Copy(o, sin, o.Length); Array.Clear(sin, s.i, s.c); otra.Decidir(sin, 0); s.influye = Mathf.Lerp(s.influye, Mathf.Max(0, p0 - otra.prob[hecho / 3] * otra.prob[3 + hecho % 3]), .12f); }
            Array.Copy(o, sin, o.Length); foreach (var s in sentidos) if (!s.cuerpo) Array.Clear(sin, s.i, s.c); otra.Decidir(sin, 0); juntos = Mathf.Lerp(juntos, Mathf.Abs(p0 - otra.prob[hecho / 3] * otra.prob[3 + hecho % 3]), .12f);   // y si le faltan todos a la vez
            MarkDirtyRepaint();
        }
        void Resalta() { for (int k = 0; k < 6; k++) salidas[k].EnableInClassList("tl-si", pol != null && (k < 3 ? hecho / 3 == k : hecho % 3 == k - 3)); }
        public string Frase()
        {
            if (pol == null || m == null) return ""; string a = Narrador.Accion(hecho, m.def.quien, Cuaderno); if (Cuaderno) return situacion < 0 ? "" : pol.tabla[situacion] == 255 ? $"{Narrador.Situacion(o, m)} No tiene nada apuntado para esto." : $"{Narrador.Situacion(o, m)} Su apunte: {a}.";
            Sentido mejor = null; foreach (var s in sentidos) if (!s.cuerpo && s.influye > .08f && (mejor == null || s.influye > mejor.influye)) mejor = s; return mejor != null ? $"Ahora se guía sobre todo por {mejor.frase}." : juntos > .08f ? "Ahora ningún sentido manda: los combina." : "Ahora le da igual lo que siente: haría lo mismo a ciegas.";
        }

        // ---------------------------------------------------------------- donde va cada cosa
        int Lado => Mathf.Max(4, Mathf.FloorToInt(Mathf.Sqrt(contentRect.width * Mathf.Max(60, contentRect.height) / Mathf.Max(1, pol.tabla.Length)))); int Columnas => Mathf.Max(1, Mathf.FloorToInt(contentRect.width / Lado));
        void Colocar()
        {
            float w = contentRect.width, h = contentRect.height; if (w < 50 || h < 50) return; bool red = !Cuaderno; marca.style.display = !red && situacion >= 0 ? DisplayStyle.Flex : DisplayStyle.None; hojas.style.display = red ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var l in salidas) l.style.display = red ? DisplayStyle.Flex : DisplayStyle.None; foreach (var s in sentidos) s.l.style.display = red ? DisplayStyle.Flex : DisplayStyle.None; if (!red) { sitio = null; Marcar(); return; }
            for (int i = 0; i < sentidos.Count; i++) { sentidos[i].l.style.left = 0; sentidos[i].l.style.top = YSentido(i) - 32; }
            for (int k = 0; k < 6; k++) { salidas[k].style.left = w - DerW + 20; salidas[k].style.top = YSalida(k) - 12; }
            var c = capas ?? new[] { Mundo.Obs, 32, 32, 6 }; int ocultas = c.Length - 2; sitio = new Vector2[ocultas][]; float x0 = IzqW + 30, x1 = w - DerW - 48;
            for (int l = 0; l < ocultas; l++)
            {
                int n = c[l + 1], col = n > 16 ? 2 : 1, fil = Mathf.CeilToInt(n / (float)col); sitio[l] = new Vector2[n]; float cx = ocultas == 1 ? (x0 + x1) / 2 : Mathf.Lerp(x0 + 6, x1 - 6, l / (float)(ocultas - 1)), paso = Mathf.Min(30, (h - 20) / fil), y0 = h / 2 - paso * (fil - 1) / 2;
                for (int i = 0; i < n; i++) sitio[l][i] = new Vector2(cx + (col == 1 ? 0 : (i % 2 == 0 ? -12 : 12)), y0 + (i / col) * paso + (col == 2 && i % 2 == 1 ? paso / 2 - 2 : 0));
            }
        }
        float YSentido(int i) => contentRect.height * (i + .5f) / Mathf.Max(1, sentidos.Count) + 10;
        float YSalida(int k) { float h = contentRect.height, p = Mathf.Min(44, h / 8); return h / 2 + (Fila[k] - 2.5f) * p + (Fila[k] >= 3 ? 12 : -12); }
        int Pieza(Vector2 q)
        {
            if (pol == null) return -1; if (Cuaderno) { int x = Mathf.FloorToInt(q.x / Lado), y = Mathf.FloorToInt(q.y / Lado), i = y * Columnas + x; return x < 0 || y < 0 || x >= Columnas || i >= pol.tabla.Length || pol.tabla[i] == 255 && !(fuera?.Contains(i) ?? false) ? -1 : i; }
            if (sitio == null) return -1; int b = -1, k = 0; float d = 14 * 14; foreach (var l in sitio) foreach (var s in l) { float e = (s - q).sqrMagnitude; if (e < d) { d = e; b = k; } k++; } return b;
        }
        void Marcar() { if (!Cuaderno || situacion < 0) return; int l = Lado; marca.style.display = DisplayStyle.Flex; marca.style.left = situacion % Columnas * l - 4; marca.style.top = situacion / Columnas * l - 4; marca.style.width = l + 7; marca.style.height = l + 7; }

        // ---------------------------------------------------------------- dibujo
        void DibujaHojas(MeshGenerationContext g)
        {
            if (!Cuaderno) return; var p = g.painter2D; var ink = resolvedStyle.color; int l = Lado, c = Columnas, n = pol.tabla.Length; float e = l - 1.5f; Tinta.Caja(p, 0, 0, c * l - 1.5f, Mathf.Ceil(n / (float)c) * l - 1.5f, Tinta.A(ink, .07f));
            void Tanda(Color col, Func<int, bool> si) { p.fillColor = col; p.BeginPath(); bool hay = false; for (int i = 0; i < n; i++) { if (!si(i)) continue; hay = true; float x = i % c * l, y = i / c * l; p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + e, y)); p.LineTo(new Vector2(x + e, y + e)); p.LineTo(new Vector2(x, y + e)); p.ClosePath(); } if (hay) p.Fill(); }
            Tanda(Tinta.Naranja, i => pol.tabla[i] != 255); if (fuera != null && fuera.Count > 0) Tanda(Tinta.A(ink, .75f), i => fuera.Contains(i));
        }

        readonly float[] ap = new float[64 * 64];
        void Dibuja(MeshGenerationContext g)
        {
            if (m == null || Cuaderno || sitio == null) return; var p = g.painter2D; var ink = resolvedStyle.color; var red = mente?.Red; var act = red != null ? mente.Activas : null; bool viva = act != null && act[0] != null; float w = contentRect.width;
            Vector2 De(int i) => new Vector2(12 + (sentidos[i].c - 1) * 13.5f, YSentido(i)); Vector2 A(int k) => new Vector2(w - DerW + 6, YSalida(k)); int ocultas = sitio.Length;
            bool Off(int capa, int i) { if (fuera == null || fuera.Count == 0) return false; for (int l = 0; l < capa; l++) i += sitio[l].Length; return fuera.Contains(i); }
            // conexiones: solo las que mas pesan en este instante
            void Hilos(int nA, int nB, Func<int, int, float> peso, Func<int, Vector2> a, Func<int, Vector2> b, float corte)
            {
                float mx = 1e-5f; for (int j = 0; j < nB; j++) for (int i = 0; i < nA; i++) { float v = Mathf.Abs(peso(i, j)); ap[j * nA + i] = v; if (v > mx) mx = v; }
                for (int j = 0; j < nB; j++) for (int i = 0; i < nA; i++) { float r = ap[j * nA + i] / mx; if (r < corte) continue; r = (r - corte) / (1 - corte); p.strokeColor = Tinta.A(Tinta.Naranja, .18f + .62f * r); p.lineWidth = .8f + 1.8f * r; p.BeginPath(); p.MoveTo(a(i)); p.LineTo(b(j)); p.Stroke(); }
            }
            if (viva)
            {
                float Suma(Sentido s, int j) { float t = 0; int f = j * red.sizes[0]; for (int q = s.i; q < s.i + s.c; q++) t += red.W[0][f + q] * o[q]; return t; }
                Hilos(sentidos.Count, sitio[0].Length, (i, j) => Off(0, j) ? 0 : Suma(sentidos[i], j), De, j => sitio[0][j], .34f);
                for (int l = 1; l < ocultas; l++) { int q = l; Hilos(sitio[q - 1].Length, sitio[q].Length, (i, j) => Off(q, j) ? 0 : red.W[q][j * red.sizes[q] + i] * act[q][i], i => sitio[q - 1][i], j => sitio[q][j], .4f); }
                Hilos(sitio[ocultas - 1].Length, 6, (i, j) => red.W[ocultas][j * red.sizes[ocultas] + i] * act[ocultas][i], i => sitio[ocultas - 1][i], A, .3f);
            }
            for (int i = 0; i < sentidos.Count; i++) { var s = sentidos[i]; float y = YSentido(i); for (int k = 0; k < s.c; k++) { var c = new Vector2(5 + k * 13.5f, y); Tinta.Disco(p, c, 4.6f, Tinta.A(ink, .14f)); float v = viva ? Mathf.Clamp01(Mathf.Abs(o[s.i + k])) : 0; if (v > .04f) Tinta.Disco(p, c, 4.6f, Tinta.A(ink, v)); } }
            int n0 = 0; for (int l = 0; l < ocultas; n0 += sitio[l].Length, l++) for (int i = 0; i < sitio[l].Length; i++)
            {
                var c = sitio[l][i]; bool off = Off(l, i); Tinta.Disco(p, c, R + 1.5f, Fondo); p.strokeColor = Tinta.A(ink, encima == n0 + i ? 1 : off ? .5f : .3f); p.lineWidth = encima == n0 + i ? 2 : 1.2f; p.BeginPath(); p.Arc(c, R, 0f, 360f); p.Stroke();
                if (off) { Tinta.Trazo(p, ink, 2, c + new Vector2(-4, -4), c + new Vector2(4, 4)); Tinta.Trazo(p, ink, 2, c + new Vector2(4, -4), c + new Vector2(-4, 4)); } else if (viva) { float v = Mathf.Clamp01(Mathf.Abs(act[l + 1][i])); if (v > .04f) Tinta.Disco(p, c, R - 1f, Tinta.A(Tinta.Naranja, v)); }
            }
            for (int k = 0; k < 6; k++) { float v = viva ? mente.prob[k] : 0; bool si = viva && (k < 3 ? hecho / 3 == k : hecho % 3 == k - 3); var c = A(k); Tinta.Disco(p, c, 8.5f, Fondo); p.strokeColor = Tinta.A(ink, si ? 1 : .3f); p.lineWidth = si ? 2.2f : 1.2f; p.BeginPath(); p.Arc(c, 7.5f, 0f, 360f); p.Stroke(); if (v > .02f) Tinta.Disco(p, c, 6f, Tinta.A(Tinta.Naranja, v)); }
        }
        Color Fondo => resolvedStyle.backgroundColor.a > .5f ? resolvedStyle.backgroundColor : Tinta.Papel;
    }
}
