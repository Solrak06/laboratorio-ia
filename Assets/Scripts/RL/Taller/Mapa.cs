// Taller: escenarios por casillas que cualquiera puede dibujar, y su version «compilada» para simular deprisa.
// Sin dependencias de Unity: tambien se comprueba fuera del motor (TallerCheck).
using System;
using System.Collections.Generic;
using System.Text;

namespace LaboratorioIA.RL
{
    /// Escenario del Taller. Se guarda tal cual en JSON.
    [Serializable]
    public class Mapa
    {
        public const char Suelo = '.', Pared = '#', Lava = '~', Queso = 'o', ZombiH = 'z', ZombiV = 'Z', Semaforo = 'S';

        public int version = 1;
        public string id = "", nombre = "Mi escenario";
        public int ancho = 12, alto = 9;
        public string celdas = "";                 // ancho*alto caracteres, fila 0 = la de abajo
        public int inicioX = 1, inicioY = 1, metaX = 10, metaY = 7;
        public CharacterKind quien = CharacterKind.Cubo;
        // que siente
        public bool brujula = true, ojos = true, olfato = true, mapa = false;
        // que le premia (0..1; 0,5 = lo recomendado)
        public float llegar = 0.5f, acercarse = 0.5f, queso = 0.5f, peligro = 0.5f, prisa = 0.5f;
        public string guardado = "";
        public int record = -1;                    // practicas que necesito para dominarlo (-1 = aun no)

        public const int MinAncho = 6, MinAlto = 5, MaxAncho = 18, MaxAlto = 12;

        public static Mapa Vacio(int ancho = 12, int alto = 9)
        {
            var m = new Mapa { ancho = ancho, alto = alto, celdas = new string(Suelo, ancho * alto) };
            m.inicioX = 1; m.inicioY = 1; m.metaX = ancho - 2; m.metaY = alto - 2;
            return m;
        }

        /// Dibuja un mapa con texto (primera linea = arriba). A = salida, B = meta.
        public static Mapa DeTexto(string nombre, params string[] filas)
        {
            var m = Vacio(filas[0].Length, filas.Length); m.nombre = nombre;
            var c = new char[m.ancho * m.alto];
            for (int f = 0; f < filas.Length; f++)
                for (int x = 0; x < m.ancho; x++)
                {
                    int y = m.alto - 1 - f; char ch = filas[f][x];
                    if (ch == 'A') { m.inicioX = x; m.inicioY = y; ch = Suelo; }
                    if (ch == 'B') { m.metaX = x; m.metaY = y; ch = Suelo; }
                    c[y * m.ancho + x] = ch;
                }
            m.celdas = new string(c);
            return m;
        }

        public bool Dentro(int x, int y) => x >= 0 && y >= 0 && x < ancho && y < alto;
        public char Celda(int x, int y) => Dentro(x, y) && y * ancho + x < celdas.Length ? celdas[y * ancho + x] : Pared;

        /// Pone una pieza. La salida y la meta mandan: no se pueden tapar. Devuelve true si algo cambia.
        public bool Poner(int x, int y, char c)
        {
            if (!Dentro(x, y) || Celda(x, y) == c) return false;
            if (c != Suelo && ((x == inicioX && y == inicioY) || (x == metaX && y == metaY))) return false;
            var sb = new StringBuilder(celdas);
            if (c == Semaforo) for (int i = 0; i < sb.Length; i++) if (sb[i] == Semaforo) sb[i] = Suelo;   // solo hay uno
            sb[y * ancho + x] = c; celdas = sb.ToString();
            return true;
        }

        public bool MoverInicio(int x, int y)
        {
            if (!Dentro(x, y) || (x == metaX && y == metaY) || (x == inicioX && y == inicioY)) return false;
            inicioX = x; inicioY = y; Limpiar(x, y); return true;
        }
        public bool MoverMeta(int x, int y)
        {
            if (!Dentro(x, y) || (x == inicioX && y == inicioY) || (x == metaX && y == metaY)) return false;
            metaX = x; metaY = y; Limpiar(x, y); return true;
        }
        void Limpiar(int x, int y) { var sb = new StringBuilder(celdas); sb[y * ancho + x] = Suelo; celdas = sb.ToString(); }

