// Cuenta con palabras normales que esta pasando y, si se atasca, que se puede probar. Solo usa datos medidos.
using System;
using System.Collections.Generic;
using System.Linq;

namespace LaboratorioIA.RL
{
    public static class Narrador
    {
        public static string Nombre(CharacterKind k) => k == CharacterKind.Cubo ? "El cubo" : k == CharacterKind.Rata ? "La rata" : k == CharacterKind.Persona ? "La persona" : "El coche";
        static bool Fem(CharacterKind k) => k == CharacterKind.Rata || k == CharacterKind.Persona;
        public static string Num(int n) { var s = Math.Abs(n).ToString(); for (int i = s.Length - 3; i > 0; i -= 3) s = s.Insert(i, "."); return s; }
        static string Veces(float a) { int n = (int)Math.Round(a * 10); return n == 0 ? "ninguna vez" : n == 10 ? "siempre" : $"{n} de cada 10 veces"; }

        public static string Frase(MapaListo m, IReadOnlyList<Foto> fotos, bool activo, bool dominado, int practicas, double segundos)
        {
            var k = m.def.quien; string q = Nombre(k); var f = fotos.Count > 0 ? fotos[fotos.Count - 1] : null;
            if (!m.HayCamino) return "No hay ningún camino hasta la meta. Vuelve a Construir y abre un hueco.";
            if (f == null || practicas == 0) return $"{q} todavía no sabe nada: se mueve sin ton ni son. Pulsa Entrenar.";
            if (dominado) return $"¡Lo domina! {q} ha necesitado {Num(practicas)} prácticas. Cambia algo y compara.";
            float mejor = 0; foreach (var x in fotos) mejor = Math.Max(mejor, x.aciertos);
            bool atascado = segundos > 14 && f.aciertos < 0.5f;
            if (atascado) { var c = Consejo(m, f); if (c != null) return c; }
            if (!activo) return $"En pausa. De momento llega {Veces(f.aciertos)}.";
            if (f.aciertos >= 0.9f) return "Ya llega casi siempre. Falta comprobar que no ha sido suerte.";
            if (f.aciertos > 0 && f.aciertos < mejor - 0.25f) return $"Ha empeorado: ahora llega {Veces(f.aciertos)}. Es normal, está probando otra forma de hacerlo.";
            if (f.aciertos > 0) return $"Empieza a pillarlo: llega {Veces(f.aciertos)}.";
            if (f.caidas >= 0.5f) return m.semaforo && !m.def.celdas.Contains("~") && m.zombis.Length == 0 ? $"Se mueve en rojo {Veces(f.caidas)} y pierde. Aún no ha entendido el semáforo."
                : m.zombis.Length > 0 && !m.def.celdas.Contains("~") ? $"Los zombis {(Fem(k) ? "la" : "lo")} pillan {Veces(f.caidas)}." : $"Acaba mal {Veces(f.caidas)}. Aprende también de esos golpes.";
            return practicas < 200 ? "Prueba cosas al azar. Todavía no llega ninguna vez." : "Sigue sin llegar, pero cada práctica cambia un poco su cerebro.";
        }

        /// Solo sugiere cosas que de verdad estan asi en la configuracion actual.
        static string Consejo(MapaListo m, Foto f)
        {
            var d = m.def; bool paredes = d.Tiene(Mapa.Pared), peligro = d.Tiene(Mapa.Lava, Mapa.ZombiH) || d.Tiene(Mapa.ZombiV), recto = m.d0 > 1.25f * Recta(m);
            if (!d.brujula && !d.olfato && !d.mapa) return "No tiene forma de saber dónde está la meta. Enciéndele la brújula, el olfato o el mapa.";
            if (d.acercarse < 0.05f) return "Solo recibe premio al llegar, y casi nunca llega. Sube «Acercarse» y verás la diferencia.";
            if (peligro && !d.ojos) return "No ve el peligro hasta que lo pisa. Ábrele los ojos.";
            if (f.caidas > 0.5f && d.peligro < 0.2f) return "Le da igual perder. Sube «Evitar el peligro».";
            if (paredes && recto && !d.olfato && !d.mapa) return "La brújula apunta en línea recta, pero hay paredes. El olfato le enseñaría el camino.";
            if (d.Tiene(Mapa.Queso) && d.queso > 0.7f) return "Le compensa más comer queso que llegar. Baja «Comer queso» o sube «Llegar».";
            if (d.llegar < 0.1f) return "Llegar casi no le da premio. Sube «Llegar».";
            return "Le está costando. Déjale más tiempo o prueba con otro personaje: cada uno aprende de una forma.";
        }
        static float Recta(MapaListo m) { float x = m.metaX - m.inicioX, y = m.metaY - m.inicioY; return Math.Max(1f, (float)Math.Sqrt(x * x + y * y)); }

