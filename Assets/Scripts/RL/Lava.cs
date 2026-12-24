// Modo «Escapa del volcan»: laberinto con una salida y lava que nace en un punto y avanza por los pasillos.
// La lava se calcula con la distancia por los pasillos (no en linea recta) desde su origen: cubre un punto
// cuando esa distancia es menor que lavaSpeed x (tiempo - lavaDelay). Es determinista: depende solo del tiempo.
// La misma rejilla da la distancia por los pasillos hasta la salida (para premiar el avance real, no el atajo
// imposible a traves de un muro).
using System;
using System.Collections.Generic;

namespace LaboratorioIA.RL
{
    /// Rejilla de distancias por los pasillos de un nivel (desde la lava y desde la salida).
    public class LavaGrid
    {
        public const double Cell = 0.2;
        public int nx, ny; public double x0, y0;
        public bool[] free;
        public double[] fromLava, fromExit;
        public double maxLava;

        static readonly Dictionary<string, LavaGrid> Cache = new Dictionary<string, LavaGrid>();

        public static LavaGrid For(LevelDef l)
        {
            string key = Key(l);
            lock (Cache)
            {
                if (Cache.TryGetValue(key, out var g)) return g;
                g = new LavaGrid(l); Cache[key] = g; return g;
            }
        }