        /// Cambia el tamano conservando lo dibujado que siga cabiendo.
        public void Redimensionar(int w, int h)
        {
            w = Math.Max(MinAncho, Math.Min(MaxAncho, w)); h = Math.Max(MinAlto, Math.Min(MaxAlto, h));
            var c = new char[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c[y * w + x] = Dentro(x, y) ? Celda(x, y) : Suelo;
            celdas = new string(c); ancho = w; alto = h;
            inicioX = Math.Min(inicioX, w - 1); inicioY = Math.Min(inicioY, h - 1);
            metaX = Math.Min(metaX, w - 1); metaY = Math.Min(metaY, h - 1);
            if (metaX == inicioX && metaY == inicioY) { if (metaX > 0) metaX--; else metaX++; }
            Limpiar(inicioX, inicioY); Limpiar(metaX, metaY);
        }

        public Mapa Copia() => (Mapa)MemberwiseClone();   // solo tiene valores y cadenas

        /// Arregla ficheros editados a mano o incompletos. Devuelve false si no se puede usar.
        public bool Sanear()
        {
            if (ancho < MinAncho || alto < MinAlto || ancho > MaxAncho || alto > MaxAlto || celdas == null) return false;
            if (celdas.Length != ancho * alto) celdas = celdas.PadRight(ancho * alto, Suelo).Substring(0, ancho * alto);
            if (!Dentro(inicioX, inicioY) || !Dentro(metaX, metaY) || (inicioX == metaX && inicioY == metaY)) return false;
            llegar = Lim(llegar); acercarse = Lim(acercarse); queso = Lim(queso); peligro = Lim(peligro); prisa = Lim(prisa);
            if (!Enum.IsDefined(typeof(CharacterKind), quien)) quien = CharacterKind.Cubo;
            Limpiar(inicioX, inicioY); Limpiar(metaX, metaY);
            return true;
        }
        static float Lim(float v) => float.IsNaN(v) ? 0.5f : Math.Max(0, Math.Min(1, v));

        public bool Tiene(char a, char b = '\0') { foreach (var c in celdas) if (c == a || (b != '\0' && c == b)) return true; return false; }

        /// Laberinto al azar que siempre tiene camino, con algun atajo abierto para que haya varias rutas.
        public static Mapa Laberinto(int ancho, int alto, int semilla)
        {
            ancho = Math.Max(7, Math.Min(MaxAncho, ancho)) | 1; if (ancho > MaxAncho) ancho -= 2;
            alto = Math.Max(5, Math.Min(MaxAlto, alto)) | 1; if (alto > MaxAlto) alto -= 2;
            var r = new Random(semilla);
            var c = new char[ancho * alto]; for (int i = 0; i < c.Length; i++) c[i] = Pared;
            var pila = new Stack<(int, int)>(); c[0] = Suelo; pila.Push((0, 0));   // las casillas pares son pasillo: el borde ya hace de pared
            while (pila.Count > 0)
            {
                var (x, y) = pila.Peek();
                var op = new List<(int, int)>();
                foreach (var (dx, dy) in new[] { (2, 0), (-2, 0), (0, 2), (0, -2) })
                { int a = x + dx, b = y + dy; if (a >= 0 && b >= 0 && a < ancho && b < alto && c[b * ancho + a] == Pared) op.Add((a, b)); }
                if (op.Count == 0) { pila.Pop(); continue; }
                var (nx, ny) = op[r.Next(op.Count)];
                c[(y + ny) / 2 * ancho + (x + nx) / 2] = Suelo; c[ny * ancho + nx] = Suelo; pila.Push((nx, ny));
            }
            for (int k = 0; k < ancho * alto / 14; k++)   // atajos
            {
                int x = r.Next(1, ancho - 1), y = r.Next(1, alto - 1);
                if ((x & 1) != (y & 1)) c[y * ancho + x] = Suelo;
            }
            var m = Vacio(ancho, alto); m.nombre = "Laberinto al azar"; m.celdas = new string(c);
            m.inicioX = 0; m.inicioY = 0; m.metaX = ancho - 1; m.metaY = alto - 1;
            return m;
        }
    }

