// Arena multiagente: fisica 2D con masas y empujones, balon, y reglas de varios minijuegos
// (sumo 1 contra 1, sumo todos contra todos, futbol, pilla-pilla, quesos, carrera).
// Los rivales pueden ser cerebros que aprenden o controladores programados (declarados como tales).
using System;
using System.Collections.Generic;

namespace LaboratorioIA.RL
{
    public enum ArenaMode { Sumo, SumoGrupal, Futbol, Pilla, Quesos, Carrera, Tanques, Boxeo, Escondite, Apocalipsis }

    /// Cuerpo fisico de un participante.
    [Serializable]
    public class ArenaKind
    {
        public string id, nombre;
        public float radius, mass, maxSpeed, backSpeed, accel, turnRate;
        // tanques: velocidad de bala, balas a la vez, rebotes, recarga (s); boxeo: dano por golpe
        public float bulletSpeed = 4f, cooldown = 0.5f, punch = 10f; public int maxBullets = 3, bounces = 1;
        // huella del modelo (rectangulo): medio ancho, medio largo y desplazamiento del centro hacia delante (m)
        public float hw, hl, ofs;

        public static readonly Dictionary<string, ArenaKind> All = new Dictionary<string, ArenaKind>
        {
            // Jimmy: cubo de ~0,65 m de lado; colisionador circular de 0,36 m (aproximacion declarada)
            ["cubo"] = new ArenaKind { hw = 0.325f, hl = 0.325f, id = "cubo", nombre = "Jimmy", radius = 0.36f, mass = 1.0f, maxSpeed = 2.2f, backSpeed = 1.0f, accel = 6.5f, turnRate = 3.4f },
            // rival 1 (el mas facil): algo mas ligero y lento que Jimmy, pero gira mejor
            ["perro"] = new ArenaKind { hw = 0.2f, hl = 0.445f, ofs = 0.105f, id = "perro", nombre = "Perro", radius = 0.34f, mass = 0.85f, maxSpeed = 2.0f, backSpeed = 0.9f, accel = 6.0f, turnRate = 3.8f, punch = 7f },
            ["cerdo"] = new ArenaKind { hw = 0.36f, hl = 0.55f, ofs = 0.09f, id = "cerdo", nombre = "Cerdo", radius = 0.46f, mass = 2.2f, maxSpeed = 1.9f, backSpeed = 0.8f, accel = 4.6f, turnRate = 2.2f, punch = 14f },
            ["ganso"] = new ArenaKind { hw = 0.22f, hl = 0.445f, ofs = 0.025f, id = "ganso", nombre = "Ganso", radius = 0.28f, mass = 0.9f, maxSpeed = 2.9f, backSpeed = 1.2f, accel = 11f, turnRate = 5.5f },
            ["rata"] = new ArenaKind { hw = 0.14f, hl = 0.32f, id = "rata", nombre = "Rata", radius = 0.22f, mass = 0.5f, maxSpeed = 2.4f, backSpeed = 1.0f, accel = 12f, turnRate = 4.5f },
            ["persona"] = new ArenaKind { hw = 0.3f, hl = 0.17f, id = "persona", nombre = "Persona", radius = 0.3f, mass = 1.2f, maxSpeed = 2.0f, backSpeed = 0.9f, accel = 7f, turnRate = 3.2f },
            ["coche"] = new ArenaKind { hw = 0.3f, hl = 0.48f, id = "coche", nombre = "Coche", radius = 0.38f, mass = 1.6f, maxSpeed = 3.0f, backSpeed = 1.0f, accel = 4f, turnRate = 2.4f },
            // tanques (estilo Wii Play): el canon mira hacia donde mira el tanque (simplificacion declarada)
            ["tanque_jimmy"] = new ArenaKind { hw = 0.395f, hl = 0.45f, ofs = 0.05f, id = "tanque_jimmy", nombre = "Jimmy", radius = 0.4f, mass = 3f, maxSpeed = 1.5f, backSpeed = 1.0f, accel = 5f, turnRate = 2.6f, bulletSpeed = 4.2f, maxBullets = 3, bounces = 1, cooldown = 0.45f },
            ["tanque_marron"] = new ArenaKind { hw = 0.395f, hl = 0.45f, ofs = 0.05f, id = "tanque_marron", nombre = "Tanque marrón", radius = 0.4f, mass = 3f, maxSpeed = 0f, backSpeed = 0f, accel = 5f, turnRate = 1.4f, bulletSpeed = 3.0f, maxBullets = 1, bounces = 1, cooldown = 1.6f },
            ["tanque_gris"] = new ArenaKind { hw = 0.395f, hl = 0.45f, ofs = 0.05f, id = "tanque_gris", nombre = "Tanque gris", radius = 0.4f, mass = 3f, maxSpeed = 0.9f, backSpeed = 0.6f, accel = 4f, turnRate = 1.8f, bulletSpeed = 3.4f, maxBullets = 2, bounces = 1, cooldown = 1.2f },
            ["tanque_verde"] = new ArenaKind { hw = 0.395f, hl = 0.45f, ofs = 0.05f, id = "tanque_verde", nombre = "Tanque verde", radius = 0.4f, mass = 3f, maxSpeed = 0.7f, backSpeed = 0.5f, accel = 4f, turnRate = 2.0f, bulletSpeed = 6.0f, maxBullets = 1, bounces = 0, cooldown = 1.4f },
            // boxeo
            ["saco"] = new ArenaKind { hw = 0.3f, hl = 0.3f, id = "saco", nombre = "Saco de boxeo", radius = 0.32f, mass = 6f, maxSpeed = 0f, backSpeed = 0f, accel = 1f, turnRate = 0f, punch = 0f },
            // zombis del apocalipsis: lentos, pero muchos
            ["zombi"] = new ArenaKind { hw = 0.26f, hl = 0.36f, ofs = 0.2f, id = "zombi", nombre = "Zombi", radius = 0.3f, mass = 1.1f, maxSpeed = 1.0f, backSpeed = 0.5f, accel = 4f, turnRate = 2.4f, punch = 0f },
        };
    }

