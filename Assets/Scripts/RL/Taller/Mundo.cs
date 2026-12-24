// Una copia del escenario del Taller: fisica del personaje, sentidos y premios. No reserva memoria al simular.
using System;

namespace LaboratorioIA.RL
{
    public class Mundo
    {
        // sentidos (lo que esta apagado vale 0)
        public const int Obs = 33;
        public const int OBrujula = 0, OOlfato = 3, OVel = 6, OGiro = 7, OContacto = 8, OTiempo = 9, OPared = 10, OPeligro = 17, OLuz = 24, OMapa = 26, OQueso = 30;
        public const int Rayos = 7; public const float LargoRayo = 5f, Dt = 0.02f, Decision = 0.1f;
        const float VerdeMin = 2.2f, VerdeMax = 4.2f, RojoMin = 1.6f, RojoMax = 3f, Margen = 0.4f;

        public readonly MapaListo m; readonly CharacterSpec sp; readonly Random rng;
        public float x, y, v, w; public double rumbo;
        public bool contacto, eliminado, exito, fin, agotado, roja;
        public int pasos; public float retorno; public ulong comidos; public int quesos;
        float luzT, luzFin, pot, cr, sr, dist; public float t, tz;   // tz: en que punto de su ronda pillan a los zombis (distinto en cada intento)
        public readonly float[] dPared = new float[Rayos], dPeligro = new float[Rayos];

        // premios ya escalados
        readonly float pLlegar, pCamino, pQueso, pPeligro, pTiempo, dNorm;

        public Mundo(MapaListo m, int semilla)
        {
            this.m = m; sp = m.spec; rng = new Random(semilla);
            pLlegar = 2f * m.def.llegar; pCamino = 4f * m.def.acercarse; pQueso = 1.6f * m.def.queso; pPeligro = m.def.peligro; pTiempo = m.def.prisa / m.pasosMax; dNorm = m.HayCamino ? Math.Max(1f, m.d0) : 1f;
        }

        float U(float a, float b) => a + (b - a) * (float)rng.NextDouble();

        public void Reiniciar(float[] obs, bool cualquierSitio = false)
        {
            if (cualquierSitio) { int c = m.salidas[rng.Next(m.salidas.Length)]; x = m.CX(c % m.w); y = m.CY(c / m.w); rumbo = U(-3.1416f, 3.1416f); }
            else { x = m.inicioX; y = m.inicioY; rumbo = m.rumbo0 + U(-0.35f, 0.35f); }
            x += U(-0.12f, 0.12f); y += U(-0.12f, 0.12f);
            Comun(obs);
        }

        /// Coloca al personaje en un sitio concreto (para dibujar «que haria» desde cada casilla).
        public void Colocar(float px, float py, double r, float[] obs) { x = px; y = py; rumbo = r; Comun(obs); }

        void Comun(float[] obs)
        {
            v = w = 0; contacto = eliminado = exito = fin = agotado = roja = false; pasos = 0; retorno = 0; comidos = 0; quesos = 0; t = 0; tz = m.zombis.Length > 0 ? U(0, 30) : 0;
            luzT = 0; luzFin = U(VerdeMin, VerdeMax); Chocar(); cr = (float)Math.Cos(rumbo); sr = (float)Math.Sin(rumbo); dist = m.Distancia(x, y); pot = -pCamino * dist / dNorm;
            Sentir(obs);
        }

