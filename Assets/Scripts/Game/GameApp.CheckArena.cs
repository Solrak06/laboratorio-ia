// Prueba de colisiones VISUALES de la arena con los modelos 3D reales:
//   LaboratorioIAEstudio.exe -checkarena <salida.txt> <lista.txt>
// lista.txt: una linea por toma: <ruta .rep> <escenario>. Reproduce cada partida fotograma a fotograma (1/30 s) con la
// vista del juego y mide, con colisionadores convexos de cada pieza del modelo:
//   - cuanto se meten unos personajes dentro de otros (penetracion maxima en cm; mientras estan en juego)
//   - si alguna pieza queda por debajo de la superficie de juego (cm)
// No toca la simulacion: solo comprueba que el dibujo respeta las huellas de ArenaShapes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        /// Piezas que no son el cuerpo (sombra plana, cono de vision, barras de vida, efectos): no cuentan.
        static bool Decor(string n) => n.StartsWith("fx_") || n.Contains("Quad") || n.Contains("Sombra") || n.Contains("Cono") || n.Contains("Barra") || n.Contains("Vida") || n.Contains("Humo") || n.Contains("Aro");

        IEnumerator CheckArena(string outPath, string listPath)
        {
            var sb = new System.Text.StringBuilder("Colisiones visuales de la arena (modelos 3D reales, 30 fps). Penetracion = cuanto se mete un modelo en otro.\n");
            EnsureArena();
            arenaView.gameObject.SetActive(true);
            if (view.root) view.root.gameObject.SetActive(false);
            Physics.simulationMode = SimulationMode.Script;
            int bad = 0;
            foreach (var line in File.ReadAllLines(listPath).Where(l => l.Trim().Length > 0 && !l.StartsWith("#")))
            {
                var parts = line.Split('|'); string path = parts[0].Trim(), scen = parts.Length > 1 ? parts[1].Trim() : "laboratorio";
                ArenaReplay rep;
                using (var fs = File.OpenRead(path)) rep = ArenaReplay.Read(new BinaryReader(fs));
                arenaView.Build(ArenaLayout.From(rep), scen);
                for (int i = 0; i < rep.kinds.Length; i++) arenaView.SetKind(i, rep.kinds[i]);
                arenaView.ResetActors();
                yield return null;
                // un colisionador convexo por pieza (malla) de cada personaje
                var cols = new List<(int actor, MeshCollider c)>();
                for (int i = 0; i < arenaView.actors.Count; i++)
                    foreach (var mf in arenaView.actors[i].GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null || Decor(mf.name) || mf.GetComponent<Renderer>() is Renderer rr && !rr.enabled) continue;
                        var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mc.convex = true;
                        cols.Add((i, mc));
                    }
                // obstaculos y muros (piezas del decorado de la arena que no son personajes)
                var obst = new List<MeshCollider>();
                var actorSet = new HashSet<Transform>(arenaView.actors.Select(x => x.transform));
                foreach (var mf in arenaView.root.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    bool isActor = false; for (var p = mf.transform; p != null; p = p.parent) if (actorSet.Contains(p)) { isActor = true; break; }
                    if (isActor) continue;
                    string full = mf.transform.parent != null ? mf.transform.parent.name + "/" + mf.name : mf.name;
                    if (!(full.Contains("Bloque") || full.Contains("Mueble") || full.Contains("CocheViejo") || full.Contains("Muro"))) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mc.convex = true; obst.Add(mc);
                }
                float worstO = 0, worstOT = 0; string worstOPair = "";
                float end = rep.frames[rep.frames.Count - 1].t, dt = 1f / 30f, worst = 0, worstT = 0, under = 0, underT = 0; string worstPair = "", underPart = "";
                for (float t = 0; t <= end; t += dt)
                {
                    ArenaController.ShowReplayAt(arenaView, rep, t, dt, 1);
                    arenaView.Tick(dt);
                    Physics.SyncTransforms();
                    var fr = rep.frames[ArenaController.FrameIndex(rep, t)];
                    for (int a = 0; a < cols.Count; a++)
                    {
                        var ca = cols[a];
                        if (!ca.c.gameObject.activeInHierarchy) continue;
                        float low = ca.c.bounds.min.y - arenaView.surfaceY;
                        bool alive = ca.actor < fr.outs.Length && !fr.outs[ca.actor];
                        if (alive && -low > under) { under = -low; underT = t; underPart = $"{rep.kinds[ca.actor]}/{ca.c.name}"; }
                        if (alive) foreach (var ob in obst)
                            if (Physics.ComputePenetration(ca.c, ca.c.transform.position, ca.c.transform.rotation, ob, ob.transform.position, ob.transform.rotation, out _, out float dO) && dO > worstO)
                            { worstO = dO; worstOT = t; worstOPair = $"{rep.kinds[ca.actor]}/{ca.c.name} con {ob.transform.parent?.name}/{ob.name}"; }
                        for (int b = a + 1; b < cols.Count; b++)
                        {
                            var cb = cols[b];
                            if (cb.actor == ca.actor || !cb.c.gameObject.activeInHierarchy) continue;
                            if (fr.outs[ca.actor] || fr.outs[cb.actor]) continue;   // eliminados: animacion libre
                            if (Physics.ComputePenetration(ca.c, ca.c.transform.position, ca.c.transform.rotation, cb.c, cb.c.transform.position, cb.c.transform.rotation, out _, out float d) && d > worst)
                            {
                                worst = d; worstT = t;
                                float cd = Mathf.Sqrt(Mathf.Pow(fr.xs[ca.actor] - fr.xs[cb.actor], 2) + Mathf.Pow(fr.ys[ca.actor] - fr.ys[cb.actor], 2));
                                worstPair = $"{rep.kinds[ca.actor]}/{ca.c.name} con {rep.kinds[cb.actor]}/{cb.c.name}; centros a {cd:F2} m, rumbos {fr.hs[ca.actor] * Mathf.Rad2Deg:F0}/{fr.hs[cb.actor] * Mathf.Rad2Deg:F0}, cajas {ca.c.bounds.size.x:F2}x{ca.c.bounds.size.z:F2} y {cb.c.bounds.size.x:F2}x{cb.c.bounds.size.z:F2}, escala modelo {arenaView.actors[ca.actor].model.lossyScale.x:F2}/{arenaView.actors[cb.actor].model.lossyScale.x:F2}, actor {arenaView.actors[ca.actor].transform.lossyScale.x:F2}/{arenaView.actors[cb.actor].transform.lossyScale.x:F2}, local {arenaView.actors[ca.actor].model.localScale.x:F2}/{arenaView.actors[cb.actor].model.localScale.x:F2}, cerca {arenaView.actors[ca.actor].closeness:F2}/{arenaView.actors[cb.actor].closeness:F2}, estado {arenaView.actors[ca.actor].state}/{arenaView.actors[cb.actor].state}";
                            }
                        }
                    }
                    if (Mathf.RoundToInt(t / dt) % 30 == 0) yield return null;
                }
                bool ok = worst <= 0.031f && under <= 0.01f && worstO <= 0.031f;
                if (!ok) bad++;
                sb.AppendLine($"{Path.GetFileNameWithoutExtension(path),-32} penetracion maxima {worst * 100:F1} cm{(worst > 0 ? $" (t {worstT:F2}s: {worstPair})" : "")} | bajo el suelo {under * 100:F1} cm{(under > 0 ? $" (t {underT:F2}s: {underPart})" : "")} | contra obstáculos/muros {worstO * 100:F1} cm{(worstO > 0 ? $" (t {worstOT:F2}s: {worstOPair})" : "")} {(ok ? "OK" : "REVISAR")}");
                foreach (var (_, c) in cols) Destroy(c);
                foreach (var c in obst) Destroy(c);
            }
            sb.AppendLine(bad == 0 ? "RESULTADO: OK (penetracion <= 3 cm y nada bajo el suelo mas de 1 cm)" : $"RESULTADO: {bad} tomas que revisar");
            File.WriteAllText(outPath, sb.ToString());
            Application.Quit(bad == 0 ? 0 : 1);
        }
    }
}
