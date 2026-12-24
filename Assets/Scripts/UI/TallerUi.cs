// Piezas propias de la interfaz del Taller, dibujadas con vectores (sin texturas): mapas en miniatura, simbolos,
// deslizadores y la «linea de vida» del cerebro.
using System;
using System.Collections.Generic;
using LaboratorioIA.RL;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.UI
{
    public static class Tinta
    {
        public static readonly Color Papel = C(0xFBFAF7), Negro = C(0x17211D), Tapete = C(0x1E5B4B), Linea = C(0x3C7F6C), Naranja = C(0xFF6A2B), Amarillo = C(0xFFC93C), Rojo = C(0xD93A2B), Zombi = C(0x9CCB6B), Gris = C(0x8B938E);
        public static Color C(int h) => new Color32((byte)(h >> 16), (byte)(h >> 8), (byte)h, 255);
        public static Color A(Color c, float a) { c.a = a; return c; }

        public static void Caja(Painter2D p, float x, float y, float w, float h, Color c)
        { p.fillColor = c; p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h)); p.ClosePath(); p.Fill(); }
        public static void Disco(Painter2D p, Vector2 c, float r, Color col) { p.fillColor = col; p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Fill(); }
        public static void Trazo(Painter2D p, Color c, float g, params Vector2[] v)
        { p.strokeColor = c; p.lineWidth = g; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.BeginPath(); p.MoveTo(v[0]); for (int i = 1; i < v.Length; i++) p.LineTo(v[i]); p.Stroke(); }
        public static void Poli(Painter2D p, Color c, params Vector2[] v) { p.fillColor = c; p.BeginPath(); p.MoveTo(v[0]); for (int i = 1; i < v.Length; i++) p.LineTo(v[i]); p.ClosePath(); p.Fill(); }

        /// Dibuja una pieza en un cuadrado de lado s centrado en c.
        public static void Pieza(Painter2D p, char k, Vector2 c, float s)
        {
            Vector2 V(float x, float y) => c + new Vector2(x, y) * s;
            float g = Mathf.Max(1.2f, s * 0.08f);
            switch (k)
            {
                case Mapa.Pared: Caja(p, c.x - s / 2, c.y - s / 2, s, s, Papel); break;
                case Mapa.Lava:
                    Caja(p, c.x - s / 2, c.y - s / 2, s, s, Rojo);
                    if (s > 14) { Trazo(p, Amarillo, g, V(-.3f, -.1f), V(-.12f, -.22f), V(.08f, -.08f), V(.3f, -.2f)); Trazo(p, Amarillo, g, V(-.3f, .22f), V(-.1f, .1f), V(.1f, .24f), V(.3f, .12f)); }
                    break;
                case Mapa.Queso: Poli(p, Amarillo, V(-.38f, .28f), V(-.38f, .02f), V(.3f, -.3f), V(.38f, .02f), V(.38f, .28f)); if (s > 14) { Disco(p, V(-.12f, .14f), s * .07f, Negro); Disco(p, V(.18f, .1f), s * .055f, Negro); } break;
                case Mapa.ZombiH: case Mapa.ZombiV:
                    bool v = k == Mapa.ZombiV; Disco(p, c, s * .24f, Zombi);
                    if (s > 14) { Disco(p, V(-.08f, -.04f), s * .045f, Negro); Disco(p, V(.08f, -.04f), s * .045f, Negro); }
                    foreach (int d in new[] { -1, 1 })
                    {
                        Vector2 F(float a, float b) => v ? V(b, a * d) : V(a * d, b);
                        Trazo(p, Zombi, g, F(.36f, -.1f), F(.47f, 0), F(.36f, .1f));
                    }
                    break;
                case Mapa.Semaforo: Caja(p, c.x - s * .17f, c.y - s * .4f, s * .34f, s * .64f, Negro); Disco(p, V(0, -.22f), s * .11f, Rojo); Disco(p, V(0, .06f), s * .11f, Zombi); Trazo(p, Negro, g * 1.2f, V(0, .24f), V(0, .44f)); break;
                case 'A': p.strokeColor = Naranja; p.lineWidth = g * 1.6f; p.BeginPath(); p.Arc(c, s * .32f, 0f, 360f); p.Stroke(); Disco(p, c, s * .14f, Naranja); break;
                case 'B': Trazo(p, Papel, g * 1.2f, V(-.2f, .42f), V(-.2f, -.4f)); Poli(p, Amarillo, V(-.2f, -.42f), V(.36f, -.2f), V(-.2f, .04f)); break;
                case 'x': Trazo(p, Papel, g * 1.4f, V(-.26f, -.26f), V(.26f, .26f)); Trazo(p, Papel, g * 1.4f, V(.26f, -.26f), V(-.26f, .26f)); break;
            }
        }
    }

    /// Simbolo de una herramienta sobre un trozo de tapete.
    public class Glifo : VisualElement
    {
        readonly char k;
        public Glifo(char k, string cls = "tl-glifo") { this.k = k; AddToClassList(cls); pickingMode = PickingMode.Ignore; generateVisualContent += g => { var r = contentRect; Tinta.Pieza(g.painter2D, k, r.center, Mathf.Min(r.width, r.height) * 0.72f); }; }
    }

    /// Simbolos de linea: sentidos, flechas y ordenes.
    public class Signo : VisualElement
    {
        public string k; public Color color = Tinta.Negro;
        public Signo(string k, string cls = "tl-signo") { this.k = k; AddToClassList(cls); pickingMode = PickingMode.Ignore; generateVisualContent += Dibuja; RegisterCallback<CustomStyleResolvedEvent>(e => MarkDirtyRepaint()); }
        void Dibuja(MeshGenerationContext m)
        {
            var p = m.painter2D; var r = contentRect; float s = Mathf.Min(r.width, r.height), g = s * 0.09f; var c = r.center; var col = resolvedStyle.color;
            Vector2 V(float x, float y) => c + new Vector2(x, y) * s;
            void Aro(Vector2 o, float ra) { p.strokeColor = col; p.lineWidth = g; p.BeginPath(); p.Arc(o, ra * s, 0f, 360f); p.Stroke(); }
            switch (k)
            {
                case "brujula": Aro(c, .4f); Tinta.Poli(p, col, V(.2f, -.2f), V(.05f, .1f), V(-.1f, -.05f)); Tinta.Trazo(p, col, g * .8f, V(-.02f, .02f), V(-.18f, .18f)); break;
                case "ojos": p.strokeColor = col; p.lineWidth = g; p.BeginPath(); p.MoveTo(V(-.44f, 0)); p.QuadraticCurveTo(V(0, -.48f), V(.44f, 0)); p.QuadraticCurveTo(V(0, .48f), V(-.44f, 0)); p.Stroke(); Tinta.Disco(p, c, .13f * s, col); break;
                case "olfato": for (int i = 0; i < 3; i++) { float y = -.26f + i * .26f; p.strokeColor = col; p.lineWidth = g; p.BeginPath(); p.MoveTo(V(-.4f, y)); p.BezierCurveTo(V(-.14f, y - .22f), V(.1f, y + .22f), V(.38f, y)); p.Stroke(); } break;
                case "mapa": Tinta.Trazo(p, col, g, V(-.4f, -.28f), V(-.13f, -.38f), V(.13f, -.26f), V(.4f, -.36f), V(.4f, .28f), V(.13f, .38f), V(-.13f, .26f), V(-.4f, .36f), V(-.4f, -.28f)); Tinta.Trazo(p, col, g * .7f, V(-.13f, -.38f), V(-.13f, .26f)); Tinta.Trazo(p, col, g * .7f, V(.13f, -.26f), V(.13f, .38f)); break;
                case "flechas": Tinta.Trazo(p, col, g, V(-.36f, .2f), V(.3f, .2f)); Tinta.Trazo(p, col, g, V(.14f, .06f), V(.32f, .2f), V(.14f, .34f)); Tinta.Trazo(p, col, g, V(-.2f, .02f), V(-.2f, -.36f)); Tinta.Trazo(p, col, g, V(-.34f, -.2f), V(-.2f, -.38f), V(-.06f, -.2f)); break;
                case "rastro": Tinta.Disco(p, V(-.3f, .3f), .07f * s, col); Tinta.Disco(p, V(-.16f, .08f), .09f * s, col); Tinta.Disco(p, V(.05f, -.06f), .11f * s, col); Tinta.Disco(p, V(.28f, -.24f), .14f * s, col); break;
                case "cerebro": foreach (var a in new[] { V(-.32f, -.24f), V(-.32f, .24f) }) { Tinta.Trazo(p, col, g * .7f, a, V(.02f, 0)); Tinta.Disco(p, a, .11f * s, col); } Tinta.Trazo(p, col, g * .7f, V(.02f, 0), V(.34f, 0)); Tinta.Disco(p, V(.02f, 0), .13f * s, col); Tinta.Disco(p, V(.34f, 0), .11f * s, col); break;
                case "atras": Tinta.Trazo(p, col, g * 1.2f, V(.14f, -.3f), V(-.18f, 0), V(.14f, .3f)); break;
                case "deshacer": case "rehacer":
                    float d = k == "deshacer" ? 1 : -1; p.strokeColor = col; p.lineWidth = g; p.lineCap = LineCap.Round; p.BeginPath(); p.MoveTo(V(-.34f * d, -.1f)); p.LineTo(V(.1f * d, -.1f)); p.BezierCurveTo(V(.44f * d, -.1f), V(.44f * d, .34f), V(.1f * d, .34f)); p.LineTo(V(-.1f * d, .34f)); p.Stroke();
                    Tinta.Trazo(p, col, g, V(-.16f * d, -.3f), V(-.36f * d, -.1f), V(-.16f * d, .1f)); break;
                case "play": Tinta.Poli(p, col, V(-.24f, -.34f), V(.36f, 0), V(-.24f, .34f)); break;
                case "pausa": Tinta.Caja(p, c.x - .27f * s, c.y - .32f * s, .19f * s, .64f * s, col); Tinta.Caja(p, c.x + .08f * s, c.y - .32f * s, .19f * s, .64f * s, col); break;
                case "mas": Tinta.Trazo(p, col, g * 1.2f, V(-.3f, 0), V(.3f, 0)); Tinta.Trazo(p, col, g * 1.2f, V(0, -.3f), V(0, .3f)); break;
                case "bien": Tinta.Trazo(p, col, g * 1.5f, V(-.3f, .02f), V(-.08f, .26f), V(.34f, -.26f)); break;
                case "mal": Tinta.Trazo(p, col, g * 1.5f, V(-.26f, -.26f), V(.26f, .26f)); Tinta.Trazo(p, col, g * 1.5f, V(.26f, -.26f), V(-.26f, .26f)); break;
                case "menos": Tinta.Trazo(p, col, g * 1.2f, V(-.3f, 0), V(.3f, 0)); break;
            }
        }
    }

    /// El escenario visto desde arriba: es el mapa de verdad, no una imagen.
    /// La cara de un personaje, con el mismo dibujo que en las historietas.
    public class Retrato : VisualElement
    {
        readonly Lapiz l = new Lapiz();
        public Retrato(LaboratorioIA.RL.CharacterKind k)
        { AddToClassList("tl-retrato"); pickingMode = PickingMode.Ignore; generateVisualContent += g => { var r = contentRect; if (r.width < 12) return; l.Empezar(g.painter2D, r); float w = l.Ancho / 2; if (k == LaboratorioIA.RL.CharacterKind.Persona) Elenco.Persona(l, w, .98f, .95f, Cara.Normal, 1.3f); else if (k == LaboratorioIA.RL.CharacterKind.Coche) Elenco.Coche(l, w, .92f, .8f, Cara.Normal, 1.3f); else if (k == LaboratorioIA.RL.CharacterKind.Rata) Elenco.Rata(l, w * 1.04f, .98f, .88f, Cara.Normal, 1.3f); else Elenco.Cubo(l, w, .97f, .9f, Cara.Normal, 1.3f); }; }
    }

    public class MiniMapa : VisualElement
    {
        Mapa m; readonly float margen;
        public MiniMapa(Mapa m, float margen = 0.5f) { this.m = m; this.margen = margen; AddToClassList("tl-mini"); pickingMode = PickingMode.Ignore; generateVisualContent += Dibuja; }
        public void Poner(Mapa n) { m = n; MarkDirtyRepaint(); }
        void Dibuja(MeshGenerationContext g)
        {
            var p = g.painter2D; var r = contentRect; if (r.width < 8) return;
            float s = Mathf.Min(r.width / (m.ancho + margen * 2), r.height / (m.alto + margen * 2)), x0 = r.center.x - s * m.ancho / 2, y0 = r.center.y + s * m.alto / 2;
            Vector2 P(float x, float y) => new Vector2(x0 + x * s, y0 - y * s);
            p.strokeColor = Tinta.A(Tinta.Linea, 0.75f); p.lineWidth = 1;
            p.BeginPath(); for (int x = 0; x <= m.ancho; x++) { p.MoveTo(P(x, 0)); p.LineTo(P(x, m.alto)); } for (int y = 0; y <= m.alto; y++) { p.MoveTo(P(0, y)); p.LineTo(P(m.ancho, y)); } p.Stroke();
            for (int y = 0; y < m.alto; y++) for (int x = 0; x < m.ancho; x++)
            {
                char c = m.Celda(x, y); if (c == Mapa.Suelo) continue;
                if (c == Mapa.Pared || c == Mapa.Lava)
                {   // las casillas seguidas se pintan de una vez, sin juntas
                    if (x > 0 && m.Celda(x - 1, y) == c) continue; int n = 1; while (x + n < m.ancho && m.Celda(x + n, y) == c) n++;
                    var a = P(x, y + 1); Tinta.Caja(p, a.x, a.y - 0.3f, s * n, s + 0.6f, c == Mapa.Pared ? Tinta.Papel : Tinta.Rojo); continue;
                }
                Tinta.Pieza(p, c, P(x + .5f, y + .5f), s * 1.15f);
            }
            Tinta.Pieza(p, 'A', P(m.inicioX + .5f, m.inicioY + .5f), s * 1.25f); Tinta.Pieza(p, 'B', P(m.metaX + .5f, m.metaY + .5f), s * 1.35f);
        }
    }

    /// Deslizador de 0 a 1 con una marca en lo recomendado. Se maneja con raton o con las flechas del teclado.
    public class Deslizador : VisualElement
    {
        public float valor; public event Action<float> Cambia, Suelta; readonly VisualElement lleno, bola;
        public Deslizador(float v)
        {
            AddToClassList("tl-desl"); focusable = true;
            Ui.El("tl-desl-via", this).pickingMode = PickingMode.Ignore; Ui.El("tl-desl-marca", this).pickingMode = PickingMode.Ignore;
            lleno = Ui.El("tl-desl-lleno", this); lleno.pickingMode = PickingMode.Ignore; bola = Ui.El("tl-desl-bola", this); bola.pickingMode = PickingMode.Ignore; Poner(v);
            RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; this.CapturePointer(e.pointerId); De(e.localPosition.x); e.StopPropagation(); });
            RegisterCallback<PointerMoveEvent>(e => { if (this.HasPointerCapture(e.pointerId)) De(e.localPosition.x); });
            RegisterCallback<PointerUpEvent>(e => { if (!this.HasPointerCapture(e.pointerId)) return; this.ReleasePointer(e.pointerId); Suelta?.Invoke(valor); });
            RegisterCallback<KeyDownEvent>(e => { float d = e.keyCode == KeyCode.RightArrow ? .1f : e.keyCode == KeyCode.LeftArrow ? -.1f : 0; if (d == 0) return; Poner(valor + d); Cambia?.Invoke(valor); Suelta?.Invoke(valor); e.StopPropagation(); });
        }
        void De(float x) { float v = Mathf.Clamp01((x - 9) / Mathf.Max(1, contentRect.width - 18)); v = Mathf.Abs(v - .5f) < .04f ? .5f : Mathf.Round(v * 20) / 20f; if (Mathf.Approximately(v, valor)) return; Poner(v); Cambia?.Invoke(valor); }
        public void Poner(float v) { valor = Mathf.Clamp01(v); lleno.style.width = Length.Percent(valor * 100); bola.style.left = Length.Percent(valor * 100); }
    }

    /// La linea de vida del cerebro: cuantas veces llega (alto) segun lo que ha practicado (ancho). Arrastrarla lleva a ese momento.
    public class LineaDeVida : VisualElement
    {
        public readonly List<Foto> fotos = new List<Foto>(); public List<Foto> antes; public string antesTexto;
        public int elegida = -1;                 // -1 = lo ultimo que ha aprendido
        public event Action<int> Elegir; readonly Label arriba, abajo, fin, rotulo, gris;
        const float L = 92, R = 20, T = 12, B = 31;
        public LineaDeVida()
        {
            AddToClassList("tl-vida"); focusable = true; generateVisualContent += Dibuja;
            arriba = Ui.Text("Llega siempre", "tl-eje", this); abajo = Ui.Text("Nunca llega", "tl-eje", this); fin = Ui.Text("", "tl-eje", this); rotulo = Ui.Text("", "tl-vida-rotulo", this); gris = Ui.Text("", "tl-vida-gris", this);
            foreach (var l in new[] { arriba, abajo, fin, rotulo, gris }) { l.pickingMode = PickingMode.Ignore; l.style.position = Position.Absolute; }
            arriba.style.top = T - 9; arriba.style.left = 0; abajo.style.bottom = B - 9; abajo.style.left = 0; fin.style.bottom = 0; fin.style.right = R;
            RegisterCallback<PointerDownEvent>(e => { if (e.button != 0 || fotos.Count < 2) return; this.CapturePointer(e.pointerId); De(e.localPosition.x); });
            RegisterCallback<PointerMoveEvent>(e => { if (this.HasPointerCapture(e.pointerId)) De(e.localPosition.x); });
            RegisterCallback<PointerUpEvent>(e => { if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId); });
            RegisterCallback<KeyDownEvent>(e => { int d = e.keyCode == KeyCode.RightArrow ? 1 : e.keyCode == KeyCode.LeftArrow ? -1 : 0; if (d == 0 || fotos.Count < 2) return; int i = (elegida < 0 ? fotos.Count - 1 : elegida) + d; Pon(Mathf.Clamp(i, 0, fotos.Count - 1)); e.StopPropagation(); });
            RegisterCallback<GeometryChangedEvent>(e => Refrescar());
        }
        float Max { get { float m = fotos.Count > 0 ? fotos[fotos.Count - 1].practicas : 0; if (antes != null && antes.Count > 0) m = Mathf.Max(m, antes[antes.Count - 1].practicas); return Mathf.Max(100, m); } }
        // las primeras practicas ocupan mas sitio: es donde pasa casi todo
        float X(float practicas) => L + (contentRect.width - L - R) * Mathf.Pow(practicas / Max, 0.6f);
        float Y(float a) => T + (contentRect.height - T - B) * (1 - a);
        void De(float x) { int b = 0; for (int i = 1; i < fotos.Count; i++) if (Mathf.Abs(X(fotos[i].practicas) - x) < Mathf.Abs(X(fotos[b].practicas) - x)) b = i; Pon(b); }
        void Pon(int i) { elegida = i >= fotos.Count - 1 ? -1 : i; Refrescar(); Elegir?.Invoke(elegida); }

        public void Refrescar()
        {
            bool hay = fotos.Count > 1; fin.text = hay ? Narrador.Num((int)Max) + " prácticas" : ""; rotulo.style.display = hay ? DisplayStyle.Flex : DisplayStyle.None;
            if (hay && contentRect.width > 50)
            {
                var f = elegida < 0 ? fotos[fotos.Count - 1] : fotos[elegida]; rotulo.text = $"Práctica {Narrador.Num(f.practicas)}: llega {Mathf.RoundToInt(f.aciertos * 10)} de 10";
                rotulo.style.left = Mathf.Clamp(X(f.practicas) - 86, L, contentRect.width - R - 176); rotulo.style.bottom = 0;
                fin.style.display = X(f.practicas) > contentRect.width - R - 200 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            gris.style.display = antes != null && antes.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            if (antes != null && antes.Count > 1)
            {
                var u = antes[antes.Count - 1]; gris.text = "Antes, " + antesTexto; float x = X(u.practicas);
                bool izq = x > contentRect.width * 0.6f; gris.style.left = izq ? StyleKeyword.Auto : x + 10; gris.style.right = izq ? contentRect.width - x + 10 : StyleKeyword.Auto; gris.style.top = Mathf.Clamp(Y(u.aciertos) + (u.aciertos > .5f ? 6 : -24), 0, contentRect.height - B - 20);
            }
            MarkDirtyRepaint();
        }

        void Dibuja(MeshGenerationContext g)
        {
            var p = g.painter2D; float w = contentRect.width, h = contentRect.height; if (w < 60 || h < 40) return; var tinta = resolvedStyle.color;
            for (int i = 0; i <= 2; i++) { p.strokeColor = Tinta.A(tinta, i == 2 ? .5f : .14f); p.lineWidth = 1; p.BeginPath(); p.MoveTo(new Vector2(L, Y(i == 2 ? 0 : 1 - i * .5f))); p.LineTo(new Vector2(w - R, Y(i == 2 ? 0 : 1 - i * .5f))); p.Stroke(); }
            void Curva(List<Foto> l, Color c, float gr) { p.strokeColor = c; p.lineWidth = gr; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round; p.BeginPath(); for (int i = 0; i < l.Count; i++) { var v = new Vector2(X(l[i].practicas), Y(l[i].aciertos)); if (i == 0) p.MoveTo(v); else p.LineTo(v); } p.Stroke(); }
            if (antes != null && antes.Count > 1) Curva(antes, Tinta.A(tinta, .38f), 2.5f);
            if (fotos.Count < 1) return;
            if (fotos.Count > 1)
            {
                p.fillColor = Tinta.A(Tinta.Naranja, .16f); p.BeginPath(); p.MoveTo(new Vector2(X(0), Y(0))); foreach (var f in fotos) p.LineTo(new Vector2(X(f.practicas), Y(f.aciertos))); p.LineTo(new Vector2(X(fotos[fotos.Count - 1].practicas), Y(0))); p.ClosePath(); p.Fill();
                Curva(fotos, Tinta.Naranja, 3.5f);
            }
            var s = elegida < 0 ? fotos[fotos.Count - 1] : fotos[Mathf.Min(elegida, fotos.Count - 1)]; float x = X(s.practicas);
            p.strokeColor = tinta; p.lineWidth = 1.5f; p.BeginPath(); p.MoveTo(new Vector2(x, 2)); p.LineTo(new Vector2(x, h - B)); p.Stroke();
            Tinta.Disco(p, new Vector2(x, Y(s.aciertos)), 8.5f, tinta); Tinta.Disco(p, new Vector2(x, Y(s.aciertos)), 5.5f, Tinta.Naranja);
        }
    }
}