        static string Key(LevelDef l)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"{l.halfX:F2},{l.halfY:F2},{l.lavaX:F2},{l.lavaY:F2},{l.goalX:F2},{l.goalY:F2}");
            foreach (var w in l.walls) sb.Append($"|{w.x:F2},{w.y:F2},{w.hx:F2},{w.hy:F2},{w.angle:F3}");
            return sb.ToString();
        }

        LavaGrid(LevelDef l)
        {
            x0 = -l.halfX; y0 = -l.halfY;
            nx = (int)Math.Ceiling(2 * l.halfX / Cell); ny = (int)Math.Ceiling(2 * l.halfY / Cell);
            free = new bool[nx * ny];
            var segs = new List<Seg>();
            foreach (var wd in l.walls)
            {
                double c = Math.Cos(wd.angle), s = Math.Sin(wd.angle);
                var pts = new (double, double)[4]; int k = 0;
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    double lx = sx * wd.hx, ly = sy * wd.hy;
                    pts[k++] = (wd.x + c * lx - s * ly, wd.y + s * lx + c * ly);
                }
                for (int i = 0; i < 4; i++) segs.Add(new Seg { ax = pts[i].Item1, ay = pts[i].Item2, bx = pts[(i + 1) % 4].Item1, by = pts[(i + 1) % 4].Item2 });
            }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    double cx = x0 + (i + 0.5) * Cell, cy = y0 + (j + 0.5) * Cell; bool ok = true;
                    foreach (var sg in segs) if (SegDist(cx, cy, sg) < 0.12) { ok = false; break; }
                    if (ok) foreach (var wd in l.walls) if (Inside(cx, cy, wd)) { ok = false; break; }
                    free[j * nx + i] = ok;
                }
            fromLava = Dijkstra(l.lavaX, l.lavaY);
            fromExit = Dijkstra(l.goalX, l.goalY);
            maxLava = 0; foreach (var d in fromLava) if (d < 1e8) maxLava = Math.Max(maxLava, d);
        }

        static bool Inside(double px, double py, WallDef wd)
        {
            double c = Math.Cos(-wd.angle), s = Math.Sin(-wd.angle), dx = px - wd.x, dy = py - wd.y;
            double lx = c * dx - s * dy, ly = s * dx + c * dy;
            return Math.Abs(lx) <= wd.hx && Math.Abs(ly) <= wd.hy;
        }

        static double SegDist(double px, double py, Seg s)
        {
            double abx = s.bx - s.ax, aby = s.by - s.ay, t = ((px - s.ax) * abx + (py - s.ay) * aby) / Math.Max(1e-12, abx * abx + aby * aby);
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            double cx = s.ax + abx * t - px, cy = s.ay + aby * t - py;
            return Math.Sqrt(cx * cx + cy * cy);
        }

        /// Celda que contiene el punto (puede ser un muro).
        public int RawCell(double x, double y)
        {
            int i = Math.Max(0, Math.Min(nx - 1, (int)Math.Floor((x - x0) / Cell))), j = Math.Max(0, Math.Min(ny - 1, (int)Math.Floor((y - y0) / Cell)));
            return j * nx + i;
        }

        public int CellOf(double x, double y)
        {
            int i = (int)Math.Floor((x - x0) / Cell), j = (int)Math.Floor((y - y0) / Cell);
            i = Math.Max(0, Math.Min(nx - 1, i)); j = Math.Max(0, Math.Min(ny - 1, j));
            int c = j * nx + i;
            if (free[c]) return c;
            // pegado a un muro: la celda libre vecina mas cercana (solo las contiguas: asi nunca salta al otro lado
            // de un muro, que con sus margenes ocupa mas de dos celdas)
            int best = c; double bd = double.MaxValue;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= nx || b >= ny || !free[b * nx + a]) continue;
                    double d = di * di + dj * dj; if (d < bd) { bd = d; best = b * nx + a; }
                }
            return best;
        }

        double[] Dijkstra(double sx, double sy)
        {
            var dist = new double[nx * ny];
            for (int i = 0; i < dist.Length; i++) dist[i] = 1e9;
            int s0 = CellOf(sx, sy); dist[s0] = 0;
            var pq = new SortedSet<(double, int)> { (0, s0) };
            int[] di = { 1, -1, 0, 0, 1, 1, -1, -1 }, dj = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (pq.Count > 0)
            {
                var (d, c) = pq.Min; pq.Remove(pq.Min);
                if (d > dist[c]) continue;
                int ci = c % nx, cj = c / nx;
                for (int k = 0; k < 8; k++)
                {
                    int a = ci + di[k], b = cj + dj[k];
                    if (a < 0 || b < 0 || a >= nx || b >= ny || !free[b * nx + a]) continue;
                    // en diagonal no se cuela por la esquina de un muro
                    if (k >= 4 && (!free[cj * nx + a] || !free[b * nx + ci])) continue;
                    double nd = d + (k >= 4 ? 1.41421356 : 1.0) * Cell;
                    int n = b * nx + a;
                    if (nd < dist[n]) { dist[n] = nd; pq.Add((nd, n)); }
                }
            }
            return dist;
        }
    }

    public partial class WorldEnv
    {
        LavaGrid lavaGrid;
        LavaGrid Grid => lavaGrid != null && lavaGridLevel == level ? lavaGrid : (lavaGrid = LavaGrid.For(lavaGridLevel = level));
        LevelDef lavaGridLevel;

        /// Distancia por los pasillos hasta la salida.
        public double ExitDistance(double px, double py) => Math.Min(Grid.fromExit[Grid.CellOf(px, py)], 99);

        /// Hasta donde ha llegado la lava (metros por los pasillos desde su origen) en el segundo t.
        public double LavaFront(double t) => level.lavaSpeed * Math.Max(0, t - level.lavaDelay);

        public bool LavaCovers(double px, double py, double t)
        {
            if (t < level.lavaDelay) return false;
            return Grid.fromLava[Grid.CellOf(px, py)] <= LavaFront(t);
        }
    }

    /// Estado de la tabla Q de la rata en el modo lava: zona del mapa (10 x 16), hacia donde queda la salida
    /// respecto a donde mira (8 sectores) y si tiene una pared justo delante.
    public static class LavaStates
    {
        public const int GX = 10, GY = 16, Angle = 8;
        public const int Count = GX * GY * Angle * 2;

        public static int Of(float[] o)
        {
            int gx = Math.Max(0, Math.Min(GX - 1, (int)Math.Floor((o[14] + 1) / 2 * GX)));
            int gy = Math.Max(0, Math.Min(GY - 1, (int)Math.Floor((o[15] + 1) / 2 * GY)));
            double ang = Math.Atan2(o[1], o[0]);
            int a = (int)Math.Floor((ang + Math.PI + Math.PI / Angle) / (2 * Math.PI) * Angle) % Angle;
            float center = Math.Min(o[9], Math.Min(o[10], o[11]));
            int wall = center < 0.1f ? 1 : 0;
            return ((gy * GX + gx) * Angle + a) * 2 + wall;
        }
    }
}
