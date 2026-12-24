// Guardado local: niveles (JSON), cerebros (binario), sesiones (JSON) y ajustes (PlayerPrefs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaboratorioIA.RL;
using UnityEngine;

namespace LaboratorioIA.Game
{
    [Serializable]
    public class SessionSave
    {
        public string id, title, levelFile, savedAt;
        public CharacterKind character;
        public int trainingAttempts, testAttempts, consecutiveTestSuccesses, goalReachedAtAttempt = -1;
        public bool goalReached;
        public List<AttemptLog> history = new List<AttemptLog>();
    }

    [Serializable] class SessionIndex { public List<string> ids = new List<string>(); public string last; }

    public static class Store
    {
        /// Carpeta de datos. "-datadir <ruta>" la cambia (las pruebas automaticas no tocan los datos del usuario).
        public static string RootOverride;
        public static string Root => RootOverride ?? Path.Combine(Application.persistentDataPath, "LaboratorioIA");
        static string LevelsDir => Dir("niveles");
        static string SessionsDir => Dir("experimentos");

        static string Dir(string name) { var d = Path.Combine(Root, name); Directory.CreateDirectory(d); return d; }

        static void WriteAtomic(string path, byte[] data)
        {
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        static string Slug(string s)
        {
            var chars = s.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
            var r = new string(chars).Trim('-');
            return string.IsNullOrEmpty(r) ? "nivel" : r;
        }

        // ---------------------------------------------------------------- niveles
        public static string SaveLevel(LevelDef l, string fileName = null)
        {
            fileName ??= Slug(l.name) + ".json";
            WriteAtomic(Path.Combine(LevelsDir, fileName), System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(l, true)));
            return fileName;
        }

        public static LevelDef LoadLevel(string fileName)
        {
            var p = Path.Combine(LevelsDir, fileName);
            return File.Exists(p) ? JsonUtility.FromJson<LevelDef>(File.ReadAllText(p)) : null;
        }

        public static List<(string file, LevelDef level, DateTime modified)> ListLevels()
        {
            var r = new List<(string, LevelDef, DateTime)>();
            foreach (var f in Directory.GetFiles(LevelsDir, "*.json"))
            {
                try { r.Add((Path.GetFileName(f), JsonUtility.FromJson<LevelDef>(File.ReadAllText(f)), File.GetLastWriteTime(f))); }
                catch (Exception e) { Debug.LogWarning($"Nivel ilegible {f}: {e.Message}"); }
            }
            return r.OrderByDescending(x => x.Item3).ToList();
        }

        public static void DeleteLevel(string fileName) { var p = Path.Combine(LevelsDir, fileName); if (File.Exists(p)) File.Delete(p); }

