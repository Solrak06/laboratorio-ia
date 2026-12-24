// Grabacion de tomas de la ARENA (episodios de Jimmy) para los videos de la ruta videos/:
//   LaboratorioIAEstudio.exe -videotomasarena <plan.json>
// Igual que -videotomas (laberinto), pero con repeticiones de la arena (archivos .rep del experimento, formato
// ArenaReplay del juego). Cada toma se dibuja con el sistema de repeticiones a un paso fijo de 1/fps y se graba con
// su propia camara a 1080x1920 directo a ffmpeg. No se vuelve a simular nada: se dibuja exactamente lo que paso.
// Junto a cada clip se guarda un .json con la posicion en pantalla de Jimmy, del rival y del centro en cada fotograma.
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using LaboratorioIA.RL;
using LaboratorioIA.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LaboratorioIA.Game
{
    [Serializable] public class ArenaTakePlan { public string tomas, salida, escenario = "laboratorio"; public int ancho = 1080, alto = 1920, fps = 30; public ArenaTakeJob[] clips; }
    [Serializable] public class ArenaTakeJob
    {
        public string id, toma;
        // camaras del estudio (StudioCam): general | tres-cuartos | jimmy | rival | seguimiento | cenital | lateral | detras | intro
        public string camara = "general";
        public float desde = 0, hasta = -1;   // segundos simulados (hasta < 0: hasta el final)
        public float velocidad = 1;
        public float espera = 0, cola = 1.2f;
        public float zoom = 1, giro, altura;  // zoom de la camara, giro alrededor del punto mirado y cambio de altura (grados)
        public bool suave = true;             // la camara sigue con suavidad (false = pegada)
    }

    public partial class GameApp
    {
        /// Presentacion de Jimmy: orbita lenta delante de el (de cara), con el rival detras.
        static (Vector3, Quaternion, float) Presenta(ArenaView v, float zoom, float k)
        {
            Vector3 p0 = v.actors.Count > 0 ? v.actors[0].transform.position : Vector3.zero;
            Vector3 p1 = v.actors.Count > 1 ? v.actors[1].transform.position : p0 + Vector3.forward;
            var toR = p1 - p0; toR.y = 0; if (toR.sqrMagnitude < 1e-4f) toR = Vector3.forward; toR.Normalize();
            var dir = Quaternion.Euler(0, Mathf.Lerp(-28f, 18f, k), 0) * toR;   // la camara entre los dos, mirando a Jimmy
            var target = p0 + Vector3.up * 0.4f;
            var pos = target + dir * (2.3f / Mathf.Max(0.3f, zoom)) + Vector3.up * 0.45f;
            return (pos, Quaternion.LookRotation(target - pos), 32f);
        }

        IEnumerator RecordArenaTakes(string planPath)
        {
            var log = new System.Text.StringBuilder();
            void Log(string s) { log.AppendLine(s); UnityEngine.Debug.Log("[videotomasarena] " + s); }
            ArenaTakePlan plan;
            try { plan = JsonUtility.FromJson<ArenaTakePlan>(File.ReadAllText(planPath)); }
            catch (Exception e) { File.WriteAllText(planPath + ".log", "plan ilegible: " + e.Message); Application.Quit(2); yield break; }
            string baseDir = Path.GetDirectoryName(Path.GetFullPath(planPath));
            string R(string p) => Path.IsPathRooted(p) ? p : Path.GetFullPath(Path.Combine(baseDir, p));
            string takesDir = R(plan.tomas), outDir = R(plan.salida);
            Directory.CreateDirectory(outDir);
            string ffmpeg = Ffmpeg.Find();
            if (ffmpeg == null) { File.WriteAllText(Path.Combine(outDir, "grabacion.log"), "No se encuentra ffmpeg"); Application.Quit(3); yield break; }

            UnityEngine.Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            ClearScreen();
            Ui.Text("Grabando tomas de la arena para el vídeo…", "toast", hintLayer);
            skipTutorial = true;
            foreach (var a in menuAgents) if (a) { Destroy(a.trail.gameObject); Destroy(a.gameObject); }
            menuAgents.Clear();
            if (view.root) view.root.gameObject.SetActive(false);
            rig.ambient = false; rig.userControl = false; rig.enabled = false;
            EnsureArena();
            arenaView.gameObject.SetActive(true);
            screen = Screen.Video;

            var vc = new GameObject("CamaraVideoArena").AddComponent<Camera>();
            vc.CopyFrom(cam);
            var vd = vc.GetComponent<UniversalAdditionalCameraData>() ?? vc.gameObject.AddComponent<UniversalAdditionalCameraData>();
            vd.renderPostProcessing = true; vd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; vd.antialiasingQuality = AntialiasingQuality.High;
            cam.enabled = false;
            var rt = new RenderTexture(plan.ancho, plan.alto, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            vc.targetTexture = rt; vc.usePhysicalProperties = false;
            var tex = new Texture2D(plan.ancho, plan.alto, TextureFormat.RGB24, false);
            Time.captureFramerate = plan.fps;
            float fdt = 1f / plan.fps, aspect = plan.ancho / (float)plan.alto;
            yield return null; yield return null;

            // foco suave que sigue a Jimmy (separa al sujeto de pruebas del fondo; solo luz)
            var foco = new GameObject("FocoProtagonista").AddComponent<Light>();
            foco.type = LightType.Point; foco.color = new Color(1f, 0.95f, 0.86f); foco.range = 4.2f; foco.intensity = 1.5f; foco.shadows = LightShadows.None;
            foreach (var job in plan.clips)
            {
                string takePath = Path.Combine(takesDir, job.toma + ".rep");
                if (!File.Exists(takePath)) { Log($"{job.id}: falta la toma {job.toma}"); continue; }
                ArenaReplay rep;
                try { using (var fs = File.OpenRead(takePath)) rep = ArenaReplay.Read(new BinaryReader(fs)); }
                catch (Exception e) { Log($"{job.id}: toma ilegible ({e.Message})"); continue; }
                if (rep.frames.Count < 2) { Log($"{job.id}: toma vacía"); continue; }

                var lay = ArenaLayout.From(rep);
                arenaView.Build(lay, plan.escenario);   // cada toma desde cero (sin confeti ni restos de la anterior)
                for (int i = 0; i < rep.kinds.Length; i++) arenaView.SetKind(i, rep.kinds[i]);
                arenaView.ResetActors();
                vc.backgroundColor = Scenery.Background(plan.escenario, false); vc.clearFlags = cam.clearFlags;

                float tEnd = rep.frames[rep.frames.Count - 1].t;
                float t0 = Mathf.Clamp(job.desde, 0, tEnd), t1 = job.hasta < 0 ? tEnd : Mathf.Clamp(job.hasta, t0, tEnd);
                int holdFrames = Mathf.RoundToInt(job.espera * plan.fps);
                int playFrames = Mathf.CeilToInt((t1 - t0) / Mathf.Max(0.01f, job.velocidad) * plan.fps);
                int tailFrames = Mathf.RoundToInt(job.cola * plan.fps);
                int total = holdFrames + playFrames + tailFrames;

                string outPath = Path.Combine(outDir, job.id + ".mp4");
                var psi = new ProcessStartInfo(ffmpeg, $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {plan.ancho}x{plan.alto} -r {plan.fps} -i - -vf vflip -c:v libx264 -preset medium -crf 14 -pix_fmt yuv420p -movflags +faststart \"{outPath}\"")
                { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
                var proc = Process.Start(psi);
                var pipe = proc.StandardInput.BaseStream;

                // posicion en pantalla de cada cosa (para rotulos y bocadillos)
                Vector3 Actor(int i) => i < arenaView.actors.Count ? arenaView.actors[i].transform.position + Vector3.up * 0.55f : Vector3.zero;
                var pts = new (string name, Func<Vector3> world)[]
                {
                    ("jimmy", () => Actor(0)),
                    ("rival", () => Actor(1)),
                    ("centro", () => new Vector3(0, arenaView.surfaceY, 0)),
                };
                var side = new System.Text.StringBuilder();
                side.Append($"{{\"id\":\"{job.id}\",\"toma\":\"{job.toma}\",\"camara\":\"{job.camara}\",\"fps\":{plan.fps},\"fotogramas\":{total},\"espera\":{holdFrames},\"reproduccion\":{playFrames},\"velocidad\":{job.velocidad.ToString(CultureInfo.InvariantCulture)},\"desde\":{t0.ToString(CultureInfo.InvariantCulture)},\"resultado\":\"{rep.result}\",\"duracion\":{rep.duration.ToString("0.##", CultureInfo.InvariantCulture)},");
                side.Append("\"formato\":\"por fotograma: t simulado y, por punto, x e y en píxeles desde arriba a la izquierda (-1 si queda detrás de la cámara)\",\"puntos\":[" + string.Join(",", Array.ConvertAll(pts, q => $"\"{q.name}\"")) + "],\"extra\":[\"avance\",\"giro\"],\"datos\":[");

                ArenaController.ShowReplayAt(arenaView, rep, t0, 0, 1);
                bool camInit = false; Vector3 cPos = Vector3.zero; Quaternion cRot = Quaternion.identity; float cFov = 34;
                for (int f = 0; f < total; f++)
                {
                    float t, adt;
                    if (f < holdFrames) { t = t0; adt = 0; }
                    else if (f < holdFrames + playFrames) { t = Mathf.Min(t1, t0 + (f - holdFrames + 1) * fdt * job.velocidad); adt = fdt * job.velocidad; }
                    else { t = t1 >= tEnd - 1e-3f ? tEnd + (f - holdFrames - playFrames + 1) * fdt : t1; adt = t1 >= tEnd - 1e-3f ? fdt : 0; }
                    ArenaController.ShowReplayAt(arenaView, rep, t, adt, Mathf.Max(0.2f, job.velocidad));
                    arenaView.Tick(adt > 0 ? adt : fdt * 0.0001f);
                    if (arenaView.actors.Count > 0) foco.transform.position = arenaView.actors[0].transform.position + Vector3.up * 2.2f;

                    float introK = job.camara == "intro" ? f / (float)Mathf.Max(1, total - 1) : 0;
                    float introJ = job.camara == "presenta" ? f / (float)Mathf.Max(1, total - 1) : 0;
                    var (pos, rot, fov) = job.camara == "presenta" ? Presenta(arenaView, job.zoom, introJ) : StudioCam.Pose(job.camara, arenaView, aspect, job.zoom, introK);
                    (pos, rot) = StudioCam.Orbit(pos, rot, job.giro, job.altura, arenaView.surfaceY);
                    if (!camInit || !job.suave) { cPos = pos; cRot = rot; cFov = fov; camInit = true; }
                    float k = 1 - Mathf.Exp(-fdt * 4f);
                    cPos = Vector3.Lerp(cPos, pos, k); cRot = Quaternion.Slerp(cRot, rot, k); cFov = Mathf.Lerp(cFov, fov, k);
                    vc.transform.SetPositionAndRotation(cPos, cRot); vc.fieldOfView = cFov;

                    yield return new WaitForEndOfFrame();
                    side.Append(f > 0 ? ",[" : "[").Append(t.ToString("0.###", CultureInfo.InvariantCulture));
                    foreach (var q in pts)
                    {
                        var sp = vc.WorldToScreenPoint(q.world());
                        bool ok = sp.z > 0;
                        side.Append(',').Append(ok ? sp.x.ToString("0.#", CultureInfo.InvariantCulture) : "-1").Append(',').Append(ok ? (plan.alto - sp.y).ToString("0.#", CultureInfo.InvariantCulture) : "-1");
                    }
                    {
                        // lo que hace Jimmy (de la repeticion): avance en m/s a lo largo de su rumbo y giro en rad/s
                        var fr = rep.frames; int i0 = ArenaController.FrameIndex(rep, t), i1 = Mathf.Min(i0 + 1, fr.Count - 1);
                        if (i1 == i0 && i0 > 0) i0--;
                        float dts = Mathf.Max(1e-3f, fr[i1].t - fr[i0].t), h = fr[i0].hs[0];
                        float fwd = ((fr[i1].xs[0] - fr[i0].xs[0]) * Mathf.Cos(h) + (fr[i1].ys[0] - fr[i0].ys[0]) * Mathf.Sin(h)) / dts;
                        float dh = Mathf.DeltaAngle(fr[i0].hs[0] * Mathf.Rad2Deg, fr[i1].hs[0] * Mathf.Rad2Deg) * Mathf.Deg2Rad / dts;
                        side.Append(',').Append(fwd.ToString("0.##", CultureInfo.InvariantCulture)).Append(',').Append(dh.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                    side.Append(']');
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, plan.ancho, plan.alto), 0, 0, false);
                    tex.Apply(false);
                    RenderTexture.active = null;
                    var buf = tex.GetRawTextureData<byte>().ToArray();
                    pipe.Write(buf, 0, buf.Length);
                }
                pipe.Flush(); pipe.Close();
                proc.WaitForExit();
                side.Append("]}");
                File.WriteAllText(Path.Combine(outDir, job.id + ".json"), side.ToString());
                Log($"{job.id}: {job.toma} cámara {job.camara} x{job.velocidad} -> {Path.GetFileName(outPath)} ({total / (float)plan.fps:F1} s, código {proc.ExitCode})");
            }
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(outDir, "grabacion.log"), log.ToString());
            Application.Quit(0);
        }
    }
}
