// Mundo de simulacion de los minijuegos (sin Unity): personajes con fisica distinta,
// niveles editables, "Llegar a la meta" y "Luz roja, luz verde".
// Todo lo que el agente aprende sale de aqui: observaciones, acciones y recompensas reales.
using System;
using System.Collections.Generic;

namespace LaboratorioIA.RL
{
    public enum CharacterKind { Cubo, Rata, Persona, Coche }
    public enum GameMode { Meta, LuzRojaVerde, Lava }

    /// Fisica y sensores de cada personaje. Las acciones son siempre 2 ramas de 3 opciones,
    /// pero su efecto cambia: el coche acelera y gira segun su velocidad, el cubo tiene inercia...
    [Serializable]
    public class CharacterSpec
    {
        public CharacterKind kind;
        public string displayName, algorithmName, description;
        public float radius, maxSpeed, backSpeed, accel, brake, turnRate;
        public bool needsSpeedToTurn;  // coche: no gira parado
        public int rayCount = 7;
        public float rayFov = (float)Math.PI, rayLength = 5f;

        public static CharacterSpec Get(CharacterKind k)
        {
            switch (k)
            {
                case CharacterKind.Cubo:
                    return new CharacterSpec { kind = k, displayName = "Cubo", algorithmName = "PPO (red neuronal)",
                        description = "Se desliza con inercia: tarda en frenar. Aprende con PPO, como los agentes de ML-Agents.",
                        radius = 0.3f, maxSpeed = 2.4f, backSpeed = 1.0f, accel = 5f, brake = 12f, turnRate = 3.0f };
                case CharacterKind.Rata:
                    return new CharacterSpec { kind = k, displayName = "Rata", algorithmName = "Q-learning (tabla)",
                        description = "Rapida y agil, frena en seco. Aprende con una tabla Q sobre sensores simplificados.",
                        radius = 0.2f, maxSpeed = 2.0f, backSpeed = 1.0f, accel = 50f, brake = 50f, turnRate = (float)Math.PI };
                case CharacterKind.Persona:
                    return new CharacterSpec { kind = k, displayName = "Persona", algorithmName = "Método de entropía cruzada",
                        description = "Camina mas despacio. Aprende en grupo: cada ronda se quedan las mejores y se ajusta la distribución.",
                        radius = 0.25f, maxSpeed = 1.6f, backSpeed = 0.8f, accel = 9f, brake = 14f, turnRate = 2.6f };
                default:
                    return new CharacterSpec { kind = k, displayName = "Coche", algorithmName = "Algoritmo genético",
                        description = "Acelera y frena progresivamente y solo gira en marcha. Evoluciona una población de conductores.",
                        radius = 0.35f, maxSpeed = 3.2f, backSpeed = 1.0f, accel = 3.0f, brake = 11.0f, turnRate = 2.2f,
                        needsSpeedToTurn = true };
            }
        }
    }

    [Serializable] public class WallDef { public float x, y, hx, hy, angle; public string style = "muro"; }
    [Serializable] public class PropDef { public string kind; public float x, y, angle, scale = 1; }

    /// Nivel editable (se guarda en JSON).
    [Serializable]
    public class LevelDef
    {
        public string name = "Nivel";
        public GameMode mode = GameMode.Meta;
        public float halfX = 5, halfY = 5;
        public float startX = -3, startY = -3, startHeading = 0.785f;
        public float startJitter = 0.3f;     // pequena variacion del inicio en cada intento
        public float goalX = 3, goalY = 3, goalR = 0.6f;
        public float finishY = 8;            // luz roja: linea de meta
        public float timeLimit = 25f;        // segundos simulados por intento
        public float greenMin = 3f, greenMax = 5f, redMin = 2f, redMax = 3.5f, grace = 0.35f;
        /// Lava (modo Lava): nace en (lavaX, lavaY) a los lavaDelay s y avanza por los pasillos a lavaSpeed m/s.
        public float lavaX = 0, lavaY = -7, lavaSpeed = 1.2f, lavaDelay = 2f;
        public string scenario = "laboratorio";   // decorado (no afecta a la simulacion): laboratorio, plano, estudio, cesped
        /// Importancia de llegar rapido (0..1): escala el coste de tiempo. 0,5 = valor original (-0,5 por intento completo).
        public float speedImportance = 0.5f;
        public List<WallDef> walls = new List<WallDef>();
        public List<PropDef> props = new List<PropDef>();

        public LevelDef Clone() => UnityJson.Clone(this);
    }

    public struct Seg { public double ax, ay, bx, by; }

    public struct StepResult
    {
        public float reward, timeCost, progress, terminal, redPenalty;
        public bool done, success, eliminated, timeout, contact;
    }