        // ---------------------------------------------------------------- sesiones (experimento = nivel + personaje + cerebro + historial)
        public static void SaveSession(SessionSave s, Session live)
        {
            s.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            s.trainingAttempts = live.trainingAttempts; s.testAttempts = live.testAttempts;
            s.consecutiveTestSuccesses = live.consecutiveTestSuccesses;
            s.goalReached = live.goalReached; s.goalReachedAtAttempt = live.goalReachedAtAttempt;
            s.history = live.history.ToList();
            s.levelFile ??= "exp-" + s.id + "-nivel.json";
            SaveLevel(live.level, s.levelFile);
            WriteAtomic(Path.Combine(SessionsDir, s.id + ".json"), System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(s, true)));
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms)) live.learner.Write(bw);
                WriteAtomic(Path.Combine(SessionsDir, s.id + ".cerebro"), ms.ToArray());
            }
            var idx = Index();
            if (!idx.ids.Contains(s.id)) idx.ids.Add(s.id);
            idx.last = s.id;
            WriteAtomic(Path.Combine(SessionsDir, "indice.json"), System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(idx)));
        }

        static SessionIndex Index()
        {
            var p = Path.Combine(SessionsDir, "indice.json");
            try { return File.Exists(p) ? JsonUtility.FromJson<SessionIndex>(File.ReadAllText(p)) : new SessionIndex(); }
            catch { return new SessionIndex(); }
        }

        /// ¿Hay algo guardado con el laboratorio de antes? Quien estrena el programa no tiene por qué ver ese enlace.
        public static bool HayAntiguos => new[] { SessionsDir, LevelsDir }.Any(d => Directory.Exists(d) && Directory.EnumerateFiles(d, "*.json").Any());
        public static string LastSessionId() { var i = Index(); return i.last != null && File.Exists(Path.Combine(SessionsDir, i.last + ".json")) ? i.last : null; }

        public static List<SessionSave> ListSessions()
        {
            var r = new List<SessionSave>();
            foreach (var f in Directory.GetFiles(SessionsDir, "*.json"))
            {
                if (f.EndsWith("indice.json")) continue;
                try { r.Add(JsonUtility.FromJson<SessionSave>(File.ReadAllText(f))); } catch { }
            }
            return r.OrderByDescending(s => s.savedAt).ToList();
        }

        /// Reconstruye una sesion guardada (incluido el cerebro). Devuelve null y un error si algo falla.
        public static (SessionSave save, Session live, string error) LoadSession(string id)
        {
            try
            {
                var s = JsonUtility.FromJson<SessionSave>(File.ReadAllText(Path.Combine(SessionsDir, id + ".json")));
                var level = LoadLevel(s.levelFile) ?? Levels.MetaAbierta();
                var live = new Session(s.character, level, 1234);
                using (var br = new BinaryReader(File.OpenRead(Path.Combine(SessionsDir, id + ".cerebro")))) live.learner.Read(br);
                live.trainingAttempts = s.trainingAttempts; live.testAttempts = s.testAttempts;
                live.consecutiveTestSuccesses = s.consecutiveTestSuccesses;
                live.goalReached = s.goalReached; live.goalReachedAtAttempt = s.goalReachedAtAttempt;
                live.history.AddRange(s.history);
                return (s, live, null);
            }
            catch (Exception e) { return (null, null, e.Message); }
        }

        public static void DeleteSession(string id)
        {
            foreach (var ext in new[] { ".json", ".cerebro" })
            {
                var p = Path.Combine(SessionsDir, id + ext); if (File.Exists(p)) File.Delete(p);
            }
        }
    }

    /// Ajustes persistentes. Cada opcion tiene efecto real en el programa.
    public static class Settings
    {
        public static float MasterVolume { get => PlayerPrefs.GetFloat("vol", 0.8f); set { PlayerPrefs.SetFloat("vol", value); AudioListener.volume = value; } }
        public static bool Sfx { get => PlayerPrefs.GetInt("sfx", 1) == 1; set => PlayerPrefs.SetInt("sfx", value ? 1 : 0); }
        public static int Shadows { get => PlayerPrefs.GetInt("shadows", 2); set => PlayerPrefs.SetInt("shadows", value); }   // 0 sin, 1 simples, 2 suaves
        /// Graficos del Taller: 0 ligeros, 1 normales, 2 altos.
        public static int Calidad { get => Mathf.Clamp(PlayerPrefs.GetInt("calidad", 1), 0, 2); set => PlayerPrefs.SetInt("calidad", value); }
        static readonly bool prueba = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-datadir") >= 0; static int pAnim = 1, pPanel = 1;   // con -datadir no se tocan los ajustes de verdad
        public static bool Animaciones { get => (prueba ? pAnim : PlayerPrefs.GetInt("anim", 1)) == 1; set { if (prueba) pAnim = value ? 1 : 0; else PlayerPrefs.SetInt("anim", value ? 1 : 0); } }
        /// Panel «Por dentro» del Taller: 0 cerrado, 1 como aprende, 2 su cerebro.
        public static int Panel { get => prueba ? pPanel : Mathf.Clamp(PlayerPrefs.GetInt("pordentro", 1), 0, 2); set { if (prueba) pPanel = value; else PlayerPrefs.SetInt("pordentro", value); } }
        public static bool Fullscreen { get => PlayerPrefs.GetInt("fs", 1) == 1; set => PlayerPrefs.SetInt("fs", value ? 1 : 0); }
        public static bool? DarkOverride;   // solo para capturas automaticas: no se guarda
        public static bool DarkMode { get => DarkOverride ?? PlayerPrefs.GetInt("oscuro", 0) == 1; set { DarkOverride = null; PlayerPrefs.SetInt("oscuro", value ? 1 : 0); } }
        public static int ResolutionIndex { get => PlayerPrefs.GetInt("res", -1); set => PlayerPrefs.SetInt("res", value); }
        public static bool ShowRays { get => PlayerPrefs.GetInt("rays", 0) == 1; set => PlayerPrefs.SetInt("rays", value ? 1 : 0); }
        public static bool ShowTrails { get => PlayerPrefs.GetInt("trails", 1) == 1; set => PlayerPrefs.SetInt("trails", value ? 1 : 0); }
        public static bool Music { get => PlayerPrefs.GetInt("musica", 1) == 1; set => PlayerPrefs.SetInt("musica", value ? 1 : 0); }
        public static float MusicVolume { get => PlayerPrefs.GetFloat("musicavol", 0.6f); set => PlayerPrefs.SetFloat("musicavol", value); }
        /// Cada cuantos intentos se hace una prueba en Run automatico (laboratorio).
        public static int TestEvery { get => PlayerPrefs.GetInt("pruebacada", 5); set => PlayerPrefs.SetInt("pruebacada", value); }
        /// Run automatico: los intentos de entrenamiento no se dibujan; solo se ven las pruebas.
        public static bool OnlyTests { get => false; set { } }   // opcion retirada: todos los intentos se ven
        /// Como se ven las pruebas: 0 todos los agentes, 1 uno resaltado y el resto en gris, 2 solo uno.
        public static int TestDisplay { get => PlayerPrefs.GetInt("vistaprueba", 1); set => PlayerPrefs.SetInt("vistaprueba", value); }
        /// Copias que entrenan a la vez en cada intento (como las salas paralelas de AI Warehouse): se ve la primera y
        /// el cerebro aprende de todas. Las pruebas tambien juegan este numero de partidas. 1 = una sola partida.
        /// Run automatico: se detiene al llegar a esta prueba (numero de prueba de la escena; 0 = no se detiene).
        public static int StopAtTest { get => Mathf.Max(0, PlayerPrefs.GetInt("pararenprueba", 0)); set => PlayerPrefs.SetInt("pararenprueba", Mathf.Max(0, value)); }
        public static int Copies { get => Mathf.Clamp(PlayerPrefs.GetInt("copias", 8), 1, 32); set => PlayerPrefs.SetInt("copias", Mathf.Clamp(value, 1, 32)); }
        public static bool PauseOnFirstPass { get => PlayerPrefs.GetInt("pararprimera", 1) == 1; set => PlayerPrefs.SetInt("pararprimera", value ? 1 : 0); }
        public static bool TutorialSeen { get => PlayerPrefs.GetInt("tut", 0) == 1; set => PlayerPrefs.SetInt("tut", value ? 1 : 0); }

        public static readonly Vector2Int[] Resolutions = { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) };

        public static void ApplyDisplay()
        {
            int i = ResolutionIndex;
            if (i >= 0 && i < Resolutions.Length)
                Screen.SetResolution(Resolutions[i].x, Resolutions[i].y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            else if (Fullscreen)
            {
                var r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
            }
            else if (Screen.fullScreen) Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
        }
    }

    /// Sonidos sintetizados al vuelo (sin archivos de audio externos).
    public class Sfx : MonoBehaviour
    {
        AudioSource src;
        AudioClip click, success, fail, red, green, learn;

        void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            click = Tone("click", new[] { 880f }, 0.05f, 0.25f);
            success = Tone("meta", new[] { 523f, 659f, 784f, 1046f }, 0.09f, 0.35f);
            fail = Tone("fallo", new[] { 330f, 262f, 196f }, 0.12f, 0.35f, square: true);
            red = Tone("roja", new[] { 392f, 392f }, 0.16f, 0.3f, square: true);
            green = Tone("verde", new[] { 659f, 880f }, 0.1f, 0.3f);
            learn = Tone("aprende", new[] { 740f, 988f }, 0.06f, 0.2f);
            AudioListener.volume = Settings.MasterVolume;
        }

        static AudioClip Tone(string name, float[] notes, float noteLen, float vol, bool square = false)
        {
            int sr = 44100, per = (int)(sr * noteLen), n = per * notes.Length;
            var data = new float[n];
            for (int k = 0; k < notes.Length; k++)
                for (int i = 0; i < per; i++)
                {
                    float t = i / (float)sr, env = Mathf.Min(1f, i / 200f) * Mathf.Exp(-4f * i / per);
                    float s = Mathf.Sin(2 * Mathf.PI * notes[k] * t);
                    if (square) s = Mathf.Sign(s) * 0.5f + s * 0.5f;
                    data[k * per + i] = s * env * vol;
                }
            var clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        void Play(AudioClip c, float vol = 1f) { if (Settings.Sfx && c != null) src.PlayOneShot(c, vol); }

        // ---- presentacion: silbido de caida, golpe al aterrizar, "pop" del bocadillo y voz de pitidos
        AudioClip whistle, thud, pop; readonly AudioClip[] blips = new AudioClip[8];
        static AudioClip Synth(string name, float len, Func<float, float, float> f)
        {
            int sr = 44100, n = (int)(sr * len); var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)sr, i / (float)n);
            var clip = AudioClip.Create(name, n, 1, sr, false); clip.SetData(data, 0); return clip;
        }
        public void Whistle()
        {
            if (whistle == null) { float ph = 0; whistle = Synth("silbido", 0.75f, (t, x) => { ph += 2 * Mathf.PI * Mathf.Lerp(1500f, 380f, x * x) / 44100f; return Mathf.Sin(ph) * 0.16f * Mathf.Min(1, x * 12) * (1 - x * 0.6f); }); }
            Play(whistle);
        }
        public void Thud()
        {
            if (thud == null) { var r = new System.Random(3); float lp = 0; thud = Synth("golpe", 0.45f, (t, x) => { lp += (((float)r.NextDouble() * 2 - 1) - lp) * 0.08f; float ph = 2 * Mathf.PI * (55f * t + 40f * (1 - Mathf.Exp(-t * 18f)) / 18f); return (Mathf.Sin(ph) * 0.7f + lp * 0.9f) * Mathf.Exp(-x * 7f) * 0.8f; }); }
            Play(thud);
        }
        public void Pop()
        {
            if (pop == null) { float ph = 0; pop = Synth("pop", 0.09f, (t, x) => { ph += 2 * Mathf.PI * Mathf.Lerp(420f, 1300f, x) / 44100f; return Mathf.Sin(ph) * 0.3f * (1 - x); }); }
            Play(pop);
        }
        /// Un pitido de "voz" (estilo dibujos animados); pitch 0..7 da notas distintas.
        public void Blip(int pitch, float baseHz = 520f)
        {
            pitch = Mathf.Clamp(pitch, 0, 7);
            if (blips[pitch] == null)
            {
                float hz = baseHz * Mathf.Pow(2f, new[] { 0, 2, 4, 5, 7, 9, 11, 12 }[pitch] / 12f);
                blips[pitch] = Synth("voz" + pitch, 0.06f, (t, x) => { float s = Mathf.Sin(2 * Mathf.PI * hz * t); s = Mathf.Sign(s) * 0.35f + s * 0.65f; return s * 0.13f * Mathf.Min(1, x * 10) * (1 - x); });
            }
            Play(blips[pitch]);
        }
        public void ResetVoice() { for (int i = 0; i < blips.Length; i++) blips[i] = null; }
        public void Click() => Play(click);
        // las melodias de exito/fallo/aprender se quitaron: se solapaban con la banda sonora
        public void Success() { }
        public void Fail() { }
        public void Red() => Play(red);
        public void Green() => Play(green);
        public void Learn() { }
    }
}