    public class Body
    {
        public int index, team;
        public ArenaKind kind;
        public double x, y, vx, vy, heading, w;
        public bool isBall, alive = true, outOfRing;
        public double outTime = -1;
        public int points;
        public int shotsFired;                                   // tanques: balas disparadas en la partida (estadisticas)
        public bool contact;
        public double hp = 100, cooldown, hitFlash, actionFlash;   // vida (boxeo), recarga, efectos para la vista
        public bool action;                                      // pulso "accion" (disparar / golpear) en este paso
        public bool seen;                                        // escondite: el buscador lo ve
        public double Radius => isBall ? 0.18 : kind.radius;
        public double Mass => isBall ? 0.35 : kind.mass;
    }

    /// Configuracion de una partida (plantilla).
    [Serializable]
    public class ArenaConfig
    {
        public ArenaMode mode = ArenaMode.Sumo;
        public string title = "Sumo";
        public float ringRadius = 3.0f;          // sumo
        public float halfX = 6f, halfY = 4f;     // campos rectangulares
        public float goalHalfWidth = 1.2f;       // futbol
        public float timeLimit = 15f;
        public float speedImportance = 0.3f;     // recompensa extra por ganar antes (0 = no importa la rapidez)
        public float drawReward = -0.2f;         // empate (tiempo agotado o salida simultanea)
        public bool shaping = false;             // ayuda declarada (potencial) ademas del resultado
        public float shapingWeight = 0.3f;       // fuerza de la ayuda (sumo: diferencia de distancias al centro)
        public string[] helpAgainst;             // si no es null, la ayuda solo se aplica en partidas contra estos rivales
        public string[] kinds = { "cubo", "perro" };
        public int[] teams = { 0, 1 };
        public string[] controllers = { "cerebro", "perro" };   // "cerebro", "cerebro2" o un controlador programado
        public float startJitter = 0.3f;
        public int cheeses = 3;
        public float raceLength = 18f;
        // Curriculo: si se indica, el rival (agente 1) se sortea en cada partida entre estos tipos.
        // El primero es el rival "actual" y sale la mitad de las veces.
        public string[] rivalPool;
        public float rivalPoolCurrent = 0.5f;      // probabilidad de jugar contra el rival actual (el primero del pool)
        public string[] rivalPoolKinds;            // tipo (modelo y fisica) de cada entrada de rivalPool; null = el mismo id
        // obstaculos rectangulares (x, y, medio ancho, medio alto) en grupos de 4 (tanques, escondite, apocalipsis)
        public float[] boxes;
        public float exitX, exitY, exitR = 0.7f;    // apocalipsis: puerta de salida
        public float prepTime = 3f;                 // escondite: el buscador cuenta con los ojos cerrados
        public bool firstGoalWins;                  // futbol por etapas: el primer gol decide la partida
        /// Objetivo de cada cerebro: "ganar" (agotar el tiempo = derrota), "sobrevivir" (seguir en pie al final = exito)
        /// o "no_perder" (ganar o empatar). Decide que cuenta como exito y la recompensa final (+1 / -1).
        public string objective = "ganar", objective2 = "ganar";
        // Objetivo del MAPA: que hay que conseguir y cuanto vale cada final (se aplica a los cerebros).
        public string objectiveText = "Gana la partida";
        public float rewardWin = 1f;          // victoria
        public float rewardLoss = -1f;        // derrota grande (te eliminan, te marcan, te pillan...)
        public float rewardTimeout = -0.5f;   // derrota media: se acaba el tiempo sin conseguirlo
        public float rewardTimeoutWin = 1f;   // ganar cuando se acaba el tiempo (a los puntos, por ejemplo)
        public float rewardTimeoutLoss = -1f; // perder cuando se acaba el tiempo (a los puntos)
        public bool timeoutIsSuccess;         // sobrevivir hasta el final ES el objetivo (escondite)
    }

    [Serializable] public struct ArenaFrame { public float t; public float[] xs, ys, hs, vs; public bool[] outs; public float bx, by; public int[] pts;
        public float[] hp, px, py; public byte[] fx; }   // vida, proyectiles (x, y) y efectos (1 disparo/golpe, 2 impacto, 4 visto)

    public partial class ArenaEnv
    {
        public const double Dt = 0.02;
        public const int DecisionPeriod = 5;
        public readonly ArenaConfig cfg;
        public readonly List<Body> bodies = new List<Body>();
        public Body ball;
        public readonly List<(double x, double y)> cheeses = new List<(double, double)>();
        public double time;
        public bool done;
        public int winnerTeam = -2;   // -2 en juego, -1 empate, >=0 equipo ganador
        public string endReason = "";
        public readonly float[] rewards;
        public readonly double[] returns;
        readonly double[] prevPotential;
        readonly Random rng;
        public bool record;
        public readonly List<ArenaFrame> frames = new List<ArenaFrame>();
        public readonly List<string> events = new List<string>();
        public int ObsSize => ObsSizeFor(cfg.mode);
        public int AgentCount => bodies.Count;

        public static int ObsSizeFor(ArenaMode m) => m switch
        {
            // todas las arenas usan 30 entradas (las que necesitan menos rellenan con ceros): asi un cerebro guardado
            // (por ejemplo el de Jimmy) puede usarse en cualquier mapa de arena
            _ => ObsNew
        };

        public ArenaEnv(ArenaConfig cfg, int seed)
        {
            this.cfg = cfg; this.seed = seed; rng = new Random(seed);
            for (int i = 0; i < cfg.kinds.Length; i++)
                bodies.Add(new Body { index = i, team = cfg.teams[i], kind = ArenaKind.All[cfg.kinds[i]] });
            rewards = new float[bodies.Count]; returns = new double[bodies.Count]; prevPotential = new double[bodies.Count]; terminalGiven = new float[bodies.Count];
            bestProgress = new double[bodies.Count]; progressRef = new double[bodies.Count];
            if (cfg.mode == ArenaMode.Futbol) ball = new Body { index = -1, isBall = true, kind = ArenaKind.All["rata"] };
        }

        double U(double a, double b) => a + (b - a) * rng.NextDouble();
        int MaxSteps => (int)Math.Round(cfg.timeLimit / (Dt * DecisionPeriod));
        public int steps;