        /// Una decision (0,1 s). mover: 0 quieto, 1 adelante, 2 atras; girar: 0 recto, 1 izquierda, 2 derecha.
        public float Paso(int mover, int girar, float[] obs)
        {
            if (fin) return 0;
            float vObj = mover == 1 ? sp.maxSpeed : mover == 2 ? -sp.backSpeed : 0f, gObj = girar == 1 ? 1f : girar == 2 ? -1f : 0f;
            float premio = -pTiempo; contacto = false; float r2 = m.zombis.Length > 0 ? sp.radius * 0.85f + MapaListo.RadioZombi : 0; r2 *= r2;
            for (int k = 0; k < 5; k++)
            {
                float tasa = (Math.Abs(vObj) > Math.Abs(v) && vObj * v > 0) || v == 0 ? sp.accel : sp.brake;
                float dv = vObj - v, md = tasa * Dt; v += dv > md ? md : dv < -md ? -md : dv;
                float f = sp.needsSpeedToTurn ? Math.Min(1f, Math.Abs(v) / (0.5f * sp.maxSpeed)) * (v < 0 ? -1f : 1f) : 1f;
                w = gObj * sp.turnRate * f;
                if (w != 0)
                {
                    rumbo += w * Dt; if (rumbo > Math.PI) rumbo -= 2 * Math.PI; else if (rumbo < -Math.PI) rumbo += 2 * Math.PI;
                    cr = (float)Math.Cos(rumbo); sr = (float)Math.Sin(rumbo);
                }
                x += v * Dt * cr; y += v * Dt * sr;
                if (Chocar()) { contacto = true; v *= 0.6f; }
                t += Dt; int c = m.IY(y) * m.w + m.IX(x);
                if (m.lava[c]) eliminado = true;
                int q = m.quesoDe[c]; if (q >= 0 && (comidos >> q & 1) == 0) { comidos |= 1UL << q; quesos++; premio += pQueso; }
                for (int z = 0; z < m.zombis.Length; z++) { m.PosZombi(z, t + tz, out var zx, out var zy); zx -= x; zy -= y; if (zx * zx + zy * zy < r2) eliminado = true; }
                if (m.semaforo)
                {
                    luzT += Dt; if (luzT >= luzFin) { roja = !roja; luzT = 0; luzFin = roja ? U(RojoMin, RojoMax) : U(VerdeMin, VerdeMax); }
                    if (roja && luzT > Margen * 0.5f) premio -= 2f * pPeligro * Math.Abs(v) / sp.maxSpeed * 0.2f;
                    if (roja && luzT > Margen && Math.Abs(v) > 0.08f) eliminado = true;
                }
                float ex = x - m.metaX, ey = y - m.metaY;
                if (!eliminado && ex * ex + ey * ey <= MapaListo.RadioMeta * MapaListo.RadioMeta) { exito = true; break; }
                if (eliminado) break;
            }
            pasos++;
            dist = m.Distancia(x, y); float p2 = exito ? 0f : -pCamino * dist / dNorm;
            premio += p2 - pot; pot = p2;
            if (exito) premio += pLlegar; else if (eliminado) premio -= pPeligro;
            agotado = !exito && !eliminado && pasos >= m.pasosMax; fin = exito || eliminado || agotado;
            retorno += premio; Sentir(obs);
            return premio;
        }

        bool Chocar()
        {
            float r = sp.radius; bool hit = false;
            float lx = m.hw - r, ly = m.hh - r;
            if (x < -lx) { x = -lx; hit = true; } else if (x > lx) { x = lx; hit = true; }
            if (y < -ly) { y = -ly; hit = true; } else if (y > ly) { y = ly; hit = true; }
            int ix = m.IX(x), iy = m.IY(y);
            for (int pasada = 0; pasada < 2; pasada++)
                for (int b = iy - 1; b <= iy + 1; b++) for (int a = ix - 1; a <= ix + 1; a++)
                {
                    if (a < 0 || b < 0 || a >= m.w || b >= m.h || !m.solido[b * m.w + a]) continue;
                    float x0 = a - m.hw, y0 = b - m.hh, qx = x < x0 ? x0 : x > x0 + 1 ? x0 + 1 : x, qy = y < y0 ? y0 : y > y0 + 1 ? y0 + 1 : y;
                    float dx = x - qx, dy = y - qy, d2 = dx * dx + dy * dy;
                    if (d2 >= r * r) continue; hit = true;
                    if (d2 > 1e-10f) { float d = (float)Math.Sqrt(d2), k = r / d; x = qx + dx * k; y = qy + dy * k; }
                    else
                    {   // el centro ha quedado dentro del bloque: sale por la cara mas cercana
                        float l = x - x0, rr = x0 + 1 - x, bb = y - y0, tt = y0 + 1 - y, mn = Math.Min(Math.Min(l, rr), Math.Min(bb, tt));
                        if (mn == l) x = x0 - r; else if (mn == rr) x = x0 + 1 + r; else if (mn == bb) y = y0 - r; else y = y0 + 1 + r;
                    }
                }
            return hit;
        }

