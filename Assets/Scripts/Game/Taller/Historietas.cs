// Las historietas: que pasa en cada vineta. Todo lo que cuentan es lo que hace el programa de verdad (numeros incluidos).
using System;
using System.Collections.Generic;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static class Historietas
    {
        static Color C(int h) => Tinta.C(h);
        static readonly Color Verde = C(0x2C7A64), VerdeO = C(0x1E5B4B), Cielo = C(0xCDE7E2), Crema = C(0xFFF1D6), Ambar = C(0xFFC93C), Melon = C(0xFFB98F), Rosa = C(0xF7C9C2), Noche = C(0x24463D), T = C(0x17211D), Nar = C(0xFF6A2B);
        /// De 0 a 1 entre los segundos a y b, con salida suave.
        static float U(float t, float a, float b) { float x = Mathf.Clamp01((t - a) / (b - a)); return 1 - (1 - x) * (1 - x); }
        static float L(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));
        static float M(float a, float b, float u) => a + (b - a) * u;
        static float Sen(float x) => Mathf.Sin(x);

        // ---------------------------------------------------------------- decorados
        static Action<Lapiz> Suelo(Color pared, float y = .8f) => l =>
        {   // pared lisa y tapete de corte en el suelo
            float w = l.Ancho; l.Poli(pared, 0, -.1f, l.Arriba - .1f, w + .1f, l.Arriba - .1f, w + .1f, y, -.1f, y); l.Poli(Verde, 0, -.1f, y, w + .1f, y, w + .1f, 1.1f, -.1f, 1.1f); var li = Tinta.A(C(0x8FC9B4), .6f);
            for (int i = -6; i <= 6; i++) l.Linea(li, .5f, w / 2 + i * w * .11f, y, w / 2 + i * w * .24f, 1.05f); l.Linea(li, .5f, 0, y + .055f, w, y + .055f); l.Linea(li, .5f, 0, y + .14f, w, y + .14f); l.Linea(T, 1, -.1f, y, w + .1f, y);
        };
        static Action<Lapiz> Liso(Color c) => l => l.Poli(c, 0, -.1f, l.Arriba - .1f, l.Ancho + .1f, l.Arriba - .1f, l.Ancho + .1f, 1.1f, -.1f, 1.1f);
        static Action<Lapiz> Rayos(Color a, Color b, float cx = .5f, float cy = .55f, float suelo = 2) => l =>
        {
            Liso(a)(l); float x = l.Ancho * cx; for (int i = 0; i < 12; i++) { float g = i * 30 * Mathf.Deg2Rad, h = g + 15 * Mathf.Deg2Rad; l.Poli(b, 0, x, cy, x + Mathf.Cos(g) * 3, cy + Sen(g) * 3, x + Mathf.Cos(h) * 3, cy + Sen(h) * 3); }
            if (suelo < 1) { l.Poli(Verde, 0, -.1f, suelo, l.Ancho + .1f, suelo, l.Ancho + .1f, 1.1f, -.1f, 1.1f); l.Linea(T, 1, -.1f, suelo, l.Ancho + .1f, suelo); }
        };
        static void Premio(Lapiz l, float x, float y, float f, float s = .07f) { if (f <= 0 || f >= 1) return; l.Estrella(x, y - f * .16f, s * Mathf.Min(1, f * 6), Ambar, 5, .48f, Sen(f * 9) * 14); }
        static void Diez(Lapiz l, float x, float y, float s, int bien, int hechos) { for (int i = 0; i < 10; i++) { float a = x + (i % 5 - 2) * s, b = y + (i / 5) * s; if (i >= hechos) l.Disco(a, b, s * .34f, C(0xFFFFFF)); else if (i < bien) { l.Disco(a, b, s * .34f, Nar); l.Linea(T, 1.2f, a - s * .15f, b, a - s * .03f, b + s * .13f, a + s * .17f, b - s * .13f); } else { l.Disco(a, b, s * .34f, C(0xD5D6CE)); l.Linea(T, 1.2f, a - s * .13f, b - s * .13f, a + s * .13f, b + s * .13f); l.Linea(T, 1.2f, a + s * .13f, b - s * .13f, a - s * .13f, b + s * .13f); } } }
        internal static void Personaje(Lapiz l, CharacterKind k, float x, float y, float s, Cara c, float t, float fase, int dir = 1)
        { if (k == CharacterKind.Cubo) Elenco.Cubo(l, x, y, s, c, t, fase, 0, 0, .4f, dir); else if (k == CharacterKind.Rata) Elenco.Rata(l, x, y, s, c, t, fase, 0, c == Cara.Feliz ? "arriba" : null, .4f, dir); else if (k == CharacterKind.Persona) Elenco.Persona(l, x, y, s * 1.12f, c, t, fase, 0, c == Cara.Feliz ? "arriba" : "anda", false, dir); else Elenco.Coche(l, x, y, s * .86f, c, t, fase, 0, 0xE4473A, false, dir); }
        static Escena E(string texto, float dura, Action<Lapiz> fondo, Action<Lapiz, float> pinta, params Grito[] g) => new Escena { texto = texto, dura = dura, fondo = fondo, pinta = pinta, gritos = g };
        static Escena Q(this Escena e, float quieta) { e.quieta = quieta; return e; }

        // ---------------------------------------------------------------- como funciona
        public static readonly Escena[] ComoFunciona =
        {
            E("Al principio no sabe nada. Prueba cosas al azar.", 4, Suelo(Cielo), (l, t) => { float w = l.Ancho, x = w / 2 + Sen(t * 1.57f) * w * .22f; Elenco.Cubo(l, x, .9f, .5f, Cara.Duda, t, t * 9, 0, 0, .4f, Mathf.Cos(t * 1.57f) > 0 ? 1 : -1); for (int i = 0; i < 3; i++) Elenco.Pregunta(l, x + (i - 1) * .2f, .34f - Mathf.Abs(i - 1) * -.05f + Sen(t * 4 + i) * .02f, .17f, i == 1 ? Ambar : C(0xFFFFFF)); }),
            E("Si hace algo bueno, premio. Si hace algo malo, castigo.", 4, Rayos(Crema, C(0xFFE3AE), .5f, .6f, .8f), (l, t) => { float w = l.Ancho; bool bien = t < 2; Elenco.Meta(l, w * .8f, .9f, .5f, t); if (bien) { Elenco.Cubo(l, M(w * .16f, w * .5f, U(t, 0, 1.4f)), .92f, .46f, Cara.Feliz, t, t < 1.4f ? t * 12 : 0); for (int i = 0; i < 3; i++) Premio(l, w * (.36f + i * .14f), .4f, L(t, .7f + i * .2f, 1.9f)); } else Elenco.Cubo(l, M(w * .5f, w * .2f, U(t, 2, 3.4f)), .92f, .46f, Cara.Triste, t, t * 9, 0, 0, .4f, -1); }, new Grito("+1", .5f, .2f, -8, .8f, 1.95f), new Grito("−1", .5f, .2f, 8, 2.4f, 3.8f) { color = C(0xF2542D) }).Q(1.4f),
            E("Su cerebro cambia un poco para repetir lo que salió bien.", 4, Liso(Noche), (l, t) => { float w = l.Ancho; Elenco.Red(l, w / 2, .5f, .78f, i => { bool camino = i == 1 || i == 6 || i == 13 || i == 18 || i == 2; return camino ? .2f + .8f * U(t, .4f, 2.6f) : .28f - .22f * U(t, .4f, 2.6f); }, t); float f = Mathf.Repeat(t, 1); l.Disco(M(w / 2 - .39f, w / 2 + .39f, f), .5f + Sen(f * 6.28f) * .05f, .025f, C(0xFFFFFF)); }).Q(3),
            E("Cada poco hace un examen: 10 intentos. Así sabemos si ha aprendido de verdad.", 4.5f, Rayos(C(0x57B39B), C(0x6CC4AD), .5f, .4f), (l, t) => { float w = l.Ancho; int n = Mathf.Min(10, (int)(t / .28f)); Diez(l, w / 2, .3f, .17f, n > 4 ? n - 1 : n, n); Elenco.Cubo(l, w * .5f, 1.12f, .5f, n >= 10 ? Cara.Feliz : Cara.Fija, t, 0, n >= 10 ? Sen(t * 12) * 4 : 0); }, new Grito("¡9 de 10!", .5f, .12f, -4, 2.9f, 4.4f)).Q(3.4f),
        };

        // ---------------------------------------------------------------- como aprende cada uno
        public static Escena[] DeQuien(CharacterKind k) => k == CharacterKind.Cubo ? DelCubo : k == CharacterKind.Rata ? DeLaRata : k == CharacterKind.Persona ? DeLaPersona : DelCoche;
        static readonly Escena[] DelCubo =
        {
            E("Practica 16 veces en cada ronda. Unas salen mejor y otras peor.", 4, Suelo(Cielo, .3f), (l, t) => { float w = l.Ancho; for (int i = 0; i < 7; i++) { float y = .44f + (i % 3) * .2f + (i / 3) * .05f, v = .5f + (i * 37 % 10) * .07f, x = Mathf.Min(M(-.05f, w * 1.05f, L(t, i * .12f, 3.6f / v)), i % 3 == 1 ? w * .62f : 9); bool para = i % 3 == 1 && x >= w * .62f; Elenco.Cubo(l, x, y, .2f, para ? Cara.Mareo : i % 3 == 0 ? Cara.Feliz : Cara.Normal, t + i, para ? 0 : t * 13 + i); } }).Q(1.5f),
            E("Compara cada jugada con lo que esperaba. Si sale mejor, refuerza esas conexiones.", 4.4f, Liso(Noche), (l, t) => { float w = l.Ancho; Elenco.Red(l, w * .62f, .48f, .66f, i => { float a = i % 5 == 1 ? U(t, 1, 2.2f) : 0, b = i % 5 == 3 ? U(t, 2.6f, 3.6f) : 0; return Mathf.Clamp01(.3f + a * .7f - b * .28f); }, t); Elenco.Cubo(l, w * .2f, .96f, .44f, t < 1 ? Cara.Fija : t < 2.6f ? Cara.Feliz : Cara.Duda, t); }, new Grito("¡Mejor!", .24f, .2f, -8, 1, 2.4f), new Grito("Peor…", .24f, .2f, 6, 2.6f, 4.2f) { color = C(0xD5D6CE) }).Q(2),
            E("Cambia poquito cada vez, para no olvidar de golpe lo que ya sabía.", 4, Suelo(Crema), (l, t) => { float w = l.Ancho, u = Mathf.Min(4, Mathf.Floor(t / .75f)), f = U(Mathf.Repeat(t, .75f), 0, .5f); for (int i = 0; i < 5; i++) Elenco.Muro(l, w * (.14f + i * .15f), .9f, w * .15f, .08f + i * .085f, .03f); float x = w * (.215f + .15f * Mathf.Min(4, u - 1 + f)), y = .82f - .085f * Mathf.Min(4, u - 1 + f) - (u < 5 ? Sen(f * 3.14f) * .1f : 0); Elenco.Cubo(l, Mathf.Max(w * .1f, x), Mathf.Min(.9f, y), .3f, u >= 4 ? Cara.Feliz : Cara.Fija, t); }).Q(2.3f),
        };
        static readonly Escena[] DeLaRata =
        {
            E("No tiene neuronas: lleva un cuaderno. Cada situación es una página.", 4, Suelo(Rosa), (l, t) => { float w = l.Ancho; Elenco.Muro(l, w * .72f, .9f, .16f, .36f); Elenco.Queso(l, w * .86f, .98f, .16f, Sen(t * 2) * 4); Elenco.Rata(l, w * .36f, .93f, .68f, Cara.Fija, t, 0, 0, "cuaderno"); }).Q(1.6f),
            E("Prueba un movimiento y apunta cuánto premio le dio.", 4.4f, Liso(Crema), (l, t) => { float w = l.Ancho; Hoja(l, w / 2, .5f, .8f, t); }).Q(3.4f),
            E("Cuando vuelve a ese sitio, busca la página y hace lo mejor que tiene apuntado.", 4, Rayos(C(0x57B39B), C(0x6CC4AD), .7f, .7f, .8f), (l, t) => { float w = l.Ancho, x = M(w * .1f, w * .66f, U(t, .5f, 2.2f)); Elenco.Queso(l, w * .84f, .94f, .2f, 0); Elenco.Rata(l, x, .94f, .6f, t > 2.2f ? Cara.Feliz : Cara.Normal, t, t > .5f && t < 2.2f ? t * 14 : 0, 0, t < .5f ? "cuaderno" : t > 2.2f ? "arriba" : null); if (t > .5f && t < 2.2f) Elenco.Prisa(l, x - .2f, .9f, .4f, t); }, new Grito("¡Me lo sé!", .4f, .16f, -6, 2.3f, 3.9f)).Q(2.8f),
        };
        static void Hoja(Lapiz l, float x, float y, float s, float t)
        {
            l.Dentro(x, y, s, -3); l.Caja(-.62f, -.46f, 1.24f, .94f, .03f, C(0xFFFFFF)); for (int i = 0; i < 9; i++) l.Disco(-.55f, -.38f + i * .095f, .014f, C(0xD5D6CE), .6f); l.Linea(Tinta.A(Nar, .5f), .7f, -.47f, -.46f, -.47f, .48f);
            Elenco.Muro(l, -.36f, -.12f, .12f, .2f, .03f); Elenco.Rata(l, -.08f, -.11f, .27f, Cara.Normal, t); float[] v = { .85f, .25f, .5f }; for (int i = 0; i < 3; i++)
            { float yy = .06f + i * .14f, f = U(t, .5f + i * .8f, 1.1f + i * .8f); float[] d = i == 0 ? new[] { 0f, .05f, 0, -.05f, -.03f, -.02f, 0, -.05f, .03f, -.02f } : i == 1 ? new[] { .05f, 0, -.05f, 0, -.02f, -.03f, -.05f, 0, -.02f, .03f } : new[] { -.05f, 0, .05f, 0, .02f, -.03f, .05f, 0, .02f, .03f }; for (int q = 0; q < d.Length; q += 2) { d[q] += -.36f; d[q + 1] += yy; } l.Linea(T, 1.6f, d); l.Caja(-.24f, yy - .04f, .66f, .08f, .02f, C(0xEFEEE8), .7f); if (f > .02f) l.Caja(-.24f, yy - .04f, .66f * v[i] * f, .08f, .02f, i == 0 && t > 3 ? Nar : Ambar, .7f); }
            if (t > 3) l.Estrella(.52f, .06f, .07f, Ambar, 5, .48f, Sen(t * 5) * 10); l.Fuera();
        }
        static readonly int[] Camisetas = { 0x58C4C9, 0xFFC93C, 0xF2A7AE, 0x9CCB6B, 0xFFA24A, 0x8FA6D9, 0xE4473A, 0xD5D6CE };
        static readonly Escena[] DeLaPersona =
        {
            E("Sale un grupo de 16. Cada una tiene una idea un poco distinta.", 4, Suelo(C(0xDCD6F0), .34f), (l, t) => { float w = l.Ancho; for (int i = 0; i < 8; i++) { int fila = i / 4; float x = w * (.16f + (i % 4) * .225f + fila * .05f) + Sen(t * 1.3f + i * 2) * .035f; Elenco.Persona(l, x, .62f + fila * .3f, .4f, i % 3 == 0 ? Cara.Fija : i % 3 == 1 ? Cara.Duda : Cara.Normal, t + i, t * 7 + i * 1.7f, 0, "anda", false, i % 2 == 0 ? 1 : -1, Camisetas[i]); } }),
            E("Se mira quiénes lo han hecho mejor: las 4 primeras.", 4, Rayos(Ambar, C(0xFFD869), .5f, .7f, .84f), (l, t) => { float w = l.Ancho; int[] alto = { 2, 0, 3, 1 }; for (int i = 0; i < 4; i++) { float x = w * (.17f + i * .22f), h = .1f + alto[i] * .075f, f = U(t, .3f + i * .25f, .8f + i * .25f); Elenco.Muro(l, x - .1f, .97f, .2f, h * f, .03f); Elenco.Persona(l, x, .97f - h * f - .02f, .46f, f >= 1 ? Cara.Feliz : Cara.Fija, t + i, 0, 0, f >= 1 ? "arriba" : "anda", false, 1, Camisetas[i]); } }, new Grito("¡Estas!", .5f, .1f, -5, 1.7f, 3.9f) { color = C(0xFFFFFF) }).Q(2.4f),
            E("Las 16 siguientes salen parecidas a esas 4. Y vuelta a empezar.", 4, Suelo(Cielo, .34f), (l, t) => { float w = l.Ancho; for (int i = 0; i < 8; i++) { int fila = i / 4; float x = M(-.35f, w * (.2f + (i % 4) * .22f + fila * .05f), U(t, i * .1f, 1.5f + i * .1f)); Elenco.Persona(l, x, .62f + fila * .3f, .4f, Cara.Fija, t + i * .3f, t < 1.6f + i * .1f ? t * 11 + i : 0, 0, "anda", false, 1, Camisetas[i % 4]); } }).Q(2.4f),
        };
        static readonly Escena[] DelCoche =
        {
            E("Nacen 30 coches. Cada uno conduce a su manera, sin aprender nada en su vida.", 4, Suelo(Crema, .3f), (l, t) => { float w = l.Ancho; int[] co = { 0xE4473A, 0x58C4C9, 0xFFC93C, 0x9CCB6B, 0xF2A7AE }; for (int i = 0; i < 5; i++) { float y = .44f + i * .125f, x = Mathf.Repeat(t * (.32f + (i * 3 % 5) * .1f) + i * .43f, w + .5f) - .25f; Elenco.Coche(l, x, y, .24f, i == 3 ? Cara.Mareo : Cara.Normal, t + i, t * 14, Sen(t * 6 + i) * (i == 3 ? 12 : 2), co[i]); } }),
            E("Los 9 que llegan más lejos tienen hijos, que mezclan a su padre y a su madre.", 4.2f, Rayos(Rosa, C(0xFBD9D3), .5f, .75f, .8f), (l, t) => { float w = l.Ancho; float s = .46f; Elenco.Coche(l, w * .2f, .92f, s, Cara.Feliz, t, 0, Sen(t * 5) * 2, 0xE4473A); Elenco.Coche(l, w * .8f, .92f, s, Cara.Feliz, t, 0, -Sen(t * 5) * 2, 0x58C4C9, false, -1); float f = U(t, 1.2f, 1.7f); if (f > 0) { Elenco.Coche(l, w * .5f, .96f - Mathf.Abs(Sen(t * 6)) * .05f, .3f * f, Cara.Susto, t, 0, 0, 0xB58CC0, true); Elenco.Humo(l, w * .5f, .84f, .2f, L(t, 1.2f, 2)); } }, new Grito("¡Pop!", .5f, .36f, -8, 1.25f, 2.6f)).Q(2),
            E("Algún hijo sale con un cambio al azar. Si le va bien, la familia lo hereda.", 4.2f, Suelo(Cielo), (l, t) => { float w = l.Ancho, x = M(w * .08f, w * .62f, U(t, .9f, 2.6f)), salto = L(t, .9f, 2.6f); if (t < .9f) x = w * .08f + .05f; Elenco.Meta(l, w * .86f, .92f, .5f, t); Elenco.Coche(l, x, .95f - Sen(salto * 3.14f) * .13f, .44f - Sen(salto * 3.14f) * .05f, t > 2.6f ? Cara.Feliz : Cara.Fija, t, t < 2.6f ? t * 18 : 0, -Sen(salto * 6.28f) * 9, 0xB58CC0, true); Elenco.Lava(l, w * .3f, .91f, .34f, .14f, t); if (t < .9f) l.Estrella(w * .2f, .3f, .1f * U(t, .2f, .5f), Ambar, 5, .48f, t * 60); }, new Grito("¡La esquiva!", .5f, .24f, -5, 1.3f, 2.9f)).Q(1.8f),
        };

        // ---------------------------------------------------------------- lecciones: tres vinetas por reto
        static float Fase(float t, float a, float b, float v = 12) => t > a && t < b ? t * v : 0;
        public static readonly Dictionary<string, Escena[]> Lecciones = new Dictionary<string, Escena[]>
        {
            ["primeros-pasos"] = new[]
            {
                E("Este es Cubo. No sabe dónde está ni qué es una meta.", 4, Suelo(Cielo), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .82f, .88f, .52f, t); Elenco.Cubo(l, w * .3f, .92f, .6f, Cara.Duda, t, 0, 0, Mathf.Max(0, Sen(t * 3)) * .12f, Sen(t * 1.6f)); Elenco.Pregunta(l, w * .34f, .26f + Sen(t * 3) * .02f, .2f, Ambar); }),
                E("Nadie le explica nada. Solo recibe un puntito de premio cuando se acerca.", 4, Rayos(Crema, C(0xFFE3AE), .3f, .6f, .8f), (l, t) => { float w = l.Ancho, x = M(w * .16f, w * .58f, L(t, .3f, 3.4f)); Elenco.Meta(l, w * .86f, .9f, .52f, t); Elenco.Cubo(l, x, .92f, .5f, t > .8f ? Cara.Feliz : Cara.Normal, t, Fase(t, .3f, 3.4f)); for (int i = 0; i < 4; i++) Premio(l, w * (.24f + i * .11f), .38f, L(t, .7f + i * .7f, 1.7f + i * .7f)); }, new Grito("¡+1!", .3f, .14f, -8, .8f, 3.3f)).Q(2),
                E("¿Bastará con eso para que aprenda el camino él solo?", 4, Rayos(C(0x57B39B), C(0x6CC4AD), .5f, .5f), (l, t) => { float w = l.Ancho; Elenco.Cubo(l, w / 2, 1.02f, .72f, Cara.Fija, t, 0, Sen(t * 2.2f) * 3); Elenco.Pregunta(l, w * .16f, .5f, .3f, Ambar); Elenco.Pregunta(l, w * .85f, .46f, .3f, Ambar); }),
            },
            ["el-muro"] = new[]
            {
                E("La brújula señala la meta en línea recta.", 4, Suelo(Crema), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .85f, .88f, .5f, t); Elenco.Cubo(l, w * .22f, .92f, .52f, Cara.Fija, t); float x = w * .42f, y = .3f; l.Disco(x, y, .13f, C(0xFFFFFF)); l.Dentro(x, y, 1, Sen(t * 5) * 18 * Mathf.Exp(-t * .6f) + 14); l.Poli(Nar, .8f, .1f, 0, 0, -.035f, 0, .035f); l.Poli(C(0xD5D6CE), .8f, -.1f, 0, 0, -.035f, 0, .035f); l.Fuera(); for (int i = 0; i < 3; i++) l.Linea(T, 1, w * .56f + i * .08f, .42f + i * .05f, w * .56f + i * .08f + .045f, .45f + i * .05f); }),
                E("Pero no le avisa de que hay una pared en medio.", 3.4f, Rayos(Melon, C(0xFFCBA8), .66f, .55f, .8f), (l, t) => { float w = l.Ancho, x = M(w * .1f, w * .52f, L(t, 0, .9f)); if (t > .9f) x -= U(t, .9f, 1.3f) * w * .06f; Elenco.Muro(l, w * .68f, .94f, .2f, .74f); if (t < .9f) Elenco.Prisa(l, x - .26f, .9f, .5f, t); Elenco.Golpe(l, w * .67f, .5f, .22f, L(t, .9f, 1.9f)); Elenco.Cubo(l, x, .94f, .52f, t < .9f ? Cara.Fija : Cara.Mareo, t, Fase(t, 0, .9f, 18), t > .9f ? -6 : 0, t > .9f ? Mathf.Exp(-(t - .9f) * 5) : 0); }, new Grito("¡PUM!", .4f, .16f, -10, .92f, 2.7f)).Q(1.5f),
                E("El olfato sí huele el camino que la rodea. ¿Aprenderá a hacerle caso?", 4, Suelo(Cielo), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .87f, .86f, .42f, t); Elenco.Muro(l, w * .56f, .86f, .14f, .4f); for (int i = 0; i < 2; i++) { l.Empieza(w * .34f, .62f); l.Doble(w * .4f, .12f + Sen(t * 3) * .02f, w * .78f, .1f - Sen(t * 3) * .02f, w * .84f, .5f); l.Traza(i == 0 ? T : C(0xFFA24A), i == 0 ? 5 : 3); } Elenco.Cubo(l, w * .24f, .92f, .5f, Cara.Normal, t, 0, Sen(t * 3) * 2); }),
            },
            ["pasillos"] = new[]
            {
                E("La meta está ahí mismo, al otro lado de la pared.", 4, Suelo(Rosa), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .5f, .6f, .46f, t); Elenco.Muro(l, w * .02f, .84f, w * .76f, .2f); Elenco.Cubo(l, w * .5f, 1.02f, .36f, Cara.Fija, t, 0, 0, 0, .1f); l.Linea(T, 1, w * .5f - .02f, .6f, w * .5f - .02f, .56f); }),
                E("La brújula le dice «recto». El premio solo sube si da la vuelta.", 4, Suelo(Crema), (l, t) => { float w = l.Ancho, x = M(w * .72f, w * .26f, L(t, .5f, 3.4f)); Elenco.Meta(l, w * .87f, .88f, .5f, t); Elenco.Cubo(l, x, .93f, .5f, t < .5f ? Cara.Duda : Cara.Normal, t, Fase(t, .5f, 3.4f, 9), 0, 0, .4f, -1); for (int i = 0; i < 4; i++) Premio(l, w * (.62f - i * .12f), .4f, L(t, .9f + i * .7f, 1.9f + i * .7f)); l.Linea(T, 5, w * .6f, .2f, w * .78f, .2f); l.Linea(T, 5, w * .73f, .15f, w * .78f, .2f, w * .73f, .25f); l.Linea(Nar, 2.6f, w * .6f, .2f, w * .78f, .2f); l.Linea(Nar, 2.6f, w * .73f, .15f, w * .78f, .2f, w * .73f, .25f); }).Q(1.9f),
                E("¿Cuánto tardará en atreverse a dar toda la vuelta?", 4, l => { Liso(VerdeO)(l); float w = l.Ancho; for (int i = 0; i < 3; i++) Elenco.Muro(l, i % 2 == 0 ? w * .22f : -.05f, .34f + i * .24f, w * .83f, .07f, .03f); }, (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .9f, .24f, .2f, t); float u = L(t, .2f, 3.7f) * 4, y; float x; if (u < 1) { x = M(w * .1f, w * .1f, u); y = M(.96f, .74f, u); } else if (u < 2) { x = M(w * .1f, w * .89f, u - 1); y = .72f; } else if (u < 2.4f) { x = w * .89f; y = M(.72f, .48f, (u - 2) / .4f); } else if (u < 3.4f) { x = M(w * .89f, w * .1f, u - 2.4f); y = .48f; } else { x = w * .1f; y = M(.48f, .24f, (u - 3.4f) / .6f); } Elenco.Cubo(l, x, y, .17f, Cara.Fija, t, t * 14, 0, 0, .4f, u > 2.4f ? -1 : 1); }).Q(1.9f),
            },
            ["suelo-de-lava"] = new[]
            {
                E("El camino más corto pasa por encima de la lava.", 4, Suelo(C(0xFFD9B8)), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .86f, .86f, .5f, t); Elenco.Lava(l, w * .42f, .84f, w * .28f, .2f, t); Elenco.Cubo(l, w * .22f, .92f, .52f, Cara.Susto, t, 0, Sen(t * 20) * 1.2f); }),
                E("Si la pisa, se acabó. Y pierde puntos.", 3.6f, Rayos(C(0xF2542D), C(0xFF7A4A), .5f, .7f), (l, t) => { float w = l.Ancho, h = t < 1 ? Sen(L(t, 0, 1) * 3.14f) * .3f : 0, x = M(w * .16f, w * .5f, L(t, 0, 1)); if (t < 1.8f) Elenco.Cubo(l, x, .8f - h + U(t, 1, 1.8f) * .5f, .46f, Cara.Susto, t, 0, t * 16); Elenco.Lava(l, -.05f, .72f, w + .1f, .4f, t); Elenco.Humo(l, w * .5f, .62f, .3f, L(t, 1.1f, 2.6f)); }, new Grito("¡FSSS!", .5f, .24f, -7, 1.1f, 3.1f)).Q(1.45f),
                E("¿Pasará rozando el borde o dará un rodeo por si acaso?", 4, l => { Liso(Verde)(l); var li = Tinta.A(C(0x8FC9B4), .5f); float w = l.Ancho; for (int i = 1; i < 9; i++) l.Linea(li, .5f, w * i / 9, l.Arriba, w * i / 9, 1); for (int i = 1; i < 6; i++) l.Linea(li, .5f, 0, i / 6f, w, i / 6f); }, (l, t) => { float w = l.Ancho; Elenco.Lava(l, w * .4f, .24f, w * .22f, .46f, t); Elenco.Meta(l, w * .87f, .52f, .3f, t); void Ruta(float y, Color c, float f) { for (int i = 0; i < 9; i++) { float u = i / 8f; if (u > f) break; l.Disco(M(w * .2f, w * .82f, u), .46f + (y - .46f) * Sen(u * 3.14f), .016f, c, .7f); } } Ruta(.02f, Ambar, L(t, .3f, 2)); Ruta(1.06f, C(0xFFFFFF), L(t, 1.4f, 3)); Elenco.Cubo(l, w * .13f, .58f, .28f, Cara.Duda, t, 0, 0, 0, Sen(t * 2)); }).Q(3),
            },
            ["la-tentacion"] = new[]
            {
                E("Aquí hay dos cosas que dan premio: el queso y la meta.", 4, Suelo(Crema), (l, t) => { float w = l.Ancho; Elenco.Queso(l, w * .18f, .94f, .3f, Sen(t * 3) * 5); Elenco.Meta(l, w * .84f, .9f, .5f, t); Elenco.Cubo(l, w * .5f, .93f, .48f, Cara.Duda, t, 0, 0, 0, Sen(t * 1.8f) * 1.2f); }),
                E("Si el queso da mucho premio, ¿para qué va a ir a la meta?", 4, Rayos(Ambar, C(0xFFD869), .4f, .6f, .82f), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .9f, .84f, .26f, t); for (int i = 0; i < 3; i++) Elenco.Queso(l, w * (.14f + i * .24f), .98f - (i == 1 ? .42f : 0) - .02f, .2f, Sen(t * 3 + i) * 4); Elenco.Cubo(l, w * .38f, .96f, .46f, Cara.Feliz, t, 0, Sen(t * 6) * 4, Mathf.Abs(Sen(t * 6)) * .15f, .4f, -1); }, new Grito("¡Ñam!", .7f, .26f, 8, .4f, 1.6f) { color = C(0xFFFFFF) }, new Grito("¡Ñam!", .74f, .42f, -6, 2, 3.4f) { color = C(0xFFFFFF) }).Q(1),
                E("Una IA aprende lo que premias, no lo que tú querías. ¡Cuidado con eso!", 4, Liso(Noche), (l, t) => { float w = l.Ancho; Elenco.Persona(l, w * .3f, 1, .74f, Cara.Duda, t, 0, 0, "piensa"); Elenco.Pregunta(l, w * .3f, .16f + Sen(t * 3) * .015f, .16f, Ambar); Elenco.Queso(l, w * .72f, .94f, .3f); Elenco.Cubo(l, w * .72f, .74f, .36f, Cara.Feliz, t, 0, Sen(t * 5) * 5); }),
            },
            ["la-ronda"] = new[]
            {
                E("Los zombis van y vienen, siempre por el mismo sitio.", 4, Suelo(C(0xB9C7DE)), (l, t) => { float w = l.Ancho, u = Mathf.PingPong(t, 2) / 2; Elenco.Zombi(l, M(w * .24f, w * .76f, u), .93f, .66f, t, t * 7, t < 2 ? 1 : -1); }),
                E("Si pasa corriendo sin mirar, lo pillan.", 3.6f, Rayos(C(0x7FB07A), C(0x94C48C), .56f, .6f, .82f), (l, t) => { float w = l.Ancho, x = M(w * .08f, w * .42f, L(t, 0, .9f)); Elenco.Zombi(l, M(w * .86f, w * .64f, L(t, 0, .9f)), .95f, .66f, t, t < .9f ? t * 7 : 0, -1); if (t < .9f) Elenco.Prisa(l, x - .24f, .9f, .45f, t); Elenco.Cubo(l, x, .95f, .46f, t < .8f ? Cara.Fija : Cara.Susto, t, Fase(t, 0, .9f, 18), t > .9f ? -10 : 0); Elenco.Golpe(l, w * .54f, .36f, .14f, L(t, .9f, 2)); }, new Grito("¡Te pillé!", .4f, .13f, -6, 1, 3)).Q(1.5f),
                E("Tiene que verlos venir y esperar su momento. ¿Aprenderá a tener paciencia?", 4.4f, Suelo(Cielo), (l, t) => { float w = l.Ancho, z = M(w * .5f, w * .95f, L(t, 0, 2.4f)); Elenco.Meta(l, w * .9f, .72f, .24f, t); Elenco.Zombi(l, z, .88f, .5f, t, t * 7); Elenco.Cubo(l, M(w * .16f, w * .56f, U(t, 2.6f, 3.9f)), .97f, .42f, t < 2.6f ? Cara.Fija : Cara.Feliz, t, Fase(t, 2.6f, 3.9f), 0, 0, 1); if (t < 2.5f) for (int i = 0; i < 3; i++) if (t > .3f + i * .5f) l.Disco(w * .1f + i * .06f, .38f, .018f, C(0xFFFFFF)); }, new Grito("¡Ahora!", .36f, .2f, -8, 2.6f, 4)).Q(1.7f),
            },
            ["luz-roja"] = new[]
            {
                E("En verde, adelante.", 3, Suelo(C(0xCFEBC0)), (l, t) => { float w = l.Ancho, x = M(w * .1f, w * .6f, L(t, .2f, 2.8f)); Elenco.Semaforo(l, w * .84f, .9f, .72f, false); Elenco.Prisa(l, x - .24f, .92f, .45f, t); Elenco.Cubo(l, x, .94f, .5f, Cara.Feliz, t, t * 15); }),
                E("En rojo, quieto. El que se mueve, pierde.", 3.6f, Suelo(C(0xF6A08E)), (l, t) => { float w = l.Ancho; Elenco.Semaforo(l, w * .84f, .9f, .72f, true); Elenco.Cubo(l, w * .4f, .94f, .5f, Cara.Susto, t, t < .3f ? t * 15 : .8f, t < 1 ? 7 * Mathf.Exp(-t * 3) : 0, 0, 1); l.Disco(w * .4f + .2f, .42f + L(Mathf.Repeat(t, 1.2f), 0, 1.2f) * .16f, .02f, C(0xBFE6EA), .8f); }, new Grito("¡QUIETO!", .38f, .2f, -5, .15f, 2.8f)).Q(1),
                E("¿Y si moverse en rojo no tuviera castigo? ¿Pararía igual?", 4, Rayos(C(0x57B39B), C(0x6CC4AD), .5f, .5f), (l, t) => { float w = l.Ancho; Elenco.Semaforo(l, w * .8f, 1, .74f, Mathf.Repeat(t, 2) < 1); Elenco.Cubo(l, w * .36f, 1, .62f, Cara.Duda, t, 0, Sen(t * 2) * 3, 0, 1); Elenco.Pregunta(l, w * .38f, .24f, .18f, Ambar); }),
            },
            ["laberinto"] = new[]
            {
                E("Callejones sin salida, atajos y un solo premio al final.", 4, l => { Liso(VerdeO)(l); float w = l.Ancho; float[] m = { .08f, .3f, .5f, .06f, .3f, .3f, .06f, .34f, .3f, .62f, .4f, .06f, .55f, .12f, .06f, .3f, .72f, .3f, .24f, .06f, .72f, .54f, .06f, .3f, .12f, .86f, .5f, .06f, .1f, .52f, .06f, .2f }; for (int i = 0; i < m.Length; i += 4) Elenco.Muro(l, w * m[i], m[i + 1] + m[i + 3], m[i + 2] < .1f ? .07f : w * m[i + 2], m[i + 3], .025f); }, (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .9f, .22f, .2f, t); Elenco.Cubo(l, w * .2f + Sen(t * 1.5f) * w * .08f, .58f, .16f, Cara.Duda, t, t * 10, 0, 0, .4f, Mathf.Cos(t * 1.5f) > 0 ? 1 : -1); }),
                E("El cubo tiene que ir ajustando sus neuronas. La rata se lo apunta sitio por sitio.", 4, Suelo(Crema), (l, t) => { float w = l.Ancho; Elenco.Cubo(l, w * .27f, .94f, .5f, Cara.Fija, t, 0, Sen(t * 2) * 2); Elenco.Red(l, w * .27f, .24f, .26f, i => .5f + .5f * Sen(t * 5 + i * 1.9f), t); Elenco.Rata(l, w * .72f, .94f, .62f, Cara.Fija, t, 0, 0, "cuaderno"); }),
                E("Ningún cerebro es el mejor en todo. ¿Quién ganará aquí?", 4, Rayos(Melon, C(0xFFCBA8), .5f, .6f, .82f), (l, t) => { float w = l.Ancho; Elenco.Cubo(l, w * .14f, .95f, .36f, Cara.Fija, t, t * 10); Elenco.Rata(l, w * .37f, .95f, .42f, Cara.Fija, t, t * 10 + 1); Elenco.Persona(l, w * .6f, .95f, .5f, Cara.Fija, t, t * 10 + 2); Elenco.Coche(l, w * .83f, .95f, .34f, Cara.Fija, t, t * 14); }, new Grito("¡Ya!", .5f, .2f, -6, .2f, 1.5f)).Q(.9f),
            },
        };
        /// La portada de cada leccion es una de sus vinetas (la que mejor se entiende sin texto).
        public static Escena Portada(string id) => Lecciones[id][id == "el-muro" || id == "la-ronda" || id == "luz-roja" || id == "la-tentacion" ? 1 : id == "pasillos" ? 2 : 0];

        // ---------------------------------------------------------------- portadas de las plantillas (arriba a la derecha va pegado el mapa)
        public static readonly Dictionary<string, Escena> Plantilla = new Dictionary<string, Escena>
        {
            ["En blanco"] = E(null, 4, Suelo(Crema), (l, t) => { float w = l.Ancho, f = U(t, .3f, 2.8f); Elenco.Cubo(l, w * .17f, .93f, .5f, t > 2.8f ? Cara.Feliz : Cara.Fija, t); float X(float u) => M(w * .32f, w * .62f, u); float Y(float u) => .66f - Sen(u * 6.28f) * .1f; for (int i = 0; i <= 14; i++) { float u = i / 14f; if (u <= f) l.Disco(X(u), Y(u), .02f, T, 0); } Elenco.Lapicero(l, X(f), Y(f), .5f, 24 + Sen(t * 14) * (t > .3f && t < 2.8f ? 4 : 0)); }).Q(2.2f),
            ["Río de lava"] = E(null, 4, Suelo(C(0xFFD7A6), .7f), (l, t) => { float w = l.Ancho, x = M(w * .1f, w * .62f, U(t, .4f, 3.4f)); Elenco.Lava(l, w * .26f, .74f, w * .5f, .4f, t); l.Poli(C(0xE3BB7E), 1, w * .22f, .8f, w * .8f, .8f, w * .77f, .9f, w * .25f, .9f); for (int i = 1; i < 6; i++) { float u = w * (.24f + i * .09f); l.Linea(T, .5f, u, .8f, u, .9f); } Elenco.Coche(l, x, .86f, .44f, Cara.Susto, t, t * 7); }).Q(2),
            ["Habitaciones"] = E(null, 4, l => { Suelo(Rosa)(l); float w = l.Ancho; l.Poli(C(0xF1EDE0), 1, w * .4f, .8f, w * .4f, l.Arriba - .1f, w + .1f, l.Arriba - .1f, w + .1f, .8f); l.Poli(Noche, 1, w * .48f, .8f, w * .48f, .3f, w * .64f, .3f, w * .64f, .8f); }, (l, t) => { float w = l.Ancho, f = U(t, 1, 3); Elenco.Meta(l, w * .54f, .79f, .26f, t); Elenco.Persona(l, M(w * .14f, w * .36f, f), .95f, .62f, f > .9f ? Cara.Feliz : Cara.Duda, t, f > 0 && f < 1 ? t * 9 : 0); if (t < 1) Elenco.Pregunta(l, w * .14f, .2f, .16f, Ambar); }).Q(2.9f),
            ["Patio de zombis"] = E(null, 4, Rayos(C(0x7FB37A), C(0x90C08A), .4f, .6f, .8f), (l, t) => { float w = l.Ancho; Elenco.Zombi(l, w * .14f + Sen(t * 1.57f) * .08f, .86f, .52f, t, t * 5); Elenco.Zombi(l, w * .5f - Sen(t * 1.57f) * .1f, .88f, .56f, t, t * 5 + 2, -1); Elenco.Cubo(l, w * .32f, .97f, .4f, Cara.Susto, t, 0, Sen(t * 26) * 2); }),
            ["Luz roja, luz verde"] = E(null, 4, Suelo(Cielo), (l, t) => { float w = l.Ancho; bool rojo = t > 1.9f; Elenco.Semaforo(l, w * .48f, .86f, .76f, rojo); float x = M(w * .06f, w * .23f, U(t, 0, 1.9f)); if (!rojo) Elenco.Prisa(l, x - .3f, .92f, .4f, t); Elenco.Coche(l, x, .95f, .5f, rojo ? Cara.Susto : Cara.Feliz, t, rojo ? 0 : t * 12, rojo ? Mathf.Exp(-(t - 1.9f) * 5) * 7 : 0); }).Q(2.8f),
            ["Banquete"] = E(null, 4, Rayos(Ambar, C(0xFFD76B), .4f, .6f, .82f), (l, t) => { float w = l.Ancho; Elenco.Queso(l, w * .1f, .97f, .3f, -8); Elenco.Rata(l, w * .36f, .95f, .66f, Cara.Feliz, t, 0, Sen(t * 6) * 3, "arriba"); Elenco.Queso(l, w * .6f, .98f, .34f, 6); Elenco.Queso(l, w * .8f, .95f, .26f, -4); Elenco.Queso(l, w * .68f, .7f, .24f, 10 + Sen(t * 6) * 5); }),
            ["Zigzag peligroso"] = E(null, 4, Suelo(C(0xFFCBA8)), (l, t) => { float w = l.Ancho, x = w * .36f + Sen(t * 1.57f) * w * .05f; Elenco.Muro(l, w * .04f, .9f, .17f, .56f); Elenco.Lava(l, w * .56f, .84f, w * .5f, .3f, t); Elenco.Cubo(l, x, .95f, .48f, Cara.Susto, t, t * 8, 0, 0, .4f, Mathf.Cos(t * 1.57f) > 0 ? 1 : -1); for (int i = 0; i < 2; i++) { float f = Mathf.Repeat(t * 1.2f + i * .5f, 1); l.Disco(x + .22f + f * .1f, .5f + f * .2f, .022f * (1 - f), C(0xCDE7E2), .7f); } }),
            ["Laberinto al azar"] = E(null, 4, Suelo(C(0xBFDCE6)), (l, t) => { float w = l.Ancho; Elenco.Muro(l, w * .02f, .84f, .2f, .5f); Elenco.Muro(l, w * .5f, .84f, .34f, .3f); Elenco.Rata(l, w * .32f, .97f, .62f, Cara.Duda, t, 0, Sen(t * 1.5f) * 4, "cuaderno"); for (int i = 0; i < 2; i++) Elenco.Pregunta(l, w * (.2f + i * .24f), .22f + Sen(t * 3 + i * 2) * .02f, .15f, i == 0 ? Ambar : C(0xFFFFFF)); }),
        };

        // ---------------------------------------------------------------- que hace cada pieza al construir
        public static Escena Pieza(char c)
        {
            switch (c)
            {
                case Mapa.Pared: return E("", 3, Suelo(Cielo), (l, t) => { float w = l.Ancho, x = M(w * .2f, w * .5f, L(t, .2f, 1)) - U(t, 1, 1.4f) * w * .05f; Elenco.Muro(l, w * .66f, .94f, .22f, .62f); Elenco.Golpe(l, w * .65f, .5f, .17f, L(t, 1, 1.8f)); Elenco.Cubo(l, x, .95f, .52f, t < 1 ? Cara.Normal : Cara.Mareo, t, Fase(t, .2f, 1), 0, t > 1 ? Mathf.Exp(-(t - 1) * 5) * .8f : 0); });
                case Mapa.Lava: return E("", 3.2f, Suelo(C(0xFFD9B8)), (l, t) => { float w = l.Ancho, u = L(t, .3f, 1.2f); if (t < 1.9f) Elenco.Cubo(l, M(w * .22f, w * .62f, u), .95f - Sen(u * 3.14f) * .2f + U(t, 1.2f, 1.9f) * .5f, .5f, t < .3f ? Cara.Normal : Cara.Susto, t, 0, u * 14); Elenco.Lava(l, w * .42f, .84f, w * .42f, .22f, t); Elenco.Humo(l, w * .62f, .7f, .24f, L(t, 1.3f, 2.6f)); });
                case Mapa.Queso: return E("", 3, Suelo(Crema), (l, t) => { float w = l.Ancho; bool come = t > 1.3f; if (!come) Elenco.Queso(l, w * .66f, .95f, .3f, Sen(t * 3) * 4); Elenco.Rata(l, M(w * .26f, w * .5f, L(t, .3f, 1.3f)), .95f, .66f, come ? Cara.Feliz : Cara.Normal, t, Fase(t, .3f, 1.3f), 0, come ? "queso" : null); Premio(l, w * .74f, .42f, L(t, 1.4f, 2.6f), .1f); });
                case Mapa.Semaforo: return E("", 4, Suelo(Cielo), (l, t) => { float w = l.Ancho; bool rojo = t > 1.6f && t < 3.2f; float x = M(w * .16f, w * .4f, L(t, 0, 1.6f)) + w * .14f * L(t, 3.2f, 4); Elenco.Semaforo(l, w * .82f, .92f, .78f, rojo); Elenco.Cubo(l, x, .95f, .5f, rojo ? Cara.Susto : Cara.Normal, t, rojo ? .8f : t * 13, 0, 0, 1); });
                case Mapa.ZombiH: return E("", 4, Suelo(C(0xB9C7DE)), (l, t) => { float w = l.Ancho; Elenco.Zombi(l, M(w * .25f, w * .75f, Mathf.PingPong(t, 2) / 2), .96f, .7f, t, t * 7, t < 2 ? 1 : -1); });
                case 'A': return E("", 3, Suelo(Melon), (l, t) => { float w = l.Ancho; l.Elipse(w / 2, .9f, .3f, .075f, null, 0); l.Traza(T, 5); l.Elipse(w / 2, .9f, .3f, .075f, null, 0); l.Traza(Nar, 3); float h = Sen(L(t, .2f, .9f) * 3.14f) * .3f; Elenco.Cubo(l, w / 2, .92f - h, .54f * U(t, 0, .4f) + .001f, t < .9f ? Cara.Susto : Cara.Normal, t, 0, 0, t > .9f ? Mathf.Exp(-(t - .9f) * 6) * .5f : 0); }).Q(2);
                case 'B': return E("", 3.4f, Rayos(Ambar, C(0xFFD869), .7f, .6f, .82f), (l, t) => { float w = l.Ancho; bool ya = t > 1.2f; Elenco.Meta(l, w * .74f, .92f, .66f, t); Elenco.Cubo(l, M(w * .16f, w * .5f, L(t, .1f, 1.2f)), .95f - (ya ? Mathf.Abs(Sen((t - 1.2f) * 6)) * .1f : 0), .5f, ya ? Cara.Feliz : Cara.Normal, t, Fase(t, .1f, 1.2f)); for (int i = 0; i < 3; i++) Premio(l, w * (.36f + i * .16f), .36f, L(t, 1.3f + i * .15f, 2.7f + i * .15f), .08f); });
                default: return E("", 2.8f, Suelo(Rosa), (l, t) => { float w = l.Ancho, u = L(t, .3f, 1.4f); if (u < 1) Elenco.Muro(l, w * .5f + .3f * u, .94f, .34f * (1 - u) + .01f, .5f); l.Dentro(M(w * .36f, w * .74f, u) + Sen(t * 24) * .02f * (u < 1 ? 1 : 0), .7f, 1, -18); l.Caja(-.1f, -.17f, .2f, .3f, .04f, C(0xF2A7AE)); l.Caja(-.1f, -.02f, .2f, .16f, .02f, C(0x58C4C9)); l.Fuera(); Elenco.Humo(l, w * .66f, .8f, .22f, L(t, 1.3f, 2.4f)); });
            }
        }
        /// Fin de una leccion: contento si lo ha conseguido, y sin rendirse si el experimento ha salido mal (res = 4).
        public static Escena Final(CharacterKind k, int res) => res == 4
            ? E("Sin esa ayuda no lo consigue. ¡Y ahora sabes por qué!", 4, Rayos(C(0x57B39B), C(0x6CC4AD), .5f, .6f, .82f), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .86f, .84f, .34f, t); Personaje(l, k, w * .42f, .96f, .64f, t < 2.4f ? Cara.Duda : Cara.Normal, t, 0); if (t < 2.4f) Elenco.Pregunta(l, w * .42f, .26f + Sen(t * 3) * .015f, .18f, Ambar); }).Q(1)
            : E("¡Conseguido!", 3.2f, Rayos(Ambar, C(0xFFD869), .5f, .6f, .82f), (l, t) => { float w = l.Ancho; Elenco.Meta(l, w * .84f, .92f, .5f, t); Personaje(l, k, w * .42f, .96f - Mathf.Abs(Sen(t * 5)) * .08f, .62f, Cara.Feliz, t, 0); for (int i = 0; i < 5; i++) Premio(l, w * (.12f + i * .16f), .42f + (i % 2) * .14f, Mathf.Repeat(t * .5f + i * .23f, 1)); }).Q(1);
        /// El personaje, solo, contento o esperando: para las fichas.
        public static Escena Ficha(CharacterKind k) => E("", 3, Suelo(k == CharacterKind.Cubo ? Melon : k == CharacterKind.Rata ? Rosa : k == CharacterKind.Persona ? C(0xBDE4E5) : C(0xFFD9B8)), (l, t) => Personaje(l, k, l.Ancho / 2, .95f, .72f, t < 1.6f ? Cara.Normal : Cara.Feliz, t, t < 1.6f ? t * 10 : 0)).Q(1);
    }
}