        // ------------------------------------------------------------------ reinicio
        public string rivalNow;
        /// Semilla de los controladores programados de esta partida (cada partida, ruido distinto pero reproducible).
        public int rivalSeed;
        public readonly int seed;
        public string ControllerOf(int a) => a == 1 && rivalNow != null ? rivalNow : cfg.controllers[a];

        public void Reset()
        {
            time = 0; steps = 0; done = false; winnerTeam = -2; endReason = ""; endedByTime = false;
            if (cfg.rivalPool != null && cfg.rivalPool.Length > 0 && bodies.Count > 1)
            {
                int k = cfg.rivalPool.Length == 1 || rng.NextDouble() < cfg.rivalPoolCurrent ? 0 : 1 + rng.Next(cfg.rivalPool.Length - 1);
                rivalNow = cfg.rivalPool[k];
                bodies[1].kind = ArenaKind.All[cfg.rivalPoolKinds != null && cfg.rivalPoolKinds[k] != null ? cfg.rivalPoolKinds[k] : rivalNow];
            }
            else rivalNow = null;
            rivalSeed = rng.Next();
            frames.Clear(); events.Clear();
            Array.Clear(returns, 0, returns.Length);
            Array.Clear(terminalGiven, 0, terminalGiven.Length); objectiveApplied = false;
            foreach (var b in bodies) { b.vx = b.vy = b.w = 0; b.alive = true; b.outOfRing = false; b.outTime = -1; b.points = 0; b.shotsFired = 0; b.contact = false; b.hp = 100; b.cooldown = 0; b.hitFlash = b.actionFlash = 0; b.action = false; b.seen = false; }
            double rot = U(-Math.PI, Math.PI), j = cfg.startJitter;
            int n = bodies.Count;
            switch (cfg.mode)
            {
                case ArenaMode.Sumo:
                case ArenaMode.SumoGrupal:
                    for (int i = 0; i < n; i++)
                    {
                        double a = rot + 2 * Math.PI * i / n, r = n == 2 ? 1.0 : 1.5;
                        var b = bodies[i];
                        b.x = r * Math.Cos(a) + U(-j, j); b.y = r * Math.Sin(a) + U(-j, j);
                        b.heading = Math.Atan2(-b.y, -b.x) + U(-0.4, 0.4);   // mirando al centro
                    }
                    break;
                case ArenaMode.Futbol:
                    PlaceFootball();
                    break;
                case ArenaMode.Pilla:
                case ArenaMode.Quesos:
                    for (int i = 0; i < n; i++)
                    {
                        var b = bodies[i];
                        b.x = (i % 2 == 0 ? -1 : 1) * cfg.halfX * 0.6 + U(-j, j); b.y = U(-cfg.halfY * 0.5, cfg.halfY * 0.5);
                        b.heading = U(-Math.PI, Math.PI);
                    }
                    cheeses.Clear();
                    if (cfg.mode == ArenaMode.Quesos) for (int k = 0; k < cfg.cheeses; k++) cheeses.Add(RandomFreePoint());
                    break;
                case ArenaMode.Carrera:
                    for (int i = 0; i < n; i++)
                    {
                        var b = bodies[i];
                        b.x = -cfg.halfX * 0.8 + (i - (n - 1) / 2.0) * 1.2; b.y = -cfg.raceLength / 2 + U(-j, j) * 0.3;
                        b.heading = Math.PI / 2 + U(-0.2, 0.2);
                        b.x = (i - (n - 1) / 2.0) * 1.3;
                    }
                    break;
                default:
                    ResetNew();
                    break;
            }
            for (int i = 0; i < n; i++) prevPotential[i] = Potential(i);
            StartProgress();
            if (record) Snapshot();
        }

        void PlaceFootball()
        {
            int n = bodies.Count;
            for (int i = 0; i < n; i++)
            {
                var b = bodies[i];
                int side = b.team == 0 ? -1 : 1;
                int k = 0; for (int q = 0; q < i; q++) if (bodies[q].team == b.team) k++;
                b.x = side * cfg.halfX * 0.45 + U(-0.3, 0.3); b.y = (k - 0.5 * (CountTeam(b.team) - 1)) * 1.6 + U(-0.3, 0.3);
                b.heading = side < 0 ? 0 : Math.PI; b.heading += U(-0.3, 0.3);
                b.vx = b.vy = 0;
            }
            ball.x = 0; ball.y = U(-0.5, 0.5); ball.vx = ball.vy = 0;
        }

        int CountTeam(int t) { int c = 0; foreach (var b in bodies) if (b.team == t) c++; return c; }

        (double, double) RandomFreePoint()
        {
            for (int k = 0; k < 50; k++)
            {
                double x = U(-cfg.halfX + 0.6, cfg.halfX - 0.6), y = U(-cfg.halfY + 0.6, cfg.halfY - 0.6);
                bool ok = true;
                foreach (var b in bodies) if ((b.x - x) * (b.x - x) + (b.y - y) * (b.y - y) < 1.5) ok = false;
                if (ok) return (x, y);
            }
            return (0, 0);
        }

        // ------------------------------------------------------------------ paso
        /// actions[i] = {avance(0 quieto,1 avanzar,2 retroceder), giro(0 recto,1 izq,2 der)} para cada cuerpo vivo.
        public void Step(int[][] actions)
        {
            if (done) return;
            Array.Clear(rewards, 0, rewards.Length);
            int n = bodies.Count;
            for (int k = 0; k < DecisionPeriod && !done; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    var b = bodies[i];
                    if (!b.alive) continue;
                    var a = actions[i] ?? new[] { 0, 0 };
                    Drive(b, a[0], a[1]);
                }
                Integrate();
                Collide();
                time += Dt;
                Rules();
            }
            steps++;
            // recompensa basada en potencial (solo si la plantilla la declara) y coste por tiempo para premiar rapidez
            for (int i = 0; i < n; i++)
            {
                if (cfg.shaping && (cfg.helpAgainst == null || bodies.Count < 2 || Array.IndexOf(cfg.helpAgainst, bodies[1].kind.id) >= 0))
                {
                    double phi = Potential(i);
                    rewards[i] += (float)(phi - prevPotential[i]);
                    prevPotential[i] = phi;
                }
            }
            if (!done && steps >= MaxSteps) EndByTime();
            TrackProgress();
            if (done && !objectiveApplied) ApplyObjective();
            for (int i = 0; i < n; i++) returns[i] += rewards[i];
            if (record) Snapshot();
        }

