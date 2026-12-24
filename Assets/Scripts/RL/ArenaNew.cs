// Modos nuevos de la arena: tanques (balas que rebotan, estilo Wii Play), boxeo (golpes, vida, KO),
// escondite (vision con cono y linea de vision) y apocalipsis (zombis y puerta de salida).
// Todos comparten obstaculos rectangulares, 8 rayos y 30 observaciones.
using System;
using System.Collections.Generic;

namespace LaboratorioIA.RL
{
    public class Shot { public double x, y, vx, vy, life; public int owner, bounces; }

    public partial class ArenaEnv
    {
        public const int ObsNew = 30;
        public bool IsActionMode => cfg.mode == ArenaMode.Tanques || cfg.mode == ArenaMode.Boxeo;
        public readonly List<Shot> shots = new List<Shot>();
        public const double PunchReach = 0.45, PunchAngle = 0.6, SeeRange = 7.0, SeeHalfAngle = 1.05;

        public int BoxCount => cfg.boxes == null ? 0 : cfg.boxes.Length / 4;
        public void Box(int k, out double x, out double y, out double hx, out double hy)
        { x = cfg.boxes[4 * k]; y = cfg.boxes[4 * k + 1]; hx = cfg.boxes[4 * k + 2]; hy = cfg.boxes[4 * k + 3]; }

        bool InsideBox(double x, double y, double margin)
        {
            for (int k = 0; k < BoxCount; k++)
            {
                Box(k, out var bx, out var by, out var hx, out var hy);
                if (Math.Abs(x - bx) < hx + margin && Math.Abs(y - by) < hy + margin) return true;
            }
            return false;
        }

        /// Punto libre (sin obstaculos ni cuerpos cerca), opcionalmente lejos de (fx, fy) y dentro de un rango de x.
        public (double, double) FreePoint(double minDistFrom = 0, double fx = 0, double fy = 0, double xMin = -1e9, double xMax = 1e9)
        {
            for (int k = 0; k < 200; k++)
            {
                double x = U(Math.Max(-cfg.halfX + 0.6, xMin), Math.Min(cfg.halfX - 0.6, xMax)), y = U(-cfg.halfY + 0.6, cfg.halfY - 0.6);
                if (InsideBox(x, y, 0.55)) continue;
                if (minDistFrom > 0 && (x - fx) * (x - fx) + (y - fy) * (y - fy) < minDistFrom * minDistFrom) continue;
                bool ok = true;
                foreach (var b in bodies) if (b.alive && (b.x - x) * (b.x - x) + (b.y - y) * (b.y - y) < 0.8) { ok = false; break; }
                if (ok) return (x, y);
            }
            return (U(-1, 1), U(-1, 1));
        }

