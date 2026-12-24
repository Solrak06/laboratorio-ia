// Musica del juego: sale del generador de Mis Juegos/Soundtrack (piezas lab_* en soundtrack/pieces.py),
// copiada como stems en Assets/Resources/music/<pieza>/<estado>/. Aqui solo se decide QUE pieza suena y con
// QUE intensidad segun el estado real del juego (GameApp.MusicTarget); AdaptiveMusic abre y cierra las capas.
using UnityEngine;

namespace LaboratorioIA.Game
{
    public class Music : MonoBehaviour
    {
        public static Music Instance;
        AdaptiveMusic music;
        GameApp app;
        string wanted;
        float smooth;

        void Awake()
        {
            Instance = this;
            music = gameObject.AddComponent<AdaptiveMusic>();
            music.basePath = "music";
            music.fadeTime = 1.2f;
            app = GetComponent<GameApp>();
        }

        /// Fanfarria corta (lab_exito, lab_fallo).
        public void Stinger(string piece) { if (Settings.Music) music.PlayStinger(piece); }

        void Update()
        {
            music.Volume = Settings.Music ? Settings.MusicVolume : 0f;
            if (app == null) return;
            var (piece, intensity) = app.MusicTarget();
            if (piece == null) return;
            // la intensidad cambia con suavidad (las capas entran y salen sin saltos)
            smooth = Mathf.MoveTowards(smooth, intensity, Time.unscaledDeltaTime * 0.6f);
            if (music.CurrentPiece == piece) { music.Intensity = smooth; wanted = null; return; }
            // cambio de pieza: fundido de salida de la actual y entrada de la nueva
            if (string.IsNullOrEmpty(music.CurrentPiece)) { smooth = intensity; music.Play(piece, "base", intensity); wanted = null; }
            else if (wanted != piece) { wanted = piece; music.Stop(0.7f); }
        }
    }
}