    /// Una copia del entorno. Paso fijo 0,02 s; una decision cada 5 pasos (0,1 s).
    public partial class WorldEnv
    {
        public const int ObsSize = 16;
        public const double Dt = 0.02;
        public const int DecisionPeriod = 5;
        public const float Gamma = 0.99f;
        // Pesos de recompensa (declarados): progreso = 2 x fraccion del camino; meta +1; eliminado -0,5;
        // coste de tiempo total -0,5. Asi correr y caer (+) supera a quedarse quieto (-), y aprender a parar supera a ambos.
        public static float ProgressWeight = 2f, GoalReward = 1f, EliminationPenalty = 0.5f, TimeCostTotal = 0.5f;
        /// Premio parcial al fallar: cuanto mas cerca de la meta se haya quedado (lo mas cerca que llego), mas cobra.
        /// Como mucho la mitad de llegar, para que llegar siga siendo siempre lo mejor.
        public static float PartialCredit = 0.5f;
        // Luz roja: moverse cuesta en el acto (proporcional a la velocidad) para que la senal no llegue solo al morir.
        // Con 0,08 costaba menos que lo que se ganaba avanzando: el cubo aprendia "avanzar siempre" y no salia de ahi
        // (0 de 20 tras 1.500 intentos). Con 1,0 pararse en rojo compensa en el acto: 232-277 intentos, 20/20 (sesion 12).
        public static float RedMovePenalty = 1.0f;

        public readonly CharacterSpec spec;
        public LevelDef level;
        public double x, y, heading, v, w;
        public bool contact, eliminated, success, done;
        public int steps, maxSteps;
        public double episodeReturn;
        public bool lightRed; public double lightTimer, lightPhaseEnd;
        public double simTime;   // segundos simulados del intento (la lava avanza con ellos)
        readonly Random rng;
        Seg[] segs;
        double prevPotential, diag, startDistance = 1;
        public double bestProgress;   // fraccion del camino mas cercana a la meta alcanzada en el intento (0..1)
        readonly double[] rayRel;
        public readonly List<float[]> trail = new List<float[]>(); // x, y, heading por decision

        public WorldEnv(CharacterSpec spec, LevelDef level, int seed)
        {
            this.spec = spec; rng = new Random(seed);
            rayRel = new double[spec.rayCount];
            for (int i = 0; i < spec.rayCount; i++) rayRel[i] = -spec.rayFov / 2.0 + spec.rayFov * i / (spec.rayCount - 1);
            SetLevel(level);
        }

        public void SetLevel(LevelDef l)
        {
            level = l;
            var list = new List<Seg>();
            double hx = l.halfX, hy = l.halfY;
            list.Add(new Seg { ax = -hx, ay = -hy, bx = hx, by = -hy }); list.Add(new Seg { ax = hx, ay = -hy, bx = hx, by = hy });
            list.Add(new Seg { ax = hx, ay = hy, bx = -hx, by = hy }); list.Add(new Seg { ax = -hx, ay = hy, bx = -hx, by = -hy });
            foreach (var wd in l.walls)
            {
                double c = Math.Cos(wd.angle), s = Math.Sin(wd.angle);
                var pts = new (double, double)[4];
                int k = 0;
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    double lx = sx * wd.hx, ly = sy * wd.hy;
                    pts[k++] = (wd.x + c * lx - s * ly, wd.y + s * lx + c * ly);
                }
                for (int i = 0; i < 4; i++)
                    list.Add(new Seg { ax = pts[i].Item1, ay = pts[i].Item2, bx = pts[(i + 1) % 4].Item1, by = pts[(i + 1) % 4].Item2 });
            }
            segs = list.ToArray();
            diag = 2 * Math.Sqrt(hx * hx + hy * hy);
            maxSteps = Math.Max(10, (int)Math.Round(l.timeLimit / (Dt * DecisionPeriod)));
        }

        public float[] Reset()
        {
            var l = level;
            x = l.startX + (rng.NextDouble() * 2 - 1) * l.startJitter;
            y = l.startY + (rng.NextDouble() * 2 - 1) * l.startJitter;
            heading = l.startHeading + (rng.NextDouble() * 2 - 1) * 0.3;
            v = w = 0; contact = eliminated = success = done = false;
            steps = 0; episodeReturn = 0;
            lightRed = false; lightTimer = 0; simTime = 0;
            lightPhaseEnd = U(l.greenMin, l.greenMax);
            startDistance = Math.Max(0.5, TargetDistance());
            prevPotential = Potential();
            bestProgress = 0;
            trail.Clear();
            trail.Add(new[] { (float)x, (float)y, (float)heading });
            return Observe();
        }

        double U(double a, double b) => a + (b - a) * rng.NextDouble();