    /// Mapa preparado para simular: rejillas planas, distancias por el camino real y direccion del «olfato».
    /// Es inmutable: lo comparten todas las copias y todos los hilos.
    public class MapaListo
    {
        public readonly Mapa def; public readonly CharacterSpec spec;
        public readonly int w, h; public readonly float hw, hh, diag;
        public readonly bool[] solido, lava;
        public readonly int[] quesoDe;             // indice de queso por casilla, -1 = no hay
        public readonly List<(int x, int y)> quesos = new List<(int, int)>();
        public struct Zombi { public float x0, x1, y0, y1, fase, largo; public bool vertical; }
        public readonly Zombi[] zombis;
        public readonly bool semaforo;
        public readonly float[] geo;               // metros por el camino hasta la meta; infinito = no se llega
        readonly int[] vecinas;                    // que casillas de alrededor se alcanzan sin cortar esquinas (9 bits)
        public readonly float[] olX, olY;          // punto al que «huele» cada casilla
        public readonly float inicioX, inicioY, metaX, metaY, d0; public readonly double rumbo0;
        public readonly int pasosMax;
        public readonly int[] salidas;             // casillas validas para empezar al practicar
        public bool HayCamino => !float.IsInfinity(d0);
        public const float VelZombi = 0.8f, RadioZombi = 0.24f, RadioMeta = 0.5f;

        public MapaListo(Mapa m)
        {
            def = m.Copia(); spec = CharacterSpec.Get(m.quien);
            if (m.quien == CharacterKind.Coche) { spec.maxSpeed = 2.6f; spec.turnRate = 3.2f; spec.accel = 5f; spec.radius = 0.3f; }   // coche de juguete: cabe y gira en pasillos de una casilla
            w = m.ancho; h = m.alto; hw = w / 2f; hh = h / 2f; diag = MathF.Sqrt(w * w + h * h);
            int n = w * h; solido = new bool[n]; lava = new bool[n]; quesoDe = new int[n];
            var zs = new List<Zombi>();
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * w + x; char c = m.Celda(x, y); quesoDe[i] = -1;
                solido[i] = c == Mapa.Pared || c == Mapa.Semaforo; lava[i] = c == Mapa.Lava;
                if (c == Mapa.Queso && quesos.Count < 63) { quesoDe[i] = quesos.Count; quesos.Add((x, y)); }
                if (c == Mapa.Semaforo) semaforo = true;
            }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                char c = m.Celda(x, y); if (c != Mapa.ZombiH && c != Mapa.ZombiV) continue;
                bool v = c == Mapa.ZombiV; int dx = v ? 0 : 1, dy = v ? 1 : 0, a = 0, b = 0;
                while (Libre(x - dx * (a + 1), y - dy * (a + 1))) a++;
                while (Libre(x + dx * (b + 1), y + dy * (b + 1))) b++;
                zs.Add(new Zombi { vertical = v, x0 = CX(x - dx * a), x1 = CX(x + dx * b), y0 = CY(y - dy * a), y1 = CY(y + dy * b), fase = a, largo = a + b });
            }
            zombis = zs.ToArray();
            inicioX = CX(m.inicioX); inicioY = CY(m.inicioY); metaX = CX(m.metaX); metaY = CY(m.metaY);

