// El lapiz de comic: dibuja con vectores (tinta, colores planos y nada mas) dentro de una vineta.
// Unidades de la vineta: el alto mide 1, el suelo suele estar en y = .82, x va de 0 a Ancho. Y crece hacia abajo.
// Si la vineta es mas alta que ancha, la escena se apoya abajo y arriba sobra pared (hasta y = Arriba).
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace LaboratorioIA.UI
{
    public enum Cara { Normal, Feliz, Mareo, Susto, Duda, Fija, Triste }

    public class Lapiz
    {
        public static readonly Color Tinta = UI.Tinta.C(0x17211D), Blanco = UI.Tinta.C(0xFFFFFF), Papel = UI.Tinta.C(0xFBFAF7);
        public Painter2D p; public float Ancho = 1.5f; public float grosor = .017f;
        Matrix4x4 m; readonly System.Collections.Generic.Stack<(Matrix4x4, float)> pila = new System.Collections.Generic.Stack<(Matrix4x4, float)>(); float esc, baseEsc; public float Arriba;
        /// Pixeles que mide una unidad dentro de un hueco: nunca tanto que los personajes se pisen.
        public static float Unidad(Rect r) => Mathf.Min(r.height, r.width / 1.2f);

        public void Empezar(Painter2D q, Rect r) { p = q; esc = baseEsc = Unidad(r); Ancho = r.width / esc; Arriba = 1 - r.height / esc; pila.Clear(); m = Matrix4x4.TRS(new Vector3(r.x, r.yMax - esc), Quaternion.identity, new Vector3(esc, esc, 1)); p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round; }
        /// Entra en el espacio de una pieza: origen, tamano, giro en grados y estiron (sx, sy).
        public void Dentro(float x, float y, float s = 1, float giro = 0, float sx = 1, float sy = 1) { pila.Push((m, esc)); m = m * Matrix4x4.TRS(new Vector3(x, y), Quaternion.Euler(0, 0, giro), new Vector3(s * sx, s * sy, 1)); esc *= s; }
        public void Fuera() { (m, esc) = pila.Pop(); }
        public Vector2 V(float x, float y) => m.MultiplyPoint3x4(new Vector3(x, y));
        float Escala => esc;
        /// Grosor de la tinta en pixeles. Las piezas pequenas llevan un trazo algo mas fino, para que no se empasten.
        public float G(float k = 1) => Mathf.Max(1f, baseEsc * grosor * k * Mathf.Clamp(Mathf.Pow(esc / baseEsc * 1.9f, .7f), .42f, 1));

        public void Pinta(Color c) { p.fillColor = c; p.Fill(); }
        public void Traza(Color c, float k = 1) { p.strokeColor = c; p.lineWidth = G(k); p.Stroke(); }
        // Las curvas se trazan a segmentos propios: las de Painter2D muy pequenas, o cerradas con ClosePath, se escapan a la esquina del panel.
        Vector2 ini, ult;
        void I(Vector2 v) { p.BeginPath(); p.MoveTo(v); ini = ult = v; }
        void R(Vector2 v) { p.LineTo(v); ult = v; }
        static int Tramos(float largo) => Mathf.Clamp((int)(largo * .16f) + 3, 4, 18);
        void Cu(Vector2 b, Vector2 c) { var a = ult; int n = Tramos((b - a).magnitude + (c - b).magnitude); for (int i = 1; i <= n; i++) { float t = i / (float)n, u = 1 - t; p.LineTo(u * u * a + 2 * u * t * b + t * t * c); } ult = c; }
        void Cb(Vector2 b, Vector2 c, Vector2 d) { var a = ult; int n = Tramos((b - a).magnitude + (c - b).magnitude + (d - c).magnitude); for (int i = 1; i <= n; i++) { float t = i / (float)n, u = 1 - t; p.LineTo(u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d); } ult = d; }
        /// Camino libre para quien dibuja desde fuera: empieza, recta, curva y curva doble (en unidades de la pieza).
        public void Empieza(float x, float y) => I(V(x, y)); public void Recta(float x, float y) => R(V(x, y)); public void Arco(float x1, float y1, float x2, float y2) => Cu(V(x1, y1), V(x2, y2)); public void Doble(float x1, float y1, float x2, float y2, float x3, float y3) => Cb(V(x1, y1), V(x2, y2), V(x3, y3));
        public void Cerrar(Color? c, float tinta = 1) => Cierra(c, tinta);
        void Cierra(Color? relleno, float tinta) { p.ClosePath(); if (relleno.HasValue) Pinta(relleno.Value); if (tinta > 0) Traza(Tinta, tinta); }

        public void Poli(Color? c, float tinta, params float[] xy) { p.BeginPath(); p.MoveTo(V(xy[0], xy[1])); for (int i = 2; i < xy.Length; i += 2) p.LineTo(V(xy[i], xy[i + 1])); Cierra(c, tinta); }
        /// Forma cerrada y redondeada que pasa cerca de los puntos (puntos medios unidos con curvas).
        public void Blanda(Color? c, float tinta, params float[] xy)
        {
            int n = xy.Length / 2; Vector2 P(int i) { i = (i % n + n) % n; return V(xy[i * 2], xy[i * 2 + 1]); }
            I((P(0) + P(1)) / 2); for (int i = 1; i <= n; i++) Cu(P(i), (P(i) + P(i + 1)) / 2); Cierra(c, tinta);
        }
        public void Elipse(float x, float y, float rx, float ry, Color? c, float tinta = 1)
        {
            float px = Mathf.Max((V(x + rx, y) - V(x, y)).magnitude, (V(x, y + ry) - V(x, y)).magnitude); int n = Mathf.Clamp((int)(px * .55f) + 7, 8, 40);
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; var v = V(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry); if (i == 0) I(v); else R(v); } Cierra(c, tinta);
        }
        public void Disco(float x, float y, float r, Color? c, float tinta = 1) => Elipse(x, y, r, r, c, tinta);
        /// Caja con esquinas redondas; inclina desplaza el borde de arriba (vista en tres cuartos).
        public void Caja(float x, float y, float w, float h, float r, Color? c, float tinta = 1, float inclina = 0)
        {
            Vector2 A = V(x + inclina, y), B = V(x + w + inclina, y), C = V(x + w, y + h), D = V(x, y + h); float q = Mathf.Min(r / Mathf.Max(.001f, w), .5f), z = Mathf.Min(r / Mathf.Max(.001f, h), .5f);
            I(Vector2.Lerp(A, B, q)); R(Vector2.Lerp(B, A, q)); Cu(B, Vector2.Lerp(B, C, z)); R(Vector2.Lerp(C, B, z)); Cu(C, Vector2.Lerp(C, D, q)); R(Vector2.Lerp(D, C, q)); Cu(D, Vector2.Lerp(D, A, z)); R(Vector2.Lerp(A, D, z)); Cu(A, Vector2.Lerp(A, B, q)); Cierra(c, tinta);
        }
        public void Linea(Color c, float k, params float[] xy) { p.BeginPath(); p.MoveTo(V(xy[0], xy[1])); for (int i = 2; i < xy.Length; i += 2) p.LineTo(V(xy[i], xy[i + 1])); Traza(c, k); }
        public void Curva(Color c, float k, float x0, float y0, float x1, float y1, float x2, float y2) { I(V(x0, y0)); Cu(V(x1, y1), V(x2, y2)); Traza(c, k); }
        /// Brazo o pata: un trazo gordo de color con su contorno de tinta. ancho en unidades de la pieza.
        public void Miembro(Color c, float ancho, float x0, float y0, float x1, float y1, float x2, float y2)
        {
            float a = ancho * Escala; for (int i = 0; i < 2; i++) { p.strokeColor = i == 0 ? Tinta : c; p.lineWidth = i == 0 ? a + G() * 1.7f : a; I(V(x0, y0)); Cu(V(x1, y1), V(x2, y2)); p.Stroke(); }
        }
        /// Estrella de golpe o de premio.
        public void Estrella(float x, float y, float r, Color c, int puntas = 5, float dentro = .45f, float giro = 0, float tinta = 1)
        { p.BeginPath(); for (int i = 0; i < puntas * 2; i++) { float a = (giro - 90 + i * 180f / puntas) * Mathf.Deg2Rad, q = i % 2 == 0 ? r : r * dentro; var v = V(x + Mathf.Cos(a) * q, y + Mathf.Sin(a) * q); if (i == 0) p.MoveTo(v); else p.LineTo(v); } Cierra(c, tinta); }

        // ---------------------------------------------------------------- caras
        /// Dos ojos y cejas. r = radio del ojo, d = separacion, mira = hacia donde (-1..1).
        public void Ojos(float x, float y, float r, float d, Cara c, float t, float mira = .4f, bool cejas = true)
        {
            float pes = Mathf.Repeat(t, 3.1f) < .12f && c != Cara.Mareo && c != Cara.Susto ? .12f : 1;   // parpadeo
            float fi = Mathf.Clamp(r * esc / (baseEsc * .05f), .42f, 1);
            foreach (int k in new[] { -1, 1 })
            {
                float cx = x + k * d;
                if (c == Cara.Feliz) { Curva(Tinta, 1.5f * fi, cx - r * .85f, y + r * .25f, cx, y - r * 1.1f, cx + r * .85f, y + r * .25f); continue; }
                if (c == Cara.Mareo) { Disco(cx, y, r, Blanco, fi); Linea(Tinta, 1.1f * fi, cx - r * .45f, y - r * .45f, cx + r * .45f, y + r * .45f); Linea(Tinta, 1.1f * fi, cx + r * .45f, y - r * .45f, cx - r * .45f, y + r * .45f); continue; }
                float g = c == Cara.Susto ? 1.18f : 1; Elipse(cx, y, r * g, r * g * pes, Blanco, fi); if (pes < 1) continue; float q = c == Cara.Susto ? .3f : .5f, mx = mira * r * .42f, my = c == Cara.Duda ? -r * .35f : c == Cara.Fija ? r * .2f : 0;
                Disco(cx + mx, y + my, r * q, Tinta, 0); if (q > .4f) Disco(cx + mx + r * .16f, y + my - r * .18f, r * .15f, Blanco, 0);
                if (cejas) { float e = c == Cara.Fija || c == Cara.Normal ? k * .28f : c == Cara.Susto || c == Cara.Triste ? -k * .35f : k > 0 ? -.35f : .1f, h = y - r * (c == Cara.Susto ? 1.75f : 1.45f); Linea(Tinta, 1.7f * fi, cx - r * .6f, h + r * e * .6f * -1, cx + r * .6f, h + r * e * .6f); }
            }
        }
        public void Boca(float x, float y, float a, Cara c)
        {
            switch (c)
            {
                case Cara.Feliz: I(V(x - a, y - a * .25f)); Cu(V(x, y + a * 1.9f), V(x + a, y - a * .25f)); Cierra(UI.Tinta.C(0x8E2A20), 1); break;
                case Cara.Susto: Elipse(x, y + a * .2f, a * .42f, a * .55f, UI.Tinta.C(0x8E2A20)); break;
                case Cara.Mareo: I(V(x - a, y)); Cu(V(x - a * .5f, y - a * .6f), V(x, y)); Cu(V(x + a * .5f, y + a * .6f), V(x + a, y)); Traza(Tinta, 1.2f); break;
                case Cara.Triste: Curva(Tinta, 1.2f, x - a * .8f, y + a * .4f, x, y - a * .5f, x + a * .8f, y + a * .4f); break;
                case Cara.Duda: Linea(Tinta, 1.2f, x - a * .5f, y + a * .15f, x + a * .5f, y - a * .15f); break;
                default: Curva(Tinta, 1.2f, x - a * .7f, y, x, y + a * .55f, x + a * .7f, y - a * .1f); break;
            }
        }
    }

    /// Los personajes y las cosas. Origen en los pies, alto aproximado 1, miran a la derecha. fase = paso (radianes).
    public static class Elenco
    {
        static Color C(int h) => Tinta.C(h); static readonly Color T = Lapiz.Tinta;
        static float S(float x) => Mathf.Sin(x);

        public static void Cubo(Lapiz l, float x, float y, float s, Cara c, float t, float fase = 0, float giro = 0, float ap = 0, float mira = .4f, int dir = 1)
        {   // ap = aplastado (0..1): se ensancha lo que pierde de alto
            l.Dentro(x, y, s, giro, dir * (1 + ap * .35f), 1 - ap * .35f); float b = Mathf.Abs(S(fase)) * .03f;
            foreach (int k in new[] { -1, 1 }) { float w = S(fase + (k > 0 ? Mathf.PI : 0)); float px = k * .17f + w * .11f, py = -Mathf.Max(0, S(fase + (k > 0 ? Mathf.PI : 0) + 1.6f)) * .07f; if (fase == 0) { px = k * .17f; py = 0; } l.Linea(T, 2.2f, k * .16f, -.2f, px, py - .02f); l.Linea(T, 2.6f, px - .02f, py - .015f, px + .07f, py - .015f); }
            l.Caja(-.4f, -.98f - b, .8f, .82f, .13f, C(0xE8551A)); l.Caja(-.4f, -.98f - b, .68f, .82f, .13f, C(0xFF7A33), 0); l.Caja(-.385f, -.965f - b, .77f, .17f, .1f, C(0xFFB057), 0); l.Caja(-.4f, -.98f - b, .8f, .82f, .13f, null);
            l.Ojos(.04f, -.6f - b, .135f, .165f, c, t, mira); l.Boca(.05f, -.34f - b, .09f, c); l.Fuera();
        }

        public static void Rata(Lapiz l, float x, float y, float s, Cara c, float t, float fase = 0, float giro = 0, string lleva = null, float mira = .4f, int dir = 1)
        {
            l.Dentro(x, y, s, giro, dir); var gr = C(0xA9B0B4); var os = C(0x8D959A); var ro = C(0xF2A7AE); float b = Mathf.Abs(S(fase)) * .03f, cola = S(t * 3) * .05f;
            for (int i = 0; i < 2; i++) { l.Empieza(-.2f, -.14f); l.Doble(-.5f, -.02f, -.52f, -.42f + cola, -.4f, -.52f + cola); l.Traza(i == 0 ? T : ro, i == 0 ? 4.4f : 2.4f); }
            foreach (int k in new[] { -1, 1 }) { float w = S(fase + (k > 0 ? Mathf.PI : 0)) * .08f; l.Elipse(k * .12f + w + .03f, -.03f, .1f, .045f, ro); }
            l.Blanda(gr, 1, -.26f, -.02f, .28f, -.02f, .24f, -.5f, -.18f, -.52f); l.Elipse(.05f, -.2f, .13f, .15f, C(0xD6DADC), 0);
            l.Disco(-.2f, -.88f - b, .19f, gr); l.Disco(-.2f, -.88f - b, .115f, ro, .7f); l.Disco(.2f, -.9f - b, .19f, gr); l.Disco(.2f, -.9f - b, .115f, ro, .7f);
            l.Blanda(gr, 1, -.32f, -.42f - b, -.3f, -.86f - b, .24f, -.9f - b, .33f, -.58f - b, .5f, -.44f - b, .2f, -.34f - b);
            l.Ojos(.06f, -.66f - b, .095f, .13f, c, t, mira, false); l.Disco(.4f, -.52f - b, .045f, ro); l.Boca(.22f, -.42f - b, .06f, c);
            foreach (int k in new[] { -1, 0, 1 }) l.Linea(T, .55f, .3f, -.47f - b + k * .015f, .1f + .02f * k, -.46f - b + k * .05f);
            if (lleva == "cuaderno")
            {
                float lap = S(t * 14) * .025f; l.Miembro(gr, .07f, -.14f, -.38f, -.02f, -.22f, .14f, -.24f); l.Dentro(.24f, -.26f, 1, -14); l.Caja(-.17f, -.13f, .34f, .25f, .02f, C(0xFFFFFF)); l.Linea(T, 1, 0, -.13f, 0, .12f); for (int i = 0; i < 3; i++) { l.Linea(Tinta.C(0xFF6A2B), .8f, -.13f, -.07f + i * .06f, -.04f, -.07f + i * .06f); if (Mathf.Repeat(t, 1.8f) > i * .5f) l.Linea(Tinta.C(0xFF6A2B), .8f, .04f, -.07f + i * .06f, .12f, -.07f + i * .06f); } l.Fuera();
                l.Miembro(gr, .07f, .18f, -.4f, .36f, -.42f, .36f + lap, -.33f); l.Linea(T, 3.2f, .36f + lap, -.33f, .3f + lap, -.24f); l.Linea(C(0xFFC93C), 1.6f, .36f + lap, -.33f, .32f + lap, -.27f);
            }
            else if (lleva == "queso") { l.Dentro(.12f, -.2f, .42f, -6 + S(t * 4) * 3); Queso(l); l.Fuera(); l.Miembro(gr, .07f, -.16f, -.38f, -.12f, -.18f, .02f, -.18f); l.Miembro(gr, .07f, .2f, -.38f, .36f, -.3f, .28f, -.18f); }
            else if (lleva == "arriba") { l.Miembro(gr, .07f, -.16f, -.4f, -.38f, -.44f, -.36f, -.62f + S(t * 9) * .03f); l.Miembro(gr, .07f, .2f, -.4f, .42f, -.34f, .52f, -.56f - S(t * 9) * .03f); }
            else { float w = S(fase) * .08f; l.Miembro(gr, .07f, -.14f, -.38f, -.2f, -.26f, -.12f + w, -.2f); l.Miembro(gr, .07f, .18f, -.38f, .3f, -.3f, .26f - w, -.22f); }
            l.Fuera();
        }

        /// brazos: "anda", "piensa", "arriba", "cae", "zombi". zombi = piel verde y ropa rota.
        public static void Persona(Lapiz l, float x, float y, float s, Cara c, float t, float fase = 0, float giro = 0, string brazos = "anda", bool zombi = false, int dir = 1, int color = 0x58C4C9)
        {
            l.Dentro(x, y, s, giro, dir); var piel = C(zombi ? 0x9CCB6B : 0xF2C9A8); var ropa = C(zombi ? 0x7B5E8C : color); var pan = C(zombi ? 0x4A4F63 : 0x5D6B8C); float b = Mathf.Abs(S(fase)) * .02f, w = S(fase);
            void Brazo(float hx, float mx, float my, float ex, float ey) { l.Miembro(ropa, .085f, hx, -.52f - b, mx, my - b, ex, ey - b); l.Disco(ex, ey - b, .045f, piel); }
            if (brazos == "arriba") Brazo(-.13f, -.32f, -.6f, -.3f, -.84f + S(t * 9) * .03f); else if (brazos == "zombi") Brazo(-.05f, .1f, -.5f, .36f, -.5f + S(t * 3) * .02f); else if (brazos == "cae") Brazo(-.1f, .1f, -.62f, .3f, -.66f); else Brazo(-.12f, -.2f, -.38f, -.13f - w * .13f, -.26f);
            foreach (int k in new[] { -1, 1 }) { float q = w * k; l.Miembro(pan, .1f, k * .055f, -.28f, k * .06f + q * .06f, -.16f, k * .06f + q * .16f, -.06f - Mathf.Max(0, S(fase + (k > 0 ? 0 : Mathf.PI) + 1.6f)) * .03f * (fase == 0 ? 0 : 1)); l.Elipse(k * .06f + q * .16f + .035f, -.03f, .075f, .035f, C(zombi ? 0x3A3F4A : 0xFFFFFF)); }
            if (zombi) l.Poli(ropa, 1, -.14f, -.56f - b, .13f, -.56f - b, .15f, -.24f - b, .09f, -.29f - b, .04f, -.22f - b, -.02f, -.29f - b, -.07f, -.22f - b, -.15f, -.27f - b); else l.Caja(-.15f, -.58f - b, .29f, .34f, .07f, ropa);
            l.Disco(.02f, -.75f - b, .175f, piel);
            if (zombi) { l.Linea(T, 1.6f, -.06f, -.93f - b, -.1f, -1 - b); l.Linea(T, 1.6f, .02f, -.93f - b, .02f, -1.01f - b); l.Linea(T, 1.6f, .09f, -.92f - b, .14f, -.98f - b); l.Linea(T, .8f, -.08f, -.87f - b, 0, -.85f - b); }
            else l.Blanda(C(0x6B5344), 1, -.2f, -.66f - b, -.2f, -.98f - b, .14f, -1.02f - b, .24f, -.8f - b, .06f, -.88f - b, -.08f, -.82f - b);
            l.Ojos(.07f, -.74f - b, zombi ? .058f : .06f, .072f, c, t, .4f, !zombi); l.Boca(.08f, -.645f - b, .045f, c);
            if (brazos == "piensa") { Brazo(.1f, .3f, -.38f, .12f, -.6f); } else if (brazos == "arriba") Brazo(.12f, .32f, -.6f, .33f, -.84f - S(t * 9) * .03f); else if (brazos == "zombi") Brazo(.1f, .26f, -.56f, .46f, -.56f - S(t * 3) * .02f); else if (brazos == "cae") Brazo(.1f, .3f, -.5f, .42f, -.52f); else Brazo(.12f, .22f, -.38f, .15f + w * .13f, -.26f);
            l.Fuera();
        }
        public static void Zombi(Lapiz l, float x, float y, float s, float t, float fase, int dir = 1) => Persona(l, x, y, s, Cara.Duda, t, fase, S(fase) * 3, "zombi", true, dir);

        public static void Coche(Lapiz l, float x, float y, float s, Cara c, float t, float rueda = 0, float giro = 0, int color = 0xE4473A, bool bebe = false, int dir = 1)
        {
            l.Dentro(x, y, s, giro, dir); var ro = C(color); var os = Color.Lerp(ro, T, .28f); var cla = Color.Lerp(ro, Color.white, .28f); float b = rueda == 0 ? 0 : S(rueda * 2) * .008f, k = bebe ? 1.25f : 1;
            l.Blanda(ro, 1, -.6f, -.12f + b, -.62f, -.44f + b, -.32f, -.46f + b, .3f, -.44f + b, .64f, -.42f + b, .64f, -.1f + b, 0, -.1f + b);
            l.Blanda(cla, 1, -.4f * k, -.38f + b, -.36f * k, -.82f * k + b, .22f * k, -.82f * k + b, .38f * k, -.38f + b); l.Blanda(C(0xBFE6EA), .8f, -.12f * k, -.42f + b, -.1f * k, -.76f * k + b, .2f * k, -.75f * k + b, .33f * k, -.42f + b);
            l.Caja(-.58f, -.2f + b, 1.18f, .07f, .03f, os, 0); l.Ojos(.12f, -.56f * (bebe ? 1.12f : 1) + b, bebe ? .12f : .085f, bebe ? .135f : .11f, c, t); l.Boca(.44f, -.28f + b, .06f, c); l.Disco(.57f, -.3f + b, .05f, C(0xFFE08A), .8f);
            foreach (float r in new[] { -.34f, .34f }) { l.Disco(r, -.12f, .145f, C(0x2B3430)); l.Disco(r, -.12f, .065f, C(0xD5D6CE), .8f); for (int i = 0; i < 2; i++) { float a = rueda + i * 1.57f; l.Linea(T, .7f, r - Mathf.Cos(a) * .055f, -.12f - S(a) * .055f, r + Mathf.Cos(a) * .055f, -.12f + S(a) * .055f); } }
            l.Fuera();
        }

        // ---------------------------------------------------------------- cosas
        /// Queso centrado en el origen, de ancho 1.
        public static void Queso(Lapiz l)
        {
            var am = C(0xFFC93C); l.Poli(C(0xFFE08A), 1, -.5f, -.02f, .22f, -.36f, .5f, -.02f); l.Poli(am, 1, -.5f, -.02f, .5f, -.02f, .5f, .32f, -.5f, .32f);
            l.Disco(-.22f, .16f, .075f, C(0xE39F1B), .7f); l.Disco(.14f, .1f, .055f, C(0xE39F1B), .7f); l.Disco(.32f, .22f, .045f, C(0xE39F1B), .7f); l.Elipse(.1f, -.14f, .06f, .035f, C(0xE39F1B), .7f);
        }
        public static void Queso(Lapiz l, float x, float y, float s, float giro = 0) { l.Dentro(x, y - s * .32f, s, giro); Queso(l); l.Fuera(); }
        public static void Meta(Lapiz l, float x, float y, float s, float t)
        {
            l.Dentro(Mathf.Min(x, l.Ancho - .54f * s - .06f), y, s); const float g = 1; l.Elipse(0, 0, .34f, .1f, null, 0); l.Traza(T, 4.6f * g); l.Elipse(0, 0, .34f, .1f, null, 0); l.Traza(C(0xFFC93C), 2.6f * g); l.Linea(T, 4.2f * g, 0, 0, 0, -.98f); l.Linea(C(0xFBFAF7), 2.2f * g, 0, 0, 0, -.98f);
            float o = S(t * 5) * .035f; l.Empieza(.015f, -.98f); l.Arco(.25f, -.98f + o * 2, .52f, -.78f + o); l.Arco(.22f, -.66f - o, .015f, -.56f); l.Cerrar(C(0xFFC93C)); l.Fuera();
        }
        /// Lapiz grande con la punta en (x, y).
        public static void Lapicero(Lapiz l, float x, float y, float s, float giro)
        { l.Dentro(x, y, s, giro); l.Poli(C(0xFFC93C), 1, -.09f, -.24f, .09f, -.24f, .09f, -.86f, -.09f, -.86f); l.Linea(T, .7f, 0, -.24f, 0, -.86f); l.Poli(C(0xF1D9B0), 1, -.09f, -.24f, 0, 0, .09f, -.24f); l.Poli(T, .4f, -.03f, -.08f, 0, 0, .03f, -.08f); l.Poli(C(0xF08E8E), 1, -.09f, -.86f, .09f, -.86f, .09f, -1, -.09f, -1); l.Fuera(); }
        public static void Semaforo(Lapiz l, float x, float y, float s, bool rojo)
        {
            l.Dentro(x, y, s); l.Miembro(C(0x4C5751), .07f, 0, 0, 0, -.2f, 0, -.4f); l.Caja(-.17f, -1, .34f, .62f, .07f, C(0x2B3430)); l.Disco(0, -.84f, .115f, C(rojo ? 0xF2452F : 0x5B2A25)); l.Disco(0, -.55f, .115f, C(rojo ? 0x33472E : 0x9BE05A));
            for (int i = 0; i < 6; i++) { float a = i * 60 * Mathf.Deg2Rad, yy = rojo ? -.84f : -.55f; l.Linea(C(rojo ? 0xF2452F : 0x9BE05A), 1.2f, Mathf.Cos(a) * .24f, yy + S(a) * .24f, Mathf.Cos(a) * .32f, yy + S(a) * .32f); } l.Fuera();
        }
        /// Pared de carton pluma: cara, canto y tapa.
        public static void Muro(Lapiz l, float x, float y, float w, float h, float d = .05f)
        { l.Poli(C(0xD9D4C4), 1, x + w, y, x + w + d, y - d, x + w + d, y - h - d, x + w, y - h); l.Poli(C(0xFFFFFF), 1, x, y - h, x + d, y - h - d, x + w + d, y - h - d, x + w, y - h); l.Poli(C(0xF1EDE0), 1, x, y, x + w, y, x + w, y - h, x, y - h); }
        public static void Lava(Lapiz l, float x, float y, float w, float h, float t)
        {
            l.p.BeginPath(); l.p.MoveTo(l.V(x, y + h)); int n = Mathf.Max(6, (int)(w / .05f)); for (int i = 0; i <= n; i++) { float u = i / (float)n; l.p.LineTo(l.V(x + w * u, y + S(u * w * 22 + t * 3) * .012f)); } l.p.LineTo(l.V(x + w, y + h)); l.p.ClosePath(); l.Pinta(C(0xF2542D)); l.Traza(T);
            for (int i = 0; i < 4; i++) { float u = (i + .5f) / 4, f = Mathf.Repeat(t * .55f + i * .37f, 1), r = .022f * Mathf.Sin(f * Mathf.PI); if (r > .004f) l.Disco(x + w * u + S(i * 7) * .03f, y + h * .75f - f * h * .75f, r, C(0xFFC93C), .7f); }
        }
        public static void Humo(Lapiz l, float x, float y, float s, float f, int col = 0xFFFFFF)
        { if (f <= 0 || f >= 1) return; for (int i = 0; i < 5; i++) { float a = (i * 72 + 20) * Mathf.Deg2Rad, r = s * (.35f + f * .65f); l.Disco(x + Mathf.Cos(a) * r, y + S(a) * r * .7f, s * .34f * (1 - f), C(col), .8f); } }
        /// Lineas de velocidad detras de quien corre.
        public static void Prisa(Lapiz l, float x, float y, float s, float t) { for (int i = 0; i < 4; i++) { float f = Mathf.Repeat(t * 2.6f + i * .29f, 1); l.Linea(T, .9f, x - f * s * .3f, y - s * (.15f + i * .2f), x - s * (.28f + .1f * (i % 2)) - f * s * .3f, y - s * (.15f + i * .2f)); } }
        public static void Golpe(Lapiz l, float x, float y, float s, float f) { if (f <= 0 || f >= 1) return; float k = Mathf.Min(1, f * 5); l.Estrella(x, y, s * k, C(0xFFC93C), 9, .58f, f * 30); l.Estrella(x, y, s * .55f * k, C(0xFFFFFF), 9, .58f, f * 30, .8f); }
        public static void Pregunta(Lapiz l, float x, float y, float s, Color c) { for (int i = 0; i < 2; i++) { l.Empieza(x - s * .28f, y - s * .62f); l.Doble(x - s * .25f, y - s * 1.08f, x + s * .42f, y - s * 1.02f, x + s * .26f, y - s * .6f); l.Arco(x + s * .16f, y - s * .45f, x, y - s * .28f); l.Traza(i == 0 ? T : c, i == 0 ? 4.6f : 2.6f); } l.Disco(x, y, s * .1f, c); }
        /// Red de neuronas: fuerza(i) entre 0 y 1 para cada conexion.
        public static void Red(Lapiz l, float x, float y, float s, Func<int, float> fuerza, float t)
        {
            int[] capas = { 3, 4, 2 }; int n = 0; Vector2 P(int c, int i) => new Vector2(x + (c - 1) * s * .5f, y + (i - (capas[c] - 1) / 2f) * s * .27f);
            for (int c = 0; c < 2; c++) for (int i = 0; i < capas[c]; i++) for (int j = 0; j < capas[c + 1]; j++) { float f = fuerza(n++); var a = P(c, i); var b = P(c + 1, j); l.Linea(f > .5f ? C(0xFF6A2B) : T, (.4f + f * 2.4f) * Mathf.Clamp(s * 1.6f, .35f, 1.1f), a.x, a.y, b.x, b.y); }
            for (int c = 0; c < 3; c++) for (int i = 0; i < capas[c]; i++) { var a = P(c, i); l.Disco(a.x, a.y, s * .085f, c == 0 ? C(0xFFFFFF) : c == 1 ? C(0xFFB057) : C(0xFFC93C)); }
        }
    }
}
