// Grabacion de tomas para los videos (ruta videos/ del proyecto). Sin interfaz y sin tocar las tomas:
//   LaboratorioIAEstudio.exe -videotomas <plan.json>
// El plan dice que tomas (archivos .json del experimento, con las posiciones reales de cada decision) se graban,
// con que camara, desde/hasta que segundo y a que velocidad. Cada toma se reproduce con el sistema de repeticiones
// del juego (el mismo que «Ver la repeticion») a un paso fijo de 1/fps y se graba con su propia camara a 1080x1920
// directamente a ffmpeg. La simulacion no se vuelve a ejecutar: se dibuja exactamente lo que paso.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using LaboratorioIA.RL;
using UnityEngine;
using LaboratorioIA.UI;
using UnityEngine.Rendering.Universal;

namespace LaboratorioIA.Game
{
    [Serializable] public class VideoTakePlan { public string tomas, salida, nivel = "volcan"; public int ancho = 1080, alto = 1920, fps = 30; public VideoTakeJob[] clips; }
    [Serializable] public class VideoTakeJob
    {
        public string id, toma;
        public string camara = "general";     // general | panorama | seguimiento | persecucion | cercana | inicio | roca | salida | cenital
        public float desde = 0, hasta = -1;   // segundos simulados (hasta < 0: hasta el final)
        public float velocidad = 1;           // 1 = tiempo real; > 1 acelerado (se indica en el video)
        public float espera = 0, cola = 1.2f; // segundos quieto antes de empezar / despues del final
        public string copias = "una";         // una | todas (las copias de entrenamiento se ven semitransparentes)
        // ajustes de camara opcionales (0 = el valor de la camara elegida): campo de vision, distancia, altura y
        // desplazamiento del punto mirado (metros; z hacia la salida). Permiten encuadrar sin recompilar el juego.
        public float fov, distancia, altura, mirarX, mirarZ;
    }