        void Drive(Body b, int move, int turn)
        {
            var k = b.kind;
            double ch = Math.Cos(b.heading), sh = Math.Sin(b.heading);
            double vf = b.vx * ch + b.vy * sh, vl = -b.vx * sh + b.vy * ch;
            // en tanques y boxeo la accion 0 ("quieto") es disparar / golpear (se queda quieto mientras lo hace)
            b.action = move == 0 && IsActionMode;
            double target = move == 1 ? k.maxSpeed : move == 2 ? -k.backSpeed : 0;
            double f = Math.Max(-k.mass * k.accel, Math.Min(k.mass * k.accel, (target - vf) * k.mass * 8));
            vf += f / b.Mass * Dt;
            vl *= Math.Max(0, 1 - 9 * Dt);   // agarre lateral (no derrapa mucho)
            b.vx = vf * ch - vl * sh; b.vy = vf * sh + vl * ch;
            b.w = (turn == 1 ? 1 : turn == 2 ? -1 : 0) * k.turnRate;
            b.heading = Wrap(b.heading + b.w * Dt);
        }

        void Integrate()
        {
            foreach (var b in bodies) { if (!b.alive) continue; b.x += b.vx * Dt; b.y += b.vy * Dt; b.contact = false; }
            if (ball != null)
            {
                double sp = Math.Sqrt(ball.vx * ball.vx + ball.vy * ball.vy);
                if (sp > 0) { double ns = Math.Max(0, sp - 1.4 * Dt); ball.vx *= ns / sp; ball.vy *= ns / sp; }
                ball.x += ball.vx * Dt; ball.y += ball.vy * Dt;
            }
        }

        void Collide() => CollideAll();

        // ------------------------------------------------------------------ reglas
        void Rules()
        {
            switch (cfg.mode)
            {
                case ArenaMode.Sumo:
                case ArenaMode.SumoGrupal: SumoRules(); break;
                case ArenaMode.Futbol: FootballRules(); break;
                case ArenaMode.Pilla: TagRules(); break;
                case ArenaMode.Quesos: CheeseRules(); break;
                case ArenaMode.Carrera: RaceRules(); break;
                default: RulesNew(); break;
            }
        }

        /// Pierde quien tenga el CENTRO de su cuerpo fuera del borde exterior del ring.
        void SumoRules()
        {
            var newlyOut = new List<Body>();
            foreach (var b in bodies)
                if (b.alive && Math.Sqrt(b.x * b.x + b.y * b.y) > cfg.ringRadius) newlyOut.Add(b);
            if (newlyOut.Count == 0) return;
            foreach (var b in newlyOut) { b.alive = false; b.outOfRing = true; b.outTime = time; events.Add($"{time:F2}s {b.kind.nombre} sale del ring"); }
            var alive = bodies.FindAll(b => b.alive);
            var aliveTeams = new HashSet<int>(); foreach (var b in alive) aliveTeams.Add(b.team);
            var aliveCheck = bodies.FindAll(x => x.alive);
            if (aliveCheck.Count > 0) foreach (var b in newlyOut) Term(b.index, -1f);   // salir = derrota (si salen todos a la vez es empate)
            if (aliveTeams.Count == 1)
            {
                int t = 0; foreach (var x in aliveTeams) t = x;
                Finish(t, $"{bodies.Find(b => b.team == t).kind.nombre} gana: el rival salió del ring");
            }
            else if (aliveTeams.Count == 0) Finish(-1, "Empate: salieron a la vez");
        }

        void FootballRules()
        {
            bool goalLeft = ball.x < -cfg.halfX - ball.Radius * 0.5 && Math.Abs(ball.y) < cfg.goalHalfWidth;
            bool goalRight = ball.x > cfg.halfX + ball.Radius * 0.5 && Math.Abs(ball.y) < cfg.goalHalfWidth;
            if (!goalLeft && !goalRight) return;
            int scoring = goalRight ? 0 : 1;   // porteria derecha = gol del equipo 0
            foreach (var b in bodies)
            {
                if (b.team == scoring) { Goal(b.index, 1f); b.points++; } else Goal(b.index, -1f);
            }
            events.Add($"{time:F2}s GOL del equipo {scoring + 1}");
            if (cfg.firstGoalWins)
            {
                foreach (var b in bodies) if (b.team == scoring) Term(b.index, SpeedBonus());
                Finish(scoring, scoring == bodies[0].team ? $"{bodies[0].kind.nombre} marca" : "Gol del rival");
                return;
            }
            PlaceFootball();
            for (int i = 0; i < bodies.Count; i++) prevPotential[i] = Potential(i);
        }

        void TagRules()
        {
            // equipo 0 persigue, equipo 1 huye; cada pillada suma un punto y recoloca
            foreach (var c in bodies) if (c.team == 0)
                foreach (var r in bodies) if (r.team == 1)
                {
                    if (Gap(c, r) < 0.06)
                    {
                        rewards[c.index] += 1f; rewards[r.index] -= 1f; c.points++;
                        events.Add($"{time:F2}s {c.kind.nombre} pilla a {r.kind.nombre}");
                        var p = FarPointFrom(c.x, c.y); r.x = p.Item1; r.y = p.Item2; r.vx = r.vy = 0;
                    }
                }
            // el que huye cobra un poco por cada segundo libre (suma cero con el perseguidor)
            foreach (var b in bodies) rewards[b.index] += (float)((b.team == 1 ? 1 : -1) * 0.04 * Dt);
        }

        (double, double) FarPointFrom(double x, double y)
        {
            (double, double) best = (0, 0); double bd = -1;
            for (int k = 0; k < 12; k++) { var p = RandomFreePoint(); double d = (p.Item1 - x) * (p.Item1 - x) + (p.Item2 - y) * (p.Item2 - y); if (d > bd) { bd = d; best = p; } }
            return best;
        }