        void Rayo(float dx, float dy, out float pared, out float peligro)
        {
            int ix = m.IX(x), iy = m.IY(y), sx = dx > 0 ? 1 : -1, sy = dy > 0 ? 1 : -1;
            float fx = x + m.hw - ix, fy = y + m.hh - iy, ax = Math.Abs(dx) < 1e-6f ? 1e9f : 1f / Math.Abs(dx), ay = Math.Abs(dy) < 1e-6f ? 1e9f : 1f / Math.Abs(dy);
            float tx = (sx > 0 ? 1f - fx : fx) * ax, ty = (sy > 0 ? 1f - fy : fy) * ay, d = 0;
            pared = LargoRayo; peligro = LargoRayo;
            while (true)
            {
                if (tx < ty) { d = tx; tx += ax; ix += sx; } else { d = ty; ty += ay; iy += sy; }
                if (d >= LargoRayo) break;
                if (ix < 0 || iy < 0 || ix >= m.w || iy >= m.h || m.solido[iy * m.w + ix]) { pared = d; break; }
                if (d < peligro && m.lava[iy * m.w + ix]) peligro = d;
            }
            for (int z = 0; z < m.zombis.Length; z++)
            {
                m.PosZombi(z, t + tz, out var zx, out var zy); zx -= x; zy -= y;
                float p = zx * dx + zy * dy; if (p <= 0) continue;
                float c2 = zx * zx + zy * zy - p * p, r2 = 0.35f * 0.35f; if (c2 > r2) continue;
                float e = Math.Max(0, p - (float)Math.Sqrt(r2 - c2)); if (e < peligro && e < pared) peligro = e;
            }
        }

        static readonly float[] CosR = Tabla(true), SinR = Tabla(false);
        static float[] Tabla(bool c) { var r = new float[Rayos]; for (int i = 0; i < Rayos; i++) r[i] = (float)(c ? Math.Cos(AnguloRayo(i)) : Math.Sin(AnguloRayo(i))); return r; }
        public static float AnguloRayo(int i) => -1.5708f + 3.14159f * i / (Rayos - 1);

        void Hacia(float tx, float ty, float[] o, int k, float c, float s)
        {
            float dx = tx - x, dy = ty - y, d = (float)Math.Sqrt(dx * dx + dy * dy); if (d < 1e-4f) { o[k] = 1; o[k + 1] = 0; return; }
            dx /= d; dy /= d; o[k] = dx * c + dy * s; o[k + 1] = dy * c - dx * s;
        }

        void Sentir(float[] o)
        {
            Array.Clear(o, 0, Obs);
            float c = cr, s = sr; var def = m.def;
            if (def.brujula)
            {
                Hacia(m.metaX, m.metaY, o, OBrujula, c, s); float dx = m.metaX - x, dy = m.metaY - y;
                o[OBrujula + 2] = 1f - (float)Math.Sqrt(dx * dx + dy * dy) / m.diag;
            }
            if (def.olfato)
            {
                int i = m.IY(y) * m.w + m.IX(x);
                Hacia(m.olX[i], m.olY[i], o, OOlfato, c, s); o[OOlfato + 2] = Math.Max(0f, 1f - dist / (dNorm * 1.5f + 1f));
            }
            o[OVel] = v / sp.maxSpeed; o[OGiro] = w / sp.turnRate; o[OContacto] = contacto ? 1 : 0; o[OTiempo] = 1f - pasos / (float)m.pasosMax;
            if (def.ojos)
            {
                for (int i = 0; i < Rayos; i++)
                {
                    float ca = CosR[i], sa = SinR[i];
                    Rayo(c * ca - s * sa, s * ca + c * sa, out dPared[i], out dPeligro[i]);
                    o[OPared + i] = 1f - dPared[i] / LargoRayo; o[OPeligro + i] = 1f - dPeligro[i] / LargoRayo;
                }
                if (m.semaforo) { o[OLuz] = roja ? 1 : 0; o[OLuz + 1] = Math.Min(1f, luzT / 3f); }
                if (m.quesos.Count > 0)
                {
                    float best = LargoRayo * LargoRayo, bx = 0, by = 0; bool hay = false;
                    for (int q = 0; q < m.quesos.Count; q++)
                    {
                        if ((comidos >> q & 1) != 0) continue; float qx = m.CX(m.quesos[q].x), qy = m.CY(m.quesos[q].y), d2 = (qx - x) * (qx - x) + (qy - y) * (qy - y);
                        if (d2 < best && SeVe(qx, qy)) { best = d2; bx = qx; by = qy; hay = true; }
                    }
                    if (hay) { Hacia(bx, by, o, OQueso, c, s); o[OQueso + 2] = 1f - (float)Math.Sqrt(best) / LargoRayo; }
                }
            }
            if (def.mapa) { o[OMapa] = x / m.hw; o[OMapa + 1] = y / m.hh; o[OMapa + 2] = c; o[OMapa + 3] = s; }
        }

