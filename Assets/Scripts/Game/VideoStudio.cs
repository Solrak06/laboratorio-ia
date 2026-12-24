// Estudio de video: monta repeticiones REALES (grabadas de la simulacion) con camaras, recortes, velocidad,
// filtros y rotulos, y exporta a MP4 (ffmpeg) o a secuencia PNG. Las tomas originales se guardan antes de editar
// y nunca se modifican: el montaje solo cambia como se muestran (camara, ritmo), no lo que paso.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LaboratorioIA.Game
{
    [Serializable]
    public class VideoClip
    {
        [NonSerialized] public ArenaReplay rep;
        public string takeId;                 // toma original (archivo .rep en la carpeta de tomas)
        public bool include = true;
        public float tIn, tOut = -1;          // recorte en segundos de simulacion (tOut<0 = hasta el final)
        public float speed = 1f;              // 0,25 = camara lenta
        public string cam = "general";        // general | tres-cuartos | jimmy | rival | seguimiento
        public float zoom = 1f;
        public bool intro;                    // presentacion del rival antes de la partida
        public bool slowmoEnd;                // repite el final a camara lenta
        public float TOut => tOut < 0 || rep == null ? (rep != null && rep.frames.Count > 0 ? rep.frames[rep.frames.Count - 1].t : 0) : tOut;
    }

    /// Corte de camara en la linea de tiempo: desde 't' (s del video) se usa esta camara.
    [Serializable]
    public class CamKey
    {
        public float t;
        public string mode = "general";
        public float zoom = 1f, yaw, pitch;   // giro alrededor del punto mirado y cambio de altura (grados)
        public bool smooth;                   // false = corte seco, true = transicion suave
    }

    [Serializable]
    public class VideoProject
    {
        public string title = "";
        public bool continuous;               // grabacion continua: las partidas seguidas, sin presentaciones ni repeticiones
        public List<CamKey> camKeys = new List<CamKey>();
        public string id = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        public List<VideoClip> clips = new List<VideoClip>();
        public string filter = "ninguno";     // ninguno | byn | sepia | contraste | frio | calido | cine
        public string aspect = "9:16";        // 9:16 (1080x1920) | 16:9 (1920x1080) | 1:1 (1080x1080)
        public bool clean = true;             // modo limpio: sin rotulos
        public bool ovRival = true, ovResult = true, ovStage = true, ovMeta;
        public int fps = 30;
        public string scenario = "laboratorio";

        public Vector2Int Resolution => aspect == "16:9" ? new Vector2Int(1920, 1080) : aspect == "1:1" ? new Vector2Int(1080, 1080) : new Vector2Int(1080, 1920);
        public float Aspect => Resolution.x / (float)Resolution.y;
    }

    /// Un tramo de la linea de tiempo del montaje.
    public struct Segment
    {
        public int clip; public string kind;   // intro | partida | final | lento
        public float start, duration;          // en el video (s)
        public float t0, rate;                 // instante de la repeticion al empezar y segundos de repeticion por segundo de video
    }

    public static class VideoTimeline
    {
        public const float IntroLen = 2.6f, HoldLen = 1.6f, SlowLen = 2.4f, SlowRate = 0.33f, ContinuousHold = 0.9f;

        public static List<Segment> Build(VideoProject p)
        {
            var segs = new List<Segment>(); float t = 0;
            for (int i = 0; i < p.clips.Count; i++)
            {
                var c = p.clips[i];
                if (!c.include || c.rep == null || c.rep.frames.Count < 2) continue;
                float a = Mathf.Max(0, c.tIn), b = Mathf.Max(a + 0.1f, c.TOut);
                if (p.continuous)
                {
                    // como se vio en el juego: la partida y la breve pausa del resultado, una detras de otra
                    float dc = (b - a) / Mathf.Max(0.05f, c.speed);
                    segs.Add(new Segment { clip = i, kind = "partida", start = t, duration = dc, t0 = a, rate = c.speed }); t += dc;
                    if (b >= c.rep.frames[c.rep.frames.Count - 1].t - 0.01f) { segs.Add(new Segment { clip = i, kind = "final", start = t, duration = ContinuousHold, t0 = b, rate = 1 }); t += ContinuousHold; }
                    continue;
                }
                if (c.intro) { segs.Add(new Segment { clip = i, kind = "intro", start = t, duration = IntroLen, t0 = a, rate = 0 }); t += IntroLen; }
                float d = (b - a) / Mathf.Max(0.05f, c.speed);
                segs.Add(new Segment { clip = i, kind = "partida", start = t, duration = d, t0 = a, rate = c.speed }); t += d;
                bool reachesEnd = b >= c.rep.frames[c.rep.frames.Count - 1].t - 0.01f;
                if (reachesEnd) { segs.Add(new Segment { clip = i, kind = "final", start = t, duration = HoldLen, t0 = b, rate = 1 }); t += HoldLen; }
                if (c.slowmoEnd)
                {
                    float s0 = Mathf.Max(a, b - SlowLen * SlowRate * 2.2f);
                    float dur = (b - s0) / SlowRate;
                    segs.Add(new Segment { clip = i, kind = "lento", start = t, duration = dur + 0.8f, t0 = s0, rate = SlowRate }); t += dur + 0.8f;
                }
            }
            return segs;
        }

        public static float Total(List<Segment> s) => s.Count == 0 ? 0 : s[s.Count - 1].start + s[s.Count - 1].duration;

        public static int Find(List<Segment> s, float t)
        {
            for (int i = 0; i < s.Count; i++) if (t < s[i].start + s[i].duration) return i;
            return s.Count - 1;
        }
    }

    /// Camaras virtuales calculadas a partir del estado de la repeticion (no dependen de la camara del juego).
    public static class StudioCam
    {
        public static readonly (string id, string name)[] Modes =
        {
            ("general", "General (todo el ring)"), ("tres-cuartos", "Tres cuartos (baja)"), ("jimmy", "Primer plano de Jimmy"),
            ("rival", "Primer plano del rival"), ("seguimiento", "Seguimiento (los dos)"), ("cenital", "Cenital (desde arriba)"),
            ("lateral", "Lateral (a ras de suelo)"), ("detras", "Detrás de Jimmy"),
        };

        /// Aplica giro (yaw) y altura (pitch) alrededor del punto al que mira la camara.
        public static (Vector3 pos, Quaternion rot) Orbit(Vector3 pos, Quaternion rot, float yaw, float pitch, float groundY)
        {
            if (Mathf.Abs(yaw) < 0.01f && Mathf.Abs(pitch) < 0.01f) return (pos, rot);
            var fwd = rot * Vector3.forward;
            float d = fwd.y < -0.05f ? (pos.y - groundY) / -fwd.y : 6f;
            d = Mathf.Clamp(d, 1f, 80f);
            var target = pos + fwd * d;
            var off = pos - target;
            off = Quaternion.AngleAxis(yaw, Vector3.up) * off;
            var right = Vector3.Cross(Vector3.up, off).normalized;
            var e = Mathf.Asin(Mathf.Clamp(off.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            float ne = Mathf.Clamp(e + pitch, 3f, 89f);
            off = Quaternion.AngleAxis(ne - e, right) * off;
            if (off.y + target.y < groundY + 0.15f) off.y = groundY + 0.15f - target.y;
            var np = target + off;
            return (np, Quaternion.LookRotation(target - np));
        }

        public static (Vector3 pos, Quaternion rot, float fov) Pose(string mode, ArenaView v, float aspect, float zoom, float introK)
        {
            var L = v.layout;
            float R = L != null && L.IsSumo ? ArenaView.RingVisualRadius * L.ringRadius / 3f : Mathf.Max(L?.halfX ?? 5, L?.halfY ?? 5);
            Vector3 p0 = v.actors.Count > 0 ? v.actors[0].transform.position : Vector3.zero;
            Vector3 p1 = v.actors.Count > 1 ? v.actors[1].transform.position : p0 + Vector3.forward;
            float fov = 34f;
            float tanV = Mathf.Tan(fov * Mathf.Deg2Rad / 2), tanH = tanV * aspect;
            zoom = Mathf.Max(0.3f, zoom);
            switch (mode)
            {
                case "intro":
                {
                    // orbita lenta alrededor del rival
                    float ang = Mathf.Lerp(-35f, 25f, introK) * Mathf.Deg2Rad;
                    var toJ = (p0 - p1); toJ.y = 0; if (toJ.sqrMagnitude < 1e-4f) toJ = Vector3.back; toJ.Normalize();
                    var dir = Quaternion.Euler(0, ang * Mathf.Rad2Deg, 0) * toJ;
                    var target = p1 + Vector3.up * 0.45f;
                    float d = 2.1f / zoom;
                    var pos = target + dir * d + Vector3.up * 0.55f;
                    return (pos, Quaternion.LookRotation(target - pos), 30f);
                }
                case "tres-cuartos":
                {
                    var mid = (p0 + p1) * 0.5f; mid.y = v.surfaceY + 0.35f;
                    float sep = Vector3.Distance(p0, p1);
                    if (aspect < 1f)
                    {
                        // vertical: la pareja se coloca en profundidad (mirando desde detras de Jimmy, girado 30 grados)
                        var dir = p1 - p0; dir.y = 0; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward; dir.Normalize();
                        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + 30f;
                        var rotV = Quaternion.Euler(30f, yaw, 0);
                        float dv = Mathf.Max(3.5f, (sep * 0.5f + 1.6f) / tanV) / zoom;
                        return (mid - rotV * Vector3.forward * dv, rotV, fov);
                    }
                    var center = Vector3.Lerp(new Vector3(0, mid.y, 0), mid, 0.6f);
                    var rot = Quaternion.Euler(26f, 35f, 0);
                    float d = Mathf.Max(R * 0.95f / tanH, R * 0.75f / tanV) / zoom;
                    return (center - rot * Vector3.forward * d, rot, fov);
                }
                case "jimmy":
                case "rival":
                {
                    var me = mode == "jimmy" ? p0 : p1; var other = mode == "jimmy" ? p1 : p0;
                    var dir = me - other; dir.y = 0; if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back; dir.Normalize();
                    var side = Vector3.Cross(Vector3.up, dir);
                    var target = Vector3.Lerp(me, other, 0.25f) + Vector3.up * 0.4f;
                    float d = 2.4f / zoom;
                    var pos = me + dir * d * 0.75f + side * d * 0.45f + Vector3.up * 0.9f;
                    return (pos, Quaternion.LookRotation(target - pos), 32f);
                }
                case "cenital":
                {
                    var rot = Quaternion.Euler(88f, 0f, 0);
                    float d = Mathf.Max(R * 1.1f / tanH, R * 1.1f / tanV) / zoom;
                    return (new Vector3(0, v.surfaceY, 0) - rot * Vector3.forward * d, rot, fov);
                }
                case "lateral":
                {
                    var mid = (p0 + p1) * 0.5f; mid.y = v.surfaceY + 0.3f;
                    var center = Vector3.Lerp(new Vector3(0, mid.y, 0), mid, 0.5f);
                    var rot = Quaternion.Euler(10f, 90f, 0);
                    float d = Mathf.Max(R * 1.05f / tanH, 3f) / zoom;
                    return (center - rot * Vector3.forward * d, rot, fov);
                }
                case "detras":
                {
                    var fwdJ = v.actors.Count > 0 ? v.actors[0].transform.forward : Vector3.forward;
                    if (v.actors.Count > 0 && v.actors[0].model != null) fwdJ = v.actors[0].model.forward;
                    fwdJ.y = 0; if (fwdJ.sqrMagnitude < 1e-4f) fwdJ = Vector3.forward; fwdJ.Normalize();
                    var target = p0 + fwdJ * 1.5f + Vector3.up * 0.3f;
                    var pos = p0 - fwdJ * (2.6f / zoom) + Vector3.up * (1.3f / zoom + 0.3f);
                    return (pos, Quaternion.LookRotation(target - pos), 38f);
                }
                case "seguimiento":
                {
                    var mid = (p0 + p1) * 0.5f;
                    float sep = Vector3.Distance(p0, p1);
                    var rot = Quaternion.Euler(40f, 20f, 0);
                    float d = Mathf.Max(3.2f, (sep * 0.5f + 1.4f) / tanH) / zoom;
                    return (mid + Vector3.up * 0.3f - rot * Vector3.forward * d, rot, fov);
                }
                default:
                {
                    // general: todo el ring visible desde arriba en diagonal
                    // en vertical se mira mas desde arriba y se permite recortar un poco los lados del ring
                    var rot = Quaternion.Euler(aspect < 1f ? 64f : 54f, 0f, 0);
                    float d = (aspect < 1f ? Mathf.Max(R * 0.82f / tanH, R * 0.9f / tanV) : Mathf.Max(R * 1.08f / tanH, R * 0.9f / tanV)) / zoom;
                    return (new Vector3(0, v.surfaceY, 0) - rot * Vector3.forward * d, rot, fov);
                }
            }
        }
    }

    /// Filtros de imagen del estudio (posproceso URP en un volumen propio; se aplican igual en la vista previa y al exportar).
    public class StudioFilters
    {
        Volume vol; ColorAdjustments ca; Vignette vg; FilmGrain fg;
        public static readonly (string id, string name)[] All =
        {
            ("ninguno", "Sin filtro"), ("byn", "Blanco y negro"), ("sepia", "Sepia"), ("contraste", "Alto contraste"),
            ("frio", "Frio"), ("calido", "Calido"), ("cine", "Cine (vineta y grano)"),
        };

        public void Ensure()
        {
            if (vol != null) return;
            var go = new GameObject("FiltrosEstudio");
            vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 50;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            ca = prof.Add<ColorAdjustments>(true); vg = prof.Add<Vignette>(true); fg = prof.Add<FilmGrain>(true);
            vol.sharedProfile = prof;
            Apply("ninguno");
        }

        public void Apply(string id)
        {
            Ensure();
            ca.active = id != "ninguno"; vg.active = id == "cine" || id == "sepia" || id == "byn"; fg.active = id == "cine";
            ca.saturation.Override(id == "byn" || id == "sepia" ? -100f : id == "contraste" ? 25f : id == "cine" ? -15f : 0f);
            ca.contrast.Override(id == "contraste" ? 45f : id == "byn" ? 18f : id == "cine" ? 15f : 0f);
            ca.colorFilter.Override(id == "sepia" ? new Color(1f, 0.86f, 0.66f) : id == "frio" ? new Color(0.86f, 0.95f, 1.08f) : id == "calido" ? new Color(1.08f, 0.96f, 0.84f) : Color.white);
            ca.postExposure.Override(0f);
            vg.intensity.Override(id == "cine" ? 0.38f : 0.25f); vg.smoothness.Override(0.45f);
            fg.type.Override(FilmGrainLookup.Medium1); fg.intensity.Override(0.35f);
        }

        public void Off() { if (vol != null) Apply("ninguno"); }
    }

    /// Busca ffmpeg (PATH, WinGet, junto al juego). Sin ffmpeg se exporta una secuencia PNG.
    public static class Ffmpeg
    {
        public static string Find()
        {
            var cands = new List<string>();
            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var d in path.Split(Path.PathSeparator)) if (!string.IsNullOrWhiteSpace(d)) cands.Add(Path.Combine(d.Trim(), "ffmpeg.exe"));
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            cands.Add(Path.Combine(local, "Microsoft", "WinGet", "Links", "ffmpeg.exe"));
            cands.Add(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "ffmpeg", "ffmpeg.exe"));
            foreach (var c in cands) { try { if (File.Exists(c)) return c; } catch { } }
            // instalaciones de WinGet sin enlace
            try
            {
                var pk = Path.Combine(local, "Microsoft", "WinGet", "Packages");
                if (Directory.Exists(pk)) { var f = Directory.GetFiles(pk, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault(); if (f != null) return f; }
            }
            catch { }
            return null;
        }
    }
}