        public double TargetX => level.mode != GameMode.LuzRojaVerde ? level.goalX : x;
        public double TargetY => level.mode != GameMode.LuzRojaVerde ? level.goalY : level.finishY;
        public double TargetDistance()
        {
            if (level.mode == GameMode.LuzRojaVerde) return Math.Max(0, level.finishY - y);
            if (level.mode == GameMode.Lava) return ExitDistance(x, y);   // por los pasillos, no en linea recta
            double dx = level.goalX - x, dy = level.goalY - y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
        double Potential() => -ProgressWeight * TargetDistance() / startDistance;

        public StepResult Step(int move, int turn)
        {
            var r = new StepResult();
            if (done) { r.done = true; return r; }
            var sp = spec;
            double targetV = move == 1 ? sp.maxSpeed : move == 2 ? -sp.backSpeed : 0.0;
            double turnCmd = turn == 1 ? 1 : turn == 2 ? -1 : 0;
            int contactSteps = 0;
            double redMotion = 0;
            for (int k = 0; k < DecisionPeriod; k++)
            {
                // velocidad lineal con aceleracion/frenada limitadas (inercia segun personaje)
                double rate = Math.Abs(targetV) > Math.Abs(v) && Math.Sign(targetV) == Math.Sign(v) || v == 0 ? sp.accel : sp.brake;
                double dv = targetV - v, maxDv = rate * Dt;
                v += Math.Max(-maxDv, Math.Min(maxDv, dv));
                // giro: el coche necesita velocidad para girar
                double factor = sp.needsSpeedToTurn ? Math.Min(1.0, Math.Abs(v) / (0.5 * sp.maxSpeed)) * Math.Sign(v == 0 ? 1 : v) : 1.0;
                w = turnCmd * sp.turnRate * factor;
                heading = Wrap(heading + w * Dt);
                x += v * Dt * Math.Cos(heading);
                y += v * Dt * Math.Sin(heading);
                if (Resolve()) { contactSteps++; v *= 0.6; }
                // semaforo
                if (level.mode == GameMode.LuzRojaVerde)
                {
                    lightTimer += Dt;
                    if (lightTimer >= lightPhaseEnd)
                    {
                        lightRed = !lightRed; lightTimer = 0;
                        lightPhaseEnd = lightRed ? U(level.redMin, level.redMax) : U(level.greenMin, level.greenMax);
                    }
                    if (lightRed && lightTimer > level.grace * 0.5) redMotion += Math.Abs(v) / sp.maxSpeed / DecisionPeriod;
                    if (lightRed && lightTimer > level.grace && Math.Abs(v) > 0.08) eliminated = true;
                }
                simTime += Dt;
                if (level.mode == GameMode.Lava)
                {
                    // al llegar a la salida ya esta a salvo; si no, la lava que le alcanza termina el intento
                    if ((x - level.goalX) * (x - level.goalX) + (y - level.goalY) * (y - level.goalY) <= level.goalR * level.goalR) break;
                    if (LavaCovers(x, y, simTime)) eliminated = true;
                }
                if (eliminated) break;
            }
            contact = contactSteps > 0;
            steps++;
            r.contact = contact;
            r.timeCost = -TimeCostTotal * (level.speedImportance / 0.5f) / maxSteps;   // 0,5 = valor original
            float reward = r.timeCost;
            r.redPenalty = -(float)(RedMovePenalty * redMotion);
            reward += r.redPenalty;
            success = level.mode == GameMode.LuzRojaVerde ? y >= level.finishY
                    : Math.Sqrt((x - level.goalX) * (x - level.goalX) + (y - level.goalY) * (y - level.goalY)) <= level.goalR;
            if (success) { r.terminal = GoalReward; reward += GoalReward; }
            else if (eliminated) { r.terminal = -EliminationPenalty; reward -= EliminationPenalty; }
            // Solo al llegar se cobra el camino restante; al ser eliminado NO (antes regalaba ese progreso).
            double phi = success ? 0.0 : Potential();
            // Shaping basado en potencial (declarado) con factor 1: la suma de un intento es exactamente
            // "fraccion del camino recorrida". Con factor < 1 quedarse quieto lejos daba recompensa positiva.
            r.progress = (float)(phi - prevPotential);
            reward += r.progress;
            prevPotential = phi;
            r.success = success; r.eliminated = eliminated;
            r.timeout = !success && !eliminated && steps >= maxSteps;
            bestProgress = Math.Max(bestProgress, Math.Min(1, Math.Max(0, 1 - TargetDistance() / startDistance)));
            if (!success && (eliminated || r.timeout))
            {
                // aunque no llegue, se premia lo cerca que se quedo: asi distingue "casi" de "nada"
                float partial = PartialCredit * (float)bestProgress;
                r.terminal += partial; reward += partial;
            }
            r.done = done = success || eliminated || r.timeout;
            r.reward = reward;
            episodeReturn += reward;
            trail.Add(new[] { (float)x, (float)y, (float)heading });
            return r;
        }

        static double Wrap(double a) { a = (a + Math.PI) % (2 * Math.PI); if (a < 0) a += 2 * Math.PI; return a - Math.PI; }

        bool Resolve()
        {
            double r = spec.radius; bool hit = false;
            for (int it = 0; it < 3; it++)
            {
                double bestD = r, bcx = 0, bcy = 0; bool found = false;
                foreach (var s in segs)
                {
                    double abx = s.bx - s.ax, aby = s.by - s.ay;
                    double t = ((x - s.ax) * abx + (y - s.ay) * aby) / (abx * abx + aby * aby);
                    t = t < 0 ? 0 : (t > 1 ? 1 : t);
                    double cx = s.ax + abx * t, cy = s.ay + aby * t;
                    double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d < bestD) { bestD = d; bcx = cx; bcy = cy; found = true; }
                }
                if (!found) break;
                hit = true;
                if (bestD > 1e-9) { x = bcx + (x - bcx) / bestD * r; y = bcy + (y - bcy) / bestD * r; }
                else { x = bcx + r; y = bcy; }
            }
            return hit;
        }