        // ------------------------------------------------------------------ inicio de partida
        void ResetNew()
        {
            shots.Clear();
            int n = bodies.Count;
            switch (cfg.mode)
            {
                case ArenaMode.Tanques:
                {
                    // cada equipo empieza en su mitad, mirando mas o menos hacia el centro
                    foreach (var b in bodies)
                    {
                        bool left = b.team == 0;
                        var p = FreePoint(0, 0, 0, left ? -cfg.halfX : cfg.halfX * 0.35, left ? -cfg.halfX * 0.35 : cfg.halfX);
                        b.x = p.Item1; b.y = p.Item2; b.heading = Math.Atan2(-b.y * 0.3, -b.x) + U(-0.5, 0.5);
                    }
                    break;
                }
                case ArenaMode.Boxeo:
                    for (int i = 0; i < n; i++)
                    {
                        var b = bodies[i];
                        double side = i == 0 ? -1 : 1;
                        b.x = side * U(1.1, 1.6); b.y = U(-0.9, 0.9);
                        b.heading = (side < 0 ? 0 : Math.PI) + U(-0.5, 0.5);
                    }
                    break;
                case ArenaMode.Escondite:
                {
                    // el buscador (equipo 1) empieza en una esquina; quien se esconde, en cualquier sitio libre lejos de el
                    foreach (var b in bodies) b.x = b.y = 99;
                    foreach (var b in bodies) if (b.team == 1)
                    {
                        double sx = rng.NextDouble() < 0.5 ? -1 : 1, sy = rng.NextDouble() < 0.5 ? -1 : 1;
                        b.x = sx * (cfg.halfX - 0.8); b.y = sy * (cfg.halfY - 0.8); b.heading = Math.Atan2(-b.y, -b.x);
                    }
                    var seeker = bodies.Find(b => b.team == 1);
                    foreach (var b in bodies) if (b.team == 0)
                    {
                        var p = FreePoint(3.0, seeker?.x ?? 0, seeker?.y ?? 0);
                        b.x = p.Item1; b.y = p.Item2; b.heading = U(-Math.PI, Math.PI);
                    }
                    break;
                }
                case ArenaMode.Apocalipsis:
                {
                    foreach (var b in bodies) b.x = b.y = 99;
                    var j = bodies[0];
                    var pj = FreePoint(0, 0, 0, -cfg.halfX, -cfg.halfX + 1.6);
                    j.x = pj.Item1; j.y = pj.Item2; j.heading = Math.Atan2(cfg.exitY - j.y, cfg.exitX - j.x) + U(-0.6, 0.6);
                    for (int i = 1; i < n; i++)
                    {
                        var p = FreePoint(3.0, j.x, j.y, -cfg.halfX + 2.2, cfg.halfX);
                        bodies[i].x = p.Item1; bodies[i].y = p.Item2; bodies[i].heading = U(-Math.PI, Math.PI);
                    }
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ obstaculos (las colisiones estan en ArenaShapes.cs)
        /// Distancia del rayo hasta la primera pared u obstaculo (maximo maxL).
        public double Ray(double x, double y, double ang, double maxL)
        {
            double dx = Math.Cos(ang), dy = Math.Sin(ang), best = maxL;
            // paredes del campo
            if (dx > 1e-9) best = Math.Min(best, (cfg.halfX - x) / dx); else if (dx < -1e-9) best = Math.Min(best, (-cfg.halfX - x) / dx);
            if (dy > 1e-9) best = Math.Min(best, (cfg.halfY - y) / dy); else if (dy < -1e-9) best = Math.Min(best, (-cfg.halfY - y) / dy);
            for (int k = 0; k < BoxCount; k++)
            {
                Box(k, out var bx, out var by, out var hx, out var hy);
                double t = RayBox(x, y, dx, dy, bx - hx, by - hy, bx + hx, by + hy);
                if (t >= 0 && t < best) best = t;
            }
            return Math.Max(0, best);
        }

        static double RayBox(double ox, double oy, double dx, double dy, double x0, double y0, double x1, double y1)
        {
            double tmin = -1e9, tmax = 1e9;
            if (Math.Abs(dx) < 1e-12) { if (ox < x0 || ox > x1) return -1; }
            else { double a = (x0 - ox) / dx, b = (x1 - ox) / dx; tmin = Math.Max(tmin, Math.Min(a, b)); tmax = Math.Min(tmax, Math.Max(a, b)); }
            if (Math.Abs(dy) < 1e-12) { if (oy < y0 || oy > y1) return -1; }
            else { double a = (y0 - oy) / dy, b = (y1 - oy) / dy; tmin = Math.Max(tmin, Math.Min(a, b)); tmax = Math.Min(tmax, Math.Max(a, b)); }
            if (tmax < Math.Max(0, tmin)) return -1;
            return tmin >= 0 ? tmin : -1;   // si el origen esta dentro, no cuenta
        }

        /// Linea de vision libre de obstaculos entre dos puntos.
        public bool Los(double x0, double y0, double x1, double y1)
        {
            double dx = x1 - x0, dy = y1 - y0, L = Math.Sqrt(dx * dx + dy * dy);
            if (L < 1e-6) return true;
            dx /= L; dy /= L;
            for (int k = 0; k < BoxCount; k++)
            {
                Box(k, out var bx, out var by, out var hx, out var hy);
                double t = RayBox(x0, y0, dx, dy, bx - hx, by - hy, bx + hx, by + hy);
                if (t >= 0 && t < L) return false;
            }
            return true;
        }

        /// El buscador ve al otro: dentro del alcance, del cono de vision y sin obstaculos en medio.
        public bool Sees(Body s, Body t)
        {
            if (time < cfg.prepTime || !s.alive || !t.alive) return false;
            double dx = t.x - s.x, dy = t.y - s.y, d = Math.Sqrt(dx * dx + dy * dy);
            if (d > SeeRange) return false;
            double err = Math.Abs(Wrap(Math.Atan2(dy, dx) - s.heading));
            if (err > SeeHalfAngle && d > 0.9) return false;   // muy cerca lo nota aunque no mire
            return Los(s.x, s.y, t.x, t.y);
        }

        // ------------------------------------------------------------------ reglas
        int ActiveShots(int owner) { int c = 0; foreach (var s in shots) if (s.owner == owner) c++; return c; }

        void RulesNew()
        {
            foreach (var b in bodies) { b.hitFlash = Math.Max(0, b.hitFlash - Dt); b.actionFlash = Math.Max(0, b.actionFlash - Dt); b.cooldown = Math.Max(0, b.cooldown - Dt); }
            switch (cfg.mode)
            {
                case ArenaMode.Tanques: TankRules(); break;
                case ArenaMode.Boxeo: BoxingRules(); break;
                case ArenaMode.Escondite: HideRules(); break;
                case ArenaMode.Apocalipsis: ZombieRules(); break;
            }
        }

        void TankRules()
        {
            // disparos
            foreach (var b in bodies)
            {
                if (!b.alive || !b.action || b.cooldown > 0 || ActiveShots(b.index) >= b.kind.maxBullets) continue;
                double c = Math.Cos(b.heading), s = Math.Sin(b.heading), m = b.kind.ofs + b.kind.hl + 0.1;   // sale por la boca del canon
                if (InsideBox(b.x + c * m, b.y + s * m, 0.02)) continue;   // canon pegado a un muro: no sale
                shots.Add(new Shot { x = b.x + c * m, y = b.y + s * m, vx = c * b.kind.bulletSpeed, vy = s * b.kind.bulletSpeed, owner = b.index, bounces = b.kind.bounces });
                b.cooldown = b.kind.cooldown; b.actionFlash = 0.25; b.shotsFired++;
            }
            // movimiento y rebotes de las balas
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var sh = shots[i];
                sh.life += Dt;
                double nx = sh.x + sh.vx * Dt, ny = sh.y + sh.vy * Dt;
                bool hitX = Math.Abs(nx) > cfg.halfX - 0.05, hitY = Math.Abs(ny) > cfg.halfY - 0.05;
                for (int k = 0; k < BoxCount && !hitX && !hitY; k++)
                {
                    Box(k, out var bx, out var by, out var hx, out var hy);
                    if (Math.Abs(nx - bx) < hx + 0.05 && Math.Abs(ny - by) < hy + 0.05)
                    {
                        // de que lado ha entrado
                        bool wasInX = Math.Abs(sh.x - bx) < hx + 0.05, wasInY = Math.Abs(sh.y - by) < hy + 0.05;
                        if (!wasInX) hitX = true; else if (!wasInY) hitY = true; else { hitX = hitY = true; }
                    }
                }
                if (hitX || hitY)
                {
                    if (sh.bounces <= 0) { shots.RemoveAt(i); continue; }
                    sh.bounces--;
                    if (hitX) sh.vx = -sh.vx;
                    if (hitY) sh.vy = -sh.vy;
                    continue;
                }
                sh.x = nx; sh.y = ny;
                if (sh.life > 8) shots.RemoveAt(i);
            }
            // bala contra bala
            for (int i = shots.Count - 1; i >= 0; i--)
                for (int j = i - 1; j >= 0; j--)
                {
                    if (i >= shots.Count) break;
                    double dx = shots[i].x - shots[j].x, dy = shots[i].y - shots[j].y;
                    if (dx * dx + dy * dy < 0.18 * 0.18) { shots.RemoveAt(i); shots.RemoveAt(j); events.Add($"{time:F2}s dos balas chocan"); break; }
                }
            // bala contra tanque (tambien la propia tras rebotar: como en el juego original)
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var sh = shots[i];
                foreach (var b in bodies)
                {
                    if (!b.alive) continue;
                    if (b.index == sh.owner && sh.life < 0.25) continue;
                    if (PointHits(b, sh.x, sh.y, 0.05))
                    {
                        b.alive = false; b.hitFlash = 1; b.outTime = time;
                        events.Add(b.index == sh.owner ? $"{time:F2}s {b.kind.nombre} se da con su propia bala" : $"{time:F2}s {bodies[sh.owner].kind.nombre} alcanza a {b.kind.nombre}");
                        if (bodies[sh.owner].team != b.team) bodies[sh.owner].points++;
                        shots.RemoveAt(i);
                        break;
                    }
                }
            }
            CheckLastTeam("queda el último tanque");
        }

        void CheckLastTeam(string why)
        {
            if (done) return;
            var teams = new HashSet<int>(); foreach (var b in bodies) if (b.alive) teams.Add(b.team);
            if (teams.Count > 1) return;
            int win = -1; foreach (var t in teams) win = t;
            foreach (var b in bodies)
            {
                if (win >= 0 && b.team == win) Term(b.index, 1f + SpeedBonus());
                else if (win >= 0) Term(b.index, -1f);
                else Term(b.index, cfg.drawReward);
            }
            Finish(win, win >= 0 ? $"{bodies.Find(b => b.team == win).kind.nombre} gana: {why}" : "Empate: no queda nadie");
        }

        void BoxingRules()
        {
            foreach (var b in bodies)
            {
                if (!b.alive || !b.action || b.cooldown > 0 || b.kind.punch <= 0) continue;
                b.cooldown = 0.45; b.actionFlash = 0.22;
                var t = Nearest(b, true);
                if (t == null) continue;
                double dx = t.x - b.x, dy = t.y - b.y, d = Math.Sqrt(dx * dx + dy * dy);
                double err = Math.Abs(Wrap(Math.Atan2(dy, dx) - b.heading));
                if (Gap(b, t) > PunchReach || err > PunchAngle) continue;   // golpe al aire
                // por la espalda o el costado duele mas (el rival no lo ve venir)
                double facing = Math.Cos(Wrap(Math.Atan2(-dy, -dx) - t.heading));
                double dmg = b.kind.punch * (facing < 0.3 ? 1.5 : 1.0);
                t.hp -= dmg; t.hitFlash = 0.3;
                double nx = dx / Math.Max(1e-6, d), ny = dy / Math.Max(1e-6, d), imp = 1.6 / t.Mass;
                t.vx += nx * imp; t.vy += ny * imp;
                rewards[b.index] += (float)(dmg / 100.0); rewards[t.index] -= (float)(dmg / 100.0);
                events.Add($"{time:F2}s {b.kind.nombre} golpea a {t.kind.nombre} ({dmg:F0}){(facing < 0.3 ? " por la espalda" : "")}");
                if (t.hp <= 0 && !done)
                {
                    t.hp = 0;
                    Term(b.index, 1f + SpeedBonus()); Term(t.index, -1f);
                    t.alive = false; t.outTime = time;
                    Finish(b.team, $"{b.kind.nombre} gana por KO");
                }
            }
        }

        void HideRules()
        {
            var seekers = bodies.FindAll(b => b.team == 1); var hiders = bodies.FindAll(b => b.team == 0);
            foreach (var h in hiders)
            {
                h.seen = false;
                foreach (var s in seekers) if (Sees(s, h)) { h.seen = true; break; }
                // recompensa por paso: +escondido / -visto (suma total como mucho 0,5 por partida)
                float r = (float)((h.seen ? -1 : 1) * 0.5 * Dt / cfg.timeLimit);
                if (time >= cfg.prepTime) { rewards[h.index] += r; foreach (var s in seekers) rewards[s.index] -= r / seekers.Count; }
                foreach (var s in seekers)
                {
                    if (time >= cfg.prepTime && h.alive && Gap(s, h) < 0.06)
                    {
                        h.alive = false; h.outTime = time;
                        events.Add($"{time:F2}s {s.kind.nombre} encuentra a {h.kind.nombre}");
                    }
                }
            }
            if (!done && hiders.TrueForAll(h => !h.alive))
            {
                foreach (var h in hiders) Term(h.index, -1f);
                foreach (var s in seekers) Term(s.index, 1f + SpeedBonus());
                Finish(1, $"{seekers[0].kind.nombre} encuentra a todos");
            }
        }

        void ZombieRules()
        {
            var j = bodies[0];
            if (!j.alive) return;
            for (int i = 1; i < bodies.Count; i++)
            {
                var z = bodies[i];
                if (Gap(z, j) < 0.05)
                {
                    j.alive = false; j.outTime = time; j.hitFlash = 1;
                    Term(0, -1f);
                    Finish(1, $"Un zombi atrapa a {j.kind.nombre}");
                    return;
                }
            }
            double ex = j.x - cfg.exitX, ey = j.y - cfg.exitY;
            if (ex * ex + ey * ey < cfg.exitR * cfg.exitR)
            {
                Term(0, 1f + SpeedBonus()); j.points = 1;
                Finish(0, $"{j.kind.nombre} escapa por la puerta");
            }
        }

        bool EndByTimeNew()
        {
            switch (cfg.mode)
            {
                case ArenaMode.Tanques:
                    done = true; winnerTeam = -1; endReason = "Empate: se acabó el tiempo";
                    foreach (var b in bodies) if (b.alive) Term(b.index, cfg.drawReward);
                    break;
                case ArenaMode.Boxeo:
                {
                    // a los puntos: gana quien conserve mas vida
                    var a = bodies[0]; var c = bodies.Count > 1 ? bodies[1] : null;
                    if (c == null || Math.Abs(a.hp - c.hp) < 1e-6) { done = true; winnerTeam = -1; endReason = "Empate a los puntos"; foreach (var b in bodies) Term(b.index, cfg.drawReward); }
                    else
                    {
                        var w = a.hp > c.hp ? a : c; var l = w == a ? c : a;
                        Term(w.index, 0.5f); Term(l.index, -0.5f);
                        done = true; winnerTeam = w.team; endReason = $"{w.kind.nombre} gana a los puntos ({w.hp:F0} a {l.hp:F0})";
                    }
                    break;
                }
                case ArenaMode.Escondite:
                {
                    // si queda alguien escondido al final, ganan los que se esconden
                    bool any = bodies.Exists(b => b.team == 0 && b.alive);
                    foreach (var b in bodies) Term(b.index, (b.team == 0) == any ? 1f : -1f);
                    done = true; winnerTeam = any ? 0 : 1; endReason = any ? "Nadie lo ha encontrado: gana quien se esconde" : "Encontrados";
                    break;
                }
                case ArenaMode.Apocalipsis:
                    done = true; winnerTeam = -1; endReason = "Se acabó el tiempo sin escapar";
                    Term(0, cfg.drawReward);
                    break;
                default: return false;
            }
            events.Add($"{time:F2}s FIN: {endReason}");
            return true;
        }

        // ------------------------------------------------------------------ premio parcial
        /// Cuanto vale, como mucho, haberse quedado cerca del objetivo sin conseguirlo (se suma a la derrota).
        /// Siempre por debajo de ganar: perder cerca o aguantando mucho es mejor que perder pronto, pero nunca
        /// tan bueno como ganar.
        public static float PartialCredit = 0.5f;
        readonly double[] bestProgress, progressRef;
        public double BestProgress(int i) => bestProgress[i];

        void StartProgress()
        {
            for (int i = 0; i < bodies.Count; i++) { bestProgress[i] = 0; progressRef[i] = Math.Max(1e-3, Remaining(i)); }
        }

        void TrackProgress()
        {
            for (int i = 0; i < bodies.Count; i++) bestProgress[i] = Math.Max(bestProgress[i], Math.Min(1, Math.Max(0, Progress(i))));
        }

        bool SurviveGoal(int i) => cfg.timeoutIsSuccess || ObjectiveOf(i) == "sobrevivir" || ObjectiveOf(i) == "no_perder";
        double Survived(int i) { var b = bodies[i]; return (b.alive || b.outTime < 0 ? time : b.outTime) / Math.Max(1e-3, cfg.timeLimit); }

        /// Distancia que le falta para llegar al objetivo (solo en los mapas de "llegar a"); <0 si no aplica.
        double Remaining(int i)
        {
            var b = bodies[i];
            switch (cfg.mode)
            {
                case ArenaMode.Apocalipsis: return i == 0 ? GeoDistance(b.x, b.y) : -1;
                case ArenaMode.Futbol:
                {
                    double gx = b.team == 0 ? cfg.halfX : -cfg.halfX;
                    return Math.Sqrt((ball.x - gx) * (ball.x - gx) + ball.y * ball.y);
                }
                case ArenaMode.Carrera: return cfg.raceLength / 2 - b.y;
            }
            return -1;
        }

        /// Avance hacia el objetivo de 0 a 1: llegar = lo cerca que se ha quedado; sobrevivir = el tiempo aguantado;
        /// ganar un combate = el dano hecho (boxeo) o lo que ha aguantado.
        double Progress(int i)
        {
            if (SurviveGoal(i)) return Survived(i);
            double rem = Remaining(i);
            if (rem >= 0) return 1 - rem / progressRef[i];
            if (cfg.mode == ArenaMode.Boxeo)
            {
                var e = Nearest(bodies[i], true);
                double dmg = e == null ? 0 : 1 - Math.Max(0, e.hp) / 100.0;
                return 0.7 * dmg + 0.3 * Survived(i);
            }
            if (cfg.mode == ArenaMode.Tanques || cfg.mode == ArenaMode.Sumo || cfg.mode == ArenaMode.SumoGrupal) return 0.5 * Survived(i);
            return 0;
        }

        // ------------------------------------------------------------------ ayuda declarada
        double PotentialNew(int i)
        {
            var b = bodies[i];
            switch (cfg.mode)
            {
                case ArenaMode.Tanques:
                {
                    // apuntar al rival cuando hay linea de vision
                    var e = Nearest(b, true); if (e == null || !b.alive) return 0;
                    if (!Los(b.x, b.y, e.x, e.y)) return 0;
                    double err = Wrap(Math.Atan2(e.y - b.y, e.x - b.x) - b.heading);
                    return cfg.shapingWeight * 0.5 * (1 + Math.Cos(err));
                }
                case ArenaMode.Boxeo:
                {
                    // acercarse al rival y mirarlo
                    var e = Nearest(b, true); if (e == null) return 0;
                    double d = Math.Sqrt((e.x - b.x) * (e.x - b.x) + (e.y - b.y) * (e.y - b.y));
                    double err = Wrap(Math.Atan2(e.y - b.y, e.x - b.x) - b.heading);
                    return cfg.shapingWeight * (0.5 * (1 + Math.Cos(err)) - d / (2 * cfg.halfX));
                }
                case ArenaMode.Escondite:
                {
                    // quedar fuera de la linea de vision del buscador
                    var s = Nearest(b, true); if (s == null || b.team != 0) return 0;
                    return cfg.shapingWeight * (Los(s.x, s.y, b.x, b.y) ? 0 : 1);
                }
                case ArenaMode.Apocalipsis:
                    if (i != 0) return 0;
                    return -cfg.shapingWeight * GeoDistance(b.x, b.y) / Math.Max(1, GeoMax);
            }
            return 0;
        }

        // ------------------------------------------------------------------ mapa de distancias hasta la salida
        double[,] geo; double geoMax; const double GeoCell = 0.2;
        static readonly Dictionary<ArenaConfig, (double[,] g, double max)> GeoCache = new Dictionary<ArenaConfig, (double[,], double)>();
        double GeoMax { get { EnsureGeo(); return geoMax; } }

        void EnsureGeo()
        {
            if (geo != null) return;
            lock (GeoCache)
            {
                if (GeoCache.TryGetValue(cfg, out var c)) { geo = c.g; geoMax = c.max; return; }
                int nx = (int)Math.Ceiling(2 * cfg.halfX / GeoCell), ny = (int)Math.Ceiling(2 * cfg.halfY / GeoCell);
                var g = new double[nx, ny];
                for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++) g[x, y] = double.MaxValue;
                bool Free(int x, int y)
                {
                    double wx = -cfg.halfX + (x + 0.5) * GeoCell, wy = -cfg.halfY + (y + 0.5) * GeoCell;
                    return Math.Abs(wx) < cfg.halfX - 0.3 && Math.Abs(wy) < cfg.halfY - 0.3 && !InsideBox(wx, wy, 0.32);
                }
                int sx = Math.Max(0, Math.Min(nx - 1, (int)((cfg.exitX + cfg.halfX) / GeoCell))), sy = Math.Max(0, Math.Min(ny - 1, (int)((cfg.exitY + cfg.halfY) / GeoCell)));
                var pq = new SortedSet<(double d, int x, int y)>();
                g[sx, sy] = 0; pq.Add((0, sx, sy));
                int[] ddx = { 1, -1, 0, 0, 1, 1, -1, -1 }, ddy = { 0, 0, 1, -1, 1, -1, 1, -1 };
                while (pq.Count > 0)
                {
                    var cur = pq.Min; pq.Remove(cur);
                    if (cur.d > g[cur.x, cur.y]) continue;
                    for (int k = 0; k < 8; k++)
                    {
                        int x = cur.x + ddx[k], y = cur.y + ddy[k];
                        if (x < 0 || y < 0 || x >= nx || y >= ny || !Free(x, y)) continue;
                        double nd = cur.d + (k < 4 ? GeoCell : GeoCell * 1.41421356);
                        if (nd < g[x, y]) { g[x, y] = nd; pq.Add((nd, x, y)); }
                    }
                }
                double mx = 0; foreach (var v in g) if (v < double.MaxValue) mx = Math.Max(mx, v);
                GeoCache[cfg] = (g, mx); geo = g; geoMax = mx;
            }
        }

