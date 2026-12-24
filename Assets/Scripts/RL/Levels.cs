// Niveles de ejemplo (el editor permite crear otros).
using System;

namespace LaboratorioIA.RL
{
    public static class Levels
    {
        public static LevelDef MetaAbierta() => new LevelDef
        {
            name = "Llegar a la meta", mode = GameMode.Meta, halfX = 5, halfY = 5,
            startX = -3.2f, startY = -3.2f, startHeading = 0.6f, goalX = 3.0f, goalY = 3.0f, goalR = 0.6f, timeLimit = 20f,
        };

        public static LevelDef MetaMuro()
        {
            var l = MetaAbierta();
            l.name = "Rodear el muro";
            l.timeLimit = 25f;
            l.walls.Add(new WallDef { x = 0, y = 0, hx = 0.15f, hy = 2.6f, angle = (float)(Math.PI / 4), style = "obstaculo" });
            return l;
        }

        public static LevelDef LuzRojaVerde() => new LevelDef
        {
            name = "Luz roja, luz verde", mode = GameMode.LuzRojaVerde, halfX = 5, halfY = 10,
            startX = 0, startY = -8.6f, startHeading = (float)(Math.PI / 2), startJitter = 1.2f,
            finishY = 7.5f, timeLimit = 40f, greenMin = 2.5f, greenMax = 4.5f, redMin = 2f, redMax = 3.5f, grace = 0.4f,
            props = { new PropDef { kind = "muneca", x = 0, y = 9.2f, angle = (float)(-Math.PI / 2), scale = 1 } },
        };

        public static LevelDef[] All() => new[] { MetaAbierta(), MetaMuro(), LuzRojaVerde(), Volcan() };

        /// «Escapa del volcan»: laberinto vertical (encaja en video 9:16) de cinco franjas en zigzag. Pascal empieza
        /// abajo, la lava nace en la esquina de al lado y la salida esta arriba a la derecha. Dos callejones se abren
        /// hacia la salida (tientan a quien va en linea recta) y en la cuarta franja la salida se ve detras de un muro.
        public static LevelDef Volcan()
        {
            var l = new LevelDef
            {
                name = "Escapa del volcán", mode = GameMode.Lava, halfX = 4.5f, halfY = 8f, scenario = "volcan",
                startX = -2.6f, startY = -6.4f, startHeading = (float)(Math.PI / 2), startJitter = 0.25f,
                goalX = 3.1f, goalY = 6.9f, goalR = 0.6f, timeLimit = FVolcan.limite,
                lavaX = -4.0f, lavaY = -7.5f, lavaSpeed = FVolcan.velocidad, lavaDelay = FVolcan.retraso,
            };
            void H(float x0, float x1, float y) => l.walls.Add(new WallDef { x = (x0 + x1) / 2, y = y, hx = (x1 - x0) / 2, hy = 0.15f, style = "volcan" });
            void V(float x, float y0, float y1) => l.walls.Add(new WallDef { x = x, y = (y0 + y1) / 2, hx = 0.15f, hy = (y1 - y0) / 2, style = "volcan" });
            H(-4.5f, 2.3f, -4.0f);    // franja 1 -> 2: hueco a la derecha
            V(1.0f, -2.6f, -0.5f);    // callejon 1: sube hacia la salida y se cierra
            H(-2.3f, 4.5f, -0.5f);    // franja 2 -> 3: hueco a la izquierda
            V(-1.0f, 1.0f, 3.0f);     // callejon 2: igual, al otro lado
            H(-4.5f, 2.3f, 3.0f);     // franja 3 -> 4: hueco a la derecha
            H(-2.0f, 4.5f, 5.6f);     // franja 4 -> 5: hueco a la izquierda (la salida se ve detras de este muro)
            // la roca es un obstaculo de verdad (la simulacion choca con ella), no solo decorado
            l.walls.Add(new WallDef { x = -0.6f, y = -5.7f, hx = 0.32f, hy = 0.28f, angle = 0.4f, style = "roca" });
            return l;
        }

        /// Parametros de la lava del volcan (ajustables desde el arnes del video).
        public static class FVolcan { public static float velocidad = 1.35f, retraso = 3f, limite = 55f; }
    }
}