        void CheeseRules()
        {
            for (int c = 0; c < cheeses.Count; c++)
                foreach (var b in bodies)
                {
                    double d = Math.Sqrt((b.x - cheeses[c].x) * (b.x - cheeses[c].x) + (b.y - cheeses[c].y) * (b.y - cheeses[c].y));
                    if (d < b.Radius + 0.2)
                    {
                        rewards[b.index] += 1f; b.points++;
                        events.Add($"{time:F2}s {b.kind.nombre} coge un queso");
                        cheeses[c] = RandomFreePoint();
                        break;
                    }
                }
        }

        readonly List<int> arrival = new List<int>();
        void RaceRules()
        {
            foreach (var b in bodies)
                if (b.alive && b.y >= cfg.raceLength / 2)
                {
                    b.alive = false; arrival.Add(b.index);
                    int place = arrival.Count;
                    float r = place == 1 ? 1f : place == 2 ? 0.3f : place == 3 ? -0.3f : -1f;
                    Term(b.index, r + (place == 1 ? SpeedBonus() : 0f));
                    events.Add($"{time:F2}s {b.kind.nombre} llega {place}º");
                    b.points = bodies.Count - place + 1;
                }
            if (arrival.Count == bodies.Count || (arrival.Count > 0 && bodies.TrueForAll(x => !x.alive)))
            {
                Finish(bodies[arrival[0]].team, $"{bodies[arrival[0]].kind.nombre} gana la carrera");
                arrival.Clear();
            }
        }

        // ------------------------------------------------------------------ objetivo de cada cerebro
        readonly float[] terminalGiven; bool objectiveApplied;
        /// Recompensa final segun las reglas del juego (se guarda aparte para poder aplicar el objetivo elegido).
        void Term(int i, float v) { rewards[i] += v; terminalGiven[i] += v; }
        void Goal(int i, float v) { if (cfg.firstGoalWins) Term(i, v); else rewards[i] += v; }

        public string ObjectiveOf(int i)
        {
            string c = ControllerOf(i);
            return c == "cerebro" ? (cfg.objective ?? "ganar") : c == "cerebro2" ? (cfg.objective2 ?? "ganar") : null;
        }

        /// ¿Ha cumplido el objetivo del mapa? (solo tiene sentido al terminar la partida)
        public bool Success(int i)
        {
            var b = bodies[i];
            if (cfg.timeoutIsSuccess || ObjectiveOf(i) == "sobrevivir") return b.alive && !(winnerTeam >= 0 && winnerTeam != b.team);
            if (ObjectiveOf(i) == "no_perder") return winnerTeam == b.team || winnerTeam == -1;
            return winnerTeam == b.team;
        }

        /// Clase del final para un cerebro: 1 victoria, 0 derrota media (se acabo el tiempo sin conseguirlo), -1 derrota grande.
        public int Outcome(int i)
        {
            if (Success(i)) return 1;
            var b = bodies[i];
            bool lostOnTime = endedByTime && (winnerTeam == -1 || (winnerTeam >= 0 && winnerTeam != b.team && cfg.rewardTimeoutLoss > cfg.rewardLoss));
            return lostOnTime ? 0 : -1;
        }