        /// Lo que decide, con palabras (0..8 = mover x 3 + girar). apunte = como lo escribiria la rata: «seguir recto».
        public static string Accion(int c, CharacterKind quien, bool apunte = false)
        {
            int m = c / 3, g = c % 3; string l = g == 1 ? " a la izquierda" : g == 2 ? " a la derecha" : "", q = Fem(quien) ? "quieta" : "quieto"; string V(string a, string b) => apunte ? b : a;
            return m == 1 ? g == 0 ? V("sigue recto", "seguir recto") : V("avanza", "avanzar") + " girando" + l : m == 2 ? g == 0 ? V("da marcha atrás", "dar marcha atrás") : V("retrocede", "retroceder") + " girando" + l : g == 0 ? V("se queda ", "quedarse ") + q : V("gira", "girar") + l;
        }

        static readonly string[] Lados = { "detrás", "detrás, a la derecha", "a la derecha", "delante, a la derecha", "delante", "delante, a la izquierda", "a la izquierda", "detrás, a la izquierda" };
        /// La situacion en la que esta la rata, tal como la busca en su cuaderno (mismo reparto que Mundo.Situacion).
        public static string Situacion(float[] o, MapaListo m)
        {
            bool luz = o[Mundo.OLuz] > 0.5f; string fin = luz ? " El semáforo está en rojo." : "";
            if (m.def.mapa) return $"Está en la columna {m.IX(o[Mundo.OMapa] * m.hw) + 1}, fila {m.IY(o[Mundo.OMapa + 1] * m.hh) + 1}.{fin}";
            Mundo.Partes(o, m, out int k, out int dir, out int par, out int pel); string s = dir == 8 ? "No sabe hacia dónde ir." : (k == Mundo.OQueso ? "Hay queso " : k == Mundo.OOlfato ? "El camino va " : "La meta está ") + Lados[dir] + ".";
            string Tres(int b, string n) => b == 0 ? "" : b == 7 ? $" {n} por todas partes." : $" {n} {string.Join(" y ", new[] { (b & 2) != 0 ? "delante" : null, (b & 1) != 0 ? "a la derecha" : null, (b & 4) != 0 ? "a la izquierda" : null }.Where(x => x != null))}.";
            return s + Tres(par, "Pared") + Tres(pel, "Peligro") + fin;
        }

        /// En que se diferencia el experimento anterior del de ahora (para rotular la linea gris).
        public static string Diferencia(Mapa antes, Mapa ahora)
        {
            var l = new List<string>();
            if (antes.quien != ahora.quien) l.Add("con " + Nombre(antes.quien).ToLowerInvariant());
            void S(bool a, bool b, string n) { if (a != b) l.Add((a ? "con " : "sin ") + n); }
            S(antes.brujula, ahora.brujula, "brújula"); S(antes.ojos, ahora.ojos, "ojos"); S(antes.olfato, ahora.olfato, "olfato"); S(antes.mapa, ahora.mapa, "mapa");
            void P(float a, float b, string n) { if (Math.Abs(a - b) > 0.02f) l.Add((a < 0.02f ? "sin premio por " : a > b ? "más premio por " : "menos premio por ") + n); }
            P(antes.llegar, ahora.llegar, "llegar"); P(antes.acercarse, ahora.acercarse, "acercarse"); P(antes.queso, ahora.queso, "el queso");
            if (Math.Abs(antes.peligro - ahora.peligro) > 0.02f) l.Add(antes.peligro < 0.02f ? "sin castigo" : antes.peligro > ahora.peligro ? "más castigo" : "menos castigo");
            if (Math.Abs(antes.prisa - ahora.prisa) > 0.02f) l.Add(antes.prisa > ahora.prisa ? "más prisa" : "menos prisa");
            return l.Count == 0 ? "igual que ahora" : l.Count <= 2 ? string.Join(" y ", l) : $"{l[0]} y {l.Count - 1} cambios más";
        }
    }
}