    public partial class GameApp
    {
        IEnumerator RecordVideoTakes(string planPath, bool quitAtEnd = true)
        {
            void Fin(int code, string msg)
            {
                if (quitAtEnd) { Application.Quit(code); return; }
                Toast(msg);
            }
            var log = new System.Text.StringBuilder();
            void Log(string s) { log.AppendLine(s); UnityEngine.Debug.Log("[videotomas] " + s); }
            VideoTakePlan plan;
            try { plan = JsonUtility.FromJson<VideoTakePlan>(File.ReadAllText(planPath)); }
            catch (Exception e) { File.WriteAllText(planPath + ".log", "plan ilegible: " + e.Message); Fin(2, "Plan de tomas ilegible: " + e.Message); yield break; }
            string baseDir = Path.GetDirectoryName(Path.GetFullPath(planPath));
            string R(string p) => Path.IsPathRooted(p) ? p : Path.GetFullPath(Path.Combine(baseDir, p));
            string takesDir = R(plan.tomas), outDir = R(plan.salida);
            Directory.CreateDirectory(outDir);
            string ffmpeg = Ffmpeg.Find();
            if (ffmpeg == null) { File.WriteAllText(Path.Combine(outDir, "grabacion.log"), "No se encuentra ffmpeg"); Fin(3, "Para grabar las tomas hace falta ffmpeg"); yield break; }

            if (quitAtEnd) UnityEngine.Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            ClearScreen();
            var progreso = Ui.Text("Grabando tomas para el vídeo…", "toast", hintLayer);
            skipTutorial = true;
            var level = Levels.Volcan();
            session = new Session(CharacterKind.Rata, level, 1);
            screen = Screen.Video;
            foreach (var a in menuAgents) if (a) { Destroy(a.trail.gameObject); Destroy(a.gameObject); }
            menuAgents.Clear();
            rig.ambient = false; rig.userControl = false; rig.enabled = false;
            view.Build(session.level, false);
            run.Bind(session);

            // camara propia (la principal queda apagada): mismo posproceso y fondo que el juego
            var vc = new GameObject("CamaraVideo").AddComponent<Camera>();
            vc.CopyFrom(cam);
            var vd = vc.GetComponent<UniversalAdditionalCameraData>() ?? vc.gameObject.AddComponent<UniversalAdditionalCameraData>();
            vd.renderPostProcessing = true; vd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; vd.antialiasingQuality = AntialiasingQuality.High;
            cam.enabled = false;
            var rt = new RenderTexture(plan.ancho, plan.alto, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            vc.targetTexture = rt; vc.usePhysicalProperties = false;
            var tex = new Texture2D(plan.ancho, plan.alto, TextureFormat.RGB24, false);
            Time.captureFramerate = plan.fps;
            float fdt = 1f / plan.fps;
            yield return null; yield return null;

            // foco suave que sigue al protagonista (separa al sujeto de pruebas del fondo; solo luz, no cambia nada)
            var foco = new GameObject("FocoProtagonista").AddComponent<Light>();
            foco.type = LightType.Point; foco.color = new Color(1f, 0.95f, 0.86f); foco.range = 2.4f; foco.intensity = 2.4f; foco.shadows = LightShadows.None;
            int njob = 0;
            foreach (var job in plan.clips)
            {
                progreso.text = $"Grabando toma {++njob} de {plan.clips.Length}: {job.id} (cámara {job.camara})";
                string takePath = Path.Combine(takesDir, job.toma + ".json");
                if (!File.Exists(takePath)) { Log($"{job.id}: falta la toma {job.toma}"); continue; }
                var rep = LoadTake(File.ReadAllText(takePath), out int copies, out bool test);
                if (rep == null || rep.frames.Count == 0) { Log($"{job.id}: toma vacía"); continue; }
                int start = Mathf.Clamp(Mathf.FloorToInt(job.desde / 0.1f + 1e-4f), 0, rep.frames.Count - 1);
                int end = job.hasta < 0 ? rep.frames.Count - 1 : Mathf.Clamp(Mathf.CeilToInt(job.hasta / 0.1f), start, rep.frames.Count - 1);
                if (start > 0) { rep.frames.RemoveRange(0, start); rep.times.RemoveRange(0, start); end -= start; }
                if (end < rep.frames.Count - 1) { rep.frames.RemoveRange(end + 1, rep.frames.Count - end - 1); rep.times.RemoveRange(end + 1, rep.times.Count - end - 1); }

                run.ClearAgents();
                run.speed = 0;   // quieto durante la espera
                run.PlayReplay(rep);
                for (int i = 0; i < run.agents.Count; i++)
                {
                    bool show = i == 0 || (job.copias == "todas" && !test);
                    run.agents[i].gameObject.SetActive(show); run.agents[i].SetDim(i > 0);
                    if (run.agents[i].trail) run.agents[i].trail.gameObject.SetActive(false);
                }
                var a0 = run.agents.Count > 0 ? run.agents[0].transform : null;
                vc.backgroundColor = cam.backgroundColor; vc.clearFlags = cam.clearFlags;

                string outPath = Path.Combine(outDir, job.id + ".mp4");
                var psi = new ProcessStartInfo(ffmpeg, $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {plan.ancho}x{plan.alto} -r {plan.fps} -i - -vf vflip -c:v libx264 -preset medium -crf 14 -pix_fmt yuv420p -movflags +faststart \"{outPath}\"")
                { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
                var proc = Process.Start(psi);
                var pipe = proc.StandardInput.BaseStream;

                float simDur = rep.times.Count > 1 ? rep.times[rep.times.Count - 1] - rep.times[0] : rep.frames.Count * 0.1f;
                int holdFrames = Mathf.RoundToInt(job.espera * plan.fps);
                int playFrames = Mathf.CeilToInt(simDur / Mathf.Max(0.01f, job.velocidad) * plan.fps);
                int tailFrames = Mathf.RoundToInt(job.cola * plan.fps);
                int total = holdFrames + playFrames + tailFrames;
                var camPose = new CamSmooth();
                // junto al clip: donde se ve cada cosa en cada fotograma (para colocar rotulos y bocadillos encima)
                var lv = session.level;
                var rock = lv.walls.Find(q => q.style == "roca");
                var pts = new (string name, Func<Vector3> world)[]
                {
                    ("pascal", () => a0 ? a0.position + Vector3.up * 0.25f : Vector3.zero),
                    ("inicio", () => LevelView.W(lv.startX, lv.startY)),
                    ("salida", () => LevelView.W(lv.goalX, lv.goalY, 0.2f)),
                    ("lava", () => LevelView.W(lv.lavaX, lv.lavaY)),
                    ("roca", () => rock != null ? LevelView.W(rock.x, rock.y, 0.4f) : Vector3.zero),
                };
                var side = new System.Text.StringBuilder();
                side.Append($"{{\"id\":\"{job.id}\",\"toma\":\"{job.toma}\",\"camara\":\"{job.camara}\",\"fps\":{plan.fps},\"fotogramas\":{total},\"espera\":{holdFrames},\"reproduccion\":{playFrames},\"velocidad\":{job.velocidad.ToString(CultureInfo.InvariantCulture)},\"desde\":{job.desde.ToString(CultureInfo.InvariantCulture)},\"copias_entrenando\":{copies},\"prueba\":{(test ? "true" : "false")},");
                side.Append("\"formato\":\"por fotograma: t simulado y, por punto, x e y en píxeles desde arriba a la izquierda (-1 si queda detrás de la cámara)\",\"puntos\":[" + string.Join(",", Array.ConvertAll(pts, q => $"\"{q.name}\"")) + "],\"datos\":[");
                for (int f = 0; f < total; f++)
                {
                    run.speed = f < holdFrames ? 0f : job.velocidad;
                    // al final se queda en el ultimo fotograma (la repeticion se detendria sola tras 2,2 s)
                    if (f >= holdFrames + playFrames) run.speed = 0f;
                    PlaceVideoCamera(vc, job, a0, session.level, camPose, f == 0, fdt);
                    if (a0) foco.transform.position = a0.position + Vector3.up * 0.9f;
                    yield return new WaitForEndOfFrame();
                    {
                        float tsim = run.ReplayTime;
                        side.Append(f > 0 ? ",[" : "[").Append(tsim.ToString("0.###", CultureInfo.InvariantCulture));
                        foreach (var q in pts)
                        {
                            var sp = vc.WorldToScreenPoint(q.world());
                            bool ok = sp.z > 0;
                            side.Append(',').Append(ok ? sp.x.ToString("0.#", CultureInfo.InvariantCulture) : "-1").Append(',').Append(ok ? (plan.alto - sp.y).ToString("0.#", CultureInfo.InvariantCulture) : "-1");
                        }
                        side.Append(']');
                    }
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, plan.ancho, plan.alto), 0, 0, false);
                    tex.Apply(false);
                    RenderTexture.active = null;
                    var raw = tex.GetRawTextureData<byte>();
                    var buf = raw.ToArray();
                    pipe.Write(buf, 0, buf.Length);
                }
                pipe.Flush(); pipe.Close();
                proc.WaitForExit();
                side.Append("]}");
                File.WriteAllText(Path.Combine(outDir, job.id + ".json"), side.ToString());
                Log($"{job.id}: {job.toma} cámara {job.camara} x{job.velocidad} -> {Path.GetFileName(outPath)} ({total / (float)plan.fps:F1} s, código {proc.ExitCode})");
                run.Stop();
            }
            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(outDir, "grabacion.log"), log.ToString());
            if (quitAtEnd) { Application.Quit(0); yield break; }
            // desde el menu: se deja todo como estaba
            progreso.RemoveFromHierarchy();
            vc.targetTexture = null; Destroy(vc.gameObject); rt.Release(); Destroy(tex);
            cam.enabled = true; rig.enabled = true; rig.userControl = true;
            run.ClearAgents(); run.Stop();
            ShowMenu();
            Toast($"Tomas grabadas en {outDir}");
        }

