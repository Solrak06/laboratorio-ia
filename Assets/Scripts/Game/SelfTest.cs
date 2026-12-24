// Prueba automatica del ejecutable: cada personaje aprende desde cero cada minijuego (sin dibujar).
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static class SelfTest
    {
        public static void Run(string outPath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Laboratorio IA - prueba de aprendizaje dentro del ejecutable " + DateTime.Now.ToString("s"));
            int failures = 0;
            foreach (CharacterKind k in Enum.GetValues(typeof(CharacterKind)))
                foreach (var lvl in Levels.All())
                {
                    var s = new Session(k, lvl, 2026);
                    int baseSucc = 0;
                    for (int i = 0; i < 10; i++) baseSucc += s.RunAttemptBlocking(1, false).successes;
                    s.ResetBrain();
                    if (s.learner is PpoLearner ppo) ppo.UpdateEveryAttempt = false;
                    var sw = Stopwatch.StartNew();
                    int slots = s.learner.PreferredPopulation;
                    while (!s.goalReached && s.trainingAttempts < 1000 && sw.Elapsed.TotalSeconds < 120)
                    {
                        var log = s.RunAttemptBlocking(slots, true);
                        if (s.ShouldTestAfter(log)) s.RunAttemptBlocking(s.testAgents, false);
                    }
                    int fin = 0;
                    for (int i = 0; i < 20; i++) fin += s.RunAttemptBlocking(1, false).successes;
                    sb.AppendLine($"{k,-8} {lvl.name,-20} azar {baseSucc}/10  objetivo {(s.goalReached ? "SI" : "NO")} intento {s.goalReachedAtAttempt,4}  final {fin}/20  {sw.Elapsed.TotalSeconds:F0} s");
                    if (!s.goalReached) failures++;
                }
            sb.AppendLine(failures == 0 ? "RESULTADO: OK" : $"RESULTADO: {failures} combinaciones sin objetivo");
            File.WriteAllText(outPath, sb.ToString());
            Application.Quit(failures == 0 ? 0 : 1);
        }
    }
}
