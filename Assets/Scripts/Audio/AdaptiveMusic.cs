// Musica adaptativa por stems para Unity.
// Copiado de Mis Juegos/Soundtrack/integration/unity/AdaptiveMusic.cs. Cambios para Laboratorio IA:
// umbrales de las piezas lab_* (los mismos `enter` que en soundtrack/pieces.py), volumen general,
// y fanfarrias cortas (stingers) que suenan una vez y bajan un momento la musica de fondo.
//
// Mismo principio que la version de Godot: los stems de un estado tienen la
// misma longitud de bucle al sample, asi que se arrancan juntos con
// PlayScheduled sobre el mismo instante del reloj de audio (no con Play(),
// que puede repartirlos entre dos frames y desfasarlos unos milisegundos).
//
// Instalacion:
//   1. Copia out/<pieza>/<estado>/stems/*.ogg a Assets/Resources/music/<pieza>/<estado>/
//      (en el inspector del clip: Load Type = Streaming, Preload Audio Data = off
//       para los temas largos).
//   2. Pon este componente en un GameObject persistente de la escena.
//   3. music.Play("combat", "desperate"); music.Intensity = 0.8f;

using System.Collections.Generic;
using UnityEngine;

public class AdaptiveMusic : MonoBehaviour
{
    [Tooltip("Carpeta dentro de Resources donde estan las piezas.")]
    public string basePath = "music";

    [Tooltip("Mezclador opcional al que enrutar la musica.")]
    public UnityEngine.Audio.AudioMixerGroup output;

    [Tooltip("Ancho del fundido de entrada de una capa, en unidades de intensidad.")]
    public float ramp = 0.15f;

    [Tooltip("Segundos que tarda una capa en llegar a su volumen objetivo.")]
    public float fadeTime = 0.8f;

    // Umbrales de entrada de cada capa: los mismos valores que `enter` en pieces.py.
    static readonly Dictionary<string, Dictionary<string, float>> Enter = new()
    {
        ["lab_menu"]    = new() { ["pad"] = 0f, ["pluck"] = 0f, ["arp"] = .30f, ["bass"] = .40f, ["lead"] = .55f, ["drums"] = .75f },
        ["lab_taller"]  = new() { ["pad"] = 0f, ["pluck"] = .10f, ["bass"] = .25f, ["arp"] = .40f, ["drums"] = .50f, ["lead"] = .65f, ["swell"] = .85f },
        ["lab_arena"]   = new() { ["bass"] = 0f, ["drums"] = .15f, ["pluck"] = .30f, ["arp"] = .45f, ["pad"] = .60f, ["lead"] = .72f, ["swell"] = .88f },
        ["lab_tension"] = new() { ["drone"] = 0f, ["pluck"] = .15f, ["bass"] = .35f, ["taiko"] = .55f, ["arp"] = .65f, ["lead"] = .80f, ["swell"] = .90f },
        ["lab_estudio"] = new() { ["pad"] = 0f, ["bass"] = 0f, ["pluck"] = .30f, ["drums"] = .50f },
        ["lab_exito"]   = new() { ["pad"] = 0f, ["bass"] = 0f, ["pluck"] = 0f, ["lead"] = 0f, ["drums"] = 0f },
        ["lab_fallo"]   = new() { ["pluck"] = 0f, ["lead"] = 0f, ["pad"] = 0f },
    };

    /// Volumen general de la musica (ajustes del juego). 0 = silencio.
    public float Volume = 1f;
    public string CurrentPiece => piece;

    readonly Dictionary<string, AudioSource> sources = new();
    Dictionary<string, float> enter = new();
    string piece = "";
    float intensity, cargadaHasta;
    float master = 1f, masterTarget = 1f, masterSpeed;

    public float Intensity
    {
        get => intensity;
        set => intensity = Mathf.Clamp01(value);
    }