        class CamSmooth { public Vector3 pos, look, last; public bool has; }

        /// Camaras del video (vertical 9:16). En la simulacion "y" es el eje Z del mundo.
        static void PlaceVideoCamera(Camera c, VideoTakeJob job, Transform target, LevelDef l, CamSmooth s, bool snap, float dt)
        {
            string mode = job.camara;
            Vector3 p = target ? target.position : Vector3.zero;
            Vector3 fwd = target ? Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 pos, look; float fov;
            switch (mode)
            {
                case "seguimiento": pos = p + new Vector3(0, 6.2f, -3.4f); look = p + new Vector3(0, 0, 0.9f); fov = 50; break;
                case "panorama": pos = LevelView.W(-1.5f, -l.halfY - 10f, 7.5f); look = LevelView.W(0.5f, l.halfY * 0.4f, 0f); fov = 62; break;   // plano de situacion: laberinto, lago, crater y volcan
                case "persecucion": pos = p + new Vector3(0, 3.5f, -2.7f); look = p + new Vector3(0, 0, 0.6f); fov = 50; break;   // carrera: cerca y siempre con el norte arriba
                case "cercana": pos = p - fwd * 1.5f + Vector3.up * 1.15f; look = p + fwd * 0.8f + Vector3.up * 0.15f; fov = 48; break;
                case "inicio": pos = LevelView.W(l.startX, l.startY + 1.9f, 0.85f); look = LevelView.W(l.startX, l.startY, 0.18f); fov = 40; break;
                case "roca":
                {
                    var r = l.walls.Find(q => q.style == "roca");
                    var rp = r != null ? LevelView.W(r.x, r.y) : Vector3.zero;
                    pos = rp + new Vector3(1.2f, 1.3f, 2.2f); look = rp + new Vector3(-0.3f, 0.25f, 0); fov = 42; break;
                }
                case "salida": pos = LevelView.W(l.goalX - 1.3f, l.goalY - 2.6f, 2.0f); look = LevelView.W(l.goalX, l.goalY, 0.3f); fov = 46; break;
                case "cenital":
                {
                    fov = 50; float d = (l.halfY + 0.9f) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
                    look = new Vector3(0, 0, 0); pos = new Vector3(0, d, -0.01f); break;
                }
                default:   // general: todo el laberinto, un poco inclinado, en la parte central-alta del video
                {          // (abajo quedan los subtitulos y arriba los rotulos)
                    fov = job.fov > 0 ? job.fov : 40; float d = job.distancia > 0 ? job.distancia : 34f;
                    look = new Vector3(job.mirarX, 0, job.mirarZ != 0 ? job.mirarZ : -2.2f);
                    pos = look + new Vector3(0, d * 0.93f, -d * 0.36f); break;   // unos 69 grados de inclinacion
                }
            }
            if (mode != "general")
            {
                if (job.fov > 0) fov = job.fov;
                var off = new Vector3(job.mirarX, 0, job.mirarZ);
                look += off; pos += off;
                if (job.distancia > 0) pos = look + (pos - look).normalized * job.distancia;
                if (job.altura != 0) pos.y += job.altura;
            }
            // si el personaje salta (la repeticion lo coloca en su sitio al empezar), la camara salta con el: sin barrido
            if (s.has && (p - s.last).sqrMagnitude > 0.25f) snap = true;
            s.last = p; s.has = true;
            bool follow = mode == "seguimiento" || mode == "persecucion" || mode == "cercana";
            float k = snap || !follow ? 1f : 1f - Mathf.Exp(-dt * (mode == "cercana" ? 5f : 3.5f));
            s.pos = Vector3.Lerp(s.pos, pos, k); s.look = Vector3.Lerp(s.look, look, k);
            c.transform.position = s.pos;
            c.transform.rotation = Quaternion.LookRotation(s.look - s.pos, mode == "cenital" ? Vector3.forward : Vector3.up);
            c.fieldOfView = fov;
        }

