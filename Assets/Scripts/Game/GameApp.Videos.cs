// Ruta «Videos» del menu de inicio: cada video es una recopilacion (carpeta en videos/ del proyecto) con su guion,
// su experimento real, las tomas grabadas por el juego y las animaciones. Desde aqui se graban las tomas (dentro
// del propio juego) y se lanza el montaje (node videos/_motor/montar.mjs), que hace la voz, la mezcla y el render.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using LaboratorioIA.UI;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        /// Carpeta videos/ del proyecto (junto al ejecutable de la raiz, o tres niveles por encima de app/estudio/Build).
        static string VideosRoot()
        {
            string exeDir = Path.GetDirectoryName(Application.dataPath) ?? ".";
            foreach (var c in new[] { Path.Combine(exeDir, "videos"), Path.GetFullPath(Path.Combine(exeDir, "..", "..", "..", "videos")), Path.GetFullPath(Path.Combine(exeDir, "..", "videos")) })
                if (Directory.Exists(Path.Combine(c, "_motor"))) return c;
            return null;
        }

        public void ShowVideos()
        {
            var m = Modal("Vídeos", wide: true);
            string root = VideosRoot();
            if (root == null) { EmptyState(m, "No encuentro la carpeta vídeos/", "Debe estar junto al juego, con su motor en vídeos/_motor."); return; }
            Ui.Text("Cada vídeo es una recopilación: un experimento real, las tomas que graba el juego y las animaciones que explican lo que pasa. El montaje (voz, música y render) lo hace vídeos/_motor/montar.mjs.", "t-small", m).style.marginBottom = 12;
            var list = new ScrollView(); list.AddToClassList("scroll"); list.style.maxHeight = 520; m.Add(list);
            var dirs = Directory.GetDirectories(root).Where(d => !Path.GetFileName(d).StartsWith("_") && File.Exists(Path.Combine(d, "guion.json"))).OrderBy(d => d).ToList();
            if (dirs.Count == 0) EmptyState(list, "Aún no hay vídeos", "Crea uno con «Nuevo vídeo».");
            foreach (var d in dirs)
            {
                string id = Path.GetFileName(d);
                string guion = File.ReadAllText(Path.Combine(d, "guion.json"));
                string titulo = Regex.Match(guion, "\"titulo\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
                string planPath = Path.Combine(d, "tomas.plan.json");
                int total = File.Exists(planPath) ? Regex.Matches(File.ReadAllText(planPath), "\"toma\"\\s*:").Count : 0;
                int hechas = Directory.Exists(Path.Combine(d, "clips")) ? Directory.GetFiles(Path.Combine(d, "clips"), "*.mp4").Length : 0;
                bool exp = File.Exists(Path.Combine(d, "experimento", "datos.json"));
                string final = Path.Combine(d, "salida", id + ".mp4");

                var row = Ui.El("list-row", list);
                var col = Ui.El("col fill", row);
                Ui.Text(string.IsNullOrEmpty(titulo) ? id : titulo, "t-h3", col);
                Ui.Text($"{id} · experimento {(exp ? "listo" : "pendiente")} · tomas {hechas}/{total} · vídeo {(File.Exists(final) ? "montado" : "sin montar")}", "t-small", col);
                if (File.Exists(planPath))
                    Ui.Btn("Grabar tomas", () => { CloseModal(); StartCoroutine(RecordVideoTakes(planPath, quitAtEnd: false)); }, "btn", null, row).style.marginRight = 8;
                Ui.Btn("Montar vídeo", () => LaunchMontage(root, d), "btn btn-primary", null, row).style.marginRight = 8;
                if (File.Exists(final))
                {
                    string t = string.IsNullOrEmpty(titulo) ? id : titulo;
                    Ui.Btn("Ver", () => PlayVideo(final, t), "btn btn-teal", "icono_play", row).style.marginRight = 8;
                }
                Ui.Btn("Carpeta", () => Application.OpenURL(new Uri(d + Path.DirectorySeparatorChar).AbsoluteUri), "btn", null, row);
            }
            var bottom = Ui.El("row", m); bottom.style.marginTop = 12; bottom.style.justifyContent = Justify.FlexEnd;
            Ui.Btn("Nuevo vídeo", () => { var nd = NewVideoFolder(root); if (nd != null) { Toast("Creado " + Path.GetFileName(nd)); ShowVideos(); } }, "btn", "icono_mas", bottom);
        }

        /// Copia la plantilla (videos/_plantilla) en la siguiente carpeta numerada.
        static string NewVideoFolder(string root)
        {
            string tpl = Path.Combine(root, "_plantilla"); if (!Directory.Exists(tpl)) return null;
            int n = Directory.GetDirectories(root).Select(d => Regex.Match(Path.GetFileName(d), "^(\\d{3})")).Where(x => x.Success).Select(x => int.Parse(x.Groups[1].Value)).DefaultIfEmpty(0).Max() + 1;
            string dst = Path.Combine(root, $"{n:D3}-nuevo");
            foreach (var f in Directory.GetFiles(tpl, "*", SearchOption.AllDirectories))
            {
                var to = Path.Combine(dst, f.Substring(tpl.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(f, to);
            }
            return dst;
        }

        /// Reproductor dentro del juego (VideoPlayer -> RenderTexture -> fondo de un elemento 9:16). Se destruye al cerrar.
        void PlayVideo(string path, string title)
        {
            var m = Modal(title);
            var go = new GameObject("ReproductorVideo");
            var vp = go.AddComponent<VideoPlayer>();
            var rt = new RenderTexture(1080, 1920, 0, RenderTextureFormat.ARGB32);
            vp.playOnAwake = false; vp.source = VideoSource.Url; vp.url = path; vp.isLooping = false;
            vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = rt;
            vp.audioOutputMode = VideoAudioOutputMode.Direct;

            var screen = Ui.El(null, m);
            screen.style.width = 342; screen.style.height = 608; screen.style.alignSelf = Align.Center;
            screen.style.backgroundColor = Color.black; screen.style.backgroundImage = Background.FromRenderTexture(rt);
            var bar = Ui.El(null, m); bar.style.height = 6; bar.style.marginTop = 8; bar.style.backgroundColor = new Color(1, 1, 1, 0.15f);
            var fill = Ui.El(null, bar); fill.style.height = Length.Percent(100); fill.style.width = Length.Percent(0); fill.style.backgroundColor = new Color(0.2f, 0.85f, 0.95f);
            var row = Ui.El("row", m); row.style.marginTop = 10; row.style.alignItems = Align.Center;
            Button playBtn = null;
            playBtn = Ui.Btn("Pausa", () => { if (vp.isPlaying) { vp.Pause(); playBtn.text = "Reproducir"; } else { vp.Play(); playBtn.text = "Pausa"; } }, "btn btn-primary", null, row);
            playBtn.style.marginRight = 8;
            Ui.Btn("Desde el principio", () => { vp.time = 0; vp.Play(); playBtn.text = "Pausa"; }, "btn", null, row).style.marginRight = 8;
            Ui.Btn("Abrir fuera", () => Application.OpenURL(new Uri(path).AbsoluteUri), "btn", null, row);
            var clock = Ui.Text("Cargando…", "t-small", row); clock.style.marginLeft = 12;
            // saltar a un punto pulsando la barra
            bar.RegisterCallback<PointerDownEvent>(e => { if (vp.length > 0) { vp.time = vp.length * Mathf.Clamp01(e.localPosition.x / bar.resolvedStyle.width); } });

            string Mmss(double s) => $"{(int)(s / 60)}:{(int)(s % 60):00}";
            var tick = screen.schedule.Execute(() =>
            {
                if (!vp.isPrepared) return;
                clock.text = $"{Mmss(vp.time)} / {Mmss(vp.length)}";
                fill.style.width = Length.Percent((float)(100 * vp.time / Math.Max(0.01, vp.length)));
                if (!vp.isPlaying && vp.time >= vp.length - 0.1) playBtn.text = "Reproducir";
            }).Every(100);
            vp.errorReceived += (_, msg) => clock.text = "No se pudo reproducir: " + msg;
            vp.prepareCompleted += p => p.Play();
            vp.Prepare();
            // al cerrar el modal (o abrir otro) se libera todo
            screen.RegisterCallback<DetachFromPanelEvent>(_ => { tick.Pause(); if (vp) vp.Stop(); Destroy(go); rt.Release(); Destroy(rt); });
        }

        /// Abre una consola con el montaje (se ve el progreso; necesita Node y ffmpeg).
        void LaunchMontage(string root, string dir)
        {
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", $"/k node \"{Path.Combine(root, "_motor", "montar.mjs")}\" \"{dir}\"") { UseShellExecute = true, WorkingDirectory = root };
                Process.Start(psi);
                Toast("Montaje lanzado en otra ventana");
            }
            catch (Exception e) { Toast("No se pudo lanzar el montaje: " + e.Message); }
        }
    }
}