        public double[] Rays()
        {
            var res = new double[spec.rayCount];
            for (int i = 0; i < spec.rayCount; i++)
            {
                double a = heading + rayRel[i], dx = Math.Cos(a), dy = Math.Sin(a), best = spec.rayLength;
                foreach (var s in segs)
                {
                    double sx = s.bx - s.ax, sy = s.by - s.ay, qx = s.ax - x, qy = s.ay - y;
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
            var o = new float[ObsSize];
            double dx = TargetX - x, dy = TargetY - y, rel = Math.Atan2(dy, dx) - heading;
            o[0] = (float)Math.Cos(rel); o[1] = (float)Math.Sin(rel);
            o[2] = (float)Math.Min(TargetDistance() / diag, 1.0);
            o[3] = (float)(v / spec.maxSpeed);
            o[4] = (float)(w / spec.turnRate);
            o[5] = contact ? 1f : 0f;
            o[6] = 1f - (float)steps / maxSteps;
            var rays = Rays();
            for (int i = 0; i < 7; i++) o[7 + i] = (float)(rays[Math.Min(i, rays.Length - 1)] / spec.rayLength);
            o[14] = level.mode == GameMode.LuzRojaVerde && lightRed ? 1f : 0f;
            o[15] = level.mode == GameMode.LuzRojaVerde ? (float)Math.Min(lightTimer / 3.0, 1.0) : 0f;
            // lava: en vez del semaforo, en que punto del mapa esta (x, y de -1 a 1)
            if (level.mode == GameMode.Lava) { o[14] = (float)(x / level.halfX); o[15] = (float)(y / level.halfY); }
            for (int i = 0; i < ObsSize; i++) o[i] = Math.Max(-1f, Math.Min(1f, o[i]));
            return o;
        }

        public static readonly string[] ObsNames = {
            "dirección objetivo (cos)", "dirección objetivo (sin)", "distancia objetivo", "velocidad", "giro", "contacto",
            "tiempo restante", "rayo 1", "rayo 2", "rayo 3", "rayo 4", "rayo 5", "rayo 6", "rayo 7", "luz roja", "tiempo de la luz" };
    }

    /// Clonado profundo sin depender de UnityEngine (JSON propio minimo no necesario: copia por reflexion simple).
    public static class UnityJson
    {
        public static LevelDef Clone(LevelDef l)
        {
            var c = (LevelDef)l.MemberwiseCloneLevel();
            return c;
        }
        static object MemberwiseCloneLevel(this LevelDef l)
        {
            var c = new LevelDef
            {
                name = l.name, mode = l.mode, halfX = l.halfX, halfY = l.halfY, startX = l.startX, startY = l.startY,
                startHeading = l.startHeading, startJitter = l.startJitter, goalX = l.goalX, goalY = l.goalY, goalR = l.goalR,
                finishY = l.finishY, timeLimit = l.timeLimit, greenMin = l.greenMin, greenMax = l.greenMax,
                redMin = l.redMin, redMax = l.redMax, grace = l.grace, scenario = l.scenario, speedImportance = l.speedImportance,
                lavaX = l.lavaX, lavaY = l.lavaY, lavaSpeed = l.lavaSpeed, lavaDelay = l.lavaDelay,
            };
            foreach (var w in l.walls) c.walls.Add(new WallDef { x = w.x, y = w.y, hx = w.hx, hy = w.hy, angle = w.angle, style = w.style });
            foreach (var p in l.props) c.props.Add(new PropDef { kind = p.kind, x = p.x, y = p.y, angle = p.angle, scale = p.scale });
            return c;
        }
    }
}