        /// Lee una toma del experimento: {"copias":n,"prueba":b,...,"fotogramas":[[t,r,x,y,rumbo,v,w,estado,...],...]}.
        static LabReplay LoadTake(string json, out int copies, out bool test)
        {
            copies = (int)Num(json, "\"copias\":"); test = json.Contains("\"prueba\":true");
            int i = json.IndexOf("\"fotogramas\":[", StringComparison.Ordinal);
            var rep = new LabReplay { agents = Math.Max(1, copies), test = test, attempt = (int)Num(json, "\"intento\":") };
            if (i < 0) return rep;
            i += "\"fotogramas\":[".Length;
            while (i < json.Length)
            {
                int a = json.IndexOf('[', i); if (a < 0) break;
                int b = json.IndexOf(']', a);
                var parts = json.Substring(a + 1, b - a - 1).Split(',');
                var v = new float[parts.Length];
                for (int k = 0; k < parts.Length; k++) v[k] = float.Parse(parts[k], CultureInfo.InvariantCulture);
                // formato de la toma: t, reservado, y 6 valores por copia; LabReplay: luz y 6 valores por copia
                var f = new float[1 + (v.Length - 2)];
                f[0] = 0; Array.Copy(v, 2, f, 1, v.Length - 2);
                rep.frames.Add(f); rep.times.Add(v[0]);
                i = b + 1;
                if (i < json.Length && json[i] == ']') break;
            }
            return rep;
        }

        static double Num(string json, string key)
        {
            int i = json.IndexOf(key, StringComparison.Ordinal); if (i < 0) return 0;
            i += key.Length; int j = i;
            while (j < json.Length && (char.IsDigit(json[j]) || json[j] == '-' || json[j] == '.')) j++;
            return double.TryParse(json.Substring(i, j - i), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        }
    }
}