    public void Play(string pieceName, string state, float startIntensity = 0f)
    {
        if (piece == pieceName && sources.Count > 0 && startIntensity <= cargadaHasta)
        {
            Intensity = startIntensity;
            return;
        }

        Stop();
        piece = pieceName;
        enter = Enter.TryGetValue(pieceName, out var e) ? e : new Dictionary<string, float>();
        master = masterTarget = 1f;
        masterSpeed = 0f;
        Intensity = startIntensity;

        cargadaHasta = startIntensity;
        foreach (var layer in enter.Keys)
        {
            if (TargetFor(layer) <= 0f) continue;   // una capa muda se descomprimia igual: ni se carga (si sube la intensidad, se vuelve a cargar la pieza)
            var path = $"{basePath}/{pieceName}/{state}/{layer}";
            var clip = Resources.Load<AudioClip>(path);
            if (clip == null) continue;

            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.volume = TargetFor(layer) * Volume;
            if (output != null) src.outputAudioMixerGroup = output;
            sources[layer] = src;
        }

        if (sources.Count == 0)
        {
            Debug.LogWarning($"AdaptiveMusic: no hay stems en Resources/{basePath}/{pieceName}/{state}");
            return;
        }

        // Un unico instante de arranque para todos: sincronia exacta.
        double at = AudioSettings.dspTime + 0.08;
        foreach (var src in sources.Values) src.PlayScheduled(at);
    }

    public void Stop(float fade = 0f)
    {
        if (fade > 0f && sources.Count > 0)
        {
            masterTarget = 0f;
            masterSpeed = 1f / fade;
            return;
        }
        foreach (var src in sources.Values)
        {
            src.Stop();
            Destroy(src);
        }
        sources.Clear();
        piece = "";
    }

    float TargetFor(string layer)
    {
        float t = enter.TryGetValue(layer, out var v) ? v : 0f;
        if (ramp <= 0f) return intensity >= t ? 1f : 0f;
        return Mathf.Clamp01((intensity - t) / ramp);
    }

    // ------------------------------------------------------------ stingers
    float duck = 1f, duckUntil;
    readonly List<AudioSource> stingerSources = new();

    /// Fanfarria corta: todos sus stems a la vez, una sola vez; la musica de fondo baja mientras suena.
    public void PlayStinger(string pieceName, string state = "default")
    {
        foreach (var s in stingerSources) if (s) { s.Stop(); Destroy(s); }
        stingerSources.Clear();
        if (Volume <= 0.001f || !Enter.TryGetValue(pieceName, out var layers)) return;
        double at = AudioSettings.dspTime + 0.05;
        float len = 0f;
        foreach (var layer in layers.Keys)
        {
            var clip = Resources.Load<AudioClip>($"{basePath}/{pieceName}/{state}/{layer}");
            if (clip == null) continue;
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip; src.loop = false; src.playOnAwake = false; src.volume = Volume;
            if (output != null) src.outputAudioMixerGroup = output;
            src.PlayScheduled(at);
            stingerSources.Add(src);
            len = Mathf.Max(len, clip.length);
            Destroy(src, len + 0.5f);
        }
        duckUntil = Time.unscaledTime + Mathf.Max(0.5f, len - 0.8f);
    }

    void Update()
    {
        stingerSources.RemoveAll(x => x == null);
        if (sources.Count == 0) return;

        if (masterSpeed > 0f)
        {
            master = Mathf.MoveTowards(master, masterTarget, masterSpeed * Time.unscaledDeltaTime);
            if (master <= 0.0001f && masterTarget <= 0.0001f) { Stop(); return; }
        }

        duck = Mathf.MoveTowards(duck, Time.unscaledTime < duckUntil ? 0.35f : 1f, Time.unscaledDeltaTime * 2.5f);
        float step = Time.unscaledDeltaTime / Mathf.Max(fadeTime, 0.001f);
        foreach (var pair in sources)
            pair.Value.volume = Mathf.MoveTowards(pair.Value.volume, TargetFor(pair.Key) * master * duck * Volume, step);
    }
}