        /// Sustituye la recompensa final de las reglas por la del objetivo del mapa.
        void ApplyObjective()
        {
            objectiveApplied = true;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (ObjectiveOf(i) == null) continue;
                var b = bodies[i];
                float desired;
                if (Success(i)) desired = endedByTime ? cfg.rewardTimeoutWin : cfg.rewardWin + (cfg.timeoutIsSuccess ? 0f : SpeedBonus());
                else if (endedByTime && winnerTeam == -1) desired = cfg.rewardTimeout;                 // derrota media
                else if (endedByTime) desired = cfg.rewardTimeoutLoss;                                  // perder a los puntos
                else desired = cfg.rewardLoss;                                                          // derrota grande
                // premio parcial: aunque no lo consiga, cuanto mas cerca se quede (o mas aguante) mejor
                if (!Success(i)) desired += PartialCredit * (float)bestProgress[i];
                rewards[i] += desired - terminalGiven[i];
                terminalGiven[i] = desired;
            }
        }

        float SpeedBonus() => (float)(cfg.speedImportance * Math.Max(0, 1 - time / cfg.timeLimit));

        void Finish(int team, string why)
        {
            done = true; winnerTeam = team; endReason = why;
            if (cfg.mode == ArenaMode.Sumo || cfg.mode == ArenaMode.SumoGrupal)
                foreach (var b in bodies)
                {
                    if (team >= 0 && b.team == team && b.alive) Term(b.index, 1f + SpeedBonus());
                    if (team == -1 && (b.alive || b.outTime == time)) Term(b.index, cfg.drawReward);
                }
            events.Add($"{time:F2}s FIN: {why}");
        }

        /// La partida termino por agotar el tiempo (no por una victoria o derrota antes).
        public bool endedByTime;

        void EndByTime()
        {
            endedByTime = true;
            arrival.Clear();
            if (cfg.mode == ArenaMode.Sumo || cfg.mode == ArenaMode.SumoGrupal)
            {
                done = true; winnerTeam = -1; endReason = "Empate: se acabó el tiempo";
                foreach (var b in bodies) if (b.alive) Term(b.index, cfg.drawReward);
                events.Add($"{time:F2}s FIN: tiempo agotado (empate)");
                return;
            }
            // en juegos por puntos gana quien mas puntos tenga
            int bestTeam = -1, best = int.MinValue; bool tie = false;
            var teamPts = new Dictionary<int, int>();
            foreach (var b in bodies) { teamPts.TryGetValue(b.team, out var p); teamPts[b.team] = p + b.points; }
            foreach (var kv in teamPts) { if (kv.Value > best) { best = kv.Value; bestTeam = kv.Key; tie = false; } else if (kv.Value == best) tie = true; }
            if (EndByTimeNew()) return;
            if (cfg.firstGoalWins)
            {
                // futbol por etapas: sin gol no gana nadie
                done = true; winnerTeam = -1; endReason = "Sin gol: empate";
                foreach (var b in bodies) Term(b.index, cfg.drawReward);
                events.Add($"{time:F2}s FIN: {endReason}");
                return;
            }
            if (cfg.mode == ArenaMode.Carrera) { tie = false; }
            done = true; winnerTeam = tie ? -1 : bestTeam;
            endReason = tie ? "Empate a puntos" : $"Gana el equipo {bestTeam + 1} a los puntos";
            events.Add($"{time:F2}s FIN: {endReason}");
        }

        // ------------------------------------------------------------------ ayuda declarada (potencial)
        double Potential(int i)
        {
            var b = bodies[i];
            switch (cfg.mode)
            {
                case ArenaMode.Sumo:
                case ArenaMode.SumoGrupal:
                {
                    // quedarse lejos del borde y empujar al rival hacia el borde
                    double own = Math.Sqrt(b.x * b.x + b.y * b.y) / cfg.ringRadius, riv = 0; int c = 0;
                    // los rivales que ya han salido cuentan con su posicion real (fuera): si no, echar al rival restaba potencial
                    foreach (var o in bodies) if (o.team != b.team) { riv += Math.Min(1.5, Math.Sqrt(o.x * o.x + o.y * o.y) / cfg.ringRadius); c++; }
                    return cfg.shapingWeight * ((c > 0 ? riv / c : 0) - own);
                }
                case ArenaMode.Futbol:
                {
                    double gx = b.team == 0 ? cfg.halfX : -cfg.halfX, L = 2 * cfg.halfX;
                    double dBall = Math.Sqrt((ball.x - gx) * (ball.x - gx) + ball.y * ball.y) / L;
                    double dMe = Math.Sqrt((b.x - ball.x) * (b.x - ball.x) + (b.y - ball.y) * (b.y - ball.y)) / L;
                    return -0.6 * dBall - 0.3 * dMe;
                }
                case ArenaMode.Pilla:
                {
                    double best = 99; foreach (var o in bodies) if (o.team != b.team) best = Math.Min(best, Math.Sqrt((o.x - b.x) * (o.x - b.x) + (o.y - b.y) * (o.y - b.y)));
                    double L = 2 * Math.Max(cfg.halfX, cfg.halfY);
                    return (b.team == 0 ? -0.3 : 0.3) * best / L;
                }
                case ArenaMode.Quesos:
                {
                    double best = 99; foreach (var c in cheeses) best = Math.Min(best, Math.Sqrt((c.x - b.x) * (c.x - b.x) + (c.y - b.y) * (c.y - b.y)));
                    return -0.3 * best / (2 * cfg.halfX);
                }
                case ArenaMode.Carrera: return 1.0 * b.y / cfg.raceLength;
                case ArenaMode.Tanques: case ArenaMode.Boxeo: case ArenaMode.Escondite: case ArenaMode.Apocalipsis: return PotentialNew(i);
            }
            return 0;
        }

        // ------------------------------------------------------------------ observaciones (marco del propio agente)
        static double Wrap(double a) { a = (a + Math.PI) % (2 * Math.PI); if (a < 0) a += 2 * Math.PI; return a - Math.PI; }
        static void ToLocal(Body b, double wx, double wy, out double lx, out double ly)
        {
            double c = Math.Cos(b.heading), s = Math.Sin(b.heading);
            lx = wx * c + wy * s; ly = -wx * s + wy * c;
        }

        Body Nearest(Body b, bool enemy)
        {
            Body best = null; double bd = 1e9;
            foreach (var o in bodies)
            {
                if (o == b || !o.alive || (enemy ? o.team == b.team : o.team != b.team)) continue;
                double d = (o.x - b.x) * (o.x - b.x) + (o.y - b.y) * (o.y - b.y);
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        public float[] Observe(int i)
        {
            var b = bodies[i];
            var o = new float[ObsSize];
            double lx, ly;
            switch (cfg.mode)
            {
                case ArenaMode.Sumo:
                case ArenaMode.SumoGrupal:
                {
                    double R = cfg.ringRadius;
                    var r = Nearest(b, true);
                    if (r != null)
                    {
                        ToLocal(b, r.x - b.x, r.y - b.y, out lx, out ly); o[0] = (float)(lx / (2 * R)); o[1] = (float)(ly / (2 * R));
                        ToLocal(b, r.vx - b.vx, r.vy - b.vy, out lx, out ly); o[2] = (float)(lx / 3); o[3] = (float)(ly / 3);
                        o[10] = (float)(Math.Sqrt(r.x * r.x + r.y * r.y) / R);
                        double rh = r.heading - b.heading; o[11] = (float)Math.Cos(rh); o[12] = (float)Math.Sin(rh);
                        o[20] = r.kind.id == "perro" ? 1 : 0; o[21] = r.kind.id == "cerdo" ? 1 : 0; o[22] = r.kind.id == "ganso" ? 1 : 0;
                    }
                    ToLocal(b, b.vx, b.vy, out lx, out ly); o[4] = (float)(lx / b.kind.maxSpeed); o[5] = (float)(ly / b.kind.maxSpeed);
                    o[6] = (float)(b.w / b.kind.turnRate);
                    double dc = Math.Sqrt(b.x * b.x + b.y * b.y); o[7] = (float)(dc / R);
                    ToLocal(b, -b.x, -b.y, out lx, out ly); double ln = Math.Max(1e-6, Math.Sqrt(lx * lx + ly * ly));
                    o[8] = (float)(dc < 1e-3 ? 1 : lx / ln); o[9] = (float)(dc < 1e-3 ? 0 : ly / ln);
                    double[] rays = { -Math.PI / 2, -Math.PI / 4, 0, Math.PI / 4, Math.PI / 2 };
                    for (int k = 0; k < 5; k++) o[13 + k] = (float)(RayToCircle(b.x, b.y, b.heading + rays[k], R) / (2 * R));
                    o[18] = b.contact ? 1 : 0;
                    o[19] = 1f - (float)(steps / (double)MaxSteps);
                    break;
                }
                case ArenaMode.Futbol:
                {
                    double L = 2 * cfg.halfX, sideGx = b.team == 0 ? cfg.halfX : -cfg.halfX;
                    double flip = b.team == 0 ? 1 : -1;   // simetria: cada equipo se ve atacando hacia +x
                    o[0] = (float)(flip * b.x / cfg.halfX); o[1] = (float)(flip * b.y / cfg.halfY);
                    ToLocal(b, b.vx, b.vy, out lx, out ly); o[2] = (float)(lx / b.kind.maxSpeed); o[3] = (float)(ly / b.kind.maxSpeed);
                    o[4] = (float)Math.Cos(b.heading + (flip < 0 ? Math.PI : 0)); o[5] = (float)Math.Sin(b.heading + (flip < 0 ? Math.PI : 0));   // giro de 180 grados (conserva izquierda/derecha)
                    ToLocal(b, ball.x - b.x, ball.y - b.y, out lx, out ly); o[6] = (float)(lx / L); o[7] = (float)(ly / L);
                    ToLocal(b, ball.vx, ball.vy, out lx, out ly); o[8] = (float)(lx / 4); o[9] = (float)(ly / 4);
                    ToLocal(b, sideGx - b.x, -b.y, out lx, out ly); o[10] = (float)(lx / L); o[11] = (float)(ly / L);
                    ToLocal(b, -sideGx - b.x, -b.y, out lx, out ly); o[12] = (float)(lx / L); o[13] = (float)(ly / L);
                    var e = Nearest(b, true); if (e != null) { ToLocal(b, e.x - b.x, e.y - b.y, out lx, out ly); o[14] = (float)(lx / L); o[15] = (float)(ly / L); }
                    o[16] = b.contact ? 1 : 0; o[17] = 1f - (float)(steps / (double)MaxSteps);
                    var m = Nearest(b, false); if (m != null) { ToLocal(b, m.x - b.x, m.y - b.y, out lx, out ly); o[18] = (float)(lx / L); o[19] = (float)(ly / L); }
                    break;
                }
                case ArenaMode.Tanques: case ArenaMode.Boxeo: case ArenaMode.Escondite: case ArenaMode.Apocalipsis:
                    ObserveNew(b, o);
                    break;
                default:
                {
                    double L = 2 * Math.Max(cfg.halfX, cfg.mode == ArenaMode.Carrera ? cfg.raceLength / 2 : cfg.halfY);
                    o[0] = (float)(b.x / L * 2); o[1] = (float)(b.y / L * 2);
                    ToLocal(b, b.vx, b.vy, out lx, out ly); o[2] = (float)(lx / b.kind.maxSpeed); o[3] = (float)(ly / b.kind.maxSpeed);
                    var e = Nearest(b, true); if (e != null) { ToLocal(b, e.x - b.x, e.y - b.y, out lx, out ly); o[4] = (float)(lx / L); o[5] = (float)(ly / L); ToLocal(b, e.vx, e.vy, out lx, out ly); o[6] = (float)(lx / 3); o[7] = (float)(ly / 3); }
                    if (cfg.mode == ArenaMode.Quesos)
                    {
                        var sorted = new List<(double d, double x, double y)>();
                        foreach (var c in cheeses) sorted.Add(((c.x - b.x) * (c.x - b.x) + (c.y - b.y) * (c.y - b.y), c.x, c.y));
                        sorted.Sort((p, q) => p.d.CompareTo(q.d));
                        for (int k = 0; k < 2 && k < sorted.Count; k++) { ToLocal(b, sorted[k].x - b.x, sorted[k].y - b.y, out lx, out ly); o[8 + 2 * k] = (float)(lx / L); o[9 + 2 * k] = (float)(ly / L); }
                    }
                    if (cfg.mode == ArenaMode.Carrera) { o[8] = (float)((cfg.raceLength / 2 - b.y) / cfg.raceLength); ToLocal(b, 0, 1, out lx, out ly); o[9] = (float)lx; o[10] = (float)ly; }
                    o[12] = (float)((cfg.halfX - b.x) / L); o[13] = (float)((cfg.halfX + b.x) / L);
                    double hy = cfg.mode == ArenaMode.Carrera ? cfg.raceLength / 2 + 1.5 : cfg.halfY;
                    o[14] = (float)((hy - b.y) / L); o[15] = (float)((hy + b.y) / L);
                    o[16] = b.contact ? 1 : 0; o[17] = 1f - (float)(steps / (double)MaxSteps);
                    break;
                }
            }
            for (int k = 0; k < o.Length; k++) o[k] = Math.Max(-1f, Math.Min(1f, o[k]));
            return o;
        }

        static double RayToCircle(double x, double y, double ang, double R)
        {
            double dx = Math.Cos(ang), dy = Math.Sin(ang);
            double bq = x * dx + y * dy, cq = x * x + y * y - R * R;
            double disc = bq * bq - cq;
            if (disc < 0) return 0;
            return Math.Max(0, -bq + Math.Sqrt(disc));
        }

        void Snapshot() => frames.Add(Capture());

        /// Estado actual como fotograma (para dibujar en vivo o grabar).
        public ArenaFrame Capture()
        {
            int n = bodies.Count;
            var f = new ArenaFrame { t = (float)time, xs = new float[n], ys = new float[n], hs = new float[n], vs = new float[n], outs = new bool[n], pts = new int[n] };
            for (int i = 0; i < n; i++)
            {
                var b = bodies[i];
                f.xs[i] = (float)b.x; f.ys[i] = (float)b.y; f.hs[i] = (float)b.heading;
                f.vs[i] = (float)Math.Sqrt(b.vx * b.vx + b.vy * b.vy); f.outs[i] = !b.alive; f.pts[i] = b.points;
            }
            if (ball != null) { f.bx = (float)ball.x; f.by = (float)ball.y; }
            CaptureNew(ref f);
            return f;
        }
    }

    /// Controladores programados para rivales (no aprenden; se declaran como tales en pantalla).
    public static partial class ScriptedRivals
    {
        public static readonly Dictionary<string, string> Description = new Dictionary<string, string>
        {
            ["perro"] = "Programado: persigue a Jimmy apuntando un poco por delante y empuja. Algo mas ligero y lento que Jimmy, pero gira mejor.",
            ["cerdo"] = "Programado: apunta, embiste en línea recta hasta 1,6 s sin corregir y descansa; frena tarde cerca del borde. Pesado y lento al girar.",
            ["ganso"] = "Programado: se acerca en zigzag, embiste de cerca y retrocede tras el choque. Ligero y muy agil.",
            ["corredor"] = "Programado: corre hacia la meta con pequeñas desviaciones.",
            ["azar"] = "Programado: acciones al azar.",
            ["tanque_marron"] = "Programado: no se mueve; gira hacia Jimmy y dispara despacio cuando le ve.",
            ["tanque_gris"] = "Programado: patrulla, mantiene la distancia y dispara cuando tiene línea de visión (2 balas a la vez).",
            ["tanque_verde"] = "Programado: balas muy rápidas que no rebotan; esquiva las balas que le vienen derechas.",
            ["saco"] = "Saco de boxeo: ni se mueve ni golpea.",
            ["boxeador_perro"] = "Programado: rodea a Jimmy para golpearle de lado y se aparta tras golpear.",
            ["boxeador_cerdo"] = "Programado: lento al girar y paciente, pero golpea fuerte (14).",
            ["buscador"] = "Programado: cuenta 3 s, patrulla, persigue lo que ve y va al último sitio donde lo vio.",
            ["zombi"] = "Programado: lento (1 m/s); deambula y persigue a Jimmy si le ve a menos de 3,5 m.",
            ["portero"] = "Programado: sigue el balón por la línea de gol con algo de retraso y despeja si se acerca.",
            ["defensa"] = "Programado: se pone detrás del balón y lo empuja hacia la portería de Jimmy.",
        };

        /// Solo para experimentos de comparacion: misma secuencia de ruido en todas las partidas (comportamiento antiguo).
        public static bool LegacyFixedNoise;
        public class State { public double timer; public int phase; public double lockHeading; public Random rng; public double tx, ty; public bool hasTarget; }

        public static int[] Act(string ctrl, ArenaEnv env, int i, State st)
        {
            var b = env.bodies[i];
            st.rng ??= new Random(LegacyFixedNoise ? 1000 + i : env.rivalSeed + 1000 + i);
            Body target = null; double bd = 1e9;
            foreach (var o in env.bodies) if (o != b && o.alive && o.team != b.team) { double d = (o.x - b.x) * (o.x - b.x) + (o.y - b.y) * (o.y - b.y); if (d < bd) { bd = d; target = o; } }
            double dt = ArenaEnv.Dt * ArenaEnv.DecisionPeriod;
            st.timer += dt;
            switch (ctrl)
            {
                case "perro":
                {
                    if (target == null) return new[] { 0, 0 };
                    if (st.rng.NextDouble() < 0.08) return new[] { st.rng.Next(3), st.rng.Next(3) };
                    double px = target.x + target.vx * 0.25, py = target.y + target.vy * 0.25;
                    double err = Wrap(Math.Atan2(py - b.y, px - b.x) - b.heading);
                    int turn = err > 0.12 ? 1 : err < -0.12 ? 2 : 0;
                    int move = Math.Abs(err) < 1.0 ? 1 : 0;
                    // no se tira solo fuera del ring
                    double dc = Math.Sqrt(b.x * b.x + b.y * b.y);
                    if (dc > env.cfg.ringRadius - 0.5 && Math.Cos(Math.Atan2(b.y, b.x) - b.heading) > 0.6 && Math.Sqrt(bd) > 1.0) move = 0;
                    return new[] { move, turn };
                }
                case "cerdo":
                {
                    if (target == null) return new[] { 0, 0 };
                    if (st.phase == 0)   // apuntar
                    {
                        double err = Wrap(Math.Atan2(target.y - b.y, target.x - b.x) - b.heading);
                        if (st.timer > 0.4 && Math.Abs(err) < 0.25) { st.phase = 1; st.timer = 0; st.lockHeading = b.heading; }
                        return new[] { 0, err > 0.08 ? 1 : err < -0.08 ? 2 : 0 };
                    }
                    if (st.phase == 1)   // embestir sin corregir
                    {
                        double dcp = Math.Sqrt(b.x * b.x + b.y * b.y);
                        bool outward = Math.Cos(Math.Atan2(b.y, b.x) - b.heading) > 0.4;
                        // embiste hasta 1,6 s; frena tarde cerca del borde (le cuesta parar: si lo esquivan, se queda al limite)
                        if (st.timer > 1.6 || (dcp > env.cfg.ringRadius - 0.55 && outward)) { st.phase = 2; st.timer = 0; return new[] { 2, 0 }; }
                        double err = Wrap(st.lockHeading - b.heading);
                        return new[] { 1, err > 0.05 ? 1 : err < -0.05 ? 2 : 0 };
                    }
                    if (st.timer > 0.5) { st.phase = 0; st.timer = 0; }   // descanso
                    return new[] { 0, 0 };
                }
                case "ganso":
                {
                    if (target == null) return new[] { 0, 0 };
                    double dist = Math.Sqrt(bd);
                    if (st.phase == 2) { if (st.timer > 0.3) { st.phase = 0; st.timer = 0; } return new[] { 2, 0 }; }   // retroceder tras chocar
                    if (b.contact) { st.phase = 2; st.timer = 0; return new[] { 2, 0 }; }
                    double zig = dist > 1.2 ? 0.55 * Math.Sin(st.timer * 5.0) : 0;
                    double tx = target.x + target.vx * 0.3, ty = target.y + target.vy * 0.3;   // anticipa el movimiento
                    double err = Wrap(Math.Atan2(ty - b.y, tx - b.x) + zig - b.heading);
                    double dc = Math.Sqrt(b.x * b.x + b.y * b.y);
                    int move = Math.Abs(err) < 1.2 ? 1 : 0;
                    if (dc > env.cfg.ringRadius - 0.45 && Math.Cos(Math.Atan2(b.y, b.x) - b.heading) > 0.5) { move = 0; err = Wrap(Math.Atan2(-b.y, -b.x) - b.heading); }
                    return new[] { move, err > 0.1 ? 1 : err < -0.1 ? 2 : 0 };
                }
                case "corredor":
                {
                    double err = Wrap(Math.PI / 2 + 0.15 * Math.Sin(st.timer * 1.3 + i) - b.heading);
                    return new[] { st.rng.NextDouble() < 0.85 ? 1 : 0, err > 0.1 ? 1 : err < -0.1 ? 2 : 0 };
                }
                default: return ActNew(ctrl, env, i, st, target, dt) ?? new[] { st.rng.Next(3), st.rng.Next(3) };
            }
        }

        static double Wrap(double a) { a = (a + Math.PI) % (2 * Math.PI); if (a < 0) a += 2 * Math.PI; return a - Math.PI; }
    }
}
