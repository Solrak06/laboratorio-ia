// Port a C# de la simulacion de referencia labcore-2d-v1 (app/labcore/world.py, task.py, env.py).
// Debe mantenerse identico al original: un cerebro entrenado en labcore solo es valido si la
// fisica, las observaciones y las recompensas coinciden.
using System;
using System.Collections.Generic;

namespace LaboratorioIA
{
    [Serializable]
    public class AgentProfile
    {
        public float radius = 0.2f;
        public float max_forward_speed = 2.0f;
        public float max_backward_speed = 1.0f;
        public float max_turn_rate = (float)Math.PI;
        public float physics_dt = 0.02f;
        public int decision_period = 5;
        public int ray_count = 7;
        public float ray_fov = (float)Math.PI;
        public float ray_length = 5.0f;
    }

    [Serializable]
    public class TaskDef
    {
        public string revision = "r1";
        public string level = "B";
        public float goal_radius = 0.5f;
        public int max_decisions = 250;
        public float goal_reward = 1f;
        public float time_cost_total = 0.5f;
        public float collision_cost = 0f;
        public float shaping_scale = 0f;
        public float shaping_gamma = 0.99f;
        public float goal_distance_min = 1.5f;
        public float goal_distance_max = 7f;
        public float spawn_margin = 0.6f;
        public string obstacle_mode = "random";
        public float wall_half_length_min = 1f;
        public float wall_half_length_max = 2f;
        public float wall_half_thickness = 0.1f;
    }

    public struct Box
    {
        public double cx, cy, hx, hy, angle;
        public Box(double cx, double cy, double hx, double hy, double angle)
        { this.cx = cx; this.cy = cy; this.hx = hx; this.hy = hy; this.angle = angle; }

        public (double x, double y) ToWorld(double lx, double ly)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return (cx + c * lx - s * ly, cy + s * lx + c * ly);
        }