        public double GeoDistance(double wx, double wy)
        {
            EnsureGeo();
            int nx = geo.GetLength(0), ny = geo.GetLength(1);
            int x = Math.Max(0, Math.Min(nx - 1, (int)((wx + cfg.halfX) / GeoCell))), y = Math.Max(0, Math.Min(ny - 1, (int)((wy + cfg.halfY) / GeoCell)));
            double best = geo[x, y];
            if (best == double.MaxValue)   // celda bloqueada (pegado a un obstaculo): la vecina libre mas cercana
                for (int r = 1; r < 4 && best == double.MaxValue; r++)
                    for (int ix = -r; ix <= r; ix++) for (int iy = -r; iy <= r; iy++)
                    {
                        int a = x + ix, c = y + iy;
                        if (a >= 0 && c >= 0 && a < nx && c < ny && geo[a, c] < best) best = geo[a, c] + r * GeoCell;
                    }
            return best == double.MaxValue ? geoMax : best;
        }

        /// Direccion (mundo) en la que mas baja la distancia a la salida.
        public (double, double) GeoDirection(double wx, double wy)
        {
            double best = GeoDistance(wx, wy), bx = 0, by = 0;
            for (int k = 0; k < 16; k++)
            {
                double a = k * Math.PI / 8, x = wx + Math.Cos(a) * 0.4, y = wy + Math.Sin(a) * 0.4;
                double d = GeoDistance(x, y);
                if (d < best) { best = d; bx = Math.Cos(a); by = Math.Sin(a); }
            }
            return (bx, by);
        }