        bool SeVe(float tx, float ty)
        {
            float dx = tx - x, dy = ty - y; int n = (int)((float)Math.Sqrt(dx * dx + dy * dy) * 4) + 1;
            for (int i = 1; i < n; i++) { float k = i / (float)n; if (m.solido[m.IY(y + dy * k) * m.w + m.IX(x + dx * k)]) return false; }
            return true;
        }

        // --------------------------------------------------------------- situaciones para la tabla de la rata
        /// Con «mapa»: casilla x hacia donde mira x luz. Sin el: hacia donde quiere ir x paredes x peligros x luz x si se mueve.
        public static int Situaciones(MapaListo m) => m.def.mapa ? m.w * m.h * 8 * 2 : 9 * 8 * 8 * 2 * 2;
        public static int Situacion(float[] o, MapaListo m)
        {
            int luz = o[OLuz] > 0.5f ? 1 : 0;
            if (m.def.mapa)
            {
                int cx = m.IX(o[OMapa] * m.hw), cy = m.IY(o[OMapa + 1] * m.hh);
                return ((cy * m.w + cx) * 8 + Octante(o[OMapa + 2], o[OMapa + 3])) * 2 + luz;
            }
            Partes(o, m, out _, out int dir, out int par, out int pel);
            return (((dir * 8 + par) * 8 + pel) * 2 + luz) * 2 + (Math.Abs(o[OVel]) > 0.05f ? 1 : 0);
        }
        /// Las partes de una situacion sin mapa: que sigue (k), hacia donde, paredes y peligros (bits: 1 derecha, 2 delante, 4 izquierda).
        public static void Partes(float[] o, MapaListo m, out int k, out int dir, out int par, out int pel)
        {
            k = o[OQueso + 2] > 0.4f && m.def.queso > 0 ? OQueso : m.def.olfato ? OOlfato : OBrujula;
            dir = o[k] == 0 && o[k + 1] == 0 ? 8 : Octante(o[k], o[k + 1]);
            const float P = 0.86f, D = 0.80f;   // pared a menos de 0,7 m; peligro a menos de 1 m
            par = (Math.Max(o[OPared], o[OPared + 1]) > P ? 1 : 0) | (Math.Max(o[OPared + 2], Math.Max(o[OPared + 3], o[OPared + 4])) > P ? 2 : 0) | (Math.Max(o[OPared + 5], o[OPared + 6]) > P ? 4 : 0);
            pel = (Math.Max(o[OPeligro], o[OPeligro + 1]) > D ? 1 : 0) | (Math.Max(o[OPeligro + 2], Math.Max(o[OPeligro + 3], o[OPeligro + 4])) > D ? 2 : 0) | (Math.Max(o[OPeligro + 5], o[OPeligro + 6]) > D ? 4 : 0);
        }
        static int Octante(float c, float s) => (int)MathF.Floor((MathF.Atan2(s, c) + 3.14159f + 0.3927f) / 0.785398f) & 7;
    }
}
