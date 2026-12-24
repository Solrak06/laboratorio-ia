// Colisiones con la forma real de cada modelo: cada cuerpo es un rectangulo orientado (OBB) con el tamano de la
// huella de su modelo de Blender (ancho x largo y desplazamiento hacia delante). El balon es un circulo.
// Separacion por el eje de minima penetracion (SAT) e impulso a lo largo de la normal.
using System;

namespace LaboratorioIA.RL
{
    public partial class ArenaEnv
    {
        // ---------------------------------------------------------------- geometria de un cuerpo
        static double HW(Body b) => b.isBall ? b.Radius : b.kind.hw;
        static double HL(Body b) => b.isBall ? b.Radius : b.kind.hl;
        /// Centro de la huella (algunos modelos son mas largos por delante: hocico, brazos, canon).
        public static void Center(Body b, out double cx, out double cy)
        {
            double o = b.isBall ? 0 : b.kind.ofs;
            cx = b.x + Math.Cos(b.heading) * o; cy = b.y + Math.Sin(b.heading) * o;
        }

        /// Proyeccion (medio ancho) de la huella sobre un eje unitario (nx, ny).
        static double Proj(Body b, double nx, double ny)
        {
            if (b.isBall) return b.Radius;
            double fx = Math.Cos(b.heading), fy = Math.Sin(b.heading);   // delante
            double rx = -fy, ry = fx;                                     // lado
            return b.kind.hl * Math.Abs(fx * nx + fy * ny) + b.kind.hw * Math.Abs(rx * nx + ry * ny);
        }

        /// Penetracion entre dos cuerpos (SAT). Devuelve la profundidad (negativa = separados) y la normal de a hacia b.
        static double Sat(Body a, Body b, out double nx, out double ny)
        {
            Center(a, out var ax, out var ay); Center(b, out var bx, out var by);
            double dx = bx - ax, dy = by - ay;
            nx = 1; ny = 0;
            if (a.isBall && b.isBall)
            {
                double d = Math.Sqrt(dx * dx + dy * dy);
                if (d > 1e-9) { nx = dx / d; ny = dy / d; }
                return a.Radius + b.Radius - d;
            }
            if (a.isBall || b.isBall) return CircleBox(a.isBall ? a : b, a.isBall ? b : a, a.isBall, out nx, out ny);
            double best = double.MaxValue;
            Span<double> axes = stackalloc double[8];
            double fa = a.heading, fb = b.heading;
            axes[0] = Math.Cos(fa); axes[1] = Math.Sin(fa); axes[2] = -Math.Sin(fa); axes[3] = Math.Cos(fa);
            axes[4] = Math.Cos(fb); axes[5] = Math.Sin(fb); axes[6] = -Math.Sin(fb); axes[7] = Math.Cos(fb);
            for (int k = 0; k < 4; k++)
            {
                double ux = axes[2 * k], uy = axes[2 * k + 1];
                double dist = dx * ux + dy * uy;
                double ov = Proj(a, ux, uy) + Proj(b, ux, uy) - Math.Abs(dist);
                if (ov < best) { best = ov; double s = dist >= 0 ? 1 : -1; nx = ux * s; ny = uy * s; }
            }
            return best;
        }

        /// Circulo (balon) contra rectangulo orientado.
        static double CircleBox(Body c, Body box, bool circleIsA, out double nx, out double ny)
        {
            Center(box, out var bx, out var by);
            double fx = Math.Cos(box.heading), fy = Math.Sin(box.heading), rx = -fy, ry = fx;
            double px = c.x - bx, py = c.y - by;
            double lf = px * fx + py * fy, lr = px * rx + py * ry;
            double cf = Math.Max(-box.kind.hl, Math.Min(box.kind.hl, lf)), cr = Math.Max(-box.kind.hw, Math.Min(box.kind.hw, lr));
            double qx = bx + fx * cf + rx * cr, qy = by + fy * cf + ry * cr;   // punto mas cercano
            double dx = c.x - qx, dy = c.y - qy, d = Math.Sqrt(dx * dx + dy * dy);
            double depth;
            if (d > 1e-9) { nx = dx / d; ny = dy / d; depth = c.Radius - d; }
            else
            {
                // centro dentro del rectangulo: sale por la cara mas cercana
                double ef = box.kind.hl - Math.Abs(lf), er = box.kind.hw - Math.Abs(lr);
                if (ef < er) { nx = fx * Math.Sign(lf); ny = fy * Math.Sign(lf); depth = c.Radius + ef; }
                else { nx = rx * Math.Sign(lr); ny = ry * Math.Sign(lr); depth = c.Radius + er; }
            }
            // normal de "a" hacia "b": si el circulo es a, apunta del circulo a la caja
            if (circleIsA) { nx = -nx; ny = -ny; }
            return depth;
        }

        /// Distancia aproximada entre las huellas de dos cuerpos (0 o menos = se tocan). Para golpes, pilladas, etc.
        public double Gap(Body a, Body b) => -Sat(a, b, out _, out _);

        /// Un punto (con radio r) toca la huella del cuerpo.
        public static bool PointHits(Body b, double px, double py, double r)
        {
            Center(b, out var cx, out var cy);
            double fx = Math.Cos(b.heading), fy = Math.Sin(b.heading);
            double dx = px - cx, dy = py - cy;
            double lf = dx * fx + dy * fy, lr = -dx * fy + dy * fx;
            return Math.Abs(lf) <= HL(b) + r && Math.Abs(lr) <= HW(b) + r;
        }