        // ------------------------------------------------------------------ observaciones (30)
        static readonly double[] RayAngles = { -Math.PI / 2, -Math.PI / 4, -Math.PI / 8, 0, Math.PI / 8, Math.PI / 4, Math.PI / 2, Math.PI };

        void ObserveNew(Body b, float[] o)
        {
            double L = 2 * Math.Max(cfg.halfX, cfg.halfY), lx, ly;
            ToLocal(b, b.vx, b.vy, out lx, out ly);
            double ms = Math.Max(0.3, b.kind.maxSpeed);
            o[0] = (float)(lx / ms); o[1] = (float)(ly / ms); o[2] = (float)(b.w / Math.Max(0.5, b.kind.turnRate));
            for (int k = 0; k < 8; k++) o[7 + k] = (float)(Ray(b.x, b.y, b.heading + RayAngles[k], L) / L);
            o[15] = 1f - (float)(steps / (double)MaxSteps); o[16] = b.contact ? 1 : 0;
            void Target(double tx, double ty, double tvx, double tvy)
            {
                ToLocal(b, tx - b.x, ty - b.y, out lx, out ly); o[3] = (float)(lx / L * 2); o[4] = (float)(ly / L * 2);
                ToLocal(b, tvx - b.vx, tvy - b.vy, out lx, out ly); o[5] = (float)(lx / 3); o[6] = (float)(ly / 3);
            }
            switch (cfg.mode)
            {
                case ArenaMode.Tanques:
                {
                    var e = Nearest(b, true);
                    if (e != null)
                    {
                        Target(e.x, e.y, e.vx, e.vy);
                        o[17] = Los(b.x, b.y, e.x, e.y) ? 1 : 0;
                        double rh = e.heading - b.heading; o[26] = (float)Math.Cos(rh); o[27] = (float)Math.Sin(rh);
                        o[28] = (float)Math.Cos(Wrap(Math.Atan2(b.y - e.y, b.x - e.x) - e.heading));
                        o[29] = (float)(Wrap(Math.Atan2(e.y - b.y, e.x - b.x) - b.heading) / Math.PI);
                    }
                    o[18] = b.cooldown <= 0 && ActiveShots(b.index) < b.kind.maxBullets ? 1 : 0;
                    o[19] = 1f - ActiveShots(b.index) / (float)Math.Max(1, b.kind.maxBullets);
                    // las dos balas mas cercanas (cualquiera puede matar, tambien las propias)
                    var near = new List<(double d, Shot s)>();
                    foreach (var s in shots) near.Add(((s.x - b.x) * (s.x - b.x) + (s.y - b.y) * (s.y - b.y), s));
                    near.Sort((p, q) => p.d.CompareTo(q.d));
                    for (int k = 0; k < 2 && k < near.Count; k++)
                    {
                        var s = near[k].s;
                        ToLocal(b, s.x - b.x, s.y - b.y, out lx, out ly); o[20 + 3 * k] = (float)(lx / L * 2); o[21 + 3 * k] = (float)(ly / L * 2);
                        double d = Math.Sqrt(near[k].d) + 1e-6, sp = Math.Sqrt(s.vx * s.vx + s.vy * s.vy) + 1e-6;
                        o[22 + 3 * k] = (float)(-((s.x - b.x) * s.vx + (s.y - b.y) * s.vy) / (d * sp));   // 1 = viene directa
                    }
                    break;
                }
                case ArenaMode.Boxeo:
                {
                    var e = Nearest(b, true) ?? bodies.Find(x => x != b);
                    o[17] = (float)(b.hp / 100); o[19] = b.cooldown <= 0 ? 1 : 0; o[26] = b.hitFlash > 0 ? 1 : 0;
                    if (e != null)
                    {
                        Target(e.x, e.y, e.vx, e.vy);
                        o[18] = (float)(e.hp / 100); o[20] = e.cooldown <= 0 ? 1 : 0;
                        double rh = e.heading - b.heading; o[21] = (float)Math.Cos(rh); o[22] = (float)Math.Sin(rh);
                        double dx = e.x - b.x, dy = e.y - b.y, d = Math.Sqrt(dx * dx + dy * dy);
                        o[23] = Gap(b, e) <= PunchReach && Math.Abs(Wrap(Math.Atan2(dy, dx) - b.heading)) <= PunchAngle ? 1 : 0;
                        o[24] = (float)Math.Cos(Wrap(Math.Atan2(-dy, -dx) - e.heading));
                        o[25] = e.actionFlash > 0 ? 1 : 0;
                    }
                    break;
                }
                case ArenaMode.Escondite:
                {
                    var e = Nearest(b, true);
                    o[18] = (float)Math.Max(0, (cfg.prepTime - time) / Math.Max(0.1, cfg.prepTime));
                    if (e != null)
                    {
                        Target(e.x, e.y, e.vx, e.vy);
                        o[17] = b.team == 0 ? (b.seen ? 1 : 0) : (e.seen ? 1 : 0);
                        double rh = e.heading - b.heading; o[19] = (float)Math.Cos(rh); o[20] = (float)Math.Sin(rh);
                        o[21] = (float)Math.Cos(Wrap(Math.Atan2(b.y - e.y, b.x - e.x) - e.heading));
                        o[22] = Los(b.x, b.y, e.x, e.y) ? 1 : 0;
                        o[25] = (float)(Math.Sqrt((e.x - b.x) * (e.x - b.x) + (e.y - b.y) * (e.y - b.y)) / L);
                    }
                    // obstaculo mas cercano (donde esconderse)
                    double bd = 1e9; int bk = -1;
                    for (int k = 0; k < BoxCount; k++) { Box(k, out var bx, out var by, out _, out _); double d = (bx - b.x) * (bx - b.x) + (by - b.y) * (by - b.y); if (d < bd) { bd = d; bk = k; } }
                    if (bk >= 0) { Box(bk, out var bx, out var by, out _, out _); ToLocal(b, bx - b.x, by - b.y, out lx, out ly); o[23] = (float)(lx / L * 2); o[24] = (float)(ly / L * 2); }
                    break;
                }
                case ArenaMode.Apocalipsis:
                {
                    Target(cfg.exitX, cfg.exitY, 0, 0);
                    var zs = new List<(double d, Body z)>();
                    for (int i = 1; i < bodies.Count; i++) { var z = bodies[i]; zs.Add(((z.x - b.x) * (z.x - b.x) + (z.y - b.y) * (z.y - b.y), z)); }
                    zs.Sort((p, q) => p.d.CompareTo(q.d));
                    for (int k = 0; k < 3; k++)
                    {
                        if (k >= zs.Count) { o[17 + 2 * k] = 1; o[18 + 2 * k] = 0; continue; }
                        var z = zs[k].z;
                        ToLocal(b, z.x - b.x, z.y - b.y, out lx, out ly); o[17 + 2 * k] = (float)(lx / L * 2); o[18 + 2 * k] = (float)(ly / L * 2);
                        double d = Math.Sqrt(zs[k].d) + 1e-6;
                        o[23 + k] = (float)(((b.x - z.x) * (z.vx - b.vx) + (b.y - z.y) * (z.vy - b.vy)) / (d * 2));   // se acerca (+)
                    }
                    o[26] = (float)(GeoDistance(b.x, b.y) / Math.Max(1, GeoMax));
                    var (gx, gy) = GeoDirection(b.x, b.y); ToLocal(b, gx, gy, out lx, out ly); o[27] = (float)lx; o[28] = (float)ly;
                    o[29] = zs.Count > 0 ? (float)(Math.Sqrt(zs[0].d) / L) : 1;
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ fotogramas
        void CaptureNew(ref ArenaFrame f)
        {
            int n = bodies.Count;
            f.hp = new float[n]; f.fx = new byte[n];
            for (int i = 0; i < n; i++)
            {
                var b = bodies[i];
                f.hp[i] = (float)b.hp;
                f.fx[i] = (byte)((b.actionFlash > 0 ? 1 : 0) | (b.hitFlash > 0 ? 2 : 0) | (b.seen ? 4 : 0));
            }
            f.px = new float[shots.Count]; f.py = new float[shots.Count];
            for (int k = 0; k < shots.Count; k++) { f.px[k] = (float)shots[k].x; f.py[k] = (float)shots[k].y; }
        }
    }

    public static partial class ScriptedRivals
    {
        static int[] Steer(ArenaEnv env, Body b, double tx, double ty, bool forward = true, double tol = 0.15)
        {
            double err = Wrap(Math.Atan2(ty - b.y, tx - b.x) - b.heading);
            // evita chocar de frente con un obstaculo
            double front = env.Ray(b.x, b.y, b.heading, 3), left = env.Ray(b.x, b.y, b.heading + 0.6, 3), right = env.Ray(b.x, b.y, b.heading - 0.6, 3);
            if (front < 0.7) err = left > right ? 1 : -1;
            int turn = err > tol ? 1 : err < -tol ? 2 : 0;
            int move = forward ? (Math.Abs(err) < 1.2 ? 1 : 0) : 0;
            return new[] { move, turn };
        }

        static void NewWaypoint(ArenaEnv env, State st) { var p = env.FreePoint(); st.tx = p.Item1; st.ty = p.Item2; st.hasTarget = true; }

        /// Controladores de los modos nuevos (null si no es de estos).
        static int[] ActNew(string ctrl, ArenaEnv env, int i, State st, Body target, double dt)
        {
            var b = env.bodies[i];
            switch (ctrl)
            {
                // -------------------------------------------------- tanques
                case "tanque_marron":
                case "tanque_gris":
                case "tanque_verde":
                {
                    if (target == null) return new[] { 1, 0 };
                    bool los = env.Los(b.x, b.y, target.x, target.y);
                    if (st.timer > st.lockHeading) { st.lockHeading = st.timer + 0.8 + st.rng.NextDouble() * 1.2; st.phase = st.rng.Next(3); }
                    double aimNoise = ctrl == "tanque_marron" ? 0.12 : ctrl == "tanque_gris" ? 0.08 : 0.05;
                    double aim = Math.Atan2(target.y - b.y, target.x - b.x) + aimNoise * (st.phase - 1);
                    double err = Wrap(aim - b.heading);
                    int turn = err > 0.04 ? 1 : err < -0.04 ? 2 : 0;
                    if (los && Math.Abs(err) < 0.07 && b.cooldown <= 0) return new[] { 0, turn };   // dispara
                    if (b.kind.maxSpeed <= 0) return new[] { 1, turn };                           // el marron no se mueve
                    // esquiva balas que vienen derechas (el verde)
                    if (ctrl == "tanque_verde")
                        foreach (var s in env.shots)
                        {
                            double dx = b.x - s.x, dy = b.y - s.y, d = Math.Sqrt(dx * dx + dy * dy);
                            double sp = Math.Sqrt(s.vx * s.vx + s.vy * s.vy) + 1e-6;
                            if (d < 2.2 && (dx * s.vx + dy * s.vy) / (d * sp) > 0.85) { double perp = Math.Atan2(s.vy, s.vx) + Math.PI / 2; var g = Steer(env, b, b.x + Math.Cos(perp), b.y + Math.Sin(perp)); return new[] { 1, g[1] }; }
                        }
                    if (los)
                    {
                        // con vision: mantiene la distancia y apunta
                        double d = Math.Sqrt((target.x - b.x) * (target.x - b.x) + (target.y - b.y) * (target.y - b.y));
                        return new[] { d > 4 ? 1 : d < 2.2 ? 2 : 1, turn };
                    }
                    if (!st.hasTarget || (Math.Abs(st.tx - b.x) < 0.5 && Math.Abs(st.ty - b.y) < 0.5) || st.timer > st.lockHeading - 0.1 && st.rng.NextDouble() < 0.05) NewWaypoint(env, st);
                    return Steer(env, b, st.tx, st.ty);
                }
                // -------------------------------------------------- boxeo
                case "saco": return new[] { 1, 0 };   // no se mueve ni golpea (avanzar con velocidad 0)
                case "boxeador_perro":
                {
                    // rodea a Jimmy para golpearle de lado (duele 1,5 veces) y se aparta tras golpear
                    if (target == null) return new[] { 1, 0 };
                    double dx = target.x - b.x, dy = target.y - b.y, d = Math.Sqrt(dx * dx + dy * dy);
                    double err = Wrap(Math.Atan2(dy, dx) - b.heading);
                    int turn = err > 0.1 ? 1 : err < -0.1 ? 2 : 0;
                    bool inReach = env.Gap(b, target) <= ArenaEnv.PunchReach && Math.Abs(err) <= ArenaEnv.PunchAngle;
                    if (st.phase == 9) { if (st.timer > st.lockHeading) st.phase = 0; return new[] { 2, turn }; }
                    if (inReach && b.cooldown <= 0) { if (st.rng.NextDouble() < 0.5) { st.phase = 9; st.lockHeading = st.timer + 0.35; } return new[] { 0, turn }; }
                    // punto a un costado de Jimmy (segun hacia donde mira)
                    if (st.timer > st.lockHeading) { st.lockHeading = st.timer + 1.5; st.tx = st.rng.NextDouble() < 0.5 ? 1 : -1; }
                    double side = st.tx == 0 ? 1 : st.tx, sa = target.heading + side * Math.PI / 2;
                    double px = target.x + Math.Cos(sa) * 0.75, py = target.y + Math.Sin(sa) * 0.75;
                    double dp = Math.Sqrt((px - b.x) * (px - b.x) + (py - b.y) * (py - b.y));
                    if (dp > 0.25) return Steer(env, b, px, py, true, 0.12);
                    return new[] { 1, turn };
                }
                case "boxeador_cerdo":
                {
                    if (target == null) return new[] { 1, 0 };
                    double dx = target.x - b.x, dy = target.y - b.y, d = Math.Sqrt(dx * dx + dy * dy);
                    double err = Wrap(Math.Atan2(dy, dx) - b.heading);
                    int turn = err > 0.1 ? 1 : err < -0.1 ? 2 : 0;
                    bool inReach = env.Gap(b, target) <= ArenaEnv.PunchReach && Math.Abs(err) <= ArenaEnv.PunchAngle;
                    bool pig = true;
                    if (st.phase == 9) { if (st.timer > st.lockHeading) st.phase = 0; return new[] { 2, turn }; }   // retrocede un poco
                    if (inReach && b.cooldown <= 0 && st.rng.NextDouble() < (pig ? 0.5 : 0.8))
                    {
                        if (!pig && st.rng.NextDouble() < 0.3) { st.phase = 9; st.lockHeading = st.timer + 0.4; }
                        return new[] { 0, turn };
                    }
                    if (pig && d < 1.6 && st.rng.NextDouble() < 0.6) return new[] { 1, turn };   // espera y avanza despacio
                    return new[] { d > 0.9 ? 1 : (st.rng.NextDouble() < 0.5 ? 1 : 2), turn };
                }
                // -------------------------------------------------- escondite
                case "buscador":
                {
                    if (env.time < env.cfg.prepTime) return new[] { 0, 0 };   // cuenta con los ojos cerrados
                    if (target != null && env.Sees(b, target)) { st.tx = target.x; st.ty = target.y; st.hasTarget = true; st.phase = 1; return Steer(env, b, target.x, target.y, true, 0.08); }
                    if (st.phase == 1)
                    {
                        // va a donde lo vio por ultima vez
                        if (Math.Abs(st.tx - b.x) < 0.5 && Math.Abs(st.ty - b.y) < 0.5) { st.phase = 2; st.lockHeading = st.timer + 1.2; }
                        else return Steer(env, b, st.tx, st.ty);
                    }
                    if (st.phase == 2) { if (st.timer > st.lockHeading) st.phase = 0; return new[] { 0, 1 }; }   // mira alrededor
                    if (!st.hasTarget || (Math.Abs(st.tx - b.x) < 0.6 && Math.Abs(st.ty - b.y) < 0.6)) NewWaypoint(env, st);
                    return Steer(env, b, st.tx, st.ty);
                }
                // -------------------------------------------------- apocalipsis
                case "zombi":
                {
                    var j = env.bodies[0];
                    double dx = j.x - b.x, dy = j.y - b.y, d = Math.Sqrt(dx * dx + dy * dy);
                    if (j.alive && d < 3.5 && env.Los(b.x, b.y, j.x, j.y)) return Steer(env, b, j.x, j.y, true, 0.2);   // persigue
                    // deambula: cambia de rumbo cada poco y a veces se para
                    if (!st.hasTarget || st.timer > st.lockHeading) { NewWaypoint(env, st); st.lockHeading = st.timer + 1.5 + st.rng.NextDouble() * 2; }
                    var a = Steer(env, b, st.tx, st.ty);
                    if (st.rng.NextDouble() < 0.35) a[0] = 0;
                    return a;
                }
                // -------------------------------------------------- futbol
                case "portero":
                {
                    var ball = env.ball; if (ball == null) return new[] { 0, 0 };
                    double gx = b.team == 0 ? -env.cfg.halfX + 0.5 : env.cfg.halfX - 0.5;
                    // reacciona con retraso: sigue donde estaba el balon hace ~0,3 s (los tiros rapidos le enganan)
                    double ty = Math.Max(-env.cfg.goalHalfWidth, Math.Min(env.cfg.goalHalfWidth, ball.y - ball.vy * 0.3));
                    double db = Math.Sqrt((ball.x - b.x) * (ball.x - b.x) + (ball.y - b.y) * (ball.y - b.y));
                    if (db < 0.9) return Steer(env, b, ball.x, ball.y, true, 0.1);   // despeja
                    double dxg = gx - b.x, dyg = ty - b.y;
                    if (Math.Abs(dxg) + Math.Abs(dyg) < 0.15) { double e2 = Wrap(Math.Atan2(ball.y - b.y, ball.x - b.x) - b.heading); return new[] { 0, e2 > 0.15 ? 1 : e2 < -0.15 ? 2 : 0 }; }
                    return Steer(env, b, gx, ty, true, 0.12);
                }
                case "defensa":
                {
                    var ball = env.ball; if (ball == null) return new[] { 0, 0 };
                    double goalX = b.team == 0 ? env.cfg.halfX : -env.cfg.halfX;   // ataca hacia la porteria contraria
                    double ax = ball.x - goalX, ay = ball.y; double an = Math.Sqrt(ax * ax + ay * ay) + 1e-6;
                    double px = ball.x + ax / an * 0.55, py = ball.y + ay / an * 0.55;   // detras del balon
                    double dp = Math.Sqrt((px - b.x) * (px - b.x) + (py - b.y) * (py - b.y));
                    if (st.rng.NextDouble() < 0.1) return new[] { st.rng.Next(3), st.rng.Next(3) };
                    return dp > 0.35 ? Steer(env, b, px, py, true, 0.15) : Steer(env, b, ball.x, ball.y, true, 0.1);
                }
            }
            return null;
        }
    }
}
