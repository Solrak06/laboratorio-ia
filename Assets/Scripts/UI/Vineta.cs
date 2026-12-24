// Una vineta de comic: rotulo arriba, dibujo animado, trama impresa y un marco de tinta torcido a mano.
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.UI
{
    public class Grito { public string t; public float x, y, giro, de, a, cuerpo = .13f; public Color color = Tinta.Amarillo; public Grito(string t, float x, float y, float giro, float de, float a) { this.t = t; this.x = x; this.y = y; this.giro = giro; this.de = de; this.a = a; } }

    /// Lo que pasa en una vineta. fondo se dibuja una vez; pinta, en cada paso (t va de 0 a dura y vuelve a empezar).
    public class Escena
    {
        public Action<Lapiz> fondo; public Action<Lapiz, float> pinta; public string texto; public float dura = 4, quieta = 1.5f; public Grito[] gritos = new Grito[0]; public Color trama = Tinta.A(Tinta.Negro, .13f); public bool sinTrama;
    }

    public class Vineta : VisualElement
    {
        /// Vinetas moviendose ahora mismo: mientras haya alguna, la pantalla no se duerme.
        public static int Vivas; public static bool Quietas;   // Quietas = ajuste «animaciones: no»
        Escena e; readonly VisualElement capa, atras, marco; readonly Label rotulo; readonly System.Collections.Generic.List<(Grito g, Label l)> gritos = new System.Collections.Generic.List<(Grito, Label)>(); readonly Lapiz lap = new Lapiz();
        float t, antes; bool viva; IVisualElementScheduledItem reloj; readonly int forma; public Func<Color> papel = () => Tinta.Papel; public float retraso;
        /// Avisa cada vez que la escena da la vuelta: asi una pagina va moviendo sus vinetas por turnos.
        public Action Vuelta; public Label Rotulo => rotulo;

        public Vineta(Escena e, int forma = 0, bool rotulada = true)
        {
            this.forma = forma; AddToClassList("tb-vineta"); style.overflow = Overflow.Hidden; pickingMode = PickingMode.Ignore; style.flexDirection = FlexDirection.Column;
            if (rotulada) { rotulo = Ui.Text("", "tb-rotulo", this); rotulo.pickingMode = PickingMode.Ignore; }
            var caja = Ui.El("tb-dibujo", this); caja.pickingMode = PickingMode.Ignore; caja.style.flexGrow = 1; caja.style.overflow = Overflow.Hidden;
            atras = Capa(caja); atras.generateVisualContent += g => { if (Bien(atras)) { lap.Empezar(g.painter2D, atras.contentRect); this.e.fondo?.Invoke(lap); if (!this.e.sinTrama) Trama(g.painter2D, atras.contentRect); } };
            capa = Capa(caja); capa.generateVisualContent += g => { if (Bien(capa)) { lap.Empezar(g.painter2D, capa.contentRect); this.e.pinta?.Invoke(lap, t); } }; capa.RegisterCallback<GeometryChangedEvent>(_ => Gritos());
            marco = Capa(this); marco.generateVisualContent += Marco; RegisterCallback<DetachFromPanelEvent>(_ => Parar()); Poner(e);
        }
        static bool Bien(VisualElement v) => v.contentRect.width > 20 && v.contentRect.height > 20;
        static VisualElement Capa(VisualElement p) { var c = new VisualElement { pickingMode = PickingMode.Ignore }; c.style.position = Position.Absolute; c.style.left = c.style.right = c.style.top = c.style.bottom = 0; p.Add(c); return c; }

        public void Poner(Escena n)
        {
            e = n; t = n.quieta; if (rotulo != null) rotulo.text = n.texto ?? ""; foreach (var g in gritos) g.l.RemoveFromHierarchy(); gritos.Clear();
            foreach (var g in n.gritos) { var l = Ui.Text(g.t, "tb-grito", capa); l.pickingMode = PickingMode.Ignore; l.style.color = g.color; l.style.position = Position.Absolute; l.style.rotate = new Rotate(g.giro); gritos.Add((g, l)); }
            Gritos(); atras.MarkDirtyRepaint(); capa.MarkDirtyRepaint();
        }
        void Gritos()
        {
            float alto = capa.contentRect.height, w = capa.contentRect.width; if (!(alto > 20)) return; float h = Lapiz.Unidad(capa.contentRect);
            foreach (var (g, l) in gritos)
            {
                float f = t < g.de || t > g.a ? 0 : Mathf.Min(1, (t - g.de) / .16f), s = f < 1 ? f * 1.25f : 1 + .25f * Mathf.Exp(-(t - g.de - .16f) * 16); l.style.display = f > 0 ? DisplayStyle.Flex : DisplayStyle.None; if (f <= 0) continue;
                l.style.fontSize = g.cuerpo * h; l.style.unityTextOutlineWidth = Mathf.Max(1, h * .006f); l.style.unityTextOutlineColor = Tinta.Negro; l.style.left = g.x * w; l.style.top = alto - h * (1 - g.y); l.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50)); l.style.scale = new Scale(new Vector2(s, s));
            }
        }

        /// Con un tebeo abierto (Tapadas), las viñetas de debajo no se mueven: esperan a que se cierre.
        public static bool Tapadas; public bool debajo;
        /// Empieza a moverse desde el principio (o sigue parada si el usuario ha quitado las animaciones).
        public void Mover(bool si)
        {
            if (!si || Quietas) { Parar(); t = e.quieta; Gritos(); capa.MarkDirtyRepaint(); return; } if (viva) return; if (debajo && Tapadas) { schedule.Execute(() => Mover(true)).StartingIn(250); return; } viva = true; Vivas++; t = -retraso; antes = Time.unscaledTime;
            reloj = schedule.Execute(() => { if (debajo && Tapadas) { Parar(); Mover(true); return; } float a = Time.unscaledTime; t += Mathf.Min(.1f, a - antes); antes = a; bool vuelta = t >= e.dura; if (vuelta) t -= e.dura; if (vuelta && Vuelta != null) { Vuelta(); if (!viva) return; } if (!(worldBound.width > 1)) return; Gritos(); capa.MarkDirtyRepaint(); }).Every(33);
        }
        void Parar() { if (!viva) return; viva = false; Vivas--; reloj?.Pause(); reloj = null; }

        void Trama(Painter2D p, Rect r)
        {   // puntos de imprenta que se apagan hacia el centro, desde una esquina
            float paso = Mathf.Max(7, r.height * .032f); bool der = forma % 2 == 1; p.fillColor = e.trama; int n = (int)(r.width * .62f / paso), m = (int)(r.height * .62f / paso); p.BeginPath();
            for (int i = 0; i < n; i++) for (int j = 0; j < m; j++)
            { float k = 1 - (i / (float)n + j / (float)m) * 1.02f; if (k <= .06f) continue; float ra = paso * .46f * k, x = (i + (j % 2) * .5f) * paso, y = j * paso; var c = new Vector2(der ? r.width - x : x, y); p.MoveTo(c + new Vector2(ra, 0)); p.LineTo(c + new Vector2(0, ra)); p.LineTo(c - new Vector2(ra, 0)); p.LineTo(c - new Vector2(0, ra)); p.ClosePath(); }
            p.Fill();
        }

        static readonly float[][] Formas = { new[] { 2f, 0, 0, 9, 8, 1, 0, 7 }, new[] { 9f, 3, 1, 0, 0, 8, 7, 0 }, new[] { 0f, 8, 9, 0, 2, 0, 5, 9 }, new[] { 6f, 0, 0, 6, 9, 5, 0, 1 } };
        void Marco(MeshGenerationContext g)
        {
            var r = marco.contentRect; if (r.width < 20) return; var p = g.painter2D; var f = Formas[forma % 4]; float k = Mathf.Clamp(r.height / 300, .5f, 1.4f), w = r.width, h = r.height; const float b = 2;
            Vector2 A = new Vector2(b + f[0] * k, b + f[1] * k), B = new Vector2(w - b - f[2] * k, b + f[3] * k), C = new Vector2(w - b - f[4] * k, h - b - f[5] * k), D = new Vector2(b + f[6] * k, h - b - f[7] * k); var o = new[] { new Vector2(-1, -1), new Vector2(w + 1, -1), new Vector2(w + 1, h + 1), new Vector2(-1, h + 1) }; var v = new[] { A, B, C, D }; p.fillColor = papel();
            p.BeginPath(); foreach (var q in new[] { o, v }) { p.MoveTo(q[0]); for (int i = 1; i < 4; i++) p.LineTo(q[i]); p.ClosePath(); } p.Fill(FillRule.OddEven);   // papel con un agujero, de una pieza: en trozos se veia la junta en las esquinas
            p.strokeColor = Tinta.Negro; p.lineWidth = Mathf.Clamp(h * .011f, 2.2f, 4.5f); p.lineJoin = LineJoin.Miter; p.BeginPath(); p.MoveTo(A); p.LineTo(B); p.LineTo(C); p.LineTo(D); p.ClosePath(); p.Stroke();
        }
        public void Repintar() { marco.MarkDirtyRepaint(); }
    }
}
