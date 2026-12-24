// Piezas de interfaz reutilizables (UI Toolkit) con el estilo de Lab.uss.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.UI
{
    public static class Ui
    {
        public static Func<string, Texture2D> Icon;   // nombre -> textura (lo da GameApp)

        public static VisualElement El(string cls = null, VisualElement parent = null)
        {
            var e = new VisualElement();
            if (cls != null) foreach (var c in cls.Split(' ')) e.AddToClassList(c);
            parent?.Add(e);
            return e;
        }

        public static Label Text(string text, string cls = "t-body", VisualElement parent = null)
        {
            var l = new Label(text);
            foreach (var c in cls.Split(' ')) l.AddToClassList(c);
            parent?.Add(l);
            return l;
        }

        public static VisualElement IconEl(string icon, string cls = "icon", VisualElement parent = null)
        {
            var e = El(cls, parent);
            var t = Icon?.Invoke(icon);
            if (t) e.style.backgroundImage = new StyleBackground(t);
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        public static Button Btn(string text, Action onClick, string cls = "btn", string icon = null, VisualElement parent = null)
        {
            var b = new Button(onClick);
            foreach (var c in cls.Split(' ')) b.AddToClassList(c);
            if (icon != null) IconEl(icon, "icon", b);
            if (!string.IsNullOrEmpty(text)) { var l = new Label(text); l.pickingMode = PickingMode.Ignore; b.Add(l); }
            parent?.Add(b);
            return b;
        }

        /// Panel con sombra suave (la sombra es una capa 9-slice detras).
        public static VisualElement Panel(VisualElement parent, string extra = null)
        {
            var wrap = El("shadow-wrap", parent);
            El("shadow", wrap).pickingMode = PickingMode.Ignore;
            var p = El("panel" + (extra != null ? " " + extra : ""), wrap);
            return p;
        }

        public static VisualElement Kv(VisualElement parent, string k, out Label v)
        {
            var row = El("kv", parent);
            Text(k, "kv-k", row);
            v = Text("", "kv-v", row);
            return row;
        }

        // tabla debil: cuando una pantalla se cierra, sus pistas desaparecen con ella (antes retenia en memoria todas las pantallas abiertas)
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, string> hints = new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, string>();

        /// Explicacion al pasar el raton. Aparece encima si el boton esta en la mitad inferior
        /// de la pantalla (barra de abajo) y debajo si esta arriba; centrada y sin salirse.
        public static void Hint(VisualElement target, VisualElement layer, string text)
        {
            hints.Remove(target); hints.Add(target, text ?? "");
            Label tip = null;
            target.RegisterCallback<PointerEnterEvent>(e => { tip?.RemoveFromHierarchy(); tip = ShowHint(target, layer); });
            target.RegisterCallback<PointerLeaveEvent>(e => { tip?.RemoveFromHierarchy(); tip = null; });
            target.RegisterCallback<DetachFromPanelEvent>(e => { tip?.RemoveFromHierarchy(); tip = null; });
        }

        public static Label ShowHint(VisualElement target, VisualElement layer)
        {
            if (!hints.TryGetValue(target, out var text)) return null;
            var tip = Text(text, "hint", layer);
            tip.pickingMode = PickingMode.Ignore;
            tip.style.opacity = 0;   // invisible hasta conocer su tamano
            tip.RegisterCallback<GeometryChangedEvent>(e =>
            {
                var wb = target.worldBound; var lb = layer.worldBound;
                float w = tip.resolvedStyle.width, h = tip.resolvedStyle.height;
                bool above = wb.center.y > lb.height * 0.55f || wb.yMax + h + 12 > lb.height - 8;
                float x = Mathf.Clamp(wb.center.x - w / 2, 8, Mathf.Max(8, lb.width - w - 8));
                float y = above ? wb.yMin - h - 10 : wb.yMax + 10;
                tip.style.left = x; tip.style.top = Mathf.Clamp(y, 8, Mathf.Max(8, lb.height - h - 8));
                tip.style.opacity = 1;
            });
            return tip;
        }
    }

    /// Grafica de lineas con datos reales (sin valores inventados).
    public class LineChart : VisualElement
    {
        public readonly List<float> values = new List<float>();     // 0..1
        public readonly List<float> values2 = new List<float>();    // serie secundaria opcional (0..1)
        public readonly List<int> markers = new List<int>();        // indices con marca (p. ej. prueba superada)
        public string emptyText = "Sin datos todavia";
        public Color line = new Color(0.85f, 0.47f, 0.25f), line2 = new Color(0.16f, 0.62f, 0.56f);
        public Color grid = new Color(0.92f, 0.88f, 0.82f);
        readonly Label empty;

        public LineChart()
        {
            AddToClassList("chart");
            generateVisualContent += Draw;
            empty = new Label(emptyText); empty.AddToClassList("t-small");
            empty.style.position = Position.Absolute; empty.style.left = 40; empty.style.top = 50;
            Add(empty);
        }

        public void Refresh() { empty.text = emptyText; empty.style.display = values.Count < 2 ? DisplayStyle.Flex : DisplayStyle.None; MarkDirtyRepaint(); }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = contentRect;
            float l = 34, t = 6, w = r.width - l - 6, h = r.height - t - 20;
            if (w <= 10 || h <= 10) return;
            p.lineWidth = 1;
            for (int i = 0; i <= 4; i++)
            {
                float y = t + h * i / 4f;
                p.strokeColor = grid; p.BeginPath(); p.MoveTo(new Vector2(l, y)); p.LineTo(new Vector2(l + w, y)); p.Stroke();
            }
            if (values.Count < 2) return;
            int n = values.Count;
            Vector2 Pt(int i, float v) => new Vector2(l + w * i / (n - 1f), t + h * (1 - Mathf.Clamp01(v)));
            // area bajo la curva
            p.fillColor = new Color(line.r, line.g, line.b, 0.14f);
            p.BeginPath(); p.MoveTo(new Vector2(l, t + h));
            for (int i = 0; i < n; i++) p.LineTo(Pt(i, values[i]));
            p.LineTo(new Vector2(l + w, t + h)); p.ClosePath(); p.Fill();
            p.strokeColor = line; p.lineWidth = 2.5f; p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(Pt(0, values[0])); for (int i = 1; i < n; i++) p.LineTo(Pt(i, values[i])); p.Stroke();
            if (values2.Count == n)
            {
                p.strokeColor = line2; p.lineWidth = 2f;
                p.BeginPath(); p.MoveTo(Pt(0, values2[0])); for (int i = 1; i < n; i++) p.LineTo(Pt(i, values2[i])); p.Stroke();
            }
            p.fillColor = line2;
            foreach (var m in markers)
            {
                if (m < 0 || m >= n) continue;
                var c = Pt(m, values[m]);
                p.BeginPath(); p.Arc(c, 4.5f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
            }
        }
    }
}