        // ---------------------------------------------------------------- resolucion
        void CollideAll()
        {
            var list = new System.Collections.Generic.List<Body>();
            foreach (var b in bodies) if (b.alive) list.Add(b);
            if (ball != null) list.Add(ball);
            for (int it = 0; it < 3; it++)
            {
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        Body a = list[i], c = list[j];
                        double depth = Sat(a, c, out var nx, out var ny);
                        if (depth <= 0) continue;
                        double ia = 1 / a.Mass, ic = 1 / c.Mass, s = ia + ic;
                        a.x -= nx * depth * ia / s; a.y -= ny * depth * ia / s; c.x += nx * depth * ic / s; c.y += ny * depth * ic / s;
                        double vrel = (c.vx - a.vx) * nx + (c.vy - a.vy) * ny;
                        if (vrel < 0 && it == 0)
                        {
                            double e = (a.isBall || c.isBall) ? 0.7 : 0.15;
                            double jimp = -(1 + e) * vrel / s;
                            a.vx -= jimp * ia * nx; a.vy -= jimp * ia * ny; c.vx += jimp * ic * nx; c.vy += jimp * ic * ny;
                        }
                        if (!a.isBall && !c.isBall) { a.contact = c.contact = true; }
                        else { (a.isBall ? c : a).contact = true; }
                    }
                Walls(list);
                CollideBoxes();
            }
        }

        /// Paredes de los campos rectangulares (el sumo no tiene: se cae del ring).
        void Walls(System.Collections.Generic.List<Body> list)
        {
            if (cfg.mode == ArenaMode.Sumo || cfg.mode == ArenaMode.SumoGrupal) return;
            double hx = cfg.halfX, hy = cfg.mode == ArenaMode.Carrera ? cfg.raceLength / 2 + 1.5 : cfg.halfY;
            foreach (var b in list)
            {
                double ex = Proj(b, 1, 0), ey = Proj(b, 0, 1);
                Center(b, out var cx, out var cy);
                bool goalMouth = cfg.mode == ArenaMode.Futbol && b.isBall && Math.Abs(b.y) < cfg.goalHalfWidth;
                double bounce = b.isBall ? 0.7 : 0.1;
                if (!goalMouth)
                {
                    if (cx < -hx + ex) { b.x += -hx + ex - cx; if (b.vx < 0) b.vx = -b.vx * bounce; }
                    if (cx > hx - ex) { b.x -= cx - (hx - ex); if (b.vx > 0) b.vx = -b.vx * bounce; }
                }
                if (cy < -hy + ey) { b.y += -hy + ey - cy; if (b.vy < 0) b.vy = -b.vy * bounce; }
                if (cy > hy - ey) { b.y -= cy - (hy - ey); if (b.vy > 0) b.vy = -b.vy * bounce; }
            }
        }

        /// Obstaculos rectangulares fijos contra las huellas de los cuerpos.
        void CollideBoxes()
        {
            if (BoxCount == 0) return;
            void Push(Body b)
            {
                for (int k = 0; k < BoxCount; k++)
                {
                    Box(k, out var bx, out var by, out var hx, out var hy);
                    double depth, nx, ny;
                    Center(b, out var cx, out var cy);
                    if (b.isBall)
                    {
                        double qx = Math.Max(bx - hx, Math.Min(cx, bx + hx)), qy = Math.Max(by - hy, Math.Min(cy, by + hy));
                        double dx = cx - qx, dy = cy - qy, d = Math.Sqrt(dx * dx + dy * dy);
                        if (d > 1e-9) { nx = dx / d; ny = dy / d; depth = b.Radius - d; }
                        else { double px = hx - Math.Abs(cx - bx), py = hy - Math.Abs(cy - by); if (px < py) { nx = Math.Sign(cx - bx); ny = 0; depth = b.Radius + px; } else { nx = 0; ny = Math.Sign(cy - by); depth = b.Radius + py; } }
                    }
                    else
                    {
                        // SAT entre la huella orientada y la caja alineada con los ejes
                        double ddx = cx - bx, ddy = cy - by;
                        depth = double.MaxValue; nx = 1; ny = 0;
                        double fx = Math.Cos(b.heading), fy = Math.Sin(b.heading);
                        double[] ax = { 1, 0, 0, 1, fx, fy, -fy, fx };
                        for (int q = 0; q < 4; q++)
                        {
                            double ux = ax[2 * q], uy = ax[2 * q + 1];
                            double boxR = hx * Math.Abs(ux) + hy * Math.Abs(uy);
                            double dist = ddx * ux + ddy * uy;
                            double ov = Proj(b, ux, uy) + boxR - Math.Abs(dist);
                            if (ov < depth) { depth = ov; double sg = dist >= 0 ? 1 : -1; nx = ux * sg; ny = uy * sg; }
                        }
                    }
                    if (depth <= 0) continue;
                    b.x += nx * depth; b.y += ny * depth;
                    double vn = b.vx * nx + b.vy * ny;
                    if (vn < 0) { double e = b.isBall ? 0.7 : 0.1; b.vx -= (1 + e) * vn * nx; b.vy -= (1 + e) * vn * ny; }
                    if (!b.isBall) b.contact = true;
                }
            }
            foreach (var b in bodies) if (b.alive) Push(b);
            if (ball != null) Push(ball);
        }
    }
}