        public bool Contains(double x, double y, double margin)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle), dx = x - cx, dy = y - cy;
            double lx = c * dx + s * dy, ly = -s * dx + c * dy;
            return Math.Abs(lx) <= hx + margin && Math.Abs(ly) <= hy + margin;
        }
    }

    public class Scenario
    {
        public double sx, sy, sheading, gx, gy;
        public double halfSize = 5.0;
        public List<Box> obstacles = new List<Box>();

        public bool IsFree(double x, double y, double margin)
        {
            double h = halfSize - margin;
            if (x < -h || x > h || y < -h || y > h) return false;
            foreach (var b in obstacles) if (b.Contains(x, y, margin)) return false;
            return true;
        }

        // Segmentos [x0,y0,x1,y1]: 4 del perimetro y 4 por obstaculo (mismo orden que labcore).
        public List<double[]> Segments()
        {
            double h = halfSize;
            var segs = new List<double[]> {
                new[] { -h, -h, h, -h }, new[] { h, -h, h, h },
                new[] { h, h, -h, h }, new[] { -h, h, -h, -h } };
            foreach (var b in obstacles)
            {
                var c = new[] { b.ToWorld(-b.hx, -b.hy), b.ToWorld(b.hx, -b.hy),
                                b.ToWorld(b.hx, b.hy), b.ToWorld(-b.hx, b.hy) };
                for (int i = 0; i < 4; i++)
                    segs.Add(new[] { c[i].x, c[i].y, c[(i + 1) % 4].x, c[(i + 1) % 4].y });
            }
            return segs;
        }

        static double U(Random r, double a, double b) => a + (b - a) * r.NextDouble();

        public static Scenario Sample(TaskDef t, Random rng, double halfSize = 5.0)
        {
            double m = t.spawn_margin, h = halfSize;
            for (int attempt = 0; attempt < 1000; attempt++)
            {
                var sc = new Scenario { halfSize = h };
                double sx = U(rng, -h + m, h - m), sy = U(rng, -h + m, h - m);
                if (!sc.IsFree(sx, sy, m)) continue;
                double ang = U(rng, -Math.PI, Math.PI);
                double dist = U(rng, t.goal_distance_min, t.goal_distance_max);
                double gx = sx + dist * Math.Cos(ang), gy = sy + dist * Math.Sin(ang);
                if (!sc.IsFree(gx, gy, m)) continue;
                if (t.obstacle_mode == "blocking")
                {
                    double f = U(rng, 0.35, 0.65);
                    double mx = sx + f * (gx - sx), my = sy + f * (gy - sy);
                    double hl = U(rng, t.wall_half_length_min, t.wall_half_length_max);
                    double off = U(rng, -0.6, 0.6) * hl;
                    double px = -Math.Sin(ang), py = Math.Cos(ang);
                    sc.obstacles.Add(new Box(mx + off * px, my + off * py, t.wall_half_thickness, hl, ang));
                    if (!(sc.IsFree(sx, sy, m) && sc.IsFree(gx, gy, m))) continue;
                }
                sc.sx = sx; sc.sy = sy; sc.gx = gx; sc.gy = gy;
                sc.sheading = U(rng, -Math.PI, Math.PI);
                return sc;
            }
            throw new Exception("No se pudo generar un escenario valido");
        }
    }

    public struct StepInfo
    {
        public float reward, timeCost, goalReward, collisionCost, shaping;
        public bool contact, terminated, truncated;
    }

    /// Una copia del entorno: SimulationWorld + TaskDefinition + observaciones.
    public class LabEnv
    {
        public readonly AgentProfile p;
        public readonly TaskDef task;
        public Scenario sc;
        public double x, y, heading, forwardSpeed, turnRate;
        public bool contact, reached;
        public int steps, collisionSteps;
        public double episodeReturn;
        double[][] segs;
        double diag, prevPotential;
        readonly double[] rayRel;

        public LabEnv(AgentProfile p, TaskDef task)
        {
            this.p = p; this.task = task;
            rayRel = new double[p.ray_count];
            for (int i = 0; i < p.ray_count; i++)
                rayRel[i] = -p.ray_fov / 2.0 + p.ray_fov * i / (p.ray_count - 1);
        }

        public float[] Reset(Scenario s)
        {
            sc = s;
            var list = s.Segments();
            segs = list.ToArray();
            x = s.sx; y = s.sy; heading = s.sheading;
            forwardSpeed = turnRate = 0; contact = false; reached = false;
            steps = 0; collisionSteps = 0; episodeReturn = 0;
            diag = 2 * Math.Sqrt(2) * s.halfSize;
            prevPotential = Potential();
            return Observe();
        }

        public double GoalDistance() => Math.Sqrt((sc.gx - x) * (sc.gx - x) + (sc.gy - y) * (sc.gy - y));
        double Potential() => -task.shaping_scale * GoalDistance() / diag;
        static double Wrap(double a) { a = (a + Math.PI) % (2 * Math.PI); if (a < 0) a += 2 * Math.PI; return a - Math.PI; }

        public StepInfo Step(int move, int turn)
        {
            forwardSpeed = move == 1 ? p.max_forward_speed : move == 2 ? -p.max_backward_speed : 0.0;
            turnRate = turn == 1 ? p.max_turn_rate : turn == 2 ? -p.max_turn_rate : 0.0;
            int contactSteps = 0;
            double dh = turnRate * p.physics_dt, stepLen = forwardSpeed * p.physics_dt;
            for (int k = 0; k < p.decision_period; k++)
            {
                heading = Wrap(heading + dh);
                x += stepLen * Math.Cos(heading);
                y += stepLen * Math.Sin(heading);
                if (Resolve()) contactSteps++;
            }
            contact = contactSteps > 0;
            steps++;
            var info = new StepInfo { contact = contact };
            info.timeCost = -task.time_cost_total / task.max_decisions;
            float reward = info.timeCost;
            if (contact) { collisionSteps++; info.collisionCost = -task.collision_cost; reward += info.collisionCost; }
            info.terminated = GoalDistance() <= task.goal_radius;
            info.truncated = !info.terminated && steps >= task.max_decisions;
            if (info.terminated) { info.goalReward = task.goal_reward; reward += task.goal_reward; reached = true; }
            if (task.shaping_scale != 0)
            {
                double phiNext = info.terminated ? 0.0 : Potential();
                info.shaping = (float)(task.shaping_gamma * phiNext - prevPotential);
                reward += info.shaping;
                prevPotential = phiNext;
            }
            info.reward = reward;
            episodeReturn += reward;
            return info;
        }

        bool Resolve()
        {
            double r = p.radius;
            bool hit = false;
            for (int it = 0; it < 3; it++)
            {
                double bestD = r, bcx = 0, bcy = 0; bool found = false;
                foreach (var s in segs)
                {
                    double ax = s[0], ay = s[1], abx = s[2] - s[0], aby = s[3] - s[1];
                    double t = ((x - ax) * abx + (y - ay) * aby) * (1.0 / (abx * abx + aby * aby));
                    t = t < 0 ? 0 : (t > 1 ? 1 : t);
                    double cx = ax + abx * t, cy = ay + aby * t;
                    double d = Hypot(x - cx, y - cy);
                    if (d < bestD) { bestD = d; bcx = cx; bcy = cy; found = true; }
                }
                if (!found) break;
                hit = true;
                if (bestD > 1e-9) { x = bcx + (x - bcx) / bestD * r; y = bcy + (y - bcy) / bestD * r; }
                else { x = bcx + r; y = bcy; }
            }
            return hit;
        }

        // Equivalente a math.hypot de Python (escalado para evitar perdida de precision).
        static double Hypot(double a, double b)
        {
            a = Math.Abs(a); b = Math.Abs(b);
            double m = Math.Max(a, b);
            if (m == 0) return 0;
            double n = Math.Min(a, b) / m;
            return m * Math.Sqrt(1 + n * n);
        }

        public double[] Rays()
        {
            var res = new double[p.ray_count];
            for (int i = 0; i < p.ray_count; i++)
            {
                double a = heading + rayRel[i], dx = Math.Cos(a), dy = Math.Sin(a), best = p.ray_length;
                foreach (var s in segs)
                {
                    double sx = s[2] - s[0], sy = s[3] - s[1], qx = s[0] - x, qy = s[1] - y;
                    double den = dx * sy - dy * sx;
                    if (Math.Abs(den) <= 1e-12) continue;
                    double t = (qx * sy - qy * sx) / den, u = (qx * dy - qy * dx) / den;
                    if (t >= 0 && u >= 0 && u <= 1 && t < best) best = t;
                }
                res[i] = best;
            }
            return res;
        }

        public float[] Observe()
        {
            double dx = sc.gx - x, dy = sc.gy - y, rel = Math.Atan2(dy, dx) - heading;
            var o = new List<double> {
                Math.Cos(rel), Math.Sin(rel), Math.Min(Math.Sqrt(dx * dx + dy * dy) / diag, 1.0),
                forwardSpeed / p.max_forward_speed, turnRate / p.max_turn_rate,
                contact ? 1.0 : 0.0, 1.0 - (double)steps / task.max_decisions };
            foreach (var r in Rays()) o.Add(r / p.ray_length);
            var f = new float[o.Count];
            for (int i = 0; i < f.Length; i++) f[i] = (float)Math.Max(-1.0, Math.Min(1.0, o[i]));
            return f;
        }
    }
}
