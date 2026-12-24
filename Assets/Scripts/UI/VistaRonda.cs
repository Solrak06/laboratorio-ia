// La ultima ronda de practica, con sus datos de verdad: una barra por intento. Se cuenta en tres tiempos que se repiten:
// practican (crecen), se comparan (se marcan las buenas) y cambia (el resto se apaga).
using System;
using LaboratorioIA.RL;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.UI
{
    public class VistaRonda : VisualElement
    {
        public const float Tiempo = 1.1f;   // lo que dura cada uno de los tres tiempos
        Ronda r, espera; float[] alto = new float[0]; bool[] buena, llega; float media, t; public int Fase { get; private set; } = -1; public Ronda Vista => r;
        /// Avisa al cambiar de tiempo: 0 practica, 1 compara, 2 cambia.
        public event Action<int> Cambia; public bool ConMedia;

        public VistaRonda() { AddToClassList("tl-ronda"); pickingMode = PickingMode.Ignore; generateVisualContent += Dibuja; }

        public void Vaciar() { r = espera = null; Fase = -1; t = 0; MarkDirtyRepaint(); }
        public void Poner(Ronda n) { espera = n; }

        /// Avanza la explicacion. viva = sigue practicando; si no, se queda en la ultima ronda con las buenas marcadas.
        public void Avanza(float dt, bool viva)
        {
            if (r == null) { if (espera == null) return; Coge(); t = 0; Fase = 0; Cambia?.Invoke(0); }
            if (!viva) { if (Fase == 1 && t >= Tiempo * 1.5f) return; if (espera != r) Coge(); Fase = 1; t = Tiempo * 1.5f; Cambia?.Invoke(-1); MarkDirtyRepaint(); return; }
            float antes = t; t += dt; int f = (int)(t / Tiempo); if (f > 2) { t = 0; f = 0; antes = -1; Coge(); }
            if (f != Fase) { Fase = f; Cambia?.Invoke(f); } if (t - f * Tiempo < .5f || antes < 0) MarkDirtyRepaint();   // entre tiempo y tiempo no hay nada que redibujar
        }
        void Coge()
        {
            r = espera; int n = r.nota.Length; var o = new int[n]; for (int i = 0; i < n; i++) o[i] = i; Array.Sort(o, (a, b) => r.nota[b].CompareTo(r.nota[a]));
            float mn = float.MaxValue, mx = float.MinValue; foreach (var v in r.nota) { mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); } float d = Mathf.Max(.02f, mx - mn); float A(float v) => .12f + .88f * (v - mn) / d;
            alto = new float[n]; buena = new bool[n]; llega = new bool[n]; for (int i = 0; i < n; i++) { alto[i] = A(r.nota[o[i]]); buena[i] = r.elegida[o[i]]; llega[i] = r.llega[o[i]]; } media = A(r.media);
        }

        void Dibuja(MeshGenerationContext g)
        {
            if (r == null || alto.Length == 0) return; var p = g.painter2D; var q = contentRect; if (q.width < 40 || q.height < 40) return; var tinta = resolvedStyle.color; float u = t - Fase * Tiempo; float S(float x) { x = Mathf.Clamp01(x); return 1 - (1 - x) * (1 - x) * (1 - x); }
            int n = alto.Length; float paso = q.width / n, w = Mathf.Min(26, paso * .72f), suelo = q.height - 2, h = q.height - 24;
            for (int i = 0; i < n; i++)
            {
                float sube = Fase == 0 ? S((u - i * .012f) / .38f) : 1, marca = Fase == 0 ? 0 : Fase == 1 ? S((u - i * .01f) / .3f) : 1, fuera = Fase == 2 && !buena[i] ? S(u / .4f) : 0;
                float x = paso * (i + .5f), al = h * alto[i] * sube * (1 - fuera * .72f); var c = Color.Lerp(Tinta.A(tinta, .34f), buena[i] ? Tinta.Naranja : Tinta.A(tinta, .2f), marca);
                Tinta.Caja(p, x - w / 2, suelo - al, w, al, c); if (llega[i] && sube > .9f) { float y = suelo - al - 3, s = Mathf.Min(1, w / 15); Tinta.Trazo(p, tinta, 1.4f, new Vector2(x - 3 * s, y), new Vector2(x - 3 * s, y - 14 * s)); Tinta.Poli(p, Tinta.Amarillo, new Vector2(x - 3 * s, y - 15 * s), new Vector2(x + 7 * s, y - 11 * s), new Vector2(x - 3 * s, y - 7 * s)); }
            }
            Tinta.Caja(p, 0, suelo, q.width, 2, Tinta.A(tinta, .6f)); if (ConMedia && Fase > 0) { float y = suelo - h * media; for (float x = 0; x < q.width; x += 11) Tinta.Caja(p, x, y - 1, 6, 2, tinta); }
        }
    }

    /// Los diez intentos del ultimo examen: naranja, ha llegado.
    public class Diez : VisualElement
    {
        int bien = -1; public Diez() { AddToClassList("tl-diez-d"); pickingMode = PickingMode.Ignore; generateVisualContent += Dibuja; }
        public void Poner(int n) { if (n == bien) return; bien = n; MarkDirtyRepaint(); }
        void Dibuja(MeshGenerationContext g)
        {
            var p = g.painter2D; var q = contentRect; float s = Mathf.Min(q.height, q.width / 10), r = s * .4f; var tinta = resolvedStyle.color;
            for (int i = 0; i < 10; i++) { var c = new Vector2(s * (i + .5f), q.height / 2); if (i < bien) Tinta.Disco(p, c, r, Tinta.Naranja); p.strokeColor = Tinta.A(tinta, i < bien ? 1 : .45f); p.lineWidth = 1.6f; p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Stroke(); }
        }
    }

    /// Estrellas que saltan una vez, al dominar un escenario. Se quita sola.
    public class Estallido : VisualElement
    {
        float t, antes; readonly Lapiz l = new Lapiz();
        public Estallido()
        {
            pickingMode = PickingMode.Ignore; style.position = Position.Absolute; style.left = style.right = style.top = style.bottom = 0; antes = Time.unscaledTime;
            generateVisualContent += g => { if (contentRect.height < 40) return; l.Empezar(g.painter2D, contentRect); float w = l.Ancho; for (int i = 0; i < 14; i++) { float a = (i * 360f / 14 + i % 3 * 9) * Mathf.Deg2Rad, v = .34f + i * 37 % 10 * .03f, u = 1 - Mathf.Exp(-t * 3.2f), s = Mathf.Min(1, t * 9) * Mathf.Clamp01((1.5f - t) * 2.2f); if (s > .02f) l.Estrella(w / 2 + Mathf.Cos(a) * v * u * 1.35f, .42f + Mathf.Sin(a) * v * u + t * t * .12f, (.022f + i % 3 * .009f) * s, i % 3 == 0 ? Tinta.Naranja : Tinta.Amarillo, 5, .48f, t * 140 + i * 30, .5f * s); } };
            schedule.Execute(() => { float a = Time.unscaledTime; t += Mathf.Min(.05f, a - antes); antes = a; if (t > 1.5f) RemoveFromHierarchy(); else MarkDirtyRepaint(); }).Every(16);
        }
    }
}