            // distancia por el camino (Dijkstra en 8 direcciones sin cortar esquinas); la lava no es camino
            geo = new float[n]; var sig = new int[n]; for (int i = 0; i < n; i++) { geo[i] = float.PositiveInfinity; sig[i] = -1; }
            int g = m.metaY * w + m.metaX; geo[g] = 0; var hecho = new bool[n];
            while (true)
            {
                int u = -1; for (int i = 0; i < n; i++) if (!hecho[i] && !float.IsInfinity(geo[i]) && (u < 0 || geo[i] < geo[u])) u = i;
                if (u < 0) break; hecho[u] = true; int ux = u % w, uy = u / w;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    if ((dx == 0 && dy == 0) || !Libre(ux + dx, uy + dy)) continue;
                    if (dx != 0 && dy != 0 && (!Libre(ux + dx, uy) || !Libre(ux, uy + dy))) continue;
                    int k = (uy + dy) * w + ux + dx; float d = geo[u] + (dx != 0 && dy != 0 ? 1.41421f : 1f);
                    if (d < geo[k] - 1e-5f) { geo[k] = d; sig[k] = u; }
                }
            }
            vecinas = new int[n];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int k = 0; k < 9; k++)
            {
                int dx = k % 3 - 1, dy = k / 3 - 1; if (!Libre(x + dx, y + dy) || float.IsInfinity(geo[(y + dy) * w + x + dx])) continue;
                if (dx != 0 && dy != 0 && (!Libre(x + dx, y) || !Libre(x, y + dy))) continue;
                vecinas[y * w + x] |= 1 << k;
            }
            d0 = geo[m.inicioY * w + m.inicioX];
            // olfato: el punto mas lejano del camino al que se puede ir en linea recta desde la casilla
            olX = new float[n]; olY = new float[n];
            for (int i = 0; i < n; i++)
            {
                int k = i, mejor = i;
                for (int s = 0; s < 6 && sig[k] >= 0; s++) { k = sig[k]; if (RectaLibre(i, k)) mejor = k; else break; }
                if (mejor == i && sig[i] >= 0) mejor = sig[i];
                olX[i] = CX(mejor % w); olY[i] = CY(mejor / w);
            }
            int si = m.inicioY * w + m.inicioX; rumbo0 = Math.Atan2(olY[si] - inicioY, olX[si] - inicioX);
            var sal = new List<int>();
            if (HayCamino) for (int i = 0; i < n; i++) if (geo[i] > 1.2f && geo[i] <= d0 * 1.05f + 0.1f) sal.Add(i);
            if (sal.Count == 0) sal.Add(si);
            salidas = sal.ToArray();
            // el limite de tiempo sale solo de lo largo que es el camino
            float seg = HayCamino ? d0 / spec.maxSpeed * 3f + 6f : 12f; if (semaforo) seg = seg * 1.8f + 6f;
            pasosMax = (int)(Math.Max(10f, Math.Min(60f, seg)) * 10f);
        }

        public float CX(int x) => x + 0.5f - hw;
        public float CY(int y) => y + 0.5f - hh;
        public int IX(float x) { int i = (int)(x + hw); return i < 0 ? 0 : i >= w ? w - 1 : i; }
        public int IY(float y) { int i = (int)(y + hh); return i < 0 ? 0 : i >= h ? h - 1 : i; }
        bool Libre(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && !solido[y * w + x] && !lava[y * w + x];

        bool RectaLibre(int a, int b)
        {
            float ax = a % w, ay = a / w, bx = b % w, by = b / w, l = MathF.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            int pasos = Math.Max(1, (int)(l * 5)); float nx = -(by - ay) / Math.Max(l, 1e-4f) * 0.38f, ny = (bx - ax) / Math.Max(l, 1e-4f) * 0.38f;
            for (int s = 0; s <= pasos; s++)
            {
                float t = s / (float)pasos, x = ax + (bx - ax) * t, y = ay + (by - ay) * t;
                for (int k = -1; k <= 1; k++) if (!Libre((int)MathF.Round(x + nx * k), (int)MathF.Round(y + ny * k))) return false;
            }
            return true;
        }

        /// Metros por el camino desde un punto cualquiera (continuo entre casillas).
        public float Distancia(float x, float y)
        {
            int ix = IX(x), iy = IY(y), i = iy * w + ix; float best = 1e9f, ux = x + hw, uy = y + hh; int ve = vecinas[i];
            for (int k = 0; ve != 0; k++, ve >>= 1)
            {
                if ((ve & 1) == 0) continue; int a = ix + k % 3 - 1, b = iy + k / 3 - 1;
                float gg = geo[b * w + a]; if (gg >= best) continue;
                float ex = a + 0.5f - ux, ey = b + 0.5f - uy, d = gg + (float)Math.Sqrt(ex * ex + ey * ey);
                if (d < best) best = d;
            }
            return best >= 1e9f ? d0 : best;
        }

        public void PosZombi(int k, float t, out float x, out float y)
        {
            var z = zombis[k]; x = z.x0; y = z.y0; if (z.largo <= 0) return;
            float u = (z.fase + t * VelZombi) % (2 * z.largo); if (u > z.largo) u = 2 * z.largo - u;
            if (z.vertical) y += u; else x += u;
        }
    }
}
